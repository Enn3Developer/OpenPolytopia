namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>What somebody left on the table, around the board.</summary>
public partial class TableTop : Node3D {
  /// <summary>How much lower than the sea of the board the cloth is.</summary>
  private const float CLOTH = -0.44f;

  private readonly ModelLibrary _models = null!;
  private readonly RoomLight _room = null!;
  private readonly List<TableThing> _things = [];
  private uint _worldSize;

  public TableTop() { }

  internal TableTop(ModelLibrary models, RoomLight room) {
    (_models, _room) = (models, room);
    SetProcess(false);
  }

  /// <summary>Puts everything around a board, always at the same distance from the tray. Nothing happens if it's already there.</summary>
  public void Lay(uint worldSize) {
    if (worldSize == _worldSize) return;
    _worldSize = worldSize;
    foreach (var thing in _things) {
      RemoveChild(thing);
      thing.QueueFree();
    }
    _things.Clear();

    var span = worldSize * BoardRenderer.TILE_SIZE;
    var far = span - (BoardRenderer.TILE_SIZE * 0.5f);
    foreach (var (model, x, z, yaw) in ((string, float, float, float)[])[
      ("coins", far + 1.35f, span * 0.22f, 20f), ("die", far + 1.05f, span * 0.52f, 34f), ("die", far + 1.62f, span * 0.60f, 71f), ("cards", far + 1.75f, span * 0.86f, -14f),
      ("notebook", span * 0.20f, far + 1.95f, 16f), ("pencil", (span * 0.20f) - 0.7f, far + 1.20f, 78f), ("meeples", span * 0.70f, far + 1.15f, 0f), ("coin", span * 0.86f, far + 1.35f, 0f),
      ("mug", -2.45f, span * 0.72f, 200f), ("compass", -1.95f, span * 0.30f, 60f), ("scroll", span * 0.42f, -2.25f, 8f), ("meeples", span * 0.86f, -1.75f, 140f),
    ]) Put(new Trinket(_models["table/" + model]), x, z, yaw);
    var candle = new Candle(_models, _room);
    Put(candle, span * 0.55f, far + 2.00f, 150f);
    _room.Arrange(span, candle.Position);
  }

  private void Put(TableThing thing, float x, float z, float yaw) {
    thing.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), new Vector3(x, CLOTH, z));
    _things.Add(thing);
    AddChild(thing);
  }
}
