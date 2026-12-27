namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>A bit of colored paper in the air: it's thrown like a stone and falls like a feather.</summary>
internal sealed class PaperChip(Node3D node, Vector3 at, Vector3 speed, int seed) {
  private const int HANDFUL = 30;
  /// <summary>Down there nobody sees it any more, and after some time nobody looks.</summary>
  private const float FLOOR = -0.9f, LONGEST = 3.4f;
  private float _time;

  public bool IsGone => at.Y < FLOOR || _time > LONGEST;
  public void Remove() => node.QueueFree();

  /// <summary>Everything that flies out of a box when it opens.</summary>
  /// <param name="stage">Who gets the paper.</param>
  /// <param name="color">The paint of the player.</param>
  /// <param name="height">How high above the table it begins.</param>
  public static IEnumerable<PaperChip> Handful(TinyStage stage, Color color, float height) {
    Color[] colors = [Color.FromHtml("#F4C548"), Color.FromHtml("#FFF3D6"), color, color.Lightened(0.35f)];
    for (var i = 0; i < HANDFUL; i++) {
      var (angle, far) = (Mathf.Tau * i * 0.618f, 0.35f + (1.5f * Mathf.PosMod(i * 0.377f, 1f)));
      var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
      yield return new PaperChip(stage.Bring($"fx/confetti_{"abc"[i % 3]}", colors[i % colors.Length]), (way * 0.18f) + new Vector3(0f, height, 0f),
        (way * far) + new Vector3(0f, 3.1f + (2.3f * Mathf.PosMod(i * 0.529f, 1f)), 0f), i);
    }
  }

  public void Fly(float delta) {
    _time += delta;
    var fall = speed.Y < 0f ? 7f : 1.1f;
    speed += new Vector3(-speed.X * 1.5f, -9f - (speed.Y * fall), -speed.Z * 1.5f) * delta;
    at += (speed + (new Vector3(Mathf.Sin((_time * 5f) + seed), 0f, Mathf.Cos((_time * 4f) + (seed * 2f))) * 0.22f)) * delta;
  }

  public void Pose(Transform3D table) => node.Transform = table * new Transform3D(
    new Basis(new Vector3(Mathf.Sin(seed), 0.3f, Mathf.Cos(seed)).Normalized(), _time * (6f + (seed % 5))) * Basis.FromScale(Vector3.One * 0.62f), at);
}
