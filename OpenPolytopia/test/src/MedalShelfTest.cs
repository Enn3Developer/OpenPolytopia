namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>The medals after the match: what there is to say about them, the shelf where they hang, and what the lobby knows of the past.</summary>
public class MedalShelfTest(Node testScene) : TestClass(testScene) {
  private const uint ME = 1, DARIO = 2;
  private const float STEP = 1f / 60f;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

  private static MedalEntry Earned(Medal medal, bool isNew = false) =>
    new() { Medal = medal, AccountId = ME, GameId = 5, Match = "Whale, Whale, Whale", EarnedAtUnixMs = 1_766_485_800_000, IsNew = isNew };

  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));

  // What there is to say ------------------------------------------------------------------------------------------------

  [Test]
  public void TestEveryMedalHasItsWordsAndItsModel() {
    MedalCatalog.All.Select(sheet => sheet.Medal).ShouldBe(Enum.GetValues<Medal>().Where(medal => !Editions.IsKey(medal)), "They hang in this order");
    MedalCatalog.All.Select(sheet => sheet.Name).ShouldBeUnique();
    foreach (var sheet in MedalCatalog.All) {
      foreach (var model in (string[])[sheet.Model, $"medals/strap_{sheet.Ribbon}", $"medals/tip_{sheet.Ribbon}"]) ResourceLoader.Exists($"res://assets/models/{model}.glb").ShouldBeTrue(model);
      sheet.Words.ShouldNotBeEmpty();
      (sheet.Hint.Length > 0).ShouldBe(!MedalRules.IsSecret(sheet.Medal), $"Nobody tells how to earn a secret, not even here: {sheet.Name}");
    }
  }

  /// <summary>The rules are in one place and the hints in another: nobody has to work for thirty units and get nothing.</summary>
  [Test]
  public void TestTheHintsTellTheTruth() {
    var numbers = new Dictionary<uint, string> { [5] = "five", [7] = "seven", [15] = "fifteen", [30] = "thirty", [50] = "fifty" };
    foreach (var (medal, number) in ((Medal, uint)[])[
      (Medal.ChoppingBoard, MedalRules.MANY_KILLS), (Medal.FriendsInHighPlaces, MedalRules.MANY_GIANTS), (Medal.HomeByDinner, MedalRules.DINNER_TURN), (Medal.NotAScratch, MedalRules.A_REAL_WAR),
      (Medal.NobodyGotHurt, MedalRules.LONG_PEACE), (Medal.SevenDayItch, MedalRules.DAYS_IN_A_ROW), (Medal.PartOfTheFurniture, MedalRules.MANY_MATCHES)
    ]) MedalCatalog.Of(medal).Hint.ShouldContain(numbers[number]);
  }

  // The ribbon ----------------------------------------------------------------------------------------------------------

  [Test]
  public void TestARibbonSwingsUntilItHangsStill() {
    foreach (var (pieces, ribbon) in ((int, float)[])[(1, 0.18f), (16, 1.4f)]) {
      var dangle = new Dangle(pieces, ribbon, 0.25f) { Hook = new Vector2(0.4f, 2f) };
      dangle.Rest();
      dangle.IsStill.ShouldBeTrue();
      dangle.Tilt(20f);
      dangle.Push(1f, 200f);
      var (time, right, left) = (0f, 0f, 0f);
      while (dangle.Advance(STEP) && time < 30f) {
        time += STEP;
        (left, right) = (Mathf.Min(left, dangle.Ring.X - dangle.Hook.X), Mathf.Max(right, dangle.Ring.X - dangle.Hook.X));
        dangle.Ring.DistanceTo(dangle.Hook).ShouldBeLessThan(ribbon * 1.03f, "It's a ribbon and not a rubber band");
      }
      time.ShouldBeInRange(0.8f, 15f);
      left.ShouldBeLessThan(-0.05f * ribbon, "It goes past the middle");
      right.ShouldBeGreaterThan(0.05f * ribbon);
      (dangle.Ring - dangle.Hook).DistanceTo(new Vector2(0f, -ribbon)).ShouldBeLessThan(0.001f, $"{pieces} pieces");
      dangle.Turn.ShouldBe(0f);
    }
  }

  [Test]
  public void TestTheSameSwingWithAnyNumberOfFrames() {
    Vector2 After(float step) {
      var dangle = new Dangle(8, 1f, 0.25f);
      dangle.Tilt(15f);
      for (var left = 0.5f; left > 0.0001f; left -= step) dangle.Advance(step);
      return dangle.Ring;
    }
    After(1f / 20f).DistanceTo(After(1f / 100f)).ShouldBeLessThan(0.02f);
  }

  // The shelf -----------------------------------------------------------------------------------------------------------

  private void WithShelf(Action<MedalShelf, Func<Medal, MedalShelf.Spot>> test) {
    var shelf = new MedalShelf { Size = new Vector2(840f, 234f) };
    TestScene.AddChild(shelf);
    try { test(shelf, medal => shelf.GetChildren().OfType<MedalShelf.Spot>().Single(spot => spot.Medal == medal)); }
    finally { shelf.QueueFree(); }
  }

  [Test]
  public void TestNewMedalsFallOnTheirPegOneAtATime() => WithShelf((shelf, spot) => {
    shelf.Show(new MedalsPacket { Medals = [Earned(Medal.OutOfTheBox), Earned(Medal.Quack, isNew: true), Earned(Medal.HomeByDinner, isNew: true)], Matches = 3 });
    (shelf.Count, shelf.IsBusy, shelf.IsProcessing()).ShouldBe((3, true, true));
    spot(Medal.OutOfTheBox).TooltipText.ShouldBe("Out of the Box\nThe lid is off, the pieces are out, and you saw it through. Pull up a chair.\n23 December 2025, in \"Whale, Whale, Whale\"");
    spot(Medal.HomeByDinner).TooltipText.ShouldContain("within fifteen turns", Case.Sensitive, "It isn't there yet");
    spot(Medal.Quack).TooltipText.ShouldStartWith("A secret");

    var landings = new List<float>();
    var time = 0f;
    for (; shelf.IsProcessing() && time < 20f; time += STEP) {
      shelf.Advance(STEP);
      var landed = ((Medal[])[Medal.Quack, Medal.HomeByDinner]).Count(medal => spot(medal).TooltipText.Contains("Whale", StringComparison.Ordinal));
      while (landings.Count < landed) landings.Add(time);
    }
    (shelf.IsBusy, shelf.IsProcessing()).ShouldBe((false, false), "Nothing is drawn when nothing moves");
    time.ShouldBeLessThan(12f);
    landings.Count.ShouldBe(2);
    (landings[1] - landings[0]).ShouldBeGreaterThan(0.4f);
    spot(Medal.Quack).TooltipText.ShouldStartWith("Quack\n");

    // The next time nothing happens.
    shelf.Show(new MedalsPacket { Medals = [Earned(Medal.OutOfTheBox), Earned(Medal.Quack), Earned(Medal.HomeByDinner)] });
    (shelf.Count, shelf.IsBusy, shelf.IsProcessing()).ShouldBe((3, false, false));
  });

  [Test]
  public void TestTheMissingOnesTellHowAndHowFar() => WithShelf((shelf, spot) => {
    shelf.Show(new MedalsPacket { Matches = 12, Streak = 3, Tribes = [new TribeWins { Tribe = 1, Wins = 2 }, new TribeWins { Tribe = 4, Wins = 1 }] });
    shelf.Count.ShouldBe(0);
    foreach (var medal in MedalCatalog.All.Select(sheet => sheet.Medal)) {
      if (MedalRules.IsSecret(medal)) spot(medal).TooltipText.ShouldNotContain(MedalCatalog.Of(medal).Name);
      else spot(medal).TooltipText.ShouldStartWith($"{MedalCatalog.Of(medal).Name}\n{MedalCatalog.Of(medal).Hint}");
    }
    spot(Medal.PartOfTheFurniture).TooltipText.ShouldEndWith("\n12 of 50 so far");
    spot(Medal.SevenDayItch).TooltipText.ShouldEndWith("\n3 days so far");
    spot(Medal.IdentityCrisis).TooltipText.ShouldEndWith($"\n2 of {Enum.GetValues<TribeType>().Length} so far");
  });

  [Test]
  public void TestEveryPegIsOnTheShelf() => WithShelf((shelf, spot) => {
    foreach (var width in (float[])[620f, 840f, 1200f]) {
      shelf.Size = new Vector2(width, 234f);
      var spots = MedalCatalog.All.Select(sheet => new Rect2(spot(sheet.Medal).Position, spot(sheet.Medal).Size)).ToList();
      foreach (var place in spots) new Rect2(Vector2.Zero, shelf.Size).Grow(1f).Encloses(place).ShouldBeTrue($"{width}: {place}");
      for (var i = 0; i < spots.Count; i++) spots.Skip(i + 1).ShouldAllBe(other => !other.Grow(-2f).Intersects(spots[i]), "The pointer has to know which one it's on");
    }
  });

  [Test]
  public void TestSomebodyElseHasAnotherShelf() => WithShelf((shelf, spot) => {
    shelf.Show(new MedalsPacket { Medals = [Earned(Medal.OutOfTheBox), Earned(Medal.Quack, isNew: true)] });
    shelf.Show(new MedalsPacket());
    (shelf.Count, shelf.IsBusy).ShouldBe((0, false));
    spot(Medal.OutOfTheBox).TooltipText.ShouldNotContain("Whale");
  });

  // The lobby -----------------------------------------------------------------------------------------------------------

  [Test]
  public void TestTheTribesOneHasWonWithHaveAPin() {
    var picker = new TribePicker();
    TestScene.AddChild(picker);
    try {
      picker.Open([TribeType.Bardur, TribeType.Kickoo, TribeType.Vengir, TribeType.Imperius], TribeType.Imperius, Colors.Blue, tribe => tribe == TribeType.Vengir ? "Clara" : null, wins: tribe => tribe switch { TribeType.Bardur => 3, TribeType.Kickoo => 1, TribeType.Vengir => 9, _ => 0 });
      Button Card(string name) => All<Button>(picker).Single(card => All<Label>(card).Any(label => label.Text == name));
      Card("Bardur").TooltipText.ShouldBe("Won 3 times");
      Card("Kickoo").TooltipText.ShouldBe("Won once");
      Card("Vengir").TooltipText.ShouldBe("Clara");
      Card("Imperius").TooltipText.ShouldBeEmpty();
      int Pictures(string name) => All<TextureRect>(Card(name)).Count();
      Pictures("Bardur").ShouldBe(Pictures("Imperius") + 1);
    }
    finally { picker.QueueFree(); }
  }

  /// <summary>A lobby that is connected to a server, with nothing in it.</summary>
  private async Task WithLobby(Func<NetworkNode, Lobby, FakeServer, Task> test) {
    using var server = new FakeServer();
    var profiles = Profiles.FilePath;
    Profiles.FilePath = "user://medal_test.cfg";
    var host = new Node3D();
    var network = new NetworkNode { AutoConnect = false };
    TestScene.AddChild(host);
    try {
      host.AddChild(network);
      network.ConnectTo(server.Address);
      network.Login("Clara", "wooden-meeple-42");
      await Until(() => network.Authenticated, "The server lets everybody in");
      var lobby = new Lobby();
      host.AddChild(lobby);
      await test(network, lobby, server);
    }
    finally {
      network.Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      DirAccess.RemoveAbsolute(Profiles.FilePath);
      Profiles.FilePath = profiles;
    }
  }

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
  private async Task<T> Expect<T>(FakeServer server) where T : class, IPacket {
    T? packet = null;
    await Until(() => (packet = server.Take<T>()) != null, $"Nobody has sent a {typeof(T).Name}");
    return packet!;
  }

  [Test, Timeout(40_000)]
  public async Task TestNewMedalsWaitForSomebodyToLook() => await WithLobby(async (_, lobby, server) => {
    var (shelf, dot) = (All<MedalShelf>(lobby).Single(), (Control)typeof(Lobby).GetField("_newMedals", ANY)!.GetValue(lobby)!);
    MedalsPacket Shelf(bool isNew) => new() { Medals = [Earned(Medal.OutOfTheBox), Earned(Medal.Quack, isNew)], Matches = 1 };
    (await Expect<GetMedalsPacket>(server)).Looking.ShouldBeFalse();
    await server.SendAsync(Shelf(isNew: true));
    await Until(() => shelf.Count == 1, "The one that was there already hangs there");
    (dot.Visible, shelf.IsBusy).ShouldBe((true, false), "The new one doesn't come down while nobody looks");

    while (server.Take<GetMedalsPacket>() != null) { }
    All<Button>(lobby).Single(button => button.Text == "Profile & History").EmitSignal(BaseButton.SignalName.Pressed);
    (await Expect<GetMedalsPacket>(server)).Looking.ShouldBeTrue();
    await server.SendAsync(Shelf(isNew: true));
    await Until(() => shelf.Count == 2, "Now it does");
    (dot.Visible, shelf.IsBusy).ShouldBe((false, true));
    All<Label>(lobby).ShouldContain(label => label.Text == $"2 / {MedalCatalog.All.Count}");
  });

  /// <summary>Whoever sits down at the same computer has a shelf and keys of their own.</summary>
  [Test, Timeout(40_000)]
  public async Task TestSomebodyElsesKeysAreNoneOfMyBusiness() => await WithLobby(async (network, _, server) => {
    await Expect<GetMedalsPacket>(server);
    await server.SendAsync(new MedalsPacket { Medals = [Earned(Editions.KeyOf(TribeType.Bardur), isNew: true)], Matches = 1 });
    await Until(() => WorkbenchWindow.HasNews(network.Medals), "Something is knocking on her workbench");
    while (server.Take<GetMedalsPacket>() != null) { }
    await server.SendAsync(new SatDownPacket { GameId = 0, AccountId = DARIO, Name = "Dario" });
    await Expect<GetMedalsPacket>(server);
    network.Medals.ShouldBeNull("And not on his");
    await server.SendAsync(new MedalsPacket { Matches = 3 });
    await Until(() => network.Medals != null, "He has a shelf, too");
    // Nobody has changed places: there is nothing to forget.
    await server.SendAsync(new SatDownPacket { GameId = 0, AccountId = DARIO, Name = "Dario" });
    await server.SendAsync(new HeadToHeadPacket { Versus = [new HeadToHead { AccountId = ME, Won = 1, Lost = 2 }] });
    await Until(() => network.Against(ME) != null, "The last thing that has come in");
    network.Medals!.Matches.ShouldBe(3u);
    server.Take<GetMedalsPacket>().ShouldBeNull();
  });

  [Test, Timeout(40_000)]
  public async Task TestATableRemembersWhoBeatsWhom() => await WithLobby(async (_, lobby, server) => {
    var table = new LobbyData { Id = 7, Name = "The League of Sore Winners", MaxPlayers = 3, WorldSize = 14 };
    table.Players.Add(new LobbyPlayerData { PlayerId = ME, Name = "Clara", Online = true, Tribe = 1 });
    table.Players.Add(new LobbyPlayerData { PlayerId = DARIO, Name = "Dario", Online = true, Tribe = 2 });
    table.Players.Add(new LobbyPlayerData { PlayerId = 0x8000_0001u, Name = "Tim Burr", Online = true, IsBot = true, BotDifficulty = 2, Tribe = 3 });
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = table });
    await server.SendAsync(new JoinLobbyResponsePacket { LobbyId = 7 });
    (await Expect<GetHeadToHeadPacket>(server)).AccountIds.ShouldBe([DARIO], "Nobody counts against themselves, or against bots");
    await server.SendAsync(new HeadToHeadPacket { Versus = [new HeadToHead { AccountId = DARIO, Won = 3, Lost = 5 }] });
    await Until(() => All<PanelContainer>(lobby).Any(seat => seat.TooltipText.EndsWith("\nSo far you've won 3, and Dario 5", StringComparison.Ordinal)), "His seat tells it");
    server.Take<GetHeadToHeadPacket>().ShouldBeNull("Once is enough");
  });

  [Test, Timeout(40_000)]
  public async Task TestTheMatchOfTheDayIsKnownInTheNextScene() => await WithLobby(async (network, _, server) => {
    await server.SendAsync(new DailyPacket { Day = 739_000, GameId = 77, Name = "Two Dragons and One Arrow", Turns = 20, WorldSize = 14 });
    await Until(() => network.Daily != null, "It has arrived");
    // The board has a node of its own, and has to know that there is no rematch.
    var next = new NetworkNode { AutoConnect = false };
    network.GetParent().AddChild(next);
    next.Daily.ShouldNotBeNull().GameId.ShouldBe(77ul);
    network.Leave();
    next.Daily.ShouldBeNull("Another server has another one");
  });
}
