namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>The bellflowers that Elyrion see around the ruins in the fog: they come out one after the other, and ring when somebody runs a finger over them.</summary>
internal sealed class Bellflowers(BoardRenderer board) : BoardPart(board), ITileShow {
  private const int BELLS = 7;

  /// <summary>Between a flower and the next one, how long each of them takes to open, and how long it goes on swinging.</summary>
  private const float NEXT_BELL = 0.11f, BLOOM = 0.46f, SWINGING = 1.3f;

  /// <summary>Flowers that are only just coming out, or that somebody has just run a finger over.</summary>
  /// <param name="Start">Since when, on <see cref="BoardRenderer.Clock"/>.</param>
  /// <param name="IsNew">Whether they are only just coming.</param>
  /// <param name="IsHeard">Whether they are the ones that can be heard: a whole meadow of them would be too much.</param>
  /// <param name="Notes">How many of them have rung.</param>
  private readonly record struct Ringing(double Start, bool IsNew, bool IsHeard, int Notes = 0);

  private readonly Dictionary<uint, Ringing> _ringing = [];

  public bool IsBusy => _ringing.Count > 0;
  /// <summary>Whether the flowers around a tile are moving. The tile itself isn't.</summary>
  public bool Holds(uint index) => _ringing.ContainsKey(index);
  public void Forget() => _ringing.Clear();

  /// <summary>Lets flowers grow around all the tiles with a ruin below them, one after the other.</summary>
  public void Grow(ClientGameState state) {
    if (Board.IsTooFast) return;
    var turn = 0;
    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      if (Sight.IsShown(state, pos) || !state.SensesRuinAt(pos)) continue;
      _ringing[i] = new Ringing(Board.Clock + (turn * 0.09), IsNew: true, IsHeard: turn == 0);
      turn++;
    }
    if (turn > 0) Board.Wake();
  }

  /// <summary>Somebody runs a finger over the flowers: they swing one after the other.</summary>
  public void Strum(ClientGameState state, Vector2I pos) {
    if (Board.IsTooFast || !state.IsInside(pos) || Sight.IsShown(state, pos) || !state.SensesRuinAt(pos)) return;
    var index = state.Grid.GridPositionToIndex(pos);
    if (!_ringing.TryAdd(index, new Ringing(Board.Clock, IsNew: false, IsHeard: true))) return;
    Board.Wake();
    Landscape.Rebuild(state);
    Board.LayMovingThings(state);
  }

  public bool GoOn(ClientGameState state) {
    if (_ringing.Count == 0) return false;
    foreach (var (index, flowers) in _ringing.ToList()) {
      var t = (float)(Board.Clock - flowers.Start);
      var notes = flowers.Notes;
      while (notes < BELLS && t >= (notes * NEXT_BELL) + (flowers.IsNew ? BLOOM * 0.6f : 0f)) {
        if (flowers.IsHeard) Board.Make(Noise.Bell, notes);
        notes++;
      }
      if (notes != flowers.Notes) _ringing[index] = flowers with { Notes = notes };
    }
    var done = _ringing.Where(flowers => Board.Clock >= flowers.Value.Start + (BELLS * NEXT_BELL) + (flowers.Value.IsNew ? BLOOM : 0f) + SWINGING || Sight.IsShown(state, state.Grid.IndexToGridPosition(flowers.Key))).Select(flowers => flowers.Key).ToList();
    foreach (var index in done) _ringing.Remove(index);
    return done.Count > 0;
  }

  public void Lay(ClientGameState state) {
    foreach (var (index, flowers) in _ringing) LayBells(state, index, flowers);
  }

  /// <summary>Lays the flowers around a tile, wherever each of them is now.</summary>
  private void LayBells(ClientGameState state, uint index, Ringing flowers) {
    var pos = state.Grid.IndexToGridPosition(index);
    var (foot, t) = (TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f), (float)(Board.Clock - flowers.Start));
    var (dye, material) = (ModelBatcher.Dye(Colors.White, QuietSeed(0)), Materials.Bells);
    // The light comes first.
    var light = flowers.IsNew ? Mathf.SmoothStep(0f, 0.6f, t) : 1f;
    if (light > 0f) Placer.Moving.Add(Models["fx/bell_light"], new Transform3D(Basis.Identity, foot), ModelBatcher.Dye(new Color(light, light, light), QuietSeed(0)), shadow: false, Materials.Gaps);
    for (var i = 0; i < BELLS; i++) {
      var flower = Models[$"fx/bell_{i + 1}"];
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
      Placer.Moving.Add(flower, new Transform3D(pose, foot + root - (pose * root)), dye, material: material);
    }
  }
}
