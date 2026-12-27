namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>
/// A wooden board with a peg for every medal. The ones that have been earned hang there, and swing when they are touched; where
/// the others go there is only their shape, as in a workshop where every tool has its place. New ones come down one at a time.
/// </summary>
public partial class MedalShelf : TinyStage {
  private const string MARK = "res://assets/materials/medal_mark.tres";
  private const int ROW = 10;
  private const float SCALE = 150f, PITCH = -7f;
  /// <summary>The board, in units of the models: how tall it is, how wide its ends are, and where its front is.</summary>
  private const float TALL = 1.56f, END = 0.07f, FRONT = -0.076f;
  /// <summary>From the top of the board to the first row of pegs, and from there to the second.</summary>
  private const float FIRST = 0.128f, NEXT = 0.712f;
  /// <summary>How much of the shelf sticks out of its place, for the ledge and for its shadow.</summary>
  private const float MARGIN = 14f;
  /// <summary>A medal falls on its peg, hops once, and leaves some time to the next one.</summary>
  private const float FALL = 0.48f, HOP = 0.16f, HOP_HEIGHT = 0.035f, BETWEEN = 0.70f, IN_FRONT = 0.24f;

  /// <summary>A peg, and what belongs there.</summary>
  private sealed class Place(MedalSheet sheet, MedalSpot spot, Node3D peg) {
    public MedalSheet Sheet { get; } = sheet;
    public MedalSpot Spot { get; } = spot;
    public Node3D Peg { get; } = peg;
    public Vector2 Hook;
    public Node3D? Mark;
    public HangingMedal? Medal;
    /// <summary>Since when it's falling; before 0 it waits for its turn, and it's null when it's there.</summary>
    public float? Falling;
  }

  /// <summary>From where the light comes, for whoever looks at the board: every medal has to leave a shadow on it.</summary>
  private static readonly Vector3 _light = new(-0.42f, 0.86f, 0.72f);

  private readonly Transform3D _wall = new(new Basis(Vector3.Up, Mathf.DegToRad(45f)), Vector3.Zero);
  private readonly List<Place> _places = [];
  private Node3D? _board;
  private readonly Node3D[] _ends = new Node3D[2];
  private MedalsPacket _shelf = new();
  /// <summary>How far above the board one has to look: new medals come from the top of the window.</summary>
  private float _above = MARGIN;

  /// <summary>How many medals are there, or on their way.</summary>
  public int Count => _places.Count(place => place.Medal != null);
  /// <summary>Whether some medal is still coming down.</summary>
  public bool IsBusy => _places.Exists(place => place.Falling != null);

  public MedalShelf() : base(new Room(400f, 400f, (TALL * SCALE * 0.5f) + MARGIN, (TALL * SCALE * 0.5f) + MARGIN), SCALE, PITCH, -TALL * 0.5f) =>
    CustomMinimumSize = new Vector2(0f, TALL * SCALE);

  protected override void Furnish() {
    Lamp.Basis = Basis.LookingAt(_wall.Basis * -_light);
    _board = Bring("medals/shelf", Colors.White);
    for (var i = 0; i < 2; i++) _ends[i] = Bring("medals/shelf_end", Colors.White);
    foreach (var sheet in MedalCatalog.All) {
      var spot = new MedalSpot(sheet);
      AddChild(spot);
      var place = new Place(sheet, spot, Bring("medals/peg", Colors.White));
      spot.Touched += (speed, isClick) => Touch(place, speed, isClick);
      _places.Add(place);
    }
    Resized += Measure;
    Show(_shelf);
    Measure();
  }

  /// <summary>Hangs what somebody has earned. What is new falls on its peg while they look.</summary>
  public void Show(MedalsPacket shelf) {
    ArgumentNullException.ThrowIfNull(shelf);
    _shelf = shelf;
    if (_board == null) return;
    Hang();
    if (IsBusy) {
      LookUp(GetGlobalTransformWithCanvas().Origin.Y + MARGIN);
      Wake();
    }
    else Redraw();
  }

  private void LookUp(float above) {
    _above = Mathf.Max(MARGIN, above);
    Reframe(new Room((Size.X * 0.5f) + MARGIN, (Size.X * 0.5f) + MARGIN, (TALL * SCALE * 0.5f) + _above, (TALL * SCALE * 0.5f) + MARGIN));
  }

  private void Hang() {
    var turn = 0;
    foreach (var place in _places) {
      var entry = _shelf.Medals.Find(medal => medal.Medal == place.Sheet.Medal);
      place.Spot.Describe(entry, MedalCatalog.ProgressOf(place.Sheet.Medal, _shelf));
      if (entry == null) {
        place.Medal?.Remove();
        (place.Medal, place.Falling) = (null, null);
        if (place.Mark == null && !MedalRules.IsSecret(place.Sheet.Medal)) place.Mark = Paint(place.Sheet);
        continue;
      }
      if (place.Medal != null) continue;
      place.Medal = new HangingMedal(place.Sheet, Bring);
      place.Medal.Dangle.MoveTo(place.Hook);
      if (entry.IsNew) place.Falling = -0.35f - (turn++ * BETWEEN);
      else Unmark(place);
    }
  }

  /// <summary>The shape of a medal on the board: the same model, as thin as paint.</summary>
  private Node3D Paint(MedalSheet sheet) {
    var mark = Bring(sheet.Model, Colors.White);
    foreach (var part in mark.GetChildren().OfType<MeshInstance3D>()) (part.MaterialOverride, part.CastShadow) = (GD.Load<Material>(MARK), GeometryInstance3D.ShadowCastingSetting.Off);
    return mark;
  }

  private static void Unmark(Place place) {
    place.Mark?.QueueFree();
    place.Mark = null;
  }

  /// <summary>The board is as wide as there is room for, and the pegs share it.</summary>
  private void Measure() {
    if (Size.X <= 0f) return;
    var half = Size.X * 0.5f;
    var width = (half * 2f / SCALE) - (END * 2f);
    _board!.Transform = _wall * new Transform3D(Basis.FromScale(new Vector3(width, 1f, 1f)), Vector3.Zero);
    for (var i = 0; i < 2; i++) _ends[i].Transform = _wall * new Transform3D(Basis.FromScale(new Vector3(i == 0 ? -1f : 1f, 1f, 1f)), new Vector3(width * (i == 0 ? -0.5f : 0.5f), 0f, 0f));
    for (var i = 0; i < _places.Count; i++) {
      var place = _places[i];
      place.Hook = new Vector2(width * (((i % ROW) + 0.5f) / ROW - 0.5f), -FIRST - (i / ROW * NEXT));
      if (place.Falling == null) place.Medal?.Dangle.MoveTo(place.Hook);
      place.Spot.Size = new Vector2(width / ROW, NEXT) * SCALE;
    }
    LookUp(_above);
    Redraw();
  }

  protected override void Pose() {
    foreach (var place in _places) {
      place.Peg.Transform = _wall * new Transform3D(Basis.Identity, new Vector3(place.Hook.X, place.Hook.Y, 0f));
      place.Spot.Position = (Size * 0.5f) + OnScreen(_wall * new Vector3(place.Hook.X, place.Hook.Y - (NEXT * 0.45f), 0f)) - (place.Spot.Size * 0.5f);
      if (place.Mark != null) place.Mark.Transform = _wall * new Transform3D(Basis.FromScale(new Vector3(1f, 1f, 0.01f)), new Vector3(place.Hook.X, place.Hook.Y - HangingMedal.SHORTEST, FRONT + 0.002f));
      if (place.Medal is not { } medal) continue;
      foreach (var part in medal.Parts) part.Visible = place.Falling is null or >= 0f;
      medal.Place(_wall, place.Falling is { } time ? IN_FRONT * (1f - Mathf.SmoothStep(FALL * 0.72f, FALL, time)) : 0f);
    }
  }

  protected override bool Move(float delta) {
    var (isMoving, wasBusy) = (false, IsBusy);
    foreach (var place in _places) {
      if (place.Medal is not { } medal) continue;
      if (place.Falling is { } time) Fall(place, medal, time, time + delta);
      isMoving |= medal.Dangle.Advance(delta) | place.Falling != null;
    }
    if (wasBusy && !IsBusy) LookUp(MARGIN);
    return isMoving;
  }

  private void Fall(Place place, HangingMedal medal, float before, float now) {
    place.Falling = now < FALL + HOP ? now : null;
    if (now < FALL) {
      var s = Mathf.Max(0f, now / FALL);
      // From out of sight, faster and faster.
      medal.Dangle.MoveTo(place.Hook + new Vector2(0f, ((_above / SCALE) - place.Hook.Y + NEXT) * (1f - (s * s))));
      return;
    }
    if (before < FALL) {
      medal.Dangle.MoveTo(place.Hook);
      var side = place.Hook.X < 0f ? 1f : -1f;
      medal.Dangle.Push(0.95f * side, 55f * side);
      Unmark(place);
      place.Spot.Reveal();
      SoundManager.Instance?.PlayKnock(0.5f);
      SoundManager.Instance?.PlayTinkle(0.6f);
      // The whole board feels it, and whoever is closest the most.
      foreach (var other in _places) {
        if (other != place && other is { Medal: { } neighbor, Falling: null }) neighbor.Dangle.Push(Mathf.Sign(other.Hook.X - place.Hook.X) * 0.10f / (0.4f + other.Hook.DistanceTo(place.Hook)));
      }
    }
    var hop = Mathf.Min(1f, (now - FALL) / HOP);
    medal.Dangle.Hook = place.Hook + new Vector2(0f, 4f * HOP_HEIGHT * hop * (1f - hop));
  }

  private void Touch(Place place, float speed, bool isClick) {
    if (place is not { Medal: { } medal, Falling: null }) return;
    medal.Dangle.Push(speed, speed * 30f);
    if (isClick) SoundManager.Instance?.PlayTinkle(0.5f);
    Wake();
  }

  /// <summary>Where the pointer finds a medal, or the place of one: it tells what it's for.</summary>
  public sealed partial class MedalSpot : Control {
    private const float WORDS = 250f;
    private readonly MedalSheet _sheet;
    private MedalEntry? _entry;
    private string _progress = "";
    private bool _isKnown;

    /// <summary>Somebody has touched it, going to the right for positive numbers, or has clicked it.</summary>
    public event Action<float, bool>? Touched;

    public MedalSpot() : this(MedalCatalog.All[0]) { }

    public MedalSpot(MedalSheet sheet) {
      _sheet = sheet;
      MouseFilter = MouseFilterEnum.Pass;
      MouseEntered += () => Touched?.Invoke(Input.GetLastMouseVelocity().X is var way && way < 0f ? -0.4f : 0.4f, false);
      GuiInput += ev => {
        if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) Touched?.Invoke(click.Position.X < Size.X * 0.5f ? 0.95f : -0.95f, true);
      };
    }

    public Medal Medal => _sheet.Medal;
    private bool IsSecret => !_isKnown && MedalRules.IsSecret(_sheet.Medal);

    public void Describe(MedalEntry? entry, string progress) {
      (_entry, _progress, _isKnown) = (entry, progress, entry is { IsNew: false });
      Write();
    }

    /// <summary>It's there: whatever it is, now it can be said.</summary>
    public void Reveal() {
      _isKnown = _entry != null;
      Write();
    }

    private void Write() => TooltipText = string.Join("\n", ((string[])[Title, Words, Note]).Where(line => line.Length > 0));

    private string Title => IsSecret ? "A secret" : _sheet.Name;
    private string Words => IsSecret ? "No hints on this one. You'll know it when it happens." : _isKnown ? _sheet.Words : _sheet.Hint;
    private string Note => !_isKnown ? IsSecret ? "" : _progress
      : DateTimeOffset.FromUnixTimeMilliseconds(_entry!.EarnedAtUnixMs).ToLocalTime().ToString("d MMMM yyyy", CultureInfo.InvariantCulture) + (_entry.Match.Length > 0 ? $", in \"{_entry.Match}\"" : "");

    /// <summary>A card, as the ones next to things in a museum.</summary>
    public override GodotObject _MakeCustomTooltip(string forText) {
      var words = Ui.Paragraph(Words);
      words.CustomMinimumSize = new Vector2(WORDS, 0f);
      var column = Ui.Column(1, Ui.Text(Title, "Title").Sized(21), words);
      if (Note.Length > 0) column.AddChild(Ui.Text(Note, "Caption"));
      column.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      var card = Ui.Row(14, column);
      if (!IsSecret) {
        var picture = Ui.Picture(PortraitStudio.Model(_sheet.Model, Colors.White, 45f, PITCH), 104f, 104f);
        // Of the ones that are not there yet one only knows the shape.
        if (!_isKnown) picture.SelfModulate = new Color(0f, 0f, 0f, 0.22f);
        card.AddChild(picture);
        card.MoveChild(picture, 0);
      }
      return Ui.Panel("Inset", Ui.Margin(4, 2, 8, 4, card));
    }
  }
}
