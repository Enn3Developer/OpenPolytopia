namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What is on the selected tile, what can be done there, and the note next to the pointer.</summary>
public partial class GameHud {
  private const float FACTS_WIDTH = 400f;
  private const float PORTRAIT = 116f;

  private static readonly Color _iceTone = Color.FromHtml("#4C9CC4");
  private static readonly Color _poisonTone = Color.FromHtml("#7E9A2C");
  private static readonly Color _boostTone = Color.FromHtml("#D9A02F");

  /// <summary>Skills in the words of the rule book; those that change nothing yet are left out.</summary>
  private static readonly (Skill Skill, string Meaning)[] _skillMeanings = [
    (Skill.Dash, "can attack after moving"),
    (Skill.Escape, "can move after attacking"),
    (Skill.Persist, "can attack again after killing an enemy"),
    (Skill.Convert, "brings an enemy unit to your side"),
    (Skill.Splash, "also damages the enemies next to the target"),
    (Skill.Heal, "heals the friendly units around it"),
    (Skill.Boost, "makes the friendly units around it faster and stronger"),
    (Skill.Fortify, "defends better inside your cities"),
    (Skill.Scout, "sees farther than other units"),
    (Skill.Surprise, "enemies cannot strike back"),
    (Skill.Infiltrate, "steals stars from enemy cities and starts a revolt"),
    (Skill.Hide, "enemies see it only from nearby"),
    (Skill.Detect, "sees hidden units"),
    (Skill.Stiff, "stays in place after killing an enemy"),
    (Skill.Water, "sails"),
    (Skill.Carry, "can land on the shore"),
    (Skill.Fly, "flies over everything"),
    (Skill.Amphibious, "moves on land and in water"),
    (Skill.AutoFreeze, "freezes what is around it after moving"),
    (Skill.Freeze, "freezes the enemies it attacks"),
    (Skill.Skate, "moves twice as fast on ice"),
    (Skill.Poison, "poisons the enemies it attacks"),
    (Skill.Explode, "can blow up, hurting and poisoning the enemies around"),
    (Skill.Eat, "grows longer when it kills an enemy"),
    (Skill.Creep, "nothing on the ground slows it down"),
  ];

  private PanelContainer _selection = null!;
  private Medallion _subjectHead = null!;
  private Label _subjectTitle = null!;
  private HBoxContainer _subjectTags = null!;
  private Label _subjectNote = null!;
  private HBoxContainer _subjectStats = null!;
  private Button _factsToggle = null!;
  private VBoxContainer _facts = null!;
  private HBoxContainer _cards = null!;
  private PanelContainer _hoverTag = null!;
  private Label _hoverTitle = null!;
  private Label _hoverNote = null!;

  private List<(string Name, string Meaning)> _lastFacts = [];
  private bool _hasActionsFingerprint;
  private int _lastActionsHash;
  private Vector2I _lastActionsPos;
  private int _lastActionsBuildCount;
  private int _lastActionsTrainCount;
  private int _lastActionsTileActionCount;
  private Vector2I? _hoverTile;
  private ulong _hoverSince;

  private void BuildSelection() {
    _subjectHead = new Medallion(PORTRAIT, UiTheme.PaperShade);
    _subjectTitle = Ui.Text("", "Title");
    _subjectTags = Ui.Row(6);
    _factsToggle = Ui.IconButton("info", () => _facts.Visible = !_facts.Visible, "Show or hide the details");
    _subjectNote = Ui.Text("", "Caption");
    _subjectStats = Ui.Row(14);
    var words = Ui.Column(0, Ui.Row(8, _subjectTitle, _subjectTags, _factsToggle), _subjectNote, _subjectStats);
    words.Alignment = BoxContainer.AlignmentMode.Center;

    _facts = Ui.Column(5);
    _facts.CustomMinimumSize = new Vector2(FACTS_WIDTH, 0f);
    _facts.Visible = false;
    var portrait = Ui.Overhang(_subjectHead, new Vector2(PORTRAIT - 18f, 66f), new Vector2(-20f, -48f));
    _selection = Ui.Panel("", Ui.Column(12, Ui.Row(12, portrait, words), _facts));
    _selection.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
    _selection.Visible = false;
    _cards = Ui.Row(9);
    _cards.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;
    Pin(Ui.Row(22, _selection, _cards), Control.LayoutPreset.BottomLeft);
  }

  // Selected tile ------------------------------------------------------------------------------------------------

  private void ShowSelection(ClientGameState state, Vector2I? selected) {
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
    if (!explored) {
      _subjectTitle.Text = "Unexplored Territory";
      _subjectNote.Text = "Bring a unit closer to turn it over";
      (_subjectHead.Disc, _subjectHead.Portrait) = (UiTheme.PaperShade, Portraits.Unexplored());
    }
    else if (state.Troops[pos] is var troop && troop.IsValid()) {
      ShowUnit(state, pos, troop);
    }
    else if (state.GetCityAt(pos) is { Owner: > 0 } city) {
      ShowCity(state, pos, city);
    }
    else {
      var tile = state.Grid[pos];
      _subjectTitle.Text = TileName(state, pos);
      _subjectNote.Text = tile.Kind == TileKind.Village ? "Bring a unit here to found a city" : TileNote(state, pos);
      (_subjectHead.Disc, _subjectHead.Portrait) = (tile.Owner > 0 ? TechCatalog.PlayerColor((uint)tile.Owner) : UiTheme.PaperShade, Portraits.Tile(state, pos));
    }

    ShowFacts(explored ? Facts(state, pos) : []);
    if (explored && !state.IsSpectator) RebuildCardsIfChanged(state, pos);
    else ClearCards();

    _subjectNote.Visible = _subjectNote.Text.Length > 0;
    _subjectStats.Visible = _subjectStats.GetChildCount() > 0;
  }

  private void ShowUnit(ClientGameState state, Vector2I pos, TroopData troop) {
    var stats = state.Troops[troop.Type];
    var owner = state.GetPlayer(troop.Player);
    var color = TechCatalog.PlayerColor(troop.Player);
    var maxHp = state.MaxHpOf(troop);
    (_subjectHead.Disc, _subjectHead.Portrait) = (color, PortraitStudio.Unit(troop.Type, (TribeType)(owner?.Tribe ?? (uint)TribeType.Imperius), color));
    _subjectTitle.Text = TechCatalog.TroopDisplayName(troop.Type);
    if (troop.Player != state.MyPlayerId) {
      _subjectNote.Text = PlayerDisplayName(owner);
      _subjectNote.Paint(UiTheme.OnPaper(color));
    }

    if (troop.Veteran) _subjectTags.AddChild(Ui.Token("star", 26f));
    var status = state.GetTroopStatus(pos);
    if (status.HasFlag(TroopStatusFlags.Frozen)) _subjectTags.AddChild(Ui.Pill("❄ Frozen", _iceTone));
    if (status.HasFlag(TroopStatusFlags.Poisoned)) _subjectTags.AddChild(Ui.Pill("☣ Poisoned", _poisonTone));
    if (status.HasFlag(TroopStatusFlags.Boosted)) _subjectTags.AddChild(Ui.Pill("⚡ Boosted", _boostTone));

    var health = Ui.Counter("heart", $"{troop.Hp}/{maxHp}", "Health");
    if (troop.Hp < maxHp) ((Label)health.GetChild(1)).Paint(UiTheme.Danger);
    _subjectStats.AddChild(health);
    _subjectStats.AddChild(Ui.Counter("sword", $"{stats.Attack}", "Attack"));
    _subjectStats.AddChild(Ui.Counter("shield", $"{stats.Defense}", "Defense", color));
    _subjectStats.AddChild(Ui.Counter("boot", $"{stats.Movement}", "Tiles per turn"));
    if (stats.Range > 1) _subjectStats.AddChild(Ui.Counter("bow", $"{stats.Range}", "Reach"));
  }

  internal static Color HealthColor(float ratio) => ratio > 0.55f ? UiTheme.Success : ratio > 0.28f ? UiTheme.Brass : UiTheme.Danger;

  private void ShowCity(ClientGameState state, Vector2I pos, CityData city) {
    var tile = state.Grid[pos];
    var color = TechCatalog.PlayerColor((uint)city.Owner);
    (_subjectHead.Disc, _subjectHead.Portrait) = (color, Portraits.Tile(state, pos));
    _subjectTitle.Text = CityNames.NameFor(tile.Biome, (uint)tile.City, pos);
    if (city.Capital) _subjectTags.AddChild(Ui.Token("crown", 30f));
    _subjectStats.AddChild(Ui.Text($"Level {city.Level}", "Number"));
    if (city.Owner == (int)state.MyPlayerId) _subjectStats.AddChild(Growth(city, color));
    else _subjectStats.AddChild(Ui.Text(PlayerDisplayName(state.GetPlayer((uint)city.Owner)), "Strong", UiTheme.OnPaper(color)));
  }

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
    (row.MouseFilter, row.TooltipText) = (Control.MouseFilterEnum.Pass, $"{city.Population} of {needed} people to reach level {city.Level + 1}");
    return row;
  }

  private static string TileName(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return "Village";
    return BuildingName(tile, state) ?? (tile.Ruin ? "Ancient Ruin" : ResourceName(tile) ?? TileKindName(tile.Kind));
  }

  /// <summary>What the name of the tile leaves out: its ground, whatever covers it, the road.</summary>
  private static string TileNote(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    var kind = TileKindName(tile.Kind);
    var parts = new List<string>(3);
    if (TileName(state, pos) != kind) parts.Add(kind);
    if (OverlayName(state.GetOverlay(pos)) is { Length: > 0 } overlay) parts.Add(overlay);
    if (tile.Roads) parts.Add("Road");
    return string.Join(", ", parts);
  }

  // Details, only for those who ask --------------------------------------------------------------------------------

  private List<(string Name, string Meaning)> Facts(ClientGameState state, Vector2I pos) {
    var facts = new List<(string, string)>();
    var tile = state.Grid[pos];
    var troop = state.Troops[pos];

    if (troop.IsValid()) {
      var status = state.GetTroopStatus(pos);
      if (status.HasFlag(TroopStatusFlags.Frozen)) facts.Add(("❄ Frozen", "cannot move or attack this turn"));
      if (status.HasFlag(TroopStatusFlags.Poisoned)) facts.Add(("☣ Poisoned", "defends worse until it is healed"));
      if (status.HasFlag(TroopStatusFlags.Boosted)) facts.Add(("⚡ Boosted", "+1 movement and +0.5 attack"));
      if (troop.Veteran) facts.Add(("Veteran", "+5 health"));
      var stats = state.Troops[troop.Type];
      foreach (var (skill, meaning) in _skillMeanings) {
        if (stats.Skills.HasSkill(skill)) facts.Add((SkillName(skill), meaning));
      }
      switch (ComputeDefenseBadgeCode(state, pos, tile, troop, stats)) {
        case 1: facts.Add(("In the forest", "defense ×1.5")); break;
        case 2: facts.Add(("On a mountain", "defense ×1.5")); break;
        case 3: facts.Add(("At sea", "defense ×1.5")); break;
        case 4: facts.Add(("In your city", "defense ×1.5")); break;
        case 5: facts.Add(("Behind city walls", "defense ×4")); break;
      }
    }

    if (state.GetCityAt(pos) is { Owner: > 0 } city) {
      if (troop.IsValid()) facts.Add((CityNames.NameFor(tile.Biome, (uint)tile.City, pos), $"level {city.Level}, population {city.Population}/{city.MaxPopulation}"));
      facts.Add(("Stars", $"+{city.Stars} every turn"));
      facts.Add(("Units", $"{city.Troops} of {city.Level + 1}"));
      if (city.Capital) facts.Add(("Capital", "the city to protect"));
      else if (city.Connected) facts.Add(("Connected", "a road or a port links it to the capital"));
      if (city.Wall) facts.Add(("City wall", "units inside defend much better"));
    }
    if (tile.Ruin) facts.Add(("Ancient Ruin", "bring a unit here to explore it"));
    switch (state.GetOverlay(pos)) {
      case TileOverlay.Ice: facts.Add(("Ice", "can be crossed on foot")); break;
      case TileOverlay.Algae: facts.Add(("Algae", "a bridge over the water")); break;
      case TileOverlay.Flooded: facts.Add(("Flooded", "Aquarion units move faster here")); break;
      case TileOverlay.Spores: facts.Add(("Spores", "Cymanti can grow fungi here")); break;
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

  private static ulong ComputeDefenseBadgeCode(
    ClientGameState state,
    Vector2I pos,
    Tile tile,
    TroopData troop,
    Troop stats) {
    if (stats.Skills.HasSkill(Skill.Fortify)) {
      if (state.GetCityAt(pos) is { } city && city.Owner == (int)troop.Player)
        return city.Wall ? 5UL : 4UL;
    }

    if (tile.Kind == TileKind.Forest && state.HasEffectiveTech(troop.Player, "archery")) return 1UL;
    if (tile.Kind == TileKind.Mountain && state.HasEffectiveTech(troop.Player, TechIds.CLIMBING)) return 2UL;
    if (tile.Kind is TileKind.Water or TileKind.Ocean && state.HasEffectiveTech(troop.Player, "aquatism")) return 3UL;
    return 0UL;
  }

  // What can be done there --------------------------------------------------------------------------------------------

  private void ClearCards() {
    if (!_hasActionsFingerprint && _cards.GetChildCount() == 0) return;
    _hasActionsFingerprint = false;
    Ui.Clear(_cards);
    _cards.Visible = false;
  }

  private void RebuildCardsIfChanged(ClientGameState state, Vector2I pos) {
    var canCapture = state.CanCaptureAt(pos);
    var buildOptions = state.GetBuildOptions(pos);
    var trainOptions = state.GetTrainOptions(pos);
    var tileActions = state.GetTileActionOptions(pos);
    var myPlayer = state.MyPlayer;
    var myStars = myPlayer?.Stars ?? 0;
    var city = state.GetCityAt(pos);
    var hasPendingReward = state.IsMyTurn &&
      city is { } pc &&
      pc.Owner == (int)state.MyPlayerId &&
      pc.PendingRewardLevel >= 2;

    var hc = new HashCode();
    hc.Add(pos.X);
    hc.Add(pos.Y);
    hc.Add(state.IsMyTurn);
    hc.Add(myStars);
    hc.Add(canCapture);
    hc.Add(hasPendingReward);
    hc.Add(buildOptions.Count);
    hc.Add(trainOptions.Count);
    hc.Add(tileActions.Count);
    if (city is { } c) {
      hc.Add(c.Owner);
      hc.Add(c.Level);
      hc.Add(c.Troops);
      hc.Add(c.Wall);
      hc.Add(c.Population);
      hc.Add(c.PendingRewardLevel);
    } else {
      hc.Add(-1);
    }
    if (myPlayer != null) {
      foreach (var tech in myPlayer.ResearchedTechs)
        hc.Add(tech, StringComparer.Ordinal);
    }
    for (var i = 0; i < buildOptions.Count; i++) {
      var b = buildOptions[i];
      hc.Add(b.Type);
      hc.Add(b.Available);
      hc.Add(b.PopulationGain);
      hc.Add(b.DisabledReason);
    }
    for (var i = 0; i < trainOptions.Count; i++) {
      var t = trainOptions[i];
      hc.Add(t.Type);
      hc.Add(t.Available);
      hc.Add(t.DisabledReason);
    }
    for (var i = 0; i < tileActions.Count; i++) {
      var a = tileActions[i];
      hc.Add(a.Action);
      hc.Add(a.Available);
      hc.Add(a.Cost);
      hc.Add(a.DisabledReason);
    }
    var hash = hc.ToHashCode();

    if (_hasActionsFingerprint &&
        hash == _lastActionsHash &&
        pos == _lastActionsPos &&
        buildOptions.Count == _lastActionsBuildCount &&
        trainOptions.Count == _lastActionsTrainCount &&
        tileActions.Count == _lastActionsTileActionCount)
      return;

    _hasActionsFingerprint = true;
    _lastActionsHash = hash;
    _lastActionsPos = pos;
    _lastActionsBuildCount = buildOptions.Count;
    _lastActionsTrainCount = trainOptions.Count;
    _lastActionsTileActionCount = tileActions.Count;
    Ui.Clear(_cards);

    // Only what can be done: what needs another technology is not shown, what needs more stars comes last.
    var biome = state.Grid[pos].Biome;
    var tribe = (TribeType)(myPlayer?.Tribe ?? (uint)biome);
    var color = TechCatalog.PlayerColor(state.MyPlayerId);
    var builds = buildOptions.Where(o => o.Available || OnlyStarsMissing(o.DisabledReason)).OrderByDescending(o => o.Available).ToList();
    var trains = trainOptions.Where(o => o.Available || OnlyStarsMissing(o.DisabledReason)).OrderByDescending(o => o.Available).ToList();
    var actions = tileActions.Where(o => o.Available || OnlyStarsMissing(o.DisabledReason)).ToList();
    var count = builds.Count + trains.Count + actions.Count + (hasPendingReward ? 1 : 0) + (canCapture ? 1 : 0);

    // Cards get narrower when there are many: all of them always fit beside the sheet.
    var room = GetViewportWidth() - 330f - TURN_TOKEN - (MARGIN * 4f) - 22f;
    var width = Mathf.Clamp((room / Math.Max(1, count)) - 9f, ActionCard.MIN_WIDTH, ActionCard.MAX_WIDTH);
    var people = color.Lerp(UiTheme.Paper, 0.62f);
    var prize = Color.FromHtml("#FFF6DC");
    var land = TechCatalog.BiomeGroundColor(biome).Lerp(UiTheme.Paper, 0.45f);

    if (hasPendingReward && city is { } pendingCity) {
      var rewardLevel = pendingCity.PendingRewardLevel;
      var cityName = CityNames.NameFor(biome, (uint)state.Grid[pos].City, pos);
      _cards.AddChild(new ActionCard("Choose reward", PortraitStudio.Token("trophy"), width, prize, () => ShowCityRewardModal(pos, cityName, rewardLevel), special: true));
    }
    if (canCapture) {
      _cards.AddChild(new ActionCard(city is { Owner: 0 } ? "Capture Village" : "Capture City", Portraits.Tile(state, pos), width, prize, () => OnCapturePressed?.Invoke(pos), special: true));
    }
    foreach (var opt in builds) {
      var type = opt.Type;
      var tooltip = opt.DisabledReason ?? (type is BuildingType.Market or BuildingType.Sanctuary ? "+1★ every turn" : "");
      _cards.AddChild(new ActionCard(opt.Name, Portraits.Building(type, biome, color), width, land, opt.Available ? () => OnBuildPressed?.Invoke(pos, type) : null, tooltip)
        .Costs((uint)opt.Cost).Gives((uint)opt.PopulationGain, color));
    }
    foreach (var opt in trains) {
      var (type, stats) = (opt.Type, opt.Stats);
      var tooltip = $"Health {stats.MaxHp}, attack {stats.Attack}, defense {stats.Defense}, movement {stats.Movement}, reach {stats.Range}";
      if (opt.DisabledReason != null) tooltip += "\n" + opt.DisabledReason;
      _cards.AddChild(new ActionCard(opt.Name, PortraitStudio.Unit(type, tribe, color), width, people, opt.Available ? () => OnTrainPressed?.Invoke(pos, type) : null, tooltip).Costs((uint)stats.Cost));
    }
    foreach (var opt in actions) {
      var kind = opt.Action;
      _cards.AddChild(new ActionCard(opt.Name, ActionPicture(kind), width, UiTheme.PaperShade, opt.Available ? () => OnTileActionPressed?.Invoke(pos, kind) : null, opt.Description).Costs((uint)opt.Cost));
    }
    _cards.Visible = count > 0;

    // A city that cannot train says why.
    if (!state.IsMyTurn || trainOptions.Count == 0 || trains.Count > 0) return;
    _subjectNote.Text = trainOptions[0].DisabledReason switch {
      "City is full" => "No room for more units",
      "City tile occupied" => "Move this unit to train another",
      _ => _subjectNote.Text,
    };
  }

  private float GetViewportWidth() => IsInsideTree() ? GetViewport().GetVisibleRect().Size.X : 1280f;

  private static bool OnlyStarsMissing(string? reason) => reason != null && reason.StartsWith("Need ", StringComparison.Ordinal);

  private static Texture2D ActionPicture(TileActionKind kind) => PortraitStudio.Token(kind switch {
    TileActionKind.Disband => "flag",
    TileActionKind.GrowForest => "sapling",
    TileActionKind.BurnForest => "torch",
    TileActionKind.DestroyBuilding => "hammer",
    TileActionKind.BreakIce => "ice",
    TileActionKind.Explode => "bomb",
    _ => "book",
  });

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

  private static (string Title, string Note) DescribeHover(
    ClientGameState state, Vector2I? selectedTile, Vector2I at, AttackTargetInfo? hoveredAttack, HashSet<Vector2I>? reachableTiles) {
    var tile = state.Grid[at];
    var troop = state.Troops[at];
    var title = TileName(state, at);
    var note = "";
    if (troop.IsValid()) {
      title = TechCatalog.TroopDisplayName(troop.Type);
      note = troop.Player == state.MyPlayerId ? "" : $"{PlayerDisplayName(state.GetPlayer(troop.Player))}, ";
      note += $"health {troop.Hp}/{state.MaxHpOf(troop)}";
    }
    else if (state.GetCityAt(at) is { Owner: > 0 } city) {
      title = CityNames.NameFor(tile.Biome, (uint)tile.City, at);
      note = city.Owner == (int)state.MyPlayerId ? $"Level {city.Level}" : $"{PlayerDisplayName(state.GetPlayer((uint)city.Owner))}, level {city.Level}";
    }

    // What a click would do comes before what is there.
    if (selectedTile is { } sel && state.GetInfiltratePreview(sel, at) is { } infiltrate)
      return (title, $"Infiltrate — steal {infiltrate.StealStars} stars, {infiltrate.RebelCount} {infiltrate.RebelKind} revolt");
    if (TryGetConvertPreview(state, selectedTile, at)) return (title, "Click to bring it to your side");
    if (hoveredAttack != null) return ("", "");
    if (TryGetNavalTransitionHint(state, selectedTile, at, reachableTiles) is { } naval) return (title, naval);
    return tile.Ruin ? ("Ancient Ruin", "Bring a unit here to explore it") : (title, note);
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

  private static bool CanConvertFrom(ClientGameState state, TroopData troop, Troop stats) =>
    state.IsMyTurn &&
    troop.IsValid() &&
    troop.Player == state.MyPlayerId &&
    !troop.Attacked &&
    stats.Skills.HasSkill(Skill.Convert) &&
    (!troop.Moved || stats.Skills.HasSkill(Skill.Dash));

  private static bool TryGetConvertPreview(ClientGameState state, Vector2I? selectedTile, Vector2I? hoveredTile) {
    if (selectedTile is not { } sel || hoveredTile is not { } hov) return false;
    if (!state.IsInside(sel) || !state.IsInside(hov) || sel == hov) return false;
    if (!state.IsTileExplored(sel) || !state.IsTileExplored(hov)) return false;
    var selTroop = state.Troops[sel];
    if (!selTroop.IsValid()) return false;
    var stats = state.Troops[selTroop.Type];
    if (!CanConvertFrom(state, selTroop, stats)) return false;
    var defender = state.Troops[hov];
    if (!defender.IsValid() || defender.Player == selTroop.Player ||
        state.AreAllies(selTroop.Player, defender.Player) ||
        state.IsAttackLocked(selTroop.Player, defender.Player))
      return false;
    var distance = Math.Max(Math.Abs(sel.X - hov.X), Math.Abs(sel.Y - hov.Y));
    return distance <= (int)stats.Range;
  }

  private static string? TryGetNavalTransitionHint(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    HashSet<Vector2I>? reachableTiles) {
    if (reachableTiles == null || selectedTile is not { } sel || hoveredTile is not { } hov) return null;
    if (!state.IsInside(sel) || !state.IsInside(hov) || !reachableTiles.Contains(hov)) return null;
    if (!state.IsTileExplored(sel) || !state.IsTileExplored(hov)) return null;
    var selTroop = state.Troops[sel];
    if (!selTroop.IsValid() || selTroop.Player != state.MyPlayerId) return null;
    var stats = state.Troops[selTroop.Type];
    var hoveredData = state.Grid[hov];

    if (!stats.Skills.HasSkill(Skill.Water) && !stats.Skills.HasSkill(Skill.Fly) &&
        TroopMovement.IsFriendlyPort(hoveredData, state.MyPlayerId))
      return "Click to go aboard";

    if (stats.Skills.HasSkill(Skill.Water) && stats.Skills.HasSkill(Skill.Carry) &&
        TroopMovement.IsGround(hoveredData))
      return "Click to land";

    return null;
  }

  // Names ----------------------------------------------------------------------------------------------------------------

  private static string TileKindName(TileKind kind) => kind switch {
    TileKind.Field => "Field",
    TileKind.Mountain => "Mountain",
    TileKind.Forest => "Forest",
    TileKind.Water => "Water",
    TileKind.Ocean => "Ocean",
    TileKind.Village => "Village",
    _ => "Unknown",
  };

  private static string SkillName(Skill skill) => skill switch {
    Skill.Amphibious => "Amphibious",
    Skill.Carry => "Carry",
    Skill.Convert => "Convert",
    Skill.Dash => "Dash",
    Skill.Escape => "Escape",
    Skill.Floating => "Floating",
    Skill.Fly => "Fly",
    Skill.Fortify => "Fortify",
    Skill.Grow => "Grow",
    Skill.Heal => "Heal",
    Skill.Hide => "Hide",
    Skill.Independent => "Independent",
    Skill.Infiltrate => "Infiltrate",
    Skill.Navigate => "Navigate",
    Skill.Persist => "Persist",
    Skill.Static => "Static",
    Skill.Scout => "Scout",
    Skill.Sneak => "Sneak",
    Skill.Splash => "Splash",
    Skill.Stiff => "Stiff",
    Skill.Stomp => "Stomp",
    Skill.Surprise => "Surprise",
    Skill.Water => "Water",
    Skill.Detect => "Detect",
    Skill.Creep => "Creep",
    Skill.AutoFreeze => "Auto-Freeze",
    Skill.Freeze => "Freeze",
    Skill.Skate => "Skate",
    Skill.Boost => "Boost",
    Skill.Poison => "Poison",
    Skill.Explode => "Explode",
    Skill.Eat => "Eat",
    _ => "Unknown",
  };

  private static string OverlayName(TileOverlay overlay) => overlay switch {
    TileOverlay.Ice => "Ice",
    TileOverlay.Algae => "Algae",
    TileOverlay.Flooded => "Flooded",
    TileOverlay.Spores => "Spores",
    _ => "",
  };

  private static string? ResourceName(Tile tile) => tile.Kind switch {
    TileKind.Field => tile.GetTileModifier<FieldTileModifier>() switch {
      FieldTileModifier.Crop => "Crop",
      FieldTileModifier.Fruit => "Fruit",
      _ => null,
    },
    TileKind.Mountain => tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore ? "Ore" : null,
    TileKind.Forest => tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal ? "Animal" : null,
    TileKind.Water => tile.GetTileModifier<WaterTileModifier>() switch {
      WaterTileModifier.Fish => "Fish",
      WaterTileModifier.Star => "Starfish",
      _ => null,
    },
    TileKind.Ocean => tile.GetTileModifier<OceanTileModifier>() switch {
      OceanTileModifier.Fish => "Fish",
      OceanTileModifier.Star => "Starfish",
      _ => null,
    },
    _ => null,
  };

  private static string? BuildingName(Tile tile, ClientGameState state) {
    if (tile.Building == 0) return null;
    var ownerTribe = tile.Owner > 0 && state.GetPlayer((uint)tile.Owner) is { } owner
      ? (TribeType)owner.Tribe
      : (TribeType?)null;
    return tile.Kind switch {
      TileKind.Field => tile.GetTileBuilding<FieldTileBuilding>() switch {
        FieldTileBuilding.Sawmill => "Sawmill",
        FieldTileBuilding.Windmill => "Windmill",
        FieldTileBuilding.Market => "Market",
        FieldTileBuilding.Temple => "Temple",
        FieldTileBuilding.Forge => "Forge",
        FieldTileBuilding.Altar => ownerTribe == TribeType.Polaris ? "Ice Bank" : "Altar",
        FieldTileBuilding.Farm => ownerTribe == TribeType.Cymanti ? "Fungi" : "Farm",
        _ => null,
      },
      TileKind.Forest => tile.GetTileBuilding<ForestTileBuilding>() switch {
        ForestTileBuilding.LumberHut => "Lumber Hut",
        ForestTileBuilding.Temple => "Forest Temple",
        ForestTileBuilding.Sanctuary => "Sanctuary",
        _ => null,
      },
      TileKind.Mountain => tile.GetTileBuilding<MountainTileBuilding>() switch {
        MountainTileBuilding.Mine => "Mine",
        MountainTileBuilding.Temple => "Mountain Temple",
        _ => null,
      },
      TileKind.Water => tile.GetTileBuilding<WaterTileBuilding>() switch {
        WaterTileBuilding.Port => "Port",
        WaterTileBuilding.Temple => "Water Temple",
        WaterTileBuilding.Outpost => "Outpost",
        WaterTileBuilding.Algae => "Algae",
        _ => tile.Building == (int)FieldTileBuilding.Altar ? "Ice Bank" : null,
      },
      TileKind.Ocean => tile.GetTileBuilding<OceanTileBuilding>() switch {
        OceanTileBuilding.Temple => "Water Temple",
        OceanTileBuilding.Outpost => "Outpost",
        OceanTileBuilding.Algae => "Algae",
        _ => tile.Building == (int)FieldTileBuilding.Altar ? "Ice Bank" : null,
      },
      _ => null,
    };
  }
}
