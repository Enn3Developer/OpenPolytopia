namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What is on the selected tile. A unit and the ground below it are looked at one at a time.</summary>
internal sealed partial class TileCard : PanelContainer {
  private const float FACTS_WIDTH = 400f, PORTRAIT = 116f;
  private const int UNDER_SIZE = 54;
  /// <summary>A place in a city, and the room for all of them.</summary>
  private const float SEAT = 42f, SEATS_WIDTH = 400f;

  private static readonly Color _iceTone = Color.FromHtml("#4C9CC4");
  private static readonly Color _poisonTone = Color.FromHtml("#7E9A2C");
  private static readonly Color _boostTone = Color.FromHtml("#D9A02F");
  private static readonly Color _bubbleTone = Color.FromHtml("#3E9DBB");

  private readonly Medallion _head = new(PORTRAIT, UiTheme.PaperShade);
  private readonly Label _title = Ui.Text("", "Title"), _note = Ui.Text("", "Caption");
  private readonly HBoxContainer _tags = Ui.Row(6), _stats = Ui.Row(14), _seats = Ui.Row(0);
  private readonly Button _rename, _home, _under;
  private readonly VBoxContainer _facts = Ui.Column(5);
  /// <summary>Who sits in a city now: they are put there again only when that changes.</summary>
  private (Vector2I City, int Owner, Edition People, int Taken, int Room, string Units)? _lastSeats;
  private List<(string Name, string Meaning)> _lastFacts = [];
  private Vector2I _homeAt;
  private string? _subject;

  /// <summary>Asks for the other thing on the same tile: the unit, or the ground below it.</summary>
  public event Action? LayerToggled;
  /// <summary>Asks for something on another tile: the unit there, or the ground.</summary>
  public event Action<Vector2I, bool>? TilePicked;
  /// <summary>The city could have another name.</summary>
  public event Action? RenamePressed;

  /// <summary>What the rulebook opens at from here.</summary>
  public string? Subject => Visible ? _subject : null;
  internal Button Facts { get; }
  internal Button Rules { get; }

  public TileCard() {
    Facts = Ui.IconButton("info", () => _facts.Visible = !_facts.Visible, "Details");
    Rules = Ui.IconButton("book", () => Rulebook.Instance?.Open(_subject), "").TellsKey(Shortcut.Rulebook, "Read about it in the rulebook");
    _rename = Ui.IconButton("pencil", () => RenamePressed?.Invoke(), "Give it a name");
    _home = Ui.Button("", "QuietButton", () => TilePicked?.Invoke(_homeAt, true));
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed"]) _home.AddThemeStyleboxOverride(state, SeatBox(state, 3f));
    var words = Ui.Column(0, Ui.Row(8, _title, _tags, Ui.Row(0, _rename, Facts, Rules)), Ui.Row(6, _note, _home), _stats, _seats);
    words.Alignment = BoxContainer.AlignmentMode.Center;

    // The other thing on the same tile: the city below a unit, or the unit above it.
    _under = Ui.Button("", "SmallButton", () => LayerToggled?.Invoke());
    _under.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    (_facts.CustomMinimumSize, _facts.Visible) = (new Vector2(FACTS_WIDTH, 0f), false);
    AddChild(Ui.Column(12, Ui.Row(12, Ui.Overhang(_head, new Vector2(PORTRAIT - 18f, 66f), new Vector2(-20f, -48f)), words, _under), _facts));
    (SizeFlagsVertical, Visible) = (SizeFlags.ShrinkEnd, false);
  }

  /// <param name="state">The match.</param>
  /// <param name="pos">Which tile.</param>
  /// <param name="ground">Whether it's about the ground, also when there is a unit on it.</param>
  /// <param name="remark">What there is to say about what can be done there, if anything.</param>
  public void Show(ClientGameState state, Vector2I pos, bool ground, string? remark) {
    Visible = true;
    Ui.Clear(_tags);
    Ui.Clear(_stats);
    _note.Text = "";
    _note.Paint(UiTheme.InkSoft);

    var isKnown = state.IsTileExplored(pos);
    var hasUnit = isKnown && state.Troops[pos].IsValid();
    var showsUnit = hasUnit && !ground;
    var city = state.GetCityAt(pos);
    // Whatever can be clicked stays there while the others play: a button that goes away for a moment forgets that it was pressed.
    _home.Visible = showsUnit && state.HomeOf(pos) != null;
    _rename.Visible = isKnown && !showsUnit && !state.IsSpectator && !state.Over && city is { Level: > 0 } own && own.Owner == (int)state.MyPlayerId;
    if (showsUnit || city is not { Owner: > 0 } home || !isKnown || !state.KnowsUnitsOf((uint)home.Owner)) ClearSeats();
    if (!isKnown) {
      (_title.Text, _note.Text) = ("Unexplored Territory", TileWords.NoteOfTheUnknown(state, pos));
      (_head.Disc, _head.Portrait) = (UiTheme.PaperShade, Portraits.Unexplored());
    }
    else if (showsUnit) ShowUnit(state, pos, state.Troops[pos]);
    else if (city is { Owner: > 0 } known) ShowCity(state, pos, known);
    else ShowGround(state, pos);
    if (remark != null) _note.Text = remark;

    _subject = TileWords.SubjectAt(state, pos, !showsUnit);
    ShowUnder(state, pos, hasUnit, ground);
    ShowFacts(!isKnown ? [] : showsUnit ? TileWords.FactsAboutUnit(state, pos) : TileWords.FactsAboutGround(state, pos));
    _note.Visible = _note.Text.Length > 0;
    _stats.Visible = _stats.GetChildCount() > 0;
    _seats.Visible = _seats.GetChildCount() > 0;
  }

  /// <summary>Where a unit stands on something, a picture of it leads there; the same picture leads back.</summary>
  private void ShowUnder(ClientGameState state, Vector2I pos, bool hasUnit, bool ground) {
    _under.Visible = hasUnit;
    if (!hasUnit) return;
    var troop = state.Troops[pos];
    _under.Dress(ground ? PortraitStudio.Unit(troop.Type, state.EditionOf(troop.Player), state.ColorOf(troop.Player)) : Portraits.Tile(state, pos), UNDER_SIZE);
    _under.TooltipText = ground ? TechCatalog.TroopDisplayName(troop.Type) : TileWords.PlaceAt(state, pos);
  }

  private void ShowFacts(List<(string Name, string Meaning)> facts) {
    Facts.Visible = facts.Count > 0;
    if (facts.SequenceEqual(_lastFacts)) return;
    _lastFacts = facts;
    Ui.Clear(_facts);
    foreach (var (name, meaning) in facts) {
      var label = Ui.Text(name, "Strong");
      label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
      _facts.AddChild(Ui.Row(8, label, Ui.Paragraph(meaning, "Caption")));
    }
  }

  // Units ---------------------------------------------------------------------------------------------------------------

  private void ShowUnit(ClientGameState state, Vector2I pos, TroopData troop) {
    var stats = state.Troops[troop.Type];
    var color = state.ColorOf(troop.Player);
    var note = state.GetTroopNote(pos);
    var status = state.GetTroopStatus(pos);
    (_head.Disc, _head.Portrait) = (color, PortraitStudio.Unit(troop.Type, state.EditionOf(troop.Player), color));
    _title.Text = state.UnitNameAt(pos);
    if (troop.Player != state.MyPlayerId) {
      _note.Text = People.NameOf(state.GetPlayer(troop.Player));
      _note.Paint(UiTheme.OnPaper(color));
    }
    else if (note.Carried is { } passenger) _note.Text = $"{TechCatalog.TroopDisplayName(passenger)} on board";
    else if (stats.GrowsInto is { } grown) {
      var left = Math.Max(1, (int)stats.GrowthTurns - (int)note.Growth);
      _note.Text = $"{TechCatalog.TroopDisplayName(grown)} in {left} turn{(left == 1 ? "" : "s")}";
    }

    if (state.HomeOf(pos) is { } home) {
      _homeAt = home;
      _home.Text = $"From {state.CityNameAt(home)}";
      _home.Dress(Portraits.Tile(state, home), 30);
    }

    if (troop.Veteran) _tags.AddChild(Ui.Token("star", 26f));
    else if (!stats.Skills.NeverPromotes() && note.Kills > 0) _tags.AddChild(Victories(note.Kills));
    foreach (var (flag, words, tone) in ((TroopStatusFlags, string, Color)[])[
      (TroopStatusFlags.Frozen, "❄ Frozen", _iceTone), (TroopStatusFlags.Poisoned, "☣ Poisoned", _poisonTone), (TroopStatusFlags.Boosted, "⚡ Boosted", _boostTone), (TroopStatusFlags.Bubbled, "In a bubble", _bubbleTone),
    ]) {
      if (status.HasFlag(flag)) _tags.AddChild(Ui.Pill(words, tone));
    }

    var maxHp = state.MaxHpAt(pos);
    var health = Ui.Counter("heart", $"{troop.Hp}/{maxHp}", "Health");
    if (troop.Hp < maxHp) ((Label)health.GetChild(1)).Paint(UiTheme.Danger);
    _stats.AddChild(health);
    _stats.AddChild(Ui.Counter("sword", TechCatalog.Number(Combat.AttackOf(state, pos)), "Attack"));
    _stats.AddChild(Ui.Counter("shield", TechCatalog.Number(stats.Defense), "Defense", color));
    _stats.AddChild(Ui.Counter("boot", $"{TroopMovement.PointsOf(stats, status, note.Tail)}", "Tiles per turn"));
    if (stats.Range > 1) _stats.AddChild(Ui.Counter("bow", $"{stats.Range}", "Range"));
  }

  /// <summary>A star that fills up with every enemy taken down: three make a veteran.</summary>
  private static HBoxContainer Victories(uint kills) {
    var row = Ui.Row(-4);
    for (var i = 0u; i < TileActions.KILLS_TO_PROMOTE; i++) {
      var star = Ui.Token("star", 20f);
      if (i >= kills) star.Modulate = new Color(0.45f, 0.42f, 0.40f, 0.35f);
      row.AddChild(star);
    }
    (row.MouseFilter, row.TooltipText) = (MouseFilterEnum.Pass, $"{Math.Min(kills, TileActions.KILLS_TO_PROMOTE)}/{TileActions.KILLS_TO_PROMOTE} kills");
    return row;
  }

  // The ground and what is built on it --------------------------------------------------------------------------------------

  private void ShowGround(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    (_title.Text, _note.Text) = (TileWords.NameOf(state, pos), TileWords.NoteOf(state, pos));
    (_head.Disc, _head.Portrait) = (tile.Owner > 0 ? state.ColorOf((uint)tile.Owner) : UiTheme.PaperShade, Portraits.Tile(state, pos));
    if (Construction.IsIceBank(tile) && state.KnowsUnitsOf((uint)tile.Owner)) ShowIceBank(state, tile);
  }

  /// <summary>How an ice bank is doing, the way a city would tell it: its level, how far it is on the way to the next one, and what it pays.</summary>
  private void ShowIceBank(ClientGameState state, Tile bank) {
    var frozen = Economy.FrozenTiles(state);
    _stats.AddChild(Ui.Text($"Level {Economy.IceBankLevel(frozen)}", "Number"));
    if (Economy.TilesToNextIceLevel(frozen) is { } left)
      _stats.AddChild(Ui.Counter("ice", $"{Economy.TILES_PER_ICE_LEVEL - left}/{Economy.TILES_PER_ICE_LEVEL}", $"{frozen} frozen tiles in all"));
    _stats.AddChild(Ui.Counter("coin", $"+{Economy.IceBankStars(state)}", "Every turn"));
    // The numbers say all the rest.
    _note.Text = Construction.IsDecaying(bank) ? TileWords.GONE_SOON : "";
  }

  // Cities ------------------------------------------------------------------------------------------------------------------

  private void ShowCity(ClientGameState state, Vector2I pos, CityData city) {
    var id = (uint)state.Grid[pos].City;
    var color = state.ColorOf((uint)city.Owner);
    var isBesieged = state.IsBesieged(id);
    (_head.Disc, _head.Portrait) = (color, Portraits.Tile(state, pos));
    _title.Text = state.CityNameAt(pos);
    if (city.Capital) _tags.AddChild(Ui.Token("crown", 30f));
    if (isBesieged) _tags.AddChild(Ui.Pill("Besieged", UiTheme.Danger, "No coins while they are here"));
    _stats.AddChild(Ui.Text($"Level {city.Level}", "Number"));
    if (city.Owner == (int)state.MyPlayerId) {
      _stats.AddChild(Growth(city, color));
      _stats.AddChild(Ui.Counter("coin", $"+{(isBesieged ? 0 : Economy.YieldOf(state, id))}", "Every turn"));
    }
    else _stats.AddChild(Ui.Text(People.NameOf(state.GetPlayer((uint)city.Owner)), "Strong", UiTheme.OnPaper(color)));
    if (state.KnowsUnitsOf((uint)city.Owner)) ShowSeats(state, pos, city, color);
  }

  /// <summary>One meeple for everybody the city needs to grow: the missing ones are only an outline of themselves.</summary>
  private static HBoxContainer Growth(CityData city, Color color) {
    var needed = Math.Max(1, city.MaxPopulation);
    var size = Mathf.Min(28f, 230f / needed);
    var row = Ui.Row(0);
    for (var i = 0; i < needed; i++) {
      var isHere = i < city.Population;
      var meeple = Ui.Token("meeple", size, isHere ? color : i < -city.Population ? UiTheme.Danger : UiTheme.PaperEdge);
      if (!isHere) meeple.Modulate = new Color(1f, 1f, 1f, 0.55f);
      row.AddChild(meeple);
    }
    (row.MouseFilter, row.TooltipText) = (MouseFilterEnum.Pass, city.Population < 0
      ? $"{-city.Population} missing: {city.Population} coin{(city.Population == -1 ? "" : "s")} every turn"
      : $"{city.Population}/{needed} to level {city.Level + 1}");
    return row;
  }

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
      var seat = Ui.Button("", "QuietButton", () => TilePicked?.Invoke(unit, false), tooltip: tip);
      foreach (var look in (string[])["normal", "hover", "pressed", "hover_pressed"]) seat.AddThemeStyleboxOverride(look, SeatBox(look, 0f));
      seat.Dress(PortraitStudio.Unit(type, people, color), Mathf.RoundToInt(side));
      (seat.IconAlignment, seat.CustomMinimumSize) = (HorizontalAlignment.Center, new Vector2(side, side));
      _seats.AddChild(seat);
    }
    for (var i = taken; i < room; i++) {
      var stool = Ui.Token("stool", side * 0.72f);
      (stool.CustomMinimumSize, stool.SizeFlagsVertical, stool.Modulate) = (new Vector2(side, side * 0.72f), SizeFlags.ShrinkEnd, new Color(1f, 1f, 1f, 0.62f));
      _seats.AddChild(stool);
    }
    _seats.AddChild(Ui.Margin(10, 0, 0, 0, Ui.Text($"{taken} of {room} units", "Strong", taken < room ? null : UiTheme.Danger)));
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
}
