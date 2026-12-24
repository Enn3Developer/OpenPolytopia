// cspell:words rulebook Hmpf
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
    [(Temper.Even, Topic.Start)] = ["Good luck, everybody.", "Who has moved my chair?", "Is that my mug or yours?"],
    [(Temper.Even, Topic.Met)] = ["Oh, hello, {name}.", "So this is where {name} was hiding."],
    [(Temper.Even, Topic.TookCity)] = ["I'll take good care of it, {name}.", "Nice place, {name}. Was it expensive?"],
    [(Temper.Even, Topic.LostCity)] = ["I was going to redecorate anyway.", "Keep it warm, {name}. I'll be back."],
    [(Temper.Even, Topic.Won)] = ["That one had it coming.", "Off the board, please."],
    [(Temper.Even, Topic.Lost)] = ["Ouch.", "I liked that one."],
    [(Temper.Even, Topic.Peace)] = ["Deal, {name}. Mind the wet paint.", "Peace it is, {name}."],
    [(Temper.Even, Topic.NoPeace)] = ["Not today, {name}.", "Ask me again when you're winning."],
    [(Temper.Even, Topic.Offer)] = ["{name}, shall we leave each other alone for a while?"],
    [(Temper.Even, Topic.Broke)] = ["Nothing personal, {name}. It's the last page of the rulebook."],
    [(Temper.Even, Topic.Betrayed)] = ["I'll remember that, {name}."],
    [(Temper.Even, Topic.Monument)] = ["Look at that. Don't touch, look."],
    [(Temper.Even, Topic.Answer)] = ["Less talking, more rolling.", "I'm made of wood, not of stone.", "Is it my turn?", "I'd nod, but my neck is glued."],
    [(Temper.Even, Topic.Out)] = ["Back in the box I go.", "Well. That was me."],
    [(Temper.Even, Topic.Victory)] = ["Who wants another one?", "I'd like to thank the dice. There aren't any, but still."],
    [(Temper.Even, Topic.Beaten)] = ["Well played, {name}.", "Again? Again."],

    [(Temper.Brawler, Topic.Start)] = ["Let's skip to the part where I win.", "I brought an axe. It's for the wood. Mostly.", "First one to cry makes the coffee."],
    [(Temper.Brawler, Topic.Met)] = ["{name}! Finally somebody to hit.", "Hello, {name}. Nice units. Shame about them."],
    [(Temper.Brawler, Topic.TookCity)] = ["Knock knock, {name}. Too late, I'm in.", "Mine now. Next!"],
    [(Temper.Brawler, Topic.LostCity)] = ["Enjoy it, {name}. You have until my next turn.", "That was the small one. Wait for the big one."],
    [(Temper.Brawler, Topic.Won)] = ["Timber!", "Did that hurt? It looked like it hurt."],
    [(Temper.Brawler, Topic.Lost)] = ["He was a volunteer.", "Fine. I have more."],
    [(Temper.Brawler, Topic.Peace)] = ["Peace? Fine, my arm is tired.", "All right, {name}, you're last on the list now."],
    [(Temper.Brawler, Topic.NoPeace)] = ["Peace is what I leave behind, {name}.", "I came here to fight, {name}, not to sign things."],
    [(Temper.Brawler, Topic.Offer)] = ["{name}, truce? Just until I'm done with the others."],
    [(Temper.Brawler, Topic.Broke)] = ["Break is over, {name}. So are you."],
    [(Temper.Brawler, Topic.Betrayed)] = ["FINALLY. I was getting bored, {name}."],
    [(Temper.Brawler, Topic.Monument)] = ["I hit a rock until it looked like this."],
    [(Temper.Brawler, Topic.Answer)] = ["Say it with catapults.", "I don't read. I hit.", "Come over here and say that."],
    [(Temper.Brawler, Topic.Out)] = ["Best fight of my life. Also the last.", "Tell my axe I loved her."],
    [(Temper.Brawler, Topic.Victory)] = ["Was that everybody? Already?"],
    [(Temper.Brawler, Topic.Beaten)] = ["Respect, {name}. Now give me my teeth back."],

    [(Temper.Builder, Topic.Start)] = ["Measure twice, conquer once.", "I'm only here for the sawmills.", "Please use a coaster."],
    [(Temper.Builder, Topic.Met)] = ["Hello, {name}. Mind the scaffolding.", "Oh, a neighbor. How are your foundations, {name}?"],
    [(Temper.Builder, Topic.TookCity)] = ["I can fix this, {name}. Who did your walls?", "Good bones. It only needs a forge."],
    [(Temper.Builder, Topic.LostCity)] = ["I had just finished the roof!", "At least keep the windmill, {name}. Please."],
    [(Temper.Builder, Topic.Won)] = ["Safety first. Yours, not theirs.", "Sorry about the mess."],
    [(Temper.Builder, Topic.Lost)] = ["That took me two turns to make.", "He was load-bearing!"],
    [(Temper.Builder, Topic.Peace)] = ["Good, {name}. Good fences make good neighbors.", "Signed. Now, about that port..."],
    [(Temper.Builder, Topic.NoPeace)] = ["Not while your army is standing on my flowerbeds, {name}."],
    [(Temper.Builder, Topic.Offer)] = ["{name}, war is terrible for the paint. Peace?"],
    [(Temper.Builder, Topic.Broke)] = ["I've run out of land, {name}. I'm sorry, but yours is right there."],
    [(Temper.Builder, Topic.Betrayed)] = ["We had a contract, {name}!"],
    [(Temper.Builder, Topic.Monument)] = ["On time, and only a little over budget.", "Built to last. Unlike some of us."],
    [(Temper.Builder, Topic.Answer)] = ["Can't talk, the glue is drying.", "Hold this for a second?", "It'll be ready on Thursday."],
    [(Temper.Builder, Topic.Out)] = ["Well, the buildings are still there.", "Somebody turn off the forge."],
    [(Temper.Builder, Topic.Victory)] = ["And that's how you build an empire. With a level."],
    [(Temper.Builder, Topic.Beaten)] = ["Solid work, {name}. Very solid."],

    [(Temper.Explorer, Topic.Start)] = ["I wonder what's under that tile.", "Maps are for people who stay at home.", "Last one to the sea is a warrior!"],
    [(Temper.Explorer, Topic.Met)] = ["{name}! I've been looking for you everywhere. Literally.", "Look, people! Hello, {name}!"],
    [(Temper.Explorer, Topic.TookCity)] = ["I was just passing by, {name}. The door was open.", "Another stamp in my book."],
    [(Temper.Explorer, Topic.LostCity)] = ["I never stay in one place anyway.", "Is that my house you're in, {name}?"],
    [(Temper.Explorer, Topic.Won)] = ["Sorry, you were standing in front of the view."],
    [(Temper.Explorer, Topic.Lost)] = ["He'd seen a lot, that one."],
    [(Temper.Explorer, Topic.Peace)] = ["Lovely, {name}. Can I look around?", "Friends, {name}! Show me your ruins."],
    [(Temper.Explorer, Topic.NoPeace)] = ["Sorry, {name}, you're in the way of the horizon."],
    [(Temper.Explorer, Topic.Offer)] = ["{name}, let's not fight. There's so much to see."],
    [(Temper.Explorer, Topic.Broke)] = ["I've seen everything else, {name}. Your land is all that's left."],
    [(Temper.Explorer, Topic.Betrayed)] = ["And I had drawn you on my map with a little heart, {name}."],
    [(Temper.Explorer, Topic.Monument)] = ["So I can find my way back."],
    [(Temper.Explorer, Topic.Answer)] = ["Shh. I think I heard a whale.", "What's it like over there?", "I'm lost, but in a good way."],
    [(Temper.Explorer, Topic.Out)] = ["Off to explore the inside of the box.", "It was a great trip."],
    [(Temper.Explorer, Topic.Victory)] = ["I only wanted to see what was at the end."],
    [(Temper.Explorer, Topic.Beaten)] = ["You got there first, {name}. How's the view?"],

    [(Temper.Diplomat, Topic.Start)] = ["Let's all be civil about this.", "I've brought biscuits. And a treaty.", "I'm sure we can share. Up to a point."],
    [(Temper.Diplomat, Topic.Met)] = ["Dear {name}, what a pleasure.", "{name}, I've heard only good things. Some of them true."],
    [(Temper.Diplomat, Topic.TookCity)] = ["Consider it a loan, {name}.", "With my deepest regrets, {name}. And my troops."],
    [(Temper.Diplomat, Topic.LostCity)] = ["I shall write you a very firm letter, {name}."],
    [(Temper.Diplomat, Topic.Won)] = ["A misunderstanding. It's cleared up now."],
    [(Temper.Diplomat, Topic.Lost)] = ["Was that necessary?"],
    [(Temper.Diplomat, Topic.Peace)] = ["Splendid, {name}. I'll fetch the good pen.", "You won't regret it, {name}. Statistically."],
    [(Temper.Diplomat, Topic.NoPeace)] = ["I must consult my cabinet, {name}. It's a small one, for spoons."],
    [(Temper.Diplomat, Topic.Offer)] = ["{name}, a toast: to peace, and to both of us still being here.", "{name}, I propose we stop before somebody chips."],
    [(Temper.Diplomat, Topic.Broke)] = ["It pains me, {name}. Please return the pen."],
    [(Temper.Diplomat, Topic.Betrayed)] = ["I am not angry, {name}. I am disappointed. Also angry."],
    [(Temper.Diplomat, Topic.Monument)] = ["For all of humanity. But mainly for me."],
    [(Temper.Diplomat, Topic.Answer)] = ["An excellent point. I disagree.", "Let the record show that I smiled.", "Let's put it to a vote. I vote no."],
    [(Temper.Diplomat, Topic.Out)] = ["I yield the floor.", "Do keep in touch."],
    [(Temper.Diplomat, Topic.Victory)] = ["We all won, in a way. I won in the usual way."],
    [(Temper.Diplomat, Topic.Beaten)] = ["Congratulations, {name}. My ambassador will be in touch."],

    [(Temper.Schemer, Topic.Start)] = ["Don't mind me.", "I have a plan. You're in it.", "What a nice, trusting group of people."],
    [(Temper.Schemer, Topic.Met)] = ["Ah, {name}. Exactly where I wanted you.", "Don't get up, {name}. I'm just counting your units."],
    [(Temper.Schemer, Topic.TookCity)] = ["You left it unlocked, {name}.", "I've had the key for three turns, {name}."],
    [(Temper.Schemer, Topic.LostCity)] = ["All part of the plan. Probably.", "You weren't supposed to find that one, {name}."],
    [(Temper.Schemer, Topic.Won)] = ["He never saw it coming.", "Shh. Nobody saw that."],
    [(Temper.Schemer, Topic.Lost)] = ["He knew too much anyway."],
    [(Temper.Schemer, Topic.Peace)] = ["Of course, {name}. You can trust me.", "Friends, then. Turn around for a second, {name}."],
    [(Temper.Schemer, Topic.NoPeace)] = ["No, {name}. I already have plans for you."],
    [(Temper.Schemer, Topic.Offer)] = ["{name}, you and me against the rest. What could go wrong?"],
    [(Temper.Schemer, Topic.Broke)] = ["Surprise, {name}.", "You really read the whole treaty, {name}? Even the back?"],
    [(Temper.Schemer, Topic.Betrayed)] = ["Betrayed! Before I could do it first. Well done, {name}."],
    [(Temper.Schemer, Topic.Monument)] = ["It's hollow. Forget I said that."],
    [(Temper.Schemer, Topic.Answer)] = ["Who told you that?", "Interesting. Do go on.", "I was never here."],
    [(Temper.Schemer, Topic.Out)] = ["This isn't over. It is, but it isn't.", "Check your pockets."],
    [(Temper.Schemer, Topic.Victory)] = ["Just as I planned. Around turn three."],
    [(Temper.Schemer, Topic.Beaten)] = ["I let you win, {name}. Prove me wrong."],

    [(Temper.Grump, Topic.Start)] = ["Is this going to take long?", "In my day the board was round.", "Keep off my grass."],
    [(Temper.Grump, Topic.Met)] = ["Oh. People.", "What do you want, {name}?"],
    [(Temper.Grump, Topic.TookCity)] = ["Serves you right, {name}. Too noisy.", "I only wanted some quiet, {name}."],
    [(Temper.Grump, Topic.LostCity)] = ["Typical.", "Fine, {name}. The roof leaks."],
    [(Temper.Grump, Topic.Won)] = ["I told him to keep off the grass."],
    [(Temper.Grump, Topic.Lost)] = ["They don't carve them like they used to."],
    [(Temper.Grump, Topic.Peace)] = ["If it makes you go away, {name}.", "Fine. But no visits, {name}."],
    [(Temper.Grump, Topic.NoPeace)] = ["No.", "I don't sign things after dinner, {name}."],
    [(Temper.Grump, Topic.Offer)] = ["{name}, you stay there, I stay here. Yes?"],
    [(Temper.Grump, Topic.Broke)] = ["You breathe too loudly, {name}."],
    [(Temper.Grump, Topic.Betrayed)] = ["I knew it. I always know it, {name}."],
    [(Temper.Grump, Topic.Monument)] = ["There. Now it blocks the wind."],
    [(Temper.Grump, Topic.Answer)] = ["Hmpf.", "What was that? Speak up.", "I'm trying to be left alone here."],
    [(Temper.Grump, Topic.Out)] = ["Good. Finally some peace.", "I wanted to go home anyway."],
    [(Temper.Grump, Topic.Victory)] = ["Can I go now?"],
    [(Temper.Grump, Topic.Beaten)] = ["Hmpf. Not bad, {name}. Don't let it go to your head."],
  };
}
