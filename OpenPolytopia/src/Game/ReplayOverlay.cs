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
  private const float MAP_CANVAS_SIZE = 380f;

  private static readonly float[] SPEED_SECONDS = [1.0f, 0.5f, 0.25f];
  private static readonly string[] SPEED_LABELS = ["1x", "2x", "4x"];

  private static readonly Color BACKDROP_COLOR = new(0.02f, 0.04f, 0.09f, 0.80f);
  private static readonly Color CARD_BG = new(17f / 255f, 24f / 255f, 39f / 255f, 0.98f);
  private static readonly Color PANEL_BG = new(11f / 255f, 18f / 255f, 32f / 255f, 0.96f);
  private static readonly Color BORDER_SLATE = new(51f / 255f, 65f / 255f, 85f / 255f);
  private static readonly Color SKY_BG = new(2f / 255f, 132f / 255f, 199f / 255f);
  private static readonly Color SKY_BORDER = new(56f / 255f, 189f / 255f, 248f / 255f);
  private static readonly Color SLATE_BG = new(30f / 255f, 41f / 255f, 59f / 255f);
  private static readonly Color SLATE_BORDER = new(71f / 255f, 85f / 255f, 105f / 255f);
  private static readonly Color TEXT_LIGHT = new(241f / 255f, 245f / 255f, 249f / 255f);
  private static readonly Color TEXT_SLATE = new(203f / 255f, 213f / 255f, 225f / 255f);
  private static readonly Color TEXT_MUTED = new(148f / 255f, 163f / 255f, 184f / 255f);
  private static readonly Color BAR_TRACK_BG = new(22f / 255f, 32f / 255f, 48f / 255f);

  private sealed record DecodedFrame(uint Turn, byte[] PackedTiles, int[] Scores);

  private sealed class PlayerScoreRow {
    public required int PlayerIndex;
    public required PanelContainer Container;
    public required Label NameLabel;
    public required Label ScoreLabel;
    public required ProgressBar Bar;
  }

  private readonly List<DecodedFrame> _frames = [];
  private readonly List<ReplayPlayerMeta> _players = [];
  private readonly List<PlayerScoreRow> _scoreRows = [];
  private int[] _sortIndices = [];

  private bool _built;
  private bool _playing;
  private bool _syncingScrubber;
  private int _currentFrame;
  private int _speedIndex;
  private double _elapsed;
  private uint _lastTurn;

  private Label _titleLabel = null!;
  private Label _subtitleLabel = null!;
  private Label _emptyLabel = null!;
  private Label _turnLabel = null!;
  private ReplayMapCanvas _mapCanvas = null!;
  private VBoxContainer _scoresBox = null!;
  private Button _playPauseButton = null!;
  private Button _speedButton = null!;
  private HSlider _scrubber = null!;
  private StyleBoxFlat _barTrackStyle = null!;
  private StyleBoxFlat _rowBoxStyle = null!;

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

    _titleLabel.Text = packet.GameId != 0 ? $"Match Timelapse  •  Game {packet.GameId}" : "Match Timelapse";

    RebuildPlayerRows();

    if (!decoded || _frames.Count == 0) {
      _playing = false;
      _lastTurn = 0;
      _subtitleLabel.Text = "Unavailable";
      _emptyLabel.Text = "No replay frames available";
      _emptyLabel.Visible = true;
      _mapCanvas.Clear();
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
    _subtitleLabel.Text = $"{gridSize}×{gridSize} Map  •  {_players.Count} Players  •  {_frames.Count} Frames";
    _emptyLabel.Visible = false;
    _mapCanvas.SetReplay(gridSize, terrain, _players);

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

    _barTrackStyle = MakeBox(BAR_TRACK_BG, BORDER_SLATE, cornerRadius: 4, borderWidth: 1, padX: 0, padY: 0);
    _rowBoxStyle = MakeBox(PANEL_BG, new Color(BORDER_SLATE.R, BORDER_SLATE.G, BORDER_SLATE.B, 0.72f), cornerRadius: 8, borderWidth: 1, padX: 10, padY: 8);

    // Dimmed clickable backdrop
    var backdrop = new ColorRect {
      Color = BACKDROP_COLOR,
      MouseFilter = MouseFilterEnum.Stop,
    };
    AddChild(backdrop);
    backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    backdrop.GuiInput += @event => {
      if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Close();
    };

    var center = new CenterContainer {
      MouseFilter = MouseFilterEnum.Ignore,
    };
    AddChild(center);
    center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var card = new PanelContainer {
      CustomMinimumSize = new Vector2(820, 560),
      MouseFilter = MouseFilterEnum.Stop,
    };
    var cardStyle = MakeBox(CARD_BG, SKY_BORDER.Darkened(0.28f), cornerRadius: 16, borderWidth: 2, padX: 22, padY: 18);
    cardStyle.ShadowColor = new Color(0f, 0f, 0f, 0.65f);
    cardStyle.ShadowSize = 24;
    card.AddThemeStyleboxOverride("panel", cardStyle);
    center.AddChild(card);

    var root = new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    };
    root.AddThemeConstantOverride("separation", 12);
    card.AddChild(root);

    // Header
    var header = new HBoxContainer();
    header.AddThemeConstantOverride("separation", 10);
    root.AddChild(header);

    var titleGroup = new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    titleGroup.AddThemeConstantOverride("separation", 2);
    header.AddChild(titleGroup);

    _titleLabel = new Label { Text = "Match Timelapse" };
    _titleLabel.AddThemeFontSizeOverride("font_size", 22);
    _titleLabel.AddThemeColorOverride("font_color", TEXT_LIGHT);
    titleGroup.AddChild(_titleLabel);

    _subtitleLabel = new Label { Text = "" };
    _subtitleLabel.AddThemeFontSizeOverride("font_size", 12);
    _subtitleLabel.AddThemeColorOverride("font_color", TEXT_MUTED);
    titleGroup.AddChild(_subtitleLabel);

    var headerClose = MakeButton("✕", Close);
    headerClose.CustomMinimumSize = new Vector2(36, 32);
    StyleButton(headerClose, SLATE_BG, SLATE_BORDER);
    header.AddChild(headerClose);

    var divider = new ColorRect {
      Color = new Color(BORDER_SLATE.R, BORDER_SLATE.G, BORDER_SLATE.B, 0.70f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = MouseFilterEnum.Ignore,
    };
    root.AddChild(divider);

    // Main content: left map, right player score bars
    var content = new HBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    };
    content.AddThemeConstantOverride("separation", 18);
    root.AddChild(content);

    var mapFrame = new PanelContainer {
      CustomMinimumSize = new Vector2(MAP_CANVAS_SIZE + 16f, MAP_CANVAS_SIZE + 16f),
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    mapFrame.AddThemeStyleboxOverride("panel", MakeBox(PANEL_BG, BORDER_SLATE, cornerRadius: 12, borderWidth: 1, padX: 8, padY: 8));
    content.AddChild(mapFrame);

    var mapHost = new Control {
      CustomMinimumSize = new Vector2(MAP_CANVAS_SIZE, MAP_CANVAS_SIZE),
      MouseFilter = MouseFilterEnum.Ignore,
    };
    mapFrame.AddChild(mapHost);

    _mapCanvas = new ReplayMapCanvas {
      CustomMinimumSize = new Vector2(MAP_CANVAS_SIZE, MAP_CANVAS_SIZE),
      MouseFilter = MouseFilterEnum.Ignore,
    };
    mapHost.AddChild(_mapCanvas);
    _mapCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    _emptyLabel = new Label {
      Text = "No replay frames available",
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
      Visible = false,
    };
    _emptyLabel.AddThemeFontSizeOverride("font_size", 15);
    _emptyLabel.AddThemeColorOverride("font_color", TEXT_MUTED);
    mapHost.AddChild(_emptyLabel);
    _emptyLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var rightCol = new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    };
    rightCol.AddThemeConstantOverride("separation", 8);
    content.AddChild(rightCol);

    var scoresHeading = new Label { Text = "Score Progression" };
    scoresHeading.AddThemeFontSizeOverride("font_size", 15);
    scoresHeading.AddThemeColorOverride("font_color", TEXT_SLATE);
    rightCol.AddChild(scoresHeading);

    var scoresScroll = new ScrollContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
    };
    rightCol.AddChild(scoresScroll);

    _scoresBox = new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    _scoresBox.AddThemeConstantOverride("separation", 8);
    scoresScroll.AddChild(_scoresBox);

    // Bottom playback bar
    var controlsPanel = new PanelContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    controlsPanel.AddThemeStyleboxOverride("panel", MakeBox(PANEL_BG, BORDER_SLATE, cornerRadius: 10, borderWidth: 1, padX: 12, padY: 10));
    root.AddChild(controlsPanel);

    var controls = new HBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    controls.AddThemeConstantOverride("separation", 10);
    controlsPanel.AddChild(controls);

    _playPauseButton = MakeButton("Pause", TogglePlayPause);
    _playPauseButton.CustomMinimumSize = new Vector2(82, 34);
    StyleButton(_playPauseButton, SKY_BG, SKY_BORDER);
    controls.AddChild(_playPauseButton);

    _speedButton = MakeButton("1x", CycleSpeed);
    _speedButton.CustomMinimumSize = new Vector2(54, 34);
    StyleButton(_speedButton, SLATE_BG, SLATE_BORDER);
    controls.AddChild(_speedButton);

    _scrubber = new HSlider {
      MinValue = 0,
      MaxValue = 0,
      Step = 1,
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    };
    _scrubber.ValueChanged += OnScrubberChanged;
    controls.AddChild(_scrubber);

    _turnLabel = new Label {
      Text = "Turn 0 / 0",
      CustomMinimumSize = new Vector2(106, 0),
      HorizontalAlignment = HorizontalAlignment.Right,
      VerticalAlignment = VerticalAlignment.Center,
    };
    _turnLabel.AddThemeFontSizeOverride("font_size", 13);
    _turnLabel.AddThemeColorOverride("font_color", TEXT_LIGHT);
    controls.AddChild(_turnLabel);

    var closeButton = MakeButton("Close", Close);
    closeButton.CustomMinimumSize = new Vector2(76, 34);
    StyleButton(closeButton, SLATE_BG, SLATE_BORDER);
    controls.AddChild(closeButton);
  }

  private void RebuildPlayerRows() {
    for (var i = _scoresBox.GetChildCount() - 1; i >= 0; i--) {
      var child = _scoresBox.GetChild(i);
      _scoresBox.RemoveChild(child);
      child.QueueFree();
    }
    _scoreRows.Clear();
    _sortIndices = new int[_players.Count];

    for (var i = 0; i < _players.Count; i++) {
      var meta = _players[i];
      var color = TechCatalog.PlayerColor(meta.PlayerId);
      var tribeName = Enum.IsDefined((TribeType)meta.Tribe) ? ((TribeType)meta.Tribe).ToString() : $"Tribe {meta.Tribe}";
      var teamTag = meta.TeamId > 0 ? $" [T{meta.TeamId}]" : "";
      var displayName = string.IsNullOrWhiteSpace(meta.Name) ? $"Player {meta.PlayerId}" : meta.Name;

      var rowPanel = new PanelContainer {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
      };
      rowPanel.AddThemeStyleboxOverride("panel", _rowBoxStyle);
      _scoresBox.AddChild(rowPanel);

      var rowVBox = new VBoxContainer {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
      };
      rowVBox.AddThemeConstantOverride("separation", 5);
      rowPanel.AddChild(rowVBox);

      var topLine = new HBoxContainer {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
      };
      topLine.AddThemeConstantOverride("separation", 8);
      rowVBox.AddChild(topLine);

      var dot = new ColorRect {
        Color = color,
        CustomMinimumSize = new Vector2(12, 12),
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
      };
      topLine.AddChild(dot);

      var nameLabel = new Label {
        Text = $"{displayName}{teamTag}  •  {tribeName}",
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        ClipText = true,
      };
      nameLabel.AddThemeFontSizeOverride("font_size", 13);
      nameLabel.AddThemeColorOverride("font_color", TEXT_LIGHT);
      topLine.AddChild(nameLabel);

      var scoreLabel = new Label {
        Text = "0",
        HorizontalAlignment = HorizontalAlignment.Right,
        CustomMinimumSize = new Vector2(56, 0),
      };
      scoreLabel.AddThemeFontSizeOverride("font_size", 13);
      scoreLabel.AddThemeColorOverride("font_color", TEXT_SLATE);
      topLine.AddChild(scoreLabel);

      var bar = new ProgressBar {
        MinValue = 0,
        MaxValue = 1,
        Value = 0,
        ShowPercentage = false,
        CustomMinimumSize = new Vector2(0, 10),
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        MouseFilter = MouseFilterEnum.Ignore,
      };
      bar.AddThemeStyleboxOverride("background", _barTrackStyle);
      bar.AddThemeStyleboxOverride("fill", MakeBox(color, color.Lightened(0.22f), cornerRadius: 4, borderWidth: 0, padX: 0, padY: 0));
      rowVBox.AddChild(bar);

      _scoreRows.Add(new PlayerScoreRow {
        PlayerIndex = i,
        Container = rowPanel,
        NameLabel = nameLabel,
        ScoreLabel = scoreLabel,
        Bar = bar,
      });
      _sortIndices[i] = i;
    }
  }

  private void ShowFrame(int index) {
    if (_frames.Count == 0) return;
    _currentFrame = Math.Clamp(index, 0, _frames.Count - 1);
    var frame = _frames[_currentFrame];

    _mapCanvas.SetFrame(frame.PackedTiles);
    _turnLabel.Text = $"Turn {frame.Turn} / {_lastTurn}";

    _syncingScrubber = true;
    _scrubber.Value = _currentFrame;
    _syncingScrubber = false;

    var maxScore = 1;
    for (var i = 0; i < frame.Scores.Length; i++) {
      if (frame.Scores[i] > maxScore) maxScore = frame.Scores[i];
    }

    for (var i = 0; i < _scoreRows.Count; i++) {
      var row = _scoreRows[i];
      var score = row.PlayerIndex < frame.Scores.Length ? frame.Scores[row.PlayerIndex] : 0;
      row.ScoreLabel.Text = score.ToString("N0");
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
      var row = _scoreRows[_sortIndices[slot]];
      if (row.Container.GetIndex() != slot) _scoresBox.MoveChild(row.Container, slot);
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
  }

  private static Button MakeButton(string text, Action onPressed) {
    var button = new Button {
      Text = text,
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    };
    button.Pressed += onPressed;
    return button;
  }

  private static void StyleButton(Button button, Color bg, Color border) {
    button.AddThemeFontSizeOverride("font_size", 13);
    button.AddThemeColorOverride("font_color", TEXT_LIGHT);
    button.AddThemeColorOverride("font_hover_color", Colors.White);
    button.AddThemeColorOverride("font_pressed_color", Colors.White);
    button.AddThemeColorOverride("font_disabled_color", TEXT_MUTED);
    button.AddThemeStyleboxOverride("normal", MakeBox(bg, border, cornerRadius: 8, borderWidth: 1, padX: 12, padY: 6));
    button.AddThemeStyleboxOverride("hover", MakeBox(bg.Lightened(0.14f), border.Lightened(0.18f), cornerRadius: 8, borderWidth: 1, padX: 12, padY: 6));
    button.AddThemeStyleboxOverride("pressed", MakeBox(bg.Darkened(0.14f), border, cornerRadius: 8, borderWidth: 1, padX: 12, padY: 6));
    button.AddThemeStyleboxOverride("disabled", MakeBox(bg.Darkened(0.40f), BORDER_SLATE.Darkened(0.25f), cornerRadius: 8, borderWidth: 1, padX: 12, padY: 6));
    button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
  }

  private static StyleBoxFlat MakeBox(Color bg, Color border, int cornerRadius, int borderWidth, float padX, float padY) {
    var style = new StyleBoxFlat {
      BgColor = bg,
      BorderColor = border,
      ContentMarginLeft = padX,
      ContentMarginRight = padX,
      ContentMarginTop = padY,
      ContentMarginBottom = padY,
    };
    style.SetCornerRadiusAll(cornerRadius);
    style.SetBorderWidthAll(borderWidth);
    return style;
  }

  /// <summary>Draws static replay terrain blended with per-frame ownership and city markers with zero per-draw allocations.</summary>
  private sealed partial class ReplayMapCanvas : Control {
    private const float CELL_OVERLAP = 0.35f;

    private static readonly Color BACKING_COLOR = new(0.04f, 0.07f, 0.12f);
    private static readonly Color OCEAN_COLOR = new(0.09f, 0.22f, 0.54f);
    private static readonly Color WATER_COLOR = new(0.17f, 0.58f, 0.80f);
    private static readonly Color FIELD_COLOR = new(0.42f, 0.70f, 0.34f);
    private static readonly Color FOREST_COLOR = new(0.19f, 0.45f, 0.22f);
    private static readonly Color MOUNTAIN_COLOR = new(0.45f, 0.48f, 0.56f);
    private static readonly Color VILLAGE_COLOR = new(0.56f, 0.60f, 0.44f);
    private static readonly Color CITY_RIM_DARK = new(0.05f, 0.08f, 0.14f, 0.92f);
    private static readonly Color CITY_RIM_WHITE = new(0.98f, 0.99f, 1.0f, 0.96f);
    private static readonly Color NEUTRAL_VILLAGE_COLOR = new(0.92f, 0.94f, 0.97f);

    private readonly Color[] _ownerColors = new Color[32];
    private readonly Color[] _ownerBiomeGround = new Color[32];
    private readonly Color[] _ownerBiomeForest = new Color[32];
    private readonly bool[] _ownerHasBiome = new bool[32];

    private uint _gridSize;
    private byte[] _terrain = [];
    private byte[] _frameTiles = [];

    public ReplayMapCanvas() {
      for (var i = 0u; i < 32u; i++) _ownerColors[i] = TechCatalog.PlayerColor(i);
    }

    public void Clear() {
      _gridSize = 0;
      _terrain = [];
      _frameTiles = [];
      QueueRedraw();
    }

    public void SetReplay(uint gridSize, byte[] terrain, List<ReplayPlayerMeta> players) {
      _gridSize = gridSize;
      _terrain = terrain;
      _frameTiles = [];
      Array.Clear(_ownerHasBiome, 0, _ownerHasBiome.Length);
      for (var i = 0; i < players.Count; i++) {
        var meta = players[i];
        if (meta.PlayerId is 0 or >= 32) continue;
        var tribe = Enum.IsDefined((TribeType)meta.Tribe) ? (TribeType)meta.Tribe : TribeType.Imperius;
        _ownerBiomeGround[meta.PlayerId] = TechCatalog.BiomeGroundColor(tribe);
        _ownerBiomeForest[meta.PlayerId] = TechCatalog.BiomeForestColor(tribe);
        _ownerHasBiome[meta.PlayerId] = true;
        _ownerColors[meta.PlayerId] = TechCatalog.PlayerColor(meta.PlayerId);
      }
      QueueRedraw();
    }

    public void SetFrame(byte[] packedTiles) {
      _frameTiles = packedTiles;
      QueueRedraw();
    }

    public override void _Draw() {
      DrawRect(new Rect2(Vector2.Zero, Size), BACKING_COLOR);
      if (_gridSize == 0 || _terrain.Length < _gridSize * _gridSize) return;

      var size = (int)_gridSize;
      var canvasSpan = Math.Min(Size.X, Size.Y);
      var offsetX = (Size.X - canvasSpan) * 0.5f;
      var offsetY = (Size.Y - canvasSpan) * 0.5f;
      var cellSize = canvasSpan / size;
      var halfCell = cellSize * 0.5f;
      var hasFrame = _frameTiles.Length >= size * size;

      for (var y = 0; y < size; y++) {
        var drawY = offsetY + (y * cellSize);
        var rowOffset = y * size;
        for (var x = 0; x < size; x++) {
          var tileIndex = rowOffset + x;
          var kind = (TileKind)_terrain[tileIndex];
          var packed = hasFrame ? _frameTiles[tileIndex] : (byte)0;
          var owner = packed & 0x1F;
          var cityLevel = (packed >> 5) & 0x07;

          var color = kind switch {
            TileKind.Ocean => OCEAN_COLOR,
            TileKind.Water => WATER_COLOR,
            TileKind.Forest => owner != 0 && _ownerHasBiome[owner] ? _ownerBiomeForest[owner] : FOREST_COLOR,
            TileKind.Mountain => MOUNTAIN_COLOR,
            TileKind.Village => owner != 0 && _ownerHasBiome[owner] ? _ownerBiomeGround[owner] : VILLAGE_COLOR,
            _ => owner != 0 && _ownerHasBiome[owner] ? _ownerBiomeGround[owner] : FIELD_COLOR,
          };

          if (owner != 0) {
            var blend = kind is TileKind.Ocean or TileKind.Water ? 0.28f : 0.42f;
            color = color.Lerp(_ownerColors[owner], blend);
          }

          var rect = new Rect2(offsetX + (x * cellSize), drawY, cellSize + CELL_OVERLAP, cellSize + CELL_OVERLAP);
          DrawRect(rect, color);

          if (cityLevel > 0 || kind == TileKind.Village) {
            var center = new Vector2(offsetX + (x * cellSize) + halfCell, drawY + halfCell);
            if (owner == 0) {
              var villageRadius = Mathf.Clamp(cellSize * 0.20f, 1.8f, 4.0f);
              DrawCircle(center, villageRadius + 0.8f, CITY_RIM_DARK);
              DrawCircle(center, villageRadius, NEUTRAL_VILLAGE_COLOR);
            }
            else {
              var levelScale = Math.Max(cityLevel, 1);
              var outerRadius = Mathf.Clamp(cellSize * (0.20f + (levelScale * 0.04f)), 2.5f, cellSize * 0.48f);
              var innerRadius = Math.Max(outerRadius - 1.4f, 1.2f);
              DrawCircle(center, outerRadius, CITY_RIM_WHITE);
              DrawCircle(center, innerRadius, _ownerColors[owner].Lightened(0.18f));
            }
          }
        }
      }
    }
  }
}
