namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;

/// <summary>How well the server can be reached: it answers, it takes its time, or there is no line at all.</summary>
public enum LineState { Good, Slow, Gone }

/// <summary>
/// The token that goes around the table: whoever ends the turn passes it on. In the meantime it skips the news and tells the bots to hurry, and it
/// asks first when somebody could still do something.
/// </summary>
internal sealed partial class TurnToken : VBoxContainer {
  private const ulong CONFIRM_MS = 3000, HURRY_DELAY_MS = 1500;
  private const int LARGE = 29, SMALL = 22, LONG_WORDS = 9;

  private readonly Control _away = Sign("While you were away"), _slow = Sign("Nothing lost, just a wait");
  private readonly Button _leave;
  private ClientGameState? _state;
  private LineState _line;
  private bool _isConfirming;
  private ulong _confirmUntil;
  /// <summary>From when the bots can be told to hurry; never while it's the player's turn.</summary>
  private ulong _hurryFrom = ulong.MaxValue;
  /// <summary>Whether that's still to come.</summary>
  private bool _isPatient;
  private bool _hasHurried;

  /// <summary>The turn is over, as far as the player is concerned; and whether they are sure of it, although somebody could still do something.</summary>
  public event Action<bool>? Ended;
  public event Action? NewsSkipped, BotsHurried, NextUnitAsked, Left;

  /// <summary>Whether several people are playing at this computer.</summary>
  public bool IsShared { get; set; }
  /// <summary>Units that have been told what to do and are about to do it. Nobody has to worry about them any more.</summary>
  public int UnitsUnderWay { get; set; }
  /// <summary>Whether the player has passed the token on, and the server is about to hear of it.</summary>
  public bool IsEnding { get; set; }

  /// <summary>How well the server can be reached. It can only be seen when something is wrong.</summary>
  public LineState Line {
    get => _line;
    set {
      if (value == _line) return;
      _line = value;
      _slow.Visible = value == LineState.Slow;
      Refresh();
    }
  }

  /// <summary>Whether what happens on the board isn't happening now. Meanwhile there is nothing to press.</summary>
  public bool IsCatchingUp {
    get => _away.Visible;
    set {
      if (value == _away.Visible) return;
      _away.Visible = value;
      Refresh();
    }
  }

  internal Button Token { get; }
  internal Button Next { get; }

  private int UnactedUnits => _state is { IsMyTurn: true } state ? Math.Max(0, state.UnactedUnitCount - UnitsUnderWay) : 0;

  /// <summary>
  /// Whether the player can tell the bots to get on with it: nobody else is waiting to see what they do. Not right after the end
  /// of a turn, or the second click of somebody in a hurry would do it.
  /// </summary>
  private bool CanHurry =>
    _state is { IsMyTurn: false, IsSpectator: false, Over: false, CurrentPlayer.IsBot: true } state && !_hasHurried &&
    Time.GetTicksMsec() >= _hurryFrom && (IsShared || state.Players.All(p => p.IsBot || !p.Alive || p.PlayerId == state.MyPlayerId));

  public TurnToken() {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", 12);
    Next = Ui.Button("Next Unit", "FloatPrimaryButton", () => NextUnitAsked?.Invoke()).TellsKey(Shortcut.NextUnit);
    Token = Ui.Button("End Turn", "TurnButton");
    Token.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    Token.CustomMinimumSize = new Vector2(HudLayout.TURN_TOKEN, HudLayout.TURN_TOKEN - 8f);
    Token.Pressed += Take;
    _leave = Ui.TokenButton("Leave", "FloatButton", "door", 36, () => Left?.Invoke(), "");
    _leave.Visible = false;
    foreach (var part in (Control[])[_away, _slow, Next, Token, _leave]) {
      part.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
      AddChild(part);
    }
    Refresh();
  }

  private static PanelContainer Sign(string words) {
    var sign = Ui.Panel("Plaque", Ui.Row(10, Ui.Token("hourglass", 32f), Ui.Text(words, "OnWoodStrong")));
    sign.Visible = false;
    return sign;
  }

  /// <summary>Some things change without anybody doing something: a question goes away, and there comes a moment in which bots can be told to hurry.</summary>
  public override void _Process(double delta) {
    var now = Time.GetTicksMsec();
    if (_isConfirming && now >= _confirmUntil) _isConfirming = false;
    else if (_isPatient && now >= _hurryFrom) _isPatient = false;
    else return;
    Refresh();
  }

  public void Refresh(ClientGameState state) {
    _state = state;
    _leave.Visible = state.IsSpectator;
    if (state.IsSpectator || UnactedUnits == 0) _isConfirming = false;
    Refresh();
  }

  /// <summary>The same as pressing the token, question included.</summary>
  public void Press() {
    if (!Token.Disabled && Token.Visible) Take();
  }

  /// <summary>Somebody could still do something: one more click, and the turn is over anyway.</summary>
  public void Ask() {
    (_isConfirming, _confirmUntil) = (true, Time.GetTicksMsec() + CONFIRM_MS);
    Refresh();
  }

  private void Take() {
    SoundManager.Instance?.PlayClick();
    if (IsCatchingUp) NewsSkipped?.Invoke();
    else if (CanHurry) {
      _hasHurried = true;
      BotsHurried?.Invoke();
      Refresh();
    }
    else if (UnactedUnits > 0 && !_isConfirming) Ask();
    else {
      var isSure = _isConfirming;
      _isConfirming = false;
      Refresh();
      Ended?.Invoke(isSure);
    }
  }

  private void Refresh() {
    WaitBeforeHurrying();
    var isPlaying = _state is { IsSpectator: false, Over: false };
    var unacted = UnactedUnits;
    Next.Visible = isPlaying && unacted > 0 && !IsCatchingUp && !IsEnding;
    Next.Text = unacted > 0 ? $"Next Unit ({unacted})" : "Next Unit";
    Next.Disabled = unacted == 0;

    var (words, look, isDisabled) = Face(isPlaying, unacted);
    Token.Visible = _state is not { IsSpectator: true };
    (Token.Text, Token.ThemeTypeVariation, Token.Disabled) = (words, look, isDisabled);
    Token.MouseDefaultCursorShape = isDisabled ? CursorShape.Arrow : CursorShape.PointingHand;
    Token.AddThemeFontSizeOverride("font_size", words.Length > LONG_WORDS ? SMALL : LARGE);
    Token.TooltipText = isDisabled ? "" : Shortcuts.NameOf(IsCatchingUp ? Shortcut.NextUnit : Shortcut.EndTurn);
  }

  /// <summary>What it says: plain while pieces can still act, green when everybody is done, red when it asks to confirm.</summary>
  private (string Words, string Look, bool IsDisabled) Face(bool isPlaying, int unacted) => _state switch {
    _ when IsCatchingUp => ("Skip", "TurnButton", false),
    _ when CanHurry => ("Hurry Up", "TurnButton", false),
    { Over: true } => ("Game Over", "TurnButton", true),
    _ when isPlaying && Line == LineState.Gone => ("Rejoining the table...", "TurnButton", true),
    { IsMyTurn: false, IsSpectator: false } => ("Waiting...", "TurnButton", true),
    _ when IsEnding => ("Waiting...", "TurnButton", true),
    _ when _isConfirming => ("Confirm End?", "TurnConfirmButton", !isPlaying),
    _ => ("End Turn", isPlaying && unacted == 0 ? "TurnReadyButton" : "TurnButton", !isPlaying || !_state!.IsMyTurn),
  };

  private void WaitBeforeHurrying() {
    if (_state is { IsMyTurn: true }) (_hurryFrom, _isPatient, _hasHurried) = (ulong.MaxValue, false, false);
    else if (_hurryFrom == ulong.MaxValue) (_hurryFrom, _isPatient) = (Time.GetTicksMsec() + HURRY_DELAY_MS, true);
  }
}
