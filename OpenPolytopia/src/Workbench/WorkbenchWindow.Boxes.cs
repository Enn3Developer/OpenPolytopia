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
internal sealed partial class WorkbenchWindow {
  private const int BOXES_IN_A_ROW = 8;
  private const float HEAD = 58f, CHOICE = 104f, LEAFLET_WIDTH = 452f;

  /// <summary>A place on the shelf: whose box it is, its picture, and the key next to it.</summary>
  private sealed record Place(TribeType Tribe, TextureRect Head, Control Key);

  private readonly List<Place> _places = [];
  private BoxStage? _box;
  private TribeType _picked;
  private MarginContainer _leaflet = null!;
  /// <summary>Whether the key is turning. What is in the box can only be read when everybody can see it.</summary>
  private bool _isOpening;

  /// <summary>What the player has earned, keys and all. The server knows.</summary>
  internal Func<MedalsPacket?> Keys { get; init; } = () => NetworkNode.Instance?.Medals;

  /// <summary>Whether somebody has a key that they haven't tried yet.</summary>
  public static bool HasNews(MedalsPacket? shelf) => shelf?.Medals.Exists(medal => Editions.IsKey(medal.Medal) && IsUnused(medal)) == true;

  /// <summary>Whoever plays with what was in a box has turned its key, even if the server hasn't heard about it yet.</summary>
  private static bool IsUnused(MedalEntry key) => key.IsNew && !MySet.Kit.IsSpecial(Editions.TribeOf(key.Medal));

  private BoxState StateOf(TribeType tribe) => Keys()?.Medals.Find(medal => medal.Medal == Editions.KeyOf(tribe)) is not { } key ? BoxState.Locked : IsUnused(key) ? BoxState.Ready : BoxState.Open;

  private void ListenAboutKeys() {
    if (NetworkNode.Instance is { } network) network.OnMedals += OnKeys;
  }

  public override void _ExitTree() {
    if (NetworkNode.Instance is { } network) network.OnMedals -= OnKeys;
  }

  private void OnKeys(MedalsPacket shelf) {
    _tabNews.Visible = HasNews(shelf);
    if (Shown && _open == Drawer.Boxes && !_isOpening) Pick(_picked);
  }

  /// <summary>Whatever knocks comes first, and then the box of the tribe that somebody plays.</summary>
  private void PickFirst() => _picked = Enum.GetValues<TribeType>().Where(tribe => StateOf(tribe) == BoxState.Ready).Append(_tribe).First();

  private Control BoxDrawer() {
    var shelf = Shelf(BOXES_IN_A_ROW, 5);
    _places.Clear();
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      var button = Thing(TechCatalog.TribeName(tribe), new Vector2(HEAD + 2f, HEAD + 6f), () => HeadOf(tribe), HEAD - 8f, () => _picked == tribe, () => {
        // Nobody walks away from a box in the middle of it.
        if (!_isOpening) Pick(tribe);
      });
      var key = Ui.Picture(PortraitStudio.Model("medals/key", Colors.White, 45f, -6f), 25f, 25f);
      button.AddChild(key);
      key.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
      (key.OffsetLeft, key.OffsetRight, key.OffsetTop, key.OffsetBottom) = (-19f, 6f, -6f, 19f);
      _places.Add(new Place(tribe, button.GetChild<TextureRect>(0), key));
      shelf.AddChild(button);
    }
    _leaflet = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill };
    Pick(_picked);
    return Ui.Margin(0, 8, 0, 0, Ui.Column(12, shelf, Ui.Rule(), _leaflet));
  }

  /// <summary>Whoever has opened a box sees what they play with. Of all the others one only knows the outline of what is in there.</summary>
  private Texture2D HeadOf(TribeType tribe) => PortraitStudio.Head(StateOf(tribe) == BoxState.Open ? new Edition(tribe, MySet.Kit) : new Edition(tribe, true), MySet.Color);

  private void Pick(TribeType tribe) {
    _picked = tribe;
    var state = StateOf(tribe);
    _box?.Show(new Edition(tribe, MySet.Kit), state, MySet.Kit, MySet.Color);
    foreach (var place in _places) {
      var isOpen = StateOf(place.Tribe) == BoxState.Open;
      place.Head.SelfModulate = isOpen ? Colors.White : new Color(0f, 0f, 0f, 0.26f);
      place.Key.Visible = StateOf(place.Tribe) == BoxState.Ready;
    }
    LayOut(state);
    Mark();
  }

  /// <summary>Puts below the shelf what there is to read about the box on the table.</summary>
  private void LayOut(BoxState state) {
    Ui.Clear(_leaflet);
    // What was on the leaflet before has gone with it: only the shelf stays.
    _things.RemoveRange(_places.Count, _things.Count - _places.Count);
    _pictures.RemoveRange(_places.Count, _pictures.Count - _places.Count);
    _leaflet.AddChild(state == BoxState.Open ? Leaflet(_picked) : RiddleOf(_picked, state == BoxState.Ready));
  }

  private Control RiddleOf(TribeType tribe, bool hasKey) {
    var riddle = Paper($"\u201C{EditionCatalog.Of(tribe).Riddle}\u201D", 20);
    var name = Ui.Text(TechCatalog.TribeName(tribe), "Title", align: HorizontalAlignment.Center);
    if (!hasKey) return Around(Ui.Column(10, name, riddle, Paper($"The key turns up in a match as the {TechCatalog.TribeName(tribe)}.", 15, "Caption")));
    var open = Ui.Button("Turn the key", "PrimaryButton", TurnTheKey);
    open.CustomMinimumSize = new Vector2(190f, 48f);
    open.Disabled = _isOpening;
    return Around(Ui.Column(16, name, riddle, open.Centered()));
  }

  /// <summary>What comes with the pieces, and the choice between them and the ones that everybody has.</summary>
  private Control Leaflet(TribeType tribe) {
    var sheet = EditionCatalog.Of(tribe);
    var choices = Ui.Row(14);
    foreach (var isSpecial in (bool[])[false, true]) {
      var button = Thing(isSpecial ? sheet.Name : "Wood", new Vector2(CHOICE + 30f, CHOICE + 14f), () => PortraitStudio.Head(new Edition(tribe, isSpecial), MySet.Color), CHOICE,
        () => MySet.Kit.IsSpecial(tribe) == isSpecial, () => Play(tribe, isSpecial));
      choices.AddChild(button);
    }
    return Around(Ui.Column(10, Ui.Text(sheet.Name, "Title", align: HorizontalAlignment.Center), Paper(sheet.Words, 18), choices.Centered()));
  }

  private static Control Around(VBoxContainer words) {
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return words.Tall();
  }

  private static Control Paper(string text, int size, string variation = "") {
    var words = Ui.Paragraph(text, variation, HorizontalAlignment.Center).Sized(size);
    words.CustomMinimumSize = new Vector2(LEAFLET_WIDTH, 0f);
    return words.Centered();
  }

  private void Play(TribeType tribe, bool isSpecial) {
    MySet.Paint(MySet.Kit.With(tribe, isSpecial));
    _box?.Show(new Edition(tribe, isSpecial), BoxState.Open, MySet.Kit, MySet.Color);
    Mark();
  }

  private void TurnTheKey() {
    if (_isOpening || _box == null || StateOf(_picked) != BoxState.Ready) return;
    // Whoever has waited for it that long wants to play with it.
    _box.Show(new Edition(_picked, true), BoxState.Ready, MySet.Kit, MySet.Color);
    _isOpening = _box.Open();
    LayOut(BoxState.Ready);
  }

  private void OnBoxOpened() {
    if (!_isOpening) return;
    _isOpening = false;
    var tribe = _picked;
    NetworkNode.Instance?.OpenBox(tribe);
    OpenedHere?.Invoke(tribe);
    MySet.Paint(MySet.Kit.With(tribe, true));
    _tabNews.Visible = HasNews(Keys());
    Pick(tribe);
  }

  /// <summary>Raised when a box has been opened, for whoever keeps the keys if it isn't the server.</summary>
  internal event Action<TribeType>? OpenedHere;

  /// <summary>Somebody can't decide which riddle to think about.</summary>
  private void PickAny() {
    if (_isOpening) return;
    var tribes = Enum.GetValues<TribeType>().Where(tribe => tribe != _picked).ToList();
    var locked = tribes.Where(tribe => StateOf(tribe) != BoxState.Open).ToList();
    Pick((locked.Count > 0 ? locked : tribes)[Random.Shared.Next(locked.Count > 0 ? locked.Count : tribes.Count)]);
  }
}
