namespace OpenPolytopia;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>
/// What can be read on a board full of pieces: who is hurt, who comes from which city, and what the cities are called.
/// </summary>
public class CrowdTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 10;
  private const uint ME = 1, MATE = 2, ENEMY = 3;
  /// <summary>How many times faster than usual, so that nobody has to wait: not fast enough to skip what happens in between.</summary>
  private const float HURRY = 5f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

  private static readonly Vector2I _home = new(3, 3), _colony = new(5, 3), _theirs = new(8, 8), _friends = new(1, 8);
  private static readonly Vector2I _warrior = new(4, 4), _giant = new(6, 6), _wanderer = new(9, 1), _foe = new(5, 5), _ally = new(2, 7);

  private readonly Grid _grid = new(SIZE);
  private readonly TroopManager _troops = new(SIZE);

  /// <summary>Two cities of mine next to each other, one of a team mate and one of an enemy, and a few units that come from them.</summary>
  private ClientGameState NewState(bool watching = false) {
    if (!_troops.IsRegistered(TroopType.Warrior)) _troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) {
      _grid[i] = new Tile(TileKind.Field);
      _troops.SetRaw(i, 0);
    }
    Found(_home, ME, 1, 3, units: 2, capital: true);
    Found(_colony, ME, 2, 1);
    Found(_theirs, ENEMY, 3, 2);
    Found(_friends, MATE, 4, 1, units: 1);
    _troops.SpawnTroop(_warrior, ME, 1, TroopType.Warrior);
    _troops.SpawnTroop(_giant, ME, 1, TroopType.Giant);
    _troops.SpawnTroop(_wanderer, ME, 0, TroopType.Rider);
    _troops.SpawnTroop(_foe, ENEMY, 3, TroopType.Warrior);
    _troops.SpawnTroop(_ally, MATE, 4, TroopType.Archer);
    return Seen(watching);
  }

  private void Found(Vector2I at, uint player, int id, int level, int units = 0, bool capital = false) {
    var tile = new Tile(TileKind.Village) { Owner = (int)player, City = id };
    tile.SetCustomData(new CityData { Owner = (int)player, Level = level, Troops = units, Capital = capital });
    _grid[at] = tile;
  }

  private ClientGameState Seen(bool watching = false) {
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 12, WorldSize = SIZE, Turn = 7, CurrentPlayer = ME, IsSpectator = watching,
      Tiles = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => _grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, SIZE * SIZE).Select(i => _troops[(uint)i].Raw)],
      Players = [
        new() { PlayerId = ME, AccountId = 101, Name = "Alice", Alive = true, TeamId = 1, Stars = 20 }, new() { PlayerId = MATE, AccountId = 102, Name = "Bob", Alive = true, TeamId = 1 },
        new() { PlayerId = ENEMY, AccountId = 103, Name = "Clara", Alive = true, TeamId = 2 },
      ],
    }, watching ? 999u : 101u);
    return state;
  }

  private void SetHealth(Vector2I at, uint health) => _troops.ModifyTroop(at, (ref TroopData troop) => troop.Hp = health);

  /// <summary>What the server says when the health of a unit has changed.</summary>
  private void Change(ClientGameState state, BoardRenderer board, Vector2I at, uint health) {
    SetHealth(at, health);
    var index = _grid.GridPositionToIndex(at);
    state.ApplyUpdate(new GameUpdate { Players = [.. state.Players], Tiles = [new TileUpdate { Index = index, Tile = _grid[at].Raw, Troop = _troops[at].Raw }] });
    board.RefreshTiles(state, [index]);
  }

  private static T Field<T>(object of, string name) => (T)of.GetType().GetField(name, ANY)!.GetValue(of)!;
  private static object? Property(object of, string name) => of.GetType().GetProperty(name, ANY)!.GetValue(of);

  private static BoardRenderer.HealthDial? DialOf(BoardRenderer board, Vector2I at) => (BoardRenderer.HealthDial?)Property(Field<IDictionary>(board, "_pieces")[at]!, "Dial");
  private static BoardBadges Badges(BoardRenderer board) => Field<BoardBadges>(board, "_badges");
  private static List<Vector2I> Traced(BoardRenderer board) => [.. Field<HashSet<Vector2I>>(board, "_traced").OrderBy(at => (at.Y, at.X))];
  /// <summary>How many things lie on the board to talk to the player.</summary>
  private static int Marks(BoardRenderer board) => board.GetNode("Highlights").GetChildren().Count(node => !node.IsQueuedForDeletion());

  private static Control SignOf(BoardRenderer board, Vector2I city) =>
    (Control)Property(Field<IDictionary>(Badges(board), "_cities").Values.Cast<object>().Single(entry => Field<Vector2I>(entry, "Tile") == city), "Sign")!;

  /// <summary>How much of its name a city shows, once its sign has stopped moving.</summary>
  private static float NameOf(BoardRenderer board, Vector2I city) => Field<float>(SignOf(board, city), "_open");

  private async Task WithBoard(ClientGameState state, Func<BoardRenderer, Camera3D, Task> test) {
    using var eyes = new EyesClosed();
    var board = new BoardRenderer { Pace = HURRY };
    var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 9.5f, RotationDegrees = new Vector3(-40f, 45f, 0f) };
    TestScene.AddChild(board);
    TestScene.AddChild(camera);
    camera.MakeCurrent();
    camera.Position = (new Vector3(4.5f, 0f, 4.5f) * BoardRenderer.TILE_SIZE) + (camera.Basis.Z * 40f);
    try {
      board.RenderFull(state);
      await test(board, camera);
    }
    finally {
      board.QueueFree();
      camera.QueueFree();
      await Frame();
    }
  }

  private async Task Frame() => await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);

  private async Task Until(Func<bool> done, string what, double seconds = 5.0) {
    for (var start = Time.GetTicksMsec(); !done(); await Frame()) (Time.GetTicksMsec() - start).ShouldBeLessThan((ulong)(seconds * 1000), what);
  }

  // Health --------------------------------------------------------------------------------------------------------------------

  [Test]
  public async Task TestOnlyWhoeverIsHurtHasADial() {
    NewState();
    SetHealth(_warrior, 6);
    SetHealth(_giant, 10);
    await WithBoard(Seen(), (board, _) => {
      DialOf(board, _foe).ShouldBeNull("Nobody has touched it so far");
      var (small, big) = (DialOf(board, _warrior).ShouldNotBeNull(), DialOf(board, _giant).ShouldNotBeNull());
      (small.Health, small.Node.Visible).ShouldBe((0.6f, true));
      big.Health.ShouldBe(0.25f);
      big.Node.Scale.X.ShouldBeGreaterThan(small.Node.Scale.X, "It has to fit around the stand of a giant");
      return Task.CompletedTask;
    });
  }

  /// <summary>What is known before it can be seen would spoil the fight.</summary>
  [Test]
  public async Task TestADialWaitsForTheBlow() {
    var state = NewState();
    await WithBoard(state, async (board, _) => {
      Change(state, board, _foe, 4);
      var dial = DialOf(board, _foe).ShouldNotBeNull();
      (dial.Node.Visible, dial.Waits, dial.Health).ShouldBe((false, true, 1f), "Nobody has hit it yet");
      // After a while it would show it anyway. Without that only the blow can do it.
      dial.Change!.Kill();
      board.AnimateCombat(_warrior, _foe, 6, 0, defenderKilled: false);
      await Until(() => dial.Node.Visible, "The blow never lands");
      (dial.Waits, dial.Health).ShouldBe((false, 0.4f));

      // Without a fight it must have been something else, and it doesn't wait forever.
      Change(state, board, _warrior, 3);
      dial = DialOf(board, _warrior).ShouldNotBeNull();
      dial.Health.ShouldBe(1f);
      await Until(() => Mathf.IsEqualApprox(dial.Health, 0.3f), "It never says how it is");

      // A second wound starts from the first one.
      Change(state, board, _warrior, 1);
      dial = DialOf(board, _warrior).ShouldNotBeNull();
      (dial.Health, dial.Node.Visible).ShouldBe((0.3f, true));
      board.ShowHealth(_warrior);
      dial.Health.ShouldBe(0.1f);
    });
  }

  [Test]
  public async Task TestWhoeverHasRestedPutsTheDialAway() {
    NewState();
    SetHealth(_warrior, 6);
    var state = Seen();
    await WithBoard(state, async (board, _) => {
      Change(state, board, _warrior, 8);
      var dial = DialOf(board, _warrior).ShouldNotBeNull();
      dial.Waits.ShouldBeFalse("Nobody has to hit it");
      await Until(() => Mathf.IsEqualApprox(dial.Health, 0.8f), "It doesn't fill up");
      dial.Node.Visible.ShouldBeTrue();

      Change(state, board, _warrior, 10);
      dial = DialOf(board, _warrior).ShouldNotBeNull();
      await Until(() => !dial.Node.Visible, "As good as new, and still it has a dial");
      board.RenderFull(state);
      DialOf(board, _warrior).ShouldBeNull();
    });
  }

  /// <summary>Segments of a centipede follow each other from tile to tile: a wound goes with whoever has it.</summary>
  [Test]
  public async Task TestAWoundGoesWithWhoeverHasIt() {
    var behind = _warrior + Vector2I.Left;
    NewState();
    _troops.SpawnTroop(behind, ME, 1, TroopType.Warrior);
    SetHealth(behind, 3);
    var state = Seen();
    await WithBoard(state, (board, _) => {
      // The first one goes on, and the second one takes its place.
      var (first, second, next) = (_troops[_warrior], _troops[behind], _warrior + Vector2I.Up);
      TileUpdate Now(Vector2I at, uint troop) => new() { Index = _grid.GridPositionToIndex(at), Tile = _grid[at].Raw, Troop = troop };
      state.ApplyUpdate(new GameUpdate { Players = [.. state.Players], Tiles = [Now(next, first.Raw), Now(_warrior, second.Raw), Now(behind, 0)] });
      board.RefreshTiles(state, [_grid.GridPositionToIndex(next), _grid.GridPositionToIndex(_warrior), _grid.GridPositionToIndex(behind)]);
      board.AnimateTroopMove(_warrior, next);
      board.AnimateTroopMove(behind, _warrior);
      DialOf(board, next).ShouldBeNull("It's as well as before");
      var dial = DialOf(board, _warrior).ShouldNotBeNull();
      (dial.Health, dial.Node.Visible, dial.Waits).ShouldBe((0.3f, true, false), "Nobody has hit anybody");
      return Task.CompletedTask;
    });
  }

  /// <summary>A city with a wounded giant in it gets another one: the first makes room, and the second is as good as new.</summary>
  [Test]
  public async Task TestANewcomerDoesNotTakeOverTheWounds() {
    var aside = _giant + Vector2I.One;
    NewState();
    SetHealth(_giant, 9);
    var state = Seen();
    await WithBoard(state, (board, _) => {
      var old = _troops[_giant];
      _troops.DeleteTroop(_giant);
      _troops.SpawnTroop(_giant, ME, 1, TroopType.Giant);
      TileUpdate Now(Vector2I at, uint troop) => new() { Index = _grid.GridPositionToIndex(at), Tile = _grid[at].Raw, Troop = troop };
      state.ApplyUpdate(new GameUpdate { Players = [.. state.Players], Tiles = [Now(aside, old.Raw), Now(_giant, _troops[_giant].Raw)] });
      board.RefreshTiles(state, [_grid.GridPositionToIndex(aside), _grid.GridPositionToIndex(_giant)]);
      board.AnimatePush(_giant, aside);
      (DialOf(board, _giant)?.Node.Visible ?? false).ShouldBeFalse("It has just been born");
      DialOf(board, aside).ShouldNotBeNull().Health.ShouldBe(9f / 40f);
      return Task.CompletedTask;
    });
  }

  /// <summary>A Raychi floats, and only the tip of its tail hangs down to where others have their stand.</summary>
  [Test]
  public void TestTheBandGoesAroundEverybody() {
    var models = new ModelLibrary();
    foreach (var type in Enum.GetValues<TroopType>()) {
      var model = models[ModelLibrary.UnitFile(type)];
      var wide = model.Parts.Max(part => (part.Transform * part.Mesh.GetAabb()) is var box ? Mathf.Min(box.Size.X, box.Size.Z) * 0.5f : 0f);
      // From its middle to the inner edge of the band; whatever is wide hangs over it.
      (models.RingSize(type) * 0.184f / 0.88f).ShouldBeGreaterThan(Mathf.Min(wide, 0.31f) * 0.62f, $"The band of {type} is inside of it");
    }
    models.RingSize(TroopType.Raychi).ShouldBeGreaterThan(1.2f);
  }

  /// <summary>Winners jump for joy: a dial would stay on the ground without them.</summary>
  [Test]
  public async Task TestNobodyCountsTheWoundsAtTheParty() {
    NewState();
    SetHealth(_warrior, 2);
    var state = Seen();
    await WithBoard(state, async (board, _) => {
      // The last blow is still on its way when the match ends.
      Change(state, board, _foe, 5);
      board.AnimateCombat(_warrior, _foe, 5, 0, defenderKilled: false);
      var (old, late) = (DialOf(board, _warrior)!, DialOf(board, _foe)!);
      (old.Node.Visible, late.Node.Visible, late.Waits).ShouldBe((true, false, true));
      board.Celebrate(state, ME);
      await Until(() => !old.Node.Visible, "The dial is still there");
      for (var start = Time.GetTicksMsec(); Time.GetTicksMsec() - start < 250; await Frame()) late.Node.Visible.ShouldBeFalse("Nobody wants to know any more");

      state.ApplyGameOver(new GameOverPacket { GameId = 12, Winner = ME, Players = [.. state.Players] });
      board.RenderFull(state);
      DialOf(board, _warrior).ShouldBeNull();
    });
  }

  // Families ------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestUnitsKnowWhereTheyComeFrom() {
    var state = NewState();
    (state.HomeOf(_warrior), state.HomeOf(_giant), state.HomeOf(_ally)).ShouldBe((_home, _home, _friends));
    state.HomeOf(_wanderer).ShouldBeNull("It belongs to nobody but itself");
    state.HomeOf(_foe).ShouldBeNull("That's none of my business");
    state.HomeOf(new Vector2I(-1, 40)).ShouldBeNull();
    state.UnitsFrom(_home).ShouldBe([_warrior, _giant], "The closest first");
    state.UnitsFrom(_colony).ShouldBeEmpty();
    state.UnitsFrom(_theirs).ShouldBeEmpty();
    state.UnitsFrom(_warrior).ShouldBeEmpty("There is no city there");

    var watched = NewState(watching: true);
    watched.HomeOf(_foe).ShouldBe(_theirs, "Whoever only watches knows everything");
    watched.UnitsFrom(_theirs).ShouldBe([_foe]);
  }

  [Test]
  public async Task TestACityLightsUpItsUnits() {
    var state = NewState();
    await WithBoard(state, (board, _) => {
      board.UpdateHighlights(state, _home, [], [], selectedCity: 1);
      Traced(board).ShouldBe([_warrior, _giant]);
      Field<bool>(SignOf(board, _home), "_lit").ShouldBeTrue();

      board.UpdateHighlights(state, _wanderer, [], []);
      var alone = Marks(board);
      Field<bool>(SignOf(board, _home), "_lit").ShouldBeFalse("Nobody waits for it at home");

      // The other way round: a unit shows its city, with a rail on every side and a post at every corner.
      board.UpdateHighlights(state, _giant, [], []);
      Traced(board).ShouldBe([_giant]);
      (Marks(board) - alone).ShouldBe(4 + 4);
      Field<bool>(SignOf(board, _home), "_lit").ShouldBeTrue();
      Field<bool>(SignOf(board, _colony), "_lit").ShouldBeFalse();

      board.UpdateHighlights(state, _foe, [], []);
      Marks(board).ShouldBe(alone, "Where it comes from is its own business");
      Traced(board).ShouldBe([_foe]);
      Field<bool>(SignOf(board, _home), "_lit").ShouldBeFalse();

      // A field in the same land is no city: whoever wants to plow it doesn't need to know.
      board.UpdateHighlights(state, new Vector2I(2, 2), [], [], selectedCity: 1);
      Traced(board).ShouldBeEmpty();
      Field<bool>(SignOf(board, _home), "_lit").ShouldBeFalse();
      board.UpdateHighlights(state, null, [], []);
      Traced(board).ShouldBeEmpty();
      return Task.CompletedTask;
    });
  }

  // Signs ---------------------------------------------------------------------------------------------------------------------

  /// <summary>The name of a city used to go away as soon as somebody stood next to it.</summary>
  [Test]
  public async Task TestACityKeepsItsNameInACrowd() {
    NewState();
    for (var y = 2; y <= 5; y++) {
      for (var x = 2; x <= 5; x++) {
        if (!_troops[new Vector2I(x, y)].IsValid()) _troops.SpawnTroop(new Vector2I(x, y), (uint)(((x + y) % 2) + 2), 0, TroopType.Swordsman);
        SetHealth(new Vector2I(x, y), 3);
      }
    }
    var state = Seen();
    await WithBoard(state, async (board, camera) => {
      await Frame();
      foreach (var city in (Vector2I[])[_home, _colony]) {
        NameOf(board, city).ShouldBe(1f);
        SignOf(board, city).Visible.ShouldBeTrue();
      }
      var (first, second) = (Area(SignOf(board, _home)), Area(SignOf(board, _colony)));
      first.Intersects(second).ShouldBeFalse($"{first} and {second}");
      // And everybody around can still be recognized: what a piece is can be seen from its head.
      foreach (var (at, piece) in Field<Dictionary<Vector2I, BoardBadges.Figure>>(Badges(board), "_pieces")) {
        var head = camera.UnprojectPosition(piece.Place + new Vector3(0f, piece.Height * 0.8f, 0f));
        foreach (var sign in (Rect2[])[first, second]) sign.HasPoint(head).ShouldBeFalse($"The sign {sign} is in front of the face at {at}, {head}");
      }
    });
  }

  private static Rect2 Area(Control sign) => new(sign.Position, sign.Size * sign.Scale);

  /// <summary>Lets the signs look for a place where the camera is now, and go there. It doesn't wait for frames: the CI has very few of them.</summary>
  private static void Settle(BoardRenderer board, Camera3D camera) {
    var badges = Badges(board);
    for (var start = Time.GetTicksMsec(); Field<float>(badges, "_roomZoom") != camera.Size || Field<bool>(badges, "_sliding");) {
      badges._Process(0.05);
      (Time.GetTicksMsec() - start).ShouldBeLessThan(3000ul, "The signs never stop");
    }
  }

  /// <summary>From far away there is no room for all the names: the capital keeps its own.</summary>
  [Test]
  public async Task TestNamesNeverCoverEachOther() {
    var state = NewState();
    await WithBoard(state, (board, camera) => {
      foreach (var size in (float[])[9.5f, 16f, 24f, 34f, 48f]) {
        camera.Size = size;
        Settle(board, camera);
        var signs = ((Vector2I[])[_home, _colony, _theirs, _friends]).Select(city => Area(SignOf(board, city))).ToList();
        for (var i = 0; i < signs.Count; i++) {
          for (var k = i + 1; k < signs.Count; k++) signs[i].Grow(-1.5f).Intersects(signs[k].Grow(-1.5f)).ShouldBeFalse($"{signs[i]} and {signs[k]} at {size}");
        }
        NameOf(board, _home).ShouldBe(1f, $"The capital at {size}");
      }
      NameOf(board, _colony).ShouldBe(0f, "There is no room for both");
      camera.Size = 9.5f;
      Settle(board, camera);
      NameOf(board, _colony).ShouldBe(1f, "Close enough again");
      return Task.CompletedTask;
    });
  }

  // What the interface covers -------------------------------------------------------------------------------------------------

  /// <summary>The card of a unit used to open right over the unit.</summary>
  [Test]
  public void TestTheBoardSlidesOutFromBelowACard() {
    var camera = new IsometricCamera();
    TestScene.AddChild(camera);
    try {
      camera.ConfigureBounds(16, BoardRenderer.TILE_SIZE);
      camera.FocusOnTile(new Vector2I(8, 8), instant: true);
      var screen = camera.GetViewport().GetVisibleRect().Size;
      Vector2 PlaceOf(Vector2I tile) => camera.Camera.UnprojectPosition(new Vector3(tile.X, 0.25f, tile.Y) * BoardRenderer.TILE_SIZE);
      void Settle() {
        for (var i = 0; i < 40; i++) camera._Process(0.1);
      }
      Rect2[] cards = [new(16f, screen.Y - 180f, 560f, 164f)], others = [new(16f, 16f, 200f, 60f)];
      var (hidden, free) = (new Vector2I(8, 14), new Vector2I(8, 7));
      cards[0].HasPoint(PlaceOf(hidden)).ShouldBeTrue($"{PlaceOf(hidden)} should be below {cards[0]}: this test looks at the wrong tile");
      var before = PlaceOf(free);
      camera.Uncover(free, cards, others).ShouldBeFalse("What can be seen stays where it is");
      camera.Uncover(hidden, [], cards).ShouldBeFalse("Only what has just opened is worth it");
      camera.Uncover(hidden, cards, others).ShouldBeTrue();
      Settle();
      cards[0].Grow(8f).HasPoint(PlaceOf(hidden)).ShouldBeFalse();
      new Rect2(Vector2.Zero, screen).HasPoint(PlaceOf(hidden)).ShouldBeTrue();
      PlaceOf(free).X.ShouldBe(before.X, 0.5f, "The shortest way is up");

      // The edge of the screen cuts this one: that's no reason to take the board to the other side of the card.
      camera.FocusOnTile(new Vector2I(8, 8), instant: true);
      typeof(IsometricCamera).GetMethod("PanByScreenVector", ANY)!.Invoke(camera, [PlaceOf(hidden) - new Vector2(30f, screen.Y - 90f)]);
      Settle();
      before = PlaceOf(hidden);
      before.X.ShouldBe(30f, 1f);
      camera.Uncover(hidden, cards, others).ShouldBeTrue();
      Settle();
      PlaceOf(hidden).X.ShouldBe(before.X, 0.5f, "Straight up is enough");
      PlaceOf(hidden).Y.ShouldBeLessThan(cards[0].Position.Y);
    }
    finally {
      camera.QueueFree();
    }
  }

  // The card of a city --------------------------------------------------------------------------------------------------------

  private static List<T> All<T>(Node root) where T : Node => [.. root.FindChildren("*", typeof(T).Name, true, false).OfType<T>()];
  private static List<string> Words(Node root) => [.. All<Label>(root).Where(label => label.IsVisibleInTree()).Select(label => label.Text)];

  [Test]
  public void TestEverybodyHasAPlaceInTheCity() {
    var state = NewState();
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      List<(Vector2I At, bool Ground)> picked = [];
      hud.OnTilePicked += (at, ground) => picked.Add((at, ground));
      hud.RefreshState(state, _home, ground: true);
      Words(hud).ShouldContain("2 of 4 units");
      var seats = All<Button>(hud).Where(button => button.IsVisibleInTree() && button.TooltipText.Contains('/', StringComparison.Ordinal)).ToList();
      seats.Select(seat => seat.TooltipText.Split(' ')[0]).ShouldBe(["Warrior", "Giant"]);
      seats[0].GetParent().GetChildren().OfType<TextureRect>().Count().ShouldBe(2, "There are two free stools");
      seats[1].EmitSignal(BaseButton.SignalName.Pressed);
      picked.ShouldBe([(_giant, false)]);
      // The others go on playing meanwhile: who is about to be clicked can't be replaced by somebody who looks the same.
      hud.RefreshState(Seen(), _home, ground: true);
      seats.ShouldAllBe(seat => seat.IsInsideTree() && !seat.IsQueuedForDeletion());
      SetHealth(_giant, 12);
      hud.RefreshState(Seen(), _home, ground: true);
      All<Button>(hud).ShouldContain(button => button.TooltipText == "Giant 12/40");

      // And back again.
      hud.RefreshState(state, _giant);
      Words(hud).ShouldNotContain("2 of 4 units");
      var home = All<Button>(hud).Single(button => button.IsVisibleInTree() && button.Text == $"From {state.CityNameAt(_home)}");
      home.EmitSignal(BaseButton.SignalName.Pressed);
      picked[^1].ShouldBe((_home, true));

      hud.RefreshState(state, _wanderer);
      All<Button>(hud).ShouldNotContain(button => button.IsVisibleInTree() && button.Text.StartsWith("From ", StringComparison.Ordinal));
      hud.RefreshState(state, _theirs, ground: true);
      Words(hud).ShouldNotContain(word => word.EndsWith("units", StringComparison.Ordinal), "Nobody tells how many units somebody else has");
    }
    finally {
      hud.QueueFree();
    }
  }

  /// <summary>Whoever opens a box in the middle of a match sees the new pieces wherever there were old ones.</summary>
  [Test]
  public void TestNewPiecesAreOnTheCardsRightAway() {
    var state = NewState();
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      var color = state.ColorOf(ME);
      bool Shows(TroopType type, Edition edition) {
        var picture = PortraitStudio.Unit(type, edition, color);
        return All<TextureRect>(hud).Any(card => card.IsVisibleInTree() && card.Texture == picture) || All<Button>(hud).Any(seat => seat.IsVisibleInTree() && seat.Icon == picture);
      }
      foreach (var isSpecial in (bool[])[false, true, false]) {
        state.MyPlayer!.Kit = default(Kit).With(TribeType.Imperius, isSpecial);
        hud.RefreshState(state, _home, ground: true);
        // Both of them sit on the chairs of the city, and another warrior is on a card.
        foreach (var type in (TroopType[])[TroopType.Giant, TroopType.Warrior]) (Shows(type, new Edition(TribeType.Imperius, isSpecial)), Shows(type, new Edition(TribeType.Imperius, !isSpecial))).ShouldBe((true, false), $"{type}, special: {isSpecial}");
        Portraits.Tile(state, _home).ShouldBe(Portraits.City(new Edition(TribeType.Imperius, isSpecial), color, 3, wall: false), "The city on the card is the one on the board");
        // Whoever takes a city takes it as it is.
        Portraits.Tile(state, _theirs).ShouldBe(Portraits.City(TribeType.Imperius, state.ColorOf(ENEMY), 2, wall: false));
      }
    }
    finally {
      hud.QueueFree();
    }
  }

  /// <summary>Moving somebody out of the way doesn't help when there is no room, and enemies don't move because they are told to.</summary>
  [Test]
  public void TestACitySaysWhyItCannotTrain() {
    NewState();
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      _troops.SpawnTroop(_home, ME, 0, TroopType.Rider);
      hud.RefreshState(Seen(), _home, ground: true);
      Words(hud).ShouldContain("Move the unit to train another");
      _troops.DeleteTroop(_home);
      _troops.SpawnTroop(_home, ENEMY, 0, TroopType.Rider);
      hud.RefreshState(Seen(), _home, ground: true);
      Words(hud).ShouldContain("Get the enemy out to train somebody");
      _troops.DeleteTroop(_home);
      _troops.SpawnTroop(_home, MATE, 0, TroopType.Rider);
      hud.RefreshState(Seen(), _home, ground: true);
      Words(hud).ShouldContain("Nobody can be trained with a guest at the gates");
      Found(_home, ME, 1, 1, units: 2, capital: true);
      hud.RefreshState(Seen(), _home, ground: true);
      Words(hud).ShouldContain("No room for more units");
      Words(hud).ShouldContain("2 of 2 units");
    }
    finally {
      hud.QueueFree();
    }
  }
}
