namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Tile actions: everything a unit does besides moving and fighting, and what a tribe does to its land.</summary>
public partial class Game {
  private const uint HEAL_OTHERS = 4;
  private const uint RUIN_POPULATION = 3;
  /// <summary>How far a sunken city has to be from all the others, and how many fish it finds on its way up.</summary>
  private const int LOST_CITY_DISTANCE = 3;
  private const int LOST_CITY_FISH = 3;

  public GameActionResult PerformTileAction(int playerId, Vector2I position, TileActionKind action) =>
    PerformTileAction(playerId, position, action, out _);

  /// <summary>Takes an action on a tile; <paramref name="detail"/> says what was in a ruin.</summary>
  public GameActionResult PerformTileAction(int playerId, Vector2I position, TileActionKind action, out uint detail) {
    detail = 0;
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    var check = TileActions.Check(this, playerId, position, action);
    if (check != GameActionResult.Ok) return check;

    player.Stars -= (int)TileActions.CostOf(this, action);
    switch (action) {
      case TileActionKind.Disband:
        player.Stars += (int)TileActions.RefundOf(this, position);
        RemoveTroop(Grid.GridPositionToIndex(position));
        break;
      case TileActionKind.GrowForest:
        Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Forest);
        break;
      case TileActionKind.ClearForest:
        Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Field);
        player.Stars++;
        break;
      case TileActionKind.BurnForest:
        Grid.ModifyTile(position, (ref Tile t) => {
          t.Kind = TileKind.Field;
          t.Modifier = (int)FieldTileModifier.Crop;
        });
        break;
      case TileActionKind.EnchantAnimal:
        EnchantAnimal(player, position);
        break;
      case TileActionKind.DestroyBuilding:
        if (Grid[position].Ruin) Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
        else DestroyBuilding(position);
        break;
      case TileActionKind.Decompose:
        Grid.ModifyTile(position, (ref Tile t) => {
          var site = t.GetCustomData<SiteData>();
          site.IsDecaying = true;
          t.SetCustomData(site);
        });
        break;
      case TileActionKind.Fertilize:
        Grid.ModifyTile(position, (ref Tile t) => t.Modifier = (int)FieldTileModifier.Crop);
        break;
      case TileActionKind.Flood:
        Flood(position);
        SpendTurn(position);
        break;
      case TileActionKind.Drain:
        SetOverlay(position, TileOverlay.None);
        if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Carry)) {
          Disembark(player, position);
          RevealAround(player, position, VisionRadiusAt(position, Troops[position].Type));
        }
        SpendTurn(position);
        break;
      case TileActionKind.Disembark:
        Disembark(player, position);
        RevealAround(player, position, VisionRadiusAt(position, Troops[position].Type));
        break;
      case TileActionKind.BreakIce:
        BreakIce(player, position);
        break;
      case TileActionKind.Explode:
        Explode(player, position);
        break;
      case TileActionKind.Recover:
        Rest(position);
        SpendTurn(position);
        break;
      case TileActionKind.Promote:
        Promote(position);
        break;
      case TileActionKind.HealOthers:
        HealAround(position);
        SpendTurn(position);
        break;
      case TileActionKind.Swarm:
        foreach (var neighbor in this.NeighborsOf(position)) {
          if (TileActions.IsComrade(this, position, neighbor)) AddTroopStatus(neighbor, TroopStatusFlags.Boosted);
        }
        SpendTurn(position);
        break;
      case TileActionKind.FreezeArea:
        FreezeAround(player, position);
        foreach (var neighbor in this.NeighborsOf(position)) {
          // The cold stops at the borders of an enemy.
          if (TroopMovement.IsGround(Grid[neighbor]) && (Grid[neighbor].Owner == 0 || this.AreFriends(playerId, Grid[neighbor].Owner)))
            Grid.ModifyTile(neighbor, (ref Tile t) => t.Biome = TribeType.Polaris);
        }
        SpendTurn(position);
        break;
      case TileActionKind.ExamineRuin:
        detail = (uint)ExamineRuin(player, position);
        break;
      case TileActionKind.HarvestStarfish:
        Grid.ModifyTile(position, (ref Tile t) => t.Modifier = 0);
        player.Stars += (int)TileActions.STARFISH_STARS;
        SpendTurn(position);
        break;
      case TileActionKind.UpgradeScout:
      case TileActionKind.UpgradeRammer:
      case TileActionKind.UpgradeBomber:
        var ship = TileActions.UpgradeOf(action);
        Troops.ModifyTroop(position, (ref TroopData data) => data.Type = ship);
        RevealAround(player, position, VisionRadiusAt(position, ship));
        break;
      default:
        return GameActionResult.InvalidParameters;
    }
    Settle();
    return GameActionResult.Ok;
  }

  private void SpendTurn(Vector2I position) => Troops.ModifyTroop(position, (ref TroopData data) => {
    if (!data.IsValid()) return;
    data.Moved = true;
    data.Attacked = true;
  });

  /// <summary>Gives a troop a night's rest: it shakes off poison, or gets some health back.</summary>
  private void Rest(Vector2I position) => Heal(position, TileActions.RecoveryAt(this, position));

  private void Heal(Vector2I position, uint amount) {
    if (GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)) {
      ClearTroopStatus(position, TroopStatusFlags.Poisoned);
      return;
    }
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(position, (ref TroopData data) => data.Hp = Math.Min(data.Hp + amount, maxHp));
  }

  private void HealAround(Vector2I healer) {
    foreach (var neighbor in this.NeighborsOf(healer)) {
      if (TileActions.IsComrade(this, healer, neighbor)) Heal(neighbor, HEAL_OTHERS);
    }
  }

  private void Promote(Vector2I position) {
    Troops.ModifyTroop(position, (ref TroopData data) => data.Veteran = true);
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(position, (ref TroopData data) => data.Hp = maxHp);
    if (this[(int)Troops[position].Player] is not { } owner) return;
    var name = (owner.Veterans++ % VeteranNames.COUNT) + 1;
    ModifyTroopNote(position, (ref TroopNote note) => note.Name = name);
  }

  private void EnchantAnimal(PlayerState player, Vector2I position) {
    PushAside(position, player);
    Grid.ModifyTile(position, (ref Tile t) => t.Modifier = 0);
    SpawnSpent(player, position, TroopType.Polytaur);
  }

  private void BreakIce(PlayerState player, Vector2I position) {
    var actor = TileActions.IceBreakerNear(this, player.Id, position, out _)!.Value;
    SetOverlay(position, TileOverlay.None);
    // Whatever stood on the ice goes down with it.
    if (Construction.TypeAt(this, position) is BuildingType.Outpost or BuildingType.IceBank or BuildingType.IceTemple) DestroyBuilding(position);
    SpendTurn(actor);
  }

  /// <summary>Blows a unit up; a segment sets off all the ones behind it.</summary>
  private void Explode(PlayerState player, Vector2I position) {
    List<Vector2I> fuse = [position];
    if (Troops[position].Type == TroopType.Segment)
      fuse.AddRange(CutTail(Grid.GridPositionToIndex(position)).Select(Grid.IndexToGridPosition));
    foreach (var charge in fuse) BlowUp(player, charge);
  }

  private void BlowUp(PlayerState player, Vector2I position) {
    var troop = Troops[position];
    var (attack, maxHp) = (Combat.AttackOf(this, position), this.MaxHpAt(position));
    var enemies = EnemiesAround(player.Id, position);
    RemoveTroop(Grid.GridPositionToIndex(position));
    BreakPeacefulStreak(player);
    foreach (var enemy in enemies) {
      TriggerHostileWar(player.Id, (int)Troops[enemy].Player);
      if (!Hurt(enemy, Combat.HalfDamage(this, attack, troop.Hp, maxHp, enemy), player))
        AddTroopStatus(enemy, TroopStatusFlags.Poisoned);
    }
    Rot(position);
  }

  /// <summary>Opens a ruin: one of the things it may hold comes out, all with the same odds.</summary>
  private RuinReward ExamineRuin(PlayerState player, Vector2I position) {
    Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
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
        RunExplorer(player, position);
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
    if (player.Tribe == TribeType.Aquarion && TroopMovement.IsWater(Grid[position]) && Cities.Cities.Count < 255 &&
        Cities.Cities.All(city => MatchExtensions.Distance(Grid.IndexToGridPosition(city), position) >= LOST_CITY_DISTANCE))
      return [RuinReward.LostCity];
    List<RuinReward> rewards = [RuinReward.Stars];
    if (ResearchableTechs(player).Count > 0) rewards.Add(RuinReward.Tech);
    if (HeartOf(player) != 0) rewards.Add(RuinReward.Population);
    if (CountUnexploredAround(player, position, 2) > 0) rewards.Add(RuinReward.Explorer);
    if (VeteranFor(player, position) != null && this.FindRoomNextTo(position, player.Id) != null)
      rewards.Add(RuinReward.Veteran);
    return rewards;
  }

  private static List<NodeTech> ResearchableTechs(PlayerState player) =>
    [.. Enum.GetValues<BranchType>().SelectMany(b => player.TechTree[b].Nodes)
      .Where(node => player.TechTree.CanResearch(node.Id))];

  /// <summary>The capital, or any other city when that is lost; 0 when there is none.</summary>
  private uint HeartOf(PlayerState player) =>
    ResolveCapitalId(player.Id) is > 0 and var capital ? capital : CityIdsOf(player.Id).FirstOrDefault();

  /// <summary>The veteran waiting in a ruin: a swordsman on dry land, the crew of a rammer at sea.</summary>
  private TroopType? VeteranFor(PlayerState player, Vector2I position) {
    var swordsman = Troops.VariantFor(player.Tribe, TroopType.Swordsman);
    if (this.CanStand(player.Id, swordsman, position)) return swordsman;
    return Troops.BelongsTo(player.Tribe, TroopType.Rammer) && player.Tribe != TribeType.Polaris &&
           this.CanStand(player.Id, TroopType.Rammer, position)
      ? TroopType.Rammer
      : null;
  }

  private void SpawnVeteran(PlayerState player, Vector2I position) {
    if (VeteranFor(player, position) is not { } type) return;
    SpawnSpent(player, position, type);
    if (type == TroopType.Rammer) ModifyTroopNote(position, (ref TroopNote note) => note.Carried = TroopType.Warrior);
    Promote(position);
  }

  /// <summary>A sunken city comes back to the surface, and the sea floor around it as well, with a few fish that didn't expect it.</summary>
  private void RaiseLostCity(PlayerState player, Vector2I position) {
    Grid.ModifyTile(position, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = player.Id;
      t.Biome = player.Tribe;
    });
    SetOverlay(position, TileOverlay.None);
    var cityId = Cities.RegisterCity(position);
    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Owner = player.Id;
      city.Level = 1;
    });
    ClaimTerritory(position, cityId, player.Id);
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
    if (Troops[position].IsValid()) MoveIntoCity(position, cityId);
    RevealAround(player, position, radius: 1);
  }
}
