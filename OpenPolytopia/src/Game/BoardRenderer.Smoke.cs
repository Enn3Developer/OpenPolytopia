namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Smoke over the cities that an enemy sits on, made of cotton wool like on every table where somebody plays with miniatures. It can be seen even if
/// the city can't: then it comes out through the gaps around a tile that is still face down, and there are embers below it.
/// </summary>
public partial class BoardRenderer {
  private const string COTTON_MATERIAL = "res://assets/materials/cotton.tres", EMBERS_MATERIAL = "res://assets/materials/embers.tres";
  /// <summary>How long it takes until it's as high as it gets, and until the last of it is gone.</summary>
  private const float KINDLING = 1.6f, CLEARING = 1.1f;
  /// <summary>How far from the tile the cotton gets.</summary>
  private const float SMOKE_HEIGHT = 1.4f;

  /// <summary>The tiles that smoke.</summary>
  private readonly HashSet<uint> _smoke = [];
  /// <summary>Smoke that is only just going up, or away: since when, and which of the two.</summary>
  private readonly Dictionary<uint, (double Start, bool Rises)> _smoldering = [];

  /// <summary>Something is burning somewhere in the fog.</summary>
  public event Action? OnSmoke;

  /// <summary>Looks for what has begun to smoke since the last time, and for what has stopped.</summary>
  private void WatchSmoke(ClientGameState state, bool animate = true) {
    animate &= Pace < BLUR;
    var now = new HashSet<uint>();
    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      if (state.SmokesAt(pos)) now.Add(i);
    }
    foreach (var index in now.Except(_smoke).ToList()) {
      if (!animate) continue;
      _smoldering[index] = (_clock, true);
      if (!IsShown(state, state.Grid.IndexToGridPosition(index))) OnSmoke?.Invoke();
    }
    if (animate) foreach (var index in _smoke.Except(now)) _smoldering[index] = (_clock, false);
    _smoke.Clear();
    _smoke.UnionWith(now);
    if (_smoldering.Count > 0) SetProcess(true);
  }

  /// <summary>Goes on with the smoke that comes and goes. Returns whether some of it has got there.</summary>
  private bool SettleSmoke() {
    var done = _smoldering.Where(smoke => _clock >= smoke.Value.Start + (smoke.Value.Rises ? KINDLING : CLEARING)).Select(smoke => smoke.Key).ToList();
    foreach (var index in done) _smoldering.Remove(index);
    return done.Count > 0;
  }

  /// <summary>Lays the smoke that stays as it is for now.</summary>
  private void LaySmoke(in Site site) {
    var index = site.State.Grid.GridPositionToIndex(site.Pos);
    if (_smoke.Contains(index) && !_smoldering.ContainsKey(index)) LaySmoke(site, 1f);
  }

  /// <summary>Lays the smoke over a tile.</summary>
  /// <param name="site">The tile.</param>
  /// <param name="share">How much of it there is, from 0 to 1.</param>
  private void LaySmoke(in Site site, float share) {
    var dye = ModelBatcher.Dye(new Color(share, share, share), QuietSeed(site.Hash));
    if (IsShown(site.State, site.Pos)) {
      // From behind the hall, and not out of the head of whoever stands in front of it.
      var roof = site.Top + new Vector3(-0.03f, PLAZA_Y, -0.35f);
      Lay(_models["fx/cotton"], new Transform3D(Basis.FromScale(Vector3.One * 0.78f), roof), dye, material: LoadMaterial(COTTON_MATERIAL), roam: SMOKE_HEIGHT);
      return;
    }
    var place = new Transform3D(Basis.Identity, TileOrigin(site.Pos) + new Vector3(0f, LAND_TOP_Y, 0f));
    Lay(_models["fx/bell_light"], place, dye, shadow: false, LoadMaterial(EMBERS_MATERIAL));
    Lay(_models["fx/cotton"], place, dye, material: LoadMaterial(COTTON_MATERIAL), roam: SMOKE_HEIGHT);
  }

  /// <summary>Lays the smoke that comes and goes, as much of it as there is now.</summary>
  private void LaySmoldering(ClientGameState state) {
    foreach (var (index, (start, rises)) in _smoldering) {
      var t = (float)(_clock - start);
      _pose = new Pose(Transform3D.Identity, AGES, CarriesAll: true);
      LaySmoke(SiteAt(state, state.Grid.IndexToGridPosition(index)), rises ? Mathf.SmoothStep(0f, KINDLING, t) : 1f - Mathf.SmoothStep(0f, CLEARING, t));
    }
  }
}
