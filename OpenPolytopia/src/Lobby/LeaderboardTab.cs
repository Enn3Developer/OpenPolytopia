namespace OpenPolytopia;

using System;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>Who is the best: today, against one other, against many, and in a team.</summary>
internal sealed partial class LeaderboardTab : PanelContainer {
  private const uint LENGTH = 25;
  /// <summary>The last one is after the brackets that the server knows about.</summary>
  private const byte DUEL = 0, CROWD = 1, TEAM = 2, TODAY = 3;
  private const float RECORD = 110f, ELO = 90f;

  private readonly Session _session = Session.Current;
  private readonly (byte Bracket, Button Tab)[] _tabs;
  private readonly VBoxContainer _rows = Ui.Column(6);
  private readonly Control _titles;
  private readonly Label _status = Ui.Text("", "Caption").Grow();
  private byte _bracket = DUEL;

  public LeaderboardTab() {
    // cspell:ignore Ffa
    _tabs = [Tab(TODAY, "Today"), Tab(DUEL, "1v1"), Tab(CROWD, "FFA"), Tab(TEAM, "Team")];
    _titles = Ui.Margin(12, 0, 22, 0, Ui.Row(12, Cell("", 98f), Ui.Text("Player", "Caption").Grow(), Cell("Won / lost", RECORD), Cell("Best score", RECORD), Cell("Elo", ELO)));
    var head = Ui.Row(6, _status);
    foreach (var (_, tab) in _tabs) head.AddChild(tab);
    this.Lay("Leaderboard", Ui.Column(12, head, _titles, Ui.Scroll(_rows).Tall()));
    Mark();
  }

  private (byte, Button) Tab(byte bracket, string name) => (bracket, Ui.Toggle(name, "TabButton", _ => {
    _bracket = bracket;
    Refresh();
  }));

  /// <summary>Everybody who has played the match of the day.</summary>
  public void ChooseToday() => _bracket = TODAY;

  /// <summary>Asks for the ranking on show.</summary>
  public void Refresh() {
    Mark();
    _status.Text = "Loading...";
    if (_bracket == TODAY) _session.RequestDaily();
    else _session.RequestLeaderboard(_bracket, LENGTH);
  }

  private void Mark() {
    _titles.Visible = _bracket != TODAY;
    foreach (var (bracket, tab) in _tabs) tab.SetPressedNoSignal(bracket == _bracket);
  }

  public void Show(LeaderboardPacket board) {
    if (board.Bracket != _bracket) return;
    Ui.Clear(_rows);
    _status.Text = board.Entries.Count < 2 ? "" : $"The best {board.Entries.Count} players";
    if (board.Entries.Count == 0) _rows.AddChild(LobbyParts.Nothing("coins", "Nobody has finished a match of this kind against other people yet."));
    for (var i = 0; i < board.Entries.Count; i++) {
      var entry = board.Entries[i];
      var tribe = Enum.IsDefined((TribeType)entry.FavoriteTribe) ? (TribeType)entry.FavoriteTribe : TribeType.Imperius;
      var color = TechCatalog.SeatColor((uint)(i % 16) + 1);
      _rows.AddChild(Row(entry.AccountId, Rank(i), new Medallion(46f, color, PortraitStudio.Head(tribe, color)), string.IsNullOrWhiteSpace(entry.Name) ? $"Player {entry.AccountId}" : entry.Name,
        Cell($"{entry.Wins} / {entry.Losses}", RECORD, "Strong"), Cell($"{entry.HighestScore}", RECORD, "Strong"), Cell($"{entry.Elo}", ELO, "Number")));
      ((Control)_rows.GetChild(-1)).TooltipText = $"Favorite tribe: {TableWords.TribeOf(entry.FavoriteTribe)}";
    }
  }

  public void Show(DailyPacket today) {
    if (_bracket != TODAY) return;
    Ui.Clear(_rows);
    _status.Text = $"{today.Name}{(today.YesterdayName.Length > 0 ? $". Yesterday the best was {today.YesterdayName}, with {Phrases.Points(today.YesterdayScore)} points" : "")}";
    if (today.Best.Count == 0) {
      _rows.AddChild(LobbyParts.Nothing(DayCalendar.Picture(DateOnly.FromDayNumber(today.Day).Day), $"Nobody has finished \"{today.Name}\" yet. Whoever does is first, at least for a while."));
    }
    for (var i = 0; i < today.Best.Count; i++) {
      var entry = today.Best[i];
      _rows.AddChild(Row(entry.AccountId, Rank(i, hasCup: entry.Score > 0), Ui.Picture(Ui.PieceOf(entry.Name), 46f, 46f), entry.Name,
        Ui.Text(entry.Won ? "Beat the bots" : "", "Caption"), Cell(Phrases.Points(entry.Score), RECORD, "Number")));
    }
  }

  private PanelContainer Row(uint account, Control rank, Control head, string name, params Control[] numbers) {
    var who = Ui.Text(name, "Strong").Sized(18).Grow();
    who.ClipText = true;
    return Ui.Panel(account == _session.PlayerId ? "InsetMine" : "Inset", Ui.Row(12, [rank, head, who, .. numbers]));
  }

  /// <summary>The first one gets a cup.</summary>
  private static Control Rank(int index, bool hasCup = true) {
    Control rank = index == 0 && hasCup ? Ui.Token("trophy", 40f) : Ui.Text($"{index + 1}", "Number", align: HorizontalAlignment.Center);
    rank.CustomMinimumSize = new Vector2(40f, 40f);
    return rank;
  }

  private static Label Cell(string text, float width, string variation = "Caption") {
    var cell = Ui.Text(text, variation, align: HorizontalAlignment.Right);
    cell.CustomMinimumSize = new Vector2(width, 0f);
    return cell;
  }
}
