namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>One of the parts that a board is made of. Each of them looks after itself; they find each other through the board.</summary>
internal abstract class BoardPart(BoardRenderer board) {
  protected BoardRenderer Board => board;
  /// <summary>The match on the board, if there is one. It knows already what the board still has to show.</summary>
  protected ClientGameState? State => board.State;
  protected ModelLibrary Models => board.Models;
  protected Materials Materials => board.Materials;
  protected BoardBadges Badges => board.Badges;
  protected Sight Sight => board.Sight;
  protected Effects Effects => board.Effects;
  protected Markers Markers => board.Markers;
  protected CitySigns Signs => board.Signs;

  protected Placer Placer => board.Placer;
  protected Landscape Landscape => board.Landscape;
  protected Nature Nature => board.Nature;
  protected Buildings Buildings => board.Buildings;
  protected Roads Roads => board.Roads;
  protected TradeRoutes Trade => board.Trade;

  protected Discovery Discovery => board.Discovery;
  protected Tides Tides => board.Tides;
  protected Frost Frost => board.Frost;
  protected Worksites Works => board.Works;
  protected Bellflowers Bells => board.Bells;
  protected Smoke Smoke => board.Smoke;

  protected Pieces Pieces => board.Pieces;
  protected Figurines Figurines => board.Figurines;
  protected Dials Dials => board.Dials;
  protected Moves Moves => board.Moves;
  protected Fights Fights => board.Fights;
  protected Centipedes Centipedes => board.Centipedes;
  protected Explorers Explorers => board.Explorers;

  protected static bool IsInstanceValid(GodotObject? thing) => GodotObject.IsInstanceValid(thing);
}

/// <summary>Something that takes its time on some of the tiles. Meanwhile it looks after them, and they aren't part of the scenery.</summary>
internal interface ITileShow {
  /// <summary>Whether there is still something to see.</summary>
  bool IsBusy { get; }
  /// <summary>Whether it looks after that tile.</summary>
  bool Holds(uint index);
  /// <summary>Goes on to where it has to be by now.</summary>
  /// <returns>Whether some of the tiles are done, and belong to the scenery again.</returns>
  bool GoOn(ClientGameState state);
  /// <summary>Lays its tiles the way they are at this moment.</summary>
  void Lay(ClientGameState state);
  /// <summary>Stops everything where it is, without waiting for the end.</summary>
  void Forget();
}

/// <summary>What can be heard from the board. Whatever moves there knows best when it gets where it goes.</summary>
internal enum Noise {
  /// <summary>Water has closed over a tile, or has let go of it.</summary>
  Splash,
  /// <summary>Something heavy has gone into the water.</summary>
  Plunge,
  /// <summary>Somebody has come down on the ice, and it cracks.</summary>
  Crack,
  /// <summary>Frost has got to some tiles.</summary>
  Frost,
  /// <summary>Somebody starts hammering.</summary>
  Hammer,
  /// <summary>Wood falls on wood: how hard, from 0 to 1.</summary>
  Knock,
  /// <summary>A piece has gone off.</summary>
  Bang,
  /// <summary>Leaves and stalks come out of the ground.</summary>
  Sprout,
  /// <summary>Somebody has moved in: how many did before, counting from this group.</summary>
  MovedIn,
  /// <summary>Something is burning somewhere in the fog.</summary>
  Smoke,
  /// <summary>A bellflower rings: which one, on their way around the tile.</summary>
  Bell,
}

internal static class NodeExtensions {
  public static void RemoveChildren(this Node parent) {
    foreach (var child in parent.GetChildren()) {
      parent.RemoveChild(child);
      child.QueueFree();
    }
  }

  /// <summary>Everything below a node that is painted, the node itself included.</summary>
  public static List<GeometryInstance3D> Meshes(this Node node) {
    var meshes = new List<GeometryInstance3D>();
    node.CollectMeshes(meshes);
    return meshes;
  }

  public static void CollectMeshes(this Node node, List<GeometryInstance3D> meshes) {
    if (node is GeometryInstance3D mesh) meshes.Add(mesh);
    foreach (var child in node.GetChildren()) child.CollectMeshes(meshes);
  }
}
