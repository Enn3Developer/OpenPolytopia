namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A corner of the table as the player lays it: the cloth, something to drink, something green, the music and the cat. Whoever pulls the
/// cloth away from under all of it had better be quick.
/// </summary>
internal sealed partial class TableStage : TinyStage {
  private const string CLOTH = "res://assets/materials/table.tres";
  private const float SCALE = 100f, PITCH = -33f, AIM = 0.38f, WIDE = 430f, HIGH = 424f, CUT = 16f;
  /// <summary>The cloth of a real table goes on forever. The board would be behind this corner.</summary>
  private const float REACH = 6f, BOARD = 7.3f;
  /// <summary>How high everything leaps when the cloth is pulled away.</summary>
  private const float TRICK = 0.10f;
  private static readonly StringName _center = "center", _reach = "reach";

  private readonly ShaderMaterial _cloth = (ShaderMaterial)GD.Load<ShaderMaterial>(CLOTH).Duplicate();
  private readonly List<TableThing> _things = [];
  private TableThing? _drink, _plant, _cat;
  private ModelLibrary _models = null!;
  private TableLook _look;
  private Color _paint;

  public TableStage() : this(TableLook.Usual, Colors.White) { }

  public TableStage(TableLook look, Color paint) : base(new Room(WIDE * 0.5f, WIDE * 0.5f, HIGH * 0.5f, HIGH * 0.5f), SCALE, PITCH, AIM) {
    (_look, _paint) = (look, paint);
    CustomMinimumSize = new Vector2(WIDE, HIGH);
    (SizeFlagsHorizontal, SizeFlagsVertical) = (SizeFlags.ShrinkCenter, SizeFlags.ShrinkCenter);
    (MouseFilter, MouseDefaultCursorShape) = (MouseFilterEnum.Stop, CursorShape.PointingHand);
  }

  /// <summary>A place on the cloth, for who looks at it: how far to the right, and how far to the front.</summary>
  private static Vector3 Spot(float right, float front) => new Vector3(right + front, 0f, front - right) * 0.7071f;

  protected override void Furnish() {
    Bring(models => {
      _models = models;
      return models["table/surface"].Place(Colors.White, material: _cloth, castShadow: false);
    });
    var board = Spot(0f, -BOARD);
    _cloth.SetShaderParameter(_center, new Vector2(board.X, board.Z));
    _cloth.SetShaderParameter(_reach, REACH);
    Spread();
    Put(new Gramophone(_models, _paint), Spot(-1.05f, -1.15f), 60f, 1.02f);
    Lay(null);
    AddChild(new Frame { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 2, Size = CustomMinimumSize });
    Wake();
  }

  private T Put<T>(T thing, Vector3 place, float yaw = 45f, float size = 1f) where T : TableThing {
    Bring(_ => thing);
    thing.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(Vector3.One * size), place);
    _things.Add(thing);
    return thing;
  }

  private void Spread() => _look.ClothOf.Dress(_cloth, _look.Weave);

  /// <summary>Puts there what isn't there yet.</summary>
  private void Lay(TableLook? before) {
    TableThing? Swap(TableThing? old, TableThing? thing, Vector3 place, float yaw = 45f, float size = 1f) {
      if (old != null) {
        _things.Remove(old);
        old.GetParent().RemoveChild(old);
        old.QueueFree();
      }
      if (thing == null) return null;
      Put(thing, place, yaw, size);
      if (before != null) thing.Arrive();
      return thing;
    }
    if (before?.Drink != _look.Drink) _drink = Swap(_drink, TableTop.DrinkFor(_models, _look.Drink, Occasions.On(TableClock.Now)), Spot(-0.95f, 1.35f), _look.Drink == Drink.Mug ? 200f : 45f, 1.08f);
    if (before?.Plant != _look.Plant) _plant = Swap(_plant, TableTop.PlantFor(_models, _look.Plant, _paint), Spot(1.18f, 1.65f), 65f, 1.05f);
    if (before?.Cat != _look.Cat) _cat = Swap(_cat, TableTop.CatFor(_models, _look.Cat), Spot(0.95f, -1.05f), 45f, 1.10f);
  }

  /// <summary>Shows what has just been changed.</summary>
  public void Show(TableLook look) {
    if (look == _look) return;
    var before = _look;
    _look = look;
    if (_models == null) return;
    if ((before.Cloth, before.Weave) != (look.Cloth, look.Weave)) {
      Spread();
      SoundManager.Instance?.PlayRustle(1f);
      foreach (var thing in _things) thing.Startle(TRICK);
    }
    Lay(before);
    Wake();
  }

  public override void _GuiInput(InputEvent @event) {
    if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return;
    var (eye, way) = Under(click.Position);
    TableTop.Nearest(_things, eye, way)?.Poke();
    AcceptEvent();
  }

  /// <summary>The cat never stops breathing.</summary>
  protected override bool Move(float delta) => true;
  protected override void Pose() { }

  /// <summary>The picture has its corners cut, like everything else that is made of paper here.</summary>
  private sealed partial class Frame : Control {
    public override void _Draw() {
      var (wide, high) = (Size.X, Size.Y);
      foreach (var (corner, across, down) in ((Vector2, float, float)[])[(Vector2.Zero, 1f, 1f), (new Vector2(wide, 0f), -1f, 1f), (new Vector2(wide, high), -1f, -1f), (new Vector2(0f, high), 1f, -1f)])
        DrawColoredPolygon([corner - new Vector2(across, down), corner + new Vector2(CUT * across, -down), corner + new Vector2(-across, CUT * down)], UiTheme.Paper);
      DrawPolyline([new(CUT, 0f), new(wide - CUT, 0f), new(wide, CUT), new(wide, high - CUT), new(wide - CUT, high), new(CUT, high), new(0f, high - CUT), new(0f, CUT), new(CUT, 0f)], UiTheme.Brass, 3f, antialiased: true);
    }
  }
}
