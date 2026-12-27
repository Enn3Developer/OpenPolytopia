namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>An alarm clock that tells the right time: who waits for midnight can wait here.</summary>
internal sealed partial class AlarmClock : TableThing {
  /// <summary>The middle of its face.</summary>
  private static readonly Vector3 _axis = new(0f, 0.500f, 0.126f);
  private const float LONG = 0.262f, SHORT = 0.170f, RINGING = 0.80f;

  private readonly Track _track = null!;
  private readonly Node3D _hours = null!, _minutes = null!;

  public AlarmClock() { }

  public AlarmClock(ModelLibrary models) {
    Add(models["occasions/clock"]);
    Node3D Hand(float length, float width, float rise) {
      var hand = Add(models["occasions/clock_hand"], place: _axis + new Vector3(0f, 0f, rise));
      hand.Scale = new Vector3(width, length, 0.35f);
      return hand;
    }
    (_hours, _minutes, _track) = (Hand(SHORT, 0.30f, 0.004f), Hand(LONG, 0.22f, 0.014f), AddTrack());
    Tell(TableClock.Now);
  }

  /// <summary>Puts the hands where they have to be.</summary>
  public void Tell(DateTime now) {
    static void Turn(Node3D hand, double share) => hand.Basis = new Basis(Vector3.Forward, (float)(share * Math.Tau)) * Basis.FromScale(hand.Basis.Scale);
    Turn(_hours, now.TimeOfDay.TotalHours % 12.0 / 12.0);
    Turn(_minutes, now.TimeOfDay.TotalMinutes % 60.0 / 60.0);
  }

  /// <summary>It rings, and dances on its feet because of that.</summary>
  public override void Touch() {
    if (IsMoving) return;
    var (rest, right, near) = (Whole.Transform, Right, Near);
    SoundManager.Instance?.PlayRing();
    _track.Then(RINGING, t => {
      var (shake, tired) = (Mathf.Sin(t * RINGING * Mathf.Tau * 21f), 1f - (t * t));
      Whole.Transform = new Transform3D(new Basis(near, 0.045f * shake * tired) * rest.Basis, rest.Origin + (right * 0.012f * shake * tired) + new Vector3(0f, 0.022f * Mathf.Abs(shake) * tired, 0f));
    }, 0.2f);
  }
}
