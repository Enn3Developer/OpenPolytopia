namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// Who is playing, on which server, and what that server has said so far. There is one for the whole game: scenes come and go, and it stays.
/// It listens as long as one of them has a <see cref="NetworkNode"/>; whatever comes in between has to wait for the next one.
/// </summary>
public sealed class Session {
  /// <summary>The whole match comes again when something was wrong with what is on screen, but not all the time.</summary>
  private const ulong BETWEEN_REPAIRS_MS = 4000;
  /// <summary>Nobody holds a button for longer than this, in seconds.</summary>
  internal const double LONGEST_CLICK = 1.0;

  private readonly Door _door;
  private readonly List<LobbyData> _lobbies = [];
  private readonly List<MyGameInfo> _myGames = [];
  /// <summary>Whether there is something new on the lists that nobody has been told about yet.</summary>
  private bool _lobbiesMoved, _gamesMoved;
  /// <summary>For how long somebody has had a finger on a button.</summary>
  private double _held;
  private bool _hasServer;
  /// <summary>How far the clock of the server is ahead of the one that counts since the game started.</summary>
  private long _serverClock;
  /// <summary>From when on the whole match may be asked for again.</summary>
  internal ulong NextRepair { get; set; }
  /// <summary>Whose game this is, while somebody else is sitting in front of the same computer.</summary>
  private (uint AccountId, string Name)? _owner;

  public Session() {
    Line = new Line(() => _door!.Introduce());
    _door = new Door(Line);
    Chronicle = new Chronicle(this);
  }

  /// <summary>The one that everybody in the game is talking about. Tests begin a new one.</summary>
  public static Session Current { get; internal set; } = new();

  internal Line Line { get; }
  /// <summary>Everything that the server says, for whoever wants to hear it.</summary>
  public News News { get; } = new();
  /// <summary>The match on screen.</summary>
  public OpenMatch Match { get; } = new();
  public Chronicle Chronicle { get; }

  /// <summary>Where the game connects.</summary>
  public ServerAddress Server => Line.Server;
  /// <summary>Who is playing, or on the way to. Nobody while the player is choosing, or writing the name of a new one.</summary>
  public Profile? Profile => _door.Profile;
  /// <summary>Whether everything happens on this computer, without anybody else.</summary>
  public bool AtHome => Server.IsHere;
  /// <summary>Whether it isn't even trying to connect, because the player is choosing a profile.</summary>
  public bool Away { get; private set; }
  /// <summary>
  /// Whether the same account has come in from another window, or from another computer. Coming back is up to the player: two games would pull
  /// the same chair forever.
  /// </summary>
  public bool IsElsewhere { get; private set; }

  /// <summary>Whether the server and the game have greeted each other.</summary>
  public bool Connected => Line.IsOpen;
  /// <summary>Whether there is a connection, or somebody is trying to get one right now.</summary>
  public bool Reaching => Line.IsReaching;
  /// <summary>Whether the server refused the last connection because it speaks another version of the game.</summary>
  public bool Incompatible => Line.IsRefused;
  /// <summary>How long it takes to the server and back, as far as anybody knows.</summary>
  public TimeSpan? RoundTrip => Line.RoundTrip;

  /// <summary>Whether somebody is playing, and the server knows who.</summary>
  public bool Authenticated => _door.IsIn;
  public bool AuthenticationRetryable => _door.MayRetry;
  /// <summary>The account of whoever is in front of the computer.</summary>
  public uint PlayerId { get; private set; }
  public string AccountName { get; private set; } = "";

  public IReadOnlyList<LobbyData> Lobbies => _lobbies;
  /// <summary>The matches that this account is playing.</summary>
  public IReadOnlyList<MyGameInfo> MyGames => _myGames;
  /// <summary>The table of the last match that started, for those who want another one like it.</summary>
  public LobbyData? LastTable { get; internal set; }
  /// <summary>Whether that is what somebody wants as soon as they are back in the lobby.</summary>
  public bool WantsRematch { get; set; }
  /// <summary>Whether the match on screen has just gone from one player to another, at the same computer.</summary>
  public bool JustSatDown { get; set; }

  public event Action? OnLobbiesChanged, OnMyGamesChanged, OnConnected, OnDisconnected;
  /// <summary>Somebody has tried to get in, and now they are, or not.</summary>
  public event Action<bool>? OnAuthenticated;
  /// <summary>The server has said yes or no to an order.</summary>
  public event Action<IAnswer>? OnAnswer;

  // Getting there -----------------------------------------------------------------------------------------------------

  /// <summary>Goes to the server of a profile, and in with it: there is no need for the password if the token is still good.</summary>
  public void Open(Profile profile) {
    ArgumentNullException.ThrowIfNull(profile);
    Go(profile.Server, profile);
  }

  /// <summary>Goes to a server without being anybody yet.</summary>
  public void ConnectTo(ServerAddress server) => Go(server, null);

  public void Login(string username, string password) => _door.Login(username, password);
  public void Register(string username, string password) => _door.Register(username, password);
  public void Logout() {
    _door.Logout();
    ForgetWhoItWas();
  }

  /// <summary>Leaves the server without logging out, to choose another profile.</summary>
  public void Leave() {
    MySet.Leave();
    Chronicle.Forget();
    StepAway();
    HomeServer.Close();
  }

  /// <summary>Tells the server something, if it's the moment for it.</summary>
  public void Send(IPacket packet) => _door.Send(packet);

  /// <summary>Asks for the whole match on screen again, because something there isn't as it is on the server.</summary>
  public void Repair() {
    if (Match.State is not { } match || Time.GetTicksMsec() < NextRepair) return;
    NextRepair = Time.GetTicksMsec() + BETWEEN_REPAIRS_MS;
    if (match.IsSpectator) this.SpectateGame(match.GameId);
    else this.OpenGame(match.GameId);
  }

  private void Go(ServerAddress server, Profile? profile) {
    (_hasServer, Away, IsElsewhere, _door.Profile) = (true, false, false, profile);
    Chronicle.Forget();
    Line.Aim(server);
    CloseEverything();
    if (!server.IsHere) HomeServer.Close();
    Line.Call();
  }

  /// <summary>Nobody is anybody any more until the player chooses a profile.</summary>
  private void StepAway() {
    (Away, _door.Profile) = (true, null);
    Line.HangUp();
    CloseEverything();
  }

  // Listening ---------------------------------------------------------------------------------------------------------

  /// <summary>A scene begins to listen.</summary>
  /// <param name="calls">Whether it wants somebody on the line right away.</param>
  internal void Begin(bool calls) {
    if (!_hasServer) ChooseServer();
    if (calls && !Away && !Reaching) Line.Call();
  }

  /// <summary>Has a look at the line, once in every frame.</summary>
  /// <param name="calls">Whether to call again when nobody is there.</param>
  /// <returns>Whether there is somebody to listen to.</returns>
  internal bool Look(bool calls) {
    _door.ComeBack();
    if (Line.IsConnected) {
      Line.Watch(Match.Id);
      return true;
    }
    NoticeWhetherItHasGone();
    if (calls) Line.CallAgain();
    return false;
  }

  /// <summary>Takes the next thing that the server has said, and tells it to whoever wants to hear it.</summary>
  /// <returns>Whether there may be more: not if somebody has hung up because of it.</returns>
  internal bool TakeNext() {
    if (!Line.TryTake(out var packet)) return false;
    var call = Line.Number;
    Take(packet);
    return Line.Number == call;
  }

  /// <summary>The server has said something.</summary>
  internal void Take(IPacket packet) {
    if (!Match.Gather(packet)) Deliver(packet);
  }

  /// <summary>Everything has been said for now.</summary>
  internal void Finish(double delta) {
    TellAboutLists(delta);
    NoticeWhetherItHasGone();
  }

  /// <summary>
  /// Hands a packet over to whoever waits for it. One that goes wrong doesn't take the others along, and what it should have changed comes again
  /// with the whole match.
  /// </summary>
  private void Deliver(IPacket packet) {
    // Whoever is looking at the match can see for themselves.
    if (packet is YourTurnPacket call && call.GameId == Match.Id) return;
    try {
      Match.Hear(packet);
      Chronicle.Hear(packet);
      Hear(packet);
      if (packet is IAnswer answer) OnAnswer?.Invoke(answer);
      News.Tell(packet);
    }
    catch (Exception e) {
      GD.PushError($"{packet.GetType().Name} from the server went wrong: {e}");
      Repair();
    }
  }

  private void Hear(IPacket packet) {
    switch (packet) {
      case HandshakeResponsePacket greeting: Greet(greeting); break;
      case AuthenticationPacket answer: ComeIn(answer); break;
      case ElsewherePacket:
        IsElsewhere = true;
        StepAway();
        OnDisconnected?.Invoke();
        break;
      case SatDownPacket seat: SitDown(seat); break;
      case GetLobbiesResponsePacket tables: Replace(_lobbies, tables.Lobbies, out _lobbiesMoved); break;
      case LobbyUpdatedPacket { Lobby: var table }:
        if (_lobbies.FindIndex(known => known.Id == table.Id) is >= 0 and var at) _lobbies[at] = table;
        else _lobbies.Add(table);
        _lobbiesMoved = true;
        break;
      case LobbyDeletedPacket gone: _lobbiesMoved |= _lobbies.RemoveAll(table => table.Id == gone.LobbyId) > 0; break;
      case MyGamesPacket games:
        _serverClock = games.ServerUnixMilliseconds - (long)Time.GetTicksMsec();
        Replace(_myGames, games.Games, out _gamesMoved);
        break;
      case GameStartedPacket started:
        LastTable = _lobbies.FirstOrDefault(table => table.Id == started.LobbyId) ?? LastTable;
        this.RefreshMyGames();
        break;
      case MembershipResultPacket or YourTurnPacket: this.RefreshMyGames(); break;
    }
  }

  private void Greet(HandshakeResponsePacket greeting) {
    if (!Line.Greet(greeting)) {
      CloseEverything();
      OnDisconnected?.Invoke();
      return;
    }
    OnConnected?.Invoke();
    _door.Open();
  }

  private void ComeIn(AuthenticationPacket answer) {
    if (_door.Hear(answer) is not { } isIn) return;
    if (isIn) {
      (PlayerId, AccountName) = (answer.PlayerId, answer.Name);
      if (MySet.Meet(Profile!, answer.Kit, answer.KitChangedAt) is { } painted) this.SendKit(painted.Kit, painted.ChangedAt);
    }
    else ForgetWhoItWas();
    OnAuthenticated?.Invoke(isIn);
    if (!isIn) return;
    this.RefreshLobbies();
    this.RefreshMyGames();
  }

  /// <summary>Somebody else is in front of the computer now, or whoever it belongs to is back.</summary>
  private void SitDown(SatDownPacket seat) {
    var isSomebodyElse = seat.AccountId != PlayerId;
    _owner ??= (PlayerId, AccountName);
    (PlayerId, AccountName) = (seat.AccountId, seat.Name);
    if (PlayerId == _owner.Value.AccountId) _owner = null;
    if (Profile is { } host && MySet.SitDown(_owner == null ? host : host with { Name = seat.Name }, seat.Kit, seat.KitChangedAt) is { } painted)
      this.SendKit(painted.Kit, painted.ChangedAt);
    if (isSomebodyElse) Chronicle.ChangeHands();
  }

  /// <summary>Whoever the game belongs to is back in front of it.</summary>
  public void SitBack() {
    if (_owner is not { } owner) return;
    // The server only confirms it: nobody has to wait for the answer.
    ((PlayerId, AccountName), _owner) = (owner, null);
    Send(new SitDownPacket());
  }

  /// <summary>
  /// Tells about new lists, unless somebody has a finger on a button: they are laid out again then, and whatever was pressed has to be there when
  /// the finger comes up. Nobody holds a button forever, though.
  /// </summary>
  private void TellAboutLists(double delta) {
    _held = Input.IsMouseButtonPressed(MouseButton.Left) ? _held + delta : 0.0;
    if (_held is > 0.0 and < LONGEST_CLICK) return;
    var (lobbies, games) = (_lobbiesMoved, _gamesMoved);
    (_lobbiesMoved, _gamesMoved) = (false, false);
    if (lobbies) OnLobbiesChanged?.Invoke();
    if (games) OnMyGamesChanged?.Invoke();
  }

  private void NoticeWhetherItHasGone() {
    if (!Line.HasGone()) return;
    CloseEverything();
    OnDisconnected?.Invoke();
  }

  // What it knows -----------------------------------------------------------------------------------------------------

  /// <summary>How long whoever is playing still has, if there is a limit.</summary>
  public TimeSpan? TimeLeft(MyGameInfo game) {
    ArgumentNullException.ThrowIfNull(game);
    return game.DeadlineUnixMilliseconds == 0 ? null : TimeSpan.FromMilliseconds(game.DeadlineUnixMilliseconds - _serverClock - (long)Time.GetTicksMsec());
  }

  /// <summary>
  /// Whoever wants a rematch wants the same people around. The table is only known to who has not closed the game since then: for all
  /// the others the match itself tells who was there, and on what kind of board.
  /// </summary>
  public void RememberTable(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    if (LastTable?.Id == state.GameId) return;
    var (match, usual) = (_myGames.Find(game => game.GameId == state.GameId), Settings.Instance?.Table);
    LastTable = new LobbyData {
      Id = state.GameId,
      Rules = new TableRules {
        WorldSize = state.WorldSize, MaxPlayers = (uint)state.Players.Count, HasFog = state.FogEnabled, AllowsSpectators = usual?.AllowsSpectators ?? true, House = state.House,
        Mode = (GameMode?)match?.GameMode ?? (state.MaxTurns > 0 ? GameMode.Perfection : GameMode.Might), Map = (MapType?)match?.MapType ?? usual?.Map ?? MapType.Dryland,
        Timer = (TurnTimerMode?)match?.TimerMode ?? usual?.Timer ?? TurnTimerMode.Daily, Teams = (byte)state.Players.Select(player => player.TeamId).Where(team => team > 0).Distinct().Count(),
      },
      Players = [.. state.Players.Select(player => new LobbyPlayerData {
        PlayerId = player.AccountId, Name = player.Name, Tribe = player.Tribe, TeamId = player.TeamId, IsBot = player.IsBot, BotDifficulty = player.BotDifficulty,
      })],
    };
  }

  /// <summary>Starts from the last profile, unless the game was started for a server in particular.</summary>
  private void ChooseServer() {
    var (server, profiles) = (ServerAddress.Asked, Profiles.All);
    _door.Profile = profiles.FirstOrDefault(profile => server == null || profile.Server == server);
    Line.Aim(server ?? Profile?.Server ?? ServerAddress.Official);
    _hasServer = true;
  }

  private static void Replace<T>(List<T> old, IEnumerable<T> now, out bool hasMoved) {
    old.Clear();
    old.AddRange(now);
    hasMoved = true;
  }

  /// <summary>The line has gone, and with it everything that somebody could do something with. Who was playing is still known: they come back.</summary>
  private void CloseEverything() {
    _door.Close();
    NextRepair = 0;
    ForgetTheTables();
    OnLobbiesChanged?.Invoke();
    OnMyGamesChanged?.Invoke();
  }

  /// <summary>Nobody is in any more.</summary>
  private void ForgetWhoItWas() {
    (PlayerId, AccountName) = (0, "");
    Chronicle.Forget();
    ForgetTheTables();
    OnLobbiesChanged?.Invoke();
    OnMyGamesChanged?.Invoke();
  }

  private void ForgetTheTables() {
    _lobbies.Clear();
    _myGames.Clear();
    (_lobbiesMoved, _gamesMoved, _owner) = (false, false, null);
    Match.Forget();
  }
}
