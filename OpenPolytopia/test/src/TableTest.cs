namespace OpenPolytopia;

using System;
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

/// <summary>The table where a match is prepared: what everybody sees of it, and what every click asks the server for.</summary>
public class TableTest(Node testScene) : TestClass(testScene) {
  private const uint ME = 1, DARIO = 2, BOT = 0x8000_0001u;
  private const ulong TABLE = 7;
  private const string NAME = "We Come in Pieces", OTHER_NAME = "The League of Sore Winners";
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

  private static LobbyPlayerData Person(uint id, bool ready = false, bool online = true, byte team = 0) =>
    new() { PlayerId = id, Name = id == ME ? "Clara" : id == DARIO ? "Dario" : $"p{id}", Ready = ready, Online = online, TeamId = team, Tribe = id % 5 };
  private static LobbyPlayerData Bot(byte difficulty = 2, byte team = 0) =>
    new() { PlayerId = BOT, Name = "Bot (Normal)", Ready = true, Online = true, IsBot = true, BotDifficulty = difficulty, TeamId = team, Tribe = 3 };
  private static LobbyData Table(params LobbyPlayerData[] players) => new() { Id = TABLE, Name = NAME, MaxPlayers = 4, WorldSize = 14, TimerMode = 0, Players = [.. players] };

  /// <summary>A lobby that is connected to a server, with nothing in it.</summary>
  private async Task WithLobby(Func<LobbyScreen, FakeServer, Task> test) {
    using var server = new FakeServer();
    var (settings, profiles) = (Settings.Instance!, Profiles.FilePath);
    var (rules, bots) = (settings.Table, settings.BotDifficulty);
    Profiles.FilePath = "user://table_test.cfg";
    var host = new Node3D();
    var network = new NetworkNode { AutoConnect = false };
    TestScene.AddChild(host);
    try {
      host.AddChild(network);
      network.ConnectTo(server.Address);
      network.Login("Clara", "wooden-meeple-42");
      await Until(() => network.Authenticated, "The server lets everybody in");
      var lobby = new LobbyScreen();
      host.AddChild(lobby);
      await test(lobby, server);
    }
    finally {
      network.Leave();
      foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
      host.QueueFree();
      DirAccess.RemoveAbsolute(Profiles.FilePath);
      Profiles.FilePath = profiles;
      settings.KeepTable(new ChangeLobbyPacket {
        MapType = rules.MapType, WorldSize = rules.WorldSize, MaxPlayers = rules.MaxPlayers, GameMode = rules.GameMode, TimerMode = rules.TimerMode,
        TribeDraftMode = rules.TribeDraftMode, Teams = rules.Teams, FogEnabled = rules.FogEnabled, AllowSpectators = rules.AllowSpectators,
      });
      settings.BotDifficulty = bots;
    }
  }

  private Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
  private async Task<T> Expect<T>(FakeServer server) where T : class, IPacket {
    T? packet = null;
    await Until(() => (packet = server.Take<T>()) != null, $"Nobody has sent a {typeof(T).Name}");
    return packet!;
  }

  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static IEnumerable<Button> Buttons(Node root, string text) => All<Button>(root).Where(b => b.IsVisibleInTree() && (b.Text == text || b.TooltipText == text));
  private static void Press(Node root, string text, int which = 0) {
    var button = Buttons(root, text).ElementAt(which);
    button.Disabled.ShouldBeFalse(text);
    if (button.ToggleMode) button.ButtonPressed = !button.ButtonPressed;
    else button.EmitSignal(BaseButton.SignalName.Pressed);
  }
  private static bool Says(Node root, string words) => All<Label>(root).Any(label => label.IsVisibleInTree() && label.Text == words);
  private static void Choose(Node root, string option) {
    var choice = All<OptionButton>(root).First(o => o.IsVisibleInTree() && Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i) == option));
    var index = Enumerable.Range(0, choice.ItemCount).First(i => choice.GetItemText(i) == option);
    choice.Select(index);
    choice.EmitSignal(OptionButton.SignalName.ItemSelected, index);
  }

  private async Task Sit(LobbyScreen lobby, FakeServer server, LobbyData table) {
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = table });
    await server.SendAsync(new JoinLobbyResponsePacket { LobbyId = TABLE });
    await Until(() => Buttons(lobby, "Leave the table").Any(), "The table opens as soon as there is a seat at it");
  }
  private async Task Change(LobbyScreen lobby, FakeServer server, LobbyData table, string words) {
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = table });
    await Until(() => Says(lobby, words), $"It should say: {words}");
  }

  /// <summary>The workbench is where people are when they feel like painting: next to their portrait, and on their own chair.</summary>
  [Test, Timeout(40_000)]
  public async Task TestThePaintIsWithinReach() => await WithLobby(async (lobby, server) => {
    var bench = All<WorkbenchWindow>(lobby).Single();
    void PaintAndGo(string words) {
      Press(lobby, words);
      bench.Shown.ShouldBeTrue();
      bench.Close();
    }
    PaintAndGo(WorkbenchWindow.INVITATION);
    var side = (Control)typeof(LobbyScreen).GetField("_side", ANY)!.GetValue(lobby)!;
    side.GetCombinedMinimumSize().X.ShouldBe(side.CustomMinimumSize.X, "Everything about the player fits into its column");
    await Sit(lobby, server, Table(Person(ME), Person(DARIO), Bot()));
    side.IsVisibleInTree().ShouldBeFalse();
    PaintAndGo(WorkbenchWindow.INVITATION);
    var crowd = Table(Person(ME), Person(DARIO));
    crowd.MaxPlayers = 12;
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = crowd });
    await Until(() => Buttons(lobby, "Paint").Any(), "There is less room on a small chair");
    PaintAndGo("Paint");
  });

  [Test, Timeout(40_000)]
  public async Task TestTheHostChangesEverythingWhereItIs() => await WithLobby(async (lobby, server) => {
    Settings.Instance!.BotDifficulty = 3;
    Press(lobby, "New match");
    var first = await Expect<CreateLobbyPacket>(server);
    LobbyRules.IsValidLobby(first.MaxPlayers, first.WorldSize).ShouldBeTrue();
    await Sit(lobby, server, Table(Person(ME)));
    Says(lobby, NAME).ShouldBeTrue();
    Says(lobby, "Add a bot, or wait for somebody to sit down").ShouldBeTrue();
    Buttons(lobby, "Start match").Single().Disabled.ShouldBeTrue();

    Buttons(lobby, "+ Add Bot").Count().ShouldBe(3, "One for every free seat");
    Press(lobby, "+ Add Bot");
    (await Expect<AddBotPacket>(server)).Difficulty.ShouldBe((byte)3, "Like the last one");
    await Change(lobby, server, Table(Person(ME), Person(DARIO), Bot()), "Waiting for Dario");

    // The seats.
    Press(lobby, "+ Add Seat");
    var rules = await Expect<ChangeLobbyPacket>(server);
    (rules.LobbyId, rules.MaxPlayers, rules.WorldSize, rules.MapType).ShouldBe((TABLE, 5u, 14u, 0u));
    // Whoever clicks fast is ahead of the server, and every click counts.
    Press(lobby, "+ Add Seat");
    (await Expect<ChangeLobbyPacket>(server)).MaxPlayers.ShouldBe(6u);
    Press(lobby, "Take this seat away");
    (await Expect<ChangeLobbyPacket>(server)).MaxPlayers.ShouldBe(5u);
    for (var i = 0; i < 3; i++) await server.SendAsync(new HostActionResponsePacket { LobbyId = TABLE });
    await Until(() => (int)typeof(LobbyScreen).GetField("_unanswered", ANY)!.GetValue(lobby)! == 0, "Everything has been answered");
    Press(lobby, "Take this seat away");
    (await Expect<ChangeLobbyPacket>(server)).MaxPlayers.ShouldBe(3u, "The table still has four of them");
    Choose(lobby, "Crazy");
    var seat = await Expect<ChangeSeatPacket>(server);
    (seat.PlayerId, seat.BotDifficulty, seat.Tribe, seat.TeamId).ShouldBe((BOT, (byte)4, 3u, (byte)0));
    Press(lobby, "Take the bot away");
    (await Expect<EmptySeatPacket>(server)).PlayerId.ShouldBe(BOT);
    Press(lobby, "Give this seat to somebody else");
    server.Take<EmptySeatPacket>().ShouldBeNull("People deserve a second thought");
    Press(lobby, "Free the seat");
    (await Expect<EmptySeatPacket>(server)).PlayerId.ShouldBe(DARIO);

    // The match.
    Choose(lobby, "Lakes");
    (await Expect<ChangeLobbyPacket>(server)).MapType.ShouldBe(2u);
    Choose(lobby, "Two");
    (await Expect<ChangeLobbyPacket>(server)).Teams.ShouldBe((byte)2);
    // The next table starts from what has been chosen for this one.
    Settings.Instance!.Table.Teams.ShouldBe((byte)2);

    await Change(lobby, server, Table(Person(ME), Person(DARIO, ready: true), Bot()), "Everybody is ready. The free seats stay empty");
    Press(lobby, "Start match");
    (await Expect<StartLobbyPacket>(server)).LobbyId.ShouldBe(TABLE);
  });

  /// <summary>Whether the game has kept something to itself: what it sends after that has arrived already.</summary>
  private async Task<bool> Nobody<T>(FakeServer server) where T : class, IPacket {
    NetworkNode.Instance!.SendChatMessage(0, "So far");
    await Expect<ChatMessagePacket>(server);
    return server.Take<T>() == null;
  }

  /// <summary>The server takes a moment to answer. Whoever presses once more in the meantime doesn't want everything twice.</summary>
  [Test, Timeout(40_000)]
  public async Task TestOnceIsEnough() => await WithLobby(async (lobby, server) => {
    Press(lobby, "New match");
    Press(lobby, "New match");
    await Expect<CreateLobbyPacket>(server);
    (await Nobody<CreateLobbyPacket>(server)).ShouldBeTrue("Two tables are one too many");
    await Sit(lobby, server, Table(Person(ME)));

    Press(lobby, "+ Add Bot");
    Buttons(lobby, "+ Add Bot").First().Disabled.ShouldBeTrue();
    await Expect<AddBotPacket>(server);
    // The answer is no: now it can be tried again.
    await server.SendAsync(new BotActionResponsePacket { LobbyId = TABLE, Result = LobbyActionResult.NoRoom });
    await Until(() => !Buttons(lobby, "+ Add Bot").First().Disabled, "Nobody can try again");

    await Change(lobby, server, Table(Person(ME), Bot()), "Everybody is ready. The free seats stay empty");
    Press(lobby, "Start match");
    Buttons(lobby, "Start match").Single().Disabled.ShouldBeTrue();
    await Expect<StartLobbyPacket>(server);
    // Somebody else's news don't bring it back.
    await Change(lobby, server, Table(Person(ME), Person(DARIO, ready: true), Bot()), "Everybody is ready. The free seats stay empty");
    Buttons(lobby, "Start match").Single().Disabled.ShouldBeTrue();
    await server.SendAsync(new HostActionResponsePacket { LobbyId = TABLE, Result = LobbyActionResult.NotEverybodyReady });
    await Until(() => !Buttons(lobby, "Start match").Single().Disabled, "The match can't be started any more");
  });

  /// <summary>Whoever changes their mind is faster than the server. What it says about a moment ago doesn't press any buttons.</summary>
  [Test, Timeout(40_000)]
  public async Task TestReadyDoesNotBounce() => await WithLobby(async (lobby, server) => {
    async Task AnswerAsync(bool ready) {
      await server.SendAsync(new SetReadyResponsePacket { LobbyId = TABLE });
      await server.SendAsync(new LobbyUpdatedPacket { Lobby = Table(Person(DARIO), Person(ME, ready), Bot()) });
    }
    await Sit(lobby, server, Table(Person(DARIO), Person(ME), Bot()));
    var button = Buttons(lobby, "I'm ready").Single();
    Press(lobby, "I'm ready");
    button.Text.ShouldBe("Ready!", "Nobody has to wait for that");
    Press(lobby, "Ready!");
    (await Expect<SetReadyPacket>(server)).Ready.ShouldBeTrue();
    (await Expect<SetReadyPacket>(server)).Ready.ShouldBeFalse();
    var seen = new List<bool>();
    button.Toggled += seen.Add;
    await AnswerAsync(true);
    await Until(() => Says(lobby, "Waiting for Dario to start"), "He sees it");
    (button.Text, button.ButtonPressed).ShouldBe(("I'm ready", false), "That was a moment ago");
    await AnswerAsync(false);
    await Until(() => Says(lobby, "Press the button when you are ready"), "And now this");
    (button.Text, button.ButtonPressed, seen.Count).ShouldBe(("I'm ready", false, 0));
    // From now on the server is right again.
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = Table(Person(DARIO), Person(ME, true), Bot()) });
    await Until(() => button.Text == "Ready!", "Nobody listens to it any more");
  });

  /// <summary>Lists are laid out again when something changes. Whatever somebody has their finger on stays there until they lift it.</summary>
  [Test, Timeout(40_000)]
  public async Task TestNothingMovesBelowAFinger() => await WithLobby(async (lobby, server) => {
    void Finger(bool down) {
      Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = new Vector2(-90f, -90f), GlobalPosition = new Vector2(-90f, -90f) });
      Input.FlushBufferedEvents();
    }
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = Table(Person(DARIO)) });
    await Until(() => Buttons(lobby, "Join").Any(), "There is a table");
    var join = Buttons(lobby, "Join").Single();
    typeof(NetworkNode).GetField("LONGEST_CLICK", ANY).ShouldNotBeNull();
    Finger(down: true);
    try {
      await server.SendAsync(new LobbyUpdatedPacket { Lobby = Table(Person(DARIO), Bot()) });
      await Until(() => NetworkNode.Instance!.Lobbies.Single().PlayersCount == 2, "The game knows about it");
      GodotObject.IsInstanceValid(join).ShouldBeTrue();
      join.IsVisibleInTree().ShouldBeTrue("It would be gone when the finger comes up");
    }
    finally { Finger(down: false); }
    await Until(() => Says(lobby, "2/4"), "Now everybody can see it");
  });

  [Test, Timeout(40_000)]
  public async Task TestTheOthersSeeTheRulesAndSayWhenTheyAreReady() => await WithLobby(async (lobby, server) => {
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = Table(Person(DARIO)) });
    await Until(() => Says(lobby, NAME), "Every table has a name");
    Says(lobby, "Dario's table. Continents 14×14, Might, live").ShouldBeTrue("It's still good to know whose it is");
    Press(lobby, "Join");
    (await Expect<JoinLobbyPacket>(server)).LobbyId.ShouldBe(TABLE);
    await Sit(lobby, server, Table(Person(DARIO), Person(ME), Bot()));
    Says(lobby, "Press the button when you are ready").ShouldBeTrue();
    foreach (var forHosts in (string[])["+ Add Bot", "+ Add Seat", "Start match", "Take the bot away", "Give this seat to somebody else", "Roll another name"]) Buttons(lobby, forHosts).ShouldBeEmpty(forHosts);
    All<OptionButton>(lobby).ShouldAllBe(choice => !choice.IsVisibleInTree());
    Says(lobby, "Continents 14×14").ShouldBeTrue();
    Says(lobby, "Might. The last one standing wins").ShouldBeTrue();

    Press(lobby, "I'm ready");
    (await Expect<SetReadyPacket>(server)).Ready.ShouldBeTrue();
    await Change(lobby, server, Table(Person(DARIO), Person(ME, ready: true), Bot()), "Waiting for Dario to start");
    Press(lobby, "Change tribe");
    Says(lobby, "Choose your tribe").ShouldBeTrue();
  });

  [Test, Timeout(40_000)]
  public async Task TestWhoGoesAwayIsSeenAndReplaced() => await WithLobby(async (lobby, server) => {
    await Sit(lobby, server, Table(Person(DARIO), Person(ME, ready: true)));
    await Change(lobby, server, Table(Person(DARIO, online: false), Person(ME, ready: true)), "Dario is away: wait, or free the seat");
    Says(lobby, NAME).ShouldBeTrue();
    Press(lobby, "Back to the lobby");
    Says(lobby, "Dario's table. Continents 14×14, Might, live").ShouldBeTrue("Who decides now is another story");
    Press(lobby, "Go back");
    Press(lobby, "Give this seat to somebody else");
    (await Expect<EmptySeatPacket>(server)).PlayerId.ShouldBe(DARIO);
    await Change(lobby, server, Table(Person(DARIO), Person(ME, ready: true)), "Waiting for Dario to start");

    // Sent away: back to the list, and told why.
    await Change(lobby, server, Table(Person(DARIO)), "Dario has freed your seat");
    Buttons(lobby, "Join").Count().ShouldBe(1);
    await Sit(lobby, server, Table(Person(DARIO), Person(ME)));
    await server.SendAsync(new LobbyDeletedPacket { LobbyId = TABLE });
    await Until(() => Says(lobby, "That table is not there any more"), "Tables can go away too");
  });

  [Test, Timeout(40_000)]
  public async Task TestTheDieOnTheSignDrawsAnotherName() => await WithLobby(async (lobby, server) => {
    await Sit(lobby, server, Table(Person(ME), Person(DARIO)));
    var die = All<RollingDie>(lobby).Single(die => All<Button>(die).Any(button => button.TooltipText == "Roll another name"));
    Press(lobby, "Roll another name");
    (await Expect<RollNamePacket>(server)).LobbyId.ShouldBe(TABLE);
    die.IsInTheAir.ShouldBeTrue();
    Press(lobby, "Roll another name");
    var renamed = Table(Person(ME), Person(DARIO));
    renamed.Name = OTHER_NAME;
    die.Landed += () => Says(lobby, OTHER_NAME).ShouldBeTrue("It's the die that knocks the name out of the sign");
    await server.SendAsync(new LobbyUpdatedPacket { Lobby = renamed });
    await Until(() => !die.IsInTheAir || Says(lobby, OTHER_NAME), "It has to come down");
    Says(lobby, OTHER_NAME).ShouldBeTrue();
    die.IsInTheAir.ShouldBeFalse("The name waits for the die");
    server.Take<RollNamePacket>().ShouldBeNull("It can't be thrown while it's in the air");
    await Until(() => !die.IsRolling, "It has to stop");

    // The others hear about it, once: whoever rolls it all night doesn't fill the chat.
    foreach (var name in (string[])[NAME, OTHER_NAME, NAME]) {
      var table = Table(Person(DARIO), Person(ME));
      table.Name = name;
      await Change(lobby, server, table, name);
    }
    Press(lobby, "Chat");
    Says(lobby, $"Dario has rolled the die, and now this is \"{NAME}\"").ShouldBeTrue();
    All<Label>(lobby).Count(label => label.IsVisibleInTree() && label.Text.StartsWith("Dario has rolled", StringComparison.Ordinal)).ShouldBe(1);
    Buttons(lobby, "Roll another name").ShouldBeEmpty();
  });

  [Test, Timeout(40_000)]
  public async Task TestARematchHasTheSameRulesAndTheSameBots() => await WithLobby(async (lobby, server) => {
    var table = Table(Person(ME, ready: true), Person(DARIO, ready: true), Bot(difficulty: 4));
    (table.MaxPlayers, table.MapType, table.WorldSize, table.FogEnabled) = (3, 3, 18, false);
    await Sit(lobby, server, table);
    await server.SendAsync(new GameStartedPacket { LobbyId = TABLE, Players = [new LobbyPlayerData { PlayerId = DARIO }] });
    await Until(() => NetworkNode.LastTable is { Id: TABLE, MapType: 3 }, "It has to be remembered before it goes away");
    server.Take<CreateLobbyPacket>();
    typeof(LobbyScreen).GetMethod("SetTable", ANY)!.Invoke(lobby, [NetworkNode.LastTable]);
    var again = await Expect<CreateLobbyPacket>(server);
    (again.MaxPlayers, again.MapType, again.WorldSize, again.FogEnabled).ShouldBe((3u, 3u, 18u, false));
    server.Take<AddBotPacket>().ShouldBeNull("There is no table to sit at yet");
    await server.SendAsync(new CreateLobbyResponsePacket { LobbyId = TABLE + 1 });
    var bot = await Expect<AddBotPacket>(server);
    (bot.LobbyId, bot.Difficulty, bot.Tribe).ShouldBe((TABLE + 1, (byte)4, 3u));
  });

  [Test, Timeout(40_000)]
  public async Task TestTeamsSitTogetherAndChangeWithAClick() => await WithLobby(async (lobby, server) => {
    var table = Table(Person(ME, team: 1), Person(DARIO, ready: true, team: 2), Bot(team: 1));
    table.Teams = 2;
    await Sit(lobby, server, table);
    All<Button>(lobby).Where(b => b.IsVisibleInTree() && b.Text.StartsWith("Team ", StringComparison.Ordinal)).Select(b => b.Text).ShouldBe(["Team 1", "Team 1", "Team 2"]);
    Press(lobby, "Team 1");
    (await Expect<SetTeamPacket>(server)).TeamId.ShouldBe((byte)2);
    Press(lobby, "Team 2");
    var seat = await Expect<ChangeSeatPacket>(server);
    (seat.PlayerId, seat.TeamId).ShouldBe((DARIO, (byte)1));

    var together = Table(Person(ME, team: 1), Person(DARIO, ready: true, team: 1));
    together.Teams = 2;
    await Change(lobby, server, together, "Everybody is in the same team: somebody has to change");
    Buttons(lobby, "Start match").Single().Disabled.ShouldBeTrue();
  });

  [Test, Timeout(40_000)]
  public async Task TestWhatIsSaidAtATableIsNotForEverybody() => await WithLobby(async (lobby, server) => {
    await Sit(lobby, server, Table(Person(ME), Person(DARIO)));
    await server.SendAsync(new ChatMessagePacket { SenderId = 9, SenderName = "Eve", Text = "anybody there?" });
    await server.SendAsync(new ChatMessagePacket { LobbyId = TABLE, SenderId = DARIO, SenderName = "Dario", Text = "ciao" });
    await Until(() => Buttons(lobby, "Chat (1)").Any(), "Only the message for this table counts here");
    Press(lobby, "Chat (1)");
    (Says(lobby, "Table chat"), Says(lobby, "ciao"), Says(lobby, "anybody there?")).ShouldBe((true, true, false));
    var input = All<LineEdit>(lobby).Single(edit => edit.IsVisibleInTree());
    input.EmitSignal(LineEdit.SignalName.TextSubmitted, "ciao Dario");
    var said = await Expect<ChatMessagePacket>(server);
    (said.LobbyId, said.GameId, said.Text).ShouldBe((TABLE, 0ul, "ciao Dario"));

    Press(lobby, "Back to the lobby");
    Press(lobby, "Chat (1)");
    (Says(lobby, "Lobby chat"), Says(lobby, "anybody there?"), Says(lobby, "ciao")).ShouldBe((true, true, false));
  });

  [Test, Timeout(40_000)]
  public async Task TestTheMatchOfTheDayIsPlayedOnceAndTold() => await WithLobby(async (lobby, server) => {
    DailyPacket Today(ulong game = 0, uint place = 0) => new() {
      Day = new DateOnly(2026, 12, 24).DayNumber, Name = "Cloak and Stagger", Tribe = (uint)TribeType.Bardur, MapType = 4, WorldSize = 16, Turns = 20, Difficulty = 3, Rivals = "Old Stump, Tim Burr",
      SecondsLeft = 7200, GameId = game, MyPlace = place, MyScore = place > 0 ? 4210 : 0, MyGame = place > 0 ? 12ul : 0, HowMany = 8, Streak = 2, Best = [new DailyEntry { AccountId = DARIO, Name = "Dario", Score = 5310, Won = true }, new DailyEntry { AccountId = ME, Name = "Clara", Score = 4210 }],
    };
    await server.SendAsync(Today());
    await Until(() => Says(lobby, "Cloak and Stagger"), "It has a name");
    (Says(lobby, "As the Bardur, on Pangea 16×16, 20 turns"), Says(lobby, "Against Old Stump and Tim Burr"), Buttons(lobby, "Copy result").Any()).ShouldBe((true, true, false));
    // Whatever tomorrow brings, there is room for all of it.
    var rules = (Label)typeof(LobbyScreen).GetField("_dailyRules", ANY)!.GetValue(lobby)!;
    await Until(() => rules.Size.X > 100f, "It has its place");
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      foreach (var map in Enum.GetValues<MapType>()) {
        var other = Today();
        (other.Tribe, other.MapType) = ((uint)tribe, (uint)map);
        typeof(LobbyScreen).GetMethod("OnDaily", ANY)!.Invoke(lobby, [other]);
        rules.Text.ShouldContain(LobbyScreen.MapTypeName((uint)map));
        rules.GetThemeFont("font").GetStringSize(rules.Text, fontSize: rules.GetThemeFontSize("font_size")).X.ShouldBeLessThanOrEqualTo(rules.Size.X, rules.Text);
        rules.GetThemeFontSize("font_size").ShouldBeGreaterThanOrEqualTo(12, rules.Text);
      }
    }
    typeof(LobbyScreen).GetMethod("OnDaily", ANY)!.Invoke(lobby, [Today()]);
    Buttons(lobby, "Play").Single(button => !button.ToggleMode).EmitSignal(BaseButton.SignalName.Pressed);
    await Expect<PlayDailyPacket>(server);
    await server.SendAsync(new DailyReadyPacket { GameId = 12 });
    (await Expect<JoinGamePacket>(server)).GameId.ShouldBe(12ul);

    await server.SendAsync(Today(place: 2));
    await Until(() => Says(lobby, "You're 2nd of 8 with 4,210 points, 2 days in a row. Another one in 2 hours"), "And this is how it went");
    Buttons(lobby, "Play").ShouldAllBe(button => button.ToggleMode, "Once is enough");
    Buttons(lobby, "Copy result").Count().ShouldBe(1);
    LobbyScreen.DailyResult(Today(place: 2), alone: false).ShouldBe("OpenPolytopia, 24 December: Cloak and Stagger\nAs the Bardur, 4,210 points, 2nd of 8, 2 days in a row");

    // Whoever wants to show it around gets a picture, with the whole story on it.
    var (copy, copied) = (Postcard.Copy, 0);
    Postcard.Copy = _ => ++copied > 0;
    try {
      Press(lobby, "Copy result");
      (await Expect<GetEndingPacket>(server)).GameId.ShouldBe(12ul);
      await server.SendAsync(new EndingPacket { GameId = 12, Tale = new MatchTale { Players = [new PlayerTale { PlayerId = 1, Tribe = (uint)TribeType.Bardur, Scores = [500, 900, 4210] }] } });
      await Until(() => Buttons(lobby, "Copied!").Any(), "Now it can be pasted somewhere");
      copied.ShouldBe(1);
    }
    finally { Postcard.Copy = copy; }
    Press(lobby, "Scores");
    await Expect<GetDailyPacket>(server);
    await server.SendAsync(Today(place: 2));
    await Until(() => Says(lobby, "5,310"), "Everybody is on the board");
    Says(lobby, "Beat the bots").ShouldBeTrue();
  });

  [Test, Timeout(40_000)]
  public async Task TestMatchesHaveTheNameOfTheirTable() => await WithLobby(async (lobby, server) => {
    static MyGameInfo Game(ulong id, uint turnOf, uint timer, long deadline, params (uint Account, string Name, bool Bot)[] players) => new() {
      GameId = id, Name = $"Match {id}", Turn = 12, WorldSize = 14, TimerMode = timer, CurrentPlayer = turnOf, DeadlineUnixMilliseconds = deadline,
      Players = [.. players.Select((p, i) => new GamePlayerInfo { PlayerId = (uint)i + 1, AccountId = p.Account, Name = p.Name, IsBot = p.Bot, Alive = true })],
    };
    var hour = (long)TimeSpan.FromHours(1).TotalMilliseconds;
    await server.SendAsync(new MyGamesPacket {
      ServerUnixMilliseconds = 1_000,
      Games = [
        Game(4, 2, 1, 1_000 + (5 * hour) + 60_000, (ME, "Clara", false), (DARIO, "Dario", false), (3, "Bea", false)),
        Game(3, 1, 0, 0, (ME, "Clara", false), (BOT, "Bot (Hard)", true), (BOT + 1, "Bot (Hard)", true)),
      ],
    });
    await Until(() => Says(lobby, "With Dario and Bea"), "And they say who else is there");
    (Says(lobby, "Match 4"), Says(lobby, "Match 3")).ShouldBe((true, true));
    Says(lobby, "Dario's turn, 5 h left").ShouldBeTrue();
    Says(lobby, "With 2 bots").ShouldBeTrue();
    Says(lobby, "Your turn").ShouldBeTrue();
    Buttons(lobby, "Your games (1)").Count().ShouldBe(1);
    // The other one with this name is the tab.
    Buttons(lobby, "Play").Single(button => !button.ToggleMode).EmitSignal(BaseButton.SignalName.Pressed);
    (await Expect<JoinGamePacket>(server)).GameId.ShouldBe(3ul, "The one where it is the player's turn comes first");
  });

  // House rules and paint --------------------------------------------------------------------------------------------------

  [Test, Timeout(40_000)]
  public async Task TestTheHostDealsTheHouseRules() => await WithLobby(async (lobby, server) => {
    await Sit(lobby, server, Table(Person(ME), Person(DARIO, ready: true)));
    Press(lobby, LobbyScreen.BY_THE_BOOK);
    Says(lobby, LobbyScreen.HOUSE_NOTE).ShouldBeTrue();
    Button Card(HouseRules rule) => All<Button>(lobby).Single(card => All<Label>(card).Any(label => label.Text == LobbyScreen.HOUSE_RULES.Single(one => one.Rule == rule).Name));
    foreach (var rule in LobbyScreen.HOUSE_RULES) {
      Card(rule.Rule).IsVisibleInTree().ShouldBeTrue(rule.Name);
      House.Has(House.ALL, rule.Rule).ShouldBeTrue();
    }
    LobbyScreen.HOUSE_RULES.Select(rule => rule.Rule).Aggregate((a, b) => a | b).ShouldBe(House.ALL, "Every rule has a card");
    // Whatever is written on a card stays on it.
    bool Fits(HouseRules rule) => Card(rule).GetGlobalRect() is var card && All<Label>(Card(rule)).All(label => card.Grow(-12f).Encloses(label.GetGlobalRect()) && label.GetVisibleLineCount() == label.GetLineCount());
    await Until(() => LobbyScreen.HOUSE_RULES.All(rule => Fits(rule.Rule)), "The words have to fit on their card");
    Card(HouseRules.SpecialDelivery).EmitSignal(BaseButton.SignalName.Pressed);
    (await Expect<ChangeLobbyPacket>(server)).House.ShouldBe((uint)HouseRules.SpecialDelivery);
    Card(HouseRules.Fireworks).EmitSignal(BaseButton.SignalName.Pressed);
    (await Expect<ChangeLobbyPacket>(server)).House.ShouldBe((uint)(HouseRules.SpecialDelivery | HouseRules.Fireworks));
    Card(HouseRules.SpecialDelivery).EmitSignal(BaseButton.SignalName.Pressed);
    (await Expect<ChangeLobbyPacket>(server)).House.ShouldBe((uint)HouseRules.Fireworks, "Taken back");

    // The server answers one after the other, and then says what the table looks like.
    async Task AnswerAsync(HouseRules house, LobbyActionResult result = LobbyActionResult.Ok, string name = "Somewhere") {
      await server.SendAsync(new HostActionResponsePacket { Result = result, LobbyId = TABLE });
      if (result != LobbyActionResult.Ok) return;
      var table = Table(Person(ME), Person(DARIO));
      (table.House, table.Name) = (house, name);
      await server.SendAsync(new LobbyUpdatedPacket { Lobby = table });
    }
    foreach (var house in (HouseRules[])[HouseRules.SpecialDelivery, HouseRules.SpecialDelivery | HouseRules.Fireworks, HouseRules.Fireworks | HouseRules.RollForIt]) await AnswerAsync(house);
    await Until(() => Buttons(lobby, "2 house rules").Any(), "The button says how many there are");

    // Three cards in a row, and the answer to the first of them comes before the last one: nobody turns the others back.
    Card(HouseRules.BigBrother).EmitSignal(BaseButton.SignalName.Pressed);
    Card(HouseRules.Checkmate).EmitSignal(BaseButton.SignalName.Pressed);
    await AnswerAsync(HouseRules.Fireworks | HouseRules.RollForIt | HouseRules.BigBrother, name: "The first answer");
    await Until(() => Says(lobby, "The first answer"), "The answer has to arrive");
    Buttons(lobby, "4 house rules").Any().ShouldBeTrue("The second one is still on its way");
    Card(HouseRules.FindersKeepers).EmitSignal(BaseButton.SignalName.Pressed);
    var asked = 0u;
    while (asked != (uint)(House.ALL & ~HouseRules.SpecialDelivery)) asked = (await Expect<ChangeLobbyPacket>(server)).House;
    // If the server doesn't agree, the table is right after all.
    await AnswerAsync(HouseRules.Fireworks | HouseRules.RollForIt | HouseRules.BigBrother);
    await AnswerAsync(HouseRules.None, LobbyActionResult.InvalidParameters);
    await Until(() => Buttons(lobby, "3 house rules").Any(), "Somebody has said no to that");

    // Escape closes what lies on top, and not the table below it.
    Says(lobby, LobbyScreen.HOUSE_NOTE).ShouldBeTrue();
    foreach (var pressed in (bool[])[true, false]) TestScene.GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = pressed }, true);
    Says(lobby, LobbyScreen.HOUSE_NOTE).ShouldBeFalse();
    Buttons(lobby, "3 house rules").Any().ShouldBeTrue("The table is still there");
  });

  [Test, Timeout(40_000)]
  public async Task TestNobodyTakesThePaintOfSomebodyElse() => await WithLobby(async (lobby, server) => {
    var (me, dario) = (Person(ME), Person(DARIO));
    (me.Paint, dario.Paint) = (1, 2);
    var bot = Bot();
    bot.Paint = 3;
    await Sit(lobby, server, Table(me, dario, bot));
    Buttons(lobby, "Take another paint").Count().ShouldBe(2, "Mine, and the one of the bot");
    Press(lobby, "Take another paint");
    Says(lobby, "Your paint at this table").ShouldBeTrue();
    Button Pot(byte paint, string words) => All<Button>(lobby).Single(pot => pot.IsVisibleInTree() && pot.TooltipText == words);
    Pot(2, "Dario has it").Disabled.ShouldBeTrue();
    Pot(3, Paints.All[3].Name).Disabled.ShouldBeFalse("A bot looks for something else");
    Pot(9, Paints.All[9].Name).EmitSignal(BaseButton.SignalName.Pressed);
    var asked = await Expect<SetPaintPacket>(server);
    (asked.LobbyId, asked.PlayerId, asked.Paint).ShouldBe((TABLE, ME, (byte)9));
    Says(lobby, "Your paint at this table").ShouldBeFalse("The pots are back on the shelf");
  });
}
