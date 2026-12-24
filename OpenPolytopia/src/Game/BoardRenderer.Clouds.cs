namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// The clouds over the part of the board that nobody has seen yet. They hang in the air, few and far between, and never cover
/// what is known: neither do their shadows.
/// </summary>
public partial class BoardRenderer {
  private const string CLOUD_MATERIAL = "res://assets/materials/paint_cloud.tres";
  /// <summary>There is a cloud at most for every square with this many tiles on a side.</summary>
  private const int CLOUD_FIELD = 4;
  private const float CLOUD_CHANCE = 0.76f;
  /// <summary>How far from the middle of its field a cloud can be: not so far that it touches the next one.</summary>
  private const float ASTRAY = 0.9f;
  /// <summary>How far the wind takes them along each side of the board; <c>paint_cloud.gdshader</c> has to agree.</summary>
  private const float ROAM = 0.30f;
  private const float CHANGE_TIME = 0.75f;

  /// <summary>One of the clouds that make a bank: which model, where from its middle, how big, turned how much.</summary>
  private readonly record struct Wisp(string Model, Vector3 Place, float Size, float Yaw);

  private sealed record Cloud(Vector3 Place, float Size, float Yaw, float Seed, Wisp[] Wisps);

  /// <summary>One or two big humps, one behind the other: a row of round bumps, big and small, makes a caterpillar.</summary>
  private static readonly Wisp[][] _banks = [
    [new("terrain/cloud_a", Vector3.Zero, 1f, 0f), new("terrain/cloud_a", new Vector3(-0.26f, 0.05f, -0.24f), 0.80f, 28f)],
    [new("terrain/cloud_a", Vector3.Zero, 1f, 0f), new("terrain/cloud_a", new Vector3(0.24f, 0.06f, -0.25f), 0.76f, -24f)],
    [new("terrain/cloud_a", Vector3.Zero, 1f, 0f)],
    [new("terrain/cloud_a", Vector3.Zero, 1f, 0f), new("terrain/cloud_c", new Vector3(0.20f, 0.08f, -0.20f), 0.95f, -12f)],
    [new("terrain/cloud_c", Vector3.Zero, 1.25f, 0f)],
  ];

  /// <summary>
  /// The ground that the banks take when their size is one, with right and up as they are on the screen: what is behind
  /// them for the player, and what is in their shade.
  /// </summary>
  private static readonly Rect2 _covered = new(-0.58f, -0.29f, 1.16f, 1.07f);
  private static readonly Rect2 _shaded = new(-0.53f, -0.30f, 1.18f, 0.87f);

  /// <summary>A cloud that has less room than before.</summary>
  /// <param name="From">How it was.</param>
  /// <param name="To">How it will be, unless there is no room at all and it goes away.</param>
  /// <param name="Start">When it began, on <see cref="_clock"/>.</param>
  /// <param name="Way">Where it goes, if it goes away.</param>
  private readonly record struct Change(Cloud From, Cloud? To, double Start, Vector3 Way);

  private readonly Dictionary<Vector2I, Cloud> _clouds = [];
  private readonly Dictionary<Vector2I, Change> _changing = [];

  /// <summary>Hangs the clouds that have room. The ones that have less than before shrink, or go away.</summary>
  private void LayClouds(ClientGameState state, bool letGo) {
    var fields = ((int)state.WorldSize + CLOUD_FIELD - 1) / CLOUD_FIELD;
    for (var y = 0; y < fields; y++) {
      for (var x = 0; x < fields; x++) {
        var field = new Vector2I(x, y);
        var (before, cloud) = (_clouds.GetValueOrDefault(field), CloudOver(state, field));
        if (cloud != null) _clouds[field] = cloud;
        else _clouds.Remove(field);
        if (before != null && before != cloud && letGo && Pace < BLUR) {
          var now = _changing.TryGetValue(field, out var change) ? Halfway(change) : before;
          _changing[field] = new Change(now, cloud, _clock, cloud == null ? WayOut(state, before) : Vector3.Zero);
          SetProcess(true);
        }
        // Somebody else is taking care of the ones that are changing.
        if (cloud != null && !_changing.ContainsKey(field)) HangCloud(_scenery, cloud);
      }
    }
  }

  /// <summary>Every match has its own clouds, always the same ones, until somebody sees below them.</summary>
  private Cloud? CloudOver(ClientGameState state, Vector2I field) {
    var hash = HashTile((field.X * 31) + 7 + ((int)(state.GameId % 1000) * 53), (field.Y * 17) + 3);
    if (Chance(hash, 1) > CLOUD_CHANCE) return null;
    var middle = new Vector2(field.X + 0.5f, field.Y + 0.5f) * CLOUD_FIELD - new Vector2(0.5f, 0.5f);
    var tile = middle + (new Vector2(Chance(hash, 2) - 0.5f, Chance(hash, 3) - 0.5f) * 2f * ASTRAY);
    var (height, size) = (0.90f + (0.45f * Chance(hash, 4)), 1.55f + (0.95f * Chance(hash, 5)));
    var bank = _banks[(int)(hash % (uint)_banks.Length)];
    // Where a big one doesn't fit there can still be a small one.
    foreach (var share in (ReadOnlySpan<float>)[1f, 0.62f]) {
      if (!HasRoomForCloud(state, tile, height, size * share)) continue;
      return new Cloud(new Vector3(tile.X, LAND_TOP_Y + height, tile.Y), size * share, 45f + ((Chance(hash, 6) - 0.5f) * 40f), Chance(hash, 7), bank);
    }
    return null;
  }

  /// <summary>Looks at everything that a cloud would cover, and at where its shadow falls, wherever the wind takes it.</summary>
  private bool HasRoomForCloud(ClientGameState state, Vector2 at, float height, float size) {
    if (!state.IsInside(new Vector2I(Mathf.RoundToInt(at.X), Mathf.RoundToInt(at.Y)))) return false;
    // Right and up as they are on the screen, along the ground.
    var (right, up) = (new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f));

    bool IsFree(Rect2 room, Vector2 spot) {
      // Tiles have a corner towards the player.
      const float corner = (0.5f + ROAM) * 1.4143f;
      var half = room.Size * size * 0.5f;
      var middle = spot + (((right * room.GetCenter().X) + (up * room.GetCenter().Y)) * size);
      var center = new Vector2I(Mathf.RoundToInt(middle.X), Mathf.RoundToInt(middle.Y));
      var reach = Mathf.CeilToInt(((half.X + half.Y) * 0.7071f) + ROAM + 1f);
      for (var y = -reach; y <= reach; y++) {
        for (var x = -reach; x <= reach; x++) {
          var tile = center + new Vector2I(x, y);
          var (across, along) = (Mathf.Abs((tile - middle).Dot(right)), Mathf.Abs((tile - middle).Dot(up)));
          if (across > half.X + corner || along > half.Y + corner || across + along > half.X + half.Y + corner) continue;
          if (state.IsInside(tile) && (IsShown(state, tile) || state.SensesRuinAt(tile))) return false;
        }
      }
      return true;
    }
    return IsFree(_covered, at + (up * height * 1.1918f)) && IsFree(_shaded, at + (new Vector2(0.34f, -0.62f) * height));
  }

  private void HangCloud(ModelBatcher batch, Cloud cloud) {
    var turn = new Basis(Vector3.Up, Mathf.DegToRad(cloud.Yaw));
    foreach (var wisp in cloud.Wisps) {
      var scale = cloud.Size * wisp.Size;
      var basis = new Basis(Vector3.Up, Mathf.DegToRad(cloud.Yaw + wisp.Yaw)).Scaled(new Vector3(scale, scale, scale));
      // All of a bank goes with the same wind: they have the same seed.
      batch.Add(_models[wisp.Model], new Transform3D(basis, cloud.Place + (turn * wisp.Place * cloud.Size)), ModelBatcher.Dye(Colors.White, cloud.Seed), material: LoadMaterial(CLOUD_MATERIAL), roam: ROAM * 1.4143f);
    }
  }

  /// <summary>Clouds make way for whoever comes: they go where the board is still unknown.</summary>
  private Vector3 WayOut(ClientGameState state, Cloud cloud) {
    var way = Vector3.Zero;
    var (middle, reach) = (new Vector2I(Mathf.RoundToInt(cloud.Place.X), Mathf.RoundToInt(cloud.Place.Z)), CLOUD_FIELD);
    for (var y = -reach; y <= reach; y++) {
      for (var x = -reach; x <= reach; x++) {
        if (IsShown(state, middle + new Vector2I(x, y))) way -= new Vector3(x, 0f, y);
      }
    }
    return way.LengthSquared() > 0.01f ? way.Normalized() : new Vector3(-0.7071f, 0f, -0.7071f);
  }

  /// <summary>How a cloud looks while it changes: the ones that go away do it upwards, faster and faster.</summary>
  private Cloud Halfway(Change change) {
    var (old, t) = (change.From, Mathf.Clamp((float)(_clock - change.Start) / CHANGE_TIME, 0f, 1f));
    if (change.To is { } to) return old with { Size = Mathf.Lerp(old.Size, to.Size, Mathf.SmoothStep(0f, 1f, t)) };
    return old with { Size = old.Size * (1f - (t * t * t)), Place = old.Place + (((change.Way * 1.3f) + new Vector3(0f, 0.55f, 0f)) * t * t) };
  }

  /// <summary>Takes away the clouds that are done. Returns whether some of them stay, and have to be hung with the others.</summary>
  private bool SettleClouds() {
    var stay = false;
    foreach (var (field, change) in _changing) {
      if (_clock < change.Start + CHANGE_TIME) continue;
      _changing.Remove(field);
      stay |= change.To != null;
    }
    return stay;
  }
}
