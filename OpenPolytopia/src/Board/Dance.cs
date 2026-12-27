namespace OpenPolytopia;

using Common;
using Godot;

/// <summary>A piece that celebrates: it goes through the steps of its dance, and knocks on the wood whenever it comes down.</summary>
/// <param name="cheer">Which dance.</param>
/// <param name="delay">How long it still waits for its turn.</param>
/// <param name="height">How much higher than the others it jumps: whatever floats hardly does.</param>
/// <param name="middle">How far above its foot its middle is.</param>
internal sealed class Dance(Cheer cheer, float delay = 0f, float height = 1f, float middle = 0.3f) {
  private float _time = -delay;
  private int _landings;

  /// <summary>Where it is, seen from where it stands; nothing as long as it waits.</summary>
  public Transform3D? Pose { get; private set; }
  public bool IsOver { get; private set; }

  public void Move(float delta) {
    _time += delta;
    if (_time < 0f) return;
    var step = Cheers.At(cheer, _time, height, middle);
    if (step is { Knock: > 0f } landed && landed.Landings > _landings) SoundManager.Instance?.PlayKnock(landed.Knock);
    (_landings, Pose, IsOver) = (step?.Landings ?? _landings, step?.Pose, step == null);
  }
}
