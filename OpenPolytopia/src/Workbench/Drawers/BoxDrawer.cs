namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The last drawer: the boxes of the special editions, one for each tribe. Of a locked one there is only a silhouette to see, and a riddle to read. Whoever has
/// the key opens it on the table next to the drawer, and from then on it's up to them what they play with.
/// </summary>
/// <param name="keys">What the player has earned, keys and all.</param>
internal sealed class BoxDrawer(Func<MedalsPacket?> keys) : Drawer {
  private const int IN_A_ROW = 8;
  private const float HEAD = 58f, CHOICE = 104f, LEAFLET_WIDTH = 452f;
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();

  /// <summary>A place on the shelf: whose box it is, its picture, and the key next to it.</summary>
  private sealed record Place(TribeType Tribe, TextureRect Head, Control Key);

  private readonly List<Place> _places = [];
  private MarginContainer _leaflet = null!;
  /// <summary>Whether the key is turning. What is in the box can only be read when everybody can see it.</summary>
  private bool _isOpening;

  public override string Name => "Boxes";
  public override string Title => "Special editions";
  public override bool IsBusy => _isOpening;
  protected override string Taken => StateOf(Picked) == BoxState.Open ? base.Taken : "";

  /// <summary>Raised when a box has been opened, for whoever keeps the keys.</summary>
  public event Action<TribeType>? Opened;

  /// <summary>Whose box is on the table.</summary>
  internal TribeType Picked { get; private set; }
  internal BoxStage? Stage { get; private set; }
  /// <summary>What there is to read about it.</summary>
  internal Control Leaflet => _leaflet;

  // Keys ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Whether somebody has a key that they haven't tried yet.</summary>
  public static bool HasNews(MedalsPacket? shelf) => shelf?.Medals.Exists(medal => Editions.IsKey(medal.Medal) && IsUnused(medal)) == true;

  /// <summary>Whoever plays with what was in a box has turned its key, even if the server hasn't heard about it yet.</summary>
  private static bool IsUnused(MedalEntry key) => key.IsNew && !MySet.Kit.IsSpecial(Editions.TribeOf(key.Medal));

  private BoxState StateOf(TribeType tribe) =>
    keys()?.Medals.Find(medal => medal.Medal == Editions.KeyOf(tribe)) is not { } key ? BoxState.Locked : IsUnused(key) ? BoxState.Ready : BoxState.Open;

  // The shelf ----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Whatever knocks comes first, and then the box of the tribe that somebody plays.</summary>
  public void PickFirst(TribeType tribe) => Picked = _tribes.Where(other => StateOf(other) == BoxState.Ready).Append(tribe).First();

  public override Control Lay(Control? now) {
    if (now is BoxStage stage) return stage;
    Stage = new BoxStage();
    Stage.Opened += OnOpened;
    Stage.Touched += TurnTheKey;
    return Stage;
  }

  /// <summary>Everything has been put away, whatever was going on.</summary>
  public void Leave() => (Stage, _isOpening) = (null, false);

  protected override Control Fill() {
    var shelf = Shelf(IN_A_ROW, 5);
    _places.Clear();
    foreach (var tribe in _tribes) {
      var button = Pictured(TribeWords.NameOf(tribe), new Vector2(HEAD + 2f, HEAD + 6f), () => HeadOf(tribe), HEAD - 8f, () => Picked == tribe, () => {
        // Nobody walks away from a box in the middle of it.
        if (!_isOpening) Pick(tribe);
      });
      var key = Ui.Picture(PortraitStudio.Model("medals/key", Colors.White, 45f, -6f), 25f, 25f);
      button.AddChild(key);
      key.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
      (key.OffsetLeft, key.OffsetRight, key.OffsetTop, key.OffsetBottom) = (-19f, 6f, -6f, 19f);
      _places.Add(new Place(tribe, button.GetChild<TextureRect>(0), key));
      shelf.AddChild(button);
    }
    _leaflet = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
    Pick(Picked);
    return Ui.Margin(0, 8, 0, 0, Ui.Column(12, shelf, Ui.Rule(), _leaflet));
  }

  /// <summary>Whoever has opened a box sees what they play with. Of all the others one only knows the outline of what is in there.</summary>
  private Texture2D HeadOf(TribeType tribe) => PortraitStudio.Head(StateOf(tribe) == BoxState.Open ? new Edition(tribe, MySet.Kit) : new Edition(tribe, true), MySet.Color);

  /// <summary>Somebody has earned something, or used it.</summary>
  public void Refresh() {
    if (!_isOpening) Pick(Picked);
  }

  private void Pick(TribeType tribe) {
    Picked = tribe;
    var state = StateOf(tribe);
    Stage?.Show(new Edition(tribe, MySet.Kit), state, MySet.Kit, MySet.Color);
    foreach (var place in _places) {
      place.Head.SelfModulate = StateOf(place.Tribe) == BoxState.Open ? Colors.White : new Color(0f, 0f, 0f, 0.26f);
      place.Key.Visible = StateOf(place.Tribe) == BoxState.Ready;
    }
    LayOut(state);
    Mark();
  }

  /// <summary>Somebody can't decide which riddle to think about.</summary>
  public override void Roll() {
    if (_isOpening) return;
    var others = _tribes.Where(tribe => tribe != Picked).ToList();
    var locked = others.Where(tribe => StateOf(tribe) != BoxState.Open).ToList();
    Pick(Any(locked.Count > 0 ? locked : others));
  }

  // The leaflet --------------------------------------------------------------------------------------------------------------------------

  /// <summary>Puts below the shelf what there is to read about the box on the table.</summary>
  private void LayOut(BoxState state) {
    Empty(_leaflet);
    var words = state == BoxState.Open ? WordsOf(Picked) : RiddleOf(Picked, state == BoxState.Ready);
    words.Alignment = BoxContainer.AlignmentMode.Center;
    _leaflet.AddChild(words.Tall());
  }

  private VBoxContainer RiddleOf(TribeType tribe, bool hasKey) {
    var riddle = Paper($"\u201C{EditionCatalog.Of(tribe).Riddle}\u201D", 20);
    var name = Ui.Text(TribeWords.NameOf(tribe), "Title", align: HorizontalAlignment.Center);
    if (!hasKey) return Ui.Column(10, name, riddle, Paper($"This key turns up in a match played as {TribeWords.NameOf(tribe)}.", 15, "Caption"));
    var open = Ui.Button("Turn the key", "PrimaryButton", TurnTheKey);
    open.CustomMinimumSize = new Vector2(190f, 48f);
    open.Disabled = _isOpening;
    return Ui.Column(16, name, riddle, open.Centered());
  }

  /// <summary>What comes with the pieces, and the choice between them and the ones that everybody has.</summary>
  private VBoxContainer WordsOf(TribeType tribe) {
    var sheet = EditionCatalog.Of(tribe);
    var choices = Ui.Row(14);
    foreach (var isSpecial in (bool[])[false, true]) {
      choices.AddChild(Pictured(isSpecial ? sheet.Name : "Wood", new Vector2(CHOICE + 30f, CHOICE + 14f), () => PortraitStudio.Head(new Edition(tribe, isSpecial), MySet.Color), CHOICE,
        () => MySet.Kit.IsSpecial(tribe) == isSpecial, () => Play(tribe, isSpecial)));
    }
    return Ui.Column(10, Ui.Text(sheet.Name, "Title", align: HorizontalAlignment.Center), Paper(sheet.Words, 18), choices.Centered());
  }

  private static Control Paper(string text, int size, string variation = "") {
    var words = Ui.Paragraph(text, variation, HorizontalAlignment.Center).Sized(size);
    words.CustomMinimumSize = new Vector2(LEAFLET_WIDTH, 0f);
    return words.Centered();
  }

  private void Play(TribeType tribe, bool isSpecial) {
    MySet.Paint(MySet.Kit.With(tribe, isSpecial));
    Stage?.Show(new Edition(tribe, isSpecial), BoxState.Open, MySet.Kit, MySet.Color);
    Mark();
  }

  // Opening ------------------------------------------------------------------------------------------------------------------------------

  private void TurnTheKey() {
    if (_isOpening || Stage == null || StateOf(Picked) != BoxState.Ready) return;
    // Whoever has waited for it that long wants to play with it.
    Stage.Show(new Edition(Picked, true), BoxState.Ready, MySet.Kit, MySet.Color);
    _isOpening = Stage.Open();
    LayOut(BoxState.Ready);
  }

  private void OnOpened() {
    if (!_isOpening) return;
    _isOpening = false;
    Opened?.Invoke(Picked);
    MySet.Paint(MySet.Kit.With(Picked, true));
    Pick(Picked);
  }
}
