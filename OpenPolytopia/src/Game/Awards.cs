namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common.Gameplay;
using Common.Network.Packets;

/// <summary>Something true about a match, for the results.</summary>
/// <param name="Token">The miniature next to it.</param>
/// <param name="Title">What it's for.</param>
/// <param name="Who">Who gets it or, when it's nobody in particular, what there is to say.</param>
/// <param name="Why">What they have done for it; empty when the title says it all.</param>
/// <param name="Player">Who it's about; 0 when it's about the match.</param>
/// <param name="IsKind">Whether anybody would like to hear it about themselves, or only their friends would.</param>
/// <param name="Interest">How much it's worth telling, compared to the others.</param>
public sealed record Award(string Token, string Title, string Who, string Why, uint Player, bool IsKind, float Interest);

/// <summary>Finds what is worth telling about a match: who did more than anybody else, and what doesn't happen every time.</summary>
public static class Awards {
  public const int MOST = 3;
  /// <summary>How much luck has to do with it: the same things every time would be boring.</summary>
  private const float LUCK = 0.3f;
  /// <summary>How close the first two have to be, compared to the best score, to call it close.</summary>
  private const float CLOSE = 0.04f;

  /// <summary>The best ones, from the most interesting: about different people as long as it's possible.</summary>
  /// <param name="tale">The match in numbers.</param>
  /// <param name="players">Who played it.</param>
  /// <param name="winner">Who has won.</param>
  /// <param name="here">Whoever is looking: the player, or everybody around the computer.</param>
  /// <param name="match">Its id, which decides what luck has to say.</param>
  public static List<Award> Pick(MatchTale tale, IReadOnlyList<GamePlayerData> players, uint winner, IReadOnlyCollection<uint> here, ulong match) {
    var all = Find(tale, players, winner).Select(award => award with { Interest = award.Interest + (LUCK * Luck(match, award.Title)) }).OrderByDescending(award => award.Interest).ToList();
    // Nobody needs to be teased after losing alone. Among friends it's another matter.
    if (here.Count == 1 && !here.Contains(winner)) all.RemoveAll(award => !award.IsKind && here.Contains(award.Player));
    var picked = new List<Award>();
    // There is something good to say about everybody, and whoever stays until the end of a lost match deserves to hear it.
    if (all.Find(award => award.IsKind && here.Contains(award.Player)) is { } mine) picked.Add(mine);
    else if (here.Count == 1 && !here.Contains(winner) && players.FirstOrDefault(player => here.Contains(player.PlayerId)) is { } loser && tale[loser.PlayerId] is { Left: false } own)
      picked.Add(new Award("medal", "Good sport", loser.Name, own.OutAt > 0 ? $"held on until turn {own.OutAt}" : "there until the end", loser.PlayerId, true, 0.5f));
    foreach (var isPicky in (bool[])[true, false]) {
      foreach (var award in all) {
        if (picked.Count == MOST) break;
        var isKnown = picked.Exists(other => other.Title == award.Title || (isPicky && award.Player != 0 && other.Player == award.Player));
        if (!isKnown) picked.Add(award);
      }
    }
    return [.. picked.OrderByDescending(award => award.Interest)];
  }

  internal static List<Award> Find(MatchTale tale, IReadOnlyList<GamePlayerData> players, uint winner) {
    var awards = new List<Award>();
    if (tale.Players.Count < 2) return awards;
    var names = players.ToDictionary(player => player.PlayerId, player => player.Name.Length > 0 ? player.Name : $"Player {player.PlayerId}");
    string NameOf(uint id) => names.GetValueOrDefault(id, $"Player {id}");
    var turns = tale.Players.Max(player => player.Scores.Length) - 1;

    // Whoever has the most of something, if it's enough to talk about and nobody else has as much.
    void Most(string token, string title, Func<PlayerTale, uint> count, uint enough, Func<uint, string> why, float interest, bool isKind = true) {
      var ranked = tale.Players.OrderByDescending(count).ToList();
      var (first, second) = (count(ranked[0]), count(ranked[1]));
      if (first < enough || first == second) return;
      awards.Add(new Award(token, title, NameOf(ranked[0].PlayerId), why(first), ranked[0].PlayerId, isKind, interest + (0.5f * (first - second) / first)));
    }
    // What only a few of them have done. When everybody does it there is nothing to tell.
    void Some(string token, string title, Func<PlayerTale, bool> isIt, string why, float interest, bool isKind = true) {
      var those = tale.Players.Where(isIt).ToList();
      if (those.Count * 2 > tale.Players.Count) return;
      foreach (var one in those) awards.Add(new Award(token, title, NameOf(one.PlayerId), why, one.PlayerId, isKind, interest + (0.3f / those.Count)));
    }

    Most("sword", "The fiercest", player => player.Kills, 4, n => $"{n} units taken down", 1f);
    Most("hammer", "Busiest hammer", player => player.Built, 8, n => $"{n} buildings", 0.75f);
    Most("boot", "Worn-out boots", player => player.Steps, 40, n => $"{n} tiles on foot", 0.8f);
    Most("book", "Nose in a book", player => player.Techs, 8, n => $"{n} technologies", 0.6f);
    Most("lock", "Somebody else's keys", player => player.Taken, 2, n => $"{n} cities taken", 0.95f);
    Most("signpost", "Early bird", player => player.Villages, 3, n => $"{n} villages", 0.65f);
    Most("horn", "The more, the merrier", player => player.MostUnits, 10, n => $"{n} units at once", 0.6f);
    Most("campfire", "Feeds the giants", player => player.Giants, 2, n => $"{n} of them at once", 0.9f);
    Most("flag", "The most generous", player => player.Lost, 8, n => $"{n} units given away", 0.85f, isKind: false);
    Most("bell", "Never sleeps", player => player.Trained, 8, n => $"{n} units trained", 0.55f);
    if (turns >= 10) {
      // How the points came, and not only how many.
      Most("torch", "Flying start", player => PointsAt(player, turns / 4), 200, n => $"{n} points by turn {(turns / 4) + 1}", 0.6f);
      Most("bomb", "Grand finale", player => PointsSince(player, turns * 3 / 4), 300, n => $"{n} points at the end", 0.75f);
      Some("sapling", "Slow and steady", player => player.OutAt == 0 && player.Scores.Zip(player.Scores.Skip(1)).All(turn => turn.Second >= turn.First), "never a step back", 0.8f);
      Some("heart", "Wouldn't hurt a fly", player => player is { Attacks: 0, Left: false }, "and didn't", 1.2f);
      Some("anchor", "Never found the sea", player => player is { Sailed: false, OutAt: 0 }, "It's the blue part", 1.05f, isKind: false);
      Some("shield", "Still standing", player => player is { LostCapital: true, OutAt: 0 } && player.PlayerId != winner, "without a capital", 1.1f);
    }
    Most("hourglass", "Almost had it", player => player.PlayerId == winner ? 0 : player.TurnsAhead, 3, n => $"ahead for {n} turns", 1f);
    if (tale.Players.Count > 2 && tale.Players.Where(player => player is { OutAt: > 0, Left: false }).MinBy(player => player.OutAt) is { } first)
      awards.Add(new Award("stool", "First to bed", NameOf(first.PlayerId), $"on turn {first.OutAt}", first.PlayerId, false, 0.6f));
    if (players.Where(player => player.Alive).MaxBy(player => player.Stars) is { Stars: >= 25 } saver)
      awards.Add(new Award("coin", "Saving for a rainy day", NameOf(saver.PlayerId), $"{saver.Stars} stars left", saver.PlayerId, false, 0.8f));
    if (tale is { IsWhole: true, FirstBlood: > 0 }) awards.Add(new Award("axe", "First blood", NameOf(tale.FirstBlood), $"on turn {tale.FirstBloodTurn}", tale.FirstBlood, true, 0.45f));

    // What a match is told for.
    if (LastTurnAtTheBottom(tale, winner) is > 2 and var bottom) awards.Add(new Award("trophy", "From last to first", NameOf(winner), $"last on turn {bottom}", winner, true, 1.6f));
    if (tale.MostTaken >= 4) awards.Add(new Award("door", "The revolving door", "One city", $"taken {tale.MostTaken} times", 0, true, 1.1f));
    var best = players.Where(player => player.Alive).Select(player => player.Score).OrderDescending().Take(2).ToList();
    if (best.Count == 2 && best[0] >= 1000 && best[0] - best[1] <= best[0] * CLOSE)
      awards.Add(new Award("sapling", "By a splinter", best[0] == best[1] ? "Nothing at all" : $"{best[0] - best[1]} points", "between the first two", 0, true, 1.5f));
    return awards;
  }

  private static uint PointsAt(PlayerTale player, int turn) => turn < player.Scores.Length ? player.Scores[turn] : 0;
  private static uint PointsSince(PlayerTale player, int turn) => turn < player.Scores.Length && player.Scores[^1] > player.Scores[turn] ? player.Scores[^1] - player.Scores[turn] : 0;

  /// <summary>The last turn that began with a player behind everybody else who was still there; 0 if they never were, or if it takes two to be last.</summary>
  private static int LastTurnAtTheBottom(MatchTale tale, uint player) {
    if (tale[player] is not { } own) return 0;
    for (var turn = own.Scores.Length - 2; turn > 1; turn--) {
      var others = tale.Players.Where(other => other.PlayerId != player && other.Scores.Length > turn).ToList();
      if (others.Count > 1 && others.TrueForAll(other => other.Scores[turn] > own.Scores[turn])) return turn + 1;
    }
    return 0;
  }

  /// <summary>From 0 to 1, always the same for the same thing in the same match.</summary>
  private static float Luck(ulong match, string title) {
    var mixed = match * 0x9E3779B97F4A7C15UL;
    foreach (var letter in title) mixed = (mixed ^ letter) * 0x100000001B3UL;
    return (mixed >> 40) / (float)(1UL << 24);
  }
}
