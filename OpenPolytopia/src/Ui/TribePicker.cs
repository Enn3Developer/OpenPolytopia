namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// Window with the heads of all the tribes. The pointer on a head tells what is special about that tribe, a click is
/// enough to play it. Who can't make up their mind throws the die.
/// </summary>
internal sealed partial class TribePicker : Control {
  private const int COLUMNS = 4;
  private const float HEAD = 78f;
  private const float DETAILS_WIDTH = 412f;
  private const float UNIT = 68f, SMALL_UNIT = 46f;
  /// <summary>More units than these get smaller pictures.</summary>
  private const int FEW_UNITS = 8;
  private const float LAND = 92f;
  private const float PIN = 30f;
  /// <summary>Time to see what the die has decided.</summary>
  private const double FATE = 1.3;

  private readonly Dictionary<TribeType, Button> _heads = [];
  private readonly TribeManager _tribes = new();
  private readonly TroopManager _troops = new(1);

  private Control _stage = null!;
  private GridContainer _grid = null!;
  private Medallion _portrait = null!;
  private Label _title = null!, _name = null!, _story = null!, _start = null!, _armyTitle = null!;
  private HFlowContainer _army = null!;
  private HBoxContainer _land = null!;
  private RollingDie _die = null!;
  private TribeType _current;
  private Color _color;
  private Kit _kit;
  private Tween? _fate;

  /// <summary>Raised when the player has made up their mind.</summary>
  public event Action<TribeType>? Picked;

  public TribePicker() => MouseFilter = MouseFilterEnum.Ignore;

  public bool Shown => _stage.Visible;

  public override void _Ready() {
    if (EmbeddedResources.LoadTribes() is { } tribes) _tribes.RegisterTribes(tribes);
    if (EmbeddedResources.LoadTroops() is { } troops) _troops.RegisterTroops(troops);

    _grid = new GridContainer { Columns = COLUMNS, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) _grid.AddThemeConstantOverride(side, 8);

    _portrait = new Medallion(118f, UiTheme.PaperShade);
    _name = Ui.Text("", "Title");
    _start = Ui.Paragraph("", "Caption");
    _story = Ui.Paragraph("");
    _armyTitle = Ui.Text("Units of its own", "Strong");
    _army = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) _army.AddThemeConstantOverride(side, 4);
    _land = Ui.Row(12);
    var details = Ui.Column(10,
      Ui.Row(16, Ui.Overhang(_portrait, new Vector2(112f, 104f), new Vector2(-4f, -6f)), Ui.Column(0, _name, _start).Grow()),
      _story, _land, _armyTitle, _army);
    details.CustomMinimumSize = new Vector2(DETAILS_WIDTH, 0f);

    _die = new RollingDie(() => _fate?.Kill(), "Throw it");
    _die.Landed += Decide;
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(18,
      Ui.NamePlate(_title = Ui.Text(""), 56f, centered: true, room: 6f),
      Ui.Row(24, Ui.Column(14, _grid, Ui.Row(12, _die, Ui.Text("Or let the die decide", "Caption")).Centered()), Ui.Panel("Inset", details)))), Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }

  /// <param name="tribes">What there is to choose from.</param>
  /// <param name="current">The tribe the player has now.</param>
  /// <param name="color">Color of the player.</param>
  /// <param name="takenBy">Name of who already plays a tribe that nobody else can have, or null.</param>
  /// <param name="owner">Who it is for, if not for the player.</param>
  /// <param name="wins">How many times the player has won with a tribe.</param>
  /// <param name="kit">The pieces of whoever it is for, if not for the player: what has come out of somebody's boxes stays theirs.</param>
  public void Open(IEnumerable<TribeType> tribes, TribeType current, Color color, Func<TribeType, string?> takenBy, string? owner = null, Func<TribeType, uint>? wins = null, Kit? kit = null) {
    (_current, _color, _kit) = (current, color, kit ?? MySet.Kit);
    _title.Text = owner != null ? $"A tribe for {owner}" : "Choose your tribe";
    Ui.Clear(_grid);
    _heads.Clear();
    foreach (var tribe in tribes) _grid.AddChild(_heads[tribe] = Head(tribe, takenBy(tribe), wins?.Invoke(tribe) ?? 0));
    Describe(current);
    _stage.Visible = true;
  }

  public void Close() {
    _fate?.Kill();
    _stage.Visible = false;
  }

  /// <summary>Any tribe but the one the player had: that would be a waste of a throw.</summary>
  private void Decide() {
    var free = _heads.Where(head => head.Key != _current && !head.Value.Disabled).Select(head => head.Key).ToList();
    if (!Shown || free.Count == 0) return;
    var tribe = free[Random.Shared.Next(free.Count)];
    foreach (var (other, card) in _heads) card.ThemeTypeVariation = other == tribe ? "CardPrimaryButton" : "CardButton";
    Describe(tribe);
    _fate = CreateTween();
    _fate.TweenInterval(FATE);
    _fate.TweenCallback(Callable.From(() => {
      Close();
      Picked?.Invoke(tribe);
    }));
  }

  private Button Head(TribeType tribe, string? owner, uint wins) {
    var card = Ui.Button("", tribe == _current ? "CardPrimaryButton" : "CardButton", () => {
      Close();
      if (tribe != _current) Picked?.Invoke(tribe);
    });
    card.CustomMinimumSize = new Vector2(HEAD + 28f, HEAD + 44f);
    card.Disabled = owner != null;
    card.TooltipText = owner != null ? $"{owner}" : wins > 0 ? $"Won {(wins == 1 ? "once" : wins == 2 ? "twice" : $"{wins} times")}" : "";
    card.MouseEntered += () => Describe(tribe);
    card.MouseExited += () => Describe(_current);
    card.Explains(() => Almanac.IdOf(tribe));

    var disc = owner != null ? UiTheme.PaperEdge : _color;
    var medallion = new Medallion(HEAD, disc, PortraitStudio.Head(new Edition(tribe, _kit), _color)).Centered();
    var content = Ui.Column(1, medallion, Ui.Text(TechCatalog.TribeName(tribe), "CardName", align: HorizontalAlignment.Center));
    if (owner != null) content.Modulate = new Color(1f, 1f, 1f, 0.5f);
    card.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // The name stands on the line that is printed around the card, not across it.
    content.OffsetTop = 7f;
    if (wins > 0) {
      // One of the pins that somebody gets for winning.
      var pin = Ui.Picture(PortraitStudio.Model("medals/pin", Colors.White, 45f, -8f), PIN, PIN);
      medallion.AddChild(pin);
      pin.Position = new Vector2(HEAD - PIN + 5f, -3f);
    }
    return card;
  }

  private void Describe(TribeType tribe) {
    (_portrait.Disc, _portrait.Portrait) = (_color, PortraitStudio.Head(new Edition(tribe, _kit), _color));
    _name.Text = TechCatalog.TribeName(tribe);
    _story.Text = TechCatalog.TribeStory(tribe);
    if (_tribes[tribe] is { } data) {
      var first = data.StartingTech ?? data.StartingBranch?.ToString().ToLowerInvariant();
      var tech = data.TechOverrides?.FirstOrDefault(o => o.Replaces == first)?.Id ?? first;
      var unit = TechCatalog.TroopDisplayName(data.StartingUnit);
      unit = $"{(unit[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an" : "a")} {unit}";
      _start.Text = tech != null ? $"Starts with {TechCatalog.TechDisplayName(tech)}, {unit} and {data.StartingStars} coins"
        : data.StartingLevel > 1 ? $"Starts with {unit}, {data.StartingStars} coins and a capital of level {data.StartingLevel}, but without technologies"
        : $"Starts with {unit} and {data.StartingStars} coins, but without technologies";
    }

    Ui.Clear(_army);
    var own = Enum.GetValues<TroopType>().Where(type => _troops.IsRegistered(type) && _troops[type].Tribe == tribe).ToList();
    foreach (var type in own) _army.AddChild(Unit(type, tribe, own.Count > FEW_UNITS ? SMALL_UNIT : UNIT));
    _armyTitle.Visible = _army.Visible = own.Count > 0;

    // Who fights with the common units shows the first of them and the land it comes from instead.
    Ui.Clear(_land);
    _land.Visible = !_army.Visible;
    if (_army.Visible) return;
    _land.AddChild(Unit(_tribes[tribe]?.StartingUnit ?? TroopType.Warrior, tribe, LAND));
    foreach (var (kind, modifier) in ((TileKind, int)[])[(TileKind.Forest, 0), (TileKind.Mountain, 0), (TileKind.Forest, (int)ForestTileModifier.Animal)]) _land.AddChild(Ui.Picture(Portraits.Terrain(kind, tribe, modifier), LAND, LAND));
  }

  private TextureRect Unit(TroopType type, TribeType tribe, float size) {
    var picture = Ui.Picture(PortraitStudio.Unit(type, new Edition(tribe, _kit), _color), size, size);
    (picture.MouseFilter, picture.TooltipText) = (MouseFilterEnum.Pass, TechCatalog.TroopDisplayName(type));
    return picture;
  }
}
