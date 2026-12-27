namespace OpenPolytopia;

using System;
using System.Globalization;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>The match of the day: above all the tables, with its own board of scores.</summary>
internal sealed partial class DailySheet : PanelContainer {
  /// <summary>What is left for the name of the match, next to how hard it is.</summary>
  private const float TITLE_WIDTH = 330f;
  private const string COPY = "Copy result";
  /// <summary>How long the card waits for somebody to say how the match went. Without that there is less on it.</summary>
  private const double PATIENCE = 2.0;
  /// <summary>Seconds between two looks at the clock, and that the button says what has become of the result.</summary>
  private const double LOOKS = 30.0, SAYS = 1.6;

  private readonly Session _session = Session.Current;
  private readonly Postcard _postcard;
  private readonly DayCalendar _calendar;
  private readonly Label _title = Ui.Text("", "Title"), _note = Ui.Text("", "Caption");
  private readonly Medallion _head = new(92f, UiTheme.PaperShade) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
  private readonly HBoxContainer _level = Ui.Row(0);
  private readonly Button _play, _board, _copy;
  private double _ends;
  private float _width;

  public event Action? BoardPressed;

  internal Label Rules { get; } = Ui.Text("", "Strong");

  private static double Now => Time.GetTicksMsec() / 1000.0;

  public DailySheet(Postcard postcard) {
    _postcard = postcard;
    var lastDay = Settings.Instance is { LastDay: > 0 } settings ? DateOnly.FromDayNumber(settings.LastDay).Day : DateTime.UtcNow.Day;
    _calendar = new DayCalendar(lastDay) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    LobbyParts.Clip(Rules, _note);
    // Smaller letters are less tall, too, but it's only the width that matters.
    Rules.Resized += () => { if (!Mathf.IsEqualApprox(Rules.Size.X, _width)) FitRules(); };
    _play = Ui.Button("Play", "PrimaryButton", () => {
      _play!.Disabled = true;
      _session.PlayDaily();
    });
    _board = Ui.Button("Scores", "SmallButton", () => BoardPressed?.Invoke());
    _copy = Ui.Button(COPY, "SmallButton", CopyResult, tooltip: "As a picture");
    foreach (var button in (Button[])[_play, _board, _copy]) button.CustomMinimumSize = new Vector2(112f, 0f);
    var buttons = Ui.Column(6, _play, _board, _copy);
    buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    var words = Ui.Column(-1, Ui.Row(12, _title, _level), Rules, _note).Grow();
    words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    this.Lay("Today's match", Ui.Row(16, _head, words, _calendar, buttons)).Visible = false;
    var clock = new Timer { WaitTime = LOOKS, Autostart = true };
    clock.Timeout += () => {
      if (Visible && Now > _ends) _session.RequestDaily();
      else ShowNote();
    };
    AddChild(clock);
  }

  public void Show(DailyPacket today) {
    var date = DateOnly.FromDayNumber(today.Day);
    if (Visible || Settings.Instance?.LastDay is null or 0) _calendar.Set(date.Day);
    _calendar.Turn(date.Day);
    if (Settings.Instance is { } settings) settings.LastDay = today.Day;
    (Visible, _ends) = (true, Now + today.SecondsLeft + 1);
    var tribe = (TribeType)today.Tribe;
    _title.Fit(today.Name, TITLE_WIDTH);
    Rules.Text = $"{TribeWords.NameOf(tribe)}, {TableWords.MapOf((MapType)today.MapType, today.WorldSize)}, {today.Turns} turns";
    FitRules();
    Ui.Clear(_level);
    var (level, tone) = TableWords.LevelOf(today.Difficulty);
    _level.AddChild(Ui.Pill(level, tone));
    (_head.Disc, _head.Portrait) = (MySet.Color, PortraitStudio.Head(new Edition(tribe, MySet.Kit), MySet.Color));
    TooltipText = $"One try, {today.Turns} turns\nRivals: {Phrases.List(today.Rivals.Split(", "))}";
    var isPlayed = today.MyPlace > 0;
    (_play.Visible, _play.Disabled, _play.Text) = (!isPlayed, false, today.GameId != 0 ? "Go on" : "Play");
    (_board.Visible, _copy.Visible) = (!_session.AtHome, isPlayed);
    ShowNote();
  }

  /// <summary>Some tribes and some lands have longer names than others, and some windows are smaller.</summary>
  private void FitRules() {
    _width = Rules.Size.X;
    if (_width > 0f) Rules.Fit(Rules.Text, _width);
  }

  private void ShowNote() {
    if (_session.Chronicle.Daily is not { } today) return;
    var left = TimeSpan.FromSeconds(Math.Max(0.0, _ends - Now));
    var next = left.TotalHours >= 1.5 ? $"{left.TotalHours:0} hours" : Phrases.Count(Math.Max(1L, (long)Math.Ceiling(left.TotalMinutes)), "minute");
    var points = $"{Phrases.Points(today.MyScore)} points{StreakOf(today)}";
    _note.Text = today.MyPlace > 0
      ? (_session.AtHome ? points : $"You're {Phrases.Ordinal(today.MyPlace)} of {today.HowMany} with {points}") + $". Next one in {next}"
      : $"Against {Phrases.List(today.Rivals.Split(", "))}";
  }

  private static string StreakOf(DailyPacket today) => today.Streak > 1 ? $", {today.Streak} days in a row" : "";

  /// <summary>A result is only half as good without somebody to show it to.</summary>
  private async void CopyResult() {
    if (_session.Chronicle.Daily is not { MyPlace: > 0 } today || _postcard.IsBusy) return;
    _copy.Disabled = true;
    var ending = await _session.Chronicle.AskForEndingAsync(today.MyGame, GetTree(), PATIENCE);
    if (!IsInstanceValid(this) || !IsInsideTree()) return;
    var shared = await _postcard.ShareAsync(new ResultCard.Result(today, _session.AtHome, ending?.Tale));
    if (!IsInstanceValid(this) || !IsInsideTree()) return;
    (_copy.Disabled, _copy.Text) = (false, shared switch { Shared.Picture => "Copied!", Shared.WordsAndFile => "Saved!", Shared.Words => "Words copied", _ => COPY });
    GetTree().CreateTimer(SAYS).Timeout += () => { if (IsInstanceValid(this)) _copy.Text = COPY; };
  }

  /// <summary>The same in words, for where there is no way to copy a picture.</summary>
  internal static string Describe(DailyPacket today, bool isAlone) {
    var date = DateOnly.FromDayNumber(today.Day).ToString("d MMMM", CultureInfo.InvariantCulture);
    var place = isAlone ? "" : $", {Phrases.Ordinal(today.MyPlace)} of {today.HowMany}";
    return $"OpenPolytopia, {date}: {today.Name}\nAs the {TribeWords.NameOf((TribeType)today.Tribe)}, {Phrases.Points(today.MyScore)} points{place}{StreakOf(today)}";
  }
}
