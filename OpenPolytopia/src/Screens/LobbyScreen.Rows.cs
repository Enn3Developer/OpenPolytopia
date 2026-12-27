namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>What fills the lobby: rows of tables and matches, rankings, past matches and messages.</summary>
public partial class LobbyScreen {
  private const int HEADS_SHOWN = 6;

  private Button _bracket1v1Button = null!, _bracketFfaButton = null!, _bracketTeamButton = null!;
  private VBoxContainer _leaderboardRows = null!, _historyRows = null!;
  private Control _leaderboardTitles = null!;
  private Label _leaderboardStatusLabel = null!, _historyStatusLabel = null!;
  private Label _elo1v1Label = null!, _eloFfaLabel = null!, _eloTeamLabel = null!, _recordLabel = null!, _bestScoreLabel = null!;
  private int _unreadChat, _unreadTalk;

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
        if (_leaderboardBracket == BRACKET_TODAY) _session.RequestDaily();
        else _session.RequestLeaderboard(_leaderboardBracket, 25);
        break;
      case TAB_HISTORY:
        SayOfHistory("Loading...");
        _session.RequestMatchHistory(0, 20);
        _session.Chronicle.RequestMedals(looking: true);
        break;
      default:
        _session.RefreshLobbies();
        AskAboutGames();
        break;
    }
  }

  // Tables --------------------------------------------------------------------------------------------------------

  private void RefreshLobbies() {
    _newMatchButton.Disabled = !_session.Authenticated;
    Ui.Clear(_lobbyRows);
    // One's own first, then the ones where there is somebody to play with.
    foreach (var table in _session.Lobbies.OrderByDescending(l => l[_session.PlayerId] != null).ThenByDescending(IsAnybodyThere).ThenBy(l => l.Id)) _lobbyRows.AddChild(TableRow(table));
    if (_lobbyRows.GetChildCount() == 0) _lobbyRows.AddChild(Nothing("cards", _session.AtHome ? "The bots are ready when you are. Press New match, and they will sit down." : "Nobody has set a table. Press New match: you can play with friends, with bots, or with both."));
    ShowTable(_tableId);
  }

  private static bool IsAnybodyThere(LobbyData table) => table.Players.Any(p => !p.IsBot && p.Online);

  private Control TableRow(LobbyData table) {
    var mine = table[_session.PlayerId] != null;
    var heads = Ui.Row(-9);
    foreach (var player in table.Players.Take(HEADS_SHOWN)) {
      var head = new Medallion(44f, SeatColor(table, player), PortraitStudio.Head(Edition.Of(player), SeatColor(table, player)));
      if (!player.Online) head.Modulate = new Color(1f, 1f, 1f, 0.45f);
      heads.AddChild(head);
    }
    for (var i = table.Players.Count; i < Math.Min(table.MaxPlayers, HEADS_SHOWN); i++) {
      var free = Ui.Token("meeple", 40f, UiTheme.PaperEdge);
      free.Modulate = new Color(1f, 1f, 1f, 0.6f);
      heads.AddChild(free);
    }
    // The names begin at the same place in every row, as far to the left as the fullest table lets them.
    heads.CustomMinimumSize = new Vector2((Math.Min(HEADS_SHOWN, _session.Lobbies.Max(other => Math.Max(other.MaxPlayers, (uint)other.Players.Count))) * 35f) + 9f, 0f);

    var there = IsAnybodyThere(table);
    var title = Ui.Text(table.Name, "Strong").Sized(18);
    // Whose it is doesn't depend on who decides while they are away.
    var owner = table.Players.FirstOrDefault(p => !p.IsBot);
    var note = Ui.Text($"{(owner == null || owner.PlayerId == _session.PlayerId ? "Your" : $"{owner.Name}'s")} table. {MapTypeName(table.MapType)} {table.WorldSize}×{table.WorldSize}, {Rules(table)}{(there ? "" : ". Nobody is there now")}", "Caption");
    foreach (var line in (Label[])[title, note]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    var full = table.PlayersCount >= table.MaxPlayers;
    var button = mine
      ? Ui.Button("Go back", "SmallSuccessButton", () => ShowTable(table.Id))
      : Ui.Button(table.Starting ? "Starting" : full ? "Full" : "Join", "SmallPrimaryButton", () => Join(table));
    button.Disabled = !mine && (full || table.Starting);
    button.CustomMinimumSize = new Vector2(92f, 40f);
    button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    var row = Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Row(16, heads, Ui.Column(-1, title, note).Grow(), Ui.Text($"{table.PlayersCount}/{table.MaxPlayers}", "Number"), button));
    row.TooltipText = $"{note.Text}\n" + string.Join("\n", table.Players.Select(p => $"{NameOf(p)}, {TribeName(p.Tribe)}{(p.Online ? "" : ", away")}"));
    return row;
  }

  /// <summary>Mode and timer, then only what is different from a normal match.</summary>
  private static string Rules(LobbyData table) {
    var rules = new List<string> { GameModeName(table.GameMode), TimerName(table).ToLowerInvariant() };
    if (table.Teams > 0) rules.Add($"{TEAMS.FirstOrDefault(teams => teams.Count == table.Teams).Label?.ToLowerInvariant()} teams");
    if (table.TribeDraftMode == DRAFT_UNIQUE) rules.Add("all different tribes");
    else if (table.TribeDraftMode == DRAFT_MIRROR) rules.Add("the same tribe for all");
    if (!table.FogEnabled) rules.Add("no fog");
    rules.AddRange(NamesOf(table.House).Select(name => name.ToLowerInvariant()));
    if (table.MapSeed != 0) rules.Add($"seed {table.MapSeed}");
    return string.Join(", ", rules);
  }

  private static Color SeatColor(LobbyData table, LobbyPlayerData player) => TechCatalog.ColorOf((uint)table.Players.IndexOf(player) + 1, player.Paint);

  // Games --------------------------------------------------------------------------------------------------------------

  private void RefreshGames() {
    Ui.Clear(_gameRows);
    var games = _session.MyGames.OrderByDescending(IsMyTurn).ThenByDescending(game => game.GameId).ToList();
    foreach (var game in games) {
      var row = GameRow(game);
      _gameRows.AddChild(row);
      if (game.GameId == _callingId && IsMyTurn(game)) {
        Knock(row);
        _callingId = 0;
      }
    }
    var waiting = games.Count(IsMyTurn);
    _myGamesTab.Text = waiting > 0 ? $"Your games ({waiting})" : "Your games";
    if (games.Count == 0) _gameRows.AddChild(Nothing("meeples", "The matches you are playing stay here."));
  }

  /// <summary>The bell rings, and the row of that match knocks as soon as it's up to date.</summary>
  private void OnCalledBack(YourTurnPacket call) {
    _callingId = call.GameId;
    SoundManager.Instance?.PlayYourTurn();
    CallBack();
    Rulebook.Tell(Calls.Of(call, _session.AccountName));
    if (_tableView.Visible) Tell(Calls.Of(call, _session.AccountName));
  }

  private void Knock(Control row) {
    row.Resized += () => row.PivotOffset = row.Size * 0.5f;
    var knocks = row.CreateTween();
    for (var i = 0; i < 3; i++) {
      knocks.TweenProperty(row, "scale", Vector2.One, 0.3).From(new Vector2(1.035f, 1.09f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
      knocks.TweenInterval(0.1);
    }
  }

  private GamePlayerInfo? MeIn(MyGameInfo game) => game.Players.FirstOrDefault(p => p.AccountId == _session.PlayerId);
  /// <summary>At this computer any person is as good as another.</summary>
  private bool IsMyTurn(MyGameInfo game) => game.Players.FirstOrDefault(p => p.PlayerId == game.CurrentPlayer) is { Alive: true, IsBot: false } current && (_session.AtHome || current == MeIn(game));

  /// <summary>A match has the name of its table. It also says who is in it, and whose turn it is.</summary>
  private Control GameRow(MyGameInfo game) {
    var (me, mine) = (MeIn(game), IsMyTurn(game));
    var rival = game.Players.Where(p => p != me).OrderBy(p => p.IsBot).FirstOrDefault() ?? game.Players[0];
    var color = TechCatalog.ColorOf(rival.PlayerId, rival.Paint);
    var head = new Medallion(42f, color, PortraitStudio.Head(Edition.Of(rival), color)) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    var (title, rivals) = (Ui.Text(game.Name, "Strong"), Ui.Text($"With {Opponents(game)}", "Caption"));
    var current = game.Players.FirstOrDefault(p => p.PlayerId == game.CurrentPlayer);
    var note = mine && current != me ? $"{current!.Name}'s turn" : me is not { Alive: true } ? $"You are out, turn {game.Turn}" : $"{(mine ? "Your" : $"{current?.Name}'s")} turn{TimeLeft(game)}";
    var words = Ui.Text(note, "Caption");
    if (mine) words.Paint(UiTheme.OnPaper(UiTheme.Success));
    foreach (var line in (Label[])[title, rivals, words]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    var open = Ui.Button(mine ? "Play" : "Open", mine ? "SmallPrimaryButton" : "SmallButton", () => OpenGame(game.GameId));
    (open.CustomMinimumSize, open.SizeFlagsVertical) = (new Vector2(66f, 38f), SizeFlags.ShrinkCenter);
    var row = Ui.Row(9, head, Ui.Column(-2, rivals, words).Grow());
    if (me is { Alive: true }) row.AddChild(Ui.IconButton("flag", () => PromptResign(game), "Resign"));
    row.AddChild(open);
    var panel = Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Column(1, title, row));
    panel.TooltipText = $"{MapTypeName(game.MapType)} {game.WorldSize}×{game.WorldSize}, {GameModeName(game.GameMode)}, turn {game.Turn}\n{string.Join("\n", game.Players.Select(p => $"{(p == me ? "You" : p.Name)}, {TribeName(p.Tribe)}{(p.Alive ? "" : ", out")}"))}";
    return panel;
  }

  /// <summary>People by name, bots by number.</summary>
  private string Opponents(MyGameInfo game) {
    var others = game.Players.Where(p => p.AccountId != _session.PlayerId).ToList();
    var bots = others.Count(p => p.IsBot);
    var names = others.Where(p => !p.IsBot).Select(p => p.Name).ToList();
    if (bots > 0) names.Add(bots == 1 ? "a bot" : $"{bots} bots");
    return List(names);
  }

  private string TimeLeft(MyGameInfo game) => game.TimerMode != TIMER_DAILY || _session.TimeLeft(game) is not { } left ? ""
    : left <= TimeSpan.Zero ? ", out of time" : left.TotalHours >= 1 ? $", {(int)left.TotalHours} h left" : $", {(int)left.TotalMinutes} min left";

  private void RefreshActiveGames() {
    Ui.Clear(_activeGameRows);
    foreach (var game in _activeGames.OrderBy(g => g.GameId)) {
      var watch = Ui.Button("Watch", "SmallButton", () => OpenGame(game.GameId, spectate: true), "eye");
      watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      var note = $"{GameModeName(game.GameMode)}, turn {game.Turn}, {game.AliveCount}/{game.PlayerCount} alive" + (game.SpectatorDelayed ? ", 2 turns late" : "");
      var (title, words) = (Ui.Text(game.Name, "Strong"), Ui.Text(note, "Caption"));
      foreach (var line in (Label[])[title, words]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
      var row = Ui.Panel("Inset", Ui.Column(0, title, Ui.Row(10, words.Grow(), watch)));
      row.TooltipText = $"{game.Name}\n{MapTypeName(game.MapType)} {game.WorldSize}×{game.WorldSize}";
      _activeGameRows.AddChild(row);
    }
    if (_activeGameRows.GetChildCount() == 0) _activeGameRows.AddChild(Nothing("compass", "No match to watch right now."));
  }

  /// <summary>Something from the table and a few words, where a list is empty.</summary>
  private static Control Nothing(string prop, string text) => Nothing(PortraitStudio.Model("table/" + prop, MyColor), text);

  private static Control Nothing(Texture2D thing, string text) {
    var picture = Ui.Picture(thing, 96f, 96f);
    var words = Ui.Paragraph(text, "Caption", HorizontalAlignment.Center);
    words.CustomMinimumSize = new Vector2(260f, 0f);
    return Ui.Margin(10, 26, 10, 10, Ui.Column(6, picture, words));
  }

  // Leaderboard -----------------------------------------------------------------------------------------------------------

  private Control BuildLeaderboard() {
    _bracketTodayButton = Ui.Toggle("Today", "TabButton", _ => SelectLeaderboardBracket(BRACKET_TODAY));
    _bracket1v1Button = Ui.Toggle("1v1", "TabButton", _ => SelectLeaderboardBracket(BRACKET_1V1));
    _bracketFfaButton = Ui.Toggle("FFA", "TabButton", _ => SelectLeaderboardBracket(BRACKET_FFA));
    _bracketTeamButton = Ui.Toggle("Team", "TabButton", _ => SelectLeaderboardBracket(BRACKET_TEAM));
    _leaderboardStatusLabel = Ui.Text("", "Caption").Grow();
    _leaderboardRows = Ui.Column(6);
    _leaderboardTitles = Ui.Margin(12, 0, 22, 0, Ui.Row(12, Cell("", 98f), Ui.Text("Player", "Caption").Grow(), Cell("Won / lost", 110f), Cell("Best score", 110f), Cell("Elo", 90f)));
    UpdateBracketButtons();
    return Ui.Sheet("Leaderboard", Ui.Column(12,
      Ui.Row(6, _leaderboardStatusLabel, _bracketTodayButton, _bracket1v1Button, _bracketFfaButton, _bracketTeamButton), _leaderboardTitles, Ui.Scroll(_leaderboardRows).Tall()).Tall());
  }

  /// <summary>The first one gets a cup.</summary>
  private static Control Rank(int index, bool cup = true) {
    Control rank = index == 0 && cup ? Ui.Token("trophy", 40f) : Ui.Text($"{index + 1}", "Number", align: HorizontalAlignment.Center);
    rank.CustomMinimumSize = new Vector2(40f, 40f);
    return rank;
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
    _leaderboardTitles.Visible = _leaderboardBracket != BRACKET_TODAY;
    _bracketTodayButton.SetPressedNoSignal(_leaderboardBracket == BRACKET_TODAY);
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
      var color = TechCatalog.SeatColor((uint)(i % 16) + 1);
      var name = Ui.Text(string.IsNullOrWhiteSpace(entry.Name) ? $"Player {entry.AccountId}" : entry.Name, "Strong").Sized(18).Grow();
      name.ClipText = true;
      var head = new Medallion(46f, color, PortraitStudio.Head(tribe, color));
      var row = Ui.Panel(entry.AccountId == _session.PlayerId ? "InsetMine" : "Inset",
        Ui.Row(12, Rank(i), head, name, Cell($"{entry.Wins} / {entry.Losses}", 110f, "Strong"), Cell($"{entry.HighestScore}", 110f, "Strong"), Cell($"{entry.Elo}", 90f, "Number")));
      row.TooltipText = $"Favorite tribe: {TribeName(entry.FavoriteTribe)}";
      _leaderboardRows.AddChild(row);
    }
  }

  // Profile and history ---------------------------------------------------------------------------------------------------------

  private Control BuildHistory() {
    var numbers = Ui.Column(10);
    Label Stat(string caption, string token, bool counts = true) {
      var value = Ui.Text("0", "Number", align: HorizontalAlignment.Right);
      var row = Ui.Panel("Inset", Ui.Row(12, Ui.Token(token, 34f), Ui.Text(caption, "Strong").Grow(), value));
      row.Visible = counts;
      numbers.AddChild(row);
      return value;
    }
    // Between people in the same room nobody keeps a ranking, and nobody needs a password.
    var away = !_session.AtHome;
    _elo1v1Label = Stat("1v1 Elo", "sword", away);
    _eloFfaLabel = Stat("FFA Elo", "crown", away);
    _eloTeamLabel = Stat("Team Elo", "shield", away);
    _recordLabel = Stat("Won / lost", "trophy");
    _bestScoreLabel = Stat("Best score", "star");
    _medalsLabel = Stat("Medals", "medal");
    var mine = _session.Profile;
    var name = Ui.Text(mine?.Name ?? "", "Title").Grow();
    var server = Ui.Text(mine?.Server.ToString() ?? "", "Caption").Grow();
    (name.ClipText, server.ClipText) = (true, true);
    var logout = Ui.Button("Log out", "QuietButton", () => {
      _session.Logout();
      GetTree().ChangeSceneToFile("res://src/Screens/StartScreen.tscn");
    }, tooltip: "It will ask for the password");
    (logout.SizeFlagsHorizontal, logout.Visible) = (SizeFlags.ShrinkBegin, away);
    var profile = Ui.Sheet("Your profile", Ui.Column(12, Ui.Row(14, Ui.Picture(Ui.PieceOf(mine?.Name ?? ""), 64f, 64f), Ui.Column(-2, name, server).Grow()), numbers, logout));
    profile.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    profile.SizeFlagsVertical = SizeFlags.ShrinkBegin;

    _historyStatusLabel = Ui.Text("", "Caption");
    _historyRows = Ui.Column(7);
    return Ui.Row(24, profile, UnderTheShelf(Ui.Sheet("Recent matches", Ui.Column(10, Ui.Scroll(_historyRows).Tall(), _historyStatusLabel).Tall())));
  }

  private void OnMatchHistoryReceived(MatchHistoryPacket packet) {
    (_elo1v1Label.Text, _eloFfaLabel.Text, _eloTeamLabel.Text) = ($"{packet.Elo1v1}", $"{packet.EloFfa}", $"{packet.EloTeam}");
    (_recordLabel.Text, _bestScoreLabel.Text) = ($"{packet.Wins} / {packet.Losses}", $"{packet.HighestScore}");
    Ui.Clear(_historyRows);
    SayOfHistory("");
    if (packet.Matches.Count == 0) _historyRows.AddChild(Nothing("notebook", "The matches you finish are written here."));
    foreach (var match in packet.Matches) {
      var rules = $"{GameModeName(match.GameMode)}, {MapTypeName(match.MapType)} {match.WorldSize}×{match.WorldSize}";
      var title = Ui.Text(match.Name.Length > 0 ? match.Name : rules, "Strong").Sized(18);
      var note = Ui.Text((match.Name.Length > 0 ? $"{rules}, " : "") + $"{match.Turns} turn{(match.Turns == 1 ? "" : "s")}" + (string.IsNullOrWhiteSpace(match.Summary) ? "" : $". {match.Summary}"), "Caption");
      foreach (var line in (Label[])[title, note]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
      note.TooltipText = match.Summary;
      note.MouseFilter = MouseFilterEnum.Pass;
      var row = Ui.Row(14, Ui.Token(match is { IsRanked: true, MyEloDelta: > 0 } ? "trophy" : "map", 38f), Ui.Column(-1, title, note).Grow());
      if (match.IsRanked) row.AddChild(Ui.Pill($"{match.MyEloDelta:+0;−0;0} Elo", match.MyEloDelta >= 0 ? UiTheme.Success : UiTheme.Danger));
      else if (!_session.AtHome) row.AddChild(Ui.Pill("Unranked", UiTheme.InkFaint));
      if (match.HasReplay) {
        var watch = Ui.Button("Watch Replay", "SmallButton", () => {
          SayOfHistory("Loading the replay...");
          _session.RequestMatchReplay(match.GameId);
        }, "film");
        watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(watch);
      }
      _historyRows.AddChild(Ui.Panel("Inset", row));
    }
  }

  // Chat ----------------------------------------------------------------------------------------------------------------------------

  private void OnChatMessage(ChatMessagePacket packet) {
    var talk = packet.LobbyId != 0;
    if (packet.GameId != 0 || (talk && packet.LobbyId != _tableId)) return;
    var list = talk ? _talkList : _chatList;
    list.AddChild(Message(packet));
    Forget(list);
    if (packet.SenderId != _session.PlayerId && !(_chatPanel.Visible && list.Visible)) {
      if (talk) _unreadTalk++;
      else _unreadChat++;
      if (talk) SoundManager.Instance?.PlaySelect();
    }
    ShowUnread();
    Callable.From(ScrollChatToEnd).CallDeferred();
  }

  private Control Message(ChatMessagePacket packet) {
    var sender = string.IsNullOrWhiteSpace(packet.SenderName) ? $"Player {packet.SenderId}" : packet.SenderName;
    var color = Table() is { } table && table[packet.SenderId] is { } seat ? SeatColor(table, seat)
      : packet.SenderId == _session.PlayerId ? MyColor : TechCatalog.SeatColor((packet.SenderId % 15) + 2);
    return Ui.Column(-2, Ui.Text(sender, "Strong", UiTheme.OnPaper(color)), Ui.Paragraph(packet.Text));
  }

  /// <summary>Nobody reads the beginning of a long conversation.</summary>
  private static void Forget(VBoxContainer list) {
    while (list.GetChildCount() > MAX_CHAT_MESSAGES) {
      var oldest = list.GetChild(0);
      list.RemoveChild(oldest);
      oldest.QueueFree();
    }
  }

  private void ScrollChatToEnd() {
    if (IsInstanceValid(_chatScroll) && _chatScroll.GetVScrollBar() is { } bar) _chatScroll.ScrollVertical = (int)bar.MaxValue;
  }
}
