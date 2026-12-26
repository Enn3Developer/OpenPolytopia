// cspell:words rulebook Hmph
namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// What the bots say at the table. They comment on what has just happened to them, answer when somebody talks to them, and
/// most of the time they mind their own business.
/// </summary>
public sealed class BotTalk {
  /// <summary>What there can be to talk about.</summary>
  public enum Topic { Start, Met, TookCity, LostCity, Won, Lost, Peace, NoPeace, Offer, Broke, Betrayed, Monument, Answer, Out, Victory, Beaten }

  /// <summary>Turns that go by before the same bot opens its mouth again, unless it's about something that matters.</summary>
  private const uint BREATH = 4;
  /// <summary>How many of them can speak in a turn, whatever happens.</summary>
  private const int VOICES = 2;

  /// <summary>Something that a bot says, and what it's about.</summary>
  public readonly record struct Remark(int Bot, Topic Topic, string Text);

  private readonly Dictionary<int, uint> _spoke = [];
  private readonly HashSet<string> _said = [];
  private readonly HashSet<(int Bot, int Person)> _met = [];
  private uint _lastTurn;
  private int _voices;
  private bool _started;

  /// <summary>What a bot throws on the table when it has no words.</summary>
  private static readonly Dictionary<Topic, Reaction[]> _tokens = new() {
    [Topic.TookCity] = [Reaction.Laugh, Reaction.Trophy], [Topic.LostCity] = [Reaction.Cry, Reaction.Angry, Reaction.Wow], [Topic.Won] = [Reaction.Laugh],
    [Topic.Lost] = [Reaction.Angry, Reaction.Wow, Reaction.Cry], [Topic.Peace] = [Reaction.Heart], [Topic.Betrayed] = [Reaction.Angry, Reaction.Cry],
    [Topic.Monument] = [Reaction.Trophy], [Topic.Met] = [Reaction.Wow, Reaction.Duck], [Topic.Victory] = [Reaction.Trophy, Reaction.Laugh], [Topic.Beaten] = [Reaction.Trophy, Reaction.Heart],
  };

  /// <summary>The token for a topic, if there is one and the bot feels like it.</summary>
  public static Reaction? TokenFor(Topic topic) => Chance(0.3) && _tokens.TryGetValue(topic, out var tokens) ? tokens[Random.Shared.Next(tokens.Length)] : null;

  /// <summary>Somebody has thrown a token: a bot may throw one back.</summary>
  public static (int Bot, Reaction Reaction)? ThrowBack(GameSession session, Reaction reaction) {
    var bots = session.Game.Players.Where(p => p is { Alive: true, BotDifficulty: > 0 }).ToList();
    if (bots.Count == 0 || !Chance(0.45)) return null;
    Reaction[] answers = reaction switch {
      Reaction.Laugh => [Reaction.Laugh, Reaction.Angry], Reaction.Cry => [Reaction.Laugh, Reaction.Heart], Reaction.Angry => [Reaction.Laugh, Reaction.Wow],
      Reaction.Heart => [Reaction.Heart, Reaction.Wow], Reaction.Duck => [Reaction.Duck], Reaction.Hourglass => [Reaction.Duck, Reaction.Angry], _ => [Reaction.Laugh, Reaction.Heart, Reaction.Wow]
    };
    return (bots[Random.Shared.Next(bots.Count)].Id, answers[Random.Shared.Next(answers.Length)]);
  }

  /// <summary>What a bot has to say about some news of its match, if anything.</summary>
  public Remark? Hear(GameSession session, IPacket news) {
    var game = session.Game;
    bool IsBot(uint id) => game[(int)id] is { BotDifficulty: > 0 };
    bool IsPerson(uint id) => game[(int)id] is { BotDifficulty: 0 };
    switch (news) {
      case TurnStartedPacket when !_started:
        _started = true;
        var first = game.Players.Where(p => p.BotDifficulty > 0).OrderBy(_ => Random.Shared.Next()).FirstOrDefault();
        return game.Turn <= 1 && first != null ? Say(session, first.Id, Topic.Start) : null;
      case CityCapturedPacket { PreviousOwner: > 0 } city when IsBot(city.PreviousOwner) && city.EliminatedPlayer == city.PreviousOwner:
        return Say(session, (int)city.PreviousOwner, Topic.Out, city.PlayerId, matters: true);
      case CityCapturedPacket { PreviousOwner: > 0 } city when IsBot(city.PreviousOwner) && IsPerson(city.PlayerId):
        return Say(session, (int)city.PreviousOwner, Topic.LostCity, city.PlayerId, matters: true);
      case CityCapturedPacket { PreviousOwner: > 0 } city when IsBot(city.PlayerId) && IsPerson(city.PreviousOwner):
        return Say(session, (int)city.PlayerId, Topic.TookCity, city.PreviousOwner, matters: true);
      case PlayerEliminatedPacket gone when IsBot(gone.PlayerId):
        return Say(session, (int)gone.PlayerId, Topic.Out, matters: true);
      case CombatPacket fight when fight.DefenderKilled || fight.AttackerKilled:
        // Whoever fell isn't on the board any more, but the session remembers who was there.
        var other = session.OwnerBefore(fight.Target);
        var (winner, loser) = fight.DefenderKilled ? (fight.PlayerId, other) : (other, fight.PlayerId);
        if (IsBot(winner) && IsPerson(loser)) return Chance(0.2) ? Say(session, (int)winner, Topic.Won) : null;
        return IsPerson(winner) && IsBot(loser) && Chance(0.25) ? Say(session, (int)loser, Topic.Lost) : null;
      case BuildingBuiltPacket built when IsBot(built.PlayerId) && game.Buildings[(BuildingType)built.Building] is { Wonder: not Wonder.None }:
        return Say(session, (int)built.PlayerId, Topic.Monument, matters: true);
      case DiplomacyActionSuccessPacket deal:
        return (DiplomacyAction)deal.Action switch {
          DiplomacyAction.AcceptPeace when IsBot(deal.PlayerId) && IsPerson(deal.TargetPlayerId) => Say(session, (int)deal.PlayerId, Topic.Peace, deal.TargetPlayerId, matters: true),
          DiplomacyAction.DeclinePeace when IsBot(deal.PlayerId) && IsPerson(deal.TargetPlayerId) => Say(session, (int)deal.PlayerId, Topic.NoPeace, deal.TargetPlayerId, matters: true),
          DiplomacyAction.OfferPeace when IsBot(deal.PlayerId) && IsPerson(deal.TargetPlayerId) => Say(session, (int)deal.PlayerId, Topic.Offer, deal.TargetPlayerId, matters: true),
          DiplomacyAction.BreakPeace when IsBot(deal.PlayerId) && IsPerson(deal.TargetPlayerId) => Say(session, (int)deal.PlayerId, Topic.Broke, deal.TargetPlayerId, matters: true),
          DiplomacyAction.BreakPeace when IsPerson(deal.PlayerId) && IsBot(deal.TargetPlayerId) => Say(session, (int)deal.TargetPlayerId, Topic.Betrayed, deal.PlayerId, matters: true),
          _ => null
        };
      default:
        return MeetSomebody(session);
    }
  }

  private Remark? MeetSomebody(GameSession session) {
    foreach (var bot in session.Game.Players.Where(p => p is { Alive: true, BotDifficulty: > 0 })) {
      foreach (var id in bot.MetPlayers) {
        if (session.Game[id] is not { BotDifficulty: 0 } || !_met.Add((bot.Id, id))) continue;
        return Say(session, bot.Id, Topic.Met, (uint)id);
      }
    }
    return null;
  }

  /// <summary>Somebody has said something: one of the bots may feel like answering.</summary>
  public Remark? Answer(GameSession session, string text) {
    var bots = session.Game.Players.Where(p => p is { Alive: true, BotDifficulty: > 0 }).ToList();
    if (bots.Count == 0) return null;
    // Whoever is called by name always answers.
    var called = bots.FirstOrDefault(p => session.Names.GetValueOrDefault(p.Id, "").Split(' ').Any(word => word.Length > 3 && text.Contains(word, StringComparison.OrdinalIgnoreCase)));
    if (called == null && !Chance(0.6)) return null;
    return Say(session, (called ?? bots[Random.Shared.Next(bots.Count)]).Id, Topic.Answer, matters: true);
  }

  /// <summary>The match is over: whoever has won says so, or else somebody is a good loser.</summary>
  public Remark? SayGoodbye(GameSession session) {
    var game = session.Game;
    if (game[game.Winner] is { BotDifficulty: > 0 } winner) return Say(session, winner.Id, Topic.Victory, matters: true);
    var loser = game.Players.Where(p => p.BotDifficulty > 0).OrderByDescending(p => p.Alive).ThenBy(_ => Random.Shared.Next()).FirstOrDefault();
    return loser == null ? null : Say(session, loser.Id, Topic.Beaten, (uint)game.Winner, matters: true);
  }

  private Remark? Say(GameSession session, int bot, Topic topic, uint about = 0, bool matters = false) {
    var turn = session.Game.Turn;
    if (_lastTurn != turn) (_lastTurn, _voices) = (turn, 0);
    var spoke = _spoke.TryGetValue(bot, out var last);
    if (_voices >= VOICES || (spoke && last == turn && topic is not (Topic.Answer or Topic.Out or Topic.Victory or Topic.Beaten))) return null;
    if (!matters && (_voices > 0 || (spoke && turn < last + BREATH))) return null;
    var lines = Lines(BotCast.TemperOf(session.Names.GetValueOrDefault(bot, "")), topic);
    // Nobody tells the same joke twice in a match.
    var fresh = lines.Where(line => !_said.Contains(line)).ToArray();
    if (fresh.Length == 0) return null;
    var words = fresh[Random.Shared.Next(fresh.Length)];
    _said.Add(words);
    _spoke[bot] = turn;
    // Answers are for who has asked: they don't take anybody's turn to speak.
    if (topic is not (Topic.Answer or Topic.Victory or Topic.Beaten)) _voices++;
    return new Remark(bot, topic, words.Replace("{name}", session.Names.GetValueOrDefault((int)about, "friend")));
  }

  private static bool Chance(double chance) => Random.Shared.NextDouble() < chance;

  /// <summary>What a bot of that temper could say about something.</summary>
  public static string[] Lines(Temper temper, Topic topic) => [.. _lines.GetValueOrDefault((temper, topic), []), .. _lines.GetValueOrDefault((Temper.Even, topic), [])];

  private static readonly Dictionary<(Temper, Topic), string[]> _lines = new() {
    // Anybody could say these.
    [(Temper.Even, Topic.Start)] = ["Good evening. Let us see what the tiles give us.", "Fresh board, warm cup. Try not to knock the pieces.", "May the best corner of the table win."],
    [(Temper.Even, Topic.Met)] = ["Ah, {name}. Good to see a neighbor.", "Hello, {name}. Nice border you have there."],
    [(Temper.Even, Topic.TookCity)] = ["I will look after this city, {name}.", "Yours yesterday, mine today, {name}."],
    [(Temper.Even, Topic.LostCity)] = ["Well played, {name}. Keep it swept.", "I was barely using that town anyway."],
    [(Temper.Even, Topic.Won)] = ["Off the board you go.", "That piece needed a rest."],
    [(Temper.Even, Topic.Lost)] = ["Fair enough. Into the box it goes.", "That one was chipped anyway."],
    [(Temper.Even, Topic.Peace)] = ["Agreed, {name}. Quiet borders suit me.", "A deal, {name}. Let us save our coins."],
    [(Temper.Even, Topic.NoPeace)] = ["Not today, {name}. Ask me later.", "Peace sounds nice, just not right now."],
    [(Temper.Even, Topic.Offer)] = ["Call a truce, {name}? I have tea to finish."],
    [(Temper.Even, Topic.Broke)] = ["Sorry, {name}. Peace ran out of room."],
    [(Temper.Even, Topic.Betrayed)] = ["So much for handshakes, {name}."],
    [(Temper.Even, Topic.Monument)] = ["A tall piece of wood. Looks rather fine."],
    [(Temper.Even, Topic.Answer)] = ["Noted. Back to the board.", "Hm. Could be, could be.", "I heard you. I am still thinking.", "Talk is cheap, coins are not."],
    [(Temper.Even, Topic.Out)] = ["That is me done. Good game, everyone.", "I will be over here, watching the cat."],
    [(Temper.Even, Topic.Victory)] = ["Well, that went nicely. Another round?", "The whole table is mine. Good match."],
    [(Temper.Even, Topic.Beaten)] = ["Well earned, {name}. You read the board.", "A clean win. Set the tiles again."],

    [(Temper.Brawler, Topic.Start)] = ["Time to knock some painted wood around!", "I forgot the rules, so I will just hit things.", "Where is everyone? Come fight me."],
    [(Temper.Brawler, Topic.Met)] = ["Hey, {name}! Nice face for a scrap.", "Oh, {name}! Can we fight now?"],
    [(Temper.Brawler, Topic.TookCity)] = ["Mine now, {name}! Finders keepers.", "Big town, easy smash. What is next?"],
    [(Temper.Brawler, Topic.LostCity)] = ["Hey, {name}, give that town back!", "Wait, was that my city? Oops."],
    [(Temper.Brawler, Topic.Won)] = ["Ha! Right off the tile.", "Bonk! Send another one."],
    [(Temper.Brawler, Topic.Lost)] = ["Ow! That was my favorite little guy.", "Hey, you broke my piece! Good hit."],
    [(Temper.Brawler, Topic.Peace)] = ["Fine, {name}. Peace. What do I do now?", "No hitting for a bit? Ugh, alright."],
    [(Temper.Brawler, Topic.NoPeace)] = ["Peace, {name}? Why stop the fun?", "No way, {name}. My fists are warmed up."],
    [(Temper.Brawler, Topic.Offer)] = ["Truce, {name}? I need to find more guys."],
    [(Temper.Brawler, Topic.Broke)] = ["Bored of peace, {name}! Here I come."],
    [(Temper.Brawler, Topic.Betrayed)] = ["Aha, {name}! Now I get to hit you again."],
    [(Temper.Brawler, Topic.Monument)] = ["Look at this huge rock! Can I throw it?"],
    [(Temper.Brawler, Topic.Answer)] = ["Too many words. Hit me instead.", "Huh? Sorry, I was counting my swords.", "Sure! Whatever that means."],
    [(Temper.Brawler, Topic.Out)] = ["All my guys are gone. Good scrap!", "Wait, I lost? That was fast."],
    [(Temper.Brawler, Topic.Victory)] = ["I won! Nobody left to bonk!"],
    [(Temper.Brawler, Topic.Beaten)] = ["You hit harder, {name}. Rematch?"],

    [(Temper.Builder, Topic.Start)] = ["Check the table level. I brought fresh glue.", "First, permits. Then walls. Then everything else.", "These tiles fit well. Good joinery here."],
    [(Temper.Builder, Topic.Met)] = ["Hello, {name}. Do you have a border permit?", "Good day, {name}. Mind the wet paint."],
    [(Temper.Builder, Topic.TookCity)] = ["This roof was leaking anyway, {name}.", "City acquired. Now to fix those crooked walls."],
    [(Temper.Builder, Topic.LostCity)] = ["Careful, {name}, that glue is still drying!", "My finest wall, taken without a single form."],
    [(Temper.Builder, Topic.Won)] = ["Cleared the site. Back to work.", "That piece was not up to code."],
    [(Temper.Builder, Topic.Lost)] = ["Careful! That takes coins and varnish to fix.", "A clean break. Hand me the wood glue."],
    [(Temper.Builder, Topic.Peace)] = ["Signed and stamped, {name}. Peace it is.", "Good. Fighting ruins the mortar."],
    [(Temper.Builder, Topic.NoPeace)] = ["No peace, {name}. Your fence is on my tile."],
    [(Temper.Builder, Topic.Offer)] = ["Peace, {name}? I have walls to finish."],
    [(Temper.Builder, Topic.Broke)] = ["Permit revoked, {name}. Moving the wall."],
    [(Temper.Builder, Topic.Betrayed)] = ["That violates clause four, {name}!"],
    [(Temper.Builder, Topic.Monument)] = ["Plumb, square, and glued to stay.", "A proper monument. Filed all six permits."],
    [(Temper.Builder, Topic.Answer)] = ["Put it in writing and I will stamp it.", "One moment, I am measuring a corner.", "Noted. Still waiting on your permit."],
    [(Temper.Builder, Topic.Out)] = ["Site closed. Do not step on the tiles.", "Out of towns, out of glue. Good game."],
    [(Temper.Builder, Topic.Victory)] = ["Built to last. The whole board is to code."],
    [(Temper.Builder, Topic.Beaten)] = ["Solid work, {name}. Good foundations."],

    [(Temper.Explorer, Topic.Start)] = ["So many turned-over tiles! Which way is north?", "I drew a map, then held it upside down.", "Look at the size of this table! Let us go."],
    [(Temper.Explorer, Topic.Met)] = ["Oh! Hello, {name}! Where am I, exactly?", "Is that {name}? I thought this was the sea."],
    [(Temper.Explorer, Topic.TookCity)] = ["Oops, {name}! Thought this town was empty.", "Found a city! Wait, someone painted it first."],
    [(Temper.Explorer, Topic.LostCity)] = ["Oh, {name} took my town. Which one was it?", "I lost a city! Honestly, I forgot where it was."],
    [(Temper.Explorer, Topic.Won)] = ["Oh! We won that? I was just passing through."],
    [(Temper.Explorer, Topic.Lost)] = ["My scout walked right into trouble again."],
    [(Temper.Explorer, Topic.Peace)] = ["Yes, {name}! Now I can cross your fields.", "Peace, {name}! Do you know a shortcut home?"],
    [(Temper.Explorer, Topic.NoPeace)] = ["No peace, {name}. You block the road."],
    [(Temper.Explorer, Topic.Offer)] = ["Peace, {name}? I want to see that hill."],
    [(Temper.Explorer, Topic.Broke)] = ["Sorry, {name}! I took a very wrong turn."],
    [(Temper.Explorer, Topic.Betrayed)] = ["Wait, {name}, I thought we were friends!"],
    [(Temper.Explorer, Topic.Monument)] = ["Built a landmark! Now I might find home."],
    [(Temper.Explorer, Topic.Answer)] = ["Ooh, interesting! Wait, which way is left?", "Sorry, I was staring at a new tile.", "Good point! I think I passed that earlier."],
    [(Temper.Explorer, Topic.Out)] = ["No cities left, only the open road. Bye!", "I am out! At least I saw the whole map."],
    [(Temper.Explorer, Topic.Victory)] = ["I won! I have no idea how I got here."],
    [(Temper.Explorer, Topic.Beaten)] = ["Well found, {name}! What a journey."],

    [(Temper.Diplomat, Topic.Start)] = ["Good evening, dear friends. What a lovely board.", "Do help yourselves to tiles, within reason.", "A pleasure to share this table with you all."],
    [(Temper.Diplomat, Topic.Met)] = ["Charmed to meet you, {name}.", "Ah, {name}! Do let me know if you need tea."],
    [(Temper.Diplomat, Topic.TookCity)] = ["Forgive the intrusion, {name}. Lovely town.", "Borrowing this city, {name}, with thanks."],
    [(Temper.Diplomat, Topic.LostCity)] = ["How bold, {name}. Treat the locals well."],
    [(Temper.Diplomat, Topic.Won)] = ["Do excuse me. I must ask that piece to leave."],
    [(Temper.Diplomat, Topic.Lost)] = ["A spirited move. My compliments to the table."],
    [(Temper.Diplomat, Topic.Peace)] = ["Delightful, {name}. Peace becomes us both.", "How civilized, {name}. My warmest regards."],
    [(Temper.Diplomat, Topic.NoPeace)] = ["I must decline, {name}, with deep regret."],
    [(Temper.Diplomat, Topic.Offer)] = ["Shall we try peace, {name}? Much tidier.", "May I offer a truce, {name}? Do consider."],
    [(Temper.Diplomat, Topic.Broke)] = ["Awfully sorry, {name}. Needs must."],
    [(Temper.Diplomat, Topic.Betrayed)] = ["Really, {name}! That was not very polite."],
    [(Temper.Diplomat, Topic.Monument)] = ["A modest monument, for all our guests to enjoy."],
    [(Temper.Diplomat, Topic.Answer)] = ["How kind of you to say so.", "A splendid remark. Shall we carry on?", "I hear you, dear friend, and I smile."],
    [(Temper.Diplomat, Topic.Out)] = ["I shall bow out gracefully. Thank you all.", "A wonderful evening. Do enjoy the rest."],
    [(Temper.Diplomat, Topic.Victory)] = ["Thank you all for being such gracious rivals."],
    [(Temper.Diplomat, Topic.Beaten)] = ["Bravo, {name}. A truly splendid victory."],

    [(Temper.Schemer, Topic.Start)] = ["Nothing to see in my corner. Carry on.", "I am just quietly counting coins. Pay no mind.", "Do not watch me. Look at the cat instead."],
    [(Temper.Schemer, Topic.Met)] = ["Oh, {name}. I was definitely not spying.", "Hello, {name}. Those guards are resting."],
    [(Temper.Schemer, Topic.TookCity)] = ["Surprise, {name}! Bet you never saw that.", "All according to plan, {name}. Smooth, no?"],
    [(Temper.Schemer, Topic.LostCity)] = ["Just as I planned, {name}. Right on cue.", "That town was bait. Obviously."],
    [(Temper.Schemer, Topic.Won)] = ["Quietly removed. Nobody even noticed.", "One less witness on the board."],
    [(Temper.Schemer, Topic.Lost)] = ["A clever distraction on my part. Yes."],
    [(Temper.Schemer, Topic.Peace)] = ["Peace, {name}. Definitely for a long time.", "Agreed, {name}. Ignore my extra pieces."],
    [(Temper.Schemer, Topic.NoPeace)] = ["No peace, {name}. I have a subtle plan."],
    [(Temper.Schemer, Topic.Offer)] = ["Trust me, {name}. Sign a little truce."],
    [(Temper.Schemer, Topic.Broke)] = ["Caught you off guard, {name}! Admit it.", "Peace is over, {name}. Masterful, right?"],
    [(Temper.Schemer, Topic.Betrayed)] = ["Hey, {name}! I was going to do that first!"],
    [(Temper.Schemer, Topic.Monument)] = ["Just an ordinary statue. Nothing hidden inside."],
    [(Temper.Schemer, Topic.Answer)] = ["Why do you ask? Who told you?", "Interesting. I am writing that down.", "Act natural. I mean, yes, of course."],
    [(Temper.Schemer, Topic.Out)] = ["Leaving early. All part of a bigger scheme.", "You think I am out? Well, yes, I am."],
    [(Temper.Schemer, Topic.Victory)] = ["Nobody suspected a thing. Until now."],
    [(Temper.Schemer, Topic.Beaten)] = ["Clever, {name}. You must have peeked."],

    [(Temper.Grump, Topic.Start)] = ["Keep off my side of the table.", "Quiet match, please. My tea is hot.", "Already too crowded on this board."],
    [(Temper.Grump, Topic.Met)] = ["Neighbors. Stay on your tile, {name}.", "Oh, another one. Keep walking."],
    [(Temper.Grump, Topic.TookCity)] = ["Now it is quiet here, {name}.", "You were too noisy next door, {name}."],
    [(Temper.Grump, Topic.LostCity)] = ["Get your boots off my rug, {name}.", "Fine. Take it. Less to look after."],
    [(Temper.Grump, Topic.Won)] = ["Shoo. Back in the box."],
    [(Temper.Grump, Topic.Lost)] = ["Bother. Now I have to carve another."],
    [(Temper.Grump, Topic.Peace)] = ["Fine, {name}. Just leave me in peace.", "Peace, {name}. Do not come knocking."],
    [(Temper.Grump, Topic.NoPeace)] = ["No, {name}. You are standing too close.", "No deals. Go bother somebody else."],
    [(Temper.Grump, Topic.Offer)] = ["Truce, {name}? Only so you stop visiting."],
    [(Temper.Grump, Topic.Broke)] = ["You were still too loud, {name}."],
    [(Temper.Grump, Topic.Betrayed)] = ["Knew I should not have answered, {name}."],
    [(Temper.Grump, Topic.Monument)] = ["Built a tall stone to block the view."],
    [(Temper.Grump, Topic.Answer)] = ["Hmph. Take your turn.", "Less chatter, more moving.", "I am not listening. Pass the coins."],
    [(Temper.Grump, Topic.Out)] = ["Finally, some peace and quiet.", "Good. Now nobody can bother me."],
    [(Temper.Grump, Topic.Victory)] = ["Mine. Now everybody leave me alone."],
    [(Temper.Grump, Topic.Beaten)] = ["Well done, {name}. Now pack it up."],
  };
}
