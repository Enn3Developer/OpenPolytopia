namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>Anything that only trembles a little when it's touched.</summary>
internal sealed partial class Trinket : TableThing {
  public Trinket() { }
  public Trinket(PieceModel model, Color? tint = null) => Add(model, tint);
  public override void Touch() { }
}

/// <summary>It burns when it's dark, unless somebody has blown it out.</summary>
internal sealed partial class Candle : TableThing {
  private static readonly StringName _flash = "flash";
  /// <summary>Where the flame starts.</summary>
  private static readonly Vector3 _wick = new(0.018f, 0.955f, 0.006f);
  /// <summary>The flame shines through the wax and on the brass below it.</summary>
  private static readonly Color _glow = new(1f, 0.66f, 0.30f, 0.30f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _stick = null!, _flame = null!;

  public Candle() { }

  public Candle(ModelLibrary models, RoomLight room) {
    _room = room;
    _stick = Add(models["table/candle"]);
    _flame = AddLight(models["table/flame"], _wick);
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

/// <summary>Three of them: two are talking, and the third has fallen asleep. On some days they wear a hat.</summary>
internal sealed partial class Meeples : TableThing {
  private const float HEAD = 0.336f;

  /// <summary>Where each of them is, which way it looks, and its color.</summary>
  private static readonly (Vector3 Place, float Yaw, bool Lies, Color Paint)[] _group = [
    (Vector3.Zero, 35f, false, Color.FromHtml("#C13A40")), (new Vector3(0.42f, 0f, -0.12f), 62f, false, Color.FromHtml("#3DA3BC")), (new Vector3(0.22f, 0.055f, 0.42f), 120f, true, Color.FromHtml("#DBA63A")),
  ];

  private readonly List<Node3D> _meeples = [];

  public Meeples() { }

  /// <param name="models">Where they come from.</param>
  /// <param name="hat">The model of what they have on their heads.</param>
  /// <param name="hats">Its colors.</param>
  public Meeples(ModelLibrary models, string? hat = null, params Color[] hats) {
    foreach (var (place, yaw, lies, paint) in _group) {
      var meeple = Add(models["table/meeple"], paint);
      meeple.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Basis(Vector3.Right, lies ? -Mathf.Pi * 0.5f : 0f), place);
      if (hat != null) {
        var piece = models[hat].Place(hats.Length > 0 ? hats[_meeples.Count % hats.Length] : Colors.White);
        piece.Position = new Vector3(0f, HEAD, 0f);
        meeple.AddChild(piece);
      }
      _meeples.Add(meeple);
    }
    Body = new Aabb(new Vector3(-0.22f, 0f, -0.32f), new Vector3(0.86f, 0.42f, 0.96f));
  }

  public override void Touch() { }
}
