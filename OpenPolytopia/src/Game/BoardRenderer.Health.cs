namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// How the pieces are: whoever is hurt has a band of ivory around the front of the stand, like the dials of miniatures. It never
/// covers anything, however many of them there are. Numbers stay away from the board: they are on the card of a unit, in the note
/// next to the pointer, and in the forecast of a fight.
/// </summary>
public partial class BoardRenderer {
  /// <summary>Points of health between two notches of a dial.</summary>
  private const float NOTCH = 5f;
  /// <summary>How long a wound waits for the blow that it comes from. After that it must have been something else.</summary>
  private const float BLOW = 0.50f;
  /// <summary>What has been lost stays in sight for a moment, and then goes.</summary>
  private const float LOSS_STAYS = 0.40f, LOSS_GOES = 0.60f, REFILL = 0.70f;

  private static readonly StringName _health = "health";
  private static readonly StringName _before = "before";
  private static readonly StringName _notches = "notches";

  internal sealed class HealthDial(Node3D node, List<GeometryInstance3D> bands, float health) {
    public Node3D Node => node;
    /// <summary>What it says now, from 0 to 1. While it changes it's somewhere in between.</summary>
    public float Health { get; private set; } = health;
    /// <summary>What it is going to say.</summary>
    public float Goal { get; set; } = health;
    public Tween? Change { get; set; }
    /// <summary>Whether the blow has still to land.</summary>
    public bool Waits { get; set; }

    public void Show(float health, float before) {
      Health = health;
      foreach (var band in bands) {
        band.SetInstanceShaderParameter(_health, health);
        band.SetInstanceShaderParameter(_before, before);
      }
    }
  }

  private static float HealthAt(ClientGameState state, Vector2I pos, TroopData troop) =>
    state.MaxHpAt(pos) is > 0 and var most ? Mathf.Clamp((float)troop.Hp / most, 0f, 1f) : 1f;

  /// <summary>A dial that fits around the stand of a kind of unit.</summary>
  internal static HealthDial MakeDial(ModelLibrary models, TroopType type, uint maxHp, float health, Edition edition = default) {
    var node = models["markers/dial"].Place(Colors.White, material: GD.Load<Material>(DIAL_MATERIAL), castShadow: false);
    var size = models.RingSize(type, edition);
    node.Scale = new Vector3(size, 1f, size);
    var bands = new List<GeometryInstance3D>();
    CollectMeshes(node, bands);
    foreach (var band in bands) band.SetInstanceShaderParameter(_notches, maxHp / NOTCH);
    var dial = new HealthDial(node, bands, health);
    dial.Show(health, health);
    return dial;
  }

  /// <summary>The dial of a piece, or nothing for those who are well and were before.</summary>
  /// <param name="type">Whose it is.</param>
  /// <param name="health">How much is left.</param>
  /// <param name="maxHp">How much there could be.</param>
  /// <param name="before">What could be seen until now, if anything.</param>
  /// <param name="edition">Which of its bodies it goes around.</param>
  private HealthDial? Dial(TroopType type, float health, uint maxHp, float? before, Edition edition) {
    var shown = before is { } was && Pace < BLUR ? was : health;
    if (health >= 1f && shown >= 1f) return null;
    var dial = MakeDial(_models, type, maxHp, shown, edition);
    dial.Goal = health;
    // Until the blow lands nobody is hurt.
    dial.Node.Visible = shown < 1f;
    return dial;
  }

  /// <summary>Shows how a piece is after something that wasn't a blow.</summary>
  public void ShowHealth(Vector2I tile) {
    EnsureInitialized();
    if (_pieces.TryGetValue(tile, out var piece)) Settle(piece, now: true);
  }

  /// <summary>
  /// Whoever has just come from another tile wasn't hurt here: until a moment ago somebody else stood there, maybe the segment in
  /// front of it.
  /// </summary>
  private static void ShowAtOnce(Piece piece) {
    if (piece.Dial is not { } dial) return;
    dial.Change?.Kill();
    dial.Waits = false;
    dial.Show(dial.Goal, dial.Goal);
    dial.Node.Visible = dial.Goal < 1f;
  }

  /// <summary>A dial goes back below the stand that it came from.</summary>
  private static void SlipAway(HealthDial dial, Tween tween) {
    tween.TweenProperty(dial.Node, "scale", dial.Node.Scale * new Vector3(0.80f, 1f, 0.80f), 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    tween.TweenCallback(Callable.From(() => dial.Node.Visible = false));
  }

  /// <summary>When everything is over nobody counts the wounds any more.</summary>
  private void PutDialsAway() {
    foreach (var piece in _pieces.Values) {
      if (piece.Dial is not { } dial) continue;
      dial.Change?.Kill();
      // A blow that hasn't landed yet doesn't matter any more either.
      (dial.Waits, dial.Goal) = (false, dial.Health);
      if (dial.Node.Visible) SlipAway(dial, dial.Change = Animate(dial.Node));
    }
  }

  /// <summary>Lets the dial of a piece go where it has to: right now if something hits it, or after a while on its own.</summary>
  private void Settle(Piece piece, bool now) {
    if (piece.Dial is not { } dial || !IsInstanceValid(dial.Node) || Mathf.IsEqualApprox(dial.Health, dial.Goal)) return;
    dial.Change?.Kill();
    dial.Waits = !now;
    dial.Change = Animate(dial.Node);
    if (!now) {
      dial.Change.TweenInterval(BLOW);
      dial.Change.TweenCallback(Callable.From(() => Settle(piece, now: true)));
      return;
    }

    var (from, to) = (dial.Health, dial.Goal);
    if (to > from) {
      dial.Change.TweenMethod(Callable.From<float>(health => dial.Show(health, health)), from, to, REFILL).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
      // Whoever is as good as new doesn't need it any more.
      if (to >= 1f) SlipAway(dial, dial.Change);
      return;
    }

    dial.Show(to, from);
    dial.Change.TweenInterval(LOSS_STAYS);
    if (!dial.Node.Visible) {
      var size = dial.Node.Scale;
      (dial.Node.Visible, dial.Node.Scale) = (true, size * new Vector3(0.80f, 1f, 0.80f));
      dial.Change.Parallel().TweenProperty(dial.Node, "scale", size, 0.20f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
    dial.Change.TweenMethod(Callable.From<float>(before => dial.Show(to, before)), from, to, LOSS_GOES).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
  }
}
