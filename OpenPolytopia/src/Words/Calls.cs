namespace OpenPolytopia;

using System;
using Common.Network.Packets;

/// <summary>How somebody is called back to the table.</summary>
internal static class Calls {
  /// <summary>Whose turn it is in a match that isn't on screen, in a sentence.</summary>
  /// <param name="call">The match.</param>
  /// <param name="me">The name of whoever is in front of the computer.</param>
  public static string Of(YourTurnPacket call, string me) =>
    $"It's {(call.PlayerName.Equals(me, StringComparison.OrdinalIgnoreCase) ? "your" : $"{call.PlayerName}'s")} turn in {call.GameName}";
}
