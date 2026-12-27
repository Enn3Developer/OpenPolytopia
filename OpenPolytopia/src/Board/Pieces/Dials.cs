namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Lets the dials of the pieces show what has happened to them. A wound waits for the blow that it comes from.</summary>
internal sealed class Dials(BoardRenderer board) : BoardPart(board) {
  /// <summary>Points of health between two notches of a dial.</summary>
  private const float NOTCH = 5f;

  /// <summary>How long a wound waits for the blow that it comes from. After that it must have been something else.</summary>
  private const float BLOW = 0.50f;

  /// <summary>What has been lost stays in sight for a moment, and then goes.</summary>
  private const float LOSS_STAYS = 0.40f, LOSS_GOES = 0.60f, REFILL = 0.70f;

  private static readonly StringName _notches = "notches";

  public static float HealthAt(ClientGameState state, Vector2I pos, TroopData troop) =>
    state.MaxHpAt(pos) is > 0 and var most ? Mathf.Clamp((float)troop.Hp / most, 0f, 1f) : 1f;

  /// <summary>A dial that fits around the stand of a kind of unit.</summary>
  public static HealthDial Make(ModelLibrary models, TroopType type, uint maxHp, float health, Edition edition = default) {
    var node = models["markers/dial"].Place(Colors.White, material: GD.Load<Material>(Materials.DIAL), castShadow: false);
    var size = models.RingSize(type, edition);
    node.Scale = new Vector3(size, 1f, size);
    var bands = node.Meshes();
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
  public HealthDial? DialFor(TroopType type, float health, uint maxHp, float? before, Edition edition) {
    var shown = before is { } was && !Board.IsTooFast ? was : health;
    if (health >= 1f && shown >= 1f) return null;
    var dial = Make(Models, type, maxHp, shown, edition);
    dial.Goal = health;
    // Until the blow lands nobody is hurt.
    dial.Node.Visible = shown < 1f;
    return dial;
  }

  /// <summary>Shows how a piece is after something that wasn't a blow.</summary>
  public void Show(Vector2I tile) {
    if (Pieces.All.TryGetValue(tile, out var piece)) Settle(piece, now: true);
  }

  /// <summary>
  /// Whoever has just come from another tile wasn't hurt here: until a moment ago somebody else stood there, maybe the segment in
  /// front of it.
  /// </summary>
  public static void ShowAtOnce(Piece piece) {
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
  public void PutAway() {
    foreach (var piece in Pieces.All.Values) {
      if (piece.Dial is not { } dial) continue;
      dial.Change?.Kill();
      // A blow that hasn't landed yet doesn't matter any more either.
      (dial.Waits, dial.Goal) = (false, dial.Health);
      if (dial.Node.Visible) SlipAway(dial, dial.Change = Effects.Animate(dial.Node));
    }
  }

  /// <summary>Lets the dial of a piece go where it has to: right now if something hits it, or after a while on its own.</summary>
  public void Settle(Piece piece, bool now) {
    if (piece.Dial is not { } dial || !IsInstanceValid(dial.Node) || Mathf.IsEqualApprox(dial.Health, dial.Goal)) return;
    dial.Change?.Kill();
    dial.Waits = !now;
    dial.Change = Effects.Animate(dial.Node);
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
