namespace OpenPolytopia;

using System;
using System.Globalization;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>The match of the day: above all the tables, with its own board of scores.</summary>
public partial class Lobby {
  /// <summary>After the brackets that the server knows about.</summary>
  private const byte BRACKET_TODAY = 3;
  /// <summary>What is left for the name of the match, next to how hard it is.</summary>
  private const float TITLE_WIDTH = 330f;
  private const string COPY = "Copy result";
  /// <summary>How long the card waits for somebody to say how the match went. Without that there is less on it.</summary>
  private const double PATIENCE = 2.0;

  private DayCalendar _calendar = null!;
  private Control _daily = null!;
  private Label _dailyTitle = null!, _dailyRules = null!, _dailyNote = null!;
  private Medallion _dailyHead = null!;
  private HBoxContainer _dailyLevel = null!;
  private Button _dailyButton = null!, _dailyBoardButton = null!, _dailyCopyButton = null!, _bracketTodayButton = null!;
  private double _dailyEnds;
  private float _dailyWidth;

  private Control BuildDaily() {
    _calendar = new DayCalendar(Settings.Instance is { LastDay: > 0 } settings ? DateOnly.FromDayNumber(settings.LastDay).Day : DateTime.UtcNow.Day) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    (_dailyTitle, _dailyRules, _dailyNote) = (Ui.Text("", "Title"), Ui.Text("", "Strong"), Ui.Text("", "Caption"));
    foreach (var line in (Label[])[_dailyRules, _dailyNote]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    // Smaller letters are less tall, too, but it's only the width that matters.
    _dailyRules.Resized += () => {
      if (!Mathf.IsEqualApprox(_dailyRules.Size.X, _dailyWidth)) FitDailyRules();
    };
    _dailyHead = new Medallion(92f, UiTheme.PaperShade) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    _dailyLevel = Ui.Row(0);
    _dailyButton = Ui.Button("Play", "PrimaryButton", PlayDaily);
    _dailyBoardButton = Ui.Button("Scores", "SmallButton", () => {
      SelectLeaderboardBracket(BRACKET_TODAY);
      SwitchTab(TAB_LEADERBOARD);
    });
    _dailyCopyButton = Ui.Button(COPY, "SmallButton", CopyDailyResult, tooltip: "A picture for those who weren't there: paste it wherever you like");
    foreach (var button in (Button[])[_dailyButton, _dailyBoardButton, _dailyCopyButton]) button.CustomMinimumSize = new Vector2(112f, 0f);
    var buttons = Ui.Column(6, _dailyButton, _dailyBoardButton, _dailyCopyButton);
    buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    var words = Ui.Column(-1, Ui.Row(12, _dailyTitle, _dailyLevel), _dailyRules, _dailyNote).Grow();
    words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    _daily = Ui.Sheet("Today's match", Ui.Row(16, _dailyHead, words, _calendar, buttons));
    _daily.Visible = false;
    var clock = new Timer { WaitTime = 30.0, Autostart = true };
    clock.Timeout += () => {
      if (_daily.Visible && Time.GetTicksMsec() / 1000.0 > _dailyEnds) _network.RequestDaily();
      else ShowDailyNote();
    };
    AddChild(clock);
    return _daily;
  }

  /// <summary>Some tribes and some lands have longer names than others, and some windows are smaller.</summary>
  private void FitDailyRules() {
    _dailyWidth = _dailyRules.Size.X;
    if (_dailyWidth > 0f) _dailyRules.Fit(_dailyRules.Text, _dailyWidth);
  }

  private void PlayDaily() {
    _dailyButton.Disabled = true;
    _network.PlayDaily();
  }

  private void OnDailyReady(DailyReadyPacket packet) {
    if (packet.GameId != 0) OpenGame(packet.GameId);
    else _network.RequestDaily();
  }

  private void OnDaily(DailyPacket today) {
    var date = DateOnly.FromDayNumber(today.Day);
    if (_daily.Visible || Settings.Instance?.LastDay is null or 0) _calendar.Set(date.Day);
    _calendar.Turn(date.Day);
    if (Settings.Instance is { } settings) settings.LastDay = today.Day;
    _daily.Visible = true;
    _dailyEnds = (Time.GetTicksMsec() / 1000.0) + today.SecondsLeft + 1;
    var tribe = (TribeType)today.Tribe;
    _dailyTitle.Fit(today.Name, TITLE_WIDTH);
    _dailyRules.Text = $"As the {TechCatalog.TribeName(tribe)}, on {MapTypeName(today.MapType)} {today.WorldSize}×{today.WorldSize}, {today.Turns} turns";
    FitDailyRules();
    Ui.Clear(_dailyLevel);
    var (level, tone) = LevelOf(today.Difficulty);
    _dailyLevel.AddChild(Ui.Pill(level, tone));
    (_dailyHead.Disc, _dailyHead.Portrait) = (MyColor, PortraitStudio.Head(tribe, MyColor));
    _daily.TooltipText = $"The same match for everybody, and one try each: what counts is the score after {today.Turns} turns.\nMondays are easy, and then it gets harder until Saturday.\nAt the table: {List(today.Rivals.Split(", "))}";
    var played = today.MyPlace > 0;
    (_dailyButton.Visible, _dailyButton.Disabled, _dailyButton.Text) = (!played, false, today.GameId != 0 ? "Go on" : "Play");
    _dailyBoardButton.Visible = !_network.AtHome;
    _dailyCopyButton.Visible = played;
    ShowDailyNote();
    if (_leaderboardBracket == BRACKET_TODAY) ShowDailyBoard(today);
  }

  /// <summary>A result is only half as good without somebody to show it to.</summary>
  private async void CopyDailyResult() {
    if (_network.Daily is not { MyPlace: > 0 } today || _postcard.IsBusy) return;
    _dailyCopyButton.Disabled = true;
    var ending = await _network.AskForEndingAsync(today.MyGame, PATIENCE);
    if (!IsInstanceValid(this) || !IsInsideTree()) return;
    var shared = await _postcard.ShareAsync(new ResultCard.Result(today, _network.AtHome, ending?.Tale));
    if (!IsInstanceValid(this) || !IsInsideTree()) return;
    (_dailyCopyButton.Disabled, _dailyCopyButton.Text) = (false, shared switch { Shared.Picture => "Copied!", Shared.WordsAndFile => "Saved!", Shared.Words => "Words copied", _ => COPY });
    GetTree().CreateTimer(1.6).Timeout += () => { if (IsInstanceValid(this)) _dailyCopyButton.Text = COPY; };
  }

  /// <summary>The same in words, for where there is no way to copy a picture.</summary>
  internal static string DailyResult(DailyPacket today, bool alone) {
    var date = DateOnly.FromDayNumber(today.Day).ToString("d MMMM", CultureInfo.InvariantCulture);
    var place = alone ? "" : $", {Ordinal(today.MyPlace)} of {today.HowMany}";
    var streak = today.Streak > 1 ? $", {today.Streak} days in a row" : "";
    return $"OpenPolytopia, {date}: {today.Name}\nAs the {TechCatalog.TribeName((TribeType)today.Tribe)}, {Points(today.MyScore)} points{place}{streak}";
  }

  private void ShowDailyNote() {
    if (_network.Daily is not { } today) return;
    var left = TimeSpan.FromSeconds(Math.Max(0.0, _dailyEnds - (Time.GetTicksMsec() / 1000.0)));
    var next = left.TotalHours >= 1.5 ? $"{left.TotalHours:0} hours" : $"{Math.Max(1, Math.Ceiling(left.TotalMinutes)):0} minutes";
    var streak = today.Streak > 1 ? $", {today.Streak} days in a row" : "";
    _dailyNote.Text = today.MyPlace > 0
      ? (_network.AtHome ? $"{Points(today.MyScore)} points{streak}" : $"You're {Ordinal(today.MyPlace)} of {today.HowMany} with {Points(today.MyScore)} points{streak}") + $". Another one in {next}"
      : $"Against {List(today.Rivals.Split(", "))}";
  }

  /// <summary>A score as English writes it, whatever the language of the computer.</summary>
  private static string Points(int score) => score.ToString("N0", CultureInfo.InvariantCulture);
  internal static (string Name, Color Tone) LevelOf(byte difficulty) => (BOTS.FirstOrDefault(level => level.Difficulty == difficulty).Label ?? "", difficulty switch {
    1 => UiTheme.Success, 2 => UiTheme.Sea, 3 => UiTheme.Brass, _ => UiTheme.Danger
  });
  internal static string Ordinal(uint place) => $"{place}" + ((place % 100) is >= 11 and <= 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

  private void ShowDailyBoard(DailyPacket today) {
    Ui.Clear(_leaderboardRows);
    _leaderboardStatusLabel.Text = $"{today.Name}{(today.YesterdayName.Length > 0 ? $". Yesterday the best was {today.YesterdayName}, with {Points(today.YesterdayScore)} points" : "")}";
    if (today.Best.Count == 0) _leaderboardRows.AddChild(Nothing(DayCalendar.Picture(DateOnly.FromDayNumber(today.Day).Day), $"Nobody has finished \"{today.Name}\" yet. Whoever does is first, at least for a while."));
    for (var i = 0; i < today.Best.Count; i++) {
      var entry = today.Best[i];
      var name = Ui.Text(entry.Name, "Strong").Sized(18).Grow();
      name.ClipText = true;
      _leaderboardRows.AddChild(Ui.Panel(entry.AccountId == _network.PlayerId ? "InsetMine" : "Inset",
        Ui.Row(12, Rank(i, cup: entry.Score > 0), Ui.Picture(Ui.PieceOf(entry.Name), 46f, 46f), name, Ui.Text(entry.Won ? "Beat the bots" : "", "Caption"), Cell($"{Points(entry.Score)}", 110f, "Number"))));
    }
  }
}
