namespace OpenPolytopia;

using System.Text.Json;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>
/// The keys to the boxes on the workbench: who gets one, and what for. It's the second place, after <see cref="KeyJudge"/>, where the answers to all of
/// the riddles are written down.
/// </summary>
public class KeysTest {
  private const uint SIZE = 11, ME = 1, OTHER = 2;
  private const uint KILLED = 2, ADVANCED = 4;

  /// <summary>A match that is written down by hand, a frame after the other.</summary>
  private sealed class Story(TribeType tribe) {
    private readonly ReplayRecorder _recorder = new(SIZE, 30, [ME, OTHER]);
    private uint _turn = 1, _kills;

    public Story Tell(ReplayEvent what, uint who, Vector2I from, Vector2I to, uint[] numbers, params TileUpdate[] tiles) {
      _recorder.Add(new ReplayFrame { Event = what, Player = who, From = from, To = to, Numbers = numbers, Update = new GameUpdate { Tiles = [.. tiles], Players = [new GamePlayerData { PlayerId = ME, Kills = _kills, Alive = true }] } });
      return this;
    }

    public Story Begin(params TileUpdate[] tiles) => Tell(ReplayEvent.Board, ME, default, default, [1], tiles);
    /// <summary>Something that only changes the board.</summary>
    public Story Then(params TileUpdate[] tiles) => Tell(ReplayEvent.Reward, ME, default, default, [2, 0], tiles);
    public Story TurnOf(uint player) => Tell(ReplayEvent.Turn, player, default, default, [player == ME ? ++_turn : _turn]);
    public Story Round() => TurnOf(OTHER).TurnOf(ME);
    /// <summary>The board once more, in the middle of a turn: after a pause, or because somebody has left.</summary>
    public Story Lay(params TileUpdate[] tiles) => Tell(ReplayEvent.Board, ME, default, default, [_turn], tiles);
    public Story End() => Tell(ReplayEvent.End, ME, default, default, [ME]);
    /// <summary>What a city gives when it has grown.</summary>
    public Story Give(Vector2I city, uint level, params TileUpdate[] tiles) => Tell(ReplayEvent.Reward, ME, city, default, [level, 0], tiles);

    public Story Move(Vector2I from, Vector2I to, TroopType type, TileKind over = TileKind.Field) => Tell(ReplayEvent.Move, ME, from, to, [], Tile(from), Tile(to, type, kind: over));
    /// <summary>Somebody strikes; whoever falls is gone.</summary>
    public Story Strike(uint who, Vector2I from, Vector2I to, bool isDeadly = false) {
      if (isDeadly && who == ME) _kills++;
      return Tell(ReplayEvent.Fight, who, from, to, [5, isDeadly ? 0u : 3u, isDeadly ? KILLED : 0], isDeadly ? [Tile(to)] : []);
    }

    public uint Count() => KeyJudge.Count(Replay.Read(new MatchReplayPacket {
      GridSize = SIZE, StaticTerrain = new byte[SIZE * SIZE], CompressedFrames = _recorder.ToArray(),
      Players = [new ReplayPlayerMeta { PlayerId = ME, Tribe = (uint)tribe }, new ReplayPlayerMeta { PlayerId = OTHER, Tribe = (uint)TribeType.Bardur }]
    }).ShouldNotBeNull(), tribe, ME);
  }

  private static TileUpdate Tile(Vector2I at, TroopType? type = null, uint owner = ME, TileKind kind = TileKind.Field, int landlord = 0, int building = 0, TileOverlay overlay = TileOverlay.None, uint note = 0, TribeType biome = TribeType.Imperius) => new() {
    Index = (uint)((at.Y * SIZE) + at.X), Tile = new Tile(kind) { Owner = landlord, Building = building, Biome = biome }.Raw, Overlay = (byte)overlay, TroopNote = note,
    Troop = type is { } unit ? new TroopData { Type = unit, Player = owner, Hp = 10 }.Raw : 0u
  };

  private static TileUpdate City(Vector2I at, int owner = (int)ME, bool wall = false, bool capital = false, TroopType? guard = null, uint whose = ME) {
    var tile = new Tile(TileKind.Village) { Owner = owner, City = at.X + (at.Y * (int)SIZE) + 1 };
    tile.SetCustomData(new CityData { Owner = owner, Level = 1, Wall = wall, Capital = capital });
    var update = Tile(at, guard, whose);
    update.Tile = tile.Raw;
    return update;
  }

  /// <summary>As many places as somebody asks for, none next to another.</summary>
  private static Vector2I[] Places(int count) => [.. Enumerable.Range(0, count).Select(i => new Vector2I(1 + (i % 5 * 2), 1 + (i / 5 * 2)))];

  private static void ShouldCount(TribeType tribe, uint count, Func<Story, Story> what) => what(new Story(tribe)).Count().ShouldBe(count, $"{tribe}");

  [Fact]
  public void TestWhatHasToBeThereAtTheSameTime() {
    ShouldCount(TribeType.Imperius, 6, story => story.Begin([.. Places(6).Select(at => City(at)), City(new(9, 9), owner: 2)]));
    ShouldCount(TribeType.Imperius, 7, story => story.Begin([.. Places(7).Select(at => City(at))]).Then(City(new(1, 1), owner: 2)));
    ShouldCount(TribeType.Imperius, 6, story => story.Begin([.. Places(6).Select(at => City(at))]).Then(City(new(1, 1), owner: 2)).Then(City(new(9, 9))));

    ShouldCount(TribeType.Oumaji, 3, story => story.Begin(Tile(new(1, 1), TroopType.Rider), Tile(new(3, 1), TroopType.Knight), Tile(new(5, 1), TroopType.Warrior), Tile(new(7, 1), TroopType.Rider, OTHER), Tile(new(9, 1), TroopType.Rider)));
    ShouldCount(TribeType.Oumaji, 1, story => story.Begin(Tile(new(1, 1), TroopType.Rider)).Move(new(1, 1), new(2, 1), TroopType.Rider).Move(new(2, 1), new(3, 1), TroopType.Rider));

    ShouldCount(TribeType.Zebasi, 2, story => story.Begin([.. Places(2).Select(at => Tile(at, landlord: 1, building: (int)FieldTileBuilding.Farm)), Tile(new(9, 9), landlord: 2, building: (int)FieldTileBuilding.Farm), Tile(new(9, 7), landlord: 1, building: (int)FieldTileBuilding.Forge)]));

    // Walls, and water in front of them.
    ShouldCount(TribeType.Kickoo, 1, story => story.Begin(City(new(1, 1), wall: true), Tile(new(2, 2), kind: TileKind.Water), City(new(5, 5), wall: true), City(new(9, 9)), Tile(new(10, 10), kind: TileKind.Ocean)));

    ShouldCount(TribeType.Elyrion, 1, story => story.Begin(Tile(new(1, 1), TroopType.DragonEgg), Tile(new(3, 3), TroopType.BabyDragon)).Then(Tile(new(3, 3), TroopType.FireDragon)).Then(Tile(new(3, 3)), Tile(new(1, 1), TroopType.FireDragon)));

    // One long one, and not two that are together as long.
    static uint Tail(uint length) => new TroopNote { Tail = length }.Raw;
    ShouldCount(TribeType.Cymanti, 3, story => story.Begin(Tile(new(1, 1), TroopType.Centipede, note: Tail(3)), Tile(new(5, 5), TroopType.Centipede, note: Tail(2)), Tile(new(8, 8), TroopType.Centipede, OTHER, note: Tail(9))));
  }

  [Fact]
  public void TestHowMuchOfTheSquareIsCold() {
    var ice = Enumerable.Range(0, 60).Select(i => new Vector2I(i % (int)SIZE, i / (int)SIZE)).ToList();
    ShouldCount(TribeType.Polaris, 49, story => story.Begin([.. ice.Select((at, i) => i % 2 == 0 ? Tile(at, kind: TileKind.Water, overlay: TileOverlay.Ice) : Tile(at, biome: TribeType.Polaris)), Tile(new(9, 9), kind: TileKind.Ocean)]));
  }

  [Fact]
  public void TestADrySpotSpoilsEverything() {
    var (one, other) = (new Vector2I(4, 4), new Vector2I(4, 6));
    ShouldCount(TribeType.Aquarion, 0, story => story.Begin(City(new(3, 3)), City(new(7, 7)), Tile(one, landlord: 1), Tile(other, landlord: 1, kind: TileKind.Forest)).Then(Tile(one, landlord: 1, overlay: TileOverlay.Flooded)));
    ShouldCount(TribeType.Aquarion, 2, story => story.Begin(City(new(3, 3)), City(new(7, 7)), Tile(one, landlord: 1), Tile(new(8, 1), landlord: 2), Tile(new(5, 5), landlord: 1, kind: TileKind.Mountain)).Then(Tile(one, landlord: 1, overlay: TileOverlay.Flooded)));
  }

  [Fact]
  public void TestWhatAddsUpDuringAMatch() {
    ShouldCount(TribeType.XinXi, 3, story => story.Begin(Tile(new(1, 1), TroopType.Warrior, kind: TileKind.Mountain), Tile(new(8, 8), TroopType.Warrior, OTHER, kind: TileKind.Mountain))
      .Move(new(1, 1), new(2, 2), TroopType.Warrior, TileKind.Mountain).Move(new(2, 2), new(3, 3), TroopType.Warrior).Move(new(3, 3), new(4, 4), TroopType.Warrior, TileKind.Mountain).Move(new(4, 4), new(2, 2), TroopType.Warrior, TileKind.Mountain));

    static Story Build(Story story, uint who, BuildingType type) => story.Tell(ReplayEvent.Build, who, new(1, 1), default, [(uint)type]);
    ShouldCount(TribeType.Bardur, 2, story => Build(Build(Build(Build(story.Begin(), ME, BuildingType.Hunting), ME, BuildingType.Fruit), OTHER, BuildingType.Hunting), ME, BuildingType.Hunting));

    // Out of the woods, with an arrow, and for good.
    var (wood, field, target) = (new Vector2I(2, 2), new Vector2I(6, 2), new Vector2I(4, 2));
    ShouldCount(TribeType.Hoodrick, 1, story => story.Begin(Tile(wood, TroopType.Archer, kind: TileKind.Forest), Tile(field, TroopType.Archer), Tile(new(2, 6), TroopType.Warrior, kind: TileKind.Forest), Tile(target, TroopType.Warrior, OTHER))
      .Strike(ME, wood, target).Strike(ME, field, target, isDeadly: true).Strike(ME, wood, target, isDeadly: true).Strike(ME, new(2, 6), target, isDeadly: true));
  }

  [Fact]
  public void TestAKingAndAPawn() {
    static Story Take(TroopType piece, bool isCapital, uint from) => new Story(TribeType.Luxidoor).Begin(City(new(5, 5), owner: (int)from, capital: isCapital, guard: piece))
      .Tell(ReplayEvent.Capture, ME, new(5, 5), default, [from, 0], City(new(5, 5), guard: piece));
    Take(TroopType.Warrior, true, OTHER).Count().ShouldBe(1u);
    Take(TroopType.Knight, true, OTHER).Count().ShouldBe(0u);
    Take(TroopType.Warrior, false, OTHER).Count().ShouldBe(0u);
    Take(TroopType.Warrior, false, 0).Count().ShouldBe(0u, "Nobody was at home");
  }

  [Fact]
  public void TestOnlyWhatFallsInTheOwnTurnCounts() {
    var (me, you) = (new Vector2I(2, 2), new Vector2I(3, 3));
    var story = new Story(TribeType.Vengir).Begin(Tile(me, TroopType.Swordsman), Tile(you, TroopType.Warrior, OTHER));
    story.Strike(ME, me, you, isDeadly: true).Strike(ME, me, you, isDeadly: true).Strike(ME, me, you).Count().ShouldBe(2u);
    story.TurnOf(OTHER).Strike(ME, me, you, isDeadly: true).Count().ShouldBe(2u, "It ran into the sword by itself");
    story.TurnOf(ME).Strike(ME, me, you, isDeadly: true).Count().ShouldBe(2u, "The spring starts again with every turn");
    story.Strike(ME, me, you, isDeadly: true).Strike(ME, me, you, isDeadly: true).Count().ShouldBe(3u);
  }

  [Fact]
  public void TestTurnsWithoutAStep() {
    var pieces = Places(4);
    var story = new Story(TribeType.AiMo).Begin([.. pieces.Select(at => Tile(at, TroopType.Warrior))]);
    story.Round().Round().Round().Count().ShouldBe(3u);
    story.Move(pieces[0], new(2, 2), TroopType.Warrior).Round().Round().Count().ShouldBe(3u, "And from the beginning again");
    story.Round().Round().Round().Count().ShouldBe(4u);
    // What others do doesn't bother anybody.
    story.TurnOf(OTHER).Strike(OTHER, new(9, 9), new(2, 2)).TurnOf(ME).Round().Count().ShouldBe(6u);
    new Story(TribeType.AiMo).Begin([.. pieces.Take(3).Select(at => Tile(at, TroopType.Warrior))]).Round().Round().Count().ShouldBe(0u, "Without stones it isn't a garden");
  }

  [Fact]
  public void TestEveryTurnCountsOnce() {
    static Story Begin() => new Story(TribeType.AiMo).Begin([.. Places(4).Select(at => Tile(at, TroopType.Warrior))]);
    Begin().Round().Lay().Lay().Round().Count().ShouldBe(2u, "However often the board is laid in the middle of it");
    // The last one isn't followed by another.
    Begin().Round().End().Count().ShouldBe(2u);
    Begin().Round().TurnOf(OTHER).End().Count().ShouldBe(2u, "The last turn was somebody else's");
    Begin().Round().Move(new(1, 1), new(2, 2), TroopType.Warrior).End().Count().ShouldBe(1u);
  }

  [Fact]
  public void TestTheOneThatStaysShut() {
    var (one, two, enemy) = (new Vector2I(2, 2), new Vector2I(8, 8), new Vector2I(3, 3));
    var story = new Story(TribeType.Quetzali).Begin(Tile(one, TroopType.Defender), Tile(two, TroopType.Defender), Tile(enemy, TroopType.Warrior, OTHER));
    story.Strike(OTHER, enemy, one).Strike(OTHER, enemy, one).Strike(OTHER, enemy, two).Count().ShouldBe(2u);
    // It keeps its dents wherever it goes, and hitting somebody else doesn't count.
    story.Move(one, new(5, 5), TroopType.Defender).Strike(ME, new(5, 5), enemy).Strike(OTHER, enemy, new(5, 5)).Count().ShouldBe(3u);
    story.Tell(ReplayEvent.Fight, ME, new(5, 5), new(6, 6), [5, 0, KILLED | ADVANCED], Tile(new(5, 5)), Tile(new(6, 6), TroopType.Defender)).Strike(OTHER, enemy, new(6, 6)).Count().ShouldBe(4u);
    // The last blow is one too many, and whoever comes after it has none.
    story.Strike(OTHER, enemy, new(6, 6), isDeadly: true).Then(Tile(new(6, 6), TroopType.Defender)).Strike(OTHER, enemy, new(6, 6)).Count().ShouldBe(4u);
  }

  [Fact]
  public void TestWhoeverMakesRoomKeepsItsDents() {
    var (home, next, enemy) = (new Vector2I(4, 4), new Vector2I(5, 4), new Vector2I(4, 3));
    Story Begin(TroopType guard = TroopType.Defender) => new Story(TribeType.Quetzali).Begin(City(home, guard: guard), Tile(new(8, 8), TroopType.Defender), Tile(enemy, TroopType.Warrior, OTHER)).Strike(OTHER, enemy, home).Strike(OTHER, enemy, home);
    TileUpdate[] Pushed(TroopType guard = TroopType.Defender) => [City(home, guard: TroopType.Giant), Tile(next, guard)];

    // The one that was there goes on from where it was, and the giant from the beginning.
    foreach (var guard in (TroopType[])[TroopType.Defender, TroopType.Giant]) {
      Begin(guard).Give(home, 5, Pushed(guard)).Strike(OTHER, enemy, next).Count().ShouldBe(3u, $"{guard}");
      Begin(guard).Give(home, 5, Pushed(guard)).Strike(OTHER, enemy, home).Count().ShouldBe(2u, $"{guard}");
    }
    var late = Begin().Tell(ReplayEvent.Turn, OTHER, default, default, [1], Pushed());
    late.Strike(OTHER, enemy, home).Count().ShouldBe(2u, "It comes by itself at the end of the turn");
    late.Strike(OTHER, enemy, next).Count().ShouldBe(3u);
    Begin().Give(home, 5, City(home, guard: TroopType.Giant)).Strike(OTHER, enemy, home).Count().ShouldBe(2u, "There was no room left for it");
    // A city also gives things that nobody has to make room for, and trains somebody next to it.
    Begin().Give(home, 3).Strike(OTHER, enemy, home).Count().ShouldBe(3u);
    Begin().Tell(ReplayEvent.Train, ME, next, default, [(uint)TroopType.Defender], Tile(next, TroopType.Defender)).Strike(OTHER, enemy, home).Count().ShouldBe(3u);
    // Out of a ruin comes somebody who looks just like the one who has opened it.
    var ruin = new Vector2I(8, 8);
    new Story(TribeType.Quetzali).Begin(Tile(ruin, TroopType.Swordsman)).Strike(OTHER, new(9, 9), ruin).Strike(OTHER, new(9, 9), ruin)
      .Tell(ReplayEvent.Action, ME, ruin, default, [(uint)TileActionKind.ExamineRuin, 0], Tile(ruin, TroopType.Swordsman), Tile(new(7, 8), TroopType.Swordsman)).Strike(OTHER, new(9, 9), ruin).Count().ShouldBe(2u);
    // And after a treaty everybody goes home, however far it is.
    Begin().Strike(OTHER, enemy, new(8, 8)).Tell(ReplayEvent.Diplomacy, ME, default, default, [OTHER, 1, 1], City(home), Tile(new(1, 6), TroopType.Defender)).Strike(OTHER, enemy, new(1, 6)).Strike(OTHER, enemy, new(8, 8)).Count().ShouldBe(3u);
  }

  [Fact]
  public void TestEveryTribeHasAKeyOfItsOwn() {
    var tribes = Enum.GetValues<TribeType>();
    tribes.Select(Editions.KeyOf).Distinct().Count().ShouldBe(tribes.Length);
    foreach (var tribe in tribes) {
      Editions.TribeOf(Editions.KeyOf(tribe)).ShouldBe(tribe);
      Editions.KeyOf(tribe).ToString().ShouldBe($"{tribe}Key");
      KeyJudge.Enough(tribe).ShouldBeInRange(1u, 100u);
      new Kit().With(tribe, true).IsSpecial(tribe).ShouldBeTrue();
      tribes.Count(new Kit().With(tribe, true).IsSpecial).ShouldBe(1);
      new Kit { Special = ushort.MaxValue }.With(tribe, false).IsSpecial(tribe).ShouldBeFalse();
    }
    Enum.GetValues<Medal>().Count(Editions.IsKey).ShouldBe(tribes.Length);
    Editions.OpenedBy([Medal.Quack, Editions.KeyOf(TribeType.Bardur), Editions.KeyOf(TribeType.Luxidoor)]).ShouldBe((ushort)0x8002);
  }

  // Who gets one ---------------------------------------------------------------------------------------------------------------------

  private static CompletedMatchRecord Match(ulong id, TribeType tribe, uint secret, bool won = true, HouseRules house = HouseRules.None, uint turns = 22) =>
    new(id, 0, 0, 14, true, turns, won ? 1 : 2, 0, 1000, 14, [], [], [new(1, 1, "p1", (uint)tribe, 0, 1230, false), new(2, 0x8000_0002u, "Old Stump", 3, 0, 905, true)]) {
      Tale = new MatchTale { IsWhole = true, Players = [new PlayerTale { PlayerId = 1, Lost = 1 }, new PlayerTale { PlayerId = 2 }] }, Feats = new Dictionary<int, Feats> { [1] = new Feats(Secret: secret) }, House = house
    };

  private static bool GetsKey(CompletedMatchRecord match) => MedalJudge.Judge(match, match.Players[0], match.WinnerPlayerId == 1, default).Exists(Editions.IsKey);

  [Fact]
  public void TestAKeyIsForWhoeverHasDoneEnough() {
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      var enough = KeyJudge.Enough(tribe);
      MedalJudge.Judge(Match(1, tribe, enough), Match(1, tribe, enough).Players[0], true, default).Where(Editions.IsKey).ShouldBe([Editions.KeyOf(tribe)]);
      GetsKey(Match(1, tribe, enough - 1)).ShouldBeFalse($"{tribe}");
      GetsKey(Match(1, tribe, enough, won: false)).ShouldBe(tribe != TribeType.AiMo, $"{tribe}");
      GetsKey(Match(1, tribe, enough, house: HouseRules.FullPockets)).ShouldBeFalse();
      GetsKey(Match(1, tribe, enough, turns: 3)).ShouldBeFalse();
    }
  }

  [Fact]
  public void TestAKeyWaitsForItsBox() {
    using var db = new TempDatabase();
    using var store = new ServerStore(db.Path);
    store.Register("player_1", TestGames.PASSWORD);
    store.SaveState(new() { CompletedMatches = [Match(1, TribeType.Bardur, KeyJudge.Enough(TribeType.Bardur))] });
    store.GetMedals(1, 0, isLooking: true);
    var key = store.GetMedals(1, 0, isLooking: false).Medals.Single(medal => Editions.IsKey(medal.Medal));
    (key.Medal, key.IsNew).ShouldBe((Medal.BardurKey, true), "Whoever looks at the shelf hasn't opened the box");
    store.GetMedals(1, 0, false).Medals.Count(medal => medal.IsNew).ShouldBe(1);
    store.OpenBox(1, TribeType.Oumaji);
    store.GetMedals(1, 0, false).Medals.ShouldContain(medal => medal.IsNew, "That was another box");
    store.OpenBox(1, TribeType.Bardur);
    store.GetMedals(1, 0, false).Medals.ShouldAllBe(medal => !medal.IsNew);

    // Without the key nobody takes anything out of a box, whatever they say.
    var wish = new Kit { Paint = 3 }.With(TribeType.Bardur, true).With(TribeType.Cymanti, true);
    store.WithoutLocked(1, wish).ShouldBe(new Kit { Paint = 3 }.With(TribeType.Bardur, true));
    store.WithoutLocked(2, wish).ShouldBe(new Kit { Paint = 3 });
  }

  [Fact]
  public async Task TestTheServerMindsTheLocks() {
    using var db = new TempDatabase();
    var options = new JsonSerializerOptions { IncludeFields = true };
    var wish = new Kit { Symbol = CrestSymbol.Owl, Special = ushort.MaxValue };
    JsonSerializer.Deserialize<Kit>(JsonSerializer.Serialize(wish, options), options).ShouldBe(wish);
    JsonSerializer.Deserialize<Kit>("{\"Paint\":4}", options).Special.ShouldBe((ushort)0, "From before there were any boxes");

    var at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    string token;
    uint account;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.RegisterAsync("key_clara");
      (token, account) = (clara.Token, clara.AccountId);
      await clara.SendAsync(new SetKitPacket { Kit = wish, ChangedAt = at });
      await clara.RequestAsync<MedalsPacket>(new GetMedalsPacket());
    }
    using (var store = new ServerStore(db.Path)) {
      store.GetKit(account).Kit.ShouldBe(wish with { Special = 0 });
      CompletedMatchRecord Won(ulong id, TribeType tribe) => Match(id, tribe, 99) is var match ? match with { Players = [match.Players[0] with { AccountId = account }, match.Players[1]] } : match;
      store.SaveState(new() { CompletedMatches = [Won(9, TribeType.Zebasi), Won(10, TribeType.Bardur), Won(11, TribeType.Kickoo)] });
    }
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.ResumeAsync(token);
      async Task<List<Medal>> Waiting() => [.. (await clara.RequestAsync<MedalsPacket>(new GetMedalsPacket())).Medals.Where(medal => medal.IsNew).Select(medal => medal.Medal).Where(Editions.IsKey)];
      (await Waiting()).ShouldBe([Medal.BardurKey, Medal.KickooKey, Medal.ZebasiKey], ignoreOrder: true);
      await clara.SendAsync(new OpenBoxPacket { Tribe = (uint)TribeType.Zebasi });
      await clara.SendAsync(new OpenBoxPacket { Tribe = 99 });
      (await Waiting()).ShouldBe([Medal.BardurKey, Medal.KickooKey], ignoreOrder: true);
      // One box was opened while the line was down: all that gets here are the pieces.
      wish = wish.With(TribeType.Kickoo, false);
      await clara.SendAsync(new SetKitPacket { Kit = wish, ChangedAt = at + 1 });
      (await Waiting()).ShouldBe([Medal.KickooKey]);
    }
    using (var store = new ServerStore(db.Path)) store.GetKit(account).Kit.ShouldBe((wish with { Special = 0 }).With(TribeType.Zebasi, true).With(TribeType.Bardur, true));
  }

  /// <summary>In a match that has really been played, the recording and the match itself have to agree.</summary>
  [Fact]
  public async Task TestARealMatchCountsTheSame() {
    var lobby = new LobbyData { Id = 5, MaxPlayers = 3, WorldSize = 14, GameMode = (uint)GameMode.Perfection };
    foreach (var tribe in (TribeType[])[TribeType.Imperius, TribeType.Yadakk, TribeType.Bardur])
      lobby.Players.Add(new LobbyPlayerData { PlayerId = (uint)tribe + 1, Name = $"{tribe}", Tribe = (uint)tribe, Ready = true, IsBot = true, BotDifficulty = 3 });
    var session = await new GameManager().CreateGameAsync(lobby, GameData.LoadEmbedded(), 4, turns: 16);
    var game = session.Game;
    game.Random = new Random(4);
    var (cities, hunts) = (0L, 0u);
    var rome = game.Players.Single(player => player.Tribe == TribeType.Imperius).Id;
    var north = game.Players.Single(player => player.Tribe == TribeType.Bardur).Id;
    while (!game.Over) {
      var (player, context) = (game.CurrentPlayer, new BotTurnContext((int)game.Turn));
      while (!game.Over && game.CurrentPlayer == player) {
        var step = BotBrain.ExecuteNextStep(session, player, context);
        var update = session.TakeUpdate();
        var news = step.BuildBroadcastPacket?.Invoke(0, update);
        if (news is BuildingBuiltPacket built && built.PlayerId == north && built.Building == (uint)BuildingType.Hunting) hunts++;
        session.Record(news, update);
        cities = Math.Max(cities, game.OwnedCities(rome));
      }
    }
    session.RecordEnd(session.TakeUpdate());
    var record = session.BuildCompletedMatchRecord(1);
    var replay = Replay.Read(new MatchReplayPacket { GridSize = record.GridSize, StaticTerrain = record.StaticTerrain, CompressedFrames = record.CompressedFrames, Players = [.. game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe })] });
    KeyJudge.Count(game, replay, rome).ShouldBe((uint)cities);
    KeyJudge.Count(game, replay, north).ShouldBe(hunts);
    hunts.ShouldBeGreaterThan(0u);
    var road = game.Players.Single(player => player.Tribe == TribeType.Yadakk).Id;
    KeyJudge.Count(game, null, road).ShouldBe((uint)TradeNetwork.CitiesOf(game, road).Count);
    KeyJudge.Count(game, null, rome).ShouldBe(0u, "Nobody has written anything down");
    KeyJudge.Count(game, replay, 99).ShouldBe(0u);
  }
}
