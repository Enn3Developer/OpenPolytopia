namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A medal that comes down at the end of a match.</summary>
/// <param name="Sheet">Which one.</param>
/// <param name="Whose">Who has got it, if that has to be said.</param>
/// <param name="Note">What else there is to say below it.</param>
public sealed record HungMedal(MedalSheet Sheet, string Whose = "", string Note = "");

/// <summary>
/// New medals, next to the results of a match: somebody lets them down from above on a long ribbon, one at a time, and they swing
/// until they hang still. The card below each of them says what it's for.
/// </summary>
public sealed partial class MedalColumn : TinyStage {
  public const float WIDTH = 236f;
  /// <summary>More than these wouldn't fit on a screen.</summary>
  public const int MOST = 3;

  private const float PITCH = -5f;
  /// <summary>The card, and how much of it is not for the words.</summary>
  private const float CARD = 212f, PADDING = 24f;
  /// <summary>A ribbon bends in this many pieces.</summary>
  private const int PIECES = 16;
  /// <summary>
  /// How the hand that lets them down goes: as if it was on a spring, a little too far and back, but never faster than they would
  /// fall. Otherwise the ribbon would fold.
  /// </summary>
  private const float PULL = 46f, BRAKE = 9.5f, HASTE = 15f;
  /// <summary>They are not let down perfectly straight, nor from the same side.</summary>
  private const float ASIDE = 8f, SWAY = 1.0f, TWIRL = 400f;
  /// <summary>How much faster a hand can make them.</summary>
  private const float PUSH = 1.3f;
  /// <summary>How far to a side they get.</summary>
  private const float REACH = 152f;
  /// <summary>Between a medal and its card.</summary>
  private const float GAP = 5f;
  /// <summary>How tall a medal is, and how far above the window its ribbon goes on, in units of its model.</summary>
  private const float TALL = 0.46f, ABOVE = 0.35f;
  private const double UNFOLDING = 0.24;

  private sealed class Item(MedalSheet sheet, PanelContainer card, float starts) {
    public MedalSheet Sheet { get; } = sheet;
    public PanelContainer Card { get; } = card;
    public HangingMedal? Medal;
    /// <summary>Time from now until it begins to come down.</summary>
    public float Wait = starts;
    /// <summary>How far above its place the hand is, and how fast it goes.</summary>
    public float Above, Speed;
    public bool HasArrived;
    /// <summary>Where its ring is when it hangs still, in pixels from the top.</summary>
    public float Ring;
  }

  private static readonly Vector3 _light = new(-0.5f, 0.75f, 0.85f);

  private readonly Transform3D _wall = new(new Basis(Vector3.Up, Mathf.DegToRad(45f)), Vector3.Zero);
  private readonly List<Item> _items = [];
  private readonly float _scale;
  /// <summary>Room above a medal for the end of its ribbon.</summary>
  private float Ribbon => _scale * 0.13f;

  /// <summary>Whether all of them hang still.</summary>
  public bool IsStill => _items.TrueForAll(item => item.HasArrived && item.Medal is { Dangle.IsStill: true });

  public MedalColumn() : this([]) { }

  /// <param name="medals">Which ones: the first one goes to the bottom.</param>
  /// <param name="starts">Seconds until the first one comes down.</param>
  /// <param name="every">Seconds between one and the next.</param>
  public MedalColumn(IReadOnlyList<HungMedal> medals, float starts = 0f, float every = 1f) : this(medals, starts, every, medals.Count switch { <= 1 => 264f, 2 => 222f, _ => 160f }) { }

  private MedalColumn(IReadOnlyList<HungMedal> medals, float starts, float every, float scale) : base(new Room(REACH, REACH, 360f, 360f), scale, PITCH, 0f) {
    _scale = scale;
    CustomMinimumSize = new Vector2(WIDTH, 0f);
    for (var i = 0; i < Math.Min(MOST, medals.Count); i++) _items.Add(new Item(medals[i].Sheet, CardOf(medals[i]), starts + (i * every)));
  }

  private static PanelContainer CardOf(HungMedal medal) {
    var words = Ui.Paragraph(medal.Sheet.Words, align: HorizontalAlignment.Center).Sized(14);
    words.AddThemeConstantOverride("line_spacing", -1);
    var column = Ui.Column(0);
    if (medal.Whose.Length > 0) {
      var whose = Ui.Text(medal.Whose, "Caption", align: HorizontalAlignment.Center).Sized(14);
      (whose.ClipText, whose.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
      column.AddChild(whose);
    }
    column.AddChild(Ui.Text(medal.Sheet.Name, "Title", align: HorizontalAlignment.Center));
    column.AddChild(words);
    if (medal.Note.Length > 0) column.AddChild(Ui.Paragraph(medal.Note, "Caption", HorizontalAlignment.Center).Sized(14));
    var card = Ui.Panel("Inset", column);
    // The ribbons of the medals further down go behind it.
    (card.MouseFilter, card.Visible, card.ZIndex) = (MouseFilterEnum.Ignore, false, 2);
    return card;
  }

  /// <summary>Nobody can keep their hands off them: a medal goes where the pointer pushes it.</summary>
  public override void _GuiInput(InputEvent @event) {
    if (@event is not InputEventMouseMotion { Position: var at, Relative: var way }) return;
    foreach (var item in _items) {
      if (item is not { HasArrived: true, Medal: { } medal } || at.Y < item.Ring - Ribbon || at.Y > item.Ring + (TALL * _scale)) continue;
      var from = at.X - (Size.X * 0.5f) - (medal.Dangle.Ring.X * _scale);
      if (from * (from - way.X) >= 0f) continue;
      medal.Dangle.Push(Mathf.Clamp(way.X * 0.05f, -PUSH, PUSH), Mathf.Clamp(way.X * 6f, -TWIRL, TWIRL));
      Wake();
    }
  }

  protected override void Furnish() {
    // Next to the window there is nothing else to touch.
    MouseFilter = MouseFilterEnum.Stop;
    Lamp.Basis = Basis.LookingAt(_wall.Basis * -_light);
    foreach (var item in _items) {
      AddChild(item.Card);
      // A paragraph only knows how tall it is once it knows how wide.
      foreach (var text in item.Card.FindChildren("*", nameof(Label), true, false).OfType<Label>()) {
        if (text.ThemeTypeVariation == "Title") text.Fit(text.Text, CARD - PADDING, 20);
        text.Size = new Vector2(CARD - PADDING, 0f);
        text.CustomMinimumSize = new Vector2(CARD - PADDING, text.GetMinimumSize().Y);
      }
    }
    Resized += Measure;
    Measure();
    if (_items.Count > 0) Wake();
  }

  /// <summary>Where the ring of a medal is when it has come down, in pixels from the top; the first of them is the lowest.</summary>
  private float RingOf(int i) {
    var heights = _items.Select(item => Ribbon + (TALL * _scale) + GAP + item.Card.GetCombinedMinimumSize().Y).ToList();
    var gap = Mathf.Clamp((Size.Y - heights.Sum()) / (_items.Count + 1), 2f, 34f);
    var top = (Size.Y - heights.Sum() - (gap * (_items.Count - 1))) * 0.5f;
    for (var above = _items.Count - 1; above > i; above--) top += heights[above] + gap;
    return top + Ribbon;
  }

  private void Measure() {
    if (Size.Y <= 0f) return;
    Reframe(new Room(REACH, REACH, Size.Y * 0.5f, Size.Y * 0.5f));
    for (var i = 0; i < _items.Count; i++) {
      var (item, ring) = (_items[i], RingOf(i));
      item.Card.Size = item.Card.GetCombinedMinimumSize();
      item.Card.Position = new Vector2((Size.X - item.Card.Size.X) * 0.5f, ring + (TALL * _scale) + GAP);
      item.Card.PivotOffset = new Vector2(item.Card.Size.X * 0.5f, 0f);
      if (item.Medal != null && Mathf.IsEqualApprox(item.Ring, ring)) continue;
      // The hand is out of sight above the window, and the ribbon is as long as it takes from there: another window, another ribbon.
      item.Medal?.Remove();
      item.Medal = new HangingMedal(item.Sheet, Bring, (ring / _scale) + ABOVE, PIECES);
      item.Ring = ring;
      (item.Above, item.Speed) = (item.HasArrived ? 0f : (ring / _scale) + TALL + 0.15f, 0f);
      item.Medal.Dangle.MoveTo(HookOf(item));
    }
    Redraw();
  }

  private Vector2 HookOf(Item item) => new(0f, (Size.Y * 0.5f / _scale) + ABOVE + item.Above);

  protected override void Pose() {
    foreach (var item in _items) {
      if (item.Medal is not { } medal) continue;
      foreach (var part in medal.Parts) part.Visible = item.Wait <= 0f;
      // Whoever comes later is in front, and hides the ribbons of the others.
      medal.Place(_wall, _items.IndexOf(item) * 0.12f);
    }
  }

  protected override bool Move(float delta) {
    var isMoving = false;
    for (var i = 0; i < _items.Count; i++) {
      var item = _items[i];
      if (item.Medal is not { } medal) continue;
      if (item.Wait > 0f) {
        item.Wait -= delta;
        isMoving = true;
        if (item.Wait > 0f) continue;
        var side = i % 2 == 0 ? 1f : -1f;
        medal.Dangle.Tilt(ASIDE * side);
        medal.Dangle.Push(-SWAY * side, TWIRL * side);
        SoundManager.Instance?.PlayRustle(0.35f);
      }
      if (item.Above != 0f || item.Speed != 0f) {
        // In small steps, or a slow computer would throw them.
        for (var left = delta; left > 0f; left -= 0.008f) {
          var step = Mathf.Min(left, 0.008f);
          item.Speed += Mathf.Max(-HASTE, (-PULL * item.Above) - (BRAKE * item.Speed)) * step;
          item.Above += item.Speed * step;
          medal.Dangle.Hook = HookOf(item);
          medal.Dangle.Advance(step);
        }
        if (!item.HasArrived && item.Above <= 0f) Arrive(item);
        if (Mathf.Abs(item.Above) < 0.001f && Mathf.Abs(item.Speed) < 0.01f) (item.Above, item.Speed) = (0f, 0f);
        isMoving = true;
        continue;
      }
      isMoving |= medal.Dangle.Advance(delta);
    }
    return isMoving;
  }

  /// <summary>It's down: now one can read what it's for.</summary>
  private static void Arrive(Item item) {
    item.HasArrived = true;
    SoundManager.Instance?.PlayTinkle(0.8f);
    item.Card.Visible = true;
    var unfold = item.Card.CreateTween().SetParallel();
    unfold.TweenProperty(item.Card, "scale", Vector2.One, UNFOLDING).From(new Vector2(0.92f, 0.3f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    unfold.TweenProperty(item.Card, "modulate:a", 1f, UNFOLDING * 0.5).From(0f);
  }
}
