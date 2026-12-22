namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Animated full-screen modal that plays back compressed match timelapse replays.</summary>
public partial class ReplayOverlay : Control {
  private const int MAX_GRID_SIZE = 64;
  private const int MAX_REPLAY_FRAMES = 4096;
  private const int MAX_DECOMPRESSED_BYTES = 16 * 1024 * 1024;
  private const int DECOMPRESS_BUFFER_SIZE = 16384;
  private const float MAP_WIDTH = 470f;
  private const float STANDINGS_WIDTH = 330f;

  private static readonly float[] SPEED_SECONDS = [1.0f, 0.5f, 0.25f];
  private static readonly string[] SPEED_LABELS = ["1x", "2x", "4x"];

  private sealed record DecodedFrame(uint Turn, byte[] PackedTiles, int[] Scores);

  private sealed record Standing(int PlayerIndex, PanelContainer Row, Label Score, ProgressBar Bar);

  private readonly List<DecodedFrame> _frames = [];
  private readonly List<ReplayPlayerMeta> _players = [];
  private readonly List<Standing> _standings = [];
  private int[] _sortIndices = [];

  private bool _built;
  private bool _playing;
  private bool _syncingScrubber;
  private int _currentFrame;
  private int _speedIndex;
  private double _elapsed;
  private uint _lastTurn;

  private Label _aboutLabel = null!;
  private Label _emptyLabel = null!;
  private Label _turnLabel = null!;
  private ReplayMap _map = null!;
  private VBoxContainer _standingsBox = null!;
  private Button _playPauseButton = null!;
  private Button _speedButton = null!;
  private HSlider _scrubber = null!;

  public override void _Ready() {
    EnsureBuilt();
  }

  public override void _Process(double delta) {
    if (!Visible || !_playing || _frames.Count <= 1) return;

    _elapsed += delta;
    var step = SPEED_SECONDS[_speedIndex];
    if (_elapsed < step) return;

    _elapsed %= step;
    if (_currentFrame < _frames.Count - 1) {
      ShowFrame(_currentFrame + 1);
      if (_currentFrame >= _frames.Count - 1) {
        _playing = false;
        UpdatePlayButton();
      }
    }
    else {
      _playing = false;
      UpdatePlayButton();
    }
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (!Visible) return;
    if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

    if (key.Keycode == Key.Escape) {
      Close();
      GetViewport().SetInputAsHandled();
    }
    else if (key.Keycode == Key.Space && _frames.Count > 1) {
      TogglePlayPause();
      GetViewport().SetInputAsHandled();
    }
  }

  /// <summary>Decompresses and opens the timelapse replay modal for the given packet.</summary>
  public void Open(MatchReplayPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);
    EnsureBuilt();

    _frames.Clear();
    _players.Clear();
    _currentFrame = 0;
    _elapsed = 0.0;
    _speedIndex = 0;
    _speedButton.Text = SPEED_LABELS[_speedIndex];

    if (packet.Players != null) {
      foreach (var player in packet.Players) {
        if (player != null) _players.Add(player);
      }
    }

    var gridSize = packet.GridSize;
    var terrain = packet.StaticTerrain ?? [];
    var decoded = TryDecodeFrames(packet.CompressedFrames, gridSize, terrain.Length, _players.Count, _frames);

    var game = packet.GameId != 0 ? $"Game {packet.GameId}, " : "";
    BuildStandings();

    if (!decoded || _frames.Count == 0) {
      _playing = false;
      _lastTurn = 0;
      _aboutLabel.Text = $"{game}nothing was recorded";
      _emptyLabel.Visible = true;
      _map.Clear();
      _scrubber.Editable = false;
      _syncingScrubber = true;
      _scrubber.MinValue = 0;
      _scrubber.MaxValue = 0;
      _scrubber.Value = 0;
      _syncingScrubber = false;
      _turnLabel.Text = "Turn 0 / 0";
      _playPauseButton.Disabled = true;
      _speedButton.Disabled = true;
      UpdatePlayButton();
      Visible = true;
      return;
    }

    _lastTurn = _frames[^1].Turn;
    _aboutLabel.Text = $"{game}{gridSize}×{gridSize} Map, {_frames.Count} Frames";
    _emptyLabel.Visible = false;
    _map.SetReplay((int)gridSize, terrain, _players);

    _scrubber.Editable = _frames.Count > 1;
    _syncingScrubber = true;
    _scrubber.MinValue = 0;
    _scrubber.MaxValue = Math.Max(0, _frames.Count - 1);
    _scrubber.Value = 0;
    _syncingScrubber = false;

    _playPauseButton.Disabled = _frames.Count <= 1;
    _speedButton.Disabled = _frames.Count <= 1;
    _playing = _frames.Count > 1;
    ShowFrame(0);
    UpdatePlayButton();
    Visible = true;
  }

  /// <summary>Pauses playback and hides the replay modal.</summary>
  public void Close() {
    _playing = false;
    Visible = false;
    if (_built) UpdatePlayButton();
  }

  private static bool TryDecodeFrames(
    byte[]? compressed,
    uint gridSize,
    int terrainLength,
    int playerCount,
    List<DecodedFrame> output) {
    if (compressed == null || compressed.Length == 0) return false;
    if (gridSize == 0 || gridSize > MAX_GRID_SIZE) return false;

    var cells = (int)(gridSize * gridSize);
    if (terrainLength < cells || playerCount < 0) return false;

    try {
      using var input = new MemoryStream(compressed, writable: false);
      using var gzip = new GZipStream(input, CompressionMode.Decompress);
      using var decompressed = new MemoryStream();
      var buffer = new byte[DECOMPRESS_BUFFER_SIZE];
      int total = 0;
      int read;
      while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0) {
        total += read;
        if (total > MAX_DECOMPRESSED_BYTES) return false;
        decompressed.Write(buffer, 0, read);
      }

      decompressed.Position = 0;
      using var reader = new BinaryReader(decompressed);
      if (decompressed.Length < sizeof(uint)) return false;

      var frameCount = reader.ReadUInt32();
      if (frameCount == 0 || frameCount > MAX_REPLAY_FRAMES) return false;

      var bytesPerFrame = (long)sizeof(uint) + cells + ((long)playerCount * sizeof(int));
      if (decompressed.Length - decompressed.Position < bytesPerFrame * frameCount) return false;

      for (var i = 0u; i < frameCount; i++) {
        var turn = reader.ReadUInt32();
        var tiles = reader.ReadBytes(cells);
        if (tiles.Length != cells) return false;

        var scores = new int[playerCount];
        for (var p = 0; p < playerCount; p++) scores[p] = reader.ReadInt32();

        output.Add(new DecodedFrame(turn, tiles, scores));
      }

      return true;
    }
    catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or IOException) {
      return false;
    }
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    Visible = false;
    MouseFilter = MouseFilterEnum.Stop;

    _map = new ReplayMap(MAP_WIDTH) { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    _emptyLabel = Ui.Text("No replay frames available", "Caption", align: HorizontalAlignment.Center);
    _emptyLabel.Visible = false;
    _map.AddChild(_emptyLabel);
    _emptyLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    _standingsBox = Ui.Column(7);
    var standings = Ui.Scroll(_standingsBox);
    standings.CustomMinimumSize = new Vector2(STANDINGS_WIDTH, 320f);

    _playPauseButton = Ui.Button("Pause", "PrimaryButton", TogglePlayPause, "pause", "Space");
    _playPauseButton.CustomMinimumSize = new Vector2(120f, 0f);
    _speedButton = Ui.Button("1x", "Button", CycleSpeed, tooltip: "Speed");
    _speedButton.CustomMinimumSize = new Vector2(62f, 0f);
    _scrubber = new HSlider { MinValue = 0, MaxValue = 0, Step = 1, SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand }.Grow();
    _scrubber.ValueChanged += OnScrubberChanged;
    _turnLabel = Ui.Text("Turn 0 / 0", "Heading", align: HorizontalAlignment.Right);
    _turnLabel.CustomMinimumSize = new Vector2(132f, 0f);

    _aboutLabel = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
    var stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(14,
      Ui.NamePlate(Ui.Text("Match timelapse"), 56f, centered: true, room: 4f),
      _aboutLabel,
      Ui.Row(24, _map, standings),
      Ui.Row(12, _playPauseButton, _speedButton, _scrubber, _turnLabel, Ui.Button("Close", "Button", Close)))), Close);
    stage.Visible = true;
    AddChild(stage);
    stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  private void BuildStandings() {
    Ui.Clear(_standingsBox);
    _standings.Clear();
    _sortIndices = new int[_players.Count];
    for (var i = 0; i < _players.Count; i++) {
      var meta = _players[i];
      var color = TechCatalog.PlayerColor(meta.PlayerId);
      var tribe = Enum.IsDefined((TribeType)meta.Tribe) ? (TribeType)meta.Tribe : TribeType.Imperius;
      var name = Ui.Text(string.IsNullOrWhiteSpace(meta.Name) ? $"Player {meta.PlayerId}" : meta.Name, "Strong").Grow();
      name.ClipText = true;
      var title = Ui.Row(6, name);
      if (meta.TeamId > 0) title.AddChild(Ui.Pill($"T{meta.TeamId}", BoardRenderer.TeamColor((byte)meta.TeamId)));

      // The bar shows the score against the best one.
      var bar = new ProgressBar { MinValue = 0, MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(0f, 9f), MouseFilter = MouseFilterEnum.Ignore };
      var fill = new StyleBoxFlat { BgColor = color, CornerDetail = 1 };
      fill.SetCornerRadiusAll(4);
      bar.AddThemeStyleboxOverride("fill", fill);
      var score = Ui.Text("0", "Number", align: HorizontalAlignment.Right);
      score.CustomMinimumSize = new Vector2(70f, 0f);
      var row = Ui.Panel("Inset", Ui.Row(11, new Medallion(46f, color, PortraitStudio.Head(tribe, color)), Ui.Column(4, title, bar).Grow(), score));
      _standingsBox.AddChild(row);
      _standings.Add(new Standing(i, row, score, bar));
      _sortIndices[i] = i;
    }
  }

  private void ShowFrame(int index) {
    if (_frames.Count == 0) return;
    _currentFrame = Math.Clamp(index, 0, _frames.Count - 1);
    var frame = _frames[_currentFrame];

    _map.SetFrame(frame.PackedTiles);
    _turnLabel.Text = $"Turn {frame.Turn} / {_lastTurn}";

    _syncingScrubber = true;
    _scrubber.Value = _currentFrame;
    _syncingScrubber = false;

    var maxScore = 1;
    for (var i = 0; i < frame.Scores.Length; i++) {
      if (frame.Scores[i] > maxScore) maxScore = frame.Scores[i];
    }

    for (var i = 0; i < _standings.Count; i++) {
      var row = _standings[i];
      var score = row.PlayerIndex < frame.Scores.Length ? frame.Scores[row.PlayerIndex] : 0;
      row.Score.Text = $"{score}";
      row.Bar.MaxValue = maxScore;
      row.Bar.Value = Math.Max(0, score);
      _sortIndices[i] = i;
    }

    // Insertion sort indices by descending score with zero allocations.
    for (var i = 1; i < _sortIndices.Length; i++) {
      var key = _sortIndices[i];
      var keyScore = key < frame.Scores.Length ? frame.Scores[key] : 0;
      var j = i - 1;
      while (j >= 0) {
        var compareIndex = _sortIndices[j];
        var compareScore = compareIndex < frame.Scores.Length ? frame.Scores[compareIndex] : 0;
        if (compareScore >= keyScore) break;
        _sortIndices[j + 1] = compareIndex;
        j--;
      }
      _sortIndices[j + 1] = key;
    }

    for (var slot = 0; slot < _sortIndices.Length; slot++) {
      var row = _standings[_sortIndices[slot]].Row;
      if (row.GetIndex() != slot) _standingsBox.MoveChild(row, slot);
    }
  }

  private void TogglePlayPause() {
    if (_frames.Count <= 1) return;
    if (_playing) {
      _playing = false;
    }
    else {
      if (_currentFrame >= _frames.Count - 1) ShowFrame(0);
      _elapsed = 0.0;
      _playing = true;
    }
    UpdatePlayButton();
  }

  private void CycleSpeed() {
    _speedIndex = (_speedIndex + 1) % SPEED_LABELS.Length;
    _speedButton.Text = SPEED_LABELS[_speedIndex];
    _elapsed = 0.0;
  }

  private void OnScrubberChanged(double value) {
    if (_syncingScrubber || _frames.Count == 0) return;
    _elapsed = 0.0;
    ShowFrame((int)Math.Round(value));
  }

  private void UpdatePlayButton() {
    _playPauseButton.Text = _playing ? "Pause" : "Play";
    _playPauseButton.Icon = UiTheme.Icon(_playing ? "pause" : "play");
  }

  /// <summary>Land of the match, washed with whoever owned it in the frame on show.</summary>
  private sealed partial class ReplayMap : BoardMap {
    private const int OWNER_MASK = 0x1F;
    private const int LEVEL_SHIFT = 5;

    private readonly Dictionary<int, TribeType> _tribes = [];
    private int _size;
    private byte[] _terrain = [];
    private byte[] _frame = [];

    public ReplayMap() : this(MAP_WIDTH) { }
    public ReplayMap(float width) : base(width) { }

    public void Clear() {
      (_size, _terrain, _frame) = (0, [], []);
      Forget();
    }

    public void SetReplay(int size, byte[] terrain, List<ReplayPlayerMeta> players) {
      (_size, _terrain, _frame) = (size, terrain, []);
      _tribes.Clear();
      foreach (var player in players) {
        if (Enum.IsDefined((TribeType)player.Tribe)) _tribes[(int)player.PlayerId] = (TribeType)player.Tribe;
      }
    }

    public void SetFrame(byte[] packedTiles) {
      _frame = packedTiles;
      Lay(_size, (x, y) => new Square(Land(KindAt(x, y), _tribes.TryGetValue(OwnerAt(x, y), out var tribe) ? tribe : null), OwnerAt(x, y)), Towns());
    }

    private TileKind KindAt(int x, int y) => (TileKind)_terrain[(y * _size) + x];
    private byte At(int x, int y) => (y * _size) + x < _frame.Length ? _frame[(y * _size) + x] : (byte)0;
    private int OwnerAt(int x, int y) => At(x, y) & OWNER_MASK;

    private IEnumerable<Mark> Towns() {
      for (var y = 0; y < _size; y++) {
        for (var x = 0; x < _size; x++) {
          var level = At(x, y) >> LEVEL_SHIFT;
          if (level == 0 && KindAt(x, y) != TileKind.Village) continue;
          yield return new Mark(new Vector2I(x, y), TechCatalog.PlayerColor((uint)OwnerAt(x, y)), Town: true, 0.85f + (level * 0.10f));
        }
      }
    }
  }
}
