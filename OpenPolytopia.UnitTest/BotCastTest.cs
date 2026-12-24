namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Who the bots are, what they say, and how they get along with people.</summary>
public class BotCastTest {
  private const int CLARA = 1, BOT = 2, OTHER = 3;

  private static async Task<GameSession> StartAsync(string bot, string other = "Old Stump", byte difficulty = 3) {
    var lobby = new LobbyData { Id = 1, MaxPlayers = 3, WorldSize = 11, TimerMode = 2 };
    foreach (var (name, level) in ((string, byte)[])[("Clara", 0), (bot, difficulty), (other, difficulty)])
      lobby.Players.Add(new LobbyPlayerData { PlayerId = (uint)lobby.Players.Count + 1, Name = name, Tribe = (uint)lobby.Players.Count, Ready = true, IsBot = level > 0, BotDifficulty = level });
    return await new GameManager().CreateGameAsync(lobby, GameData.LoadEmbedded(), 5);
  }

  /// <summary>Lets the bots play until it's Clara's turn again.</summary>
  private static void PassTheTurn(GameSession session, BotTalk? talk = null, List<string>? heard = null) {
    var game = session.Game;
    game.EndTurn(CLARA).Result.ShouldBe(GameActionResult.Ok);
    while (!game.Over && game.CurrentPlayer != CLARA) {
      var (player, context) = (game.CurrentPlayer, new BotTurnContext((int)game.Turn));
      while (!game.Over && game.CurrentPlayer == player) {
        var step = BotBrain.ExecuteNextStep(session, player, context);
        var update = session.TakeUpdate();
        if (talk != null && step.BuildBroadcastPacket?.Invoke(0, update) is { } news && talk.Hear(session, news) is { } said) heard!.Add(said.Text);
      }
    }
  }

  [Fact]
  public void TestEverybodyHasATemperAndSomethingToSayAboutEverything() {
    BotCast.Names.Count.ShouldBeGreaterThanOrEqualTo(15, "One for every seat of the largest table");
    foreach (var name in BotCast.Names) {
      name.Length.ShouldBeLessThanOrEqualTo(18, name);
      BotCast.TemperOf(name).ShouldNotBe(Temper.Even, name);
    }
    BotCast.TemperOf("Bot (Normal)").ShouldBe(Temper.Even, "Matches of 0.3 go on");
    foreach (var temper in Enum.GetValues<Temper>()) {
      Nature.Of(temper).Trust.ShouldBeInRange(0.0, 1.0);
      foreach (var topic in Enum.GetValues<BotTalk.Topic>()) {
        var lines = BotTalk.Lines(temper, topic);
        lines.Length.ShouldBeGreaterThan(temper == Temper.Even ? 0 : 1, $"{temper} about {topic}");
        lines.ShouldAllBe(line => line.Length <= 90 && line.Trim() == line);
      }
    }
  }

  [Fact]
  public void TestNobodySitsTwiceAtTheSameTable() {
    List<string> table = [];
    for (var i = 0; i < 15; i++) table.Add(BotCast.Invite(table.Contains));
    table.Distinct().Count().ShouldBe(15);
    BotCast.Invite(_ => true).ShouldBe("Bot", "And when they are all there, somebody still comes");
  }

  [Fact]
  public async Task TestSomeMakePeaceAndSomeDoNot() {
    async Task<int> AskAsync(string bot) {
      var yes = 0;
      for (var i = 0; i < 12; i++) {
        var session = await StartAsync(bot);
        var game = session.Game;
        game[CLARA]!.Stars = 100;
        foreach (var tech in (string[])["climbing", "meditation", "philosophy", "strategy", "diplomacy"]) game[CLARA]!.TechTree.Research(tech);
        game[CLARA]!.MetPlayers.Add(BOT);
        game[BOT]!.MetPlayers.Add(CLARA);
        game.PerformDiplomacyAction(CLARA, BOT, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
        PassTheTurn(session);
        game.GetDiplomacyState(CLARA, BOT).ShouldNotBe(DiplomacyState.PeacePending, "Everybody gets an answer");
        if (game.GetDiplomacyState(CLARA, BOT) == DiplomacyState.Peace) yes++;
      }
      return yes;
    }
    (await AskAsync("Olive Branch")).ShouldBeGreaterThan(await AskAsync("Rusty Nail"));
  }

  [Fact]
  public async Task TestTheLastTwoDoNotShareTheTable() {
    var session = await StartAsync("Olive Branch");
    var game = session.Game;
    game[CLARA]!.TechTree.Research("climbing");
    foreach (var tech in (string[])["meditation", "philosophy", "strategy", "diplomacy"]) game[CLARA]!.TechTree.Research(tech);
    game[CLARA]!.MetPlayers.Add(BOT);
    game.PerformDiplomacyAction(CLARA, BOT, DiplomacyAction.OfferPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(CLARA);
    game.PerformDiplomacyAction(BOT, CLARA, DiplomacyAction.AcceptPeace).ShouldBe(GameActionResult.Ok);
    game.EndTurn(BOT);
    game.Resign(OTHER).Result.ShouldBe(GameActionResult.Ok);
    PassTheTurn(session);
    game.GetDiplomacyState(CLARA, BOT).ShouldBe(DiplomacyState.War, "Somebody has to win");
  }

  [Fact]
  public async Task TestTheyTalkButNotAllTheTime() {
    var session = await StartAsync("Knotty Norman", "Compass Rose");
    var (talk, heard) = (new BotTalk(), new List<string>());
    talk.Hear(session, new TurnStartedPacket { Turn = 1, PlayerId = 1 }).ShouldNotBeNull("Somebody breaks the ice");
    talk.Answer(session, "Hey Norman, what are you up to?").ShouldNotBeNull("Who is called answers").Bot.ShouldBe(BOT);
    for (var i = 0; i < 25 && !session.Game.Over; i++) PassTheTurn(session, talk, heard);
    heard.Count.ShouldBeInRange(1, 25);
    heard.Distinct().Count().ShouldBe(heard.Count, "The same joke twice isn't a joke");
    heard.ShouldAllBe(line => !line.Contains('{'));
  }
}
