namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// A city that people are moving to, as far as its sign is concerned. The lower half of the sign comes out, with a place for everybody that the city
/// needs to grow; and as long as somebody is still on the way it says how things were before they came.
/// </summary>
internal sealed class CityGrowth {
  private const float UNFOLD_TIME = 0.20f, HOP_TIME = 0.30f;

  /// <summary>All the people it is going to have, how many of them are still on their way, and for how long everybody may look at it.</summary>
  private int _people, _coming;
  private float _left;

  /// <summary>How far the lower half of the sign is out, and how far the last one who has moved in is with a hop for joy.</summary>
  public float Unfolded { get; private set; }
  public float Hop { get; private set; } = 1f;
  public bool IsOver => _left <= 0f && Unfolded <= 0f;

  /// <summary>What can be read on the sign now: the level, and the places that are taken on the way to the next one.</summary>
  public (int Level, int Taken) Now {
    get {
      var (here, level) = (_people - _coming, 1);
      while (here >= Settlers.PeopleAt(level + 1)) level++;
      return (level, here - Settlers.PeopleAt(level));
    }
  }

  /// <summary>Changes whenever there is something else to draw.</summary>
  public (int, int, float, float) Look => (_people, _coming, Unfolded, Hop);

  /// <param name="people">How many live there once everybody has arrived, see <see cref="Settlers.PeopleAt"/>.</param>
  /// <param name="coming">How many of them have just left.</param>
  /// <param name="open">How many seconds it stays open.</param>
  public void Expect(int people, int coming, float open) => (_people, _coming, _left) = (people, _coming + coming, Mathf.Max(_left, open));

  public void Arrive(int people) => (_coming, Hop) = (Math.Max(0, _coming - people), 0f);

  public void Move(float delta) {
    _left -= delta;
    Unfolded = Mathf.MoveToward(Unfolded, _left <= 0f ? 0f : 1f, delta / UNFOLD_TIME);
    Hop = Mathf.Min(1f, Hop + (delta / HOP_TIME));
  }
}
