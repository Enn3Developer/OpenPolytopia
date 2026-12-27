namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// A finished match played again on the board, move after move, with everybody's cards on the table. It can be stopped,
/// hurried up, and followed from any moment.
/// </summary>
public partial class ReplayOverlay : Control {
  private const float MARGIN = 16f;
  /// <summary>How much of the screen the buttons need above and below the board.</summary>
  private const float TOP_SHARE = 0.10f, BOTTOM_SHARE = 0.15f;
  private const float NEWS_TIME = 2.6f, FADE = 0.4f;
  /// <summary>How long it may tell frames before the screen has to be drawn again.</summary>
  private const ulong BUDGET_USEC = 12_000;

  private readonly Label _empty = Ui.Text("This match was not recorded", "OnWood", align: HorizontalAlignment.Center);
  private readonly ReplayRace _race = new() { Position = new Vector2(MARGIN, MARGIN) };
  private readonly ReplayTimeline _timeline = new();
  private readonly Label _turn = Ui.Text("", "OnWood");
  private readonly Label _newsText = Ui.Text("", "OnWoodStrong");
  private readonly TextureRect _newsDot = Ui.Icon("dot", 13f, Colors.White);
  private readonly Button _play, _speed;
  private readonly PanelContainer _turnPlaque, _news;
  private readonly Control _controls;

  private readonly List<Node> _covered = [];
  private Camera3D? _cameraBefore;
  private Film? _film;
  private ReplayTable? _table;
  private bool _playing;
  /// <summary>How many frames somebody wants to have been told: a finger on the strip asks for many of them before the next picture.</summary>
  private int? _wanted;
  private float _newsLeft;

  /// <summary>It opens, or it closes: whoever is on the same screen has to make room, or can come back.</summary>
  public event Action<bool>? OnToggled;

  internal Film? Film => _film;
  internal ReplayTable? Table => _table;
  internal ReplayTimeline Timeline => _timeline;

  public ReplayOverlay() {
    Visible = false;
    MouseFilter = MouseFilterEnum.Ignore;
    this.Cover(_empty);
    AddChild(_race);
    Pin(_turnPlaque = Ui.Plaque("hourglass", _turn), LayoutPreset.CenterTop);
    Pin(Sized(Ui.Button("Close", "FloatButton", Close, "close", "Back to where you were (Esc)"), 0f, 56f), LayoutPreset.TopRight);

    _play = Sized(Ui.Button("", "FloatPrimaryButton", () => SetPlaying(!_playing), "pause"), 64f, 56f);
    _speed = Sized(Ui.Button("1×", "FloatButton", ChangeSpeed), 76f, 50f);
    var back = Sized(Ui.Button("", "FloatButton", () => SkipTurn(forward: false), "skip_back", "Previous turn (Left)"), 54f, 50f);
    var next = Sized(Ui.Button("", "FloatButton", () => SkipTurn(forward: true), "skip", "Next turn (Right)"), 54f, 50f);
    foreach (var button in (Button[])[back, _play, next, _speed]) (button.SizeFlagsVertical, button.IconAlignment) = (SizeFlags.ShrinkCenter, HorizontalAlignment.Center);
    _timeline.OnPicked += moment => _wanted = _film?.At(moment);

    _news = Ui.Panel("HoverTag", Ui.Row(9, _newsDot, _newsText)).Centered();
    _news.MouseFilter = MouseFilterEnum.Ignore;
    AddChild(_controls = Ui.Column(10, _news, Ui.Row(12, back, _play, next, _timeline, _speed)));
    _controls.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
    _controls.GrowVertical = GrowDirection.Begin;
    (_controls.OffsetLeft, _controls.OffsetRight, _controls.OffsetTop, _controls.OffsetBottom) = (MARGIN * 2f, -MARGIN * 2f, -MARGIN, -MARGIN);
  }

  private static Button Sized(Button button, float width, float height) {
    button.CustomMinimumSize = new Vector2(width, height);
    return button;
  }

  /// <summary>Hangs something from the top of the screen.</summary>
  private void Pin(Control control, LayoutPreset corner) {
    AddChild(control);
    control.SetAnchorsAndOffsetsPreset(corner);
    var right = corner == LayoutPreset.TopRight;
    control.GrowHorizontal = right ? GrowDirection.Begin : GrowDirection.Both;
    var x = right ? -MARGIN : 0f;
    (control.OffsetLeft, control.OffsetRight, control.OffsetTop, control.OffsetBottom) = (x, x, MARGIN, MARGIN);
  }

  // Opening and closing ---------------------------------------------------------------------------------------------

  public void Open(MatchReplayPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);
    Close();
    var film = new Film(packet);
    _empty.Visible = film.IsEmpty;
    _race.Visible = _controls.Visible = _turnPlaque.Visible = !film.IsEmpty;
    Visible = true;
    SetProcess(true);
    ClearTheScreen();
    if (film.IsEmpty) return;

    _film = film;
    AddChild(_table = new ReplayTable(packet.GridSize));
    _table.OnNews += ShowNews;
    _race.Show(packet.Players);
    _timeline.Show(film.Scores(), [.. packet.Players.Select(player => Palette.Of(player.PlayerId, player.Paint))]);
    JumpTo(1);
    _table.ShowAll(TOP_SHARE, BOTTOM_SHARE);
    SetPlaying(true);
    ShowSpeed();
  }

  public void Close() {
    if (!Visible) return;
    Visible = false;
    SetProcess(false);
    _table?.QueueFree();
    (_film, _table, _playing, _wanted) = (null, null, false, null);
    foreach (var sibling in _covered.Where(IsInstanceValid)) sibling.Set(CanvasItem.PropertyName.Visible, true);
    _covered.Clear();
    if (_cameraBefore != null && IsInstanceValid(_cameraBefore)) _cameraBefore.Current = true;
    _cameraBefore = null;
    OnToggled?.Invoke(false);
  }

  public override void _Ready() => SetProcess(Visible);
  public override void _ExitTree() => _covered.Clear();

  /// <summary>Everything else on the same screen gets out of the way.</summary>
  private void ClearTheScreen() {
    _cameraBefore = GetViewport().GetCamera3D();
    _covered.AddRange(GetParent().GetChildren().Where(sibling => sibling != this && sibling is CanvasItem { Visible: true } or Node3D { Visible: true }));
    foreach (var sibling in _covered) sibling.Set(CanvasItem.PropertyName.Visible, false);
    OnToggled?.Invoke(true);
  }

  // Telling the match -------------------------------------------------------------------------------------------------

  public override void _Process(double delta) {
    if (_newsLeft > 0f && (_newsLeft -= (float)delta) < FADE) _news.Modulate = new Color(1f, 1f, 1f, Mathf.Max(0f, _newsLeft / FADE));
    if (_film is not { } film || _table is not { } table) return;
    if (_wanted is { } wanted) {
      _wanted = null;
      if (wanted != film.Told) JumpTo(wanted);
    }
    if (!_playing) return;

    film.Pass((float)delta);
    var start = Time.GetTicksUsec();
    while (film.IsDue && Time.GetTicksUsec() - start < BUDGET_USEC) {
      var frame = film.Next();
      table.Tell(frame);
      film.WaitFor(table.Walk);
      if (frame.Event == ReplayEvent.End) Celebrate(frame.Player);
      ShowStandings(atOnce: false);
    }
    _timeline.Moment = film.Moment;
    if (film.IsOver) SetPlaying(false);
  }

  private void JumpTo(int told) {
    if (_film is not { } film) return;
    film.JumpTo(told);
    _table!.Lay(film.Still());
    _news.Visible = false;
    _timeline.Moment = film.Moment;
    ShowStandings(atOnce: true);
    ShowPlaying();
  }

  private void Celebrate(uint winner) {
    if (winner == 0) {
      ShowNews("Nobody won", UiTheme.Cream);
      return;
    }
    ShowNews($"{People.NameOf(_table!.State, winner)} wins the match!", _table.State.ColorOf(winner));
    _newsLeft = float.MaxValue;
    _table.Celebrate(winner);
  }

  // Controls ------------------------------------------------------------------------------------------------------------

  private void SetPlaying(bool playing) {
    if (_film is not { } film) return;
    if (playing && film.IsAtTheEnd) JumpTo(1);
    _playing = playing && film.IsMoving;
    ShowPlaying();
  }

  private void ShowPlaying() {
    var isOver = _film!.IsAtTheEnd;
    _play.Icon = UiTheme.Icon(_playing ? "pause" : isOver ? "refresh" : "play");
    _play.TooltipText = _playing ? "Pause (Space)" : isOver ? "Watch again (Space)" : "Play (Space)";
    _play.Disabled = !_film.IsMoving;
  }

  private void ChangeSpeed() {
    _film?.ChangeSpeed();
    ShowSpeed();
  }

  private void ShowSpeed() {
    if (_film is not { } film) return;
    _speed.Text = $"{film.Speed:0}×";
    _table!.Speed = film.Speed;
  }

  internal void Seek(int told) => _wanted = told;

  private void SkipTurn(bool forward) {
    if (_film is { } film) Seek(film.TurnFrom(_wanted ?? film.Told, forward));
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (!Visible || @event is not InputEventKey { Pressed: true } key) return;
    switch (key.Keycode) {
      case Key.Escape: Close(); break;
      case Key.Space when !key.Echo: SetPlaying(!_playing); break;
      case Key.Left: SkipTurn(forward: false); break;
      case Key.Right: SkipTurn(forward: true); break;
      default: return;
    }
    GetViewport().SetInputAsHandled();
  }

  // On screen --------------------------------------------------------------------------------------------------------------

  private void ShowStandings(bool atOnce) {
    _turn.Text = $"Turn {_table!.State.Turn} of {_film!.LastTurn}";
    _race.Refresh(_table.State, atOnce);
  }

  private void ShowNews(string news, Color accent) =>
    (_newsText.Text, _newsDot.Modulate, _news.Modulate, _news.Visible, _newsLeft) = (news, accent, Colors.White, true, NEWS_TIME);
}
