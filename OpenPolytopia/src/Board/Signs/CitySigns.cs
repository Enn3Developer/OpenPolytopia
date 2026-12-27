namespace OpenPolytopia;

using Common;
using Godot;
using static BoardSpace;

/// <summary>Hangs the sign of every city over it, as soon as anybody can see that there is one.</summary>
internal sealed class CitySigns(BoardRenderer board) : BoardPart(board) {
  /// <summary>Writes a sign again. Villages have none.</summary>
  public void Hang(ClientGameState state, uint index) {
    Badges.RemoveCityBadge(index);
    var (pos, tile) = (state.Grid.IndexToGridPosition(index), state.Grid[index]);
    if (tile.Kind != TileKind.Village || tile.City == 0 || !Sight.IsShown(state, pos) || Discovery.IsInTheAir(index)) return;
    if (tile.GetCustomData<CityData>() is not { Level: > 0 } city) return;
    var owner = (uint)city.Owner;
    var hasGifts = owner == state.MyPlayerId && city.PendingRewardLevel >= 2;
    var trades = city.Connected && (owner == state.MyPlayerId || state.IsSpectator || state.AreTeammates(owner, state.MyPlayerId));
    Badges.SetCityBadge(index, pos, TileOrigin(pos) + new Vector3(0.50f, LAND_TOP_Y, 0.50f),
      new CityBadge(state.CityNameAt(pos), state.ColorOf(owner), city.Level, city.Capital, trades, hasGifts, state.GetPlayer(owner)?.TeamId ?? 0));
  }
}
