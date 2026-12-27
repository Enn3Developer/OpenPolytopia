namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// What is on the selected tile, what can be done there, and the note next to the pointer. A unit and the ground below it
/// are looked at one at a time.
/// </summary>
public partial class GameHud {
  private const float FACTS_WIDTH = 400f;
  private const float PORTRAIT = 116f;
  private const int UNDER_SIZE = 54;
  /// <summary>A place in a city, and the room for all of them.</summary>
  private const float SEAT = 42f, SEATS_WIDTH = 400f;
  private const string GONE_SOON = "Gone at the end of the turn";

  private static readonly Color _iceTone = Color.FromHtml("#4C9CC4");
  private static readonly Color _poisonTone = Color.FromHtml("#7E9A2C");
  private static readonly Color _boostTone = Color.FromHtml("#D9A02F");
  private static readonly Color _bubbleTone = Color.FromHtml("#3E9DBB");
  private static readonly Color _prizeGround = Color.FromHtml("#FFF6DC");

  private PanelContainer _selection = null!;
  private Medallion _subjectHead = null!;
  private Label _subjectTitle = null!;
  private Button _renameButton = null!;
  private HBoxContainer _subjectTags = null!;
  private Label _subjectNote = null!;
  private HBoxContainer _subjectStats = null!;
  private Button _homeButton = null!;
  private HBoxContainer _seats = null!;
  /// <summary>Who sits there now: they are put there again only when that changes.</summary>
  private (Vector2I City, int Owner, Edition People, int Taken, int Room, string Units)? _lastSeats;
  private Vector2I _home;
  private Button _factsToggle = null!;
  private Button _underToggle = null!;
  private VBoxContainer _facts = null!;
  private CardHand _cards = null!;
  /// <summary>The card of the tile, and next to it what can be done there.</summary>
  private HBoxContainer _hand = null!;
  /// <summary>Whether the last thing that somebody did was to press a key. Whoever goes from unit to unit like that knows which cards come.</summary>
  private bool _hasPressedKey;
  private PanelContainer _hoverTag = null!;
  private Label _hoverTitle = null!;
  private Label _hoverNote = null!;

  private List<(string Name, string Meaning)> _lastFacts = [];
  private Hand? _lastHand;
  private Vector2I? _hoverTile;
  private ulong _hoverSince;

  /// <summary>Everything that decides which cards are on the table: they are dealt again only when it changes.</summary>
  private sealed record Hand(Vector2I Position, bool Ground, bool Playing, Edition People, int Stars, bool Captures, bool CapturesLater,
    int Reward, IReadOnlyList<BuildOption> Builds, IReadOnlyList<TrainOption> Trains, IReadOnlyList<TileActionOption> Actions) {
    public bool Equals(Hand? other) => other != null &&
      (Position, Ground, Playing, People, Stars, Captures, CapturesLater, Reward) ==
      (other.Position, other.Ground, other.Playing, other.People, other.Stars, other.Captures, other.CapturesLater, other.Reward) &&
      Builds.SequenceEqual(other.Builds) && Trains.SequenceEqual(other.Trains) && Actions.SequenceEqual(other.Actions);

    public override int GetHashCode() => HashCode.Combine(Position, Ground, Stars, Builds.Count, Trains.Count, Actions.Count);
  }

  private void BuildSelection() {
    _subjectHead = new Medallion(PORTRAIT, UiTheme.PaperShade);
    _subjectTitle = Ui.Text("", "Title");
    _subjectTags = Ui.Row(6);
    _factsToggle = Ui.IconButton("info", () => _facts.Visible = !_facts.Visible, "Details");
    _subjectNote = Ui.Text("", "Caption");
    _subjectStats = Ui.Row(14);
    _seats = Ui.Row(0);
    _homeButton = Ui.Button("", "QuietButton", () => OnTilePicked?.Invoke(_home, true));
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed"]) _homeButton.AddThemeStyleboxOverride(state, SeatBox(state, 3f));
    _renameButton = Ui.IconButton("pencil", AskCityName, "Give it a name");
    var words = Ui.Column(0, Ui.Row(8, _subjectTitle, _subjectTags, Ui.Row(0, _renameButton, _factsToggle, RulesButton())), Ui.Row(6, _subjectNote, _homeButton), _subjectStats, _seats);
    words.Alignment = BoxContainer.AlignmentMode.Center;

    // The other thing on the same tile: the city below a unit, or the unit above it.
    _underToggle = Ui.Button("", "SmallButton", () => OnLayerToggled?.Invoke());
    _underToggle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

    _facts = Ui.Column(5);
    _facts.CustomMinimumSize = new Vector2(FACTS_WIDTH, 0f);
    _facts.Visible = false;
    var portrait = Ui.Overhang(_subjectHead, new Vector2(PORTRAIT - 18f, 66f), new Vector2(-20f, -48f));
    _selection = Ui.Panel("", Ui.Column(12, Ui.Row(12, portrait, words, _underToggle), _facts));
    _selection.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
    _selection.Visible = false;
    _cards = new CardHand { Visible = false };
    Pin(_hand = Ui.Row(22, _selection, _cards), Control.LayoutPreset.BottomLeft);
  }

  public override void _Input(InputEvent @event) {
    if (@event is InputEventKey { Pressed: true }) _hasPressedKey = true;
    else if (@event is InputEventMouseButton { Pressed: true }) _hasPressedKey = false;
  }

  /// <summary>
  /// Whether the card of the tile and everything that can be done there let clicks through to the board. They can open right below
  /// the pointer, and a second click is for the tile: not for the card that sends the unit home.
  /// </summary>
  public bool Dozes {
    get => _built && _hand.MouseBehaviorRecursive == Control.MouseBehaviorRecursiveEnum.Disabled;
    set {
      EnsureBuilt();
      _hand.MouseBehaviorRecursive = value ? Control.MouseBehaviorRecursiveEnum.Disabled : Control.MouseBehaviorRecursiveEnum.Inherited;
    }
  }

  // Selected tile ------------------------------------------------------------------------------------------------

  private void ShowSelection(ClientGameState state, Vector2I? selected, bool ground) {
    _selection.Visible = selected is { } p && state.IsInside(p);
    if (!_selection.Visible) {
      ClearCards();
      return;
    }

    var pos = selected!.Value;
    Ui.Clear(_subjectTags);
    Ui.Clear(_subjectStats);
    _subjectNote.Text = "";
    _subjectNote.Paint(UiTheme.InkSoft);

    var explored = state.IsTileExplored(pos);
    var hasUnit = explored && state.Troops[pos].IsValid();
    var showsUnit = hasUnit && !ground;
    // Whatever can be clicked stays there while the others play: a button that goes away for a moment forgets that it was pressed.
    _homeButton.Visible = showsUnit && state.HomeOf(pos) != null;
    _renameButton.Visible = explored && !showsUnit && !state.IsSpectator && !state.Over && state.GetCityAt(pos) is { Level: > 0 } own && own.Owner == (int)state.MyPlayerId;
    if (showsUnit || state.GetCityAt(pos) is not { Owner: > 0 } home || !explored || !state.KnowsUnitsOf((uint)home.Owner)) ClearSeats();
    if (!explored) {
      _subjectTitle.Text = "Unexplored Territory";
      _subjectNote.Text = state.SmokesAt(pos) ? "Smoke. Somebody is taking a city here" : state.SensesRuinAt(pos) ? "Something below it hums. A ruin, by the sound of it" : "Bring a unit closer to turn it over";
      (_subjectHead.Disc, _subjectHead.Portrait) = (UiTheme.PaperShade, Portraits.Unexplored());
    }
    else if (showsUnit) {
      ShowUnit(state, pos, state.Troops[pos]);
    }
    else if (state.GetCityAt(pos) is { Owner: > 0 } city) {
      ShowCity(state, pos, city);
    }
    else {
      var tile = state.Grid[pos];
      _subjectTitle.Text = TileName(state, pos);
      _subjectNote.Text = tile.Kind == TileKind.Village ? "Bring a unit here to found a city" : TileNote(state, pos);
      (_subjectHead.Disc, _subjectHead.Portrait) = (tile.Owner > 0 ? state.ColorOf((uint)tile.Owner) : UiTheme.PaperShade, Portraits.Tile(state, pos));
      if (Construction.IsIceBank(tile) && state.KnowsUnitsOf((uint)tile.Owner)) ShowIceBank(state, tile);
    }

    _subject = SubjectAt(state, pos, !showsUnit);
    ShowUnder(state, pos, hasUnit, ground);
    ShowFacts(!explored ? [] : showsUnit ? UnitFacts(state, pos) : GroundFacts(state, pos));
    // The cards get the room that this sheet leaves: it has to be as wide as it's going to be, or the last one ends up on the token.
    SettleSheet();
    if (explored && !state.IsSpectator) DealCards(state, pos, !showsUnit);
    else ClearCards();
    SettleSheet();
  }

  /// <summary>Lines with nothing on them take no room.</summary>
  private void SettleSheet() {
    _subjectNote.Visible = _subjectNote.Text.Length > 0;
    _subjectStats.Visible = _subjectStats.GetChildCount() > 0;
    _seats.Visible = _seats.GetChildCount() > 0;
  }

  /// <summary>Where a unit stands on something, a picture of it leads there; the same picture leads back.</summary>
  private void ShowUnder(ClientGameState state, Vector2I pos, bool hasUnit, bool ground) {
    _underToggle.Visible = hasUnit;
    if (!hasUnit) return;
    var troop = state.Troops[pos];
    var color = state.ColorOf(troop.Player);
    _underToggle.Dress(ground ? PortraitStudio.Unit(troop.Type, state.EditionOf(troop.Player), color) : Portraits.Tile(state, pos), UNDER_SIZE);
    var name = ground ? TechCatalog.TroopDisplayName(troop.Type) : PlaceName(state, pos);
    _underToggle.TooltipText = name;
  }

  private void ShowUnit(ClientGameState state, Vector2I pos, TroopData troop) {
    var stats = state.Troops[troop.Type];
    var owner = state.GetPlayer(troop.Player);
    var color = state.ColorOf(troop.Player);
    var maxHp = state.MaxHpAt(pos);
    var note = state.GetTroopNote(pos);
    var status = state.GetTroopStatus(pos);
    (_subjectHead.Disc, _subjectHead.Portrait) = (color, PortraitStudio.Unit(troop.Type, state.EditionOf(troop.Player), color));
    _subjectTitle.Text = state.UnitNameAt(pos);
    if (troop.Player != state.MyPlayerId) {
      _subjectNote.Text = PlayerDisplayName(owner);
      _subjectNote.Paint(UiTheme.OnPaper(color));
    }
    else if (note.Carried is { } passenger) {
      _subjectNote.Text = $"{TechCatalog.TroopDisplayName(passenger)} on board";
    }
    else if (stats.GrowsInto is { } grown) {
      var left = Math.Max(1, (int)stats.GrowthTurns - (int)note.Growth);
      _subjectNote.Text = $"{TechCatalog.TroopDisplayName(grown)} in {left} turn{(left == 1 ? "" : "s")}";
    }

    if (state.HomeOf(pos) is { } home) {
      _home = home;
      _homeButton.Text = $"From {state.CityNameAt(home)}";
      _homeButton.Dress(Portraits.Tile(state, home), 30);
    }

    if (troop.Veteran) _subjectTags.AddChild(Ui.Token("star", 26f));
    else if (!stats.Skills.NeverPromotes() && note.Kills > 0) _subjectTags.AddChild(Victories(note.Kills));
    if (status.HasFlag(TroopStatusFlags.Frozen)) _subjectTags.AddChild(Ui.Pill("❄ Frozen", _iceTone));
    if (status.HasFlag(TroopStatusFlags.Poisoned)) _subjectTags.AddChild(Ui.Pill("☣ Poisoned", _poisonTone));
    if (status.HasFlag(TroopStatusFlags.Boosted)) _subjectTags.AddChild(Ui.Pill("⚡ Boosted", _boostTone));
    if (status.HasFlag(TroopStatusFlags.Bubbled)) _subjectTags.AddChild(Ui.Pill("In a bubble", _bubbleTone));

    var health = Ui.Counter("heart", $"{troop.Hp}/{maxHp}", "Health");
    if (troop.Hp < maxHp) ((Label)health.GetChild(1)).Paint(UiTheme.Danger);
    _subjectStats.AddChild(health);
    _subjectStats.AddChild(Ui.Counter("sword", TechCatalog.Number(Combat.AttackOf(state, pos)), "Attack"));
    _subjectStats.AddChild(Ui.Counter("shield", TechCatalog.Number(stats.Defense), "Defense", color));
    _subjectStats.AddChild(Ui.Counter("boot", $"{TroopMovement.PointsOf(stats, status, note.Tail)}", "Tiles per turn"));
    if (stats.Range > 1) _subjectStats.AddChild(Ui.Counter("bow", $"{stats.Range}", "Range"));
  }

  /// <summary>A star that fills up with every enemy taken down: three make a veteran.</summary>
  private static HBoxContainer Victories(uint kills) {
    var row = Ui.Row(-4);
    for (var i = 0u; i < TileActions.KILLS_TO_PROMOTE; i++) {
      var star = Ui.Token("star", 20f);
      if (i >= kills) star.Modulate = new Color(0.45f, 0.42f, 0.40f, 0.35f);
      row.AddChild(star);
    }
    var count = Math.Min(kills, TileActions.KILLS_TO_PROMOTE);
    (row.MouseFilter, row.TooltipText) = (Control.MouseFilterEnum.Pass, $"{count}/{TileActions.KILLS_TO_PROMOTE} kills");
    return row;
  }

  private void ShowCity(ClientGameState state, Vector2I pos, CityData city) {
    var tile = state.Grid[pos];
    var color = state.ColorOf((uint)city.Owner);
    var besieged = state.IsBesieged((uint)tile.City);
    (_subjectHead.Disc, _subjectHead.Portrait) = (color, Portraits.Tile(state, pos));
    _subjectTitle.Text = state.CityNameAt(pos);
    if (city.Capital) _subjectTags.AddChild(Ui.Token("crown", 30f));
    if (besieged) _subjectTags.AddChild(Ui.Pill("Besieged", UiTheme.Danger, "No coins while they are here"));
    _subjectStats.AddChild(Ui.Text($"Level {city.Level}", "Number"));
    if (city.Owner == (int)state.MyPlayerId) {
      _subjectStats.AddChild(Growth(city, color));
      _subjectStats.AddChild(Ui.Counter("coin", $"+{(besieged ? 0 : Economy.YieldOf(state, (uint)tile.City))}", "Every turn"));
    }
    else {
      _subjectStats.AddChild(Ui.Text(PlayerDisplayName(state.GetPlayer((uint)city.Owner)), "Strong", UiTheme.OnPaper(color)));
    }
    if (state.KnowsUnitsOf((uint)city.Owner)) ShowSeats(state, pos, city, color);
  }

  /// <summary>
  /// The mayor may call the city whatever they want. Whoever has no idea can take one of the names that people there like, or go back to the
  /// first one.
  /// </summary>
  private void AskCityName() {
    if (_lastState is not { } state || _lastSelectedTile is not { } pos || state.GetCityAt(pos) is not { Level: > 0 }) return;
    var (now, first, tile) = (state.CityNameAt(pos), state.FirstNameAt(pos), state.Grid[pos]);
    var ideas = Enumerable.Range(1, 3).Select(i => CityNames.NameFor(tile.Biome, (uint)tile.City + ((uint)i * 17u), state.GameId + (ulong)i));
    List<string> known = [.. (now == first ? ideas : ideas.Prepend(first)).Where(name => name != now && name.Length <= CityNames.LONGEST).Distinct().Take(3)];
    _question.AskName("A name for the city", "It will be on the sign, for everybody who gets there.", known, "Paint the sign",
      name => name.Length > CityNames.LONGEST ? "There isn't that much room on the sign" : null, name => {
        if (name != now) OnCityNamed?.Invoke(pos, name == first ? "" : name);
      }, now, CityNames.LONGEST);
  }

  /// <summary>How an ice bank is doing, the way a city would tell it: its level, how far it is on the way to the next one, and what it pays.</summary>
  private void ShowIceBank(ClientGameState state, Tile bank) {
    var frozen = Economy.FrozenTiles(state);
    _subjectStats.AddChild(Ui.Text($"Level {Economy.IceBankLevel(frozen)}", "Number"));
    if (ToNextIceLevel(frozen) is { } progress)
      _subjectStats.AddChild(Ui.Counter("ice", progress, $"{frozen} frozen tiles in all"));
    _subjectStats.AddChild(Ui.Counter("coin", $"+{Economy.IceBankStars(state)}", "Every turn"));
    // The numbers say all the rest.
    _subjectNote.Text = Construction.IsDecaying(bank) ? GONE_SOON : "";
  }

  /// <summary>How many frozen tiles an ice bank has for its next level, out of how many; null when it has got as big as it can.</summary>
  private static string? ToNextIceLevel(int frozen) => Economy.TilesToNextIceLevel(frozen) is { } left
    ? $"{Economy.TILES_PER_ICE_LEVEL - left}/{Economy.TILES_PER_ICE_LEVEL}"
    : null;

  /// <summary>
  /// Who comes from a city, and how many more could: everybody has a place, and the free ones are empty stools. A click on somebody
  /// goes there.
  /// </summary>
  private void ShowSeats(ClientGameState state, Vector2I pos, CityData city, Color color) {
    var units = state.UnitsFrom(pos).ConvertAll(unit => (At: unit, state.Troops[unit].Type, Tip: $"{state.UnitNameAt(unit)} {state.Troops[unit].Hp}/{state.MaxHpAt(unit)}"));
    var (taken, room) = (Math.Max(units.Count, city.Troops), Training.CapacityOf(city));
    var people = state.EditionOf((uint)city.Owner);
    var row = (pos, city.Owner, people, taken, room, string.Join('\n', units));
    if (_lastSeats == row) return;
    ClearSeats();
    _lastSeats = row;

    var side = Mathf.Min(SEAT, Mathf.Floor(SEATS_WIDTH / Math.Max(room, taken)));
    foreach (var (unit, type, tip) in units) {
      var seat = Ui.Button("", "QuietButton", () => OnTilePicked?.Invoke(unit, false), tooltip: tip);
      foreach (var look in (string[])["normal", "hover", "pressed", "hover_pressed"]) seat.AddThemeStyleboxOverride(look, SeatBox(look, 0f));
      seat.Dress(PortraitStudio.Unit(type, people, color), Mathf.RoundToInt(side));
      seat.IconAlignment = HorizontalAlignment.Center;
      seat.CustomMinimumSize = new Vector2(side, side);
      _seats.AddChild(seat);
    }
    for (var i = taken; i < room; i++) {
      var stool = Ui.Token("stool", side * 0.72f);
      stool.CustomMinimumSize = new Vector2(side, side * 0.72f);
      stool.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
      stool.Modulate = new Color(1f, 1f, 1f, 0.62f);
      _seats.AddChild(stool);
    }
    var count = Ui.Text($"{taken} of {room} units", "Strong", taken < room ? null : UiTheme.Danger);
    _seats.AddChild(Ui.Margin(10, 0, 0, 0, count));
  }

  private void ClearSeats() {
    if (_lastSeats == null) return;
    _lastSeats = null;
    Ui.Clear(_seats);
  }

  /// <summary>What there is behind somebody in the row of a city: nothing, until the pointer gets there.</summary>
  private static CarvedBox SeatBox(string state, float margin) => new() {
    Face = state switch { "normal" => Colors.Transparent, "hover" => UiTheme.PaperShade, _ => UiTheme.PaperEdge },
    Cut = 7f, Bevel = 0f, Depth = 0f, ContentMarginLeft = margin, ContentMarginRight = margin * 2f, ContentMarginTop = 0f, ContentMarginBottom = 0f,
  };

  /// <summary>One meeple for everybody the city needs to grow: the missing ones are only an outline of themselves.</summary>
  private static HBoxContainer Growth(CityData city, Color color) {
    var needed = Math.Max(1, city.MaxPopulation);
    var size = Mathf.Min(28f, 230f / needed);
    var row = Ui.Row(0);
    for (var i = 0; i < needed; i++) {
      var here = i < city.Population;
      var meeple = Ui.Token("meeple", size, here ? color : i < -city.Population ? UiTheme.Danger : UiTheme.PaperEdge);
      if (!here) meeple.Modulate = new Color(1f, 1f, 1f, 0.55f);
      row.AddChild(meeple);
    }
    (row.MouseFilter, row.TooltipText) = (Control.MouseFilterEnum.Pass, city.Population < 0
      ? $"{-city.Population} missing: {city.Population} coin{(city.Population == -1 ? "" : "s")} every turn"
      : $"{city.Population}/{needed} to level {city.Level + 1}");
    return row;
  }

  /// <summary>Name of what is on the ground, cities included.</summary>
  private static string PlaceName(ClientGameState state, Vector2I pos) =>
    state.GetCityAt(pos) is { Owner: > 0 } ? state.CityNameAt(pos) : TileName(state, pos);

  private static string TileName(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Village";
    if (Construction.TypeAt(state, pos) is { } building) return TechCatalog.BuildingDisplayName(building);
    if (tile.Ruin) return Construction.IsParcel(state, pos) ? "Parcel" : "Ancient Ruin";
    if (TroopMovement.IsBridge(tile)) return "Bridge";
    if (TroopMovement.IsWater(tile) && state.GetOverlay(pos) == TileOverlay.Algae) return "Algae";
    return SeesSpores(state, pos) ? "Spores" : ResourceName(tile) ?? TileKindName(tile.Kind);
  }

  /// <summary>Where the others see crops, Cymanti see something to plant fungi on.</summary>
  private static bool SeesSpores(ClientGameState state, Vector2I pos) =>
    state.MyPlayerId != 0 && state.TribeOf(state.MyPlayerId) == TribeType.Cymanti && Construction.HasSpores(state, pos);

  /// <summary>What the name of the tile leaves out: how a building is doing, its ground, whatever covers it, the road.</summary>
  private static string TileNote(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    var kind = TileKindName(tile.Kind);
    var name = TileName(state, pos);
    var parts = new List<string>(4);
    if (Construction.IsDecaying(tile)) parts.Add(GONE_SOON);
    if (Construction.IsTemple(state, pos)) parts.Add($"Level {Construction.TempleLevel(state, pos)}");
    else if (Construction.LevelOf(state, pos) is > 0 and var level) parts.Add($"Level {level}");
    if (Construction.StarsAt(state, pos) is > 0 and var stars) parts.Add($"+{stars} coin{(stars == 1 ? "" : "s")} every turn");
    if (Construction.HasNectar(state, pos)) parts.Add("Fruit");
    if (name != kind) parts.Add(kind);
    if (OverlayName(state.GetOverlay(pos)) is { Length: > 0 } overlay && overlay != name) parts.Add(overlay);
    if (tile.Roads && !TroopMovement.IsBridge(tile)) parts.Add("Road");
    if (Monuments.LighthouseAt(state, pos) != 0 && !Construction.IsLighthouse(tile)) parts.Add("Lighthouse");
    return string.Join(", ", parts);
  }

  // Details, only for those who ask --------------------------------------------------------------------------------

  private static List<(string Name, string Meaning)> UnitFacts(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var troop = state.Troops[pos];
    var stats = state.Troops[troop.Type];
    var status = state.GetTroopStatus(pos);
    if (status.HasFlag(TroopStatusFlags.Frozen)) facts.Add(("❄ Frozen", "cannot do anything this turn"));
    if (status.HasFlag(TroopStatusFlags.Poisoned)) facts.Add(("☣ Poisoned", "slower and half as good at defending, until it rests"));
    if (status.HasFlag(TroopStatusFlags.Boosted)) facts.Add(("⚡ Boosted", "+1 movement until it is attacked"));
    if (status.HasFlag(TroopStatusFlags.Bubbled)) facts.Add(("In a bubble", "+1 movement until it is attacked, or touches dry land"));
    if (troop.Veteran) facts.Add(("Veteran", $"+{TroopManager.VETERAN_HP} health"));
    if (state.GetTroopNote(pos).Tail is > 0 and var tail) facts.Add(("Tail", $"{tail} segment{(tail == 1 ? "" : "s")} behind it, and no more than one tile per turn"));
    if (Cover(state, pos) is { } cover) facts.Add(cover);
    facts.AddRange(TechCatalog.SkillsOf(stats));
    return facts;
  }

  /// <summary>What protects a unit where it stands.</summary>
  private static (string, string)? Cover(ClientGameState state, Vector2I pos) {
    var bonus = Combat.DefenseBonus(state, pos);
    if (state.GetTroopStatus(pos).HasFlag(TroopStatusFlags.Poisoned)) bonus *= 2f;
    if (bonus <= 1f) return null;
    var place = state.GetCityAt(pos) is { } city
      ? city.Wall ? "Behind city walls" : "In its city"
      : state.Grid[pos].Kind switch {
        TileKind.Forest => "In the forest",
        TileKind.Mountain => "On a mountain",
        TileKind.Water or TileKind.Ocean => "At sea",
        _ => "On flooded land",
      };
    return (place, $"defense ×{TechCatalog.Number(bonus)}");
  }

  private static List<(string Name, string Meaning)> GroundFacts(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var tile = state.Grid[pos];
    if (state.GetCityAt(pos) is { Owner: > 0 } city) {
      var stars = Economy.YieldOf(state, (uint)tile.City);
      facts.Add(("Coins", stars > city.Stars ? $"+{stars} every turn, {stars - city.Stars} from its buildings" : $"+{stars} every turn"));
      if (city.Capital) facts.Add(("Capital", "the city to protect"));
      else if (city.Connected) facts.Add(("Connected", "it trades with the capital: +1 population in both"));
      if (city.Wall) facts.Add(("City wall", "units inside defend much better"));
      if (city.Forge) facts.Add(("Workshop", "+1 coin every turn"));
      if (city.Parks > 0) facts.Add(("Parks", $"+{city.Parks} coin{(city.Parks == 1 ? "" : "s")} every turn"));
    }
    if (Construction.TypeAt(state, pos) is { } building && TechCatalog.BuildingHint(building) is { Length: > 0 } hint)
      facts.Add((TechCatalog.BuildingDisplayName(building), hint));
    if (Construction.IsDecaying(tile)) facts.Add(("Decomposing", "gone at the end of the turn, and everything it has cost comes back"));
    if (tile.Ruin) facts.Add(("Ancient Ruin", "a unit that starts its turn here can examine it"));
    if (ResourceName(tile) == "Starfish") facts.Add(("Starfish", $"{TileActions.STARFISH_STARS} coins for a unit that starts its turn here, with {TechCatalog.TechDisplayName(state.TechTreeOf(state.MyPlayerId).Definition.Resolve(TechIds.NAVIGATION))}"));
    if (Construction.HasKelp(tile) && !Construction.IsAquaFarm(tile)) facts.Add(("Kelp", state.TribeOf(state.MyPlayerId) == TribeType.Aquarion ? "room for an Aqua Farm" : "only Aquarion know how to farm it"));
    if (tile.Roads) facts.Add(("Road", "from road to road units move twice as far"));
    if (Monuments.LighthouseAt(state, pos) != 0) facts.Add(("Lighthouse", "one in every corner: finding it brings people to your capital"));
    if (SeesSpores(state, pos)) facts.Add(("Spores", "fungi grow here, and get taller on their own"));
    if (Construction.HasNectar(state, pos)) facts.Add(("Fruit", "grows on the algae, and can be picked like any other"));
    switch (state.GetOverlay(pos)) {
      case TileOverlay.Ice: facts.Add(("Ice", "can be crossed on foot, not by ship")); break;
      case TileOverlay.Algae: facts.Add(("Algae", "anybody can walk on them, but only Cymanti get across without stopping")); break;
      case TileOverlay.Flooded: facts.Add(("Flooded", state.TribeOf(state.MyPlayerId) == TribeType.Aquarion ? "land and sea at once: your people swim through it, and ships get stuck" : "land and sea at once: units walk through it, ships get in, and one of your units can drain it")); break;
      case TileOverlay.Spores when !SeesSpores(state, pos): facts.Add(("Spores", "Cymanti can grow fungi here")); break;
    }
    return facts;
  }

  private void ShowFacts(List<(string Name, string Meaning)> facts) {
    _factsToggle.Visible = facts.Count > 0;
    if (facts.SequenceEqual(_lastFacts)) return;
    _lastFacts = facts;
    Ui.Clear(_facts);
    foreach (var (name, meaning) in facts) {
      var label = Ui.Text(name, "Strong");
      label.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
      _facts.AddChild(Ui.Row(8, label, Ui.Paragraph(meaning, "Caption")));
    }
  }

  // What can be done there --------------------------------------------------------------------------------------------

  private void ClearCards() {
    if (_lastHand == null && _cards.Count == 0) return;
    _lastHand = null;
    _cards.Deal([], 0f, stays: false);
    _cards.Visible = false;
  }

  /// <summary>
  /// Puts on the table a card for everything that can be done. What needs another technology is not shown, what needs more
  /// stars comes last, and what only needs a turn of patience says so.
  /// </summary>
  private void DealCards(ClientGameState state, Vector2I pos, bool ground) {
    var city = state.GetCityAt(pos);
    var reward = ground && state.IsMyTurn && city is { } mine && mine.Owner == (int)state.MyPlayerId ? mine.PendingRewardLevel : 0;
    var trainOptions = ground ? state.GetTrainOptions(pos) : [];
    var hand = new Hand(pos, ground, state.IsMyTurn, state.EditionOf(state.MyPlayerId), state.MyPlayer?.Stars ?? 0,
      !ground && state.CanCaptureAt(pos), !ground && state.CanCaptureLater(pos), reward,
      ground ? state.GetBuildOptions(pos).Where(o => o.Available || OnlyStarsMissing(o.DisabledReason)).OrderByDescending(o => o.Available).ToList() : [],
      trainOptions.Where(o => o.Available || OnlyStarsMissing(o.DisabledReason)).OrderByDescending(o => o.Available).ToList(),
      [.. state.GetTileActionOptions(pos).Where(o => TileActions.IsForTroop(o.Action) != ground && (o.Available || o.Later || OnlyStarsMissing(o.DisabledReason)))]);

    // A city that cannot train says why. When it's full it doesn't help to move whoever is in the way.
    if (state.IsMyTurn && trainOptions.Count > 0 && hand.Trains.Count == 0 && city is { } crowded) {
      if (crowded.Troops >= Training.CapacityOf(crowded)) _subjectNote.Text = "No room for more units";
      else if (state.Troops[pos] is var guest && guest.IsValid()) {
        _subjectNote.Text = guest.Player == state.MyPlayerId ? "Move the unit to train another"
          : state.AreAllies(guest.Player, state.MyPlayerId) ? "Nobody can be trained with a guest at the gates" : "Get the enemy out to train somebody";
      }
    }

    if (hand.Equals(_lastHand)) return;
    var stays = _lastHand is { } last && (last.Position, last.Ground) == (hand.Position, hand.Ground);
    _lastHand = hand;
    var cards = new Deck(this, state, hand).Deal(out var room);
    foreach (var card in cards) card.WakesIn = _hasPressedKey ? Ui.EXPECTED : Ui.UNSEEN;
    _cards.Deal(cards, room, stays);
    _cards.Visible = cards.Count > 0;
  }

  /// <summary>The same cards again, for a window that isn't as wide as before.</summary>
  private void DealAgain() {
    if (_lastHand is not { } hand || _lastState is not { } state || _lastSelectedTile != hand.Position) return;
    _lastHand = null;
    DealCards(state, hand.Position, hand.Ground);
  }

  /// <summary>Turns the options of a tile into cards.</summary>
  private readonly struct Deck(GameHud hud, ClientGameState state, Hand hand) {
    private readonly TribeType _biome = state.Grid[hand.Position].Biome;
    private readonly TribeType _tribe = state.TribeOf(state.MyPlayerId);
    private readonly Edition _edition = hand.People;
    private readonly Color _color = state.ColorOf(state.MyPlayerId);

    /// <param name="room">How much of it there is next to the sheet: from the last card on, they slide.</param>
    public List<ActionCard> Deal(out float room) {
      var (table, pos) = (hud, hand.Position);
      var captures = hand.Captures || hand.CapturesLater;
      var count = hand.Builds.Count + hand.Trains.Count + hand.Actions.Count + (hand.Reward >= 2 ? 1 : 0) + (captures ? 1 : 0);
      // Cards get narrower when there are many, down to where their names can still be read.
      var sheet = Mathf.Max(330f, hud._selection.GetCombinedMinimumSize().X);
      room = Mathf.Max(ActionCard.MAX_WIDTH * 1.5f, hud.GetViewportWidth() - sheet - TURN_TOKEN - (MARGIN * 4f) - 22f);
      var width = Mathf.Clamp((room / Math.Max(1, count)) - 9f, ActionCard.MIN_WIDTH, ActionCard.MAX_WIDTH);
      var cards = new List<ActionCard>(count);

      if (hand.Reward >= 2) {
        var cityName = PlaceName(state, pos);
        var level = hand.Reward;
        cards.Add(new ActionCard("Choose reward", PortraitStudio.Token("trophy"), width, _prizeGround, () => table.ShowCityRewardModal(pos, cityName, level), special: true));
      }
      if (captures) {
        var name = state.GetCityAt(pos) is { Owner: 0 } ? "Capture Village" : "Capture City";
        cards.Add(hand.Captures
          ? new ActionCard(name, Portraits.Tile(state, pos), width, _prizeGround, () => table.OnCapturePressed?.Invoke(pos), special: true)
          : new ActionCard(name, Portraits.Tile(state, pos), width, _prizeGround, null, "The unit has just arrived").Says("Next turn"));
      }
      foreach (var option in hand.Actions) cards.Add(Action(option, width));
      foreach (var option in hand.Builds) cards.Add(Build(option, width));
      foreach (var option in hand.Trains) cards.Add(Train(option, width));
      return cards;
    }

    private ActionCard Build(BuildOption option, float width) {
      var (table, pos, type) = (hud, hand.Position, option.Type);
      var land = TechCatalog.BiomeGroundColor(_biome).Lerp(UiTheme.Paper, 0.45f);
      var isMonument = state.Buildings[type]?.Wonder != Wonder.None;
      var tooltip = TechCatalog.BuildingHint(type);
      if (option.DisabledReason is { } reason) tooltip = $"{tooltip}\n{reason}".Trim();
      return new ActionCard(option.Name, Portraits.Building(type, _biome, _color, Math.Max(1, Construction.LevelIf(state, pos, type))), width, isMonument ? _prizeGround : land,
          option.Available ? () => table.OnBuildPressed?.Invoke(pos, type) : null, tooltip, special: isMonument && option.Available)
        .Costs(option.Cost).Gives(option.PopulationGain, _color).Earns(option.StarsPerTurn).ReadsAbout(Almanac.IdOf(type));
    }

    private ActionCard Train(TrainOption option, float width) {
      var (table, pos, type) = (hud, hand.Position, option.Type);
      var skills = string.Join(", ", TechCatalog.SkillsOf(option.Stats).Select(skill => skill.Name));
      return new ActionCard(option.Name, PortraitStudio.Unit(type, _edition, _color), width, _color.Lerp(UiTheme.Paper, 0.62f),
        option.Available ? () => table.OnTrainPressed?.Invoke(pos, type) : null, skills).Counts(NumbersOf(option.Stats)).Costs(option.Stats.Cost).ReadsAbout(Almanac.IdOf(type));
    }

    private static (string Token, string Value)[] NumbersOf(Troop unit) {
      List<(string, string)> numbers = [("heart", $"{unit.MaxHp}"), ("sword", TechCatalog.Number(unit.Attack)), ("shield", TechCatalog.Number(unit.Defense)), ("boot", $"{unit.Movement}")];
      if (unit.Range > 1) numbers.Add(("bow", $"{unit.Range}"));
      return [.. numbers];
    }

    private ActionCard Action(TileActionOption option, float width) {
      var (table, pos, kind) = (hud, hand.Position, option.Action);
      var isPrize = kind is TileActionKind.ExamineRuin or TileActionKind.Promote or TileActionKind.HarvestStarfish;
      var tooltip = option.DisabledReason is { } reason && !option.Later ? $"{option.Description}\n{reason}" : option.Description;
      var unit = state.Troops[pos].IsValid() ? state.UnitNameAt(pos) : "";
      var card = new ActionCard(option.Name, Picture(kind), width, isPrize ? _prizeGround : UiTheme.PaperShade,
        option.Available ? () => table.Act(unit, pos, option) : null, tooltip, special: isPrize && option.Available);
      if (option.Later) card.Says("Next turn");
      return card.Costs(option.Cost).Earns(option.StarsGained);
    }

    private Texture2D Picture(TileActionKind kind) => kind switch {
      TileActionKind.EnchantAnimal => PortraitStudio.Unit(TroopType.Polytaur, _edition, _color),
      TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
        PortraitStudio.Unit(TileActions.UpgradeOf(kind), _edition, _color),
      // Whoever has been below deck all this time.
      TileActionKind.Disembark => PortraitStudio.Unit(state.GetTroopNote(hand.Position).Carried ?? TroopType.Warrior, _edition, _color),
      _ => PortraitStudio.Token(kind switch {
        TileActionKind.Disband => "flag",
        TileActionKind.GrowForest => "sapling",
        TileActionKind.BurnForest => "torch",
        TileActionKind.ClearForest => "axe",
        TileActionKind.DestroyBuilding => "hammer",
        TileActionKind.BreakIce => "ice",
        TileActionKind.Explode => "bomb",
        TileActionKind.Recover => "campfire",
        TileActionKind.Promote => "medal",
        TileActionKind.HealOthers => "potion",
        TileActionKind.Swarm => "horn",
        TileActionKind.ExamineRuin => "magnifier",
        TileActionKind.HarvestStarfish => "starfish",
        TileActionKind.FreezeArea => "snowflake",
        TileActionKind.Flood => "bucket",
        TileActionKind.Drain => "sponge",
        TileActionKind.Fertilize => "watering_can",
        TileActionKind.Decompose => "leftovers",
        _ => "book",
      }),
    };
  }

  /// <summary>Goes on with something, or asks first: what these two take away never comes back.</summary>
  private void Act(string unit, Vector2I pos, TileActionOption option) {
    void Go() => OnTileActionPressed?.Invoke(pos, option.Action);
    var refund = option.StarsGained;
    switch (option.Action) {
      case TileActionKind.Disband:
        _question.Ask(option.Name, $"Your {unit} goes home for good.{(refund > 0 ? $"\nYou get {refund} coin{(refund == 1 ? "" : "s")} back." : "")}", "Disband", Go);
        break;
      case TileActionKind.DestroyBuilding:
        _question.Ask(option.Name, $"{option.Description}.", "Destroy", Go);
        break;
      default:
        Go();
        break;
    }
  }

  private float GetViewportWidth() => IsInsideTree() ? GetViewport().GetVisibleRect().Size.X : 1280f;

  private static bool OnlyStarsMissing(string? reason) => reason != null && reason.StartsWith("Need ", StringComparison.Ordinal);

  // Note next to the pointer ------------------------------------------------------------------------------------------

  private void BuildHoverTag() {
    _hoverTitle = Ui.Text("", "OnWoodStrong");
    _hoverNote = Ui.Text("", "OnWoodCaption");
    _hoverTag = Ui.Panel("HoverTag", Ui.Column(-1, _hoverTitle, _hoverNote));
    _hoverTag.MouseFilter = Control.MouseFilterEnum.Ignore;
    _hoverTag.Visible = false;
    AddChild(_hoverTag);
  }

  private void ShowHover(
    ClientGameState state, Vector2I? selectedTile, Vector2I? hoveredTile, AttackTargetInfo? hoveredAttack, HashSet<Vector2I>? reachableTiles) {
    var (title, note) = hoveredTile is { } at && state.IsInside(at) && state.IsTileExplored(at)
      ? DescribeHover(state, selectedTile, at, hoveredAttack, reachableTiles)
      : ("", "");
    _hoverTitle.Text = title;
    _hoverNote.Text = note;
    _hoverNote.Visible = note.Length > 0;
    if (hoveredTile != _hoverTile || title.Length == 0 || hoveredTile == selectedTile) _hoverTag.Visible = false;
    if (hoveredTile != _hoverTile) _hoverSince = Time.GetTicksMsec();
    _hoverTile = title.Length == 0 || hoveredTile == selectedTile ? null : hoveredTile;
    _hoverTag.ResetSize();
  }

  /// <summary>
  /// What a click would do, and who is there. Whatever can be seen on the board, or read on the sign of a city, isn't said again: over
  /// most tiles there is nothing to say.
  /// </summary>
  private static (string Title, string Note) DescribeHover(
    ClientGameState state, Vector2I? selectedTile, Vector2I at, AttackTargetInfo? hoveredAttack, HashSet<Vector2I>? reachableTiles) {
    var troop = state.Troops[at];
    var unit = troop.IsValid() ? $"{state.UnitNameAt(at)} {troop.Hp}/{state.MaxHpAt(at)}" : "";
    if (selectedTile is { } sel && state.GetInfiltratePreview(sel, at) is { } infiltrate)
      return ("Infiltrate", $"{infiltrate.StealStars}✪, {infiltrate.RebelCount} {infiltrate.RebelKind}");
    if (hoveredAttack is { Imagined: true } duel && selectedTile is { } fighter) return (unit, Thought(state, fighter, duel));
    if (hoveredAttack is { Drenches: true }) return ("Flood it", "");
    if (hoveredAttack is { Converts: true, ExpectedDamage: 0 }) return ("Convert", "");
    // The outcome is over their heads.
    if (hoveredAttack != null) return ("", "");
    if (TryGetNavalTransitionHint(state, selectedTile, at, reachableTiles) is { } naval) return (naval, "");
    if (reachableTiles?.Contains(at) == true) return ("", "");
    if (troop.IsValid()) return (unit, "");
    var tile = state.Grid[at];
    return tile.Kind != TileKind.Village && (Construction.TypeAt(state, at) != null || tile.Ruin) ? (TileName(state, at), LevelNote(state, at)) : ("", "");
  }

  /// <summary>How far a building has got, if that is something it does.</summary>
  private static string LevelNote(ClientGameState state, Vector2I at) =>
    Construction.IsIceBank(state.Grid[at]) ? state.KnowsUnitsOf((uint)state.Grid[at].Owner) ? $"Level {Economy.IceBankLevel(Economy.FrozenTiles(state))}" : ""
      : Construction.IsTemple(state, at) ? $"Level {Construction.TempleLevel(state, at)}"
      : Construction.LevelOf(state, at) is > 0 and var level ? $"Level {level}" : "";

  /// <summary>A fight that isn't going to happen now, in words.</summary>
  private static string Thought(ClientGameState state, Vector2I fighter, AttackTargetInfo duel) {
    var given = duel switch {
      { KillsTarget: true } => "kills it",
      { Converts: true, ExpectedDamage: 0 } => "converts it",
      _ => $"-{duel.ExpectedDamage}",
    };
    var taken = duel.KillsAttacker ? ", and dies" : duel.RetaliationDamage > 0 ? $", takes {duel.RetaliationDamage}" : "";
    return $"If the {TechCatalog.TroopDisplayName(state.Troops[fighter].Type)} attacked: {given}{taken}";
  }

  /// <summary>The note waits for the pointer to rest on a tile, and stays out of the way of buttons and panels.</summary>
  private void FollowPointer() {
    if (_hoverTile == null) return;
    var viewport = GetViewport();
    if (IsModalOpen || OS.HasFeature("mobile") || Input.IsMouseButtonPressed(MouseButton.Left) || viewport.GuiGetHoveredControl() != null) {
      _hoverTag.Visible = false;
      _hoverSince = Time.GetTicksMsec();
      return;
    }
    if (Time.GetTicksMsec() - _hoverSince < HOVER_DELAY_MS) return;
    _hoverTag.Visible = true;
    var screen = viewport.GetVisibleRect().Size;
    var place = viewport.GetMousePosition() + new Vector2(18f, 22f);
    _hoverTag.Position = new Vector2(Mathf.Min(place.X, screen.X - _hoverTag.Size.X - 8f), Mathf.Min(place.Y, screen.Y - _hoverTag.Size.Y - 8f)).Round();
  }

  private static string? TryGetNavalTransitionHint(
    ClientGameState state, Vector2I? selectedTile, Vector2I hovered, HashSet<Vector2I>? reachableTiles) {
    if (reachableTiles == null || selectedTile is not { } sel || !state.IsInside(sel) || !reachableTiles.Contains(hovered)) return null;
    var troop = state.Troops[sel];
    if (!troop.IsValid() || troop.Player != state.MyPlayerId) return null;
    var skills = state.Troops[troop.Type].Skills;
    if (state.EmbarksAt((int)state.MyPlayerId, troop.Type, hovered)) return "All aboard";
    return skills.HasSkill(Skill.Carry) && TroopMovement.IsLanding(state.Grid[hovered], state.GetOverlay(hovered)) ? "Go ashore" : null;
  }

  // Names ----------------------------------------------------------------------------------------------------------------

  private static string TileKindName(TileKind kind) => kind.ToString();

  private static string OverlayName(TileOverlay overlay) => overlay == TileOverlay.None ? "" : overlay.ToString();

  private static string? ResourceName(Tile tile) => (tile.Kind, tile.Modifier) switch {
    (TileKind.Field, (int)FieldTileModifier.Crop) => "Crop",
    (TileKind.Field, (int)FieldTileModifier.Fruit) => "Fruit",
    (TileKind.Mountain, (int)MountainTileModifier.Ore) => "Ore",
    (TileKind.Forest, (int)ForestTileModifier.Animal) => "Animal",
    (TileKind.Water or TileKind.Ocean, (int)WaterTileModifier.Fish) => "Fish",
    (TileKind.Water or TileKind.Ocean, (int)WaterTileModifier.Star) => "Starfish",
    (TileKind.Ocean, (int)OceanTileModifier.Kelp) => "Kelp",
    _ => null,
  };
}
