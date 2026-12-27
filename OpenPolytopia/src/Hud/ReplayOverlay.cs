namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// A finished match played again on the board, move after move, with everybody's cards on the table. It can be stopped,
/// hurried up, and followed from any moment.
/// </summary>
public partial class ReplayOverlay : Control {
  private const float MARGIN = 16f;
  private const float TOP_SHARE = 0.10f;
  private const float BOTTOM_SHARE = 0.15f;
  /// <summary>Seconds that nobody minds to spend on a match that is over: longer ones start faster.</summary>
  private const float PATIENCE = 150f;
  /// <summary>From here on there is no time to read numbers, and no point in hearing noises.</summary>
  private const float BLUR = 8f;
  private const float NEWS_TIME = 2.6f;
  /// <summary>Between somebody who gets there and whatever comes next.</summary>
  private const float BREATH = 0.14f;
  private const ulong BUDGET_USEC = 12_000;

  private static readonly float[] _speeds = [1f, 2f, 4f, 8f, 16f];

  private readonly List<Node> _covered = [];
  private ClientGameState _state = new();
  private MatchReplayPacket _packet = new();
  private IReadOnlyList<ReplayFrame> _frames = [];
  /// <summary>When every frame begins, in seconds at normal speed, and when the last one ends.</summary>
  private float[] _starts = [0f];
  /// <summary>How many frames have been told so far.</summary>
  private int _told;
  /// <summary>How long the last one stays, and how much of that is left.</summary>
  private float _stay, _left;
  private int _speed;
  private bool _playing;
  private int? _wanted;
  private float _newsLeft;

  private bool _built;
  private Node3D? _table;
  private BoardRenderer? _board;
  private IsometricCamera? _camera;
  private MatchStory? _story;
  private Camera3D? _cameraBefore;
  private Control _controls = null!;
  private Label _emptyLabel = null!;
  private Label _turnLabel = null!;
  private PanelContainer _turnPlaque = null!;
  private PanelContainer _news = null!;
  private Label _newsLabel = null!;
  private TextureRect _newsDot = null!;
  private ReplayRace _race = null!;
  private ReplayTimeline _timeline = null!;
  private Button _playButton = null!;
  private Button _speedButton = null!;

  /// <summary>It opens, or it closes: whoever is on the same screen has to make room, or can come back.</summary>
  public event Action<bool>? OnToggled;

  private float Speed => _speeds[_speed];
  private float Length => _starts[^1];

  public override void _Ready() {
    EnsureBuilt();
    SetProcess(Visible);
  }

  // Opening and closing ---------------------------------------------------------------------------------------------

  public void Open(MatchReplayPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);
    EnsureBuilt();
    if (Visible) Close();
    _packet = packet;
    _frames = Replay.Read(packet)?.Frames ?? [];
    _hasLighthouses = _frames.Any(frame => frame.Update.Players.Any(player => player.Lighthouses != 0));
    Introduce();
    _starts = new float[_frames.Count + 1];
    for (var i = 0; i < _frames.Count; i++) _starts[i + 1] = _starts[i] + (i == 0 ? 0f : LengthOf(_frames[i]));
    _speed = Math.Max(0, Array.FindIndex(_speeds, speed => Length / speed <= PATIENCE));
    if (Length / _speeds[^1] > PATIENCE) _speed = _speeds.Length - 1;

    var watchable = _frames.Count > 0;
    _emptyLabel.Visible = !watchable;
    _race.Visible = _controls.Visible = _turnPlaque.Visible = watchable;
    _news.Visible = false;
    Visible = true;
    Cover();
    SetProcess(true);
    if (!watchable) return;

    LayTable();
    _race.Show(_packet.Players);
    _timeline.Show(Samples(), [.. _packet.Players.Select(player => TechCatalog.ColorOf(player.PlayerId, player.Paint))]);
    SetBoard(1);
    _camera!.ShowWholeBoard(TOP_SHARE, BOTTOM_SHARE);
    SetPlaying(_frames.Count > 1);
    ShowSpeed();
  }

  public void Close() {
    if (!Visible) return;
    Visible = false;
    SetProcess(false);
    _playing = false;
    _wanted = null;
    _table?.QueueFree();
    (_table, _board, _camera, _story) = (null, null, null, null);
    Uncover();
  }

  public override void _ExitTree() => _covered.Clear();

  /// <summary>The frames only know what changes: names, tribes, teams and paints come with the replay.</summary>
  private void Introduce() {
    var known = _packet.Players.ToDictionary(player => player.PlayerId);
    foreach (var player in _frames.SelectMany(frame => frame.Update.Players)) {
      if (known.TryGetValue(player.PlayerId, out var meta)) (player.Name, player.Tribe, player.TeamId, player.Paint, player.Kit) = (meta.Name, meta.Tribe, meta.TeamId, meta.Paint, meta.Kit);
    }
  }

  private void LayTable() {
    _state = new ClientGameState();
    _table = new Node3D { Name = "ReplayTable" };
    AddChild(_table);
    _board = new BoardRenderer { Name = "BoardRenderer" };
    _camera = new IsometricCamera { Name = "IsometricCamera", PansWithArrows = false };
    _table.AddChild(_board);
    _table.AddChild(_camera);
    _camera.ConfigureBounds(_packet.GridSize, BoardRenderer.TILE_SIZE);
    _story = new MatchStory(_state, _board);
    _story.OnNews += ShowNews;
    _story.Listen();
    _story.OnShake += (strength, time) => {
      if (Speed < BLUR) _camera?.Shake(strength * 0.7f, time / Speed);
    };
  }

  /// <summary>Everything else on the same screen gets out of the way.</summary>
  private void Cover() {
    _cameraBefore = GetViewport().GetCamera3D();
    foreach (var sibling in GetParent().GetChildren()) {
      if (sibling == this || sibling is not (CanvasItem { Visible: true } or Node3D { Visible: true })) continue;
      _covered.Add(sibling);
      sibling.Set(CanvasItem.PropertyName.Visible, false);
    }
    OnToggled?.Invoke(true);
  }

  private void Uncover() {
    foreach (var sibling in _covered) {
      if (IsInstanceValid(sibling)) sibling.Set(CanvasItem.PropertyName.Visible, true);
    }
    _covered.Clear();
    if (_cameraBefore != null && IsInstanceValid(_cameraBefore)) _cameraBefore.Current = true;
    _cameraBefore = null;
    OnToggled?.Invoke(false);
  }

  // Telling the match -------------------------------------------------------------------------------------------------

  /// <summary>Seconds that a frame needs to be understood.</summary>
  private static float LengthOf(ReplayFrame frame) => frame.Event switch {
    ReplayEvent.Move => BREATH + (0.17f * MatchExtensions.Distance(frame.From, frame.To)),
    ReplayEvent.Fight => 0.65f,
    // Whoever goes needs some time to do it.
    ReplayEvent.Capture => frame.ToPacket(0) is CityCapturedPacket { EliminatedPlayer: not 0 } ? 1.90f : 0.90f,
    ReplayEvent.Elimination => 1.90f,
    ReplayEvent.Research or ReplayEvent.Reward or ReplayEvent.Diplomacy or ReplayEvent.Board => 0.50f,
    ReplayEvent.Build or ReplayEvent.Train or ReplayEvent.Action => 0.36f,
    ReplayEvent.Turn => 0.28f,
    _ => 0.60f,
  };

  public override void _Process(double delta) {
    if (_newsLeft > 0f && (_newsLeft -= (float)delta) < 0.4f) _news.Modulate = new Color(1f, 1f, 1f, Mathf.Max(0f, _newsLeft / 0.4f));
    if (_board == null) return;
    if (_wanted is { } wanted) {
      _wanted = null;
      if (wanted != _told) SetBoard(wanted);
      _left = 0f;
    }
    if (!_playing) return;

    // A board that takes long to refresh slows the match down, and not the whole game.
    _left = Mathf.Max(_left - ((float)delta * Speed), -0.25f * Speed);
    var start = Time.GetTicksUsec();
    while (_left <= 0f && _told < _frames.Count && Time.GetTicksUsec() - start < BUDGET_USEC) {
      _stay = LengthOf(_frames[_told]);
      TellNext();
      // Not everybody walks as fast as wood hops.
      if (_story!.Walk > 0f) _stay = Mathf.Max(_stay, _story.Walk + BREATH);
      _left += _stay;
    }
    _timeline.Moment = Mathf.Lerp(_starts[_told], _starts[Math.Max(0, _told - 1)], _stay > 0f ? Mathf.Clamp(_left / _stay, 0f, 1f) : 0f) / Length;
    if (_told == _frames.Count && _left <= 0f) SetPlaying(false);
  }

  private void TellNext() {
    var frame = _frames[_told++];
    if (Speed <= 2f) MakeNoise(frame);
    if (frame.ToPacket(_packet.GameId) is { } news) {
      _story!.Tell(news);
    }
    else {
      _state.ApplyTurnStarted(new TurnStartedPacket { Turn = frame.Turn, PlayerId = frame.CurrentPlayer, Update = frame.Update });
      _board!.RefreshTiles(_state, frame.Update.Tiles.Select(tile => tile.Index));
      if (frame.Event == ReplayEvent.End) Celebrate(frame.Player);
    }
    ShowStandings(atOnce: false);
  }

  private void Celebrate(uint winner) {
    if (winner == 0) {
      ShowNews("Nobody won", UiTheme.Cream, true);
      return;
    }
    var color = _state.ColorOf(winner);
    ShowNews($"{_story!.PlayerName(winner)} wins the match!", color, true);
    _newsLeft = float.MaxValue;
    _board!.Celebrate(_state, winner);
  }

  private void MakeNoise(ReplayFrame frame) {
    if (SoundManager.Instance is not { } sounds) return;
    switch (frame.Event) {
      case ReplayEvent.Move when _state.IsInside(frame.From) && ModelLibrary.IsNavalUnit(_state.Troops[frame.From].Type): sounds.PlaySplash(); break;
      case ReplayEvent.Move: sounds.PlayMove(); break;
      case ReplayEvent.Fight: sounds.PlayAttack(); break;
      case ReplayEvent.Train: sounds.PlayTrain(); break;
      case ReplayEvent.Research: sounds.PlayTech(); break;
      case ReplayEvent.Capture: sounds.PlayCapture(); break;
    }
  }

  /// <summary>Only where there was some fog is there a lighthouse to find.</summary>
  private bool _hasLighthouses;

  /// <summary>Lays the board as it was after some frames, without telling what happened in between.</summary>
  private void SetBoard(int told) {
    _told = Math.Clamp(told, 1, _frames.Count);
    var cells = _packet.GridSize * _packet.GridSize;
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = _packet.GameId, WorldSize = _packet.GridSize, IsSpectator = true, FogEnabled = _hasLighthouses,
      Tiles = new ulong[cells], Troops = new uint[cells], TileOverlays = new byte[cells], TroopStatuses = new byte[cells], TroopNotes = new uint[cells], BuiltTurns = new uint[cells],
    };
    var players = _packet.Players.ToDictionary(player => player.PlayerId, player => new GamePlayerData {
      PlayerId = player.PlayerId, Name = player.Name, Tribe = player.Tribe, TeamId = player.TeamId, Alive = true, Paint = player.Paint, Kit = player.Kit
    });
    for (var i = 0; i < _told; i++) {
      foreach (var tile in _frames[i].Update.Tiles) {
        (packet.Tiles[tile.Index], packet.Troops[tile.Index], packet.TileOverlays[tile.Index]) = (tile.Tile, tile.Troop, tile.Overlay);
        (packet.TroopStatuses[tile.Index], packet.TroopNotes[tile.Index], packet.BuiltTurns[tile.Index]) = (tile.TroopStatus, tile.TroopNote, tile.BuiltTurn);
      }
      foreach (var player in _frames[i].Update.Players) players[player.PlayerId] = player;
    }
    var last = _frames[_told - 1];
    (packet.Turn, packet.CurrentPlayer, packet.Players) = (last.Turn, last.CurrentPlayer, [.. players.Values]);
    // Nobody is watching with an account of their own: every card is on the table.
    _state.LoadState(packet, uint.MaxValue);
    _board!.Sweep();
    _board.RenderFull(_state);
    _news.Visible = false;
    _timeline.Moment = Length <= 0f ? 1f : _starts[_told] / Length;
    ShowStandings(atOnce: true);
    ShowPlaying();
  }

  /// <summary>The points of everybody at the beginning of each turn, and at the end.</summary>
  private List<ReplayTimeline.Sample> Samples() {
    var samples = new List<ReplayTimeline.Sample>();
    var scores = _packet.Players.ToDictionary(player => player.PlayerId, _ => 0);
    void Take(int frame, uint turn) => samples.Add(new(Length <= 0f ? 0f : _starts[frame] / Length, turn, [.. _packet.Players.Select(player => scores[player.PlayerId])]));
    var turn = 0u;
    for (var i = 0; i < _frames.Count; i++) {
      foreach (var player in _frames[i].Update.Players) scores[player.PlayerId] = player.Alive ? player.Score : 0;
      if (_frames[i].Turn == turn) continue;
      turn = _frames[i].Turn;
      Take(i == 0 ? 0 : i, turn);
    }
    Take(_frames.Count, turn);
    return samples;
  }

  // Controls ------------------------------------------------------------------------------------------------------------

  private void SetPlaying(bool playing) {
    if (playing && _told >= _frames.Count) {
      SetBoard(1);
      _left = 0f;
    }
    _playing = playing && _frames.Count > 1;
    ShowPlaying();
  }

  private void ShowPlaying() {
    var over = _told >= _frames.Count;
    _playButton.Icon = UiTheme.Icon(_playing ? "pause" : over ? "refresh" : "play");
    _playButton.TooltipText = _playing ? "Pause (Space)" : over ? "Watch again (Space)" : "Play (Space)";
    _playButton.Disabled = _frames.Count <= 1;
  }

  private void ShowSpeed() {
    _speedButton.Text = $"{Speed:0}×";
    if (_board != null) _board.Pace = Speed;
    if (_story != null) _story.Silent = Speed > 2f;
  }

  private void ChangeSpeed() {
    _speed = (_speed + 1) % _speeds.Length;
    ShowSpeed();
  }

  private void Seek(int frame) => _wanted = Math.Clamp(frame, 1, _frames.Count);

  private void SeekMoment(float moment) {
    var at = Array.BinarySearch(_starts, moment * Length);
    Seek(at >= 0 ? at : ~at - 1);
  }

  /// <summary>Goes to the beginning of the next turn, or back to the one of this turn, and then to the one before.</summary>
  private void SkipTurn(bool forward) {
    if (_frames.Count == 0) return;
    bool Begins(int i) => i == 0 || _frames[i].Turn != _frames[i - 1].Turn;
    var now = _wanted ?? _told;
    if (forward) {
      for (var i = now; i < _frames.Count; i++) {
        if (!Begins(i)) continue;
        Seek(i + 1);
        return;
      }
      Seek(_frames.Count);
      return;
    }
    for (var i = now - 2; i >= 0; i--) {
      if (!Begins(i)) continue;
      Seek(i + 1);
      return;
    }
    Seek(1);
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
    var last = _frames[^1].Turn;
    _turnLabel.Text = $"Turn {_state.Turn} of {last}";
    _race.Refresh(_state, atOnce);
  }

  private void ShowNews(string news, Color accent, bool loud) {
    if (!loud && Speed > 2f) return;
    _newsLabel.Text = news;
    _newsDot.Modulate = accent;
    _news.Visible = true;
    _news.Modulate = Colors.White;
    _newsLeft = NEWS_TIME;
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    Visible = false;
    MouseFilter = MouseFilterEnum.Ignore;

    _emptyLabel = Ui.Text("This match was not recorded", "OnWood", align: HorizontalAlignment.Center);
    AddChild(_emptyLabel);
    _emptyLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    _race = new ReplayRace();
    AddChild(_race);
    _race.Position = new Vector2(MARGIN, MARGIN);

    _turnLabel = Ui.Text("", "OnWood");
    _turnPlaque = Ui.Plaque("hourglass", _turnLabel);
    Pin(_turnPlaque, LayoutPreset.CenterTop);
    var close = Ui.Button("Close", "FloatButton", Close, "close", "Back to where you were (Esc)");
    close.CustomMinimumSize = new Vector2(0f, 56f);
    Pin(close, LayoutPreset.TopRight);

    _playButton = Ui.Button("", "FloatPrimaryButton", () => SetPlaying(!_playing), "pause");
    _playButton.CustomMinimumSize = new Vector2(64f, 56f);
    _speedButton = Ui.Button("1×", "FloatButton", ChangeSpeed);
    _speedButton.CustomMinimumSize = new Vector2(76f, 50f);
    var back = Ui.Button("", "FloatButton", () => SkipTurn(forward: false), "skip_back", "Previous turn (Left)");
    var next = Ui.Button("", "FloatButton", () => SkipTurn(forward: true), "skip", "Next turn (Right)");
    foreach (var button in (Button[])[back, next]) button.CustomMinimumSize = new Vector2(54f, 50f);
    foreach (var button in (Button[])[back, _playButton, next, _speedButton]) {
      button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      button.IconAlignment = HorizontalAlignment.Center;
    }
    _timeline = new ReplayTimeline();
    _timeline.OnPicked += SeekMoment;

    _newsDot = Ui.Icon("dot", 13f, Colors.White);
    _newsLabel = Ui.Text("", "OnWoodStrong");
    _news = Ui.Panel("HoverTag", Ui.Row(9, _newsDot, _newsLabel)).Centered();
    _news.MouseFilter = MouseFilterEnum.Ignore;
    _controls = Ui.Column(10, _news, Ui.Row(12, back, _playButton, next, _timeline, _speedButton));
    AddChild(_controls);
    _controls.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
    _controls.GrowVertical = GrowDirection.Begin;
    (_controls.OffsetLeft, _controls.OffsetRight, _controls.OffsetTop, _controls.OffsetBottom) = (MARGIN * 2f, -MARGIN * 2f, -MARGIN, -MARGIN);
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
}
