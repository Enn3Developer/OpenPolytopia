namespace OpenPolytopia;

using System;
using Godot;

/// <summary>A box with a lid. It keeps its secret until it's time.</summary>
internal sealed partial class Present : TableThing {
  /// <summary>How high the box is, without its lid.</summary>
  private const float TALL = 0.40f;

  private readonly Node3D _lid = null!;

  public Present() { }

  public Present(ModelLibrary models, Color paper) {
    Add(models["occasions/gift"], paper);
    _lid = Add(models["occasions/gift_lid"], paper, new Vector3(0f, TALL, 0f));
  }

  public override void Touch() { }
}

/// <summary>There is a light in it, day and night, until somebody puts it out.</summary>
internal sealed partial class Lantern : TableThing {
  /// <summary>How far in front of it the light falls on the cloth.</summary>
  private const float SPILL = 0.75f;

  private readonly RoomLight? _room;
  private readonly Node3D _light = null!;

  public Lantern() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="room">The room that it lights, if it's large enough for that.</param>
  public Lantern(ModelLibrary models, RoomLight? room) {
    _room = room;
    Add(models["occasions/pumpkin"]);
    _light = AddLight(models["occasions/pumpkin_light"], Vector3.Zero);
  }

  public override void _Ready() => Shine();
  public override void _ExitTree() => _room?.PutLantern(null);

  private void Shine() => _room?.PutLantern(_light.Visible ? Transform * new Vector3(0f, 0f, SPILL) : null);

  public override void Touch() {
    _light.Visible = !_light.Visible;
    Shine();
  }
}

/// <summary>An alarm clock that tells the right time: who waits for midnight can wait here.</summary>
internal sealed partial class AlarmClock : TableThing {
  /// <summary>The middle of its face.</summary>
  private static readonly Vector3 _axis = new(0f, 0.500f, 0.126f);
  private const float LONG = 0.262f, SHORT = 0.170f;

  private readonly Node3D _hours = null!, _minutes = null!;

  public AlarmClock() { }

  public AlarmClock(ModelLibrary models) {
    Add(models["occasions/clock"]);
    Node3D Hand(float length, float width, float rise) {
      var hand = Add(models["occasions/clock_hand"], place: _axis + new Vector3(0f, 0f, rise));
      hand.Scale = new Vector3(width, length, 0.35f);
      return hand;
    }
    (_hours, _minutes) = (Hand(SHORT, 0.30f, 0.004f), Hand(LONG, 0.22f, 0.014f));
    Tell(TableClock.Now);
  }

  /// <summary>Puts the hands where they have to be.</summary>
  public void Tell(DateTime now) {
    static void Turn(Node3D hand, double share) => hand.Basis = new Basis(Vector3.Forward, (float)(share * Math.Tau)) * Basis.FromScale(hand.Basis.Scale);
    Turn(_hours, now.TimeOfDay.TotalHours % 12.0 / 12.0);
    Turn(_minutes, now.TimeOfDay.TotalMinutes % 60.0 / 60.0);
  }

  public override void Touch() { }
}

/// <summary>A painted egg that lies on its side.</summary>
internal sealed partial class PaintedEgg : TableThing {
  private const float THICK = 0.155f;

  private readonly Node3D _egg = null!;

  public PaintedEgg() { }

  /// <param name="model">With its middle at the origin and the small end up.</param>
  /// <param name="paint">What it was dipped in.</param>
  /// <param name="roll">Which side of it is up, in degrees.</param>
  public PaintedEgg(PieceModel model, Color paint, float roll) {
    _egg = Add(model, paint);
    _egg.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(82f)) * new Basis(Vector3.Up, Mathf.DegToRad(roll)), new Vector3(0f, THICK, 0f));
    Body = _egg.Transform * Body;
  }

  public override void Touch() { }
}
