namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

public readonly record struct AttackTargetInfo(
  Vector2I Position,
  uint ExpectedDamage,
  uint RetaliationDamage,
  bool KillsTarget,
  bool KillsAttacker);

public readonly record struct BuildOption(
  BuildingType Type,
  string Name,
  uint Cost,
  uint PopulationGain,
  bool Available,
  string? DisabledReason);

public readonly record struct TrainOption(
  TroopType Type,
  string Name,
  Troop Stats,
  bool Available,
  string? DisabledReason);

public readonly record struct TileActionOption(
  TileActionKind Action,
  string Name,
  uint Cost,
  string Description,
  bool Available,
  string? DisabledReason);

public readonly record struct TechNodeInfo(
  BranchType Branch,
  int SlotIndex,
  uint Tier,
  string Id,
  string Name,
  string Description,
  uint Cost,
  bool Researched,
  bool CanResearch,
  bool CanAfford);

/// <summary>Client-side mirror of a running match with rule-accurate queries for rendering and HUD.</summary>
public class ClientGameState {
  private static readonly BuildingType[] _buildingTypes = Enum.GetValues<BuildingType>();
  private static readonly TroopType[] _troopTypes = Enum.GetValues<TroopType>();
  private static readonly BranchType[] _branchTypes = Enum.GetValues<BranchType>();

  private readonly TroopsSerializedData _troopsData;
  private readonly TribeManager _tribes;
  private readonly List<GamePlayerData> _players = [];
  private readonly Dictionary<uint, Vector2I> _cityPositions = [];
  private readonly HashSet<string> _myTechTreeIds = new(StringComparer.Ordinal);
  private byte[] _fogMask = [];
  private TribeType? _cachedTechTribe;
  private TechTreeDefinition _myTechTreeDefinition;

  public ulong GameId { get; private set; }
  public uint WorldSize { get; private set; }
  public uint Turn { get; private set; }
  public uint CurrentPlayerId { get; private set; }
  public uint MaxTurns { get; private set; }
  public bool Over { get; private set; }
  public uint Winner { get; private set; }
  public uint MyAccountId { get; private set; }
  public uint MyPlayerId { get; private set; }
  public bool FogEnabled { get; private set; } = true;
  public bool IsSpectator { get; private set; }
  public bool SpectatorDelayed { get; private set; }
  public int UnactedUnitCount { get; private set; }

  public Grid Grid { get; private set; }
  public TroopManager Troops { get; private set; }
  public BuildingManager Buildings { get; }
  public TechTreeDefinition TechTreeDefinition { get; }
  public byte[] TileOverlays { get; private set; } = [];
  public byte[] TroopStatuses { get; private set; } = [];

  public IReadOnlyList<GamePlayerData> Players => _players;
  public GamePlayerData? MyPlayer => GetPlayer(MyPlayerId);
  public GamePlayerData? CurrentPlayer => GetPlayer(CurrentPlayerId);
  public bool IsMyTurn =>
    !Over && !IsSpectator && MyPlayerId != 0 && CurrentPlayerId == MyPlayerId && (MyPlayer?.Alive ?? false);
  public bool HasFog => FogEnabled && _fogMask.Length > 0;

  public ClientGameState() {
    _troopsData = EmbeddedResources.LoadTroops()
      ?? throw new InvalidOperationException("Failed to load embedded troops data.");

    var buildingsData = EmbeddedResources.LoadBuildings()
      ?? throw new InvalidOperationException("Failed to load embedded buildings data.");
    Buildings = new BuildingManager();
    Buildings.RegisterBuildings(buildingsData);

    var techTreeData = EmbeddedResources.LoadTechTree()
      ?? throw new InvalidOperationException("Failed to load embedded tech tree data.");
    TechTreeDefinition = TechTreeDefinition.FromSerializedData(techTreeData);

    var tribesData = EmbeddedResources.LoadTribes()
      ?? throw new InvalidOperationException("Failed to load embedded tribes data.");
    _tribes = new TribeManager();
    _tribes.RegisterTribes(tribesData);

    Grid = new Grid(0);
    Troops = CreateTroopManager(0);
    _myTechTreeDefinition = TechTreeDefinition;
    RefreshCachedState();
  }

  public void LoadState(GameStatePacket packet, uint myAccountId) {
    ArgumentNullException.ThrowIfNull(packet);

    GameId = packet.GameId;
    WorldSize = packet.WorldSize;
    Turn = packet.Turn;
    CurrentPlayerId = packet.CurrentPlayer;
    MaxTurns = packet.MaxTurns;
    Over = packet.Over;
    Winner = packet.Winner;
    MyAccountId = myAccountId;
    FogEnabled = packet.FogEnabled;
    IsSpectator = packet.IsSpectator;
    SpectatorDelayed = packet.SpectatorDelayed;

    Grid = new Grid(WorldSize);
    Troops = CreateTroopManager(WorldSize);
    _cityPositions.Clear();
    _fogMask = packet.FogMask is { Length: > 0 } fog ? [.. fog] : [];

    var cells = WorldSize * WorldSize;
    var tileCount = Math.Min(cells, (uint)packet.Tiles.Length);
    for (var i = 0u; i < tileCount; i++) {
      var tile = new Tile { Raw = packet.Tiles[i] };
      Grid[i] = tile;
      if (tile.Kind == TileKind.Village && tile.City != 0)
        _cityPositions[(uint)tile.City] = Grid.IndexToGridPosition(i);
    }

    var troopCount = Math.Min(cells, (uint)packet.Troops.Length);
    for (var i = 0u; i < troopCount; i++)
      Troops.SetRaw(i, packet.Troops[i]);

    TileOverlays = new byte[cells];
    if (packet.TileOverlays is { Length: > 0 } overlays)
      Array.Copy(overlays, TileOverlays, Math.Min((int)cells, overlays.Length));

    TroopStatuses = new byte[cells];
    if (packet.TroopStatuses is { Length: > 0 } statuses)
      Array.Copy(statuses, TroopStatuses, Math.Min((int)cells, statuses.Length));

    _players.Clear();
    _players.AddRange(packet.Players);
    MyPlayerId = _players.FirstOrDefault(p => p.AccountId == myAccountId)?.PlayerId ?? 0;
    RefreshCachedState();
  }

  public void ApplyUpdate(GameUpdate update) {
    ArgumentNullException.ThrowIfNull(update);

    var cells = Grid.Size * Grid.Size;
    foreach (var tileUpdate in update.Tiles) {
      if (tileUpdate.Index >= cells) continue;

      var oldTile = Grid[tileUpdate.Index];
      var newTile = new Tile { Raw = tileUpdate.Tile };
      var position = Grid.IndexToGridPosition(tileUpdate.Index);

      if (oldTile.Kind == TileKind.Village && oldTile.City != 0 &&
          (newTile.Kind != TileKind.Village || newTile.City != oldTile.City))
        _cityPositions.Remove((uint)oldTile.City);

      Grid[tileUpdate.Index] = newTile;
      Troops.SetRaw(tileUpdate.Index, tileUpdate.Troop);
      if (tileUpdate.Index < TileOverlays.Length)
        TileOverlays[tileUpdate.Index] = tileUpdate.Overlay;
      if (tileUpdate.Index < TroopStatuses.Length)
        TroopStatuses[tileUpdate.Index] = tileUpdate.TroopStatus;

      if (HasFog && (tileUpdate.Tile != 0 || tileUpdate.Troop != 0)) {
        var byteIndex = (int)(tileUpdate.Index >> 3);
        if (byteIndex < _fogMask.Length)
          _fogMask[byteIndex] |= (byte)(1 << (int)(tileUpdate.Index & 7));
      }

      if (newTile.Kind == TileKind.Village && newTile.City != 0)
        _cityPositions[(uint)newTile.City] = position;
    }

    UpdatePlayers(update.Players);
    RefreshCachedState();
  }

  public void ApplyTurnStarted(TurnStartedPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);

    Turn = packet.Turn;
    CurrentPlayerId = packet.PlayerId;
    ApplyUpdate(packet.Update);
  }

  public void ApplyGameOver(GameOverPacket packet) {
    ArgumentNullException.ThrowIfNull(packet);

    Over = true;
    Winner = packet.Winner;
    UpdatePlayers(packet.Players);
    RefreshCachedState();
  }

  public GamePlayerData? GetPlayer(uint playerId) {
    if (playerId == 0) return null;
    for (var i = 0; i < _players.Count; i++) {
      if (_players[i].PlayerId == playerId) return _players[i];
    }
    return null;
  }

  public bool AreTeammates(uint a, uint b) =>
    a != b && GetPlayer(a) is { TeamId: > 0 } playerA && GetPlayer(b) is { } playerB &&
    playerA.TeamId == playerB.TeamId;

  public bool AreAllies(uint a, uint b) =>
    a == b || AreTeammates(a, b) || (GetPlayer(a)?.PeaceAllies.Contains(b) ?? false);

  public bool HasEmbassy(uint from, uint to) =>
    GetPlayer(from)?.Embassies.Contains(to) ?? false;

  public bool HasPendingPeaceFrom(uint viewer, uint offerer) =>
    GetPlayer(viewer)?.PendingPeaceFrom.Contains(offerer) ?? false;

  public bool IsAttackLocked(uint attacker, uint target) =>
    GetPlayer(attacker)?.AttackLockedTargets.Contains(target) ?? false;

  public bool CanEstablishEmbassy(uint targetId) =>
    IsMyTurn && !IsSpectator && MyPlayer is { Alive: true } me && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && !AreTeammates(MyPlayerId, targetId) &&
    HasEffectiveTech(MyPlayerId, "diplomacy") && !HasEmbassy(MyPlayerId, targetId) &&
    !IsAttackLocked(MyPlayerId, targetId) && me.Stars >= 5;

  public bool CanOfferPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && MyPlayer is { Alive: true } && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && !AreAllies(MyPlayerId, targetId) &&
    !HasPendingPeaceFrom(MyPlayerId, targetId) && !HasPendingPeaceFrom(targetId, MyPlayerId) &&
    HasEffectiveTech(MyPlayerId, "diplomacy");

  public bool CanAcceptPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && targetId != MyPlayerId &&
    GetPlayer(targetId) is { Alive: true } && HasPendingPeaceFrom(MyPlayerId, targetId);

  public bool CanBreakPeace(uint targetId) =>
    IsMyTurn && !IsSpectator && targetId != MyPlayerId && !AreTeammates(MyPlayerId, targetId) &&
    (MyPlayer?.PeaceAllies.Contains(targetId) ?? false);

  public (int StealStars, int RebelCount, string RebelKind)? GetInfiltratePreview(
    Vector2I attackerPos,
    Vector2I targetPos) {
    if (!IsMyTurn || IsSpectator || !IsInside(attackerPos) || !IsInside(targetPos) || attackerPos == targetPos)
      return null;

    var attacker = Troops[attackerPos];
    if (!attacker.IsValid() || attacker.Player != MyPlayerId || attacker.Attacked) return null;

    var attackerDef = Troops[attacker.Type];
    if (!attackerDef.Skills.HasSkill(Skill.Infiltrate)) return null;
    if (attacker.Moved && !attackerDef.Skills.HasSkill(Skill.Dash)) return null;

    var distance = Math.Max(Math.Abs(attackerPos.X - targetPos.X), Math.Abs(attackerPos.Y - targetPos.Y));
    if (distance > (int)attackerDef.Range) return null;

    if (GetCityAt(targetPos) is not { } city || city.Owner <= 0 || city.Owner == (int)MyPlayerId) return null;
    var ownerId = (uint)city.Owner;
    if (AreAllies(MyPlayerId, ownerId) || IsAttackLocked(MyPlayerId, ownerId)) return null;

    var victim = GetPlayer(ownerId);
    var stealStars = victim != null ? Math.Clamp(victim.Stars, 0, city.Level) : city.Level;
    var rebelCount = Math.Clamp(city.Level, 2, 4);
    var rebelKind = attackerDef.Skills.HasSkill(Skill.Water) ? "Pirates" : "Daggers";
    return (stealStars, rebelCount, rebelKind);
  }

  public bool IsInside(Vector2I pos) =>
    pos.X >= 0 && pos.X < (int)WorldSize && pos.Y >= 0 && pos.Y < (int)WorldSize;

  public TileOverlay GetOverlay(Vector2I pos) {
    if (!IsInside(pos)) return TileOverlay.None;
    var index = Grid.GridPositionToIndex(pos);
    return index < TileOverlays.Length ? (TileOverlay)TileOverlays[index] : TileOverlay.None;
  }

  public TroopStatusFlags GetTroopStatus(Vector2I pos) {
    if (!IsInside(pos)) return TroopStatusFlags.None;
    var index = Grid.GridPositionToIndex(pos);
    return index < TroopStatuses.Length ? (TroopStatusFlags)TroopStatuses[index] : TroopStatusFlags.None;
  }

  public bool IsTileExplored(uint index) {
    if (!HasFog) return true;
    var byteIndex = (int)(index >> 3);
    return byteIndex < _fogMask.Length && (_fogMask[byteIndex] & (1 << (int)(index & 7))) != 0;
  }

  public bool IsTileExplored(Vector2I pos) =>
    IsInside(pos) && IsTileExplored(Grid.GridPositionToIndex(pos));

  public bool HasUnexploredNeighbor(Vector2I pos, int radius = 2) {
    if (!HasFog || radius < 0 || WorldSize == 0) return false;

    var maxCoord = (int)WorldSize - 1;
    var minX = Math.Max(0, pos.X - radius);
    var maxX = Math.Min(maxCoord, pos.X + radius);
    var minY = Math.Max(0, pos.Y - radius);
    var maxY = Math.Min(maxCoord, pos.Y + radius);

    for (var y = minY; y <= maxY; y++) {
      for (var x = minX; x <= maxX; x++) {
        if (!IsTileExplored(Grid.GridPositionToIndex(x, y))) return true;
      }
    }

    return false;
  }

  public CityData? GetCityAt(Vector2I pos) {
    if (!IsInside(pos)) return null;
    var tile = Grid[pos];
    return tile.Kind == TileKind.Village && tile.City != 0 ? tile.GetCustomData<CityData>() : null;
  }

  public CityData? GetCityById(uint cityId) =>
    _cityPositions.TryGetValue(cityId, out var pos) ? GetCityAt(pos) : null;

  public Vector2I? FindMyCapital() {
    if (MyPlayerId == 0) return null;

    Vector2I? fallbackCity = null;
    foreach (var pos in _cityPositions.Values) {
      var city = GetCityAt(pos);
      if (city is not { } c || c.Owner != (int)MyPlayerId) continue;
      if (c.Capital) return pos;
      fallbackCity ??= pos;
    }

    if (fallbackCity != null) return fallbackCity;

    var cells = Grid.Size * Grid.Size;
    for (var i = 0u; i < cells; i++) {
      if (Grid[i].Owner == (int)MyPlayerId) return Grid.IndexToGridPosition(i);
    }

    return null;
  }

  public Vector2I? FindPendingRewardCity() {
    if (IsSpectator || MyPlayerId == 0) return null;

    foreach (var pos in _cityPositions.Values) {
      if (GetCityAt(pos) is { } city && city.Owner == (int)MyPlayerId && city.PendingRewardLevel >= 2)
        return pos;
    }

    return null;
  }

  public uint OwnedCities(uint playerId) {
    var count = 0u;
    foreach (var pos in _cityPositions.Values) {
      if (GetCityAt(pos) is { } city && city.Owner == (int)playerId) count++;
    }
    return count;
  }

  public int Income(uint playerId) {
    var income = 0;
    foreach (var pos in _cityPositions.Values) {
      if (GetCityAt(pos) is { } city && city.Owner == (int)playerId) income += city.Stars;
    }
    return income + DiplomacyIncome(playerId);
  }

  public int DiplomacyIncome(uint playerId) {
    if (GetPlayer(playerId) is not { Alive: true } player) return 0;
    var income = 0;

    foreach (var p in _players) {
      if (!p.Alive) continue;
      foreach (var targetId in p.Embassies) {
        if (p.PlayerId != playerId && targetId != playerId) continue;
        if (GetPlayer(targetId)?.Alive != true) continue;
        income += p.PeaceAllies.Contains(targetId) ? 4 : 2;
      }
    }

    foreach (var allyId in player.PeaceAllies) {
      if (allyId != playerId && GetPlayer(allyId)?.Alive == true)
        income += 2;
    }

    return income;
  }

  public bool HasTech(uint playerId, string techId) =>
    GetPlayer(playerId)?.ResearchedTechs.Contains(techId) ?? false;

  public bool HasEffectiveTech(uint playerId, string techId) =>
    HasTech(playerId, techId) ||
    (techId == TroopMovement.HUNTING && HasTech(playerId, TroopMovement.FOREST_MAGIC)) ||
    (techId == "forestry" && HasTech(playerId, "sanctuary")) ||
    (techId == "chivalry" && HasTech(playerId, "dragon_taming")) ||
    (techId == "organization" && HasTech(playerId, "mycelium")) ||
    (techId == "fishing" && HasTech(playerId, "frostwork"));

  public uint MaxHpOf(TroopData troop) => Troops[troop.Type].MaxHp + (troop.Veteran ? 5u : 0u);

  public bool HasUnactedUnits() => UnactedUnitCount > 0;

  public bool CanUnitAct(Vector2I pos) {
    if (!IsMyTurn || !IsInside(pos)) return false;

    var troop = Troops[pos];
    if (!troop.IsValid() || troop.Player != MyPlayerId) return false;
    return CanUnitAct(pos, troop);
  }

  public Vector2I? FindNextUnactedUnit(Vector2I? afterPos) {
    if (!IsMyTurn) return null;

    var hasAfter = afterPos is { } p && IsInside(p);
    var afterIndex = hasAfter ? Grid.GridPositionToIndex(afterPos!.Value) : 0u;
    Vector2I? firstMatch = null;

    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != MyPlayerId) continue;

      var pos = Grid.IndexToGridPosition(index);
      if (!CanUnitAct(pos, troop)) continue;

      if (!hasAfter || index > afterIndex) return pos;
      firstMatch ??= pos;
    }

    return firstMatch;
  }

  public HashSet<Vector2I> GetReachableTiles(Vector2I from) {
    if (!IsMyTurn || IsSpectator || !IsInside(from)) return [];
    var troop = Troops[from];
    if (!troop.IsValid() || troop.Player != MyPlayerId || troop.Moved ||
        GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen))
      return [];
    if (troop.Attacked && !Troops[troop.Type].Skills.HasSkill(Skill.Escape)) return [];

    var canClimb = HasEffectiveTech(MyPlayerId, TechIds.CLIMBING);
    var canNavigate = HasEffectiveTech(MyPlayerId, TroopMovement.NAVIGATION);
    return new TroopMovement(Troops, Grid).ReachableTiles(
      from, canClimb, canNavigate, canEmbark: true, canDisembark: true, areAllies: AreAllies,
      tileOverlays: TileOverlays, troopStatuses: TroopStatuses, tribeOfPlayer: TribeOfPlayer);
  }

  public List<AttackTargetInfo> GetAttackableTargets(Vector2I from) {
    var targets = new List<AttackTargetInfo>();
    if (!IsMyTurn || IsSpectator || !IsInside(from)) return targets;

    var attacker = Troops[from];
    if (!attacker.IsValid() || attacker.Player != MyPlayerId || attacker.Attacked ||
        GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen))
      return targets;

    var attackerDef = Troops[attacker.Type];
    var canConvert = attackerDef.Skills.HasSkill(Skill.Convert);
    var canInfiltrate = attackerDef.Skills.HasSkill(Skill.Infiltrate);
    if ((attacker.Moved && !attackerDef.Skills.HasSkill(Skill.Dash)) ||
        (attackerDef.Attack == 0 && !canConvert && !canInfiltrate))
      return targets;

    var attackerMaxHp = MaxHpOf(attacker);
    var range = (int)attackerDef.Range;
    var minY = Math.Max(0, from.Y - range);
    var maxY = Math.Min((int)WorldSize - 1, from.Y + range);
    var minX = Math.Max(0, from.X - range);
    var maxX = Math.Min((int)WorldSize - 1, from.X + range);

    for (var y = minY; y <= maxY; y++) {
      for (var x = minX; x <= maxX; x++) {
        var pos = new Vector2I(x, y);
        if (pos == from) continue;

        if (canInfiltrate) {
          if (GetInfiltratePreview(from, pos) != null)
            targets.Add(new AttackTargetInfo(pos, 0u, 0u, false, true));
          continue;
        }

        var defender = Troops[pos];
        if (!defender.IsValid() || defender.Player == attacker.Player ||
            AreAllies(attacker.Player, defender.Player) || IsAttackLocked(attacker.Player, defender.Player))
          continue;

        if (canConvert) {
          targets.Add(new AttackTargetInfo(pos, 0u, 0u, false, false));
          continue;
        }

        var defenderDef = Troops[defender.Type];
        var defenderMaxHp = MaxHpOf(defender);
        var defenderBonus = DefenseBonus(pos, defender, defenderDef);

        DamageCalculator.ComputeMeleeDamage(attackerDef.Attack, attacker.Hp, attackerMaxHp,
          defenderDef.Defense, defender.Hp, defenderMaxHp,
          out var attackDamage, out var defenseDamage, defenderBonus);

        var killsTarget = attackDamage >= defender.Hp;
        var distance = Math.Max(Math.Abs(from.X - pos.X), Math.Abs(from.Y - pos.Y));
        var retaliation = !killsTarget && !attackerDef.Skills.HasSkill(Skill.Surprise) &&
          distance <= defenderDef.Range && defenderDef.Attack > 0
          ? defenseDamage
          : 0u;
        var killsAttacker = !killsTarget && retaliation >= attacker.Hp;

        targets.Add(new AttackTargetInfo(pos, attackDamage, retaliation, killsTarget, killsAttacker));
      }
    }

    return targets;
  }

  public bool CanCaptureAt(Vector2I pos) {
    if (!IsMyTurn || IsSpectator || !IsInside(pos)) return false;

    var troop = Troops[pos];
    if (!troop.IsValid() || troop.Player != MyPlayerId || troop.Moved || troop.Attacked ||
        GetTroopStatus(pos).HasFlag(TroopStatusFlags.Frozen))
      return false;

    if (GetCityAt(pos) is not { } city || city.Owner == (int)MyPlayerId) return false;
    return city.Owner <= 0 || !AreAllies(MyPlayerId, (uint)city.Owner);
  }

  public List<BuildOption> GetBuildOptions(Vector2I pos) {
    var options = new List<BuildOption>();
    if (IsSpectator || !IsInside(pos) || !IsTileExplored(pos)) return options;

    var tile = Grid[pos];
    var myStars = MyPlayer?.Stars ?? 0;

    var overlay = GetOverlay(pos);
    foreach (var type in _buildingTypes) {
      if (Buildings[type] is not { } building) continue;

      if (type == BuildingType.Road) {
        if ((tile.Kind != TileKind.Field && tile.Kind != TileKind.Forest) || tile.Roads) continue;
        if (building.RequiredTech != null && !IsTechInMyTree(building.RequiredTech)) continue;
        var reason = RoadDisabledReason(tile, building, myStars);
        options.Add(new BuildOption(type, TechCatalog.BuildingDisplayName(type), building.Cost, 0,
          reason == null, reason));
        continue;
      }

      if (building.RequiredTech != null && !IsTechInMyTree(building.RequiredTech))
        continue;

      var kindMatches = type switch {
        BuildingType.WaterTemple => tile.Kind is TileKind.Water or TileKind.Ocean,
        BuildingType.Outpost => tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice,
        BuildingType.Algae => tile.Kind is TileKind.Water or TileKind.Ocean &&
                              overlay is not (TileOverlay.Ice or TileOverlay.Algae),
        BuildingType.IceBank => tile.Kind == building.Kind ||
                                (tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice),
        _ => tile.Kind == building.Kind,
      };
      if (!kindMatches) continue;

      if (type == BuildingType.Fungi) {
        if (overlay != TileOverlay.Spores && tile.Modifier != (int)FieldTileModifier.Crop)
          continue;
      } else if (building.RequiresResource != ResourceType.None &&
                 (!BuildingManager.TryGetResourceTile(building.RequiresResource, out _, out var resourceModifier) ||
                  tile.Modifier != resourceModifier)) {
        continue;
      }

      var disabledReason = StructureDisabledReason(type, tile, building, myStars);
      var populationGain = building.Population +
        (building.AdjacentPopulation * (uint)CountAdjacentMatching(pos, building.AdjacentTo));
      options.Add(new BuildOption(type, TechCatalog.BuildingDisplayName(type), building.Cost, populationGain,
        disabledReason == null, disabledReason));
    }

    return options;
  }

  public List<TrainOption> GetTrainOptions(Vector2I cityPos) {
    var options = new List<TrainOption>();
    if (IsSpectator || !IsInside(cityPos) || GetCityAt(cityPos) is not { } city || city.Owner != (int)MyPlayerId)
      return options;

    var occupied = Troops[cityPos].IsValid();
    var full = city.Troops >= city.Level + 1;
    var myStars = MyPlayer?.Stars ?? 0;

    var myTribe = TribeOfPlayer(MyPlayerId);
    foreach (var type in _troopTypes) {
      if (!Troops.IsRegistered(type)) continue;
      var stats = Troops[type];
      if (stats.Cost == 0) continue;
      if (type == TroopType.IceArcher && myTribe != TribeType.Polaris) continue;
      if (stats.RequiredTech != null && !IsTechInMyTree(stats.RequiredTech)) continue;

      string? reason = null;
      if (!IsMyTurn)
        reason = "Not your turn";
      else if (occupied)
        reason = "City tile occupied";
      else if (stats.RequiredTech != null && !HasEffectiveTech(MyPlayerId, stats.RequiredTech))
        reason = $"Requires {DisplayRequiredTechName(MyPlayerId, stats.RequiredTech)}";
      else if (full)
        reason = "City is full";
      else if (myStars < (int)stats.Cost)
        reason = $"Need {stats.Cost} stars";

      options.Add(new TrainOption(type, TechCatalog.TroopDisplayName(type), stats, reason == null, reason));
    }

    return options;
  }

  public List<TileActionOption> GetTileActionOptions(Vector2I pos) {
    var options = new List<TileActionOption>();
    if (IsSpectator || MyPlayerId == 0 || !IsInside(pos) || !IsTileExplored(pos)) return options;

    var tile = Grid[pos];
    var myStars = MyPlayer?.Stars ?? 0;

    var troop = Troops[pos];
    if (troop.IsValid() && troop.Player == MyPlayerId && !troop.Moved && !troop.Attacked &&
        HasTech(MyPlayerId, "free_spirit")) {
      var refund = Troops[troop.Type].Cost / 2u;
      string? reason = !IsMyTurn ? "Not your turn" : null;
      var description = refund > 0 ? $"Disband unit (+{refund}★)" : "Disband unit";
      options.Add(new TileActionOption(TileActionKind.Disband, "Disband", 0u, description, reason == null, reason));
    }

    if (tile.Owner == (int)MyPlayerId && tile.Kind == TileKind.Field && tile.Building == 0 &&
        tile.Modifier == 0 && !tile.Ruin && HasTech(MyPlayerId, "spiritualism")) {
      string? reason = !IsMyTurn ? "Not your turn" : (myStars < 5 ? "Need 5 stars" : null);
      options.Add(new TileActionOption(TileActionKind.GrowForest, "Grow Forest", 5u,
        "Plant a forest on this field", reason == null, reason));
    }

    if (tile.Owner == (int)MyPlayerId && tile.Kind == TileKind.Forest && tile.Building == 0 &&
        !tile.Ruin && HasTech(MyPlayerId, TroopMovement.CHIVALRY)) {
      string? reason = !IsMyTurn ? "Not your turn" : (myStars < 5 ? "Need 5 stars" : null);
      options.Add(new TileActionOption(TileActionKind.BurnForest, "Burn Forest", 5u,
        "Clear forest into fertile crop field", reason == null, reason));
    }

    if (tile.Owner == (int)MyPlayerId && tile.Building != 0 && tile.Wonder == Wonder.None &&
        tile.Kind != TileKind.Village && HasTech(MyPlayerId, "construction")) {
      string? reason = !IsMyTurn ? "Not your turn" : null;
      options.Add(new TileActionOption(TileActionKind.DestroyBuilding, "Destroy Building", 0u,
        "Remove this structure to free the tile", reason == null, reason));
    }

    if (GetOverlay(pos) == TileOverlay.Ice && MyPlayer is { } me && (TribeType)me.Tribe != TribeType.Polaris) {
      var sawFriendly = false;
      var hasReady = false;
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          var candidate = pos + new Vector2I(dx, dy);
          if (!IsInside(candidate)) continue;
          var t = Troops[candidate];
          if (!t.IsValid() || t.Player != MyPlayerId) continue;
          sawFriendly = true;
          if (!t.Moved && !t.Attacked && !GetTroopStatus(candidate).HasFlag(TroopStatusFlags.Frozen)) {
            hasReady = true;
            break;
          }
        }
        if (hasReady) break;
      }

      if (sawFriendly) {
        var available = IsMyTurn && hasReady;
        string? reason = !IsMyTurn
          ? "Not your turn"
          : !hasReady
            ? "No ready unit nearby"
            : null;
        options.Add(new TileActionOption(
          TileActionKind.BreakIce,
          "Break Ice",
          0u,
          "Shatter ice back into water (uses unit action)",
          available,
          reason));
      }
    }

    if (troop.IsValid() && troop.Player == MyPlayerId && Troops[troop.Type].Skills.HasSkill(Skill.Explode)) {
      var isFrozen = GetTroopStatus(pos).HasFlag(TroopStatusFlags.Frozen);
      string? reason = !IsMyTurn
        ? "Not your turn"
        : isFrozen
          ? "Unit is frozen"
          : troop.Attacked
            ? "Unit already attacked"
            : null;
      options.Add(new TileActionOption(
        TileActionKind.Explode,
        "Explode",
        0u,
        "Detonate to damage & poison adjacent enemies (leaves Spores/Algae)",
        reason == null,
        reason));
    }

    return options;
  }

  public List<TechNodeInfo> GetTechTreeForMe() {
    var me = MyPlayer;
    var techTree = new TechTree(_myTechTreeDefinition);
    if (me?.ResearchedTechs != null) {
      foreach (var techId in me.ResearchedTechs)
        techTree.Research(techId);
    }

    var cities = OwnedCities(MyPlayerId);
    var stars = me?.Stars ?? 0;
    var nodes = new List<TechNodeInfo>(_branchTypes.Length * SubTreeTech.MAX_NODES);

    foreach (var branch in _branchTypes) {
      var subTree = techTree[branch];
      for (var slot = 0; slot < subTree.Nodes.Count; slot++) {
        var node = subTree.Nodes[slot];
        var cost = subTree.ComputeCost(node.Id, cities) ?? 0u;
        nodes.Add(new TechNodeInfo(
          branch,
          slot,
          node.Tier,
          node.Id,
          TechCatalog.TechDisplayName(node.Id),
          TechCatalog.TechDescription(node.Id, Buildings, Troops),
          cost,
          node.Researched,
          subTree.CanResearch(node.Id),
          stars >= (int)cost));
      }
    }

    return nodes;
  }

  private TroopManager CreateTroopManager(uint size) {
    var manager = new TroopManager(size);
    manager.RegisterTroops(_troopsData);
    return manager;
  }

  private void UpdatePlayers(List<GamePlayerData> updated) {
    foreach (var player in updated) {
      var index = _players.FindIndex(p => p.PlayerId == player.PlayerId);
      if (index >= 0) _players[index] = player;
      else _players.Add(player);

      if (MyPlayerId == 0 && player.AccountId == MyAccountId)
        MyPlayerId = player.PlayerId;
    }
  }

  private void RefreshCachedState() {
    var me = MyPlayer;
    var tribe = me != null ? (TribeType)me.Tribe : (TribeType?)null;
    if (_myTechTreeIds.Count == 0 || tribe != _cachedTechTribe) {
      _cachedTechTribe = tribe;
      _myTechTreeDefinition = me != null && _tribes[(TribeType)me.Tribe] is { TechOverrides: { Count: > 0 } overrides }
        ? TechTreeDefinition.Override(overrides)
        : TechTreeDefinition;

      _myTechTreeIds.Clear();
      foreach (var branch in _branchTypes) {
        foreach (var id in _myTechTreeDefinition[branch])
          _myTechTreeIds.Add(id);
      }
    }

    if (!IsMyTurn) {
      UnactedUnitCount = 0;
      return;
    }

    var count = 0;
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player != MyPlayerId) continue;
      if (CanUnitAct(Grid.IndexToGridPosition(index), troop)) count++;
    }
    UnactedUnitCount = count;
  }

  private TribeType TribeOfPlayer(uint playerId) =>
    GetPlayer(playerId) is { } p ? (TribeType)p.Tribe : TribeType.Imperius;

  private bool CanUnitAct(Vector2I pos, TroopData troop) {
    if (GetTroopStatus(pos).HasFlag(TroopStatusFlags.Frozen)) return false;
    if (CanCaptureAt(pos)) return true;
    if (HasAnyReachableAdjacentTile(pos, troop)) return true;
    if (HasAnyAttackableTarget(pos, troop)) return true;
    return false;
  }

  private bool HasAnyReachableAdjacentTile(Vector2I pos, TroopData troop) {
    if (troop.Moved || GetTroopStatus(pos).HasFlag(TroopStatusFlags.Frozen)) return false;

    var troopDef = Troops[troop.Type];
    if (troop.Attacked && !troopDef.Skills.HasSkill(Skill.Escape)) return false;
    if (troopDef.Movement == 0) return false;

    var canClimb = HasEffectiveTech(MyPlayerId, TechIds.CLIMBING);
    var canNavigate = HasEffectiveTech(MyPlayerId, TroopMovement.NAVIGATION);
    var isNaval = troopDef.Skills.HasSkill(Skill.Water);
    var isFlying = troopDef.Skills.HasSkill(Skill.Fly);
    var isAmphibious = troopDef.Skills.HasSkill(Skill.Amphibious);
    var canCarry = isNaval && troopDef.Skills.HasSkill(Skill.Carry);

    foreach (var direction in WrapperDirection.Directions) {
      var next = pos + direction;
      if (!IsInside(next) || Troops[next].IsValid()) continue;

      var nextTile = Grid[next];
      var nextOverlay = GetOverlay(next);
      var isEmbarkTile = !isNaval && !isFlying && !isAmphibious && nextOverlay != TileOverlay.Ice &&
                         TroopMovement.IsFriendlyPort(nextTile, troop.Player, AreAllies);
      var isDisembarkTile = canCarry && TroopMovement.IsLandTile(nextTile, canClimb);
      var canStep = isEmbarkTile || isDisembarkTile ||
        (troopDef.Skills.CanEnter(nextTile, canClimb, canNavigate, nextOverlay) &&
         CanCrossBridgeInto(nextTile, direction));
      if (canStep) return true;
    }

    return false;
  }

  private bool HasAnyAttackableTarget(Vector2I pos, TroopData troop) {
    if (troop.Attacked || GetTroopStatus(pos).HasFlag(TroopStatusFlags.Frozen)) return false;

    var troopDef = Troops[troop.Type];
    var canConvert = troopDef.Skills.HasSkill(Skill.Convert);
    var canInfiltrate = troopDef.Skills.HasSkill(Skill.Infiltrate);
    if ((troop.Moved && !troopDef.Skills.HasSkill(Skill.Dash)) ||
        (troopDef.Attack == 0 && !canConvert && !canInfiltrate))
      return false;

    var range = (int)troopDef.Range;
    var minY = Math.Max(0, pos.Y - range);
    var maxY = Math.Min((int)WorldSize - 1, pos.Y + range);
    var minX = Math.Max(0, pos.X - range);
    var maxX = Math.Min((int)WorldSize - 1, pos.X + range);

    for (var y = minY; y <= maxY; y++) {
      for (var x = minX; x <= maxX; x++) {
        var target = new Vector2I(x, y);
        if (target == pos) continue;

        if (canInfiltrate) {
          if (GetInfiltratePreview(pos, target) != null) return true;
          continue;
        }

        var defender = Troops[target];
        if (defender.IsValid() && defender.Player != troop.Player &&
            !AreAllies(troop.Player, defender.Player) && !IsAttackLocked(troop.Player, defender.Player))
          return true;
      }
    }

    return false;
  }

  private static bool CanCrossBridgeInto(Tile tile, Vector2I direction) {
    if (!tile.Roads || tile.Kind != TileKind.Water) return true;
    return tile.GetCustomData<BridgeData>().Direction switch {
      BridgeDirection.Vertical when direction.X != 0 && direction.Y == 0 => false,
      BridgeDirection.Horizontal when direction.X == 0 && direction.Y != 0 => false,
      _ => true,
    };
  }

  private float DefenseBonus(Vector2I position, TroopData defender, Troop defenderDef) {
    if (defenderDef.Skills.HasSkill(Skill.Fortify)) {
      var city = GetCityAt(position);
      if (city is { } c && c.Owner == (int)defender.Player)
        return c.Wall ? 4.0f : 1.5f;
    }

    var tile = Grid[position];
    if (tile.Kind == TileKind.Forest && HasEffectiveTech(defender.Player, "archery")) return 1.5f;
    if (tile.Kind == TileKind.Mountain && HasEffectiveTech(defender.Player, TechIds.CLIMBING)) return 1.5f;
    if (tile.Kind is TileKind.Water or TileKind.Ocean && HasEffectiveTech(defender.Player, "aquatism")) return 1.5f;
    return 1.0f;
  }

  private string? RoadDisabledReason(Tile tile, Building road, int myStars) {
    if (!IsMyTurn) return "Not your turn";
    if (tile.Owner != (int)MyPlayerId && tile.Owner != 0) return "Tile not owned";
    if (road.RequiredTech != null && !HasEffectiveTech(MyPlayerId, road.RequiredTech))
      return $"Requires {DisplayRequiredTechName(MyPlayerId, road.RequiredTech)}";
    if (myStars < (int)road.Cost) return $"Need {road.Cost} stars";
    return null;
  }

  private string? StructureDisabledReason(BuildingType type, Tile tile, Building building, int myStars) {
    if (!IsMyTurn) return "Not your turn";
    if (tile.Owner != (int)MyPlayerId) return "Tile not owned";
    if (tile.City == 0 || GetCityById((uint)tile.City)?.Owner != (int)MyPlayerId) return "Not in your city";
    if (tile.Building != 0) return "Tile occupied";
    if (building.RequiredTech != null && !HasEffectiveTech(MyPlayerId, building.RequiredTech))
      return $"Requires {DisplayRequiredTechName(MyPlayerId, building.RequiredTech)}";
    if (type == BuildingType.IceBank && HasIceBank(MyPlayerId))
      return "Already built";
    if (building.UniquePerCity && building.TileBuilding != 0 &&
        CityHasBuilding((uint)tile.City, tile.Kind, building.TileBuilding))
      return "Already built in city";
    if (myStars < (int)building.Cost) return $"Need {building.Cost} stars";
    return null;
  }

  private bool IsTechInMyTree(string requiredTech) =>
    _myTechTreeIds.Contains(requiredTech) || requiredTech switch {
      TroopMovement.HUNTING => _myTechTreeIds.Contains(TroopMovement.FOREST_MAGIC),
      "forestry" => _myTechTreeIds.Contains("sanctuary"),
      "chivalry" => _myTechTreeIds.Contains("dragon_taming"),
      "organization" => _myTechTreeIds.Contains("mycelium"),
      "fishing" => _myTechTreeIds.Contains("frostwork"),
      _ => false,
    };

  private bool HasIceBank(uint playerId) {
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var t = Grid[index];
      if (t.Owner == (int)playerId && t.Building == (int)FieldTileBuilding.Altar &&
          (t.Kind == TileKind.Field || t.Kind is TileKind.Water or TileKind.Ocean))
        return true;
    }
    return false;
  }

  private string DisplayRequiredTechName(uint playerId, string requiredTech) {
    var displayTechId = requiredTech;
    if (GetPlayer(playerId) is { } player) {
      displayTechId = (TribeType)player.Tribe switch {
        TribeType.Elyrion => requiredTech switch {
          TroopMovement.HUNTING => TroopMovement.FOREST_MAGIC,
          "forestry" => "sanctuary",
          "chivalry" => "dragon_taming",
          _ => requiredTech,
        },
        TribeType.Polaris => requiredTech == "fishing" ? "frostwork" : requiredTech,
        TribeType.Cymanti => requiredTech == "organization" ? "mycelium" : requiredTech,
        _ => requiredTech,
      };
    }
    return TechCatalog.TechDisplayName(displayTechId);
  }

  private int CountAdjacentMatching(Vector2I position, BuildingType? adjacentTo) {
    if (adjacentTo == null || Buildings[adjacentTo.Value] is not { } adjacentBuilding) return 0;
    var count = 0;
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        var neighbor = position + new Vector2I(dx, dy);
        if (!IsInside(neighbor)) continue;
        var t = Grid[neighbor];
        if (t.Kind == adjacentBuilding.Kind && t.Building == adjacentBuilding.TileBuilding) count++;
      }
    }
    return count;
  }

  private bool CityHasBuilding(uint cityId, TileKind kind, int tileBuilding) {
    var cells = Grid.Size * Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var t = Grid[index];
      if (t.City == (int)cityId && t.Kind == kind && t.Building == tileBuilding) return true;
    }
    return false;
  }
}
