namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What shows where to go: the lighthouses in the corners of the map, and the bellflowers that Elyrion see around ruins in the fog.</summary>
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

  // Bellflowers ------------------------------------------------------------------------------------------------------------------------------

  private const string BELLS_MATERIAL = "res://assets/materials/bells.tres", GAPS_MATERIAL = "res://assets/materials/gaps.tres", POLLEN_MATERIAL = "res://assets/materials/pollen.tres";
  private const int BELLS = 7;
  private const float POLLEN_HEIGHT = 0.7f;
  /// <summary>Between a flower and the next one, how long each of them takes to open, and how long it goes on swinging.</summary>
  private const float NEXT_BELL = 0.11f, BLOOM = 0.46f, SWINGING = 1.3f;

  /// <summary>Flowers that are only just coming out, or that somebody has just run a finger over.</summary>
  /// <param name="Start">Since when, on <see cref="_clock"/>.</param>
  /// <param name="IsNew">Whether they are only just coming.</param>
  /// <param name="IsHeard">Whether they are the ones that can be heard: a whole meadow of them would be too much.</param>
  /// <param name="Notes">How many of them have rung.</param>
  private readonly record struct Ringing(double Start, bool IsNew, bool IsHeard, int Notes = 0);

  private readonly Dictionary<uint, Ringing> _ringing = [];

  /// <summary>A bellflower rings: which one, on their way around the tile.</summary>
  public event Action<int>? OnBell;

  /// <summary>Lets flowers grow around all the tiles with a ruin below them, one after the other.</summary>
  private void GrowBells(ClientGameState state) {
    if (Pace >= BLUR) return;
    var turn = 0;
    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      if (IsShown(state, pos) || !state.SensesRuinAt(pos)) continue;
      _ringing[i] = new Ringing(_clock + (turn * 0.09), IsNew: true, IsHeard: turn == 0);
      turn++;
    }
    if (turn > 0) SetProcess(true);
  }

  /// <summary>Somebody runs a finger over the flowers: they swing one after the other.</summary>
  private void Strum(ClientGameState state, Vector2I pos) {
    if (Pace >= BLUR || !state.IsInside(pos) || IsShown(state, pos) || !state.SensesRuinAt(pos)) return;
    var index = state.Grid.GridPositionToIndex(pos);
    if (!_ringing.TryAdd(index, new Ringing(_clock, IsNew: false, IsHeard: true))) return;
    SetProcess(true);
    RebuildScenery(state);
    LayMovingThings(state);
  }

  /// <summary>Goes on with the flowers. Returns whether some of them have come to rest.</summary>
  private bool SettleBells(ClientGameState state) {
    if (_ringing.Count == 0) return false;
    foreach (var (index, flowers) in _ringing.ToList()) {
      var t = (float)(_clock - flowers.Start);
      var notes = flowers.Notes;
      while (notes < BELLS && t >= (notes * NEXT_BELL) + (flowers.IsNew ? BLOOM * 0.6f : 0f)) {
        if (flowers.IsHeard) OnBell?.Invoke(notes);
        notes++;
      }
      if (notes != flowers.Notes) _ringing[index] = flowers with { Notes = notes };
    }
    var done = _ringing.Where(flowers => _clock >= flowers.Value.Start + (BELLS * NEXT_BELL) + (flowers.Value.IsNew ? BLOOM : 0f) + SWINGING || IsShown(state, state.Grid.IndexToGridPosition(flowers.Key))).Select(flowers => flowers.Key).ToList();
    foreach (var index in done) _ringing.Remove(index);
    return done.Count > 0;
  }

  /// <summary>Lays the flowers around a tile, wherever each of them is now.</summary>
  private void LayBells(ClientGameState state, uint index, Ringing flowers) {
    var pos = state.Grid.IndexToGridPosition(index);
    var (foot, t) = (TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f), (float)(_clock - flowers.Start));
    var (dye, material) = (ModelBatcher.Dye(Colors.White, QuietSeed(0)), LoadMaterial(BELLS_MATERIAL));
    // The light comes first.
    var light = flowers.IsNew ? Mathf.SmoothStep(0f, 0.6f, t) : 1f;
    if (light > 0f) _moving.Add(_models["fx/bell_light"], new Transform3D(Basis.Identity, foot), ModelBatcher.Dye(new Color(light, light, light), QuietSeed(0)), shadow: false, LoadMaterial(GAPS_MATERIAL));
    for (var i = 0; i < BELLS; i++) {
      var flower = _models[$"fx/bell_{i + 1}"];
      var root = flower.Sockets["root"].Origin;
      var (since, size) = (t - (i * NEXT_BELL), 1f);
      if (flowers.IsNew) {
        size = SpringUp(since / BLOOM);
        if (size <= 0f) continue;
        since -= BLOOM * 0.6f;
      }
      // It swings to the middle of the tile and back, and gets tired.
      var swing = since <= 0f ? 0f : (flowers.IsNew ? 0.24f : 0.46f) * Mathf.Sin(since * 11f) * Mathf.Exp(-since * 3.6f) * (1f - Mathf.SmoothStep(SWINGING * 0.7f, SWINGING, since));
      var pose = new Basis(Vector3.Up.Cross(-root).Normalized(), swing) * Basis.FromScale(new Vector3(size, size, size));
      _moving.Add(flower, new Transform3D(pose, foot + root - (pose * root)), dye, material: material);
    }
  }
}
