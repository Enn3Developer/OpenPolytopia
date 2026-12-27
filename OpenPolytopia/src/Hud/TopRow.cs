namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common.Gameplay;
using Godot;

/// <summary>
/// What is always on the upper edge: the coins, whose turn it is and how much of it is left, and the way to everything that isn't there all the
/// time.
/// </summary>
internal sealed partial class TopRow : Control {
  /// <summary>When a turn lasts a whole day, the clock only matters towards the end.</summary>
  private const long CLOCK_MATTERS_MS = 3_600_000, HURRY_MS = 30_000;
  private const uint LIVE = 0;
  /// <summary>Letters that can still be read.</summary>
  private const int SMALLEST = 15;

  private readonly Label _stars = Ui.Text("0", "OnWoodNumber"), _income = Ui.Text("+0", "OnWoodStrong", UiTheme.BrassLight).Sized(20);
  private readonly Label _watcherNote = Ui.Text("", "OnWoodCaption");
  private readonly Medallion _head = new(72f, UiTheme.PaperShade);
  private readonly Label _round = Ui.Text("Turn 1", "OnWoodCaption"), _clock = Ui.Text("", "OnWood");
  private readonly Label _unread = Ui.Text("1", "Pill", Colors.White, HorizontalAlignment.Center);
  private readonly PanelContainer _purse, _watching, _overdue, _unreadBadge;
  private readonly HBoxContainer _buttons;
  /// <summary>Whose turn it is, if they need to be called by name.</summary>
  private string? _onTurn;

  /// <summary>Somebody has run out of time, and somebody else doesn't want to wait for them any more.</summary>
  public event Action? SkipPressed, KickPressed;
  public event Action? TechnologiesPressed, MenuPressed, ReactionsPressed;

  internal PanelContainer Plaque { get; }
  internal Label Turn { get; } = Ui.Text("Your turn", "OnWood");
  internal Button Technologies { get; }
  internal Button Reactions { get; }
  /// <summary>What is always better not to cover.</summary>
  internal IEnumerable<Control> Parts => [_purse, Plaque, _buttons];

  public TopRow() {
    MouseFilter = MouseFilterEnum.Ignore;
    _purse = Ui.Plaque("coin", _stars, _income);
    this.Pin(_purse, LayoutPreset.TopLeft);
    _purse.OffsetLeft = _purse.OffsetRight = HudLayout.MARGIN + 8f;

    _watching = Ui.Panel("Plaque", Ui.Row(12, Ui.Token("spyglass", 44f), Ui.Text("SPECTATING", "OnWood"), _watcherNote));
    _watching.Visible = false;
    this.Pin(_watching, LayoutPreset.TopLeft);

    _clock.Visible = false;
    Plaque = Ui.Panel("PaintedPlaque", Ui.Row(12, Ui.Overhang(_head, new Vector2(58f, 44f), new Vector2(-14f, -11f)), Turn, _round, _clock));
    Plaque.MouseFilter = MouseFilterEnum.Ignore;
    Plaque.Centered();
    _overdue = Ui.Panel("Plaque", Ui.Row(10,
      Ui.Token("hourglass", 32f), Ui.Text("Out of time", "OnWoodStrong"),
      Ui.Button("Skip", "SmallPrimaryButton", () => SkipPressed?.Invoke(), tooltip: "Skip their turn"),
      Ui.Button("Kick", "SmallDangerButton", () => KickPressed?.Invoke(), tooltip: "Out of the match")));
    _overdue.Visible = false;
    _overdue.Centered();
    this.Pin(Ui.Column(12, Plaque, _overdue), LayoutPreset.CenterTop);

    Technologies = Ui.TokenButton("Tech", "FloatButton", "book", 36, () => TechnologiesPressed?.Invoke()).TellsKey(Shortcut.Technologies);
    var menu = Ui.Button("Menu", "FloatButton", () => MenuPressed?.Invoke());
    menu.Dress(PortraitStudio.Model("table/compass", UiTheme.Sea, 45f, -62f), 36);
    Reactions = Ui.TokenButton("", "FloatButton", "face_laugh", 34, () => ReactionsPressed?.Invoke()).TellsKey(Shortcut.Token);
    foreach (var button in (Button[])[Reactions, Technologies, menu]) button.CustomMinimumSize = new Vector2(0f, 56f);
    menu.AddChild(_unreadBadge = Badge(_unread));
    _unreadBadge.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
    _unreadBadge.GrowHorizontal = GrowDirection.Begin;
    (_unreadBadge.OffsetLeft, _unreadBadge.OffsetRight, _unreadBadge.OffsetTop, _unreadBadge.OffsetBottom) = (6f, 6f, -7f, -7f);
    this.Pin(_buttons = Ui.Row(10, Reactions, Technologies, menu), LayoutPreset.TopRight);
  }

  /// <summary>Red dot on the corner of the menu while there are messages to read.</summary>
  private static PanelContainer Badge(Label count) {
    var red = new StyleBoxFlat { BgColor = UiTheme.Danger, ContentMarginLeft = 7f, ContentMarginRight = 7f, ContentMarginBottom = 1f };
    (red.CornerDetail, red.ContentMarginTop) = (1, 1f);
    red.SetCornerRadiusAll(7);
    var badge = Ui.Panel("", count);
    badge.AddThemeStyleboxOverride("panel", red);
    (badge.MouseFilter, badge.Visible) = (MouseFilterEnum.Ignore, false);
    return badge;
  }

  public void CountUnread(int messages) => (_unreadBadge.Visible, _unread.Text) = (messages > 0, $"{messages}");

  public void Refresh(ClientGameState state) {
    var me = state.IsSpectator ? null : state.MyPlayer;
    (_purse.Visible, _watching.Visible) = (me != null, me == null);
    _watcherNote.Text = state.SpectatorDelayed ? "two turns behind" : "";
    if (me != null) {
      var income = Economy.Breakdown(state, (int)me.PlayerId);
      _stars.Text = $"{me.Stars}";
      _income.Text = income.Total >= 0 ? $"+{income.Total}" : $"{income.Total}";
      _purse.TooltipText = Describe(income);
    }

    var current = state.CurrentPlayer;
    var color = state.ColorOf(state.CurrentPlayerId);
    var ground = state.Over ? UiTheme.Walnut : UiTheme.Ground(color);
    Plaque.SelfModulate = ground;
    foreach (var label in (Label[])[Turn, _round]) label.Paint(UiTheme.TextOn(ground));
    if (current != null) _head.Portrait = PortraitStudio.Head(Edition.Of(current), color);
    _round.Text = state.MaxTurns > 0 ? $"Turn {state.Turn} of {state.MaxTurns}" : $"Turn {state.Turn}";
    _onTurn = state.Over || state.IsMyTurn ? null : People.NameOf(current);
    Turn.Text = state.Over ? "Game over" : state.IsMyTurn ? "Your turn" : "";
    FitTurn();
  }

  /// <param name="timerMode">How long turns are at this table.</param>
  /// <param name="remainingMs">What is left of this one.</param>
  /// <param name="hasClock">Whether anybody is counting.</param>
  /// <param name="canResolveOverdue">Whether the player may do something about somebody who has run out of time.</param>
  public void ShowClock(uint timerMode, long remainingMs, bool hasClock, bool canResolveOverdue) {
    _overdue.Visible = canResolveOverdue;
    var before = _clock.Visible ? _clock.Text.Length : 0;
    _clock.Visible = hasClock && (timerMode == LIVE || remainingMs < CLOCK_MATTERS_MS);
    var left = TimeSpan.FromMilliseconds(Math.Max(0L, remainingMs));
    _clock.Text = !_clock.Visible ? "" : remainingMs <= 0 ? "Overdue" : left.TotalHours >= 1.0 ? $"{(int)left.TotalHours}h {left.Minutes:D2}m" : $"{left.Minutes}:{left.Seconds:D2}";
    _clock.Paint(remainingMs < HURRY_MS ? UiTheme.BrassLight : UiTheme.Cream);
    // It takes room away from the name next to it.
    if (_clock.Text.Length != before) FitTurn();
  }

  /// <summary>
  /// Long names get smaller, and in the end shorter: there are buttons on the right of the plaque, and the clock must not end up
  /// below them.
  /// </summary>
  private void FitTurn() {
    if (_onTurn is not { } name) {
      Turn.RemoveThemeFontSizeOverride("font_size");
      return;
    }
    const float BETWEEN = 12f;
    var others = Plaque.GetCombinedMinimumSize().X - Turn.GetCombinedMinimumSize().X;
    var room = (2f * ((GetViewportRect().Size.X * 0.5f) + _buttons.OffsetRight - _buttons.GetCombinedMinimumSize().X - BETWEEN)) - others;
    Turn.Fit($"{name}'s turn", room);
    if (Turn.GetThemeFontSize("font_size") >= SMALLEST) return;
    var font = Turn.GetThemeFont("font");
    Turn.Sized(SMALLEST);
    for (var letters = name.Length - 1; letters > 3 && font.GetStringSize(Turn.Text, fontSize: SMALLEST).X > room; letters--)
      Turn.Text = $"{name[..letters].TrimEnd()}…'s turn";
  }

  /// <summary>Where the coins of every turn come from, one line each.</summary>
  private static string Describe(IncomeBreakdown income) {
    var lines = new List<string> { "Coins every turn" };
    foreach (var (name, stars) in ((string, int)[])[
      ("Cities", income.Cities), ("Markets", income.Markets), ("Sanctuaries", income.Sanctuaries), ("Ice bank", income.IceBank),
      ("Embassies", income.Diplomacy), ("Difficulty", income.Bonus),
    ]) {
      if (stars != 0) lines.Add($"{name}: +{stars}");
    }
    if (income.LostToSieges > 0) lines.Add($"Kept by enemies in your cities: {income.LostToSieges}");
    return string.Join("\n", lines);
  }
}
