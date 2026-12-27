namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What people find: land, other people, lighthouses, and whatever is in a ruin.</summary>
public partial class Game {
  /// <summary>How far a sunken city has to be from all the others, and how many fish it finds on its way up.</summary>
  private const int LOST_CITY_DISTANCE = 3;
  private const int LOST_CITY_FISH = 3;
  private const uint RUIN_POPULATION = 3;

  private ExplorerTrail? _explorerTrail;

  /// <summary>Hands over the way of the last explorer, once; null when none came out since the last time.</summary>
  public ExplorerTrail? TakeExplorerTrail() {
    var trail = _explorerTrail;
    _explorerTrail = null;
    return trail;
  }

  /// <summary>What a player can see before anybody has done anything.</summary>
  internal void LookAround(PlayerState player) {
    foreach (var cityId in CityIdsOf(player.Id))
      RevealAround(player, Grid.IndexToGridPosition(Cities.GetIndex(cityId)), Cities[cityId].Capital ? 2 : 1, isStart: true);
    foreach (var (index, _) in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id))
      RevealAround(player, Grid.IndexToGridPosition(index), radius: 1, isStart: true);
  }

  /// <summary>
  /// Clears the fog around a tile. Discoveries score points and introduce players to each other, except for what a player
  /// already sees at the start; lighthouses stay hidden until somebody goes looking for them.
  /// </summary>
  internal void RevealAround(PlayerState player, Vector2I center, int radius, bool isStart = false) {
    foreach (var tile in this.TilesAround(center, radius)) {
      var lighthouse = Monuments.LighthouseAt(this, tile);
      if ((isStart && lighthouse != 0) || !player.ExploredTiles.Add(Grid.GridPositionToIndex(tile)) || isStart) continue;
      if (this[Grid[tile].Owner] is { } neighbor) Meet(player, neighbor);
      if (this[(int)Troops[tile].Player] is { } stranger) Meet(player, stranger);
      if (lighthouse != 0) FindLighthouse(player, lighthouse);
    }
  }

  /// <summary>
  /// Two players get to know each other, if they aren't on the same side. Whoever has found the other gets some coins for it.
  /// </summary>
  private static void Meet(PlayerState finder, PlayerState other) {
    if (other == finder || other.IsTeammateOf(finder) || !finder.MetPlayers.Add(other.Id)) return;
    other.MetPlayers.Add(finder.Id);
    finder.Stars += Points.StarsForMeeting(other.Score);
  }

  /// <summary>Word of the light spreads: the capital grows, and so do the ones of the team mates, who see it too.</summary>
  internal void FindLighthouse(PlayerState finder, uint lighthouse) {
    foreach (var player in Players) {
      if (!player.Alive || (player.Lighthouses & lighthouse) != 0 || (player != finder && !player.IsTeammateOf(finder))) continue;
      player.Lighthouses |= lighthouse;
      if (HeartOf(player) is > 0 and var heart) AddPopulation(heart, 1);
    }
  }

  /// <summary>With diplomacy one sees the capital of everybody one has met, whoever has it now, and nothing around it.</summary>
  private void LocateCapitals(PlayerState player) {
    if (!player.TechTree.Unlocks(TechIds.DIPLOMACY)) return;
    foreach (var other in player.MetPlayers) {
      if (this[other] is not { Capital: > 0 and var capital } || !player.ExploredTiles.Add(Cities.GetIndex(capital))) continue;
      var lighthouse = Monuments.LighthouseAt(this, Grid.IndexToGridPosition(Cities.GetIndex(capital)));
      if (lighthouse != 0) FindLighthouse(player, lighthouse);
    }
  }

  internal int VisionRadiusAt(Vector2I position, TroopType type) {
    var isMountain = Grid[position].Kind == TileKind.Mountain;
    var isScout = Troops[type].Skills.HasSkill(Skill.Scout);
    return isMountain || isScout ? 2 : 1;
  }

  /// <summary>Opens a ruin: one of the things it may hold comes out, all with the same odds.</summary>
  private RuinReward ExamineRuin(PlayerState player, Vector2I position) {
    Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
    Board.SetBuiltTurn(Grid.GridPositionToIndex(position), 0);
    SpendTurn(position);
    var rewards = RuinRewardsFor(player, position);
    var reward = rewards[Random.Next(rewards.Count)];
    switch (reward) {
      case RuinReward.Tech:
        var techs = ResearchableTechs(player);
        LearnTech(player, techs[Random.Next(techs.Count)]);
        break;
      case RuinReward.Population:
        AddPopulation(HeartOf(player), RUIN_POPULATION);
        break;
      case RuinReward.Explorer:
        _explorerTrail = Explorer.Run(this, player, position);
        break;
      case RuinReward.Veteran:
        PushAside(position, player);
        SpawnVeteran(player, position);
        break;
      case RuinReward.LostCity:
        RaiseLostCity(player, position);
        break;
      default:
        player.Stars += (int)TileActions.RUIN_STARS;
        break;
    }
    return reward;
  }

  private List<RuinReward> RuinRewardsFor(PlayerState player, Vector2I position) {
    // Aquarion know what they are looking for in the water: it was theirs.
    if (player.Tribe.LivesInWater() && TroopMovement.IsWater(Grid[position]) && Cities.Cities.Count < CityManager.MAX_CITIES &&
        Cities.Cities.All(city => MatchExtensions.Distance(Grid.IndexToGridPosition(city), position) >= LOST_CITY_DISTANCE))
      return [RuinReward.LostCity];
    List<RuinReward> rewards = [RuinReward.Stars];
    if (ResearchableTechs(player).Count > 0) rewards.Add(RuinReward.Tech);
    if (HeartOf(player) != 0) rewards.Add(RuinReward.Population);
    if (this.TilesAround(position, 2).Any(tile => !player.ExploredTiles.Contains(Grid.GridPositionToIndex(tile))))
      rewards.Add(RuinReward.Explorer);
    if (VeteranFor(player, position) != null && this.FindRoomNextTo(position, player.Id) != null)
      rewards.Add(RuinReward.Veteran);
    return rewards;
  }

  private static List<NodeTech> ResearchableTechs(PlayerState player) =>
    [.. Enum.GetValues<BranchType>().SelectMany(b => player.TechTree[b].Nodes)
      .Where(node => player.TechTree.CanResearch(node.Id))];

  /// <summary>The veteran waiting in a ruin: a swordsman on dry land, the crew of a rammer at sea.</summary>
  private TroopType? VeteranFor(PlayerState player, Vector2I position) {
    var swordsman = Troops.VariantFor(player.Tribe, TroopType.Swordsman);
    if (this.CanStand(player.Id, swordsman, position)) return swordsman;
    return this.HasShips(player.Id) && this.CanStand(player.Id, TroopType.Rammer, position) ? TroopType.Rammer : null;
  }

  private void SpawnVeteran(PlayerState player, Vector2I position) {
    if (VeteranFor(player, position) is not { } type) return;
    SpawnSpent(player, position, type);
    if (type == TroopType.Rammer) Board.ModifyTroopNote(position, (ref TroopNote note) => note.Carried = TroopType.Warrior);
    Promote(position);
  }

  /// <summary>
  /// A sunken city comes back to the surface, and the sea floor around it as well, with a few fish that didn't expect it.
  /// </summary>
  private void RaiseLostCity(PlayerState player, Vector2I position) {
    Grid.ModifyTile(position, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = player.Id;
      t.Biome = player.Tribe;
    });
    Board.SetOverlay(position, TileOverlay.None);
    var cityId = Cities.RegisterCity(position);
    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Owner = player.Id;
      city.Level = 1;
    });
    ClaimTerritory(position, cityId, player);
    foreach (var neighbor in this.NeighborsOf(position).Where(at => Grid[at] is { Kind: TileKind.Ocean, Building: 0 })) {
      Grid.ModifyTile(neighbor, (ref Tile t) => {
        t.Kind = TileKind.Water;
        if (t.Modifier == (int)OceanTileModifier.Kelp) t.Modifier = (int)WaterTileModifier.Fish;
      });
    }
    var shallows = this.NeighborsOf(position).Where(at => Grid[at] is { Kind: TileKind.Water, Building: 0, Ruin: false }).ToList();
    var empty = shallows.Where(at => Grid[at].Modifier == 0).ToList();
    for (var fish = shallows.Count(at => Grid[at].Modifier == (int)WaterTileModifier.Fish); fish < LOST_CITY_FISH && empty.Count > 0; fish++) {
      var pick = Random.Next(empty.Count);
      Grid.ModifyTile(empty[pick], (ref Tile t) => t.Modifier = (int)WaterTileModifier.Fish);
      empty.RemoveAt(pick);
    }
    if (Troops[position].IsValid()) {
      // Whoever has come on a ship is standing in the middle of a town now.
      if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Carry)) Disembark(player, position);
      Board.MoveIn(position, cityId);
    }
    RevealAround(player, position, radius: 1);
  }
}
