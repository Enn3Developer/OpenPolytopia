namespace OpenPolytopia;

using Godot;

/// <summary>Anything that only trembles a little when it's touched.</summary>
internal sealed partial class Trinket : TableThing {
  public Trinket() { }
  public Trinket(PieceModel model) => Add(model);
  public override void Touch() { }
}

/// <summary>It burns when it's dark, unless somebody has blown it out.</summary>
internal sealed partial class Candle : TableThing {
  private const string FLAME_MATERIAL = "res://assets/materials/flame.tres";
  /// <summary>Where the flame starts.</summary>
  private static readonly Vector3 _wick = new(0.018f, 0.955f, 0.006f);

  private static readonly StringName _flash = "flash";
  /// <summary>The flame shines through the wax and on the brass below it.</summary>
  private static readonly Color _glow = new(1f, 0.66f, 0.30f, 0.30f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _stick = null!, _flame = null!;

  public Candle() { }

  public Candle(ModelLibrary models, RoomLight room) {
    _room = room;
    _stick = Add(models["table/candle"]);
    _flame = models["table/flame"].Place(Colors.White, material: GD.Load<Material>(FLAME_MATERIAL), castShadow: false);
    _flame.Position = _wick;
    AddChild(_flame);
    Burn();
  }

  public override void _EnterTree() => _room.CandleChanged += Burn;
  public override void _ExitTree() => _room.CandleChanged -= Burn;

  private void Burn() {
    _flame.Visible = RoomLight.IsCandleLit;
    foreach (var child in _stick.GetChildren())
      (child as GeometryInstance3D)?.SetInstanceShaderParameter(_flash, _flame.Visible && RoomLight.IsDark ? _glow : Colors.Transparent);
  }

  public override void Touch() => _room.TouchCandle();
}
