namespace OpenPolytopia;

using System.Linq;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>What the player can agree on with somebody else, as far as they know; the server has the last word.</summary>
public static class Treaties {
  /// <summary>Whether it's a moment to talk to somebody.</summary>
  private static bool CanTalkTo(this ClientGameState state, uint other) => state.IsMyTurn && other != state.MyPlayerId && state.GetPlayer(other) is { Alive: true } && !state.AreTeammates(state.MyPlayerId, other);
  private static bool KnowsDiplomacy(this ClientGameState state) => state.Unlocks((int)state.MyPlayerId, TechIds.DIPLOMACY);

  /// <summary>What another embassy costs this player.</summary>
  public static int EmbassyCost(this ClientGameState state) => Economy.EmbassyCost(state.MyPlayer?.Embassies.Count ?? 0);

  public static bool CanEstablishEmbassy(this ClientGameState state, uint other) =>
    state.CanTalkTo(other) && state.KnowsDiplomacy() && !state.HasEmbassy(state.MyPlayerId, other) && !state.IsAttackLocked(state.MyPlayerId, other) && state.MyPlayer!.Stars >= state.EmbassyCost();

  public static bool CanOfferPeace(this ClientGameState state, uint other) =>
    state.CanTalkTo(other) && state.KnowsDiplomacy() && !state.AreAllies(state.MyPlayerId, other) && !state.HasPendingPeaceFrom(state.MyPlayerId, other) && !state.HasPendingPeaceFrom(other, state.MyPlayerId);

  public static bool CanAcceptPeace(this ClientGameState state, uint other) => state.CanTalkTo(other) && state.HasPendingPeaceFrom(state.MyPlayerId, other);

  public static bool CanBreakPeace(this ClientGameState state, uint other) => state.CanTalkTo(other) && state.MyPlayer!.PeaceAllies.Contains(other);

  /// <summary>What treaties bring in every turn.</summary>
  public static int DiplomacyIncome(this ClientGameState state, uint player) {
    if (state.GetPlayer(player) is not { Alive: true } me) return 0;
    bool IsThere(uint other) => state.GetPlayer(other) is { Alive: true };
    var embassies = state.Players.Where(from => from.Alive).SelectMany(from => from.Embassies.Where(to => IsThere(to) && (from.PlayerId == player || to == player)).Select(to => from.PeaceAllies.Contains(to)));
    return Diplomacy.WorthOf(embassies, me.PeaceAllies.Count(friend => friend != player && IsThere(friend)));
  }
}
