namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Network.Packets;

/// <summary>What a line about a table is about: whoever tries all the rules, or all the names, doesn't fill the chat with it.</summary>
internal enum TableTopic { People, Rules, Name }

/// <summary>What has happened at a table between one look at it and the next.</summary>
/// <param name="Lines">What there is to tell.</param>
/// <param name="IsNoticed">Whether it's worth a small sound.</param>
/// <param name="CallsBack">Whether somebody who is doing something else should have a look.</param>
/// <param name="EverybodyIsReady">Whether the host can start now, and couldn't a moment ago.</param>
internal sealed record TableNews(IReadOnlyList<(TableTopic Topic, string Words)> Lines, bool IsNoticed, bool CallsBack, bool EverybodyIsReady) {
  /// <param name="before">The table as it was.</param>
  /// <param name="now">The same one, as it is.</param>
  /// <param name="me">Whoever looks at it.</param>
  public static TableNews Between(LobbyData before, LobbyData now, uint me) {
    List<(TableTopic, string)> lines = [];
    var (hasCompany, hasOtherRules, decides) = (false, false, now.Host?.PlayerId == me);
    foreach (var player in now.Players.Where(player => !player.IsBot && player.PlayerId != me)) {
      if (before[player.PlayerId] is not { } was) {
        lines.Add((TableTopic.People, $"{player.Name} sits down"));
        hasCompany = true;
      }
      else if (was.Online != player.Online) lines.Add((TableTopic.People, player.Online ? $"{player.Name} is back" : $"{player.Name} is away"));
    }
    lines.AddRange(before.Players.Where(player => !player.IsBot && now[player.PlayerId] == null).Select(player => (TableTopic.People, $"{player.Name} leaves the table")));
    var host = TableWords.HostOf(now);
    if (before.Host?.PlayerId != now.Host?.PlayerId) lines.Add((TableTopic.People, decides ? "Now you decide about the match" : $"{host} decides about the match now"));
    if (!decides && RulesOf(before) != RulesOf(now)) {
      lines.Add((TableTopic.Rules, $"{host} has changed the match: {RulesOf(now)}"));
      hasOtherRules = true;
    }
    if (!decides && before.Name != now.Name) lines.Add((TableTopic.Name, $"{host} has rolled the die, and now this is \"{now.Name}\""));
    var isReady = decides && now[me] is { } seat && !TableWords.Waiting(before, seat, true).IsReady && TableWords.Waiting(now, seat, true).IsReady
                  && now.Players.Any(player => !player.IsBot && player.PlayerId != me);
    return new TableNews(lines, hasCompany || hasOtherRules, hasCompany || isReady, isReady);
  }

  private static string RulesOf(LobbyData table) => $"{TableWords.MapOf(table.MapType, table.WorldSize)}, {TableWords.RulesOf(table)}";
}
