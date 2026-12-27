namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>A piece that comes out of a box, and what it does afterwards.</summary>
/// <param name="stage">Where it is.</param>
/// <param name="place">Its place on the floor of the box.</param>
/// <param name="yaw">Where it looks.</param>
/// <param name="size">How large it is.</param>
/// <param name="make">Builds it in an edition; the number says the how many-th it is of those who take turns here.</param>
internal sealed class BoxFigure(TinyStage stage, Vector3 place, float yaw, float size, Func<Edition, int, Func<ModelLibrary, Node3D>> make) {
  public const float SWAP = 0.42f;
  private const float JUMP = 0.62f, HIGH_JUMP = 0.62f, CROUCH = 0.07f, SWAP_HEIGHT = 0.30f, MIDDLE = 0.34f;

  private Spring _squash = new(19f, 7f);
  private (Edition Look, int Which) _next;
  private float? _out, _swap;
  private bool _hasChanged;
  private Dance? _dance;

  public Node3D Node { get; private set; } = null!;
  /// <summary>Whether it's there to be seen.</summary>
  public bool IsOut { get; set; }

  public void Dress(Edition look, int which) {
    Node?.QueueFree();
    _next = (look, which);
    Node = stage.Bring(make(look, which));
  }

  public void JumpOut() => (_out, IsOut) = (0f, true);
  /// <summary>What it stands on has come down.</summary>
  public void Shake() => _squash.Speed += 11f;
  public void Dance(Cheer cheer, float delay) => _dance = new Dance(cheer, delay, middle: MIDDLE);

  /// <summary>In the air it turns into something else.</summary>
  public void Turn(Edition look, int which, float delay) {
    if ((look, which) == _next) return;
    _next = (look, which);
    // Whoever is still crouching or on the way up takes the newest one along.
    if (_swap is null || _hasChanged) (_swap, _hasChanged) = (-delay, false);
  }

  public bool Move(float delta) {
    if (_out is { } way) {
      _out = way + delta;
      if (_out >= JUMP) {
        _out = null;
        Land(0.42f);
      }
    }
    if (_swap is { } time) Swap(time, time + delta);
    _dance?.Move(delta);
    if (_dance is { IsOver: true }) _dance = null;
    _squash.Move(delta);
    return !_squash.Rests() || _out != null || _swap != null || _dance != null;
  }

  private void Swap(float before, float now) {
    _swap = now;
    if (before < 0f && now >= 0f) _squash.Speed += 15f;
    if (now >= CROUCH + (SWAP * 0.5f) && !_hasChanged) {
      _hasChanged = true;
      Dress(_next.Look, _next.Which);
    }
    if (now < CROUCH + SWAP) return;
    _swap = null;
    Land(0.35f);
  }

  private void Land(float loud) {
    _squash.Speed += 17f;
    SoundManager.Instance?.PlayKnock(loud);
  }

  /// <param name="floor">What it stands on.</param>
  public void Pose(Transform3D floor) {
    Node.Visible = IsOut;
    if (!IsOut) return;
    var (at, grown, stance) = (place, 1f, _dance?.Pose ?? Transform3D.Identity);
    if (_out is { } way) {
      var t = way / JUMP;
      (at, grown) = ((place * t) + new Vector3(0f, 4f * t * (1f - t) * HIGH_JUMP, 0f), Mathf.SmoothStep(0f, 0.55f, t + 0.12f));
      stance = new Transform3D(new Basis(Vector3.Up, (1f - t) * -2.4f), Vector3.Zero);
    }
    if (_swap is >= CROUCH and var time) {
      var t = Mathf.Clamp((time - CROUCH) / SWAP, 0f, 1f);
      stance = new Transform3D(new Basis(Vector3.Up, Mathf.SmoothStep(0f, 1f, t) * Mathf.Tau), new Vector3(0f, 4f * t * (1f - t) * SWAP_HEIGHT, 0f));
    }
    var (wide, tall) = (1f + (0.16f * _squash.Value), 1f - (0.24f * _squash.Value));
    Node.Transform = floor * new Transform3D(new Basis(Vector3.Up, yaw), at) * stance * new Transform3D(Basis.FromScale(new Vector3(wide, tall, wide) * size * grown), Vector3.Zero);
  }
}
