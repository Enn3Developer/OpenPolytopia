namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>How a tile was.</summary>
internal readonly record struct TileBefore(Vector2I Pos, Tile Tile, TileOverlay Cover, CityData? City, TroopData Troop);

/// <summary>How the board was before an update: only who remembers that can show what has changed.</summary>
internal sealed class Before {
  public GamePlayerData? Me { get; }
  /// <summary>What everybody could see already of what is changing. What has just come out of the fog is new to the player, but it did not happen now.</summary>
  public List<TileBefore> Tiles { get; }
  public IReadOnlyList<(uint Player, TradeRoute Route)> Routes { get; }
  /// <summary>All the workshops that anybody can see, and how large they were: that depends on what is around them.</summary>
  public Dictionary<Vector2I, (BuildingType Type, int Level)> Works { get; } = [];
  /// <summary>Which lighthouses everybody had found.</summary>
  public Dictionary<uint, uint> Lighthouses { get; }
  public HashSet<Vector2I> Parcels { get; }

  public Before(ClientGameState state, GameUpdate update) {
    var cells = state.Grid.Size * state.Grid.Size;
    Me = state.MyPlayer;
    Routes = state.TradeRoutes;
    Lighthouses = state.Players.ToDictionary(player => player.PlayerId, player => player.Lighthouses);
    Parcels = ParcelsOn(state);
    Tiles = [.. update.Tiles.Select(tile => tile.Index).Where(index => index < cells && state.IsTileExplored(index)).Distinct().Select(index => {
      var pos = state.Grid.IndexToGridPosition(index);
      return new TileBefore(pos, state.Grid[index], state.GetOverlay(pos), state.GetCityAt(pos), state.Troops[pos]);
    })];
    for (var i = 0u; i < cells; i++) {
      if (state.Grid[i] is not { Building: not 0, Kind: not TileKind.Village } || !state.IsTileExplored(i)) continue;
      var pos = state.Grid.IndexToGridPosition(i);
      if (Construction.TypeAt(state, pos) is { } type && Buildings.LevelAt(state, pos) is > 0 and var level) Works[pos] = (type, level);
    }
  }

  public static HashSet<Vector2I> ParcelsOn(ClientGameState state) => !state.House.Has(HouseRules.SpecialDelivery) ? []
    : [.. Enumerable.Range(0, (int)(state.WorldSize * state.WorldSize)).Select(index => state.Grid.IndexToGridPosition((uint)index)).Where(at => Construction.IsParcel(state, at))];
}
