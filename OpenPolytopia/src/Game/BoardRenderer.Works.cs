namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Building sites. Poles and planks go up around what is being built, a mallet comes down next to it, and with every blow it jumps up a bit
/// more until the scaffold falls apart. A workshop that has got more to do pulls itself together, and jumps up one size larger.
/// </summary>
public partial class BoardRenderer {
  /// <summary>
  /// What there is to do: something new, something that only has to be planted, a road, algae on the water, or another size of what is already
  /// there.
  /// </summary>
  private enum Job { Build, Plant, Pave, Spread, Resize }

  /// <summary>A tile that somebody is working on.</summary>
  /// <param name="Start">Since when, on <see cref="_clock"/>.</param>
  /// <param name="Job">What there is to do.</param>
  /// <param name="Before">How large it was until now.</param>
  /// <param name="Beats">How much of what can be heard and flies around has already happened.</param>
  private readonly record struct Work(double Start, Job Job, int Before = 0, int Beats = 0);

  /// <summary>When the first blow comes, and the time from one to the next: that's how somebody hammers in the recording.</summary>
  private const float FIRST_BLOW = 0.52f, NEXT_BLOW = 0.17f;
  private const int BLOWS = 3;
  private const float DONE = FIRST_BLOW + (NEXT_BLOW * (BLOWS - 1)), COLLAPSE = DONE + 0.24f, CLEARED = COLLAPSE + 0.52f;
  /// <summary>How long a building needs to jump up after a blow.</summary>
  private const float JUMP = 0.24f;
  private const float PAVE_TIME = 0.46f, PLANT_TIME = 0.55f;
  /// <summary>How long a workshop holds its breath before it gets larger, and how long it wobbles then.</summary>
  private const float SQUEEZE = 0.15f, WOBBLE = 0.75f;

  private readonly Dictionary<uint, Work> _working = [];
  /// <summary>How tall and how wide a building, or whatever lies flat like a road, is now compared with what it's going to be, on the tile that is being laid.</summary>
  private (float Tall, float Wide, bool IsFlat)? _stretch;
  /// <summary>What that does to a piece of the building that is being laid.</summary>
  private Transform3D? _rise;
  /// <summary>Where the last building that has been laid stands, and its size.</summary>
  private (Vector3 Foot, float Size) _yard;

  /// <summary>Somebody starts hammering.</summary>
  public event Action? OnHammer;
  /// <summary>Wood falls on wood: how hard, from 0 to 1.</summary>
  public event Action<float>? OnKnock;
  /// <summary>Leaves and stalks come out of the ground.</summary>
  public event Action? OnSprout;

  /// <summary>Shows how something is put up. Returns false if there is nothing to see: what is picked or hunted leaves nothing behind.</summary>
  public bool PutUp(Vector2I tile, BuildingType what) {
    if (_lastState is not { } state || !state.IsInside(tile)) return false;
    if (what is BuildingType.Road or BuildingType.Bridge) return state.Grid[tile].Roads && StartWork(state, tile, new Work(_clock, Job.Pave));
    if (what == BuildingType.Algae) return state.GetOverlay(tile) == TileOverlay.Algae && StartWork(state, tile, new Work(_clock, Job.Spread));
    return Construction.TypeAt(state, tile) == what && StartWork(state, tile, new Work(_clock, IsPlanted(what) ? Job.Plant : Job.Build));
  }

  /// <summary>What comes out of the ground, and needs neither planks nor a mallet.</summary>
  private static bool IsPlanted(BuildingType type) =>
    type is BuildingType.Farm or BuildingType.Fungi or BuildingType.Mycelium or BuildingType.AquaFarm or BuildingType.Atoll;

  /// <summary>How long it takes until whatever is being built on a tile is as tall as it's going to be.</summary>
  private float TimeLeft(uint index) => _working.TryGetValue(index, out var work)
    ? Mathf.Max(0f, (float)(work.Start - _clock) + (work.Job switch { Job.Build => DONE + (JUMP * 0.6f), Job.Plant => PLANT_TIME * 0.6f, Job.Pave or Job.Spread => PAVE_TIME * 0.5f, _ => 0f })) : 0f;

  /// <summary>Lets a workshop get larger or smaller.</summary>
  /// <param name="tile">Where it is.</param>
  /// <param name="before">Its level until now.</param>
  public void Resize(Vector2I tile, int before) {
    // What is only just being built gets its size from the first blow on.
    if (_lastState is { } state && !_working.ContainsKey(state.Grid.GridPositionToIndex(tile))) StartWork(state, tile, new Work(_clock, Job.Resize, before));
  }

  private bool StartWork(ClientGameState state, Vector2I tile, Work work) {
    EnsureInitialized();
    var index = state.Grid.GridPositionToIndex(tile);
    if (Pace >= BLUR || !IsShown(state, tile) || _turning.ContainsKey(index) || _diving.ContainsKey(index) || _shivering.ContainsKey(index)) return false;
    _working[index] = work;
    SetProcess(true);
    if (!_laysSoon) Callable.From(LayNow).CallDeferred();
    _laysSoon = true;
    return true;
  }

  /// <summary>Whether everything has to be laid again before anybody sees it: once, however many sites have been opened at the same moment.</summary>
  private bool _laysSoon;

  private void LayNow() {
    if (!IsInstanceValid(this) || !_laysSoon || _lastState is not { } state) return;
    _laysSoon = false;
    RebuildScenery(state);
    LayMovingThings(state);
  }

  /// <summary>Goes on with the building sites. Returns whether one of them is done.</summary>
  private bool SettleWorks(ClientGameState state) {
    if (_working.Count == 0) return false;
    foreach (var (index, work) in _working.ToList()) {
      var (t, beats) = ((float)(_clock - work.Start), work.Beats);
      while (BeatOf(work.Job, beats) is { } next && t >= next) Beat(state, state.Grid.IndexToGridPosition(index), work, beats++);
      if (beats != work.Beats) _working[index] = work with { Beats = beats };
    }
    _turningScratch.Clear();
    foreach (var (index, work) in _working) {
      if (_clock >= work.Start + (work.Job switch { Job.Build => CLEARED, Job.Plant => PLANT_TIME, Job.Pave or Job.Spread => PAVE_TIME, _ => SQUEEZE + WOBBLE })) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) _working.Remove(index);
    return _turningScratch.Count > 0;
  }

  /// <summary>When the next thing happens that can be heard; null if nothing does any more.</summary>
  private static float? BeatOf(Job job, int beat) => (job, beat) switch {
    // The four poles, the blows, and the scaffold.
    (Job.Build, < 4) => PoleLands(beat),
    (Job.Build, < 4 + BLOWS) => FIRST_BLOW + ((beat - 4) * NEXT_BLOW),
    (Job.Build, 4 + BLOWS) => COLLAPSE + 0.20f,
    (Job.Pave or Job.Plant or Job.Spread, 0) => 0f,
    (Job.Resize, 0) => SQUEEZE,
    _ => null,
  };

  private void Beat(ClientGameState state, Vector2I tile, Work work, int beat) {
    var place = StandingPlace(state, tile) with { X = tile.X, Z = tile.Y } + new Vector3(0f, 0.04f, 0f);
    switch (work.Job) {
      case Job.Build when beat < 4:
        OnKnock?.Invoke(0.16f);
        Throw("fx/dust", place + (Corner(beat) * 0.30f), 2, 0.34f, [Colors.White], 0.40f, gravity: 0.3f, lift: 0.3f);
        break;
      case Job.Build when beat < 4 + BLOWS:
        // All three can be heard in one recording.
        if (beat == 4) OnHammer?.Invoke();
        Throw("fx/shaving", place + (_toTheRight * 0.26f), 5, 0.75f, [Colors.White], 1.15f, gravity: 2.4f, lift: 1.7f);
        Throw("fx/dust", place, 5, 0.62f, [Colors.White], 0.55f, gravity: 0.35f, lift: 0.35f);
        break;
      case Job.Build:
        OnKnock?.Invoke(0.30f);
        Throw("fx/dust", place, 8, 0.85f, [Colors.White], 0.62f, gravity: 0.35f, lift: 0.30f);
        if (state.Grid[tile].Wonder != Wonder.None) SpawnBurst(tile, UiTheme.BrassLight, 16);
        break;
      case Job.Plant:
        OnSprout?.Invoke();
        Throw("fx/dust", place, 7, 0.70f, [Colors.White], 0.45f, gravity: 0.35f, lift: 0.30f);
        break;
      case Job.Spread:
        OnSprout?.Invoke();
        Splash(place, 9, 0.85f);
        break;
      case Job.Pave:
        OnHammer?.Invoke();
        Throw("fx/dust", place, 7, 0.75f, [Colors.White], 0.50f, gravity: 0.35f, lift: 0.30f);
        break;
      case Job.Resize:
        var isLarger = LevelAt(state, tile) > work.Before;
        OnKnock?.Invoke(isLarger ? 0.55f : 0.30f);
        if (isLarger) Throw("fx/shaving", place + new Vector3(0f, 0.22f, 0f), 9, 0.85f, [Colors.White], 1.15f, gravity: 2.4f, lift: 1.9f);
        Throw("fx/dust", place, 6, 0.75f, [Colors.White], 0.55f, gravity: 0.35f, lift: 0.30f);
        break;
    }
  }

  // The building --------------------------------------------------------------------------------------------------------------------

  /// <summary>Lays a tile with a building site on it.</summary>
  private void LaySite(ClientGameState state, uint index, Work work) {
    var site = SiteAt(state, state.Grid.IndexToGridPosition(index));
    var t = (float)(_clock - work.Start);
    _pose = new Pose(Transform3D.Identity, AGES, CarriesAll: true);
    var (tall, wide) = SizeOf(work, t);
    _stretch = (tall, wide, work.Job is Job.Pave or Job.Spread);
    _yard = (site.Top, 1f);
    BuildTile(site);
    _stretch = null;
    if (work.Job != Job.Build) return;
    // Nobody puts up a scaffold on a slope.
    if (site.Tile.Kind != TileKind.Mountain) LayScaffold(site.Owner, t);
    LayMallet(site.Owner, t);
  }

  /// <summary>Whether that is what is going on right now on the tile that is being laid.</summary>
  private bool IsUnder(Job job, in Site site) =>
    _stretch != null && _working.TryGetValue(site.State.Grid.GridPositionToIndex(site.Pos), out var work) && work.Job == job;

  /// <summary>Lays a building, as tall as it is at this moment, and remembers where; or something flat, as wide as it is.</summary>
  private void LayRising(in Site site, Vector3 spot, float size, Action lay, bool isFlat = false) {
    var foot = site.Top + spot;
    if (!isFlat) _yard = (foot, size);
    if (_stretch is { } now && now.IsFlat == isFlat) {
      if (now.Tall <= 0f) return;
      var scale = new Vector3(now.Wide, Mathf.Max(now.Tall, 0.001f), now.Wide);
      _rise = new Transform3D(Basis.FromScale(scale), foot * (Vector3.One - scale));
    }
    lay();
    _rise = null;
  }

  private static (float Tall, float Wide) SizeOf(Work work, float t) {
    switch (work.Job) {
      case Job.Pave:
        return (1f, Mathf.Max(0.001f, SpringUp(t / PAVE_TIME)));
      case Job.Spread:
        var part = Mathf.Max(0.001f, SpringUp(t / PAVE_TIME));
        return (part, part);
      case Job.Plant:
        return (SpringUp(t / PLANT_TIME), 0.9f + (0.1f * Mathf.Min(1f, t / PLANT_TIME)));
      case Job.Resize when t < SQUEEZE:
        var squeeze = Mathf.Sin(t / SQUEEZE * Mathf.Pi * 0.5f);
        return (1f - (0.26f * squeeze), 1f + (0.12f * squeeze));
      case Job.Resize:
        // A spring that has been let go.
        var swing = Mathf.Cos((t - SQUEEZE) * 17f) * Mathf.Exp((SQUEEZE - t) * 6.5f);
        return (1f - (0.26f * swing), 1f + (0.12f * swing));
      default:
        var (tall, wide) = (0f, 1f);
        for (var blow = 0; blow < BLOWS; blow++) {
          var since = t - FIRST_BLOW - (blow * NEXT_BLOW);
          if (since <= 0f) break;
          tall += (blow == 0 ? 0.40f : 0.30f) * SpringUp(since / JUMP);
          wide += 0.11f * Mathf.Cos(since * 21f) * Mathf.Exp(-since * 9f);
        }
        return (tall, wide);
    }
  }

  /// <summary>How large a building looks: until it has let go of its breath, as large as it was before.</summary>
  private int LooksOf(in Site site) =>
    _working.TryGetValue(site.State.Grid.GridPositionToIndex(site.Pos), out var work) && work.Job == Job.Resize && _clock < work.Start + SQUEEZE
      ? work.Before : LevelAt(site.State, site.Pos);

  /// <summary>
  /// How large whatever has been built on a tile is: workshops grow with what they have to do, markets with what they sell, temples with the
  /// years, and fungi on their own. 0 for everything that always looks the same.
  /// </summary>
  internal static int LevelAt(IMatch match, Vector2I pos) => Construction.TypeAt(match, pos) switch {
    BuildingType.Market or BuildingType.Clathrus or BuildingType.Sanctuary => Math.Max(1, Construction.StarsAt(match, pos)),
    BuildingType.IceBank => ModelLibrary.BankSize(Economy.IceBankLevel((int)match.Grid[pos].GetCustomData<SiteData>().Frozen)),
    _ when Construction.IsTemple(match, pos) => (int)Construction.TempleLevel(match, pos),
    _ => Construction.LevelOf(match, pos),
  };

  // Around it -----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Towards the right edge of the screen, and towards who looks at it.</summary>
  private static readonly Vector3 _toTheRight = new Vector3(1f, 0f, -1f).Normalized(), _toThePlayer = new Vector3(1f, 0f, 1f).Normalized();
  private static readonly Vector3[] _corners = [new(-1f, 0f, -1f), new(1f, 0f, -1f), new(-1f, 0f, 1f), new(1f, 0f, 1f)];
  /// <summary>How far from the middle the poles stand, and how long they take to fall into their holes.</summary>
  private const float POLES = 0.27f, POLE_FALL = 0.13f;

  private static Vector3 Corner(int pole) => _corners[pole];
  private static float PoleLands(int pole) => POLE_FALL + (pole * 0.055f);

  private void LayScaffold(Color color, float t) {
    var (foot, size) = _yard;
    var fall = Mathf.Max(0f, t - COLLAPSE);
    // They lie there for a moment, and somebody takes them away.
    var left = 1f - Mathf.SmoothStep(0.30f, 0.50f, fall);
    if (left <= 0f) return;
    var dye = ModelBatcher.Dye(color, QuietSeed(1));
    void Add(string model, Transform3D place) => _moving.Add(_models[model], place, dye);

    for (var pole = 0; pole < _corners.Length; pole++) {
      var lands = PoleLands(pole);
      if (t < lands - POLE_FALL) continue;
      var drop = Mathf.Clamp((lands - t) / POLE_FALL, 0f, 1f);
      var shiver = t > lands ? Mathf.Sin((t - lands) * 46f) * 0.07f * Mathf.Exp((lands - t) * 13f) : 0f;
      // Away from the building, one a little earlier than the other.
      var tilt = Mathf.Min(Mathf.Pi * 0.5f, 7.5f * Mathf.Pow(Mathf.Max(0f, fall - (pole * 0.03f)), 1.6f) * 2.2f);
      var axis = Vector3.Up.Cross(Corner(pole)).Normalized();
      var basis = new Basis(axis, tilt + shiver).Scaled(new Vector3(size, size, size) * left);
      Add("fx/scaffold_pole", new Transform3D(basis, foot + (Corner(pole) * POLES * size) + new Vector3(0f, drop * drop * 0.6f, 0f)));
    }

    for (var plank = 0; plank < 4; plank++) {
      var lands = 0.24f + (plank * 0.055f);
      if (t < lands - 0.11f) continue;
      var arrives = Mathf.Clamp((lands - t) / 0.11f, 0f, 1f);
      var (isRight, height) = (plank % 2 == 1, plank < 2 ? 0.205f : 0.405f);
      var side = isRight ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 0f, 1f);
      // They slide off when nothing holds them any more.
      var dropped = Mathf.Min(height - 0.02f, 4.2f * fall * fall);
      var basis = new Basis(Vector3.Up, isRight ? Mathf.Pi * 0.5f : 0f) * new Basis(Vector3.Right, Mathf.Min(fall * 5f, 1.1f) * (plank < 2 ? 0.4f : 1f)) * new Basis(Vector3.Forward, fall * (isRight ? 0.7f : -0.9f));
      var place = foot + (side * (POLES + 0.030f + (fall * 0.42f)) * size) + (new Vector3(0f, height - dropped + (arrives * 0.32f), 0f) * size);
      Add("fx/scaffold_plank", new Transform3D(basis.Scaled(new Vector3(size, size, size) * left), place));
    }

    if (t < 0.36f) return;
    var leans = Mathf.SmoothStep(0f, 1f, Mathf.Clamp((t - 0.36f) / 0.12f, 0f, 1f));
    var tip = Mathf.DegToRad(Mathf.Lerp(38f, 13f, leans)) + Mathf.Min(fall * fall * 16f, 1.2f);
    // From the front it leans on the planks to the left.
    var ladder = new Basis(Vector3.Right, -tip).Scaled(new Vector3(size, size, size) * left * Mathf.Min(1f, leans + 0.2f));
    Add("fx/scaffold_ladder", new Transform3D(ladder, foot + (new Vector3(-0.11f, 0f, POLES + 0.17f + (fall * 0.25f)) * size)));
  }

  private const float MALLET_SIZE = 1.35f, HANDLE = 0.215f * MALLET_SIZE, RAISED = 1.12f;

  /// <summary>A mallet that comes down on the ground to the right of the building, once for every blow.</summary>
  private void LayMallet(Color color, float t) {
    const float comes = FIRST_BLOW - 0.24f, goes = DONE + 0.09f;
    var here = Mathf.SmoothStep(comes, comes + 0.09f, t) * (1f - Mathf.SmoothStep(goes, goes + 0.13f, t));
    if (here <= 0f) return;
    // Up slowly, down like a stone.
    var angle = RAISED;
    for (var blow = 0; blow < BLOWS; blow++) {
      var until = FIRST_BLOW + (blow * NEXT_BLOW) - t;
      if (until is > 0f and < 0.065f) angle = RAISED * (1f - Mathf.Pow(1f - (until / 0.065f), 2f));
      else if (until is <= 0f and > -(NEXT_BLOW - 0.065f)) angle = RAISED * Mathf.Sin(Mathf.Min(1f, -until / (NEXT_BLOW - 0.065f)) * Mathf.Pi * 0.5f);
    }
    var (foot, size) = _yard;
    // The handle points at the building, the face of the head at the ground.
    var rest = new Basis((-_toTheRight).Cross(Vector3.Up), -_toTheRight, Vector3.Up);
    var hand = foot + (_toTheRight * ((0.30f * size) + HANDLE)) + (_toThePlayer * 0.12f * size) + new Vector3(0f, 0.075f * MALLET_SIZE, 0f);
    var basis = (new Basis(_toThePlayer, -angle) * rest).Scaled(new Vector3(MALLET_SIZE, MALLET_SIZE, MALLET_SIZE) * here);
    _moving.Add(_models["fx/mallet"], new Transform3D(basis, hand), ModelBatcher.Dye(color, QuietSeed(2)));
  }
}
