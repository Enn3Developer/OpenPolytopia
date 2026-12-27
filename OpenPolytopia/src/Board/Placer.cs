namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// Puts models on the board: what stays where it is into one batch, and what is on a tile that moves into another one, wherever that tile is at this
/// moment.
/// </summary>
internal sealed class Placer(BoardRenderer board, ModelBatcher scenery, ModelBatcher moving) : BoardPart(board) {
  private Transform3D? _rise;

  /// <summary>Everything that doesn't move, and everything that does.</summary>
  public ModelBatcher Scenery => scenery;
  public ModelBatcher Moving => moving;
  /// <summary>Somewhat more than the whole board.</summary>
  public Aabb Everywhere { get; private set; }

  /// <summary>The pose of the tile that is being built, when it is one that moves.</summary>
  public Pose? TilePose { get; set; }
  /// <summary>How tall and how wide a building, or whatever lies flat like a road, is now compared with what it's going to be, on the tile that is being laid.</summary>
  public (float Tall, float Wide, bool IsFlat)? Stretch { get; set; }
  /// <summary>Where the last building that has been laid stands, and its size.</summary>
  public (Vector3 Foot, float Size) Yard { get; set; }

  /// <summary>Everything that doesn't move has been laid.</summary>
  public void CommitScenery(uint size) {
    Everywhere = new Aabb(new Vector3(-8f, -2f, -8f), new Vector3(size + 16f, 8f, size + 16f));
    scenery.Commit(Everywhere);
  }

  /// <summary>Everything that moves has been laid, wherever it is now.</summary>
  public void CommitMoving() {
    TilePose = null;
    moving.Commit(Everywhere);
  }

  /// <summary>Puts a piece in its place or, when its tile is being turned over, wherever it is now.</summary>
  /// <param name="model">Model to place.</param>
  /// <param name="place">Where it goes in the end.</param>
  /// <param name="dye">Custom data for the paint.</param>
  /// <param name="shadow">Whether it casts a shadow.</param>
  /// <param name="material">Instead of the usual paint.</param>
  /// <param name="isGround">Whether it is the tile itself, and not something on it.</param>
  /// <param name="isSheet">Whether it only gets wider when it comes up, and not any thicker.</param>
  /// <param name="roam">How far from its place its material can take it.</param>
  public void Lay(PieceModel model, Transform3D place, Color dye, bool shadow = true, Material? material = null, bool isGround = false, bool isSheet = false, float roam = ModelBatcher.SWAY) {
    if (_rise is { } rise) place = rise * place;
    if (TilePose is not { } pose) {
      scenery.Add(model, place, dye, shadow, material, roam);
      return;
    }
    if (isGround || pose.CarriesAll) {
      // Whatever is up in the air has a shadow, even if it doesn't need one when it lies down.
      moving.Add(model, pose.Ground * place, dye, shadow || pose.SinceDown <= 0f, material, roam);
      return;
    }
    var late = Mathf.PosMod((place.Origin.X * 7.3f) + (place.Origin.Z * 4.7f), 1f) * Pose.GROW_SPREAD;
    var size = SpringUp((pose.SinceDown - late) / Pose.GROW_TIME);
    if (size > 0f) moving.Add(model, pose.Ground * new Transform3D(place.Basis.Scaled(new Vector3(size, isSheet ? 1f : size, size)), place.Origin), dye, shadow, material, roam);
  }

  /// <param name="site">Tile to work on.</param>
  /// <param name="model">Model to place.</param>
  /// <param name="spot">Offset from the middle of the tile, Y is up from its surface.</param>
  /// <param name="yaw">Degrees.</param>
  /// <param name="size">Scale.</param>
  /// <param name="tint">Dye of the tintable parts, the color of the owner when missing.</param>
  /// <param name="seed">Random seed for grain and shade.</param>
  /// <param name="shadow">Whether the piece casts a shadow.</param>
  /// <param name="material">Instead of the usual paint.</param>
  public void Put(in Site site, string model, Vector3 spot = default, float yaw = 0f, float size = 1f, Color? tint = null, float? seed = null, bool shadow = true, Material? material = null) {
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size));
    var dye = ModelBatcher.Dye(tint ?? site.Owner, seed ?? 0.05f + (0.9f * Chance(site.Hash, model.Length)));
    Lay(Models[model], new Transform3D(basis, site.Top + spot), dye, shadow, material, isGround: TilePose is { CarriesWorks: true } && IsWork(model), isSheet: model == Landscape.ICE);
  }

  /// <summary>Whether somebody has put it there, and it didn't come out of the ground.</summary>
  private static bool IsWork(string model) => model.StartsWith("buildings/", StringComparison.Ordinal) || model.StartsWith("cities/", StringComparison.Ordinal) ||
    model.StartsWith("terrain/way", StringComparison.Ordinal) || model.StartsWith("terrain/border", StringComparison.Ordinal) ||
    model.StartsWith("terrain/shore", StringComparison.Ordinal);

  /// <summary>Puts something on the ground of a tile. When that is below the sea it stands in the water, with foam all around it.</summary>
  public void Stand(in Site site, string model, Vector3 spot = default, float yaw = 0f, float size = 1f, Color? tint = null, float? seed = null, bool shadow = true, Material? material = null) {
    if (site.IsWet) spot.Y -= WADE * size * site.Fill;
    Put(site, model, spot, yaw, size, tint, seed, shadow, material);
    if (!site.IsWet || site.Fill < Tides.CLOSED || Models[model].Foam is not { } foam) return;
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size));
    Lay(foam, new Transform3D(basis, site.Top + spot), ModelBatcher.Dye(Colors.White, QuietSeed(0)), shadow: false);
  }

  /// <summary>Lays a building, as tall as it is at this moment, and remembers where; or something flat, as wide as it is.</summary>
  public void LayRising(in Site site, Vector3 spot, float size, Action lay, bool isFlat = false) {
    var foot = site.Top + spot;
    if (!isFlat) Yard = (foot, size);
    if (Stretch is { } now && now.IsFlat == isFlat) {
      if (now.Tall <= 0f) return;
      var scale = new Vector3(now.Wide, Mathf.Max(now.Tall, 0.001f), now.Wide);
      _rise = new Transform3D(Basis.FromScale(scale), foot * (Vector3.One - scale));
    }
    lay();
    _rise = null;
  }
}
