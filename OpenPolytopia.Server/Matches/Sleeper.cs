namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// A match that is asleep. The database knows all about it; this is what somebody may ask in the meantime, and what is written down nowhere
/// else.
/// </summary>
/// <param name="About">What the people who play in it see in their list.</param>
/// <param name="ForSpectators">The same for whoever would like to watch; null if they can't.</param>
/// <param name="Day">The day that it's the match of, if it is one of those.</param>
/// <param name="Missed">What everybody has missed so far.</param>
/// <param name="Ducks">The ducks that everybody has thrown.</param>
/// <param name="Talk">Whom the bots have met, and what they have said.</param>
internal sealed record Sleeper(MyGameInfo About, ActiveGameInfo? ForSpectators, int? Day, IReadOnlyDictionary<int, FoldedAbsence> Missed,
  IReadOnlyDictionary<int, int> Ducks, BotTalk Talk);
