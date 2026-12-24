namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;
// The first screen has the same name.
using Match = OpenPolytopia.Common.Gameplay.Game;

/// <summary>What the notes of the first match say, and when. The match is a real one, seen by one of its players.</summary>
public class FirstStepsTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11;
  private const uint ACCOUNT = 101;

  internal static readonly Vector2I Capital = new(3, 3), Village = new(5, 3), Fruit = new(2, 3);
  private static readonly Vector2I _enemy = new(8, 8);

  /// <summary>Two capitals on a field, with a village not far from the first one and some fruit next to it.</summary>
  internal static Match NewMatch(TribeType tribe = TribeType.Imperius, bool village = true, bool fruit = true) {
    var grid = new Grid(SIZE);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field) { Biome = tribe };
    var cities = new CityManager(grid);
    foreach (var (at, player) in ((Vector2I, int)[])[(Capital, 1), (_enemy, 2)]) {
      var id = cities.RegisterCity(at);
      grid.ModifyTile(at, (ref Tile tile) => (tile.Kind, tile.Modifier, tile.Owner) = (TileKind.Village, (int)VillageTileModifier.City, player));
      cities.ModifyCity(id, (ref CityData city) => (city.Capital, city.Owner, city.Level) = (true, player, 1));
      for (var y = -1; y <= 1; y++) {
        for (var x = -1; x <= 1; x++) {
          if (x != 0 || y != 0) grid.ModifyTile(at + new Vector2I(x, y), (ref Tile tile) => (tile.Owner, tile.City) = (player, (int)id));
        }
      }
    }
    if (village) {
      cities.RegisterCity(Village);
      grid.ModifyTile(Village, (ref Tile tile) => tile.Kind = TileKind.Village);
    }
    if (fruit) grid.ModifyTile(Fruit, (ref Tile tile) => tile.Modifier = (int)FieldTileModifier.Fruit);

    var (troops, tribes, buildings) = (new TroopManager(SIZE), new TribeManager(), new BuildingManager());
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings()!);
    var game = new Match(grid, cities, troops, tribes, buildings, TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!), [new Player(tribe, 1), new Player(TribeType.Bardur, 2)]);
    game.Start();
    return game;
  }

  /// <summary>What the first player knows of it.</summary>
  internal static ClientGameState Seen(Match game) {
    var state = new ClientGameState();
    state.LoadState(PacketOf(game), ACCOUNT);
    return state;
  }

  internal static GameStatePacket PacketOf(Match game) {
    var cells = SIZE * SIZE;
    var visible = game.GetVisibleTiles(1);
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 5, WorldSize = SIZE, Turn = game.Turn, CurrentPlayer = (uint)game.CurrentPlayer, Over = game.Over, Winner = (uint)game.Winner,
      Tiles = new ulong[cells], Troops = new uint[cells], TroopNotes = new uint[cells], TileOverlays = new byte[cells], TroopStatuses = new byte[cells], BuiltTurns = new uint[cells], FogMask = new byte[(cells + 7) / 8],
      Players = [.. game.Players.Select(player => new GamePlayerData {
        PlayerId = (uint)player.Id, AccountId = ACCOUNT + (uint)player.Id - 1, Name = $"Player {player.Id}", Tribe = (uint)player.Tribe, Stars = player.Stars, Alive = player.Alive, ResearchedTechs = [.. player.TechTree.ResearchedIds()],
      })],
    };
    foreach (var index in visible) {
      packet.FogMask[index >> 3] |= (byte)(1 << (int)(index & 7));
      (packet.Tiles[index], packet.Troops[index], packet.TroopNotes[index]) = (game.Grid[index].Raw, game.Troops[index].Raw, game.GetTroopNote(index).Raw);
    }
    return packet;
  }

  [Test]
  public void TestFirstTurnsGoThroughAllTheNotes() {
    var game = NewMatch();
    var steps = new FirstSteps();
    Hint? Look(Vector2I? selected = null, bool ground = false) => steps.Look(Seen(game), selected, ground);

    // First of all there is a unit to pick, and the village tells where to take it.
    var hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Move, Spot.Tile, Capital));
    hint.Words.ShouldContain("Warrior");
    hint = Look(Capital).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Move, Spot.Tile));
    hint.Words.ShouldContain("village");
    MatchExtensions.Distance(hint.Tile, Village).ShouldBe(1, "It has to go towards the village");
    Look(Capital, ground: true)!.Tile.ShouldBe(Capital, "Somebody who looks at the ground still has the unit to pick");

    game.MoveTroop(1, Capital, hint.Tile).ShouldBe(GameActionResult.Ok);
    var guest = hint.Tile;
    hint = Look(guest).ShouldNotBeNull();
    steps.Done.ShouldBe(Steps.Move);
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Harvest, Spot.Tile, Fruit));
    hint = Look(Fruit).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Harvest, Spot.Card));
    hint.Words.ShouldContain("2✪");

    // What is left isn't enough to learn anything, but it's enough for somebody else.
    game.Build(1, Fruit, BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    hint = Look(Fruit).ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Train, Spot.Tile, Capital));
    (Look(Capital)!.Step, Look(Capital)!.Spot).ShouldBe((Steps.Train, Spot.Card));
    game.TrainTroop(1, Capital, TroopType.Warrior).ShouldBe(GameActionResult.Ok);
    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.EndTurn, Spot.EndTurn));
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    Look().ShouldBeNull("While the others play there is nothing to do");
    steps.Done.ShouldBe(Steps.Move | Steps.Harvest | Steps.Train | Steps.EndTurn);
    game.EndTurn(2);

    // The unit walks into the village and has to wait there. In the meantime there is a book to know about.
    game.MoveTroop(1, guest, Village).ShouldBe(GameActionResult.Ok);
    hint = Look(Capital).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Read, Spot.Rulebook));
    Look().ShouldBeNull("The rulebook is next to whatever is selected");
    steps.Finish(Steps.Read);
    Look(Capital).ShouldBeNull();
    game.EndTurn(1);
    game.EndTurn(2);

    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Take, Spot.Tile, Village));
    (Look(Village)!.Step, Look(Village)!.Spot).ShouldBe((Steps.Take, Spot.Card));
    game.Capture(1, Village).Result.ShouldBe(GameActionResult.Ok);
    Look(Village).ShouldBeNull("With one more city everything there is to learn has become more expensive");
    game.EndTurn(1);
    game.EndTurn(2);

    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Research, Spot.Technologies));
    hint.Words.ShouldContain($"{game[1]!.Stars}✪");
    game.ResearchTech(1, "hunting").ShouldBe(GameActionResult.Ok);
    Look().ShouldBeNull();
    steps.Done.ShouldBe(Steps.All & ~Steps.Wound, "Nobody has been hurt so far");

    // The first scratch: whoever has read about it once doesn't need it again.
    game.Troops.ModifyTroop(Village, (ref TroopData troop) => troop.Hp -= 8);
    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Wound, Spot.Tile, Village));
    hint.Words.ShouldContain("ivory band");
    game.EndTurn(1);
    Look().ShouldBeNull();
    steps.IsOver.ShouldBeFalse("It takes a moment to put up a note: nobody has seen this one");
    game.EndTurn(2);
    Look().ShouldNotBeNull().Step.ShouldBe(Steps.Wound);
    steps.Show(Steps.Wound);
    game.EndTurn(1);
    Look().ShouldBeNull();
    steps.IsOver.ShouldBeTrue();
  }

  [Test]
  public void TestWaitingInTheVillageIsPartOfTheFirstTurn() {
    var game = NewMatch(TribeType.Oumaji);
    var steps = new FirstSteps(Steps.Harvest | Steps.Research | Steps.Train);
    var hint = steps.Look(Seen(game), Capital).ShouldNotBeNull();
    // Riders get there at once.
    (hint.Step, hint.Tile).ShouldBe((Steps.Move, Village));
    game.MoveTroop(1, Capital, Village).ShouldBe(GameActionResult.Ok);
    hint = steps.Look(Seen(game), null).ShouldNotBeNull();
    hint.Step.ShouldBe(Steps.EndTurn);
    hint.Words.ShouldContain("Rider");
    hint.Words.ShouldContain("village");
  }

  [Test]
  public void TestWithoutVillagesOneGoesWhereNobodyHasBeen() {
    var game = NewMatch(village: false, fruit: false);
    var state = Seen(game);
    var hint = new FirstSteps().Look(state, Capital).ShouldNotBeNull();
    hint.Step.ShouldBe(Steps.Move);
    hint.Words.ShouldNotContain("village");
    hint.Words.ShouldNotContain("turn over", customMessage: "From the capital one sees two tiles away: the first step of a Warrior finds nothing new");
    hint.Tile.ShouldBe(Capital + Vector2I.One, "Most of the map is there");
  }

  [Test]
  public void TestNotesThatNobodyWantsStayAway() {
    var game = NewMatch();
    var steps = new FirstSteps();
    steps.Look(Seen(game), null)!.Step.ShouldBe(Steps.Move);
    steps.Finish(Steps.Move);
    steps.Look(Seen(game), null)!.Step.ShouldBe(Steps.Harvest);
    steps.Look(Seen(game), Capital)!.Step.ShouldBe(Steps.Harvest);
    steps.Finish(Steps.Harvest);
    // Nobody is told to pass the turn on while somebody can still do something.
    steps.Finish(Steps.Research);
    steps.Look(Seen(game), null).ShouldBeNull();
    new FirstSteps(Steps.All).Look(Seen(game), Capital).ShouldBeNull();
  }

  // The paper ----------------------------------------------------------------------------------------------------------------

  /// <summary>Nobody gets both the notes of a beginner and the news about what has changed.</summary>
  [Test]
  public void TestOldFriendsAreNotTakenForBeginners() {
    foreach (var areNew in (bool[])[true, false]) {
      var settings = new Settings();
      settings.Greet(areNew);
      (settings.Notes, settings.LastIssue == Gazette.ISSUE).ShouldBe((areNew, areNew));
      settings.Greet(!areNew);
      settings.Notes.ShouldBe(areNew, "It was decided the first time");
      settings.Free();
    }
  }

  [Test]
  public void TestNotesEndWithTheFirstMatch() => WithNotes((hud, notes, settings) => {
    var game = NewMatch();
    hud.RefreshState(Seen(game), null);
    notes.Shown!.Step.ShouldBe(Steps.Move);
    game.MoveTroop(1, Capital, Capital + Vector2I.Right).ShouldBe(GameActionResult.Ok);
    hud.RefreshState(Seen(game), null);
    notes.Shown!.Step.ShouldBe(Steps.Harvest);
    settings.NotesDone.ShouldBe(Steps.Move, "Whoever closes the game doesn't start again from the first one");

    game.Resign(1);
    game.Over.ShouldBeTrue();
    hud.RefreshState(Seen(game), null);
    notes.Shown.ShouldBeNull();
    settings.Notes.ShouldBeFalse();

    // They come back only for who asks for them.
    hud.RefreshState(Seen(NewMatch()), null);
    notes.Shown.ShouldBeNull();
    settings.Notes = true;
    settings.NotesDone.ShouldBe(Steps.None);
    notes.Shown!.Step.ShouldBe(Steps.Move, "Even in the middle of a match");
  });

  [Test]
  public void TestNotesGoAwayWhenAsked() => WithNotes((hud, notes, settings) => {
    var state = Seen(NewMatch());
    hud.RefreshState(state, null);
    Button Find(string text) => notes.Paper!.FindChildren("*", "Button", true, false).Cast<Button>().Single(button => button.Text == text || button.TooltipText == text);

    notes.PutUp(notes.Shown!);
    notes.Paper!.Words.ShouldBe(notes.Shown!.Words);
    notes.Paper.MouseFilter.ShouldBe(Control.MouseFilterEnum.Ignore, "Clicks go through the paper");
    Find("Got it").EmitSignal(BaseButton.SignalName.Pressed);
    settings.NotesDone.ShouldBe(Steps.Move);
    notes.Shown!.Step.ShouldBe(Steps.Harvest, "Only one of them isn't wanted");

    notes.PutUp(notes.Shown);
    Find("No more notes").EmitSignal(BaseButton.SignalName.Pressed);
    settings.Notes.ShouldBeFalse();
    notes.Shown.ShouldBeNull();
    hud.RefreshState(state, Capital);
    notes.Shown.ShouldBeNull();
  });

  /// <summary>A note hangs next to what it talks about, and there is nothing to hang it on when that's somewhere else.</summary>
  [Test]
  public void TestNotesStayWithWhatTheyTalkAbout() => WithNotes((hud, notes, settings) => {
    var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 12f, RotationDegrees = new Vector3(-45f, 45f, 0f) };
    hud.GetParent().AddChild(camera);
    camera.MakeCurrent();
    void LookAt(Vector2I tile) {
      camera.Position = (new Vector3(tile.X, 0f, tile.Y) * BoardRenderer.TILE_SIZE) + (camera.Basis.Z * 40f);
      notes._Process(0.0);
    }
    hud.RefreshState(Seen(NewMatch()), null);
    notes.Shown!.Tile.ShouldBe(Capital);
    notes.PutUp(notes.Shown);
    LookAt(Capital);
    notes.Paper!.Visible.ShouldBeTrue();
    var screen = new Rect2(Vector2.Zero, notes.Size);
    screen.Encloses(notes.Paper.GetRect()).ShouldBeTrue();
    LookAt(Capital + new Vector2I(40, 40));
    notes.Paper.Visible.ShouldBeFalse("The capital is somewhere else");
    LookAt(Capital);
    notes.Paper.Visible.ShouldBeTrue("There it is again");
  });

  private void WithNotes(Action<GameHud, StepNotes, Settings> test) {
    var settings = Settings.Instance!;
    var (shown, done) = (settings.Notes, settings.NotesDone);
    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      settings.Notes = true;
      var hud = new GameHud();
      host.AddChild(hud);
      test(hud, hud.GetNode<StepNotes>("StepNotes"), settings);
    }
    finally {
      host.QueueFree();
      settings.Notes = shown;
      settings.NotesDone = done;
    }
  }
}
