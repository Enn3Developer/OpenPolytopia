namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What only the match itself knows about somebody, when it's over.</summary>
/// <param name="SawEverything">Whether there is no cloud left for them, on a map that had some.</param>
/// <param name="KnowsEverything">Whether they have all the technologies.</param>
/// <param name="HasAttacked">Whether they have ever hurt anybody.</param>
/// <param name="HasMonument">Whether they have built one.</param>
/// <param name="Ducks">How many of them they have thrown on the table.</param>
/// <param name="Secret">How far they have got with what their tribe would have to do for its key, see <see cref="KeyJudge"/>.</param>
public sealed record Feats(bool SawEverything = false, bool KnowsEverything = false, bool HasAttacked = true, bool HasMonument = false, int Ducks = 0, uint Secret = 0);

/// <summary>What somebody has done in all of their matches, the last one included.</summary>
/// <param name="Matches">How many are over.</param>
/// <param name="Tribes">Different tribes they have won with.</param>
/// <param name="Streak">Matches of the day in a row.</param>
public readonly record struct Career(uint Matches, uint Tribes, uint Streak);

/// <summary>
/// Decides who deserves what at the end of a match. It doesn't matter who the others were, people or bots, unless a medal is
/// about them; whoever walks out before the end takes nothing home, and neither does anybody who plays with house rules.
/// </summary>
public static class MedalJudge {
  public static List<Medal> Judge(CompletedMatchRecord match, CompletedMatchPlayer player, bool won, Career career) {
    var mine = match.Tale[(uint)player.PlayerId] ?? new PlayerTale();
    if (match.Turns < MedalRules.SHORTEST_MATCH || match.House != HouseRules.None || mine.Left) return [];
    var feats = match.Feats.GetValueOrDefault(player.PlayerId) ?? new Feats();
    var rivals = match.Players.Where(other => other != player && (player.TeamId == 0 || other.TeamId != player.TeamId)).ToList();
    bool WasConquered(CompletedMatchPlayer other) => match.Tale[(uint)other.PlayerId] is { OutAt: > 0, Left: false };

    List<(Medal Medal, bool IsDeserved)> verdicts = [
      (Medal.OutOfTheBox, true),
      (Medal.BeginnersLuck, won),
      (Medal.CapitalGains, mine.CapitalsTaken > 0),
      (Medal.MonumentalEgo, feats.HasMonument),
      (Medal.NoHardFeelings, won && rivals.Any(other => !other.IsBot)),
      (Medal.ChoppingBoard, mine.Kills >= MedalRules.MANY_KILLS),
      (Medal.FriendsInHighPlaces, mine.Giants >= MedalRules.MANY_GIANTS),
      (Medal.NoTileUnturned, feats.SawEverything),
      (Medal.TechTreeHugger, feats.KnowsEverything),
      (Medal.HomeByDinner, won && match.Turns <= MedalRules.DINNER_TURN && rivals.TrueForAll(WasConquered)),
      (Medal.NotAScratch, won && match.Tale.IsWhole && mine.Lost == 0 && mine.Kills >= MedalRules.A_REAL_WAR),
      (Medal.NobodyGotHurt, won && !feats.HasAttacked && match.Turns >= MedalRules.LONG_PEACE),
      (Medal.BackToTheDrawingBoard, won && mine.LostCapital),
      (Medal.SaturdayKnight, won && match.Day is { } day && DateOnly.FromDayNumber(day).DayOfWeek == DayOfWeek.Saturday),
      (Medal.SevenDayItch, match.Day != null && career.Streak >= MedalRules.DAYS_IN_A_ROW),
      (Medal.PartOfTheFurniture, career.Matches >= MedalRules.MANY_MATCHES),
      (Medal.IdentityCrisis, career.Tribes >= Enum.GetValues<TribeType>().Length),
      (Medal.WoodenSpoon, match.Players.Count >= MedalRules.A_CROWD && !won && LastOf(match) == player.PlayerId),
      (Medal.Quack, feats.Ducks >= MedalRules.MANY_DUCKS),
      (Medal.NiceRoundNumber, player.Score > 0 && player.Score % MedalRules.ROUND == 0),
      (Editions.KeyOf((TribeType)player.Tribe), feats.Secret >= KeyJudge.Enough((TribeType)player.Tribe) && (won || !KeyJudge.NeedsVictory((TribeType)player.Tribe))),
    ];
    return [.. verdicts.Where(verdict => verdict.IsDeserved).Select(verdict => verdict.Medal)];
  }

  /// <summary>Whoever is at the bottom of the results: the first one to go out or, if everybody was still there, the one with the fewest points.</summary>
  private static int LastOf(CompletedMatchRecord match) => match.Players
    .Where(player => match.Tale[(uint)player.PlayerId] is not { Left: true })
    .OrderBy(player => match.Tale[(uint)player.PlayerId]?.OutAt is > 0 and var turn ? turn : uint.MaxValue).ThenBy(player => player.Score).ThenByDescending(player => player.PlayerId)
    .First().PlayerId;
}
