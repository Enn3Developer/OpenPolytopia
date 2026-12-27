namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Puts pieces together: the figurine, and whatever surrounds it. Where it stands and what it does there is up to others.</summary>
internal sealed class Figurines(BoardRenderer board) : BoardPart(board) {
  private const float SEGMENT_END = 0.19f;

  /// <summary>How deep pieces stand in the water of flooded land: whose they are is written on the edge of their base.</summary>
  private const float DIP = 0.012f;

  private static readonly StringName _poison = "poison";
  private static readonly Color _readyColor = Color.FromHtml("#FFE9A8");

  /// <summary>Puts together the figurine and whatever surrounds it: rings, ice, bubbles, wake, what is left of it.</summary>
  public Piece Make(ClientGameState state, Vector2I pos, TroopData troop, PieceLook look, float? healthBefore = null) {
    var color = Board.ColorOf(look.Player);
    var root = new Node3D { Name = $"U_{pos.X}_{pos.Y}", Position = look.Place };
    var (pivot, figure) = Figurine(look);
    root.AddChild(pivot);
    var foam = look.Wades ? Ring(look) : null;
    if (foam != null) pivot.AddChild(foam);

    var ring = Mathf.Max(1f, Models.RingSize(look.Type, look.Edition));
    // These two don't shine through the piece as the other markers do: its face is right in front of them.
    if (look.Ready) Surround(root, "markers/ready", _readyColor, "ready", ring);
    if (look.TeamId is >= 1 and <= 4) Surround(root, "markers/team", TechCatalog.TeamColor(look.TeamId), "solid", ring);
    var cover = Shelter(look, ring);
    if (cover != null) root.AddChild(cover);
    if (ModelLibrary.IsStealthyUnit(look.Type)) Surround(root, "fx/stealth", color, "target");
    if (look.Status.HasFlag(TroopStatusFlags.Frozen)) root.AddChild(Models["fx/frozen"].Place(color));
    if (look.Status.HasFlag(TroopStatusFlags.Poisoned)) Surround(root, "fx/poisoned", color, "bubbles");
    if (look.Status.HasFlag(TroopStatusFlags.Boosted)) Surround(root, "fx/boosted", color, "dagger");
    if (look.Status.HasFlag(TroopStatusFlags.Bubbled)) root.AddChild(Models["fx/bubble"].Place(color, material: Materials.Bubble, castShadow: false));

    var dial = state.Over ? null : Dials.DialFor(look.Type, Dials.HealthAt(state, pos, troop), state.MaxHpAt(pos), healthBefore, look.Edition);
    if (dial != null) root.AddChild(dial.Node);

    Badges.SetPiece(pos, new BoardBadges.Figure(look.Place, Models.UnitHeight(look.Type, look.Edition) * PIECE_SIZE, ring, dial != null));
    return new Piece(root, pivot, figure, look) { Foam = foam, Dial = dial, Cover = cover };
  }

  /// <summary>What makes a piece hard to hit where it stands: two shields on its sides, or a wall behind its back.</summary>
  private Node3D? Shelter(PieceLook look, float ring) {
    if (look.Cover <= 1f) return null;
    var cover = Models[look.Cover >= 4f ? "markers/cover_wall" : "markers/cover"].Place(Board.ColorOf(look.Player));
    cover.Scale = new Vector3(ring, 1f, ring);
    if (look.Wades) cover.Position = new Vector3(0f, -DIP, 0f);
    return cover;
  }

  public (Node3D Pivot, Node3D Figure) Figurine(PieceLook look) {
    var material = ModelLibrary.IsStealthyUnit(look.Type) ? Materials.Stealth : Materials.Figurine;
    var figure = Models.PlaceUnit(look.Type, look.Edition, Board.ColorOf(look.Player), look.Spent, material, Crests.StandOf(new Kit { Stand = look.Stand }));
    if (look.IsTail) {
      var tail = Models[ModelLibrary.BodyFile("units/tail", look.Edition)].Place(Board.ColorOf(look.Player), look.Spent, material);
      tail.Position = new Vector3(0f, 0f, -SEGMENT_END);
      figure.AddChild(tail);
    }
    if (look.Afloat) figure.AddChild(Models["fx/wake"].Place(Colors.White, castShadow: false));
    if (look.Status.HasFlag(TroopStatusFlags.Poisoned)) Sicken(figure);
    figure.Scale = new Vector3(PIECE_SIZE, PIECE_SIZE, PIECE_SIZE);
    var pivot = new Node3D { Rotation = new Vector3(0f, look.Yaw, 0f) };
    if (look.Wades) pivot.Position = new Vector3(0f, -DIP, 0f);
    pivot.AddChild(figure);
    return (pivot, figure);
  }

  /// <summary>The foam around the base of a piece that stands in the water.</summary>
  private Node3D? Ring(PieceLook look) {
    if (Models[ModelLibrary.UnitFile(look.Type, look.Edition)].Foam is not { } foam) return null;
    var ring = foam.Place(Colors.White, castShadow: false);
    ring.Scale = new Vector3(PIECE_SIZE, PIECE_SIZE, PIECE_SIZE);
    ring.Position = new Vector3(0f, DIP - (WADE * PIECE_SIZE), 0f);
    return ring;
  }

  /// <summary>Poison soaks a piece from the feet up.</summary>
  public static void Sicken(Node3D figure) {
    foreach (var mesh in figure.Meshes()) mesh.SetInstanceShaderParameter(_poison, 1f);
  }

  private void Surround(Node3D root, string model, Color color, string motion, float size = 1f) {
    var ring = Models[model].Place(color, material: Materials.Marker(motion), castShadow: false);
    ring.Position = new Vector3(0f, 0.006f, 0f);
    if (size != 1f) ring.Scale = new Vector3(size, 1f, size);
    root.AddChild(ring);
  }
}
