namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Network.Packets;

/// <summary>What the server remembers of the matches that are over.</summary>
public partial class NetworkNode {
  private static MedalsPacket? _medals;
  /// <summary>How the matches with somebody have gone, by account: it goes on being true until the next one ends.</summary>
  private static readonly Dictionary<uint, HeadToHead> _versus = [];

  /// <summary>What is on the shelf of the player, as the server has told it last.</summary>
  public MedalsPacket? Medals => _medals;

  public event Action<MedalsPacket>? OnMedals;
  public event Action<EndingPacket>? OnEnding;
  /// <summary>There is something new about some other people, see <see cref="Against"/>.</summary>
  public event Action? OnVersusChanged;

  private void ListenAboutMedals() {
    _dispatcher.Register<MedalsPacket>((_, packet) => {
      _medals = packet;
      OnMedals?.Invoke(packet);
    });
    _dispatcher.Register<EndingPacket>((_, packet) => {
      // Whatever was known about the others is not true any more.
      _versus.Clear();
      OnEnding?.Invoke(packet);
      if (packet.Medals.Count > 0) RequestMedals();
    });
    _dispatcher.Register<HeadToHeadPacket>((_, packet) => {
      foreach (var versus in packet.Versus) _versus[versus.AccountId] = versus;
      if (packet.Versus.Count > 0) OnVersusChanged?.Invoke();
    });
  }

  /// <param name="looking">Whether the shelf is in front of the player: the next time nothing that is there now will be new.</param>
  public void RequestMedals(bool looking = false) => Send(new GetMedalsPacket { Looking = looking });
  /// <summary>Tells the server that the key to the box of a tribe has been turned.</summary>
  public void OpenBox(TribeType tribe) {
    if (_medals?.Medals.Find(medal => medal.Medal == Editions.KeyOf(tribe)) is not { } key) return;
    key.IsNew = false;
    Send(new OpenBoxPacket { Tribe = (uint)tribe });
    OnMedals?.Invoke(_medals!);
  }

  /// <summary>Asks how a match that is over went.</summary>
  public void RequestEnding(ulong gameId) => Send(new GetEndingPacket { GameId = gameId });

  /// <summary>The same, for whoever wants to wait for the answer. Null when there is nothing to ask about, or nobody answers.</summary>
  /// <param name="gameId">Which match.</param>
  /// <param name="seconds">For how long to wait.</param>
  public async Task<EndingPacket?> AskForEndingAsync(ulong gameId, double seconds) {
    if (gameId == 0 || !_authenticated || !IsInsideTree()) return null;
    var answer = new TaskCompletionSource<EndingPacket?>();
    void Hear(EndingPacket ending) {
      if (ending.GameId == gameId) answer.TrySetResult(ending);
    }
    OnEnding += Hear;
    GetTree().CreateTimer(seconds).Timeout += () => answer.TrySetResult(null);
    RequestEnding(gameId);
    try { return await answer.Task; }
    finally { OnEnding -= Hear; }
  }

  /// <summary>How the matches with somebody have gone, if they have ever played one that one of the two has won.</summary>
  public HeadToHead? Against(uint accountId) => _versus.TryGetValue(accountId, out var versus) && versus.Won + versus.Lost > 0 ? versus : null;

  /// <summary>Asks about whoever is not known yet.</summary>
  public void MeetPeople(IEnumerable<uint> accountIds) {
    var strangers = accountIds.Where(id => id != _accountId && !_versus.ContainsKey(id)).Distinct().ToArray();
    if (strangers.Length == 0 || !_authenticated) return;
    // Nobody has to ask twice while the answer is on its way.
    foreach (var stranger in strangers) _versus[stranger] = new HeadToHead { AccountId = stranger };
    Send(new GetHeadToHeadPacket { AccountIds = strangers });
  }

  /// <summary>
  /// Whoever wants a rematch wants the same people around. The table is only known to who has not closed the game since then: for all
  /// the others the match itself tells who was there, and on what kind of board.
  /// </summary>
  public static void RememberTable(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    if (LastTable?.Id == state.GameId) return;
    var (match, usual) = (_myGames.Find(game => game.GameId == state.GameId), Settings.Instance?.Table);
    LastTable = new LobbyData {
      Id = state.GameId, WorldSize = state.WorldSize, MaxPlayers = (uint)state.Players.Count, FogEnabled = state.FogEnabled,
      GameMode = match?.GameMode ?? (state.MaxTurns > 0 ? 1u : 0u), MapType = match?.MapType ?? usual?.MapType ?? 0u, TimerMode = match?.TimerMode ?? usual?.TimerMode ?? 1u,
      Teams = (byte)state.Players.Select(player => player.TeamId).Where(team => team > 0).Distinct().Count(),
      Players = [.. state.Players.Select(player => new LobbyPlayerData {
        PlayerId = player.AccountId, Name = player.Name, Tribe = player.Tribe, TeamId = player.TeamId, IsBot = player.IsBot, BotDifficulty = player.BotDifficulty,
      })],
    };
  }

  /// <summary>Somebody else is going to play, or on another server.</summary>
  private static void ForgetThePast() {
    (_medals, _daily) = (null, null);
    _versus.Clear();
  }
}
