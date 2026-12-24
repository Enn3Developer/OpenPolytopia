namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// All the sound effects, synthesized in memory and played through a few players on the bus of the effects. It is always
/// in the tree, so that menus have sounds too, see <c>project.godot</c>.
/// </summary>
public partial class SoundManager : Node {
  public static SoundManager? Instance { get; private set; }

  private const int SAMPLE_RATE = 22050;
  private const double SAMPLE_DURATION = 1.0 / SAMPLE_RATE;
  private const double TWO_PI = Math.PI * 2.0;
  private const int POOL_SIZE = 8;
  private const int CLIP_COUNT = 22;
  private const double MAX_CLIP_DURATION_SECONDS = 0.92;
  private const double MAX_SAMPLE_SCALE = 32000.0;

  private static readonly StringName _bus = "Effects";

  private enum SoundClip {
    Click = 0,
    Select = 1,
    Move = 2,
    Splash = 3,
    Attack = 4,
    Kill = 5,
    Convert = 6,
    Build = 7,
    Train = 8,
    Tech = 9,
    Capture = 10,
    LevelUp = 11,
    Ruin = 12,
    YourTurn = 13,
    Error = 14,
    Victory = 15,
    Defeat = 16,
    Clink = 17,
    Rustle = 18,
    Breath = 19,
    Ring = 20,
    Page = 21,
  }

  private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[POOL_SIZE];
  private readonly Random _pitchRandom = new();

  private AudioStreamWav[] _clips = [];
  private NetworkNode? _network;
  private int _nextPlayerIndex;

  public override void _EnterTree() => Instance ??= this;

  public override void _Ready() {
    for (var i = 0; i < POOL_SIZE; i++) AddChild(_players[i] = new AudioStreamPlayer { Bus = _bus });
    _clips = SynthesizeAllClips();
  }

  public override void _ExitTree() {
    StopListening();
    if (Instance == this) Instance = null;
  }

  /// <summary>Plays a crisp wooden interface tap.</summary>
  public void PlayClick() => PlayClip(SoundClip.Click, 0.025f);

  /// <summary>Plays wood on wood, from 1 for a good knock to almost nothing.</summary>
  public void PlayKnock(float strength) => PlayClip(SoundClip.Click, 0.06f, Mathf.LinearToDb(strength));

  /// <summary>Plays cups and glasses that touch, from 1 to almost nothing. The smaller they are, the higher.</summary>
  public void PlayClink(float strength, float pitch = 1f) => PlayClip(SoundClip.Clink, 0.03f, Mathf.LinearToDb(strength), pitch);

  /// <summary>Plays paper, straw or needles that are moved, from 1 to almost nothing.</summary>
  public void PlayRustle(float strength) => PlayClip(SoundClip.Rustle, 0.10f, Mathf.LinearToDb(strength));

  /// <summary>Plays a breath that puts out a flame.</summary>
  public void PlayBreath() => PlayClip(SoundClip.Breath, 0.06f);

  /// <summary>Plays the two bells of an alarm clock.</summary>
  public void PlayRing() => PlayClip(SoundClip.Ring, 0f, -5f);

  /// <summary>Plays a soft rising two-tone tile selection pop.</summary>
  public void PlaySelect() => PlayClip(SoundClip.Select, 0.0f);

  /// <summary>Plays a light earthy footstep and brush sound.</summary>
  public void PlayMove() => PlayClip(SoundClip.Move, 0.03f);

  /// <summary>Plays a filtered water splash with rising droplets.</summary>
  public void PlaySplash() => PlayClip(SoundClip.Splash, 0.03f);

  /// <summary>Plays a punchy sword clash and impact thud.</summary>
  public void PlayAttack() => PlayClip(SoundClip.Attack, 0.025f);

  /// <summary>Plays a dramatic low impact paired with a crisp chime.</summary>
  public void PlayKill() => PlayClip(SoundClip.Kill, 0.0f);

  /// <summary>Plays an ethereal shimmering ascending conversion arpeggio.</summary>
  public void PlayConvert() => PlayClip(SoundClip.Convert, 0.0f);

  /// <summary>Plays a warm wooden hammer double tap and confirming chime.</summary>
  public void PlayBuild() => PlayClip(SoundClip.Build, 0.02f);

  /// <summary>Plays a short brassy unit-ready horn call.</summary>
  public void PlayTrain() => PlayClip(SoundClip.Train, 0.0f);

  /// <summary>Plays a bright harmonic discovery arpeggio.</summary>
  public void PlayTech() => PlayClip(SoundClip.Tech, 0.0f);

  /// <summary>Plays a triumphant four-note city capture fanfare.</summary>
  public void PlayCapture() => PlayClip(SoundClip.Capture, 0.0f);

  /// <summary>Plays a joyful upward major-seventh chime.</summary>
  public void PlayLevelUp() => PlayClip(SoundClip.LevelUp, 0.0f);

  /// <summary>Plays a mystical sparkling bell chord.</summary>
  public void PlayRuin() => PlayClip(SoundClip.Ruin, 0.0f);

  /// <summary>Plays a warm turn-ready chime.</summary>
  public void PlayYourTurn() => PlayClip(SoundClip.YourTurn, 0.0f);

  /// <summary>Plays a gentle muted low double thud for invalid actions.</summary>
  public void PlayError() => PlayClip(SoundClip.Error, 0.0f);

  /// <summary>Plays a celebratory victory fanfare.</summary>
  public void PlayVictory() => PlayClip(SoundClip.Victory, 0.0f);

  /// <summary>Plays a solemn descending minor chord.</summary>
  public void PlayDefeat() => PlayClip(SoundClip.Defeat, 0.0f);

  /// <summary>Plays a sheet of paper that is turned over and falls on the others.</summary>
  public void PlayPage() => PlayClip(SoundClip.Page, 0.09f);

  private void PlayClip(SoundClip clip, float pitchJitter, float volume = 0f, float pitch = 1f) {
    if (_clips.Length == 0) return;
    // The first free player, or the one that has been busy for longer.
    var chosen = _nextPlayerIndex;
    for (var i = 0; i < POOL_SIZE; i++) {
      var candidate = (_nextPlayerIndex + i) % POOL_SIZE;
      if (_players[candidate].Playing) continue;
      chosen = candidate;
      break;
    }
    _nextPlayerIndex = (chosen + 1) % POOL_SIZE;

    var player = _players[chosen];
    player.Stream = _clips[(int)clip];
    player.VolumeDb = volume;
    player.PitchScale = pitch * (1f + (((_pitchRandom.NextSingle() * 2f) - 1f) * pitchJitter));
    player.Play();
  }

  /// <summary>Gives a sound to everything that the server tells about the match on screen.</summary>
  public void Listen(NetworkNode network) {
    ArgumentNullException.ThrowIfNull(network);
    StopListening();
    _network = network;
    network.OnTroopMoved += HandleTroopMoved;
    network.OnCombat += HandleCombat;
    network.OnTroopTrained += HandleTroopTrained;
    network.OnTechResearched += HandleTechResearched;
    network.OnBuildingBuilt += HandleBuildingBuilt;
    network.OnCityCaptured += HandleCityCaptured;
    network.OnTurnStarted += HandleTurnStarted;
    network.OnActionResult += HandleActionResult;
  }

  public void StopListening() {
    if (_network is not { } network) return;
    _network = null;
    network.OnTroopMoved -= HandleTroopMoved;
    network.OnCombat -= HandleCombat;
    network.OnTroopTrained -= HandleTroopTrained;
    network.OnTechResearched -= HandleTechResearched;
    network.OnBuildingBuilt -= HandleBuildingBuilt;
    network.OnCityCaptured -= HandleCityCaptured;
    network.OnTurnStarted -= HandleTurnStarted;
    network.OnActionResult -= HandleActionResult;
  }

  private bool IsOtherGame(ulong gameId) =>
    _network != null && _network.ActiveGameId != 0 && gameId != _network.ActiveGameId;

  private uint ResolveMyPlayerId(List<GamePlayerData>? packetPlayers) {
    if (_network == null) return 0;
    var accountId = _network.PlayerId;
    if (accountId == 0) return 0;

    if (packetPlayers != null) {
      for (var index = 0; index < packetPlayers.Count; index++) {
        var player = packetPlayers[index];
        if (player.AccountId == accountId) return player.PlayerId;
      }
    }

    var activePlayers = _network.ActiveGameState?.Players;
    if (activePlayers != null) {
      for (var index = 0; index < activePlayers.Count; index++) {
        var player = activePlayers[index];
        if (player.AccountId == accountId) return player.PlayerId;
      }
    }

    return 0;
  }

  private static bool TryGetTileIndex(Vector2I position, uint worldSize, out uint tileIndex) {
    if (worldSize == 0 || position.X < 0 || position.Y < 0 || position.X >= worldSize || position.Y >= worldSize) {
      tileIndex = 0;
      return false;
    }

    tileIndex = (uint)position.Y * worldSize + (uint)position.X;
    return true;
  }

  private void HandleTroopMoved(TroopMovedPacket packet) {
    if (IsOtherGame(packet.GameId)) return;

    var worldSize = _network?.ActiveGameState?.WorldSize ?? 0;
    var hasFrom = TryGetTileIndex(packet.From, worldSize, out var fromIndex);
    var hasTo = TryGetTileIndex(packet.To, worldSize, out var toIndex);

    var splashed = false;
    var updatedTiles = packet.Update.Tiles;
    for (var index = 0; index < updatedTiles.Count; index++) {
      var update = updatedTiles[index];
      var matches = worldSize == 0
        || (hasFrom && update.Index == fromIndex)
        || (hasTo && update.Index == toIndex);
      if (!matches) continue;

      var tile = new Tile { Raw = update.Tile };
      if (tile.Kind is TileKind.Water or TileKind.Ocean) {
        splashed = true;
        break;
      }
    }

    if (splashed) PlaySplash();
    else PlayMove();
  }

  private void HandleCombat(CombatPacket packet) {
    if (IsOtherGame(packet.GameId)) return;
    if (packet.DefenderKilled || packet.AttackerKilled) PlayKill();
    else if (IsConversion(packet)) PlayConvert();
    else PlayAttack();
  }

  /// <summary>Whether the target has changed sides instead of being hurt.</summary>
  private bool IsConversion(CombatPacket packet) {
    if (!TryGetTileIndex(packet.Target, _network?.ActiveGameState?.WorldSize ?? 0, out var target)) return false;
    foreach (var update in packet.Update.Tiles) {
      if (update.Index == target && new TroopData { Raw = update.Troop } is var troop) return troop.IsValid() && troop.Player == packet.PlayerId;
    }
    return false;
  }

  private void HandleTroopTrained(TroopTrainedPacket packet) {
    if (!IsOtherGame(packet.GameId)) PlayTrain();
  }

  private void HandleTechResearched(TechResearchedPacket packet) {
    if (!IsOtherGame(packet.GameId)) PlayTech();
  }

  private void HandleBuildingBuilt(BuildingBuiltPacket packet) {
    if (!IsOtherGame(packet.GameId)) PlayBuild();
  }

  private void HandleCityCaptured(CityCapturedPacket packet) {
    if (!IsOtherGame(packet.GameId)) PlayCapture();
  }

  private void HandleTurnStarted(TurnStartedPacket packet) {
    if (IsOtherGame(packet.GameId)) return;
    var myPlayerId = ResolveMyPlayerId(packet.Update.Players);
    if (myPlayerId != 0 && packet.PlayerId == myPlayerId) PlayYourTurn();
  }

  private void HandleActionResult(string _, GameActionResult result) {
    if (result != GameActionResult.Ok) PlayError();
  }

  private static AudioStreamWav[] SynthesizeAllClips() {
    var clips = new AudioStreamWav[CLIP_COUNT];
    var random = new Random(133742);
    var scratch = new double[Math.Max(1, (int)Math.Ceiling(MAX_CLIP_DURATION_SECONDS * SAMPLE_RATE))];

    clips[(int)SoundClip.Click] = BuildClick(scratch, random);
    clips[(int)SoundClip.Select] = BuildSelect(scratch);
    clips[(int)SoundClip.Move] = BuildMove(scratch, random);
    clips[(int)SoundClip.Splash] = BuildSplash(scratch, random);
    clips[(int)SoundClip.Attack] = BuildAttack(scratch, random);
    clips[(int)SoundClip.Kill] = BuildKill(scratch, random);
    clips[(int)SoundClip.Convert] = BuildConvert(scratch, random);
    clips[(int)SoundClip.Build] = BuildConstruction(scratch, random);
    clips[(int)SoundClip.Train] = BuildTrain(scratch, random);
    clips[(int)SoundClip.Tech] = BuildTech(scratch);
    clips[(int)SoundClip.Capture] = BuildCapture(scratch);
    clips[(int)SoundClip.LevelUp] = BuildLevelUp(scratch);
    clips[(int)SoundClip.Ruin] = BuildRuin(scratch, random);
    clips[(int)SoundClip.YourTurn] = BuildYourTurn(scratch);
    clips[(int)SoundClip.Error] = BuildError(scratch);
    clips[(int)SoundClip.Victory] = BuildVictory(scratch);
    clips[(int)SoundClip.Defeat] = BuildDefeat(scratch);
    clips[(int)SoundClip.Clink] = BuildClink(scratch, random);
    clips[(int)SoundClip.Rustle] = BuildRustle(scratch, random);
    clips[(int)SoundClip.Breath] = BuildBreath(scratch, random);
    clips[(int)SoundClip.Ring] = BuildRing(scratch);
    clips[(int)SoundClip.Page] = BuildPage(scratch, random);
    return clips;
  }

  private static AudioStreamWav BuildClick(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.065);
    AddTone(buffer, 0.0, 0.055, 680.0, 510.0, 0.78, 0.002, 72.0, 0.30, 0.14, 0.0, 1.9);
    AddFilteredNoise(buffer, random, 0.0, 0.012, 0.32, 0.001, 280.0, 3200.0, 900.0);
    return FinalizeClip(buffer, 0.44, 1.15);
  }

  private static AudioStreamWav BuildClink(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.26);
    // Glass and glaze ring in several notes that have nothing to do with each other.
    AddTone(buffer, 0.0, 0.25, 1870.0, 1862.0, 0.62, 0.001, 19.0, 0.0, 0.0, 0.0, 1.0);
    AddTone(buffer, 0.0, 0.17, 3010.0, 3002.0, 0.34, 0.001, 30.0, 0.0, 0.0, 0.0, 1.0);
    AddTone(buffer, 0.0, 0.10, 4630.0, 4620.0, 0.20, 0.001, 48.0, 0.0, 0.0, 0.0, 1.0);
    AddFilteredNoise(buffer, random, 0.0, 0.008, 0.30, 0.001, 320.0, 6000.0, 1800.0);
    return FinalizeClip(buffer, 0.42, 1.05);
  }

  private static AudioStreamWav BuildRustle(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.24);
    AddFilteredNoise(buffer, random, 0.0, 0.11, 0.55, 0.020, 26.0, 5200.0, 1500.0);
    AddFilteredNoise(buffer, random, 0.075, 0.15, 0.75, 0.030, 24.0, 6400.0, 1900.0);
    return FinalizeClip(buffer, 0.34, 1.1);
  }

  private static AudioStreamWav BuildBreath(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.34);
    AddFilteredNoise(buffer, random, 0.0, 0.33, 0.80, 0.055, 11.0, 1500.0, 260.0);
    return FinalizeClip(buffer, 0.40, 1.1);
  }

  private static AudioStreamWav BuildRing(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.90);
    // The hammer goes from one bell to the other.
    for (var i = 0; i < 15; i++) {
      var (start, note) = (i * 0.046, i % 2 == 0 ? 1318.5 : 1568.0);
      AddTone(buffer, start, 0.90 - start, note, note, 0.30, 0.001, 9.0, 0.20, 0.0, 0.10, 1.6);
      AddTone(buffer, start, 0.05, note * 2.76, note * 2.76, 0.12, 0.001, 60.0, 0.0, 0.0, 0.0, 1.0);
    }
    return FinalizeClip(buffer, 0.50, 1.15);
  }

  private static AudioStreamWav BuildPage(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.62);
    // It is pulled up, it brushes through the air, and it lands with all of its width.
    AddFilteredNoise(buffer, random, 0.0, 0.17, 0.38, 0.055, 15.0, 6800.0, 1900.0);
    AddFilteredNoise(buffer, random, 0.10, 0.34, 0.36, 0.16, 6.0, 4200.0, 1100.0);
    AddFilteredNoise(buffer, random, 0.43, 0.16, 0.24, 0.012, 30.0, 2600.0, 260.0);
    return FinalizeClip(buffer, 0.42, 1.0);
  }

  private static AudioStreamWav BuildSelect(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.13);
    AddPluckChime(buffer, 0.0, 0.075, 659.25, 0.56, 0.25);
    AddPluckChime(buffer, 0.042, 0.088, 880.0, 0.72, 0.30);
    return FinalizeClip(buffer, 0.52, 1.1);
  }

  private static AudioStreamWav BuildMove(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.15);
    AddTone(buffer, 0.0, 0.085, 148.0, 68.0, 0.72, 0.004, 34.0, 0.20, 0.0, 0.0, 2.2);
    AddFilteredNoise(buffer, random, 0.008, 0.13, 0.45, 0.012, 22.0, 2100.0, 360.0);
    AddTone(buffer, 0.065, 0.075, 118.0, 60.0, 0.48, 0.004, 38.0, 0.18, 0.0, 0.0, 2.2);
    return FinalizeClip(buffer, 0.50, 1.2);
  }

  private static AudioStreamWav BuildSplash(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.28);
    AddTone(buffer, 0.0, 0.095, 240.0, 108.0, 0.58, 0.004, 30.0, 0.18, 0.0, 0.0, 2.0);
    AddFilteredNoise(buffer, random, 0.005, 0.23, 0.62, 0.014, 14.0, 3400.0, 460.0);
    AddBubble(buffer, 0.048, 0.075, 420.0, 940.0, 0.36);
    AddBubble(buffer, 0.102, 0.070, 560.0, 1200.0, 0.32);
    AddBubble(buffer, 0.162, 0.080, 700.0, 1500.0, 0.26);
    return FinalizeClip(buffer, 0.62, 1.15);
  }

  private static AudioStreamWav BuildAttack(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.22);
    AddTone(buffer, 0.0, 0.135, 180.0, 50.0, 0.85, 0.003, 24.0, 0.26, 0.08, 0.0, 2.3);
    AddFilteredNoise(buffer, random, 0.0, 0.105, 0.62, 0.002, 32.0, 5600.0, 1500.0);
    AddTone(buffer, 0.004, 0.14, 1480.0, 1420.0, 0.22, 0.002, 26.0, 0.0, 0.0, 0.0, 1.0);
    AddTone(buffer, 0.008, 0.12, 2190.0, 2110.0, 0.16, 0.002, 32.0, 0.0, 0.0, 0.0, 1.0);
    return FinalizeClip(buffer, 0.72, 1.3);
  }

  private static AudioStreamWav BuildKill(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.36);
    AddTone(buffer, 0.0, 0.23, 152.0, 42.0, 0.92, 0.003, 14.5, 0.28, 0.10, 0.0, 2.2);
    AddFilteredNoise(buffer, random, 0.0, 0.13, 0.56, 0.002, 24.0, 2800.0, 320.0);
    AddPluckChime(buffer, 0.065, 0.285, 1046.5, 0.54, 0.42);
    AddPluckChime(buffer, 0.080, 0.26, 783.99, 0.34, 0.28);
    return FinalizeClip(buffer, 0.78, 1.25);
  }

  private static AudioStreamWav BuildConvert(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.52);
    ReadOnlySpan<double> notes = [659.25, 830.61, 987.77, 1244.51, 1318.51];
    for (var index = 0; index < notes.Length; index++) {
      var start = index * 0.072;
      var duration = Math.Max(0.16, 0.52 - start);
      AddTone(buffer, start, duration, notes[index], notes[index] * 1.004, 0.40, 0.012, 8.5, 0.28, 0.14, 0.08, 1.8);
    }
    AddFilteredNoise(buffer, random, 0.04, 0.42, 0.14, 0.08, 5.5, 5800.0, 2200.0);
    return FinalizeClip(buffer, 0.66, 1.12);
  }

  private static AudioStreamWav BuildConstruction(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.32);
    AddTone(buffer, 0.0, 0.08, 320.0, 140.0, 0.72, 0.002, 46.0, 0.28, 0.12, 0.0, 2.0);
    AddFilteredNoise(buffer, random, 0.0, 0.025, 0.38, 0.001, 140.0, 2400.0, 620.0);

    AddTone(buffer, 0.092, 0.08, 390.0, 165.0, 0.78, 0.002, 44.0, 0.30, 0.14, 0.0, 2.0);
    AddFilteredNoise(buffer, random, 0.092, 0.025, 0.40, 0.001, 140.0, 2600.0, 680.0);

    AddPluckChime(buffer, 0.165, 0.155, 783.99, 0.56, 0.32);
    AddPluckChime(buffer, 0.185, 0.135, 1046.5, 0.36, 0.30);
    return FinalizeClip(buffer, 0.66, 1.2);
  }

  private static AudioStreamWav BuildTrain(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.34);
    AddBrassNote(buffer, 0.0, 0.13, 392.0, 0.68, 0.018, 0.035);
    AddBrassNote(buffer, 0.115, 0.225, 523.25, 0.80, 0.020, 0.075);
    AddFilteredNoise(buffer, random, 0.0, 0.035, 0.14, 0.005, 80.0, 1900.0, 500.0);
    AddFilteredNoise(buffer, random, 0.115, 0.035, 0.15, 0.005, 80.0, 2100.0, 550.0);
    return FinalizeClip(buffer, 0.68, 1.18);
  }

  private static AudioStreamWav BuildTech(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.56);
    ReadOnlySpan<double> notes = [523.25, 659.25, 783.99, 1046.50];
    for (var index = 0; index < notes.Length; index++) {
      var start = index * 0.085;
      var duration = 0.56 - start;
      var gain = index == notes.Length - 1 ? 0.66 : 0.48;
      AddPluckChime(buffer, start, duration, notes[index], gain, 0.38);
    }
    AddTone(buffer, 0.255, 0.30, 2093.0, 2093.0, 0.12, 0.008, 11.0, 0.0, 0.0, 0.0, 1.0);
    return FinalizeClip(buffer, 0.72, 1.12);
  }

  private static AudioStreamWav BuildCapture(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.70);
    AddBrassNote(buffer, 0.0, 0.14, 523.25, 0.62, 0.015, 0.035);
    AddPluckChime(buffer, 0.0, 0.18, 523.25, 0.36, 0.32);

    AddBrassNote(buffer, 0.125, 0.14, 659.25, 0.66, 0.015, 0.035);
    AddPluckChime(buffer, 0.125, 0.18, 659.25, 0.38, 0.34);

    AddBrassNote(buffer, 0.25, 0.16, 783.99, 0.72, 0.016, 0.04);
    AddPluckChime(buffer, 0.25, 0.20, 783.99, 0.40, 0.36);

    AddBrassNote(buffer, 0.395, 0.305, 1046.50, 0.70, 0.018, 0.12);
    AddBrassNote(buffer, 0.395, 0.305, 523.25, 0.42, 0.022, 0.12);
    AddBrassNote(buffer, 0.395, 0.305, 392.00, 0.34, 0.022, 0.12);
    AddPluckChime(buffer, 0.395, 0.305, 1046.50, 0.44, 0.40);
    return FinalizeClip(buffer, 0.80, 1.2);
  }

  private static AudioStreamWav BuildLevelUp(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.52);
    ReadOnlySpan<double> notes = [523.25, 659.25, 783.99, 987.77, 1046.50];
    for (var index = 0; index < notes.Length; index++) {
      var start = index * 0.065;
      var duration = 0.52 - start;
      var gain = index == notes.Length - 1 ? 0.62 : 0.44;
      AddPluckChime(buffer, start, duration, notes[index], gain, 0.40);
    }
    return FinalizeClip(buffer, 0.72, 1.12);
  }

  private static AudioStreamWav BuildRuin(double[] scratch, Random random) {
    var buffer = PrepareScratch(scratch, 0.62);
    AddTone(buffer, 0.0, 0.62, 587.33, 587.33, 0.42, 0.008, 4.8, 0.28, 0.12, 0.08, 1.8);
    AddTone(buffer, 0.048, 0.57, 880.00, 880.00, 0.38, 0.008, 5.2, 0.24, 0.10, 0.06, 1.9);
    AddTone(buffer, 0.102, 0.51, 1318.51, 1318.51, 0.30, 0.008, 5.8, 0.20, 0.08, 0.0, 2.0);
    AddTone(buffer, 0.16, 0.46, 1479.98, 1479.98, 0.26, 0.008, 6.2, 0.18, 0.0, 0.0, 2.0);
    AddPluckChime(buffer, 0.24, 0.34, 1760.00, 0.20, 0.32);
    AddFilteredNoise(buffer, random, 0.02, 0.48, 0.10, 0.09, 4.8, 6200.0, 2600.0);
    return FinalizeClip(buffer, 0.68, 1.1);
  }

  private static AudioStreamWav BuildYourTurn(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.50);
    AddPluckChime(buffer, 0.0, 0.24, 349.23, 0.46, 0.22);
    AddPluckChime(buffer, 0.015, 0.24, 523.25, 0.52, 0.28);
    AddPluckChime(buffer, 0.11, 0.39, 880.00, 0.62, 0.34);
    AddPluckChime(buffer, 0.125, 0.375, 1046.50, 0.44, 0.30);
    return FinalizeClip(buffer, 0.70, 1.12);
  }

  private static AudioStreamWav BuildError(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.21);
    AddTone(buffer, 0.0, 0.095, 196.0, 148.0, 0.74, 0.004, 30.0, 0.18, 0.0, 0.0, 2.2);
    AddTone(buffer, 0.088, 0.12, 165.0, 122.0, 0.68, 0.004, 24.0, 0.16, 0.0, 0.0, 2.2);
    return FinalizeClip(buffer, 0.52, 1.15);
  }

  private static AudioStreamWav BuildVictory(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.92);
    AddBrassNote(buffer, 0.0, 0.12, 392.00, 0.56, 0.014, 0.03);
    AddBrassNote(buffer, 0.10, 0.12, 523.25, 0.60, 0.014, 0.03);
    AddBrassNote(buffer, 0.20, 0.14, 659.25, 0.64, 0.014, 0.035);
    AddBrassNote(buffer, 0.32, 0.15, 783.99, 0.68, 0.014, 0.04);

    AddBrassNote(buffer, 0.445, 0.475, 261.63, 0.38, 0.022, 0.18);
    AddBrassNote(buffer, 0.445, 0.475, 392.00, 0.34, 0.022, 0.18);
    AddBrassNote(buffer, 0.445, 0.475, 523.25, 0.44, 0.020, 0.18);
    AddBrassNote(buffer, 0.445, 0.475, 659.25, 0.40, 0.020, 0.18);
    AddBrassNote(buffer, 0.445, 0.475, 783.99, 0.38, 0.020, 0.18);
    AddBrassNote(buffer, 0.445, 0.475, 1046.50, 0.50, 0.020, 0.18);

    AddPluckChime(buffer, 0.445, 0.47, 1046.50, 0.46, 0.42);
    AddPluckChime(buffer, 0.52, 0.39, 1318.51, 0.26, 0.36);
    AddPluckChime(buffer, 0.59, 0.32, 1567.98, 0.22, 0.34);
    return FinalizeClip(buffer, 0.86, 1.2);
  }

  private static AudioStreamWav BuildDefeat(double[] scratch) {
    var buffer = PrepareScratch(scratch, 0.82);
    AddBrassNote(buffer, 0.0, 0.24, 392.00, 0.46, 0.032, 0.08);
    AddBrassNote(buffer, 0.18, 0.26, 311.13, 0.48, 0.032, 0.09);
    AddBrassNote(buffer, 0.36, 0.46, 261.63, 0.52, 0.035, 0.18);

    AddTone(buffer, 0.34, 0.48, 130.81, 129.5, 0.42, 0.045, 3.6, 0.24, 0.08, 0.0, 1.8);
    AddTone(buffer, 0.36, 0.46, 196.00, 194.2, 0.26, 0.045, 4.0, 0.18, 0.06, 0.0, 1.8);
    AddTone(buffer, 0.38, 0.44, 311.13, 308.0, 0.24, 0.045, 4.4, 0.14, 0.0, 0.0, 1.9);
    return FinalizeClip(buffer, 0.74, 1.15);
  }

  private static Span<double> PrepareScratch(double[] scratch, double durationSeconds) {
    var sampleCount = Math.Max(1, (int)Math.Round(durationSeconds * SAMPLE_RATE));
    if (sampleCount > scratch.Length) {
      throw new ArgumentOutOfRangeException(
        nameof(durationSeconds),
        $"Clip duration {durationSeconds:F3} seconds exceeds scratch buffer capacity."
      );
    }
    Array.Clear(scratch, 0, sampleCount);
    return scratch.AsSpan(0, sampleCount);
  }

  private static void AddPluckChime(
    Span<double> buffer,
    double startSeconds,
    double durationSeconds,
    double frequency,
    double gain,
    double brightness
  ) {
    AddTone(
      buffer,
      startSeconds,
      durationSeconds,
      frequency,
      frequency,
      gain,
      0.003,
      9.5,
      brightness * 0.65,
      brightness * 0.28,
      brightness * 0.12,
      2.2
    );
  }

  private static void AddBubble(
    Span<double> buffer,
    double startSeconds,
    double durationSeconds,
    double startFrequency,
    double endFrequency,
    double gain
  ) {
    AddTone(buffer, startSeconds, durationSeconds, startFrequency, endFrequency, gain, 0.006, 26.0, 0.10, 0.0, 0.0, 2.0);
  }

  private static void AddTone(
    Span<double> buffer,
    double startSeconds,
    double durationSeconds,
    double startFrequency,
    double endFrequency,
    double gain,
    double attackSeconds,
    double decayRate,
    double secondHarmonic,
    double thirdHarmonic,
    double fourthHarmonic,
    double harmonicDecayBoost
  ) {
    var startSample = Math.Max(0, (int)Math.Round(startSeconds * SAMPLE_RATE));
    var length = (int)Math.Round(durationSeconds * SAMPLE_RATE);
    if (length <= 0 || startSample >= buffer.Length) return;

    var endSample = Math.Min(buffer.Length, startSample + length);
    var actualLength = endSample - startSample;
    var attackSamples = Math.Max(1, (int)Math.Round(attackSeconds * SAMPLE_RATE));
    var releaseSamples = Math.Max(1, Math.Min(actualLength / 3, (int)Math.Round(0.008 * SAMPLE_RATE)));
    var decayFactor = Math.Exp(-decayRate * SAMPLE_DURATION);
    var harmonicDecayFactor = Math.Exp(-decayRate * harmonicDecayBoost * SAMPLE_DURATION);

    var phase = 0.0;
    var envelope = 1.0;
    var harmonicEnvelope = 1.0;
    var frequencyStep = actualLength > 1 ? (endFrequency - startFrequency) / (actualLength - 1) : 0.0;
    var frequency = startFrequency;

    for (var offset = 0; offset < actualLength; offset++) {
      var attack = offset < attackSamples
        ? Math.Sin(offset * Math.PI * 0.5 / attackSamples)
        : 1.0;
      var remaining = actualLength - 1 - offset;
      var release = remaining < releaseSamples
        ? Math.Sin(remaining * Math.PI * 0.5 / releaseSamples)
        : 1.0;

      var sample = Math.Sin(phase) * envelope;
      if (secondHarmonic > 0.0 || thirdHarmonic > 0.0 || fourthHarmonic > 0.0) {
        var partials = 0.0;
        if (secondHarmonic > 0.0) partials += Math.Sin(phase * 2.0) * secondHarmonic;
        if (thirdHarmonic > 0.0) partials += Math.Sin(phase * 3.0) * thirdHarmonic;
        if (fourthHarmonic > 0.0) partials += Math.Sin(phase * 4.0) * fourthHarmonic;
        sample += partials * harmonicEnvelope;
      }

      buffer[startSample + offset] += sample * attack * release * gain;

      phase += TWO_PI * frequency * SAMPLE_DURATION;
      if (phase >= TWO_PI) phase -= TWO_PI;
      frequency += frequencyStep;
      envelope *= decayFactor;
      harmonicEnvelope *= harmonicDecayFactor;
    }
  }

  private static void AddBrassNote(
    Span<double> buffer,
    double startSeconds,
    double durationSeconds,
    double frequency,
    double gain,
    double attackSeconds,
    double releaseSeconds
  ) {
    var startSample = Math.Max(0, (int)Math.Round(startSeconds * SAMPLE_RATE));
    var length = (int)Math.Round(durationSeconds * SAMPLE_RATE);
    if (length <= 0 || startSample >= buffer.Length) return;

    var endSample = Math.Min(buffer.Length, startSample + length);
    var actualLength = endSample - startSample;
    var attackSamples = Math.Max(1, (int)Math.Round(attackSeconds * SAMPLE_RATE));
    var releaseSamples = Math.Max(1, Math.Min(actualLength / 2, (int)Math.Round(releaseSeconds * SAMPLE_RATE)));

    var phase = 0.0;
    var vibratoPhase = 0.0;
    var vibratoIncrement = TWO_PI * 5.2 * SAMPLE_DURATION;
    var filterState = 0.0;
    var baseAlpha = CalculateFilterAlpha(1850.0);
    var brightAlpha = CalculateFilterAlpha(3200.0);

    for (var offset = 0; offset < actualLength; offset++) {
      var attackRatio = offset < attackSamples ? (double)offset / attackSamples : 1.0;
      var attackEnvelope = Math.Sin(attackRatio * Math.PI * 0.5);

      var remaining = actualLength - 1 - offset;
      var releaseEnvelope = remaining < releaseSamples
        ? Math.Sin(remaining * Math.PI * 0.5 / releaseSamples)
        : 1.0;

      var amplitudeEnvelope = attackEnvelope * releaseEnvelope;
      var vibrato = 1.0 + Math.Sin(vibratoPhase) * 0.0028 * attackRatio;

      var raw = Math.Sin(phase) * 0.62
        + Math.Sin(phase * 2.0) * 0.24
        + Math.Sin(phase * 3.0) * 0.10
        + Math.Sin(phase * 4.0) * 0.04;

      var alpha = baseAlpha + (brightAlpha - baseAlpha) * amplitudeEnvelope;
      filterState += alpha * (raw - filterState);
      buffer[startSample + offset] += filterState * amplitudeEnvelope * gain;

      phase += TWO_PI * frequency * vibrato * SAMPLE_DURATION;
      if (phase >= TWO_PI) phase -= TWO_PI;
      vibratoPhase += vibratoIncrement;
      if (vibratoPhase >= TWO_PI) vibratoPhase -= TWO_PI;
    }
  }

  private static void AddFilteredNoise(
    Span<double> buffer,
    Random random,
    double startSeconds,
    double durationSeconds,
    double gain,
    double attackSeconds,
    double decayRate,
    double lowPassCutoff,
    double highPassCutoff
  ) {
    var startSample = Math.Max(0, (int)Math.Round(startSeconds * SAMPLE_RATE));
    var length = (int)Math.Round(durationSeconds * SAMPLE_RATE);
    if (length <= 0 || startSample >= buffer.Length) return;

    var endSample = Math.Min(buffer.Length, startSample + length);
    var actualLength = endSample - startSample;
    var attackSamples = Math.Max(1, (int)Math.Round(attackSeconds * SAMPLE_RATE));
    var releaseSamples = Math.Max(1, Math.Min(actualLength / 3, (int)Math.Round(0.008 * SAMPLE_RATE)));
    var decayFactor = Math.Exp(-decayRate * SAMPLE_DURATION);
    var lowPassAlpha = CalculateFilterAlpha(lowPassCutoff);
    var highPassAlpha = highPassCutoff > 0.0 ? CalculateFilterAlpha(highPassCutoff) : 0.0;

    var lowState = 0.0;
    var highState = 0.0;
    var envelope = 1.0;

    for (var offset = 0; offset < actualLength; offset++) {
      var white = random.NextDouble() * 2.0 - 1.0;
      lowState += lowPassAlpha * (white - lowState);

      double filtered;
      if (highPassAlpha > 0.0) {
        highState += highPassAlpha * (lowState - highState);
        filtered = lowState - highState;
      }
      else {
        filtered = lowState;
      }

      var attack = offset < attackSamples
        ? (double)offset / attackSamples
        : 1.0;
      var remaining = actualLength - 1 - offset;
      var release = remaining < releaseSamples
        ? Math.Sin(remaining * Math.PI * 0.5 / releaseSamples)
        : 1.0;

      buffer[startSample + offset] += filtered * attack * release * envelope * gain;
      envelope *= decayFactor;
    }
  }

  private static double CalculateFilterAlpha(double cutoffFrequency) =>
    Math.Clamp(1.0 - Math.Exp(-TWO_PI * cutoffFrequency * SAMPLE_DURATION), 0.001, 0.99);

  private static AudioStreamWav FinalizeClip(Span<double> buffer, double targetPeak, double softDrive) {
    var fadeInSamples = Math.Min(buffer.Length / 2, (int)Math.Round(0.002 * SAMPLE_RATE));
    var fadeOutSamples = Math.Min(buffer.Length / 2, (int)Math.Round(0.004 * SAMPLE_RATE));

    for (var index = 0; index < fadeInSamples; index++) {
      buffer[index] *= Math.Sin(index * Math.PI * 0.5 / Math.Max(1, fadeInSamples));
    }

    for (var index = 0; index < fadeOutSamples; index++) {
      var bufferIndex = buffer.Length - 1 - index;
      buffer[bufferIndex] *= Math.Sin(index * Math.PI * 0.5 / Math.Max(1, fadeOutSamples));
    }

    var peak = 0.0;
    for (var index = 0; index < buffer.Length; index++) {
      var sample = buffer[index];
      if (!double.IsFinite(sample)) sample = 0.0;
      var limited = Math.Tanh(sample * softDrive);
      buffer[index] = limited;
      var magnitude = Math.Abs(limited);
      if (magnitude > peak) peak = magnitude;
    }

    var normalization = peak > 0.000001 ? Math.Clamp(targetPeak, 0.0, 0.98) / peak : 0.0;
    var bytes = new byte[buffer.Length * 2];

    for (var index = 0; index < buffer.Length; index++) {
      var sample = buffer[index];
      if (!double.IsFinite(sample)) sample = 0.0;

      var scaled = Math.Clamp(sample * normalization * MAX_SAMPLE_SCALE, short.MinValue, short.MaxValue);
      var quantized = unchecked((ushort)(short)Math.Round(scaled));
      var byteOffset = index * 2;
      bytes[byteOffset] = (byte)(quantized & 0xFF);
      bytes[byteOffset + 1] = (byte)(quantized >> 8);
    }

    return new AudioStreamWav {
      Format = AudioStreamWav.FormatEnum.Format16Bits,
      MixRate = SAMPLE_RATE,
      Stereo = false,
      Data = bytes,
    };
  }
}
