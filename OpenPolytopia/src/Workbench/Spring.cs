namespace OpenPolytopia;

using Godot;

/// <summary>Something that swings around the place where it wants to be, until it comes to rest there. It's the same however often one looks.</summary>
/// <param name="pace">How fast it swings.</param>
/// <param name="loss">How soon it stops.</param>
internal struct Spring(float pace, float loss) {
  public float Value, Speed;

  public void Move(float delta, float goal = 0f) {
    var way = Value - goal;
    var (sin, cos) = (Mathf.Sin(pace * delta), Mathf.Cos(pace * delta));
    var (left, swing) = (Mathf.Exp(-loss * delta), (Speed + (loss * way)) / pace);
    (Value, Speed) = (goal + (left * ((way * cos) + (swing * sin))), left * ((Speed * cos) - (((loss * swing) + (pace * way)) * sin)));
  }

  /// <summary>Whether nobody could see it move any more. Then it doesn't.</summary>
  public bool Rests(float goal = 0f) {
    if (Mathf.Abs(Value - goal) > 0.002f || Mathf.Abs(Speed) > 0.03f) return false;
    (Value, Speed) = (goal, 0f);
    return true;
  }
}
