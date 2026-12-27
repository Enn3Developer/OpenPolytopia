namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What the player is shown while things happen: who looks where, who is done, what trades with what.</summary>
public class MatchStoryTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11;
  private const uint ME = 1;
  private const uint MATE = 2;
  private const uint ENEMY = 3;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

  private sealed class Table {
    public readonly Grid Grid = new(SIZE);
    public readonly TroopManager Troops = new(SIZE, GameData.Current.Troops);
    public readonly uint[] Notes = new uint[SIZE * SIZE];
    public uint CurrentPlayer = ME;
    public uint[] SensedRuins = [];
    public byte[] FogMask = [];

    public Table() {
      for (var i = 0u; i < SIZE * SIZE; i++) Grid[i] = new Tile(TileKind.Field);
    }

    public uint IndexOf(Vector2I at) => Grid.GridPositionToIndex(at);

    public void Put(Vector2I at, uint player, TroopType type, Vector2I facing = default, bool moved = false, uint tail = 0, bool dragged = false) {
      Troops.SpawnTroop(at, player, 0, type);
      Troops.ModifyTroop(IndexOf(at), (ref TroopData troop) => (troop.Moved, troop.Attacked) = (moved, moved));
      Notes[IndexOf(at)] = new TroopNote { Facing = facing, Tail = tail, Dragged = dragged }.Raw;
    }

    public void Found(Vector2I at, uint player, int id, bool capital = false) {
      var tile = new Tile(TileKind.Village) { Owner = (int)player, City = id };
      tile.SetCustomData(new CityData { Owner = (int)player, Level = 1, Capital = capital });
      Grid[at] = tile;
    }

    public GameStatePacket Pack() => new() {
      Result = GameActionResult.Ok, GameId = 77, WorldSize = SIZE, Turn = 5, CurrentPlayer = CurrentPlayer, TroopNotes = Notes, SensedRuins = SensedRuins, FogMask = FogMask,
      Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => Grid[(uint)i].Raw)], Troops = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => Troops[(uint)i].Raw)],
      Players = [
        new() { PlayerId = ME, AccountId = 101, Name = "Alice", Alive = true, TeamId = 1, ResearchedTechs = ["fishing"] },
        new() { PlayerId = MATE, AccountId = 102, Name = "Bob", Alive = true, TeamId = 1, Tribe = (uint)TribeType.Cymanti },
        new() { PlayerId = ENEMY, AccountId = 103, Name = "Clara", Alive = true, TeamId = 2 },
      ],
    };

    public ClientGameState State() {
      var state = new ClientGameState();
      state.LoadState(Pack(), 101);
      return state;
    }
  }

  private void WithBoard(ClientGameState state, Action<BoardRenderer> test) {
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      board.RenderFull(state);
      test(board);
    }
    finally {
      board.QueueFree();
    }
  }

  private static Node3D PieceAt(BoardRenderer board, Vector2I at) => board.GetNode<Node3D>($"Troops/U_{at.X}_{at.Y}");
  private static Vector2 LookOf(Node3D piece) => new(piece.GetChild<Node3D>(0).Basis.Z.X, piece.GetChild<Node3D>(0).Basis.Z.Z);

  [Test]
  public void TestPiecesLookWhereTheyAreGoing() {
    var table = new Table();
    for (var i = 0; i < 8; i++) table.Put(new Vector2I(1 + i, 2), ME, TroopType.Warrior, Compass.Points[i]);
    table.Put(new Vector2I(1, 8), ME, TroopType.Warrior);
    WithBoard(table.State(), board => {
      for (var i = 0; i < 8; i++) LookOf(PieceAt(board, new Vector2I(1 + i, 2))).Dot(((Vector2)Compass.Points[i]).Normalized()).ShouldBeGreaterThan(0.99f);
      // Whoever has never moved looks at the middle of the map.
      LookOf(PieceAt(board, new Vector2I(1, 8))).Dot(new Vector2(1f, -1f).Normalized()).ShouldBeGreaterThan(0.99f);
    });
  }

  [Test]
  public void TestEverybodySeesWhoIsDone() {
    var table = new Table { CurrentPlayer = MATE };
    table.Put(new Vector2I(2, 2), MATE, TroopType.Warrior, moved: true);
    table.Put(new Vector2I(5, 2), MATE, TroopType.Warrior);
    table.Put(new Vector2I(8, 2), ENEMY, TroopType.Warrior, moved: true);
    table.Put(new Vector2I(2, 7), ME, TroopType.Warrior, moved: true);
    var state = table.State();
    state.HasMovesLeft(new Vector2I(2, 2)).ShouldBeFalse();
    state.HasMovesLeft(new Vector2I(5, 2)).ShouldBeTrue();
    state.CanUnitAct(new Vector2I(5, 2)).ShouldBeFalse("It is not mine to move");
    WithBoard(state, board => {
      bool IsSpent(Vector2I at) => PieceAt(board, at).GetChild(0).GetChild(0).GetChildren().OfType<GeometryInstance3D>().Any(mesh => mesh.GetInstanceShaderParameter("spent").AsSingle() > 0.5f);
      IsSpent(new Vector2I(2, 2)).ShouldBeTrue("A team mate's unit that has moved");
      IsSpent(new Vector2I(5, 2)).ShouldBeFalse();
      IsSpent(new Vector2I(8, 2)).ShouldBeFalse("Its turn is over: it is ready for the next one");
      IsSpent(new Vector2I(2, 7)).ShouldBeFalse();
    });
  }

  [Test]
  public void TestCentipedesHoldTogetherWhileTheyWalk() {
    var table = new Table { CurrentPlayer = MATE };
    Vector2I[] body = [new(5, 5), new(4, 5), new(3, 4), new(3, 3)];
    table.Put(body[0], MATE, TroopType.Centipede, Vector2I.Right, tail: 3);
    for (var i = 1; i < body.Length; i++) table.Put(body[i], MATE, TroopType.Segment, body[i - 1] - body[i], tail: (uint)(3 - i), dragged: true);
    var state = table.State();
    state.BodyFrom(body[0]).ShouldBe(body);
    state.BodyFrom(body[2]).ShouldBe(body[2..]);
    state.HeadOf(body[3]).ShouldBe(body[0]);
    state.FrontOf(body[0]).ShouldBeNull();

    WithBoard(state, board => {
      int Links() => board.Centipedes.Count;
      Links().ShouldBe(3);
      var after = new Table { CurrentPlayer = MATE };
      Vector2I[] now = [new(6, 6), .. body[..3]];
      after.Put(now[0], MATE, TroopType.Centipede, Vector2I.One, moved: true, tail: 3);
      for (var i = 1; i < now.Length; i++) after.Put(now[i], MATE, TroopType.Segment, now[i - 1] - now[i], tail: (uint)(3 - i), dragged: true);
      new MatchStory(state, board).Tell(new TroopMovedPacket {
        GameId = 77, PlayerId = MATE, From = body[0], To = now[0], Update = new GameUpdate {
          Tiles = [.. body.Append(now[0]).Select(at => new TileUpdate { Index = after.IndexOf(at), Tile = after.Grid[at].Raw, Troop = after.Troops[at].Raw, TroopNote = after.Notes[after.IndexOf(at)] })]
        }
      });
      state.BodyFrom(now[0]).ShouldBe(now);
      Links().ShouldBe(3);
      // Everybody starts from where the part in their place was, and none of them is left behind.
      for (var i = 1; i < now.Length; i++) PieceAt(board, now[i]).Position.DistanceTo(new Vector3(body[i].X, 0.25f, body[i].Y)).ShouldBeLessThan(0.3f);
      board.HasNode($"Troops/U_{body[3].X}_{body[3].Y}").ShouldBeFalse();
    });
  }

  [Test]
  public void TestAnyDuelCanBeImagined() {
    var table = new Table();
    var (mine, far, mate, hidden) = (new Vector2I(2, 2), new Vector2I(8, 8), new Vector2I(2, 5), new Vector2I(9, 2));
    table.Put(mine, ME, TroopType.Warrior, moved: true);
    table.Put(far, ENEMY, TroopType.Warrior);
    table.Put(mate, MATE, TroopType.Shaman);
    table.Put(hidden, ENEMY, TroopType.Archer);
    table.CurrentPlayer = ENEMY;
    var state = table.State();
    var attack = state.ImagineDuel(mine, far).ShouldNotBeNull();
    attack.Imagined.ShouldBeTrue();
    (attack.ExpectedDamage, attack.RetaliationDamage).ShouldSatisfyAllConditions(
      numbers => numbers.ExpectedDamage.ShouldBeGreaterThan(0u), numbers => numbers.RetaliationDamage.ShouldBeGreaterThan(0u, "They would be next to each other"));
    // The other way round, and from as far as an archer shoots.
    state.ImagineDuel(far, mine).ShouldNotBeNull().Position.ShouldBe(mine);
    state.ImagineDuel(hidden, mine).ShouldNotBeNull().RetaliationDamage.ShouldBe(0u, "A warrior cannot reach an archer");
    state.ImagineDuel(mine, mate).ShouldBeNull("Team mates don't fight");
    state.ImagineDuel(mine, new Vector2I(6, 6)).ShouldBeNull("Nobody is there");
    state.GetAttackableTargets(mine).ShouldBeEmpty();
  }

  [Test]
  public void TestAnEnemyShowsWhatItCouldDoNextTurn() {
    var table = new Table();
    var (rider, near, far, defender, close, mate) = (new Vector2I(5, 5), new Vector2I(8, 8), new Vector2I(9, 1), new Vector2I(1, 9), new Vector2I(1, 7), new Vector2I(3, 3));
    // It has already done everything it could: what counts is what it does next.
    table.Put(rider, ENEMY, TroopType.Rider, moved: true);
    table.Put(defender, ENEMY, TroopType.Defender, moved: true);
    table.Put(near, ME, TroopType.Warrior);
    table.Put(far, ME, TroopType.Warrior);
    table.Put(close, ME, TroopType.Warrior);
    table.Put(mate, MATE, TroopType.Warrior);
    var state = table.State();
    var charge = state.ImagineThreat(rider).ShouldNotBeNull();
    (charge.Reach.Contains(new Vector2I(7, 7)), charge.Reach.Contains(new Vector2I(8, 7))).ShouldBe((true, false), "Two steps");
    charge.Targets.ShouldBe([near, mate], ignoreOrder: true, "It hits after riding, and doesn't care whose friend it is");
    var guard = state.ImagineThreat(defender).ShouldNotBeNull();
    guard.Reach.ShouldContain(new Vector2I(1, 8));
    guard.Targets.ShouldBeEmpty("It has to stand still before it hits");
    state.ImagineThreat(near).ShouldBeNull();
    state.ImagineThreat(mate).ShouldBeNull();
    state.ImagineThreat(new Vector2I(6, 6)).ShouldBeNull();
  }

  [Test]
  public void TestVeteransHaveANameAndEverybodyHearsWhenTheyFall() {
    var table = new Table();
    var (hero, enemy) = (new Vector2I(4, 4), new Vector2I(5, 4));
    table.Put(hero, ME, TroopType.Warrior);
    table.Put(enemy, ENEMY, TroopType.Warrior);
    table.Troops.ModifyTroop(table.IndexOf(hero), (ref TroopData troop) => troop.Veteran = true);
    var note = new TroopNote { Raw = table.Notes[table.IndexOf(hero)] };
    note.Name = 3;
    table.Notes[table.IndexOf(hero)] = note.Raw;
    table.CurrentPlayer = ENEMY;
    var state = table.State();
    var name = VeteranNames.NameFor(state.TribeOf(ME), 3, ME, 77);
    (state.VeteranNameAt(hero), state.UnitNameAt(hero), state.UnitNameAt(enemy)).ShouldBe((name, $"{name} the Warrior", "Warrior"));
    WithBoard(state, board => {
      var news = new List<(string Text, bool Loud)>();
      var story = new MatchStory(state, board);
      story.OnNews += (text, _, loud) => news.Add((text, loud));
      story.Tell(new CombatPacket {
        GameId = 77, PlayerId = ENEMY, From = enemy, Target = hero, AttackerPosition = hero, AttackerHp = 10, DefenderKilled = true,
        Update = new GameUpdate { Tiles = [new TileUpdate { Index = table.IndexOf(hero), Tile = table.Grid[hero].Raw, Troop = state.Troops[enemy].Raw }, new TileUpdate { Index = table.IndexOf(enemy), Tile = table.Grid[enemy].Raw }] }
      });
      news.ShouldContain(($"Clara defeated {name}, your Warrior", true));
    });
  }

  [Test]
  public void TestEveryAdviceIsASentence() {
    var table = new Table();
    var (mine, city, enemy) = (new Vector2I(2, 2), new Vector2I(4, 4), new Vector2I(3, 2));
    table.Put(mine, ME, TroopType.Archer);
    table.Put(enemy, ENEMY, TroopType.Rider);
    table.Found(city, ME, 1, capital: true);
    var state = table.State();
    AdvicePacket Say(Advice advice, Enum? subject = null) => new() { Advice = advice, From = advice is Advice.Move or Advice.Attack or Advice.Act or Advice.Capture ? mine : city, To = advice == Advice.Attack ? enemy : city, Subject = Convert.ToUInt32(subject), Target = ENEMY, Tech = "riding" };
    AdvicePacket[] all = [
      .. Enum.GetValues<Advice>().Select(advice => Say(advice)), .. Enum.GetValues<BuildingType>().Select(building => Say(Advice.Build, building)),
      .. Enum.GetValues<TileActionKind>().Select(action => Say(Advice.Act, action)), .. Enum.GetValues<TroopType>().Select(unit => Say(Advice.Train, unit)),
      .. Enum.GetValues<DiplomacyAction>().Select(action => Say(Advice.Diplomacy, action)),
    ];
    // There is more than one way to say most of them.
    for (var i = 0; i < 6; i++) {
      foreach (var advice in all) {
        var words = WordsOfAdvice.For(state, advice);
        (char.IsUpper(words[0]) || words[0] == '"').ShouldBeTrue(words);
        ".!?".ShouldContain(words[^1], words);
        words.ShouldNotContain("  ");
        words.Length.ShouldBeLessThan(110, words);
      }
    }
    WordsOfAdvice.For(state, Say(Advice.Attack)).ShouldContain("Rider");
  }

  [Test]
  public void TestTradeRoutesAreOnTheMap() {
    var table = new Table();
    for (var x = 0; x < SIZE; x++) table.Grid[new Vector2I(x, 5)] = new Tile(TileKind.Water);
    table.Found(new Vector2I(2, 4), ME, 11, capital: true);
    table.Found(new Vector2I(7, 4), ME, 12);
    foreach (var x in (int[])[2, 7]) table.Grid[new Vector2I(x, 5)] = new Tile(TileKind.Water) { Owner = (int)ME, City = x == 2 ? 11 : 12, Building = (int)WaterTileBuilding.Port };
    var state = table.State();
    var (player, route) = state.TradeRoutes.ShouldHaveSingleItem();
    player.ShouldBe(ME);
    (route.Start, route.End).ShouldBe((new Vector2I(2, 5), new Vector2I(7, 5)));
    WithBoard(state, board => {
      board.Trade.Sail(route, Colors.Blue);
      var dashes = board.GetNode("Scenery").GetChildren().OfType<MultiMeshInstance3D>().ToList();
      dashes.ShouldNotBeEmpty();
    });
  }

  [Test]
  public void TestRuinsBurnThroughTheClouds() {
    var table = new Table { FogMask = new byte[((SIZE * SIZE) + 7) / 8] };
    var (known, felt, unknown) = (new Vector2I(1, 1), new Vector2I(8, 8), new Vector2I(6, 6));
    table.FogMask[table.IndexOf(known) >> 3] |= (byte)(1 << (int)(table.IndexOf(known) & 7));
    table.SensedRuins = [table.IndexOf(felt)];
    var state = table.State();
    state.SensesRuinAt(felt).ShouldBeTrue();
    state.SensesRuinAt(unknown).ShouldBeFalse();
    // Once the clouds are gone there is a ruin to look at, and no need for a flame.
    state.ApplyUpdate(new GameUpdate { Tiles = [new TileUpdate { Index = table.IndexOf(felt), Tile = new Tile(TileKind.Mountain) { Ruin = true }.Raw }], SensedRuins = [] });
    state.SensesRuinAt(felt).ShouldBeFalse();
    WithBoard(state, board => board.ShouldNotBeNull());
  }

  [Test]
  public void TestAnExplorerTurnsTheTilesOverOnItsWay() {
    var table = new Table { FogMask = new byte[((SIZE * SIZE) + 7) / 8] };
    void Reveal(Vector2I at) => table.FogMask[table.IndexOf(at) >> 3] |= (byte)(1 << (int)(table.IndexOf(at) & 7));
    for (var y = 0; y < 3; y++) for (var x = 0; x < 3; x++) Reveal(new Vector2I(x, y));
    var state = table.State();
    WithBoard(state, board => {
      bool IsShown(Vector2I at) => board.Sight.IsShown(state, at);
      var trail = Enumerable.Range(1, 6).Select(i => new Vector2I(i, i)).ToList();
      var found = trail.SelectMany(at => Enumerable.Range(0, 9).Select(i => at + new Vector2I((i % 3) - 1, (i / 3) - 1))).Where(at => !state.IsTileExplored(at)).Distinct().ToList();
      new MatchStory(state, board).Tell(new CityRewardChosenPacket {
        GameId = 77, PlayerId = ME, Position = trail[0], Level = 2, Choice = 1, Update = new GameUpdate {
          Tiles = [.. found.Select(at => new TileUpdate { Index = table.IndexOf(at), Tile = new Tile(TileKind.Field).Raw })], ExplorerTrail = [.. trail.Select(table.IndexOf)]
        }
      });
      state.IsTileExplored(new Vector2I(7, 7)).ShouldBeTrue();
      IsShown(new Vector2I(7, 7)).ShouldBeFalse("The explorer isn't there yet");
      board.HasNode("Effects/Explorer").ShouldBeTrue();
      // Whatever else is on the board, a new look at it doesn't wait for anybody.
      board.RenderFull(state);
      IsShown(new Vector2I(7, 7)).ShouldBeTrue();
    });
  }

  /// <summary>Water is heard when somebody swims, and not when they walk on the ice or fly over it. Whatever nobody could follow isn't heard at all.</summary>
  [Test]
  public void TestOnlyWhoSwimsSplashes() {
    var players = SoundManager.Instance.ShouldNotBeNull().GetChildren().OfType<AudioStreamPlayer>().ToList();
    var (from, to) = (new Vector2I(4, 4), new Vector2I(5, 4));
    string? Heard(TroopType type, TroopType? becomes = null, bool isSilent = false) {
      var table = new Table();
      (table.Grid[from], table.Grid[to]) = (new Tile(TileKind.Water), new Tile(TileKind.Water));
      table.Put(from, ENEMY, type);
      var state = table.State();
      string? heard = null;
      WithBoard(state, board => {
        table.Put(to, ENEMY, becomes ?? type);
        foreach (var player in players) player.Stream = null;
        TileUpdate Now(Vector2I at, uint troop) => new() { Index = table.IndexOf(at), Tile = table.Grid[at].Raw, Troop = troop, Overlay = (byte)TileOverlay.Ice };
        new MatchStory(state, board) { Silent = isSilent }.Tell(new TroopMovedPacket { PlayerId = ENEMY, From = from, To = to, Update = new GameUpdate { Tiles = [Now(from, 0), Now(to, table.Troops[to].Raw)] } });
        heard = players.Select(player => player.Stream?.ResourcePath.GetFile()).SingleOrDefault(name => name != null);
      });
      return heard;
    }
    Heard(TroopType.Warrior).ShouldNotBeNull().ShouldStartWith("move");
    Heard(TroopType.Phychi).ShouldNotBeNull().ShouldStartWith("move");
    Heard(TroopType.Scout).ShouldNotBeNull().ShouldStartWith("splash");
    Heard(TroopType.Warrior, becomes: TroopType.Raft).ShouldNotBeNull().ShouldStartWith("splash", customMessage: "It has gone aboard");
    Heard(TroopType.Raft, becomes: TroopType.Warrior).ShouldNotBeNull().ShouldStartWith("splash", customMessage: "It has come ashore");
    Heard(TroopType.Scout, isSilent: true).ShouldBeNull();
  }

  [Test]
  public void TestAWholeReplayPlaysOnTheBoard() {
    var table = new Table();
    table.Found(new Vector2I(2, 2), ME, 11, capital: true);
    table.Found(new Vector2I(8, 8), ENEMY, 12, capital: true);
    table.Put(new Vector2I(2, 2), ME, TroopType.Warrior);
    table.Put(new Vector2I(8, 8), ENEMY, TroopType.Warrior);
    var recorder = new ReplayRecorder(SIZE, 30, [ME, MATE, ENEMY]);
    TileUpdate Now(Vector2I at) => new() { Index = table.IndexOf(at), Tile = table.Grid[at].Raw, Troop = table.Troops[at].Raw, TroopNote = table.Notes[table.IndexOf(at)] };
    recorder.Add(new ReplayFrame {
      Event = ReplayEvent.Board, Player = ME, Numbers = [1],
      Update = new GameUpdate { Players = table.Pack().Players, Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => Now(table.Grid.IndexToGridPosition((uint)i)))] }
    });
    var at = new Vector2I(2, 2);
    for (var turn = 2u; turn < 7; turn++) {
      var next = at + Vector2I.One;
      var troop = table.Troops[at];
      table.Troops.SetRaw(table.IndexOf(at), 0);
      table.Troops.SetRaw(table.IndexOf(next), troop.Raw);
      table.Notes[table.IndexOf(next)] = new TroopNote { Facing = Vector2I.One }.Raw;
      table.Notes[table.IndexOf(at)] = 0;
      recorder.Add(ReplayFrame.Of(new TroopMovedPacket { PlayerId = ME, From = at, To = next }, new GameUpdate { Tiles = [Now(at), Now(next)] })!);
      recorder.Add(ReplayFrame.Of(new TurnStartedPacket { Turn = turn, PlayerId = ME }, new GameUpdate())!);
      at = next;
    }
    recorder.Add(new ReplayFrame { Event = ReplayEvent.End, Player = ME, Numbers = [ME] });

    var replay = new ReplayOverlay();
    TestScene.AddChild(replay);
    try {
      replay.Open(new MatchReplayPacket {
        Result = GameActionResult.Ok, GameId = 77, GridSize = SIZE, StaticTerrain = new byte[SIZE * SIZE], CompressedFrames = recorder.ToArray(),
        Players = [new() { PlayerId = ME, Name = "Alice" }, new() { PlayerId = MATE, Name = "Bob" }, new() { PlayerId = ENEMY, Name = "Clara" }],
      });
      var state = replay.Table!.State;
      state.IsSpectator.ShouldBeTrue();
      state.MyPlayerId.ShouldBe(0u);
      state.Turn.ShouldBe(1u);
      state.Troops[new Vector2I(2, 2)].Type.ShouldBe(TroopType.Warrior);
      for (var i = 0; i < 400; i++) replay._Process(0.05);
      state.Turn.ShouldBe(6u);
      state.Troops[at].Player.ShouldBe(ME);
      state.Troops[new Vector2I(2, 2)].IsValid().ShouldBeFalse();
      Labels(replay).ShouldContain("Alice wins the match!");

      // From any moment, forwards or backwards, the board is always the right one, and what was in the air a moment ago is gone.
      var board = replay.GetNode<BoardRenderer>("ReplayTable/BoardRenderer");
      board.Effects.Burst(at, Colors.Gold);
      replay.Seek(3);
      replay._Process(0.001);
      board.GetNode("Effects").GetChildCount().ShouldBe(0);
      state.Turn.ShouldBe(2u);
      state.Troops[new Vector2I(3, 3)].Player.ShouldBe(ME);
      state.Troops[at].IsValid().ShouldBeFalse();
    }
    finally {
      replay.Close();
      replay.QueueFree();
    }
  }

  /// <summary>Some need twice as long for a tile as the wooden ones. Whoever watches again sees every one of them arrive.</summary>
  [Test]
  public void TestTheReplayWaitsForWhoeverWalks() {
    const int MOVES = 4;
    const float STEP = 0.005f;
    var table = new Table();
    table.Put(new Vector2I(2, 2), ME, TroopType.Warrior);
    var recorder = new ReplayRecorder(SIZE, 30, [ME]);
    TileUpdate Now(Vector2I at) => new() { Index = table.IndexOf(at), Tile = table.Grid[at].Raw, Troop = table.Troops[at].Raw };
    recorder.Add(new ReplayFrame {
      Event = ReplayEvent.Board, Player = ME, Numbers = [1],
      Update = new GameUpdate { Players = [new GamePlayerData { PlayerId = ME, Alive = true }], Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => Now(table.Grid.IndexToGridPosition((uint)i)))] }
    });
    for (var x = 2; x < 2 + MOVES; x++) {
      var (at, next) = (new Vector2I(x, 2), new Vector2I(x + 1, 2));
      table.Troops.MoveTroop(at, next);
      recorder.Add(ReplayFrame.Of(new TroopMovedPacket { PlayerId = ME, From = at, To = next }, new GameUpdate { Tiles = [Now(at), Now(next)] })!);
    }
    foreach (var (isSpecial, length) in ((bool, float)[])[(false, 0.31f), (true, 0.14f + (0.17f * Gait.OfExplorer(new Edition(TribeType.AiMo, true)).Over(1f)))]) {
      var replay = new ReplayOverlay();
      TestScene.AddChild(replay);
      try {
        replay.Open(new MatchReplayPacket {
          Result = GameActionResult.Ok, GameId = 77, GridSize = SIZE, StaticTerrain = new byte[SIZE * SIZE], CompressedFrames = recorder.ToArray(),
          Players = [new() { PlayerId = ME, Name = "Alice", Tribe = (uint)TribeType.AiMo, Kit = default(Kit).With(TribeType.AiMo, isSpecial) }],
        });
        var (film, timeline) = (replay.Film!, replay.Timeline);
        var (told, moment, moves) = (1, 0f, new List<int>());
        for (var i = 0; i < 1000 && moves.Count < MOVES; i++) {
          replay._Process(STEP);
          foreach (var tween in TestScene.GetTree().GetProcessedTweens()) tween.CustomStep(STEP);
          timeline.Moment.ShouldBeInRange(moment - 0.0001f, moment + 0.02f, "Time never goes back, and doesn't jump");
          moment = timeline.Moment;
          if (film.Told == told) continue;
          told = film.Told;
          moves.Add(i);
        }
        moves.Count.ShouldBe(MOVES);
        for (var i = 1; i < MOVES; i++) ((moves[i] - moves[i - 1]) * STEP).ShouldBe(length, 0.02f, $"special: {isSpecial}");
      }
      finally {
        replay.Close();
        replay.QueueFree();
      }
    }
  }

  private static List<string> Labels(Node node) => [.. node.GetChildren().SelectMany(Labels), .. node is Label label ? [label.Text] : (string[])[]];

  [Test]
  public void TestTechnologiesTellThePriceOfTheirUnits() {
    var overlay = new TechTreeOverlay();
    TestScene.AddChild(overlay);
    try {
      var state = new Table().State();
      overlay.Open(state);
      var card = overlay.FindChildren("*", "Button", true, false).OfType<Button>().First(button => Labels(button).Contains("Smithery"));
      card.EmitSignal(Control.SignalName.MouseEntered);
      Labels(overlay).ShouldContain("Swordsman");
      Labels(overlay).ShouldContain($"{state.Troops[TroopType.Swordsman].Cost}");
      TechWords.GiftsInWords("riding", TribeType.Imperius, state.TechTreeOf(ME).Definition).ShouldContain($"Rider ({state.Troops[TroopType.Rider].Cost}✪)");
      card.EmitSignal(Control.SignalName.MouseExited);
      Labels(overlay).ShouldNotContain("Swordsman");
    }
    finally {
      overlay.QueueFree();
    }
  }
}
