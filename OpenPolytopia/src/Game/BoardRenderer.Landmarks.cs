namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What shows where to go: the lighthouses in the corners of the map, and the rainbows that Elyrion see over ruins in the fog.</summary>
public partial class BoardRenderer {
  private const string BEAM_MATERIAL = "res://assets/materials/beam.tres";
  /// <summary>However many have found a lighthouse, it doesn't get any taller than with this many floors: they get lower instead.</summary>
  private const float TALLEST = 4.5f;
  /// <summary>How far towards the player pieces stand that share a tile with a lighthouse.</summary>
  private const float LANDING = 0.245f;
  /// <summary>How large it is where it has to share its tile: in matches from before it had one of its own.</summary>
  private const float SQUEEZED = 0.62f, SQUEEZED_CORNER = 0.30f;

  private static readonly StringName _strength = "strength";
  private const float BEAM_LIGHT = 0.55f;

  /// <summary>
  /// A lighthouse, with a floor in the color of everybody who has found it. It has a tile of its own; in old matches it keeps to the corner
  /// of the map, next to whatever else is there.
  /// </summary>
  private void BuildLighthouse(in Site site) {
    var bit = Monuments.LighthouseAt(site.State, site.Pos);
    var state = site.State;
    var finders = state.Players.Where(player => (player.Lighthouses & bit) != 0).Select(player => state.ColorOf(player.PlayerId)).ToList();
    var (foot, size) = (new Vector3(0f, SurfaceRise(site), 0f), 1f);
    if (Construction.IsLighthouse(site.Tile)) {
      var ground = IsSea(site.Tile.Kind) ? "terrain/lighthouse_rock" : "terrain/lighthouse_green";
      Stand(site, ground, foot);
      foot += _models[ground].Sockets["tower"].Origin;
      if (site.IsWet) foot.Y -= WADE;
    }
    else {
      size = SQUEEZED;
      foot += new Vector3(site.Pos.X == 0 ? -SQUEEZED_CORNER : SQUEEZED_CORNER, 0f, site.Pos.Y == 0 ? -SQUEEZED_CORNER : SQUEEZED_CORNER);
    }
    var place = site;
    LayRising(site, foot, size, () => LayTower(place, foot, size, finders));
  }

  private void LayTower(in Site site, Vector3 foot, float size, List<Color> finders) {
    Put(site, "buildings/lighthouse_foot", foot, size: size, tint: UiTheme.Cream);
    foot += _models["buildings/lighthouse_foot"].Sockets["next"].Origin * size;
    var (floor, tall) = (_models["buildings/lighthouse_floor"], Mathf.Min(1f, TALLEST / Mathf.Max(1, finders.Count)));
    foreach (var color in finders) {
      Lay(floor, new Transform3D(Basis.FromScale(new Vector3(size, size * tall, size)), site.Top + foot), ModelBatcher.Dye(color, QuietSeed(site.Hash)));
      foot += floor.Sockets["next"].Origin * size * tall;
    }
    Put(site, "buildings/lighthouse_top", foot, size: size, tint: UiTheme.Cream);
    if (!RoomLight.IsDark) return;
    // Each of them has a turn of its own.
    var yaw = 90f * System.Numerics.BitOperations.TrailingZeroCount(Monuments.LighthouseAt(site.State, site.Pos));
    Put(site, "fx/lighthouse_beam", foot + (_models["buildings/lighthouse_top"].Sockets["beam"].Origin * size), yaw, size, shadow: false, material: LoadMaterial(BEAM_MATERIAL));
  }

  /// <summary>Somebody else has found a lighthouse: a floor more, and everybody sees it go up.</summary>
  public void AddFloor(Vector2I tile) => Resize(tile, -1);

  private bool _lampsAreLit;

  /// <summary>When it gets dark the lamps are lit, and the light gets stronger little by little. After that the light in the room can turn as it likes.</summary>
  private void LightTheLamps() {
    if (_lampsAreLit == RoomLight.IsDark) return;
    _lampsAreLit = RoomLight.IsDark;
    if (!_lampsAreLit) return;
    var beam = LoadMaterial(BEAM_MATERIAL);
    CreateTween().TweenMethod(Callable.From<float>(light => beam.Set("shader_parameter/strength", light)), 0f, BEAM_LIGHT, 1.6f);
  }

  // Rainbows --------------------------------------------------------------------------------------------------------------------------------

  private const int ARCHES = 6;
  /// <summary>Between an arch and the next one, how long each of them falls, and from how high.</summary>
  private const float NEXT_ARCH = 0.115f, ARCH_FALL = 0.17f, ARCH_HEIGHT = 0.95f;
  /// <summary>How long an arch hops when somebody runs a finger over them, and how high.</summary>
  private const float ARCH_HOP = 0.30f, STRUM = 0.13f;

  /// <summary>A rainbow that is being put together, or that somebody has just run a finger over.</summary>
  /// <param name="Start">Since when, on <see cref="_clock"/>.</param>
  /// <param name="IsNew">Whether the arches are only just coming.</param>
  /// <param name="IsHeard">Whether it is the one that can be heard: a whole forest of them would be too much.</param>
  /// <param name="Notes">How many of its arches have rung.</param>
  private readonly record struct Arching(double Start, bool IsNew, bool IsHeard, int Notes = 0);

  private readonly Dictionary<uint, Arching> _arching = [];

  /// <summary>An arch of a rainbow has landed on the others: which one, counting from the smallest.</summary>
  public event Action<int>? OnArch;

  /// <summary>Puts all the rainbows together, one after the other.</summary>
  private void RaiseRainbows(ClientGameState state) {
    if (Pace >= BLUR) return;
    var turn = 0;
    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      if (IsShown(state, pos) || !state.SensesRuinAt(pos)) continue;
      _arching[i] = new Arching(_clock + (turn * 0.09), IsNew: true, IsHeard: turn == 0);
      turn++;
    }
    if (turn > 0) SetProcess(true);
  }

  /// <summary>Somebody runs a finger over a rainbow: its arches hop one after the other.</summary>
  private void Strum(ClientGameState state, Vector2I pos) {
    if (Pace >= BLUR || !state.IsInside(pos) || IsShown(state, pos) || !state.SensesRuinAt(pos)) return;
    var index = state.Grid.GridPositionToIndex(pos);
    if (!_arching.TryAdd(index, new Arching(_clock, IsNew: false, IsHeard: true))) return;
    SetProcess(true);
    RebuildScenery(state);
    LayMovingThings(state);
  }

  /// <summary>Goes on with the rainbows. Returns whether one of them is done.</summary>
  private bool SettleRainbows(ClientGameState state) {
    if (_arching.Count == 0) return false;
    foreach (var (index, rainbow) in _arching.ToList()) {
      var t = (float)(_clock - rainbow.Start);
      var notes = rainbow.Notes;
      while (notes < ARCHES && t >= (notes * NEXT_ARCH) + (rainbow.IsNew ? ARCH_FALL : 0f)) {
        if (rainbow.IsHeard) OnArch?.Invoke(notes);
        notes++;
      }
      if (notes != rainbow.Notes) _arching[index] = rainbow with { Notes = notes };
    }
    var done = _arching.Where(rainbow => _clock >= rainbow.Value.Start + (ARCHES * NEXT_ARCH) + ARCH_FALL + ARCH_HOP || IsShown(state, state.Grid.IndexToGridPosition(rainbow.Key))).Select(rainbow => rainbow.Key).ToList();
    foreach (var index in done) _arching.Remove(index);
    return done.Count > 0;
  }

  /// <summary>Lays a rainbow arch by arch, wherever each of them is now: the small ones first, the others over them.</summary>
  private void LayArches(ClientGameState state, uint index, Arching rainbow) {
    var pos = state.Grid.IndexToGridPosition(index);
    var (foot, t) = (TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f), (float)(_clock - rainbow.Start));
    var dye = ModelBatcher.Dye(Colors.White, QuietSeed(0));
    var clouds = rainbow.IsNew ? SpringUp((t + 0.02f) / 0.22f) : 1f;
    if (clouds > 0f) _moving.Add(_models["fx/rainbow_clouds"], new Transform3D(Basis.FromScale(Vector3.One * clouds), foot), dye);
    for (var arch = 0; arch < ARCHES; arch++) {
      var since = t - (arch * NEXT_ARCH);
      var (lift, squash) = (0f, 0f);
      if (rainbow.IsNew) {
        if (since < 0f) continue;
        var fall = Mathf.Min(since / ARCH_FALL, 1f);
        lift = ARCH_HEIGHT * (1f - (fall * fall));
        var landed = since - ARCH_FALL;
        if (landed > 0f) squash = Mathf.Cos(landed * 26f) * Mathf.Exp(-landed * 11f) * 0.13f;
      }
      else if (since is > 0f and < ARCH_HOP) {
        lift = STRUM * Mathf.Sin(since / ARCH_HOP * Mathf.Pi);
      }
      _moving.Add(_models[$"fx/rainbow_{ARCHES - arch}"], new Transform3D(Basis.FromScale(new Vector3(1f + (squash * 0.6f), 1f - squash, 1f + (squash * 0.6f))), foot + new Vector3(0f, lift, 0f)), dye);
    }
  }
}
