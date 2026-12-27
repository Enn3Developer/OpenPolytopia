namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;
using static Nodes;

/// <summary>What there is around the board while somebody plays: what it says about a tile, and what it asks for when it's touched.</summary>
public class HudTest(Node testScene) : TestClass(testScene) {
  private static readonly Vector2I _home = new(3, 3);

  private void WithHud(Action<GameHud> test) {
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try { test(hud); }
    finally { hud.QueueFree(); }
  }

  private static Button Named(Node root, string words) => All<Button>(root).Single(button => button.Text == words);
  /// <summary>Everything that is written somewhere, also what only shows when a finger comes by.</summary>
  private static List<string> Words(Node root) => [.. All<Label>(root).Select(label => label.Text)];

  // The turn -------------------------------------------------------------------------------------------------------------------

  /// <summary>One click too many, and a whole army stands around for a turn.</summary>
  [Test]
  public void TestTheTokenAsksWhileSomebodyCanStillMove() => WithHud(hud => {
    HandLaid Army(bool isSpent) => new HandLaid().Seat(TribeType.Imperius).Seat(TribeType.Bardur).City(_home, owner: 1, isCapital: true)
      .Unit(new(2, 4), TroopType.Rider, isSpent: isSpent).Unit(new(4, 4), TroopType.Warrior, isSpent: isSpent).Unit(new(6, 4), TroopType.Warrior, isSpent: isSpent);
    var (ended, next) = (0, 0);
    hud.OnEndTurnPressed += _ => ended++;
    hud.OnNextUnitPressed += () => next++;
    hud.RefreshState(Army(isSpent: false).For(1), null);
    var token = Named(hud, "End Turn");
    Press(Named(hud, "Next Unit (3)"));
    next.ShouldBe(1);

    Press(token);
    (ended, token.Text).ShouldBe((0, "Confirm End?"));
    Press(token);
    ended.ShouldBe(1);

    hud.RefreshState(Army(isSpent: true).For(1), null);
    Press(token);
    ended.ShouldBe(2, "There is nothing to ask about");
  });

  [Test]
  public void TestTheBannerSaysWhoseTurnItIs() => WithHud(hud => {
    hud.ShowTurnBanner("YOUR TURN", "Turn 3 • Alice", Colors.Green);
    Words(hud).ShouldContain("YOUR TURN");
  });

  [Test]
  public void TestWhoeverWatchesHasNoToken() => WithHud(hud => {
    hud.RefreshState(new HandLaid().Seat(TribeType.Imperius).Seat(TribeType.Bardur).City(_home, owner: 1, isCapital: true).ForSpectator(), null);
    Words(hud).ShouldContain(text => text.Contains("SPECTATING", StringComparison.Ordinal));
    Named(hud, "End Turn").Visible.ShouldBeFalse();
  });

  // A tile ---------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestACardSaysWhatAUnitCanDo() => WithHud(hud => {
    (TroopType Type, string[] Skills)[] units = [
      (TroopType.Rider, ["Dash", "Escape", "Fortify"]), (TroopType.Knight, ["Persist"]), (TroopType.MindBender, ["Convert", "Heal"]),
      (TroopType.Gaami, ["Auto-Freeze"]), (TroopType.Mooni, ["Auto-Freeze", "Skate"]), (TroopType.IceArcher, ["Freeze"]), (TroopType.Shaman, ["Boost"]),
      (TroopType.Doomux, ["Explode", "Creep"]), (TroopType.Centipede, ["Eat", "Creep"]),
    ];
    foreach (var (type, skills) in units) {
      var at = new Vector2I(6, 6);
      hud.RefreshState(new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true).Unit(at, type).For(1), at);
      var words = Words(hud);
      foreach (var skill in skills) words.ShouldContain(skill, $"{type}");
    }
    var troops = GameData.Current.Troops;
    foreach (var type in Enum.GetValues<TroopType>().Where(troops.Contains))
      UnitWords.SkillsOf(troops[type]).Count().ShouldBe(troops[type].Skills.Length, $"{type} has a skill without a name");
  });

  /// <summary>Whoever clicks on the land below a unit wants to know about the land.</summary>
  [Test]
  public void TestTheGroundIsNotTheUnit() => WithHud(hud => {
    (TroopType Type, TileOverlay Cover, string Name)[] tiles = [
      (TroopType.Gaami, TileOverlay.Ice, "Ice"), (TroopType.Shaman, TileOverlay.Flooded, "Flooded"), (TroopType.Doomux, TileOverlay.Spores, "Spores"),
      (TroopType.Mooni, TileOverlay.Algae, "Algae"),
    ];
    var at = new Vector2I(6, 6);
    const TroopStatusFlags all = TroopStatusFlags.Frozen | TroopStatusFlags.Poisoned | TroopStatusFlags.Boosted;
    foreach (var (type, cover, name) in tiles) {
      var state = new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true).Land(at, TileKind.Field, city: 1, cover: cover).Unit(at, type, status: all).For(1);
      hud.RefreshState(state, at, at);
      var words = Words(hud);
      foreach (var trouble in (string[])["❄ Frozen", "☣ Poisoned", "⚡ Boosted"]) words.ShouldContain(trouble, $"{type}");
      hud.RefreshState(state, at, at, ground: true);
      words = Words(hud);
      words.ShouldContain(name);
      words.ShouldNotContain("❄ Frozen");
    }
  });

  [Test]
  public void TestAFingerLearnsWhatIsThere() => WithHud(hud => {
    Vector2I wood = new(2, 3), sea = new(4, 3), corner = new(10, 10);
    var state = new HandLaid(TribeType.Elyrion).Seat(TribeType.Elyrion).City(_home, owner: 1, isCapital: true)
      .Land(wood, TileKind.Forest, city: 1, building: (int)ForestTileBuilding.Sanctuary).Land(sea, TileKind.Ocean, city: 1, building: (int)OceanTileBuilding.Temple)
      .Knows(_home, 2).For(1);
    hud.RefreshState(state, null);
    foreach (var (at, name) in ((Vector2I, string)[])[(wood, "Sanctuary"), (sea, "Water Temple")]) {
      hud.RefreshHover(state, null, at, null);
      Words(hud).ShouldContain(text => text.Contains(name, StringComparison.Ordinal), $"{at}");
    }
    hud.RefreshHover(state, null, null, null);
    hud.RefreshState(state, corner, corner);
    Words(hud).ShouldContain(text => text.Contains("Unexplored Territory", StringComparison.Ordinal));
  });

  [Test]
  public void TestACloakReadsWhatItWouldBringHome() => WithHud(hud => {
    Vector2I cloak = new(5, 4), city = new(6, 4);
    var state = new HandLaid().Seat(TribeType.Imperius).Seat(TribeType.Vengir).City(_home, owner: 1, isCapital: true).City(city, owner: 2, level: 3, isCapital: true)
      .Unit(cloak, TroopType.Cloak).Unit(city, TroopType.Swordsman, player: 2).For(1);
    var loot = state.GetInfiltratePreview(cloak, city).ShouldNotBeNull();
    hud.RefreshState(state, cloak, city, state.GetAttackableTargets(cloak).Single());
    Words(hud).ShouldContain($"{loot.StealStars}✪, {loot.RebelCount} Daggers");
  });

  // Windows --------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestACityChoosesBetweenTwoGifts() => WithHud(hud => {
    var chosen = new List<(Vector2I, uint)>();
    hud.OnCityRewardChosen += (city, choice) => chosen.Add((city, choice));
    foreach (var (level, first, second) in ((int, string, string)[])[(2, "Workshop", "Explorer"), (3, "City Wall", "Resources"), (4, "Border Growth", "New People"), (5, "Super Unit", "Park")]) {
      hud.ShowCityRewardModal(_home, "Thalia", level);
      hud.IsModalOpen.ShouldBeTrue();
      var cards = All<Button>(hud).Where(card => Words(card).Any(text => text == first || text == second)).ToList();
      cards.Count.ShouldBe(2, $"level {level}");
      Press(cards[1]);
      hud.IsModalOpen.ShouldBeFalse();
    }
    chosen.ShouldBe([(_home, 1u), (_home, 1u), (_home, 1u), (_home, 1u)]);
  });

  [Test]
  public void TestTheChatCountsWhatNobodyHasRead() => WithHud(hud => {
    hud.AddChatMessage("Bob", "Ready to play!", Colors.Coral);
    var tab = Named(hud, "Chat (1)");
    tab.ButtonPressed = true;
    tab.Text.ShouldBe("Chat");
    Words(hud).ShouldContain("Ready to play!");
    string? said = null;
    hud.OnChatSubmitted += text => said = text;
    var line = All<LineEdit>(hud).ShouldHaveSingleItem();
    line.Text = "GL HF!";
    line.EmitSignal(LineEdit.SignalName.TextSubmitted, line.Text);
    said.ShouldBe("GL HF!");
  });

  [Test]
  public void TestTheListOfPlayersKnowsFriendsAndBots() => WithHud(hud => {
    var state = new HandLaid()
      .Seat(TribeType.Elyrion, ["forest_magic", "strategy", "diplomacy"], alice => (alice.TeamId, alice.Embassies, alice.PeaceAllies) = (1, [3], [3]))
      .Seat(TribeType.Oumaji, change: bob => (bob.TeamId, bob.IsBot, bob.BotDifficulty) = (1, true, 2))
      .Seat(TribeType.Quetzali, ["strategy", "diplomacy"], clara => (clara.TeamId, clara.Embassies, clara.PeaceAllies) = (2, [1], [1]))
      .Seat(TribeType.Vengir, change: dario => dario.TeamId = 2)
      .City(new(2, 2), owner: 1, isCapital: true).City(new(2, 5), owner: 2, isCapital: true).City(new(5, 2), owner: 3, isCapital: true).City(new(6, 5), owner: 4, isCapital: true).For(1);
    (uint, DiplomacyAction)? asked = null;
    hud.OnDiplomacyActionPressed += (who, what) => asked = (who, what);
    hud.RefreshState(state, null);
    Named(hud, "Players").ButtonPressed = true;
    var words = Words(hud);
    (words.Contains("T1"), words.Contains("T2")).ShouldBe((true, true));
    All<TextureRect>(hud).ShouldContain(picture => picture.Texture == PortraitStudio.Token("robot"), "Bob is a bot");
    All<Button>(hud).Select(button => button.Text).ShouldContain("Break Peace");
    All<Button>(hud).Select(button => button.Text).ShouldContain("Offer Peace");
    // Clara has one already, and Bob is on her side.
    Press(Named(hud, "Embassy (6✪)"));
    asked.ShouldBe((4u, DiplomacyAction.EstablishEmbassy));
  });

  /// <summary>Next to a team, a robot and a score there wasn't much left of most names.</summary>
  [Test]
  public async Task TestThereIsRoomForEveryName() {
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      foreach (var names in BotCast.Names.Chunk(3)) {
        var match = new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true);
        foreach (var name in names) match.Seat(TribeType.Bardur, change: bot => (bot.Name, bot.IsBot, bot.BotDifficulty, bot.TeamId, bot.Score) = (name, true, 3, 2, 12_345));
        hud.RefreshState(match.For(1), null);
        Named(hud, "Players").ButtonPressed = true;
        for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var name in names) {
          var label = All<Label>(hud).First(label => label.Text == name && label.IsVisibleInTree());
          // In a long list there is a scroll bar as well.
          label.GetThemeFont("font").GetStringSize(name, fontSize: label.GetThemeFontSize("font_size")).X.ShouldBeLessThanOrEqualTo(label.Size.X - 8f, name);
        }
      }
    }
    finally { hud.QueueFree(); }
  }

  /// <summary>Whatever two players have agreed on, the list doesn't grow over the board.</summary>
  [Test]
  public async Task TestATreatyDoesNotMakeTheListWider() {
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      var widths = new Dictionary<string, float>();
      foreach (var (name, agree) in ((string, Action<GamePlayerData>)[])[
        ("Nothing", _ => { }), ("At peace", me => me.PeaceAllies = [2]), ("Peace offered", me => me.PendingPeaceFrom = [2]), ("Can't attack yet", me => me.AttackLockedTargets = [2])
      ]) {
        var state = new HandLaid().Seat(TribeType.Imperius, ["strategy", "diplomacy"], agree)
          .Seat(TribeType.Bardur, change: bot => (bot.Name, bot.IsBot, bot.BotDifficulty, bot.TeamId, bot.Score) = ("Patty O'Furniture", true, 3, 2, 12_345)).City(_home, owner: 1, isCapital: true).For(1);
        hud.RefreshState(state, null);
        Named(hud, "Players").ButtonPressed = true;
        for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (name != "Nothing") Texts(hud).ShouldContain(name);
        widths[name] = All<Scoreboard>(hud).Single().Size.X;
      }
      widths.Values.Distinct().ShouldHaveSingleItem();
    }
    finally { hud.QueueFree(); }
  }

  [Test]
  public void TestTheTreeIsTheOneOfTheTribe() => WithHud(hud => {
    var state = new HandLaid(TribeType.Elyrion).Seat(TribeType.Elyrion, ["forest_magic"]).City(_home, owner: 1, isCapital: true).For(1);
    hud.ToggleTechTree(state);
    hud.IsModalOpen.ShouldBeTrue();
    var words = Words(hud);
    words.ShouldContain(text => text.Contains("Forest Magic", StringComparison.Ordinal));
    words.ShouldNotContain(text => text.Contains("Hunting", StringComparison.OrdinalIgnoreCase));
    hud.ToggleTechTree(state);
    hud.IsModalOpen.ShouldBeFalse();

    var tree = new TechTreeOverlay();
    hud.AddChild(tree);
    var asked = new List<string>();
    tree.OnResearchRequested += asked.Add;
    tree.Open(state);
    var forestry = All<Button>(tree).Single(card => All<Label>(card).Any(label => label.Text.Contains("Forestry", StringComparison.Ordinal)));
    forestry.Disabled.ShouldBeFalse();
    Press(forestry);
    asked.ShouldBe([TechIds.FORESTRY]);
  });

  [Test]
  public void TestTheMapTakesOneThere() => WithHud(hud => {
    var state = new HandLaid().Seat(TribeType.Imperius).City(_home, owner: 1, isCapital: true).Knows(_home, 2).For(1);
    hud.RefreshState(state, null);
    hud.ToggleMinimap();
    var map = new MinimapOverlay();
    hud.AddChild(map);
    var places = new List<Vector2I>();
    map.OnTileSelected += places.Add;
    map.Refresh(state, _home);
    map._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new(100f, 100f) });
    state.IsInside(places.ShouldHaveSingleItem()).ShouldBeTrue();
  });
}
