namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>The end of a match: who has won, how it went, what is worth a word, and the medals that come down.</summary>
public class EndingTest(Node testScene) : TestClass(testScene) {
  private const uint ME = 1, FRIEND = 2;
  private const ulong MATCH = 77;
  /// <summary>How tall every window is at least, in the units of the interface.</summary>
  private const float SCREEN = 720f;
  private const float STEP = 1f / 60f;
  private const string LONG_NAME = "Somebody_With_A_Very_Long_Name32";
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

  // A match that is over ------------------------------------------------------------------------------------------------

  private static GameStatePacket Match(int players, uint winner = FRIEND, Action<GameStatePacket>? change = null) {
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = MATCH, WorldSize = 11, Turn = 20, MaxTurns = 20, Over = true, Winner = winner, Tiles = new ulong[121], Troops = new uint[121],
      Players = [.. Enumerable.Range(1, players).Select(i => new GamePlayerData {
        PlayerId = (uint)i, AccountId = 100 + (uint)i, Name = i switch { 1 => "Clara", 2 => "Dario", _ => $"Bot {i}" }, Tribe = (uint)(i % 12), Score = 100 * i, Alive = true, IsBot = i > 2,
      })],
    };
    change?.Invoke(packet);
    return packet;
  }

  private static ClientGameState Read(GameStatePacket packet) {
    var state = new ClientGameState();
    state.LoadState(packet, 100 + ME);
    return state;
  }

  /// <summary>Everybody gets some points every turn, and nobody does anything special.</summary>
  private static MatchTale Tale(int players, int turns = 20) => new() {
    IsWhole = true,
    Players = [.. Enumerable.Range(1, players).Select(i => new PlayerTale { PlayerId = (uint)i, Attacks = 1, Sailed = true, Scores = [.. Enumerable.Range(0, turns + 1).Select(turn => (uint)(turn * (10 + i)))] })],
  };

  private static EndingPacket Ending(int players, params MedalEntry[] medals) => new() { GameId = MATCH, Tale = Tale(players), Medals = [.. medals] };

  private void WithHud(Action<GameHud> test) {
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try { test(hud); }
    finally { hud.QueueFree(); }
  }

  private static T Of<T>(GameHud hud, string field) => (T)typeof(GameHud).GetField(field, ANY)!.GetValue(hud)!;
  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static Button Press(GameHud hud, string text) => All<Button>(hud).Single(button => button.Text == text);
  private static string Title(GameHud hud) => Of<Label>(hud, "_gameOverTitle").Text;
  private static string Words(GameHud hud) => Of<Label>(hud, "_gameOverSubtitle").Text;

  // The window ----------------------------------------------------------------------------------------------------------

  [Test]
  public void TestTheWindowFitsHoweverManyPlayed() {
    var widths = new HashSet<float>();
    foreach (var players in (int[])[2, 3, 4, 5, 6, 7, 9, 16]) {
      WithHud(hud => {
        var ending = Ending(players);
        ending.Versus = [new HeadToHead { AccountId = 100 + FRIEND, Won = 3, Lost = 5 }];
        hud.ShowEnding(ending);
        hud.ShowGameOver(Read(Match(players, change: match => match.Players.ForEach(player => player.Name = LONG_NAME))));

        var window = All<PanelContainer>(Of<Control>(hud, "_gameOverOverlay")).Single(panel => panel.ThemeTypeVariation == "Modal");
        var size = window.GetCombinedMinimumSize();
        // The head of the winner sticks out above it.
        (size.Y + 86f).ShouldBeLessThanOrEqualTo(SCREEN, $"With {players} players");
        widths.Add(size.X);
        Of<VBoxContainer>(hud, "_gameOverLeaderboard").GetChildCount().ShouldBe(players);
        // Nobody has to wait for anything.
        foreach (var text in (string[])["Rematch", "Watch Replay", "Back to Lobby"]) (Press(hud, text).IsVisibleInTree(), Press(hud, text).Disabled).ShouldBe((true, false), text);
      });
    }
    widths.ShouldHaveSingleItem().ShouldBeLessThan(1280f - (2f * MedalColumn.WIDTH), "There is room for the medals next to it");
  }

  /// <summary>Whoever is watching the confetti doesn't care any more about who has learned to fish.</summary>
  [Test]
  public void TestOldNewsAreForgottenAtTheEnd() => WithHud(hud => {
    foreach (var news in (string[])["Bob researched Fishing", "Bob researched Sailing", "Clara captured Verona!", "Bob has been eliminated!"]) hud.ShowToast(news);
    hud.ClearTheView();
    Of<Queue<(string Message, Color Accent)>>(hud, "_toastQueue").Select(toast => toast.Message).ShouldBe(["Bob has been eliminated!"]);
  });

  [Test]
  public void TestWhoLosesIsTreatedKindly() => WithHud(hud => {
    void Show(uint winner, Action<GameStatePacket>? change = null) => hud.ShowGameOver(Read(Match(4, winner, change)));
    for (var match = 1ul; match < 8; match++) {
      Show(4, packet => packet.GameId = match);
      Title(hud).ShouldBeOneOf("Next time", "Good fight", "Well played");
      Words(hud).ShouldBe("Bot 4 wins the match.");
    }
    Show(4, packet => packet.Players[0].Score = 390);
    Title(hud).ShouldBe("So close");
    Show(ME);
    Title(hud).ShouldBe("Victory");
    Show(0);
    Title(hud).ShouldBe("Game over");

    // Teams win and lose together.
    void InTeams(GameStatePacket packet) => packet.Players.ForEach(player => player.TeamId = (byte)(1 + (player.PlayerId % 2)));
    Show(3, InTeams);
    (Title(hud), Words(hud)).ShouldBe(("Victory", "Your team conquered the square."));
    Show(4, InTeams);
    Words(hud).ShouldBe("Team 1 wins the match.");

    // Around a computer everybody is looking, and it isn't about who sits there.
    hud.IsShared = true;
    Show(FRIEND);
    (Title(hud), Words(hud)).ShouldBe(("Dario wins", "After 20 turns."));
  });

  [Test]
  public void TestWhoWatchesHasNoRematch() => WithHud(hud => {
    hud.ShowGameOver(Read(Match(4, 3, packet => packet.IsSpectator = true)));
    Title(hud).ShouldBe("Bot 3 wins");
    (Press(hud, "Rematch").Visible, Press(hud, "Watch Replay").Visible).ShouldBe((false, true));
  });

  [Test]
  public void TestTheMatchOfTheDayIsPlayedOnce() => WithHud(hud => {
    var state = Read(Match(4));
    hud.IsToday = true;
    hud.ShowGameOver(state);
    Press(hud, "Rematch").Visible.ShouldBeFalse("Even before the place is known");
    hud.ShowDailyResult(new DailyPacket { GameId = MATCH, MyPlace = 3, HowMany = 12, Streak = 4 });
    Words(hud).ShouldBe("3rd of 12 in today's match, 4 days in a row.");
    // The server can say again how things are.
    hud.ShowGameOver(state);
    (Words(hud), Press(hud, "Rematch").Visible).ShouldBe(("3rd of 12 in today's match, 4 days in a row.", false));
  });

  [Test]
  public void TestTwoPeopleKnowHowTheyStand() {
    string Tell(uint won, uint lost, int players = 2, bool isShared = false, bool isBot = false) {
      var words = "";
      WithHud(hud => {
        hud.IsShared = isShared;
        var ending = Ending(players);
        ending.Versus = [new HeadToHead { AccountId = 100 + FRIEND, Won = won, Lost = lost }];
        hud.ShowEnding(ending);
        hud.ShowGameOver(Read(Match(players, change: packet => packet.Players[1].IsBot = isBot)));
        var label = Of<Label>(hud, "_versusLabel");
        label.Visible.ShouldBe(label.Text.Length > 0);
        words = label.Text;
      });
      return words;
    }
    Tell(3, 5).ShouldBe("That makes 5 to 3 for Dario.");
    Tell(2, 1).ShouldBe("That makes 2 to 1 for you.");
    Tell(4, 4).ShouldBe("That makes 4 all.");
    Tell(2, 1, isShared: true).ShouldBe("That makes 2 to 1 for Clara.");
    Tell(2, 1, players: 4).ShouldBe("That makes 2 to 1 for you, against Dario.");
    Tell(0, 0).ShouldBe("");
    Tell(3, 5, isBot: true).ShouldBe("", "Bots don't count");
  }

  /// <summary>Matches last longer than evenings: whoever has closed the game in the meantime still gets the same people around the table.</summary>
  [Test]
  public void TestARematchIsWithTheSamePeople() {
    var known = typeof(NetworkNode).GetProperty(nameof(NetworkNode.LastTable))!;
    var before = NetworkNode.LastTable;
    try {
      known.SetValue(null, null);
      NetworkNode.RememberTable(Read(Match(4, change: packet => packet.Players[2].BotDifficulty = 3)));
      var table = NetworkNode.LastTable.ShouldNotBeNull();
      (table.Id, table.WorldSize, table.MaxPlayers, table.GameMode, table.Teams).ShouldBe((MATCH, 11u, 4u, 1u, (byte)0));
      table.Players.Select(player => (player.PlayerId, player.Name, player.IsBot)).ShouldBe([(101u, "Clara", false), (102u, "Dario", false), (103u, "Bot 3", true), (104u, "Bot 4", true)]);
      table.Players[2].BotDifficulty.ShouldBe((byte)3);
      // Whoever has been there since the beginning knows better.
      table.MapType = 5;
      NetworkNode.RememberTable(Read(Match(3)));
      NetworkNode.LastTable.ShouldBeSameAs(table);
    }
    finally { known.SetValue(null, before); }
  }

  [Test]
  public void TestTheStoryCanComeAfterTheWindow() => WithHud(hud => {
    bool IsTold() => (Of<Control>(hud, "_strip").Visible, Of<Control>(hud, "_awards").Visible) == (true, true);
    hud.ShowGameOver(Read(Match(3)));
    IsTold().ShouldBeFalse("There is nothing to tell yet");
    var other = Ending(3);
    other.GameId = MATCH + 1;
    hud.ShowEnding(other);
    IsTold().ShouldBeFalse("That is about another match");
    hud.ShowEnding(Ending(3));
    IsTold().ShouldBeTrue();
  });

  [Test]
  public void TestAMatchWithoutARecordingStillEnds() => WithHud(hud => {
    hud.ShowEnding(new EndingPacket { GameId = MATCH });
    hud.ShowGameOver(Read(Match(3)));
    Of<Control>(hud, "_strip").Visible.ShouldBeFalse();
    Of<VBoxContainer>(hud, "_gameOverLeaderboard").GetChildCount().ShouldBe(3);
  });

  // How it went ---------------------------------------------------------------------------------------------------------

  [Test]
  public void TestEverybodyStaysOnThePaper() {
    foreach (var players in (int[])[2, 6, 7, 9, 16]) {
      var strip = new ScoreStrip { Size = new Vector2(340f, 232f) };
      TestScene.AddChild(strip);
      try {
        var tale = Tale(players);
        // Somebody goes out before the others.
        tale.Players[^1].Scores = tale.Players[^1].Scores[..9];
        strip.Show(tale, Match(players).Players, [ME], FRIEND);
        strip.HasStory.ShouldBeTrue();
        var paper = new Rect2(Vector2.Zero, strip.Size).Grow(4f);
        for (var i = 0; i <= 10; i++) {
          strip.DrawUpTo(i / 10f);
          var heads = strip.GetChildren().OfType<Medallion>().Where(head => head.Visible).ToList();
          heads.ShouldNotBeEmpty();
          foreach (var head in heads) paper.Encloses(new Rect2(head.Position, head.Size)).ShouldBeTrue($"{players} players, {i} tenths of the match, {head.Position}");
        }
        var end = strip._GetTooltip(new Vector2(strip.Size.X, 90f)).Split('\n');
        end[0].ShouldBe("At the end");
        end.Length.ShouldBeLessThanOrEqualTo(9, "Nobody reads a list of sixteen");
        end.ShouldContain(line => line.EndsWith("Clara: 220", StringComparison.Ordinal));
        strip._GetTooltip(new Vector2(15f, 90f)).ShouldStartWith("Turn 1\n1. ");
      }
      finally { strip.QueueFree(); }
    }
  }

  [Test]
  public void TestTwoPointsAreNotAStory() {
    var strip = new ScoreStrip { Size = new Vector2(340f, 232f) };
    TestScene.AddChild(strip);
    try {
      strip.Show(Tale(3, turns: 1), Match(3).Players, [ME], FRIEND);
      strip.HasStory.ShouldBeFalse("Somebody left at once");
      strip.Show(new MatchTale(), Match(3).Players, [ME], FRIEND);
      strip.HasStory.ShouldBeFalse();
    }
    finally { strip.QueueFree(); }
  }

  [Test]
  public void TestAwardsAreTrue() {
    var players = Match(4).Players;
    List<Award> Find(Action<MatchTale> change) {
      var tale = Tale(4);
      change(tale);
      return Awards.Find(tale, players, FRIEND);
    }
    Award? About(string title, Action<MatchTale> change) => Find(change).Find(award => award.Title == title);

    var fiercest = About("The fiercest", tale => (tale.Players[0].Kills, tale.Players[1].Kills) = (14, 3)).ShouldNotBeNull();
    (fiercest.Who, fiercest.Why, fiercest.Player).ShouldBe(("Clara", "14 units taken down", ME));
    About("The fiercest", tale => (tale.Players[0].Kills, tale.Players[1].Kills) = (14, 14)).ShouldBeNull("There are two of them");
    About("The fiercest", tale => tale.Players[0].Kills = 2).ShouldBeNull("That isn't much");

    About("Never found the sea", tale => tale.Players[2].Sailed = false).ShouldNotBeNull().Who.ShouldBe("Bot 3");
    About("Never found the sea", tale => tale.Players.ForEach(player => player.Sailed = false)).ShouldBeNull("Maybe there was none");

    About("From last to first", _ => { }).ShouldBeNull();
    About("From last to first", tale => tale.Players[1].Scores[6] = 1).ShouldNotBeNull().Why.ShouldBe("last on turn 7");
    About("First blood", tale => (tale.FirstBlood, tale.FirstBloodTurn) = (3, 5)).ShouldNotBeNull().Who.ShouldBe("Bot 3");
    About("First blood", tale => (tale.FirstBlood, tale.FirstBloodTurn, tale.IsWhole) = (3, 5, false)).ShouldBeNull("There could have been somebody before");
  }

  [Test]
  public void TestAwardsAreFewAndAboutDifferentPeople() {
    var players = Match(4).Players;
    for (var seed = 0; seed < 60; seed++) {
      var random = new Random(seed);
      uint Up(int to) => (uint)random.Next(to);
      var tale = Tale(4);
      foreach (var player in tale.Players)
        (player.Kills, player.Attacks, player.Lost, player.Built, player.Techs, player.Steps, player.Taken, player.Sailed) = (Up(20), Up(30), Up(20), Up(20), Up(20), Up(200), Up(6), Up(2) == 0);
      foreach (var here in (uint[][])[[ME], [FRIEND], [ME, FRIEND], []]) {
        var picked = Awards.Pick(tale, players, FRIEND, here, (ulong)seed);
        picked.Count.ShouldBeInRange(1, Awards.MOST);
        picked.Select(award => award.Title).ShouldBeUnique();
        picked.ShouldBe(Awards.Pick(tale, players, FRIEND, here, (ulong)seed), "It's the same match whoever looks at it again");
        // Nobody gets a second one as long as there is something else to say about somebody else.
        if (picked.Select(award => award.Player).Distinct().Count() < picked.Count) {
          Awards.Find(tale, players, FRIEND).ShouldNotContain(award => award.Player != 0 && !picked.Exists(other => other.Player == award.Player || other.Title == award.Title) && (award.IsKind || here.Length != 1 || here[0] != award.Player));
        }
        // Whoever has lost alone reads something good about themselves, and nothing else.
        if (here is [ME]) (picked.Exists(award => award.Player == ME), picked.TrueForAll(award => award.Player != ME || award.IsKind)).ShouldBe((true, true));
      }
    }
  }

  // Medals --------------------------------------------------------------------------------------------------------------

  private void WithColumn(Action<MedalColumn, List<PanelContainer>> test, params HungMedal[] medals) {
    var column = new MedalColumn(medals, starts: 0.2f, every: 1f) { Size = new Vector2(MedalColumn.WIDTH, SCREEN) };
    TestScene.AddChild(column);
    try { test(column, [.. column.GetChildren().OfType<PanelContainer>()]); }
    finally { column.QueueFree(); }
  }

  [Test]
  public void TestMedalsComeDownOneAtATimeUntilTheyHangStill() => WithColumn((column, cards) => {
    cards.ShouldAllBe(card => !card.Visible);
    var arrivals = new List<float>();
    var time = 0f;
    for (; column.IsProcessing() && time < 20f; time += STEP) {
      column.Advance(STEP);
      while (arrivals.Count < cards.Count(card => card.Visible)) arrivals.Add(time);
    }
    (column.IsStill, column.IsProcessing()).ShouldBe((true, false), "Nothing is drawn when nothing moves");
    time.ShouldBeLessThan(12f);
    arrivals.Count.ShouldBe(2);
    arrivals[0].ShouldBeInRange(0.5f, 1.7f);
    (arrivals[1] - arrivals[0]).ShouldBeInRange(0.6f, 1.6f);
  }, new HungMedal(MedalCatalog.All[0]), new HungMedal(MedalCatalog.All[1]));

  [Test]
  public void TestAnyThreeOfThemFitOnAScreen() {
    var tooLong = new HashSet<string>();
    for (var first = 0; first + MedalColumn.MOST <= MedalCatalog.All.Count; first++) {
      var medals = MedalCatalog.All.Skip(first).Take(MedalColumn.MOST).Select((sheet, i) => new HungMedal(sheet, LONG_NAME, i == MedalColumn.MOST - 1 ? "And 12 more on the shelves" : "")).ToArray();
      WithColumn((column, cards) => {
        cards.Count.ShouldBe(MedalColumn.MOST);
        var above = 0f;
        foreach (var card in cards.OrderBy(card => card.Position.Y)) {
          card.Position.Y.ShouldBeGreaterThan(above + 60f, "A medal has to fit above it");
          above = card.Position.Y + card.Size.Y;
          tooLong.UnionWith(All<Label>(card).Where(text => text.GetLineCount() > 3).Select(text => text.Text));
          card.Position.X.ShouldBeGreaterThanOrEqualTo(0f);
          (card.Position.X + card.Size.X).ShouldBeLessThanOrEqualTo(MedalColumn.WIDTH);
        }
        above.ShouldBeLessThanOrEqualTo(SCREEN, string.Join(", ", medals.Select(medal => medal.Sheet.Name)));
      }, medals);
    }
    tooLong.ShouldBeEmpty("Cards are for reading, not for studying");
  }

  [Test]
  public void TestAnotherWindowAnotherRibbon() => WithColumn((column, cards) => {
    while (column.IsProcessing()) column.Advance(STEP);
    var before = cards[0].Position.Y;
    column.Size = new Vector2(MedalColumn.WIDTH, SCREEN + 240f);
    cards[0].Position.Y.ShouldBe(before + 120f, 1f, "It stays in the middle");
    (column.IsStill, cards[0].Visible).ShouldBe((true, true), "And doesn't come down again");
  }, new HungMedal(MedalCatalog.All[3]));

  [Test]
  public void TestAHandMakesThemSwing() => WithColumn((column, cards) => {
    void Brush(float y) => column._GuiInput(new InputEventMouseMotion { Position = new Vector2((MedalColumn.WIDTH * 0.5f) + 9f, y), Relative = new Vector2(18f, 0f) });
    while (column.IsProcessing()) column.Advance(STEP);
    Brush(cards[0].Position.Y + 20f);
    column.IsStill.ShouldBeTrue("That's the card");
    Brush(cards[0].Position.Y - 40f);
    (column.IsStill, column.IsProcessing()).ShouldBe((false, true));
    for (var time = 0f; column.IsProcessing(); time += STEP) {
      column.Advance(STEP);
      time.ShouldBeLessThan(12f);
    }
    column.IsStill.ShouldBeTrue();
  }, new HungMedal(MedalCatalog.All[2]));

  [Test]
  public void TestTheRarestMedalsAreNeverLeftOut() => WithHud(hud => {
    List<HungMedal> New(params (Medal Medal, uint Player)[] medals) =>
      (List<HungMedal>)typeof(GameHud).GetMethod("NewMedals", ANY)!.Invoke(hud, [Ending(4, [.. medals.Select(medal => new MedalEntry { Medal = medal.Medal, AccountId = 100 + medal.Player, GameId = MATCH })]), Read(Match(4))])!;

    New((Medal.Quack, ME), (Medal.OutOfTheBox, ME)).Select(medal => (medal.Sheet.Medal, medal.Whose, medal.Note)).ShouldBe([(Medal.OutOfTheBox, "", ""), (Medal.Quack, "", "")]);
    var many = New([.. Enum.GetValues<Medal>().Take(8).Select(medal => (medal, ME))]);
    (many.Count, many[0].Sheet.Medal, many[^1].Note).ShouldBe((6, Medal.CapitalGains, "And 2 more on your shelf"));

    // Friends who have got the same one share it.
    hud.IsShared = true;
    New((Medal.OutOfTheBox, ME), (Medal.CapitalGains, FRIEND), (Medal.OutOfTheBox, FRIEND)).Select(medal => (medal.Sheet.Medal, medal.Whose)).ShouldBe([(Medal.OutOfTheBox, "Clara and Dario"), (Medal.CapitalGains, "Dario")]);
  });

  [Test]
  public void TestMedalsBelongToTheirMatch() => WithHud(hud => {
    int Columns() => Of<List<MedalColumn>>(hud, "_medalColumns").Count;
    hud.ShowEnding(Ending(3, new MedalEntry { Medal = Medal.OutOfTheBox, AccountId = 100 + ME }, new MedalEntry { Medal = Medal.Quack, AccountId = 100 + ME }));
    var state = Read(Match(3));
    hud.ShowGameOver(state);
    Columns().ShouldBe(2, "One on each side");
    hud.ShowGameOver(state);
    Columns().ShouldBe(2, "Nobody gets them twice");
    hud.ShowGameOver(Read(Match(3, change: packet => packet.GameId = MATCH + 1)));
    Columns().ShouldBe(0);
  });
}
