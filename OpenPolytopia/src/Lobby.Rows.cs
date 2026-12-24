namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>What fills the lobby: rows of lobbies and games, seats, rankings, past matches and messages.</summary>
public partial class Lobby {
  private const int HEADS_SHOWN = 6;
  /// <summary>Up to this many players sit on large chairs.</summary>
  private const int FEW_PLAYERS = 4;

  private Button _bracket1v1Button = null!, _bracketFfaButton = null!, _bracketTeamButton = null!;
  private VBoxContainer _leaderboardRows = null!, _historyRows = null!;
  private Label _leaderboardStatusLabel = null!, _historyStatusLabel = null!;
  private Label _elo1v1Label = null!, _eloFfaLabel = null!, _eloTeamLabel = null!, _recordLabel = null!, _bestScoreLabel = null!;
  private int _unreadChat;

  // Tabs ---------------------------------------------------------------------------------------------------------

  private void SwitchTab(int tab) {
    ShowTab(tab);
    Refresh();
  }

  private void ShowTab(int tab) {
    _activeTab = tab;
    foreach (var (button, view, index) in ((Button, Control, int)[])[(_tabPlayButton, _playTab, TAB_PLAY), (_tabLeaderboardButton, _leaderboardTab, TAB_LEADERBOARD), (_tabHistoryButton, _historyTab, TAB_HISTORY)]) {
      button.SetPressedNoSignal(tab == index);
      view.Visible = tab == index;
    }
  }

  private void Refresh() {
    switch (_activeTab) {
      case TAB_LEADERBOARD:
        _leaderboardStatusLabel.Text = "Loading...";
        _network.RequestLeaderboard(_leaderboardBracket, 25);
        break;
      case TAB_HISTORY:
        _historyStatusLabel.Text = "Loading...";
        _network.RequestMatchHistory(0, 20);
        break;
      default:
        _network.RefreshLobbies();
        _network.RefreshMyGames();
        _network.RequestActiveGames();
        break;
    }
  }

  // Lobbies --------------------------------------------------------------------------------------------------------

  private void RefreshLobbies() {
    _newMatchButton.Disabled = !_network.Authenticated;
    Ui.Clear(_lobbyRows);
    foreach (var lobby in _network.Lobbies.OrderByDescending(l => l[_network.PlayerId] != null).ThenBy(l => l.Id)) _lobbyRows.AddChild(LobbyRow(lobby));
    if (_lobbyRows.GetChildCount() == 0) _lobbyRows.AddChild(Nothing("cards", "Nobody is waiting for players. Start a new match and add some bots, or wait for a friend."));
    ShowRoom(_roomId);
  }

  private Control LobbyRow(LobbyData lobby) {
    var mine = lobby[_network.PlayerId] != null;
    var heads = Ui.Row(-9);
    foreach (var player in lobby.Players.Take(HEADS_SHOWN)) {
      var head = new Medallion(44f, SeatColor(lobby, player), PortraitStudio.Head((TribeType)player.Tribe, SeatColor(lobby, player)));
      heads.AddChild(head);
    }
    for (var i = lobby.Players.Count; i < Math.Min(lobby.MaxPlayers, HEADS_SHOWN); i++) {
      var free = Ui.Token("meeple", 40f, UiTheme.PaperEdge);
      free.Modulate = new Color(1f, 1f, 1f, 0.6f);
      heads.AddChild(free);
    }
    heads.CustomMinimumSize = new Vector2((HEADS_SHOWN * 35f) + 9f, 0f);

    var words = Ui.Column(-1, Ui.Text($"{MapTypeName(lobby.MapType)} {lobby.WorldSize}×{lobby.WorldSize}", "Strong").Sized(18), Ui.Text(Rules(lobby), "Caption")).Grow();
    foreach (var line in words.GetChildren()) ((Label)line).ClipText = true;
    var count = Ui.Text($"{lobby.PlayersCount}/{lobby.MaxPlayers}", "Number");
    var full = lobby.PlayersCount >= lobby.MaxPlayers;
    var button = mine
      ? Ui.Button("Enter", "SmallSuccessButton", () => ShowRoom(lobby.Id))
      : Ui.Button(lobby.Starting ? "Starting" : full ? "Full" : "Join", "SmallPrimaryButton", () => Join(lobby));
    button.Disabled = !mine && (full || lobby.Starting);
    button.CustomMinimumSize = new Vector2(92f, 40f);
    button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    var row = Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Row(16, heads, words, count, button));
    row.TooltipText = string.Join("\n", lobby.Players.Select(p => $"{p.Name}, {TribeName(p.Tribe)}"));
    return row;
  }

  /// <summary>Mode and timer, then only what is different from a normal match.</summary>
  private static string Rules(LobbyData lobby) {
    var rules = new List<string> { GameModeName(lobby.GameMode), lobby.TimerMode == TIMER_LIVE ? "live" : "24h turns" };
    if (lobby.TribeDraftMode == DRAFT_UNIQUE) rules.Add("unique tribes");
    else if (lobby.TribeDraftMode == DRAFT_MIRROR) rules.Add("mirror match");
    if (!lobby.FogEnabled) rules.Add("no fog");
    if (lobby.MapSeed != 0) rules.Add($"seed {lobby.MapSeed}");
    return string.Join(", ", rules);
  }

  private static Color SeatColor(LobbyData lobby, LobbyPlayerData player) => TechCatalog.PlayerColor((uint)lobby.Players.IndexOf(player) + 1);

  // Seats ------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// Shows the seats of a lobby the player is in, or the list of lobbies. A lobby just created or joined is not in
  /// the list yet: its seats open as soon as it gets there.
  /// </summary>
  private void ShowRoom(ulong lobbyId) {
    _roomId = lobbyId;
    var lobby = Room();
    (_lobbiesView.Visible, _roomView.Visible) = (lobby == null, lobby != null);
    _tribeButton.Disabled = lobby is { Starting: true } || (lobby is { TribeDraftMode: DRAFT_MIRROR } && !IsLobbyHost(lobby));
    _tribeButton.TooltipText = _tribeButton.Disabled && lobby is { Starting: false } ? "In a mirror match everybody plays the tribe of the host" : "";
    ShowMyTribe();
    if (lobby == null) return;

    _roomTitle.Text = $"{MapTypeName(lobby.MapType)} {lobby.WorldSize}×{lobby.WorldSize}";
    _roomNote.Text = lobby.Starting ? "The match is about to start" : $"{Rules(lobby)}. It starts when everybody is ready.";
    Ui.Clear(_seats);
    var (width, picture) = lobby.MaxPlayers <= FEW_PLAYERS ? (186f, 140f) : (116f, 84f);
    foreach (var player in lobby.Players) _seats.AddChild(Seat(lobby, player, width, picture));
    for (var i = lobby.Players.Count; i < lobby.MaxPlayers; i++) _seats.AddChild(FreeSeat(width, picture));

    var me = lobby[_network.PlayerId]!;
    _syncingTeam = true;
    SelectById(_teamButton, me.TeamId);
    _syncingTeam = false;
    _readyButton.SetPressedNoSignal(me.Ready);
    _readyButton.Text = me.Ready ? "Ready!" : "I'm ready";
    _readyButton.ThemeTypeVariation = me.Ready ? "SuccessButton" : "PrimaryButton";
    _botRow.Visible = IsLobbyHost(lobby) && !lobby.Starting;
    _addBotButton.Disabled = lobby.PlayersCount >= lobby.MaxPlayers;
    _removeBotButton.Visible = lobby.Players.Any(p => p.IsBot);
  }

  private Control Seat(LobbyData lobby, LobbyPlayerData player, float width, float picture) {
    var color = SeatColor(lobby, player);
    var ready = player.Ready || player.IsBot;
    var head = new Medallion(picture, color, PortraitStudio.Head((TribeType)player.Tribe, color)) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
    // The server calls them "Bot (Hard)", and how good they are is written below.
    var name = Ui.Text(player.IsBot ? player.Name.Split(" (")[0] : player.Name, "Strong", align: HorizontalAlignment.Center);
    name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    var note = Ui.Text(player.IsBot ? $"{BotDifficultyLabel(player.BotDifficulty)} bot" : ready ? "Ready" : "Choosing", "Pill", ready ? UiTheme.Success : UiTheme.InkSoft, HorizontalAlignment.Center);
    var seat = Ui.Panel(player.PlayerId == _network.PlayerId ? "InsetMine" : "Inset", Ui.Column(1, Spacer(0f), head, name, note));
    seat.CustomMinimumSize = new Vector2(width, 0f);
    seat.TooltipText = $"{player.Name}, {TribeName(player.Tribe)}";
    if (player.PlayerId == _network.PlayerId && !_tribeButton.Disabled) {
      // The own head is a button too: it is the first thing to try.
      seat.TooltipText += "\nClick to change tribe";
      seat.MouseDefaultCursorShape = CursorShape.PointingHand;
      seat.GuiInput += input => {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) ChooseTribe();
      };
    }
    if (player.TeamId == 0) return seat;
    var team = Ui.Pill($"T{player.TeamId}", BoardRenderer.TeamColor(player.TeamId));
    (team.SizeFlagsHorizontal, team.SizeFlagsVertical) = (SizeFlags.ShrinkEnd, SizeFlags.ShrinkBegin);
    seat.AddChild(team);
    return seat;
  }

  private static Control FreeSeat(float width, float picture) {
    var meeple = Ui.Token("meeple", picture - 14f, UiTheme.PaperEdge);
    meeple.Modulate = new Color(1f, 1f, 1f, 0.55f);
    var seat = Ui.Panel("Inset", Ui.Column(4, Spacer(0f), meeple.Centered(), Ui.Text("Free seat", "Caption", UiTheme.InkFaint, HorizontalAlignment.Center)));
    seat.CustomMinimumSize = new Vector2(width, 0f);
    seat.SelfModulate = new Color(1f, 1f, 1f, 0.5f);
    return seat;
  }

  private void AddBot() {
    if (Room() is not { } lobby) return;
    var tribe = _botTribeButton.GetSelectedId();
    _network.AddBot(lobby.Id, (byte)_botDifficultyButton.GetSelectedId(), tribe < 0 || _botTribeButton.Selected == 0 ? uint.MaxValue : (uint)tribe, (byte)_botTeamButton.GetSelectedId());
  }

  private void RemoveBot() {
    if (Room() is { } lobby && lobby.Players.LastOrDefault(p => p.IsBot) is { } bot) _network.RemoveBot(lobby.Id, bot.PlayerId);
  }

  // Games --------------------------------------------------------------------------------------------------------------

  private void RefreshGames() {
    _openGameRow.Visible = _openGameId != 0;
    Ui.Clear(_gameRows);
    foreach (var id in _network.MyGames.OrderBy(id => id)) {
      var resign = Ui.IconButton("flag", () => PromptResign(id), "Resign");
      var open = Ui.Button("Open", "SmallPrimaryButton", () => OpenGame(id));
      open.CustomMinimumSize = new Vector2(76f, 38f);
      _gameRows.AddChild(Ui.Panel("Inset", Ui.Row(10, Ui.Token("map", 34f), Ui.Text($"Game {id}", "Strong").Sized(18).Grow(), resign, open)));
    }
    if (_gameRows.GetChildCount() == 0) _gameRows.AddChild(Nothing("meeples", "The matches you are playing stay here."));
  }

  private void RefreshActiveGames() {
    Ui.Clear(_activeGameRows);
    foreach (var game in _activeGames.OrderBy(g => g.GameId)) {
      var watch = Ui.Button("Watch", "SmallButton", () => SpectateGame(game.GameId), "eye");
      watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      var note = $"{GameModeName(game.GameMode)}, turn {game.Turn}, {game.AliveCount}/{game.PlayerCount} alive" + (game.SpectatorDelayed ? ", 2 turns late" : "");
      var words = Ui.Column(-1, Ui.Text($"{MapTypeName(game.MapType)} {game.WorldSize}×{game.WorldSize}", "Strong"), Ui.Text(note, "Caption")).Grow();
      foreach (var line in words.GetChildren()) ((Label)line).ClipText = true;
      _activeGameRows.AddChild(Ui.Panel("Inset", Ui.Row(10, words, watch)));
    }
    if (_activeGameRows.GetChildCount() == 0) _activeGameRows.AddChild(Nothing("compass", "No match to watch right now."));
  }

  /// <summary>Something from the table and a few words, where a list is empty.</summary>
  private static Control Nothing(string prop, string text) {
    var picture = Ui.Picture(PortraitStudio.Model("table/" + prop, MyColor), 96f, 96f);
    var words = Ui.Paragraph(text, "Caption", HorizontalAlignment.Center);
    words.CustomMinimumSize = new Vector2(260f, 0f);
    return Ui.Margin(10, 26, 10, 10, Ui.Column(6, picture, words));
  }

  // Leaderboard -----------------------------------------------------------------------------------------------------------

  private Control BuildLeaderboard() {
    _bracket1v1Button = Ui.Toggle("1v1", "TabButton", _ => SelectLeaderboardBracket(BRACKET_1V1));
    _bracketFfaButton = Ui.Toggle("FFA", "TabButton", _ => SelectLeaderboardBracket(BRACKET_FFA));
    _bracketTeamButton = Ui.Toggle("Team", "TabButton", _ => SelectLeaderboardBracket(BRACKET_TEAM));
    _leaderboardStatusLabel = Ui.Text("", "Caption").Grow();
    _leaderboardRows = Ui.Column(6);
    UpdateBracketButtons();
    var titles = Ui.Margin(12, 0, 22, 0, Ui.Row(12, Cell("", 98f), Ui.Text("Player", "Caption").Grow(), Cell("Won / lost", 110f), Cell("Best score", 110f), Cell("Elo", 90f)));
    return Ui.Sheet("Leaderboard", Ui.Column(12,
      Ui.Row(6, _leaderboardStatusLabel, _bracket1v1Button, _bracketFfaButton, _bracketTeamButton), titles, Ui.Scroll(_leaderboardRows).Tall()).Tall());
  }

  private static Label Cell(string text, float width, string variation = "Caption") {
    var cell = Ui.Text(text, variation, align: HorizontalAlignment.Right);
    cell.CustomMinimumSize = new Vector2(width, 0f);
    return cell;
  }

  private void SelectLeaderboardBracket(byte bracket) {
    _leaderboardBracket = bracket;
    UpdateBracketButtons();
    Refresh();
  }

  private void UpdateBracketButtons() {
    _bracket1v1Button.SetPressedNoSignal(_leaderboardBracket == BRACKET_1V1);
    _bracketFfaButton.SetPressedNoSignal(_leaderboardBracket == BRACKET_FFA);
    _bracketTeamButton.SetPressedNoSignal(_leaderboardBracket == BRACKET_TEAM);
  }

  private void OnLeaderboardReceived(LeaderboardPacket packet) {
    if (packet.Bracket != _leaderboardBracket) return;
    Ui.Clear(_leaderboardRows);
    _leaderboardStatusLabel.Text = packet.Entries.Count < 2 ? "" : $"The best {packet.Entries.Count} players";
    if (packet.Entries.Count == 0) _leaderboardRows.AddChild(Nothing("coins", "Nobody has finished a match of this kind against other people yet."));
    for (var i = 0; i < packet.Entries.Count; i++) {
      var entry = packet.Entries[i];
      var tribe = Enum.IsDefined((TribeType)entry.FavoriteTribe) ? (TribeType)entry.FavoriteTribe : TribeType.Imperius;
      var color = TechCatalog.PlayerColor((uint)(i % 16) + 1);
      Control rank = i == 0 ? Ui.Token("trophy", 40f) : Ui.Text($"{i + 1}", "Number", align: HorizontalAlignment.Center);
      rank.CustomMinimumSize = new Vector2(40f, 40f);
      var name = Ui.Text(string.IsNullOrWhiteSpace(entry.Name) ? $"Player {entry.AccountId}" : entry.Name, "Strong").Sized(18).Grow();
      name.ClipText = true;
      var head = new Medallion(46f, color, PortraitStudio.Head(tribe, color));
      var row = Ui.Panel(entry.AccountId == _network.PlayerId ? "InsetMine" : "Inset",
        Ui.Row(12, rank, head, name, Cell($"{entry.Wins} / {entry.Losses}", 110f, "Strong"), Cell($"{entry.HighestScore}", 110f, "Strong"), Cell($"{entry.Elo}", 90f, "Number")));
      row.TooltipText = $"Favorite tribe: {TribeName(entry.FavoriteTribe)}";
      _leaderboardRows.AddChild(row);
    }
  }

  // Profile and history ---------------------------------------------------------------------------------------------------------

  private Control BuildHistory() {
    var numbers = Ui.Column(10);
    Label Stat(string caption, string token) {
      var value = Ui.Text("0", "Number", align: HorizontalAlignment.Right);
      numbers.AddChild(Ui.Panel("Inset", Ui.Row(12, Ui.Token(token, 34f), Ui.Text(caption, "Strong").Grow(), value)));
      return value;
    }
    _elo1v1Label = Stat("1v1 Elo", "sword");
    _eloFfaLabel = Stat("FFA Elo", "crown");
    _eloTeamLabel = Stat("Team Elo", "shield");
    _recordLabel = Stat("Won / lost", "trophy");
    _bestScoreLabel = Stat("Best score", "star");
    var mine = _network.Profile;
    var name = Ui.Text(mine?.Name ?? "", "Title").Grow();
    var server = Ui.Text(mine?.Server.ToString() ?? "", "Caption").Grow();
    (name.ClipText, server.ClipText) = (true, true);
    var logout = Ui.Button("Log out", "QuietButton", () => {
      _network.Logout();
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    }, tooltip: "Next time this profile will need its password");
    logout.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    var profile = Ui.Sheet("Your profile", Ui.Column(12, Ui.Row(14, Ui.Picture(Ui.PieceOf(mine?.Name ?? ""), 64f, 64f), Ui.Column(-2, name, server).Grow()), numbers, logout));
    profile.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    profile.SizeFlagsVertical = SizeFlags.ShrinkBegin;

    _historyStatusLabel = Ui.Text("", "Caption");
    _historyRows = Ui.Column(7);
    return Ui.Row(24, profile, Ui.Sheet("Recent matches", Ui.Column(10, Ui.Scroll(_historyRows).Tall(), _historyStatusLabel).Tall()).Grow());
  }

  private void OnMatchHistoryReceived(MatchHistoryPacket packet) {
    (_elo1v1Label.Text, _eloFfaLabel.Text, _eloTeamLabel.Text) = ($"{packet.Elo1v1}", $"{packet.EloFfa}", $"{packet.EloTeam}");
    (_recordLabel.Text, _bestScoreLabel.Text) = ($"{packet.Wins} / {packet.Losses}", $"{packet.HighestScore}");
    Ui.Clear(_historyRows);
    _historyStatusLabel.Text = "";
    if (packet.Matches.Count == 0) _historyRows.AddChild(Nothing("notebook", "The matches you finish are written here."));
    foreach (var match in packet.Matches) {
      var title = Ui.Text($"{GameModeName(match.GameMode)}, {MapTypeName(match.MapType)} {match.WorldSize}×{match.WorldSize}", "Strong").Sized(18);
      var note = Ui.Text($"{match.Turns} turns" + (string.IsNullOrWhiteSpace(match.Summary) ? "" : $". {match.Summary}"), "Caption");
      (title.ClipText, note.ClipText) = (true, true);
      var row = Ui.Row(14, Ui.Token(match is { IsRanked: true, MyEloDelta: > 0 } ? "trophy" : "map", 38f), Ui.Column(-1, title, note).Grow(),
        match.IsRanked ? Ui.Pill($"{match.MyEloDelta:+0;−0;0} Elo", match.MyEloDelta >= 0 ? UiTheme.Success : UiTheme.Danger) : Ui.Pill("Unranked", UiTheme.InkFaint));
      if (match.HasReplay) {
        var watch = Ui.Button("Watch Replay", "SmallButton", () => {
          _historyStatusLabel.Text = "Loading the replay...";
          _network.RequestMatchReplay(match.GameId);
        }, "film");
        watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(watch);
      }
      _historyRows.AddChild(Ui.Panel("Inset", row));
    }
  }

  // Chat ----------------------------------------------------------------------------------------------------------------------------

  private void OnChatMessage(ChatMessagePacket packet) {
    if (packet.GameId != 0) return;
    var sender = string.IsNullOrWhiteSpace(packet.SenderName) ? $"Player {packet.SenderId}" : packet.SenderName;
    var color = packet.SenderId == _network.PlayerId ? MyColor : TechCatalog.PlayerColor((packet.SenderId % 15) + 2);
    _chatList.AddChild(Ui.Column(-2, Ui.Text(sender, "Strong", UiTheme.OnPaper(color)), Ui.Paragraph(packet.Text)));
    while (_chatList.GetChildCount() > MAX_CHAT_MESSAGES) {
      var oldest = _chatList.GetChild(0);
      _chatList.RemoveChild(oldest);
      oldest.QueueFree();
    }
    if (!_chatPanel.Visible) _chatToggle.Text = $"Chat ({++_unreadChat})";
    Callable.From(ScrollChatToBottom).CallDeferred();
  }

  private void ScrollChatToBottom() {
    if (IsInstanceValid(_chatScroll) && _chatScroll.GetVScrollBar() is { } bar) _chatScroll.ScrollVertical = (int)bar.MaxValue;
  }
}
