namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// Where players paint their set: some pieces on a turntable, and next to it the drawers with the paints, the crests, the woods and the dances.
/// In another one there is everything for their table, and in the last one the boxes that they have to earn. There is nothing to confirm: whatever is taken out of a drawer is where it belongs
/// right away, and everybody else sees the pieces, too.
/// </summary>
internal sealed partial class WorkbenchWindow : Control {
  private const float DRAWER_WIDTH = 520f, DRAWER_HEIGHT = 392f;
  private const float POT = 74f, SMALL = 64f, SYMBOL = 58f, DOT = 30f, CUP = 66f, PET = 50f;
  private const int TAB_FONT = 18, PAINTS_IN_A_ROW = 5, DOTS_IN_A_ROW = 10, SYMBOLS_IN_A_ROW = 8;

  private enum Drawer { Paint, Crest, Symbol, Stand, Party, Table, Boxes }

  private readonly Dictionary<Drawer, Button> _tabs = [];
  /// <summary>Everything in the open drawer, and whether it's what the player has now.</summary>
  private readonly List<(Button Button, Func<bool> IsTaken)> _things = [];
  private readonly List<(TextureRect Picture, Func<Texture2D> Take)> _pictures = [];

  private Control _stage = null!, _drawer = null!;
  private MarginContainer _table = null!;
  private Label _name = null!, _title = null!;
  private SetStage? _set;
  private TableStage? _corner;
  private Drawer _open = Drawer.Paint;
  private TribeType _tribe;
  private Control _tabNews = null!;

  public bool Shown => _stage.Visible;
  /// <summary>What is on the door: a pot of the paint that they have at the moment.</summary>
  public static Texture2D Sign => PortraitStudio.Model("table/paint_pot", MySet.Color, 45f, -34f);
  public const string INVITATION = "Paint your set";
  /// <summary>Whether there is a match going on: its pieces have been painted already.</summary>
  public bool IsLate { get; set; }
  /// <summary>Raised when it goes away.</summary>
  public event Action? Closed;

  public WorkbenchWindow() => MouseFilter = MouseFilterEnum.Ignore;

  public override void _Ready() {
    _table = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(430f, 424f) };
    _name = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
    _name.CustomMinimumSize = new Vector2(0f, 22f);
    _title = Ui.Text("");
    foreach (var drawer in Enum.GetValues<Drawer>()) _tabs[drawer] = Ui.Toggle(TitleOf(drawer), "TabButton", _ => OpenDrawer(drawer)).Sized(TAB_FONT).Grow();
    _tabs[Drawer.Boxes].AddChild(_tabNews = Ui.NewsDot());
    _drawer = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(DRAWER_WIDTH, DRAWER_HEIGHT) };
    var die = new RollingDie(() => { }, "Surprise me");
    die.Landed += TakeAnything;
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 46f);
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(16,
      Ui.NamePlate(_title, 56f, centered: true, room: 6f),
      Ui.Row(22,
        Ui.Column(6, _table, Ui.Row(10, die, Ui.Text("Or let the die decide", "Caption")).Centered()),
        Ui.Column(10, Ui.Row(2, [.. _tabs.Values]), Ui.Panel("Inset", Ui.Column(6, _drawer, _name)))),
      done.Centered())), Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    ListenAboutKeys();
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }

  /// <param name="tribe">Whose pieces are on the table.</param>
  public void Open(TribeType tribe) {
    _tribe = tribe;
    _stage.Visible = true;
    _tabNews.Visible = HasNews(Keys());
    PickFirst();
    // Something is knocking, or there may be something that this computer hasn't heard about yet.
    Session.Current.Chronicle.RequestMedals();
    OpenDrawer(_tabNews.Visible ? Drawer.Boxes : _open);
  }

  public void Close() {
    if (!Shown) return;
    _stage.Visible = false;
    Ui.Clear(_table);
    (_set, _corner, _box, _isOpening) = (null, null, null, false);
    Closed?.Invoke();
  }

  private static string TitleOf(Drawer drawer) => drawer switch {
    Drawer.Crest => "Crest",
    Drawer.Symbol => "Symbol",
    Drawer.Stand => "Stand",
    Drawer.Party => "Party",
    Drawer.Table => "Table",
    Drawer.Boxes => "Boxes",
    _ => "Paint",
  };

  // Drawers --------------------------------------------------------------------------------------------------------------------------

  private void OpenDrawer(Drawer drawer) {
    // Nobody walks away from a box in the middle of it.
    if (_isOpening) {
      foreach (var (tab, button) in _tabs) button.SetPressedNoSignal(tab == _open);
      return;
    }
    _open = drawer;
    Furnish();
    foreach (var (tab, button) in _tabs) button.SetPressedNoSignal(tab == drawer);
    _things.Clear();
    _pictures.Clear();
    Ui.Clear(_drawer);
    _drawer.AddChild(drawer switch {
      Drawer.Crest => CrestDrawer(),
      Drawer.Symbol => SymbolDrawer(),
      Drawer.Stand => StandDrawer(),
      Drawer.Party => PartyDrawer(),
      Drawer.Table => TableDrawer(),
      Drawer.Boxes => BoxDrawer(),
      _ => PaintDrawer(),
    });
    Mark();
  }

  /// <summary>Puts on the left what the open drawer is about: the turntable, a corner of the table, or a box.</summary>
  private void Furnish() {
    _title.Text = _open switch { Drawer.Table => "Your table", Drawer.Boxes => "Special editions", _ => "Your set" };
    if ((_open switch { Drawer.Table => _corner, Drawer.Boxes => (Control?)_box, _ => _set }) != null) return;
    Ui.Clear(_table);
    (_set, _corner, _box) = (null, null, null);
    if (_open == Drawer.Boxes) {
      _box = new BoxStage();
      _box.Opened += OnBoxOpened;
      _box.Touched += TurnTheKey;
      _table.AddChild(_box);
    }
    else if (_open != Drawer.Table) _table.AddChild(_set = new SetStage(_tribe, MySet.Kit, MySet.Color));
    else {
      _corner = new TableStage(Settings.Instance?.Look ?? TableLook.Usual, MySet.Color);
      _table.AddChild(_corner);
    }
  }

  private static GridContainer Shelf(int columns, int gap) {
    var shelf = new GridContainer { Columns = columns, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    foreach (var side in (string[])["h_separation", "v_separation"]) shelf.AddThemeConstantOverride(side, gap);
    return shelf;
  }

  private Control PaintDrawer() {
    var shelf = Shelf(PAINTS_IN_A_ROW, 8);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      shelf.AddChild(Thing(Paints.All[paint].Name, new Vector2(POT + 18f, POT + 12f), () => PortraitStudio.Model("table/paint_pot", TechCatalog.PaintColor(paint), 45f, -34f), POT,
        kit => kit.Paint == paint || (kit.Paint == 0 && paint == 1), kit => kit with { Paint = paint }));
    }
    return shelf;
  }

  private Control CrestDrawer() {
    var shapes = Shelf(Enum.GetValues<CrestShape>().Length, 8);
    foreach (var shape in Enum.GetValues<CrestShape>())
      shapes.AddChild(Thing(shape.ToString(), new Vector2(SMALL + 24f, SMALL + 14f), () => Crests.Picture(MySet.Kit with { Shape = shape }, MySet.Color), SMALL, kit => kit.Shape == shape, kit => kit with { Shape = shape }));
    var patterns = Shelf(5, 8);
    foreach (var pattern in Enum.GetValues<CrestPattern>()) {
      patterns.AddChild(Thing(TechCatalog.Spaced(pattern.ToString()), new Vector2(SMALL + 24f, SMALL + 8f), () => Crests.Picture(MySet.Kit with { Pattern = pattern }, MySet.Color), SMALL - 4f,
        kit => kit.Pattern == pattern, kit => kit with { Pattern = pattern }));
    }
    return Ui.Column(12, shapes, Ui.Rule(), patterns, Dots(kit => kit.SecondPaint, (kit, paint) => kit with { SecondPaint = paint, Pattern = kit.Pattern == CrestPattern.Plain ? CrestPattern.Half : kit.Pattern }));
  }

  private Control SymbolDrawer() {
    var shelf = Shelf(SYMBOLS_IN_A_ROW, 5);
    foreach (var symbol in Enum.GetValues<CrestSymbol>().Where(symbol => symbol != CrestSymbol.None)) {
      shelf.AddChild(Thing(TechCatalog.Spaced(symbol.ToString()), new Vector2(SYMBOL, SYMBOL + 2f), () => PortraitStudio.Model($"crest/symbol_{symbol.ToString().ToLowerInvariant()}", UiTheme.InkDeep, 45f, -4f), SYMBOL - 18f,
        kit => kit.Symbol == symbol, kit => kit with { Symbol = kit.Symbol == symbol && kit.Pattern != CrestPattern.Plain ? CrestSymbol.None : symbol }));
    }
    return Ui.Column(12, shelf, Dots(kit => kit.Ink, (kit, paint) => kit with { Ink = paint, Symbol = kit.Symbol == CrestSymbol.None ? CrestSymbol.Star : kit.Symbol }));
  }

  private Control StandDrawer() {
    var shelf = Shelf(4, 10);
    foreach (var wood in Enum.GetValues<StandWood>()) {
      shelf.AddChild(Thing(Crests.NameOf(wood), new Vector2(112f, 142f), () => PortraitStudio.Fitting($"stand/{_tribe}/{MySet.Color.ToHtml()}/{wood}", models => {
        var figure = models.PlaceUnit(TroopType.Archer, _tribe, MySet.Color, stand: Crests.ColorOf(wood));
        figure.RotationDegrees = new Vector3(0f, 45f, 0f);
        return figure;
      }, -44f), 106f, kit => kit.Stand == wood, kit => kit with { Stand = wood }));
    }
    return shelf;
  }

  private Control PartyDrawer() {
    var shelf = Shelf(2, 12);
    foreach (var cheer in Enum.GetValues<Cheer>()) {
      var button = Ui.Button(Cheers.NameOf(cheer), "CardButton", () => {
        // Whoever takes the same one again wants to see it once more.
        if (MySet.Kit.Cheer == cheer) _set?.Cheer();
        else Take(MySet.Kit with { Cheer = cheer });
      });
      button.CustomMinimumSize = new Vector2(236f, 74f);
      _things.Add((button, () => MySet.Kit.Cheer == cheer));
      shelf.AddChild(button);
    }
    return shelf;
  }

  /// <summary>Everything around the board: the cloth and what is woven into it, the drinks, the plants and the cats.</summary>
  private Control TableDrawer() {
    static TableLook Now() => Settings.Instance?.Look ?? TableLook.Usual;
    var cloths = Shelf(TableLook.CLOTHS.Count, 9);
    for (var i = 0; i < TableLook.CLOTHS.Count; i++) {
      var (which, cloth) = (i, TableLook.CLOTHS[i]);
      var dot = new PaintDot(cloth.Felt, DOT + 10f);
      dot.Pressed += () => Set(Now() with { Cloth = which });
      Names(dot, cloth.Name);
      _things.Add((dot, () => Now().Cloth == which));
      cloths.AddChild(dot);
    }
    var weaves = Shelf(3, 8);
    foreach (var weave in Enum.GetValues<Weave>()) {
      var button = Ui.Button(TechCatalog.Spaced(weave.ToString()), "CardButton", () => Set(Now() with { Weave = weave }));
      button.CustomMinimumSize = new Vector2(158f, 44f);
      _things.Add((button, () => Now().Weave == weave));
      weaves.AddChild(button);
    }
    Button Card(string name, float side, Func<Texture2D>? picture, Func<TableLook, bool> isTaken, Func<TableLook, TableLook> take) {
      var card = Thing(name, new Vector2(side + 14f, side + 12f), picture ?? (() => UiTheme.Icon("close")), picture == null ? 24f : side, () => isTaken(Now()), () => Set(take(Now())));
      if (picture == null) card.GetChild<TextureRect>(0).Modulate = UiTheme.InkFaint;
      return card;
    }
    var drinks = Shelf(6, 5);
    foreach (var drink in Enum.GetValues<Drink>()) {
      drinks.AddChild(Card(NameOf(drink), CUP, drink == Drink.Nothing ? null : () => PortraitStudio.Model(Refreshment.FileOf(drink), Colors.White, drink == Drink.Mug ? 200f : 45f, -26f),
        look => look.Drink == drink, look => look with { Drink = drink }));
    }
    var friends = Shelf(9, 3);
    foreach (var plant in Enum.GetValues<Plant>()) {
      friends.AddChild(Card(plant == Plant.None ? "No plant" : plant.ToString(), PET - 6f, plant == Plant.None ? null : () => PortraitStudio.Model(plant == Plant.Cactus ? "table/cactus" : "table/bonsai", MySet.Color, 45f, -14f),
        look => look.Plant == plant, look => look with { Plant = plant }));
    }
    foreach (var cat in Enum.GetValues<Cat>()) {
      friends.AddChild(Card(NameOf(cat), PET - 6f, cat == Cat.None ? null : () => PortraitStudio.Model("table/cat_head_awake", SleepingCat.ColorOf(cat), 45f, -8f), look => look.Cat == cat, look => look with { Cat = cat }));
    }
    return Ui.Column(17, cloths, weaves, Ui.Rule(), drinks, friends);
  }

  private static string NameOf(Drink drink) => drink switch { Drink.Mug => "A mug of something hot", Drink.Tea => "Tea", Drink.Espresso => "Espresso, with a cookie", Drink.Lemonade => "Lemonade", Drink.Stein => "Something with foam", _ => "Nothing to drink" };
  private static string NameOf(Cat cat) => cat switch { Cat.None => "No cat", _ => $"A {cat.ToString().ToLowerInvariant()} cat" };

  private void Set(TableLook look) {
    if (Settings.Instance is not { } settings) return;
    settings.Look = look;
    _corner?.Show(look);
    Mark();
  }

  // What is in them ------------------------------------------------------------------------------------------------------------------------

  private Button Thing(string name, Vector2 size, Func<Texture2D> picture, float width, Func<Kit, bool> isTaken, Func<Kit, Kit> take) =>
    Thing(name, size, picture, width, () => isTaken(MySet.Kit), () => Take(take(MySet.Kit)));

  /// <summary>Something that can be taken out of a drawer: its picture says what it is, and its name is written below when the pointer is on it.</summary>
  private Button Thing(string name, Vector2 size, Func<Texture2D> picture, float width, Func<bool> isTaken, Action take) {
    var button = Ui.Button("", "CardButton", take);
    button.CustomMinimumSize = size;
    var print = Ui.Picture(picture(), width, width);
    button.AddChild(print);
    print.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
    (print.OffsetLeft, print.OffsetRight, print.OffsetTop, print.OffsetBottom) = (-width * 0.5f, width * 0.5f, -width * 0.5f, width * 0.5f);
    Names(button, name);
    _things.Add((button, isTaken));
    _pictures.Add((print, picture));
    return button;
  }

  private void Names(Button button, string name) {
    button.SetMeta("name", name);
    button.MouseEntered += () => Say(name);
    button.MouseExited += () => Say(NameOfTaken());
  }

  /// <summary>Writes below the drawer what is in somebody's hand.</summary>
  private void Say(string name) => _name.Text = name.Length > 0 && IsLate && _open == Drawer.Paint ? $"{name}, from your next match on" : name;

  private string NameOfTaken() => _open == Drawer.Boxes && StateOf(_picked) != BoxState.Open ? "" : _things.Find(thing => thing.IsTaken()).Button is { } taken && taken.HasMeta("name") ? taken.GetMeta("name").AsString() : "";

  /// <summary>All the paints once more, as small as they can be, for the parts of a crest.</summary>
  private Control Dots(Func<Kit, byte> which, Func<Kit, byte, Kit> take) {
    var shelf = Shelf(DOTS_IN_A_ROW, 7);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      var dot = new PaintDot(TechCatalog.PaintColor(paint), DOT);
      dot.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        Take(take(MySet.Kit, paint));
      };
      Names(dot, Paints.All[paint].Name);
      _things.Add((dot, () => which(MySet.Kit) == paint));
      shelf.AddChild(dot);
    }
    return shelf;
  }

  private void Take(Kit kit) {
    MySet.Paint(kit);
    _set?.Show(MySet.Kit, MySet.Color);
    Mark();
  }

  /// <summary>Shows what the set has now.</summary>
  private void Mark() {
    foreach (var (button, isTaken) in _things) {
      if (button is PaintDot dot) dot.IsTaken = isTaken();
      else button.ThemeTypeVariation = isTaken() ? "CardPrimaryButton" : "CardButton";
    }
    foreach (var (picture, take) in _pictures) PortraitStudio.Hang(picture, take());
    Say(NameOfTaken());
  }

  /// <summary>A set that nobody would have thought of, but not one that nobody could look at.</summary>
  private void TakeAnything() {
    // Whoever has closed the window while it was still rolling has thought better of it.
    if (!Shown) return;
    if (_open is Drawer.Table or Drawer.Boxes) {
      if (_open == Drawer.Table) LayAnything();
      else PickAny();
      return;
    }
    static T Any<T>() where T : struct, Enum => Enum.GetValues<T>()[Random.Shared.Next(Enum.GetValues<T>().Length)];
    static byte Another(params byte[] others) {
      var free = Enumerable.Range(1, Paints.COUNT).Select(i => (byte)i).Where(paint => !others.Any(other => Paints.AreAlike(paint, other))).ToList();
      return free[Random.Shared.Next(free.Count)];
    }
    var paint = Another(Math.Max((byte)1, MySet.Kit.Paint));
    var second = Another(paint);
    var symbols = Enum.GetValues<CrestSymbol>();
    Take(new Kit {
      Paint = paint, SecondPaint = second, Ink = Another(paint, second), Shape = Any<CrestShape>(), Pattern = Any<CrestPattern>(), Symbol = symbols[1 + Random.Shared.Next(symbols.Length - 1)],
      Stand = Any<StandWood>(), Cheer = Any<Cheer>(), Special = MySet.Kit.Special,
    });
  }

  /// <summary>Another table: another cloth for sure, and maybe another cat. Nobody loses theirs to a die, though.</summary>
  private void LayAnything() {
    var now = Settings.Instance?.Look ?? TableLook.Usual;
    static int Other(int but, int of, int least = 0) => least + (((but - least) + Random.Shared.Next(1, of - least)) % (of - least));
    Set(new TableLook(Other(now.Cloth, TableLook.CLOTHS.Count), (Weave)Other((int)now.Weave, Enum.GetValues<Weave>().Length), (Drink)Random.Shared.Next((int)Drink.Nothing),
      (Plant)Random.Shared.Next(Enum.GetValues<Plant>().Length), now.Cat == Cat.None ? Cat.None : (Cat)Random.Shared.Next(1, Enum.GetValues<Cat>().Length)));
  }
}
