namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>Whether somebody gets into a box.</summary>
internal enum BoxState { Locked, Ready, Open }

/// <summary>
/// The box of a special edition on the turntable. As long as nobody has the key it only rattles. With the key at hand something in there can't wait any
/// more; and when it turns, the lock jumps off, nobody sees where the lid goes, the sides fall open, and there they are. Everybody who was in there comes
/// by once. After that, whoever knocks gets to see the next two.
/// </summary>
internal sealed partial class BoxStage : Turntable {
  private const float SCALE = 197f, PITCH = -23f, AIM = 0.60f;
  /// <summary>What has to be seen of the table, and above it as long as nothing goes further up.</summary>
  private const float ABOVE = 292f, BELOW = 188f, BESIDE = 230f;
  /// <summary>How much later than somebody takes one box away the next one falls.</summary>
  private const float GAP = 0.24f;

  private readonly List<EditionBox> _boxes = [];

  /// <summary>The key has turned, and everybody can see what was in there.</summary>
  public event Action? Opened;
  /// <summary>Somebody has knocked on a box that they have the key for.</summary>
  public event Action? Touched;

  internal IReadOnlyList<EditionBox> Boxes => _boxes;
  private EditionBox? Current => _boxes.LastOrDefault();
  /// <summary>What can be seen of the box that is on the table, or on its way there.</summary>
  internal (TribeType Tribe, BoxState State, bool IsBusy)? Now => Current is { } box ? (box.Tribe, box.State, box.IsBusy) : null;

  public BoxStage() : base(new Room(BESIDE, BESIDE, ABOVE, BELOW), SCALE, PITCH, AIM, CursorShape.PointingHand) { }

  protected override void SetUp() {
    foreach (var box in _boxes) box.Build();
    LookUp();
  }

  /// <summary>As long as something is in the air there is more to see: up to the edge of the window.</summary>
  private void LookUp() {
    var above = _boxes.Exists(box => box.IsBusy) ? Mathf.Max(ABOVE, GetGlobalTransformWithCanvas().Origin.Y + (Size.Y * 0.5f)) : ABOVE;
    Reframe(new Room(BESIDE, BESIDE, above, BELOW));
  }

  /// <summary>Puts another box on the table; the one that was there has to go.</summary>
  /// <param name="edition">Whose box it is, and which pieces stand in it at the moment if it's open.</param>
  /// <param name="state">Whether it's locked.</param>
  /// <param name="kit">What else there is to see of a set.</param>
  /// <param name="color">The paint.</param>
  public void Show(Edition edition, BoxState state, Kit kit, Color color) {
    // Whether somebody has the key can't be seen from outside. A box that is open isn't the same any more.
    if (Current is { } now && now.Tribe == edition.Tribe && (now.IsOpening || (now.State == BoxState.Open) == (state == BoxState.Open))) {
      if (!now.IsOpening) now.State = state;
      now.Wear(edition);
      Start();
      return;
    }
    Current?.Leave();
    var next = new EditionBox(this, edition, state, kit, color) { Arrives = _boxes.Count > 0 ? -GAP : null };
    next.Opened += () => Opened?.Invoke();
    _boxes.Add(next);
    Straighten();
    if (!IsLaid) return;
    next.Build();
    LookUp();
    Start();
  }

  /// <summary>Something begins to move. Whatever has just been put there goes to its place, or out of sight, before anybody can see it.</summary>
  private void Start() {
    Wake();
    Arrange();
  }

  /// <summary>Turns the key. If the box is still on its way down, it waits for it next to the lock.</summary>
  /// <returns>Whether there is a lock for it.</returns>
  public bool Open() {
    if (Current is not { State: BoxState.Ready, IsOpening: false } box) return false;
    box.Unlock();
    LookUp();
    Start();
    return true;
  }

  protected override void Tap() => Poke();

  /// <summary>Somebody touches what is on the table.</summary>
  internal void Poke() {
    if (Current is not { IsBusy: false } box) return;
    if (box.State == BoxState.Ready) Touched?.Invoke();
    else box.Poke();
    Wake();
  }

  protected override bool MoveOnIt(float delta) {
    var moves = false;
    foreach (var box in _boxes.ToList()) {
      moves |= box.Move(delta);
      if (!box.HasLeft) continue;
      box.Remove();
      _boxes.Remove(box);
    }
    if (!_boxes.Exists(box => box.IsBusy)) LookUp();
    return moves;
  }

  protected override void PoseOn(Transform3D table) {
    foreach (var box in _boxes) box.Pose(table);
  }
}
