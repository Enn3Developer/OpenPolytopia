// cspell:words Aquarion Cymanti Polaris Juggernaut Tridention Gaami Mooni Hexapod Raychi Doomux frostwork
namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

public sealed class BotTurnContext {
  public const int MAX_ACTIONS_PER_TURN = 64;

  public int ActionsTaken { get; set; }
  public bool CheckedEasyBuildSkip;
  public bool SkipBuild;
  public bool CheckedEasyTechSkip;
  public bool SkipTech;
  public HashSet<uint> SkippedAttackers { get; } = [];
  public HashSet<string> FailedActions { get; } = [];
  public Random Rng { get; }

  public BotTurnContext(int? seed = null) => Rng = seed.HasValue ? new Random(seed.Value) : new Random();
}

public readonly record struct BotStepResult(
  bool TurnEnded,
  bool GameOver,
  Func<int, GameUpdate, IPacket?>? BuildBroadcastPacket,
  uint NextTurn,
  int NextPlayer);

/// <summary>Authoritative, fog-honest single-step AI controller for bot players.</summary>
public static class BotBrain {
  private const double EASY_SKIP_PROBABILITY = 0.35;

  private static readonly string[] _combatTechPriority = [
    "riding", "archery", "smithery", TroopMovement.CHIVALRY, "shields", "strategy",
    "mathematics", TroopMovement.NAVIGATION, TroopMovement.RAMMING, "aquatism",
    TroopMovement.SAILING, "trade", "diplomacy", "construction", TechIds.CLIMBING
  ];

  private static readonly TroopType[] _preferredUnits = [
    TroopType.Knight, TroopType.Swordsman, TroopType.Catapult, TroopType.Tridention,
    TroopType.Doomux, TroopType.Hexapod, TroopType.Rider, TroopType.Archer,
    TroopType.Defender, TroopType.BattleSled, TroopType.Warrior
  ];

  public static BotStepResult ExecuteNextStep(GameSession session, int botId, BotTurnContext ctx) {
    var game = session.Game;
    if (game.Over || game.CurrentPlayer != botId || game[botId] is not { Alive: true } bot)
      return new BotStepResult(true, game.Over, null, game.Turn, game.CurrentPlayer);

    if (ctx.ActionsTaken >= BotTurnContext.MAX_ACTIONS_PER_TURN)
      return FinishTurn(session, game, botId);

    var difficulty = bot.BotDifficulty;
    var visible = game.GetVisibleTiles(botId);

    // Phase 1: Pending city rewards and village/city captures.
    if (TryChooseReward(session, game, botId, difficulty, visible, ctx, out var rewardStep)) {
      ctx.ActionsTaken++;
      return rewardStep;
    }
    if (TryCapture(session, game, botId, ctx, out var captureStep)) {
      ctx.ActionsTaken++;
      return captureStep;
    }

    // Phase 2: Harvest / build highest-ROI affordable improvements.
    if (ShouldRunOptionalPhase(difficulty, ref ctx.CheckedEasyBuildSkip, ref ctx.SkipBuild, ctx.Rng) &&
        TryBuild(session, game, botId, bot, visible, ctx, out var buildStep)) {
      ctx.ActionsTaken++;
      return buildStep;
    }

    // Phase 3: Research affordable tech unlocking visible owned resources or combat/naval needs.
    if (ShouldRunOptionalPhase(difficulty, ref ctx.CheckedEasyTechSkip, ref ctx.SkipTech, ctx.Rng) &&
        TryResearch(session, game, botId, bot, visible, ctx, out var techStep)) {
      ctx.ActionsTaken++;
      return techStep;
    }

    // Phase 4: Focus-fire positive-EV combat (obeys fog & skips hidden Cloaks).
    if (TryAttack(session, game, botId, bot, difficulty, visible, ctx, out var attackStep)) {
      ctx.ActionsTaken++;
      return attackStep;
    }

    // Phase 5a: Move troops toward visible villages, ruins, non-hidden enemies, or fog frontier.
    if (TryMove(session, game, botId, bot, visible, ctx, out var moveStep)) {
      ctx.ActionsTaken++;
      return moveStep;
    }

    // Phase 5b: Train troops in open owned cities.
    if (TryTrain(session, game, botId, bot, visible, ctx, out var trainStep)) {
      ctx.ActionsTaken++;
      return trainStep;
    }

    return FinishTurn(session, game, botId);
  }

  private static bool ShouldRunOptionalPhase(byte difficulty, ref bool checkedSkip, ref bool skip, Random rng) {
    if (difficulty != 1) return true;
    if (!checkedSkip) {
      checkedSkip = true;
      skip = rng.NextDouble() < EASY_SKIP_PROBABILITY;
    }
    return !skip;
  }

  private static BotStepResult FinishTurn(GameSession session, Game game, int botId) {
    var result = game.EndTurn(botId);
    if (result.GameOver)
      return new BotStepResult(true, true, null, result.Turn, 0);

    var gameId = session.Id;
    var turn = result.Turn;
    var nextPlayer = result.NextPlayer;
    return new BotStepResult(true, false,
      (_, update) => new TurnStartedPacket { GameId = gameId, Turn = turn, PlayerId = (uint)nextPlayer, Update = update },
      turn, nextPlayer);
  }

  private static bool TryChooseReward(GameSession session, Game game, int botId, byte difficulty,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    var totalCells = game.Grid.Size * game.Grid.Size;
    var exploredRatio = totalCells > 0 ? (double)visible.Count / totalCells : 1.0;

    foreach (var cityId in game.CityIdsOf(botId)) {
      var city = game.Cities[cityId];
      if (city.PendingRewardLevel < 2) continue;

      var cityPos = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
      var key = $"reward:{cityId}:{city.PendingRewardLevel}";
      if (ctx.FailedActions.Contains(key)) continue;

      uint choice = city.PendingRewardLevel switch {
        2 => exploredRatio < 0.25 ? 1u : 0u,
        3 => HasVisibleEnemyNear(game, botId, cityPos, 3, visible) ? 0u : 1u,
        4 => 0u,
        _ => 0u
      };
      if (difficulty == 1 && city.PendingRewardLevel == 2) choice = 0u;

      var result = game.ChooseCityReward(botId, cityPos, choice, out var level);
      if (result != GameActionResult.Ok) {
        ctx.FailedActions.Add(key);
        continue;
      }

      var gameId = session.Id;
      step = new BotStepResult(false, game.Over,
        (viewerId, update) => viewerId == 0 || viewerId == botId || session.HasExplored(viewerId, cityPos)
          ? new CityRewardChosenPacket {
            GameId = gameId, PlayerId = (uint)botId, Position = cityPos, Level = (uint)level,
            Choice = choice, Update = update
          }
          : null,
        game.Turn, game.CurrentPlayer);
      return true;
    }
    return false;
  }

  private static bool TryCapture(GameSession session, Game game, int botId, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    foreach (var (index, troop) in game.Troops.Troops()) {
      if (troop.Player != (uint)botId || troop.Moved || troop.Attacked) continue;
      if (game.GetTroopStatus(index).HasFlag(TroopStatusFlags.Frozen)) continue;

      var pos = game.Grid.IndexToGridPosition(index);
      var tile = game.Grid[index];
      if (tile.Kind != TileKind.Village || tile.City == 0) continue;

      var city = game.Cities[(uint)tile.City];
      if (city.Owner == botId) continue;
      if (city.Owner != 0 && (game.AreAllies(botId, city.Owner) || game.IsAttackLocked(botId, city.Owner))) continue;

      var key = $"capture:{index}";
      if (ctx.FailedActions.Contains(key)) continue;

      var result = game.Capture(botId, pos);
      if (result.Result != GameActionResult.Ok) {
        ctx.FailedActions.Add(key);
        continue;
      }

      var gameId = session.Id;
      step = new BotStepResult(false, game.Over,
        (viewerId, update) => viewerId == 0 || viewerId == botId || viewerId == result.PreviousOwner ||
                              session.HasExplored(viewerId, pos)
          ? new CityCapturedPacket {
            GameId = gameId, PlayerId = (uint)botId, Position = pos,
            PreviousOwner = (uint)result.PreviousOwner, EliminatedPlayer = (uint)result.EliminatedPlayer,
            Update = update
          }
          : null,
        game.Turn, game.CurrentPlayer);
      return true;
    }
    return false;
  }

  private static bool TryBuild(GameSession session, Game game, int botId, PlayerState bot,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    Vector2I bestPos = default;
    BuildingType bestType = default;
    var bestScore = double.NegativeInfinity;
    var found = false;
    var ownedCityCount = game.OwnedCities(botId);

    foreach (var idx in visible) {
      var tile = game.Grid[idx];
      if (tile.Owner != botId || tile.City == 0 || tile.Building != 0) continue;
      var city = game.Cities[(uint)tile.City];
      if (city.Owner != botId) continue;
      var pos = game.Grid.IndexToGridPosition(idx);
      var overlay = game.GetOverlay(idx);

      foreach (var type in Enum.GetValues<BuildingType>()) {
        if (type == BuildingType.Road) continue;
        var key = $"build:{idx}:{(uint)type}";
        if (ctx.FailedActions.Contains(key)) continue;
        if (game.Buildings[type] is not { } b) continue;
        if (b.Cost > (uint)bot.Stars) continue;

        var kindMatches = type switch {
          BuildingType.WaterTemple => tile.Kind is TileKind.Water or TileKind.Ocean,
          BuildingType.Outpost => tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice,
          BuildingType.Algae => tile.Kind is TileKind.Water or TileKind.Ocean &&
                                overlay is not (TileOverlay.Ice or TileOverlay.Algae),
          BuildingType.IceBank => tile.Kind == b.Kind ||
                                  (tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice),
          _ => tile.Kind == b.Kind
        };
        if (!kindMatches) continue;

        if (type == BuildingType.Fungi) {
          if (overlay != TileOverlay.Spores && tile.Modifier != (int)FieldTileModifier.Crop) continue;
        }
        else if (b.RequiresResource != ResourceType.None &&
                 (!BuildingManager.TryGetResourceTile(b.RequiresResource, out _, out var resourceModifier) ||
                  tile.Modifier != resourceModifier)) {
          continue;
        }

        var requiredTech = type == BuildingType.Sanctuary ? TroopMovement.SANCTUARY : b.RequiredTech;
        if (requiredTech != null && !HasRequiredTech(bot, requiredTech)) continue;

        if (type == BuildingType.IceBank && HasAnyIceBank(game, botId)) continue;
        if (b.UniquePerCity && b.TileBuilding != 0 && CityHasBuilding(game, (uint)tile.City, tile.Kind, b.TileBuilding))
          continue;

        var adjacentCount = CountAdjacentMatching(game, pos, b.AdjacentTo);
        var popGain = b.Population + (b.AdjacentPopulation * (uint)adjacentCount);
        var levelsUp = city.Population + (int)popGain >= city.Level + 1;
        var score = (popGain / Math.Max(1.0, b.Cost)) + (levelsUp ? 3.0 : 0.0) + (b.IsTemple ? -0.5 : 0.0);
        if (type == BuildingType.Port && ownedCityCount >= 2) score += 0.4;

        if (score > bestScore) {
          bestScore = score;
          bestPos = pos;
          bestType = type;
          found = true;
        }
      }
    }

    if (!found) return false;
    var bestIdx = game.Grid.GridPositionToIndex(bestPos);
    var buildResult = game.Build(botId, bestPos, bestType);
    if (buildResult.Result != GameActionResult.Ok) {
      ctx.FailedActions.Add($"build:{bestIdx}:{(uint)bestType}");
      return false;
    }

    var gameId = session.Id;
    var buildingId = (uint)bestType;
    step = new BotStepResult(false, game.Over,
      (viewerId, update) => viewerId == 0 || viewerId == botId || session.HasExplored(viewerId, bestPos)
        ? new BuildingBuiltPacket {
          GameId = gameId, PlayerId = (uint)botId, Position = bestPos, Building = buildingId, Update = update
        }
        : null,
      game.Turn, game.CurrentPlayer);
    return true;
  }

  private static bool TryResearch(GameSession session, Game game, int botId, PlayerState bot,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    var ownedCities = game.OwnedCities(botId);

    var ownedFruit = 0;
    var ownedAnimal = 0;
    var ownedFish = 0;
    var ownedCrop = 0;
    var ownedOre = 0;
    var ownedForest = 0;
    var ownedWater = 0;
    var visibleMountain = 0;

    foreach (var idx in visible) {
      var tile = game.Grid[idx];
      if (tile.Kind == TileKind.Mountain) visibleMountain++;
      if (tile.Owner != botId || tile.Building != 0) continue;
      if (tile.Kind == TileKind.Field && tile.Modifier == (int)FieldTileModifier.Fruit) ownedFruit++;
      else if (tile.Kind == TileKind.Field && tile.Modifier == (int)FieldTileModifier.Crop) ownedCrop++;
      else if (tile.Kind == TileKind.Forest && tile.Modifier == (int)ForestTileModifier.Animal) ownedAnimal++;
      else if (tile.Kind == TileKind.Water && tile.Modifier == (int)WaterTileModifier.Fish) ownedFish++;
      else if (tile.Kind == TileKind.Mountain && tile.Modifier == (int)MountainTileModifier.Ore) ownedOre++;
      if (tile.Kind == TileKind.Forest) ownedForest++;
      if (tile.Kind == TileKind.Water) ownedWater++;
    }

    string? bestTech = null;
    var bestScore = double.NegativeInfinity;

    foreach (var branch in Enum.GetValues<BranchType>()) {
      foreach (var node in bot.TechTree[branch].Nodes) {
        if (node.Researched || !bot.TechTree.CanResearch(node.Id)) continue;
        var key = $"tech:{node.Id}";
        if (ctx.FailedActions.Contains(key)) continue;
        var cost = bot.TechTree.ComputeCost(node.Id, ownedCities);
        if (cost is not { } techCost || techCost > (uint)bot.Stars) continue;

        var score = node.Id switch {
          "organization" or "mycelium" => ownedFruit * 4.0,
          TroopMovement.HUNTING or TroopMovement.FOREST_MAGIC => ownedAnimal * 4.0,
          "fishing" or "frostwork" => ownedFish * 4.0,
          "farming" => ownedCrop * 4.5,
          "mining" => ownedOre * 4.5,
          TroopMovement.FORESTRY or TroopMovement.SANCTUARY => ownedForest * 2.2,
          TroopMovement.SAILING => ownedWater > 0 ? 5.0 + ownedWater : 0.5,
          TechIds.CLIMBING => visibleMountain > 0 ? 3.5 : 1.0,
          _ => 1.5
        };

        var priorityIndex = Array.IndexOf(_combatTechPriority, node.Id);
        if (priorityIndex >= 0) score += (20 - priorityIndex) * 0.25;
        score += 1.0 / Math.Max(1.0, techCost);

        if (score > bestScore) {
          bestScore = score;
          bestTech = node.Id;
        }
      }
    }

    if (bestTech == null) return false;
    var result = game.ResearchTech(botId, bestTech);
    if (result != GameActionResult.Ok) {
      ctx.FailedActions.Add($"tech:{bestTech}");
      return false;
    }

    var gameId = session.Id;
    var techId = bestTech;
    step = new BotStepResult(false, game.Over,
      (_, update) => new TechResearchedPacket { GameId = gameId, PlayerId = (uint)botId, TechId = techId, Update = update },
      game.Turn, game.CurrentPlayer);
    return true;
  }

  private static bool TryAttack(GameSession session, Game game, int botId, PlayerState bot, byte difficulty,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    Vector2I bestFrom = default;
    Vector2I bestTarget = default;
    var bestScore = 0.0;
    var found = false;

    foreach (var (fromIdx, attacker) in game.Troops.Troops()) {
      if (attacker.Player != (uint)botId || attacker.Attacked) continue;
      if (game.GetTroopStatus(fromIdx).HasFlag(TroopStatusFlags.Frozen)) continue;

      var attackerDef = game.Troops[attacker.Type];
      if (attacker.Moved && !attackerDef.Skills.HasSkill(Skill.Dash)) continue;
      var hasConvert = attackerDef.Skills.HasSkill(Skill.Convert);
      var hasFreeze = attackerDef.Skills.HasSkill(Skill.Freeze);
      var hasInfiltrate = attackerDef.Skills.HasSkill(Skill.Infiltrate);
      if (attackerDef.Attack == 0 && !hasConvert && !hasFreeze && !hasInfiltrate) continue;

      if (difficulty == 1) {
        if (ctx.SkippedAttackers.Contains(fromIdx)) continue;
        if (ctx.Rng.NextDouble() < EASY_SKIP_PROBABILITY) {
          ctx.SkippedAttackers.Add(fromIdx);
          continue;
        }
      }

      var from = game.Grid.IndexToGridPosition(fromIdx);
      var range = (int)attackerDef.Range;
      var attackerMaxHp = game.MaxHpOf(attacker);
      var effectiveAttack = attackerDef.Attack +
                            (game.GetTroopStatus(fromIdx).HasFlag(TroopStatusFlags.Boosted) ? 0.5f : 0f);
      var hasSurprise = attackerDef.Skills.HasSkill(Skill.Surprise);
      var hasPersist = attackerDef.Skills.HasSkill(Skill.Persist);

      for (var dy = -range; dy <= range; dy++) {
        for (var dx = -range; dx <= range; dx++) {
          if (dx == 0 && dy == 0) continue;
          var target = from + new Vector2I(dx, dy);
          if ((uint)target.X >= game.Grid.Size || (uint)target.Y >= game.Grid.Size) continue;
          var targetIdx = game.Grid.GridPositionToIndex(target);
          if (!visible.Contains(targetIdx)) continue;

          var key = $"attack:{fromIdx}:{targetIdx}";
          if (ctx.FailedActions.Contains(key)) continue;

          if (hasInfiltrate) {
            var tile = game.Grid[targetIdx];
            if (tile.Kind != TileKind.Village || tile.City == 0) continue;
            var city = game.Cities[(uint)tile.City];
            if (city.Owner == 0 || city.Owner == botId || game.AreAllies(botId, city.Owner) ||
                game.IsAttackLocked(botId, city.Owner))
              continue;
            var infiltrateScore = 10.0 + city.Level * 2.0;
            if (infiltrateScore > bestScore) {
              bestScore = infiltrateScore;
              bestFrom = from;
              bestTarget = target;
              found = true;
            }
            continue;
          }

          var defender = game.Troops[targetIdx];
          if (!defender.IsValid() || defender.Player == (uint)botId) continue;
          if (game.AreAllies(botId, (int)defender.Player) || game.IsAttackLocked(botId, (int)defender.Player)) continue;
          if (game.IsTroopHiddenFrom(botId, target)) continue;

          var defenderDef = game.Troops[defender.Type];
          double score;
          if (hasConvert) {
            score = 12.0 + defenderDef.Cost;
          }
          else if (hasFreeze) {
            score = game.GetTroopStatus(targetIdx).HasFlag(TroopStatusFlags.Frozen) ? 0.0 : 4.0 + defenderDef.Attack;
          }
          else {
            var defBonus = EstimateDefenseBonus(game, targetIdx, target, defender, defenderDef);
            DamageCalculator.ComputeMeleeDamage(effectiveAttack, attacker.Hp, attackerMaxHp,
              defenderDef.Defense, defender.Hp, game.MaxHpOf(defender),
              out var dmg, out var retaliation, defBonus);

            var clampedDmg = Math.Min(dmg, defender.Hp);
            var defenderKilled = dmg >= defender.Hp;
            var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
            var takesRetaliation = !defenderKilled && !hasSurprise &&
                                   !game.GetTroopStatus(targetIdx).HasFlag(TroopStatusFlags.Frozen) &&
                                   dist <= defenderDef.Range && defenderDef.Attack > 0;
            var effectiveRetaliation = takesRetaliation ? Math.Min(retaliation, attacker.Hp) : 0u;
            var attackerKilled = takesRetaliation && retaliation >= attacker.Hp;

            score = clampedDmg - effectiveRetaliation * (attackerKilled ? 2.5 : 1.0);
            if (defenderKilled) {
              score += difficulty >= 3 ? 20.0 : 12.0;
              if (hasPersist) score += 15.0;
            }
          }

          if (score > bestScore) {
            bestScore = score;
            bestFrom = from;
            bestTarget = target;
            found = true;
          }
        }
      }
    }

    if (!found) return false;
    var r = game.Attack(botId, bestFrom, bestTarget);
    if (r.Result != GameActionResult.Ok) {
      ctx.FailedActions.Add($"attack:{game.Grid.GridPositionToIndex(bestFrom)}:{game.Grid.GridPositionToIndex(bestTarget)}");
      return false;
    }

    var gameId = session.Id;
    step = new BotStepResult(false, game.Over,
      (viewerId, update) => viewerId == 0 || viewerId == botId ||
                            session.HasExplored(viewerId, bestFrom) || session.HasExplored(viewerId, bestTarget)
        ? new CombatPacket {
          GameId = gameId, PlayerId = (uint)botId, From = bestFrom, Target = bestTarget,
          AttackerHp = r.AttackerHp, DefenderHp = r.DefenderHp,
          AttackerKilled = r.AttackerKilled, DefenderKilled = r.DefenderKilled,
          AttackerPosition = r.AttackerPosition, Update = update
        }
        : null,
      game.Turn, game.CurrentPlayer);
    return true;
  }

  private static bool TryMove(GameSession session, Game game, int botId, PlayerState bot,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    List<Vector2I> targetsVillages = [];
    List<Vector2I> targetRuins = [];
    List<Vector2I> targetEnemies = [];

    foreach (var idx in visible) {
      var pos = game.Grid.IndexToGridPosition(idx);
      var tile = game.Grid[idx];
      if (tile.Kind == TileKind.Village && tile.City != 0) {
        var city = game.Cities[(uint)tile.City];
        if (city.Owner != botId && (city.Owner == 0 || (!game.AreAllies(botId, city.Owner) && !game.IsAttackLocked(botId, city.Owner))))
          targetsVillages.Add(pos);
      }
      if (tile.Ruin) targetRuins.Add(pos);
      var troop = game.Troops[idx];
      if (troop.IsValid() && troop.Player != (uint)botId &&
          !game.AreAllies(botId, (int)troop.Player) && !game.IsAttackLocked(botId, (int)troop.Player) &&
          !game.IsTroopHiddenFrom(botId, pos)) {
        targetEnemies.Add(pos);
      }
    }

    Vector2I bestFrom = default;
    Vector2I bestTo = default;
    var bestScore = double.NegativeInfinity;
    var found = false;

    foreach (var (fromIdx, troop) in game.Troops.Troops()) {
      if (troop.Player != (uint)botId || troop.Moved) continue;
      if (game.GetTroopStatus(fromIdx).HasFlag(TroopStatusFlags.Frozen)) continue;
      var def = game.Troops[troop.Type];
      if (troop.Attacked && !def.Skills.HasSkill(Skill.Escape)) continue;

      var from = game.Grid.IndexToGridPosition(fromIdx);
      var fromTile = game.Grid[fromIdx];
      // Stay on an uncaptured enemy/neutral village if ready to capture next turn.
      if (fromTile.Kind == TileKind.Village && fromTile.City != 0) {
        var city = game.Cities[(uint)fromTile.City];
        if (city.Owner != botId && (city.Owner == 0 || (!game.AreAllies(botId, city.Owner) && !game.IsAttackLocked(botId, city.Owner))))
          continue;
      }

      var reachable = game.ReachableTiles(botId, from);
      if (reachable.Count == 0) continue;

      var currentScore = ScorePosition(game, botId, bot, from, def, visible, targetsVillages, targetRuins, targetEnemies);
      foreach (var dest in reachable) {
        var destIdx = game.Grid.GridPositionToIndex(dest);
        var key = $"move:{fromIdx}:{destIdx}";
        if (ctx.FailedActions.Contains(key)) continue;

        var destScore = ScorePosition(game, botId, bot, dest, def, visible, targetsVillages, targetRuins, targetEnemies);
        var gain = destScore - currentScore;
        if (gain <= 0.1) continue;

        if (gain > bestScore) {
          bestScore = gain;
          bestFrom = from;
          bestTo = dest;
          found = true;
        }
      }
    }

    if (!found) return false;
    var wasHidden = new Dictionary<int, bool>(session.Connections.Count);
    foreach (var viewerId in session.Connections.Keys)
      wasHidden[viewerId] = game.IsTroopHiddenFrom(viewerId, bestFrom);

    var result = game.MoveTroop(botId, bestFrom, bestTo);
    if (result != GameActionResult.Ok) {
      ctx.FailedActions.Add($"move:{game.Grid.GridPositionToIndex(bestFrom)}:{game.Grid.GridPositionToIndex(bestTo)}");
      return false;
    }

    var gameId = session.Id;
    step = new BotStepResult(false, game.Over,
      (viewerId, update) => {
        if (viewerId == 0)
          return new TroopMovedPacket { GameId = gameId, PlayerId = (uint)botId, From = bestFrom, To = bestTo, Update = update };
        if (viewerId != botId && !game.AreTeammates(viewerId, botId) &&
            wasHidden.GetValueOrDefault(viewerId) && game.IsTroopHiddenFrom(viewerId, bestTo))
          return null;
        return viewerId == botId || session.HasExplored(viewerId, bestFrom) || session.HasExplored(viewerId, bestTo)
          ? new TroopMovedPacket { GameId = gameId, PlayerId = (uint)botId, From = bestFrom, To = bestTo, Update = update }
          : null;
      },
      game.Turn, game.CurrentPlayer);
    return true;
  }

  private static double ScorePosition(Game game, int botId, PlayerState bot, Vector2I pos, Troop def,
    HashSet<uint> visible, List<Vector2I> villages, List<Vector2I> ruins, List<Vector2I> enemies) {
    var idx = game.Grid.GridPositionToIndex(pos);
    var tile = game.Grid[idx];
    var score = 0.0;

    if (visible.Contains(idx)) {
      if (tile.Kind == TileKind.Village && tile.City != 0) {
        var city = game.Cities[(uint)tile.City];
        if (city.Owner != botId && (city.Owner == 0 || (!game.AreAllies(botId, city.Owner) && !game.IsAttackLocked(botId, city.Owner))))
          score += 100.0;
      }
      if (tile.Ruin) score += 80.0;
    }

    if (villages.Count > 0) {
      var minDist = villages.Min(v => Chebyshev(pos, v));
      score += Math.Max(0.0, 24.0 - minDist * 3.5);
    }
    if (ruins.Count > 0) {
      var minDist = ruins.Min(r => Chebyshev(pos, r));
      score += Math.Max(0.0, 18.0 - minDist * 3.0);
    }
    if (enemies.Count > 0) {
      var minDist = enemies.Min(e => Chebyshev(pos, e));
      if (def.Skills.HasSkill(Skill.Dash) && minDist <= def.Range) score += 16.0;
      else score += Math.Max(0.0, 14.0 - minDist * 2.5);
    }

    var visionRadius = tile.Kind == TileKind.Mountain || def.Skills.HasSkill(Skill.Scout) ? 2 : 1;
    var unexplored = 0;
    for (var dy = -visionRadius; dy <= visionRadius; dy++) {
      for (var dx = -visionRadius; dx <= visionRadius; dx++) {
        var p = pos + new Vector2I(dx, dy);
        if ((uint)p.X >= game.Grid.Size || (uint)p.Y >= game.Grid.Size) continue;
        if (!visible.Contains(game.Grid.GridPositionToIndex(p))) unexplored++;
      }
    }
    score += unexplored * 4.0;
    return score;
  }

  private static bool TryTrain(GameSession session, Game game, int botId, PlayerState bot,
    HashSet<uint> visible, BotTurnContext ctx, out BotStepResult step) {
    step = default;
    var bestCityPos = default(Vector2I);
    TroopType bestType = default;
    var bestScore = double.NegativeInfinity;
    var found = false;

    foreach (var cityId in game.CityIdsOf(botId)) {
      var city = game.Cities[cityId];
      if (city.Troops >= city.Level + 1) continue;
      var cityIdx = game.Cities.GetIndex(cityId);
      var cityPos = game.Grid.IndexToGridPosition(cityIdx);
      if (game.Troops[cityIdx].IsValid()) continue;

      var frontline = HasVisibleEnemyNear(game, botId, cityPos, 4, visible);
      foreach (var type in _preferredUnits) {
        if (!game.Troops.IsRegistered(type)) continue;
        if (type == TroopType.IceArcher && bot.Tribe != TribeType.Polaris) continue;
        var key = $"train:{cityIdx}:{(uint)type}";
        if (ctx.FailedActions.Contains(key)) continue;

        var def = game.Troops[type];
        if (def.Cost == 0 || def.Cost > (uint)bot.Stars) continue;
        if (def.RequiredTech != null && !HasRequiredTech(bot, def.RequiredTech)) continue;

        var score = def.Attack * 2.0 + def.Movement * 1.5 + def.Range + (frontline ? 5.0 : 0.0) - def.Cost * 0.2;
        if (type == TroopType.Defender && frontline) score += 2.0;
        if (type == TroopType.Rider && !frontline && game.Turn <= 6) score += 3.0;

        if (score > bestScore) {
          bestScore = score;
          bestCityPos = cityPos;
          bestType = type;
          found = true;
        }
      }
    }

    if (!found) return false;
    var result = game.TrainTroop(botId, bestCityPos, bestType);
    if (result != GameActionResult.Ok) {
      ctx.FailedActions.Add($"train:{game.Grid.GridPositionToIndex(bestCityPos)}:{(uint)bestType}");
      return false;
    }

    var gameId = session.Id;
    var troopType = (uint)bestType;
    step = new BotStepResult(false, game.Over,
      (viewerId, update) => {
        if (viewerId == 0)
          return new TroopTrainedPacket {
            GameId = gameId, PlayerId = (uint)botId, Position = bestCityPos, TroopType = troopType, Update = update
          };
        if (viewerId != botId && !game.AreTeammates(viewerId, botId) && game.IsTroopHiddenFrom(viewerId, bestCityPos))
          return null;
        return viewerId == botId || session.HasExplored(viewerId, bestCityPos)
          ? new TroopTrainedPacket {
            GameId = gameId, PlayerId = (uint)botId, Position = bestCityPos, TroopType = troopType, Update = update
          }
          : null;
      },
      game.Turn, game.CurrentPlayer);
    return true;
  }

  private static float EstimateDefenseBonus(Game game, uint index, Vector2I pos, TroopData defender, Troop defenderDef) {
    float baseBonus;
    if (game.GetTroopStatus(index).HasFlag(TroopStatusFlags.Poisoned)) {
      baseBonus = 0.7f;
    }
    else {
      var tile = game.Grid[index];
      baseBonus = 1.0f;
      if (defenderDef.Skills.HasSkill(Skill.Fortify) && tile.Kind == TileKind.Village && tile.City != 0) {
        var city = game.Cities[(uint)tile.City];
        if (city.Owner == (int)defender.Player) baseBonus = city.Wall ? 4.0f : 1.5f;
      }
      else if (game[(int)defender.Player] is { } owner) {
        baseBonus = tile.Kind switch {
          TileKind.Forest when owner.TechTree.HasResearched("archery") => 1.5f,
          TileKind.Mountain when owner.TechTree.HasResearched(TechIds.CLIMBING) => 1.5f,
          TileKind.Water or TileKind.Ocean when owner.TechTree.HasResearched("aquatism") => 1.5f,
          _ => 1.0f
        };
      }
    }
    return defenderDef.Skills.HasSkill(Skill.Hide) ? baseBonus * 0.5f : baseBonus;
  }

  private static bool HasVisibleEnemyNear(Game game, int botId, Vector2I center, int maxDist, HashSet<uint> visible) {
    for (var dy = -maxDist; dy <= maxDist; dy++) {
      for (var dx = -maxDist; dx <= maxDist; dx++) {
        var p = center + new Vector2I(dx, dy);
        if ((uint)p.X >= game.Grid.Size || (uint)p.Y >= game.Grid.Size) continue;
        var idx = game.Grid.GridPositionToIndex(p);
        if (!visible.Contains(idx)) continue;
        var troop = game.Troops[idx];
        if (!troop.IsValid() || troop.Player == (uint)botId) continue;
        if (game.AreAllies(botId, (int)troop.Player)) continue;
        if (game.IsTroopHiddenFrom(botId, p)) continue;
        return true;
      }
    }
    return false;
  }

  private static bool HasAnyIceBank(Game game, int playerId) {
    if (game.Buildings[BuildingType.IceBank] is not { } iceBank) return false;
    var cells = game.Grid.Size * game.Grid.Size;
    for (var i = 0u; i < cells; i++) {
      var tile = game.Grid[i];
      if (tile.Owner == playerId && tile.Building == iceBank.TileBuilding &&
          (tile.Kind == iceBank.Kind || tile.Kind is TileKind.Water or TileKind.Ocean))
        return true;
    }
    return false;
  }

  private static bool CityHasBuilding(Game game, uint cityId, TileKind kind, int tileBuilding) {
    var cells = game.Grid.Size * game.Grid.Size;
    for (var i = 0u; i < cells; i++) {
      var t = game.Grid[i];
      if (t.City == (int)cityId && t.Kind == kind && t.Building == tileBuilding) return true;
    }
    return false;
  }

  private static int CountAdjacentMatching(Game game, Vector2I position, BuildingType? adjacentTo) {
    if (adjacentTo == null || game.Buildings[adjacentTo.Value] is not { } b) return 0;
    var count = 0;
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        var n = position + new Vector2I(dx, dy);
        if ((uint)n.X >= game.Grid.Size || (uint)n.Y >= game.Grid.Size) continue;
        var t = game.Grid[n];
        if (t.Kind == b.Kind && t.Building == b.TileBuilding) count++;
      }
    }
    return count;
  }

  private static bool HasRequiredTech(PlayerState player, string requiredTech) => requiredTech switch {
    _ when player.TechTree.HasResearched(requiredTech) => true,
    TroopMovement.HUNTING => player.TechTree.HasResearched(TroopMovement.FOREST_MAGIC),
    TroopMovement.FORESTRY => player.TechTree.HasResearched(TroopMovement.SANCTUARY),
    TroopMovement.CHIVALRY => player.TechTree.HasResearched(TroopMovement.DRAGON_TAMING),
    "organization" => player.TechTree.HasResearched("mycelium"),
    "fishing" => player.TechTree.HasResearched("frostwork"),
    _ => false
  };

  private static int Chebyshev(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}
