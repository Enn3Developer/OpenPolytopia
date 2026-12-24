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
  /// <summary>What the bot could have thought of this turn, and whether it has.</summary>
  public Dictionary<string, bool> Thoughts { get; } = [];
  /// <summary>What the rules have refused, not to be tried again.</summary>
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
public static partial class BotBrain {
  /// <summary>How often a bot doesn't think of something that it could do.</summary>
  private static double SlipOf(byte difficulty) => difficulty switch { 1 => 0.35, 2 => 0.2, _ => 0.0 };
  /// <summary>Below this share of health a unit stays put and lets its wounds close.</summary>
  private const double WOUNDED = 0.5;
  private const uint PLAN_AHEAD_STARS = 6;
  private const double SAMENESS_PENALTY = 5.0;
  private const double WASTE = 0.15;
  /// <summary>How close something worth taking has to be for a bot to bring the water there.</summary>
  private const int SHORE = 4;

  private static readonly BuildingType[] _buildingTypes = Enum.GetValues<BuildingType>();
  private static readonly TroopType[] _troopTypes = Enum.GetValues<TroopType>();

  private static readonly string[] _combatTechPriority = [
    TechIds.RIDING, TechIds.ARCHERY, TechIds.SMITHERY, TechIds.CHIVALRY, TechIds.STRATEGY, TechIds.MATHEMATICS,
    TechIds.RAMMING, TechIds.NAVIGATION, TechIds.AQUATISM, TechIds.SAILING, TechIds.PHILOSOPHY, TechIds.TRADE,
    TechIds.DIPLOMACY, TechIds.CONSTRUCTION, TechIds.CLIMBING
  ];

  private delegate bool Phase(BotTurn turn, out BotStepResult step);

  /// <summary>What a bot does, in order of urgency; it starts over after every action.</summary>
  private static readonly Phase[] _phases = [
    TryDiplomacy, TryChooseReward, TryDefend, TryCapture, TryUseUnits, TryRecruit, TryEnchant, TryBuild, TryResearch, TryStorm, TryAttack, TryAbilities, TryMove, TryTrain, TryShapeLand
  ];

  /// <summary>Everything a phase needs to know about the bot whose turn it is.</summary>
  private sealed record BotTurn(GameSession Session, Game Game, int BotId, PlayerState Bot, HashSet<uint> Visible,
    BotTurnContext Context) {
    private Lookout? _lookout;

    public byte Difficulty => Bot.BotDifficulty;
    public Nature Nature { get; } = Nature.Of(BotCast.TemperOf(Session.Names.GetValueOrDefault(BotId, "")));

    /// <summary>Who could get into the bot's cities, as far as it can tell.</summary>
    public Lookout Lookout => _lookout ??= new Lookout(this);

    /// <summary>The bot's own units, by position.</summary>
    public IEnumerable<(Vector2I Position, TroopData Troop)> Units => Game.Troops.Troops()
      .Where(e => e.Troop.Player == (uint)BotId)
      .Select(e => (Game.Grid.IndexToGridPosition(e.Index), e.Troop));

    public bool HasFailed(string key) => Context.FailedActions.Contains(key);

    public bool Fail(string key) {
      Context.FailedActions.Add(key);
      return false;
    }

    public BotStepResult Step(Func<int, GameUpdate, IPacket?> packet) =>
      new(false, Game.Over, packet, Game.Turn, Game.CurrentPlayer);

    /// <summary>Whether a player gets to know about something the bot does on one of these tiles.</summary>
    public bool IsSeenBy(int viewerId, params ReadOnlySpan<Vector2I> positions) {
      if (viewerId == 0 || viewerId == BotId) return true;
      foreach (var position in positions) {
        if (Session.HasExplored(viewerId, position)) return true;
      }
      return false;
    }
  }

  public static BotStepResult ExecuteNextStep(GameSession session, int botId, BotTurnContext ctx) {
    var game = session.Game;
    if (game.Over || game.CurrentPlayer != botId || game[botId] is not { Alive: true } bot)
      return new BotStepResult(true, game.Over, null, game.Turn, game.CurrentPlayer);
    if (ctx.ActionsTaken >= BotTurnContext.MAX_ACTIONS_PER_TURN) return FinishTurn(session, game, botId);

    var turn = new BotTurn(session, game, botId, bot, game.GetVisibleTiles(botId), ctx);
    foreach (var phase in _phases) {
      if (!phase(turn, out var step)) continue;
      ctx.ActionsTaken++;
      return step;
    }
    return FinishTurn(session, game, botId);
  }

  private static bool ShouldRunOptionalPhase(byte difficulty, ref bool checkedSkip, ref bool skip, Random rng) {
    if (SlipOf(difficulty) <= 0.0) return true;
    if (!checkedSkip) {
      checkedSkip = true;
      skip = rng.NextDouble() < SlipOf(difficulty);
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

  private static bool TryChooseReward(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var totalCells = game.Grid.Size * game.Grid.Size;
    var exploredRatio = totalCells > 0 ? (double)turn.Visible.Count / totalCells : 1.0;

    foreach (var cityId in game.CityIdsOf(turn.BotId)) {
      var city = game.Cities[cityId];
      if (city.PendingRewardLevel < 2) continue;

      var position = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
      var key = $"reward:{cityId}:{city.PendingRewardLevel}";
      if (turn.HasFailed(key)) continue;

      var choice = city.PendingRewardLevel switch {
        2 when turn.Difficulty > 1 && exploredRatio < 0.25 => 1u,
        3 when !HasVisibleEnemyNear(turn, position, 3) => 1u,
        _ => 0u
      };
      if (game.ChooseCityReward(turn.BotId, position, choice, out var level) != GameActionResult.Ok) {
        turn.Fail(key);
        continue;
      }
      step = turn.Step((viewerId, update) => turn.IsSeenBy(viewerId, position)
        ? new CityRewardChosenPacket {
          GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, Position = position, Level = (uint)level,
          Choice = choice, Update = update
        }
        : null);
      return true;
    }
    return false;
  }

  private static bool TryCapture(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    foreach (var (position, _) in turn.Units) {
      if (!game.IsFresh(position) || !IsPrize(turn, position)) continue;
      var key = $"capture:{position}";
      if (turn.HasFailed(key)) continue;

      var result = game.Capture(turn.BotId, position);
      if (result.Result != GameActionResult.Ok) {
        turn.Fail(key);
        continue;
      }
      step = turn.Step((viewerId, update) => viewerId == result.PreviousOwner || turn.IsSeenBy(viewerId, position)
        ? new CityCapturedPacket {
          GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, Position = position,
          PreviousOwner = (uint)result.PreviousOwner, EliminatedPlayer = (uint)result.EliminatedPlayer, Update = update
        }
        : null);
      return true;
    }
    return false;
  }

  /// <summary>Whether a tile holds a village or a city that the bot could take.</summary>
  private static bool IsPrize(BotTurn turn, Vector2I position) =>
    turn.Game.CityAt(position) is { } city && city.Owner != turn.BotId &&
    (city.Owner == 0 || IsEnemy(turn, city.Owner));

  private static bool IsEnemy(BotTurn turn, int playerId) =>
    !turn.Game.AreFriends(turn.BotId, playerId) && !turn.Game.IsAttackLocked(turn.BotId, playerId);

  /// <summary>Things that are always worth doing with a unit where it already is.</summary>
  private static bool TryUseUnits(BotTurn turn, out BotStepResult step) {
    foreach (var (position, troop) in turn.Units.ToList()) {
      if (TryAct(turn, position, TileActionKind.Promote, out step)) return true;
      if (TryAct(turn, position, TileActionKind.ExamineRuin, out step)) return true;
      if (TryAct(turn, position, TileActionKind.HarvestStarfish, out step)) return true;
      if (troop.Type == TroopType.Raft && TryUpgradeRaft(turn, position, out step)) return true;
    }
    step = default;
    return false;
  }

  private static bool TryUpgradeRaft(BotTurn turn, Vector2I position, out BotStepResult step) {
    step = default;
    // Enemies around call for a warship, open water for eyes.
    var ships = HasVisibleEnemyNear(turn, position, 4)
      ? new[] { TileActionKind.UpgradeRammer, TileActionKind.UpgradeBomber, TileActionKind.UpgradeScout }
      : [TileActionKind.UpgradeScout, TileActionKind.UpgradeRammer];
    foreach (var ship in ships) {
      if (TryAct(turn, position, ship, out step)) return true;
    }
    return false;
  }

  /// <summary>Takes a tile action if the rules allow it.</summary>
  private static bool TryAct(BotTurn turn, Vector2I position, TileActionKind action, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var key = $"act:{position}:{action}";
    if (turn.HasFailed(key) || TileActions.Check(game, turn.BotId, position, action) != GameActionResult.Ok) return false;
    var unaware = turn.Session.UnawareOf(position);
    if (game.PerformTileAction(turn.BotId, position, action, out var detail) != GameActionResult.Ok)
      return turn.Fail(key);
    step = turn.Step((viewerId, update) =>
      turn.IsSeenBy(viewerId, position) && !unaware.Contains(viewerId)
        ? new TileActionAppliedPacket {
          GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, Position = position, Action = (uint)action,
          Detail = detail, Update = update
        }
        : null);
    return true;
  }

  private static bool TryBuild(BotTurn turn, out BotStepResult step) {
    step = default;
    var context = turn.Context;
    if (!ShouldRunOptionalPhase(turn.Difficulty, ref context.CheckedEasyBuildSkip, ref context.SkipBuild, context.Rng))
      return false;

    var game = turn.Game;
    var (bestPosition, bestType, bestScore) = (default(Vector2I), default(BuildingType), double.NegativeInfinity);
    foreach (var index in turn.Visible) {
      var tile = game.Grid[index];
      if (tile.Owner != turn.BotId || tile.City == 0 || tile.Building != 0 || tile.Kind == TileKind.Village) continue;
      var position = game.Grid.IndexToGridPosition(index);
      foreach (var type in _buildingTypes) {
        // Bots leave roads and bridges to people who know where they are going.
        if (type is BuildingType.Road or BuildingType.Bridge || turn.HasFailed($"build:{position}:{type}")) continue;
        if (Construction.Check(game, turn.BotId, position, type) != GameActionResult.Ok) continue;
        var score = ScoreBuilding(turn, position, type);
        if (score > bestScore) (bestPosition, bestType, bestScore) = (position, type, score);
      }
    }

    if (bestScore <= 0.0) return false;
    if (game.Build(turn.BotId, bestPosition, bestType).Result != GameActionResult.Ok)
      return turn.Fail($"build:{bestPosition}:{bestType}");
    step = turn.Step((viewerId, update) => turn.IsSeenBy(viewerId, bestPosition)
      ? new BuildingBuiltPacket {
        GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, Position = bestPosition, Building = (uint)bestType,
        Update = update
      }
      : null);
    return true;
  }

  private static double ScoreBuilding(BotTurn turn, Vector2I position, BuildingType type) {
    var game = turn.Game;
    var building = game.Buildings[type]!;
    var city = game.Cities[(uint)game.Grid[position].City];
    // Fungi start small, but not for long.
    var population = type == BuildingType.Fungi
      ? Construction.MaxFungiLevel(game, turn.BotId)
      : Construction.PopulationOf(game, position, type);
    var score = (population / Math.Max(1.0, building.Cost)) + (city.Population + population > city.Level ? 3.0 : 0.0);
    // It would be a pity to build on top of something that somebody could eat.
    if (building.RequiresResource == ResourceType.None && game.Grid[position].Modifier != 0) score -= WASTE;
    return type switch {
      _ when building.Wonder != Wonder.None => 100.0 + score,
      BuildingType.Market => Construction.MarketStars(game, position) * 0.6,
      BuildingType.Sanctuary => Construction.SanctuaryStars(game, position) * 0.6,
      BuildingType.Clathrus => Construction.ClathrusStars(game, turn.BotId, position) * 0.6,
      BuildingType.Mycelium => !city.Connected && HasCityNear(turn, position) ? 1.5 : 0.0,
      BuildingType.Atoll => score + (!city.Connected && HasCityNear(turn, position) ? 1.5 : 0.0),
      BuildingType.IceBank => Economy.IceBankStars(game) * 0.25,
      // There is a fruit on top, for whoever knows how to pick it, and the roots of a mycelium go through.
      BuildingType.Algae when !city.Connected && HasCityNear(turn, position) => 0.8,
      BuildingType.Algae => turn.Bot.Stars >= building.Cost + PLAN_AHEAD_STARS && game.Unlocks(turn.BotId, TechIds.ORGANIZATION) ? 0.12 : 0.0,
      _ when building.IsTemple => turn.Bot.Stars >= building.Cost + PLAN_AHEAD_STARS ? score : 0.0,
      BuildingType.Windmill or BuildingType.Sawmill or BuildingType.Forge when population == 0 => 0.0,
      BuildingType.Port or BuildingType.Outpost when game.OwnedCities(turn.BotId) >= 2 => score + 0.4,
      _ => score
    };
  }

  /// <summary>
  /// Whether the roots of a mycelium, or the currents around an atoll, could find a city of the bot other than its own.
  /// </summary>
  private static bool HasCityNear(BotTurn turn, Vector2I position) => turn.Game.CityIdsOf(turn.BotId).Any(id =>
    id != (uint)turn.Game.Grid[position].City &&
    MatchExtensions.Distance(position, turn.Game.Grid.IndexToGridPosition(turn.Game.Cities.GetIndex(id))) <=
    TradeNetwork.ROOT_REACH);

  private static bool TryResearch(BotTurn turn, out BotStepResult step) {
    step = default;
    var context = turn.Context;
    if (!ShouldRunOptionalPhase(turn.Difficulty, ref context.CheckedEasyTechSkip, ref context.SkipTech, context.Rng))
      return false;

    var (game, bot) = (turn.Game, turn.Bot);
    var land = SurveyLand(turn);
    var ownedCities = game.OwnedCities(turn.BotId);
    string? bestTech = null;
    var bestScore = double.NegativeInfinity;
    foreach (var branch in Enum.GetValues<BranchType>()) {
      foreach (var node in bot.TechTree[branch].Nodes) {
        if (!bot.TechTree.CanResearch(node.Id) || turn.HasFailed($"tech:{node.Id}")) continue;
        if (bot.TechTree.ComputeCost(node.Id, ownedCities) is not { } cost || cost > (uint)bot.Stars) continue;

        // A tribe's own technologies are worth what they stand in for, and what only they give.
        var id = bot.TechTree.Definition.OriginalOf(node.Id);
        var score = id switch {
          TechIds.ORGANIZATION => land.Fruit * 4.0 * turn.Nature.Thrift,
          TechIds.HUNTING => land.Animals * 4.0 * turn.Nature.Thrift,
          TechIds.FISHING => (land.Fish * 4.0 * turn.Nature.Thrift) + (land.Water > 0 ? 1.0 : 0.0),
          TechIds.FARMING => land.Crops * 4.5 * turn.Nature.Thrift,
          TechIds.MINING => land.Ore * 4.5 * turn.Nature.Thrift,
          TechIds.RAMMING when bot.Tribe == TribeType.Polaris => land.Fish * 4.0 * turn.Nature.Thrift,
          TechIds.RAMMING => 1.5 + (land.Kelp * 4.5 * turn.Nature.Thrift),
          TechIds.CONSTRUCTION when bot.Tribe == TribeType.Cymanti => land.Fungi * 2.5 * turn.Nature.Thrift,
          TechIds.TRADE when bot.Tribe == TribeType.Polaris => Economy.IceBankStars(game) * 1.5 * turn.Nature.Thrift,
          TechIds.AQUATISM when bot.Tribe == TribeType.Polaris => land.Water * 0.5,
          TechIds.ROADS when bot.Tribe == TribeType.Aquarion => 5.0,
          TechIds.FORESTRY => land.Forest * 2.2 * turn.Nature.Thrift,
          TechIds.DIPLOMACY => turn.Nature.Trust * 6.0,
          TechIds.SAILING => land.Water > 0 ? 3.0 + (land.Water * 0.5) : 0.5,
          TechIds.CLIMBING => land.Mountains > 0 ? 3.5 : 1.0,
          TechIds.PHILOSOPHY => ownedCities * 1.2,
          _ => 1.5
        };
        var priority = Array.IndexOf(_combatTechPriority, id);
        if (priority >= 0) score += (20 - priority) * 0.25 * turn.Nature.Drill;
        score += 1.0 / Math.Max(1.0, cost);
        if (score > bestScore) (bestScore, bestTech) = (score, node.Id);
      }
    }

    if (bestTech == null) return false;
    if (game.ResearchTech(turn.BotId, bestTech) != GameActionResult.Ok) return turn.Fail($"tech:{bestTech}");
    step = turn.Step((_, update) => new TechResearchedPacket {
      GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, TechId = bestTech, Update = update
    });
    return true;
  }

  private readonly record struct LandSurvey(int Fruit, int Crops, int Animals, int Fish, int Ore, int Forest, int Water,
    int Mountains, int Kelp, int Fungi);

  /// <summary>Counts what the bot's land still has to offer.</summary>
  private static LandSurvey SurveyLand(BotTurn turn) {
    var survey = new LandSurvey();
    foreach (var index in turn.Visible) {
      var tile = turn.Game.Grid[index];
      if (tile.Kind == TileKind.Mountain) survey = survey with { Mountains = survey.Mountains + 1 };
      if (tile.Owner != turn.BotId) continue;
      if (tile.Building != 0) {
        if (Construction.TypeAt(turn.Game, turn.Game.Grid.IndexToGridPosition(index)) == BuildingType.Fungi) survey = survey with { Fungi = survey.Fungi + 1 };
        continue;
      }
      if (Construction.HasNectar(turn.Game, turn.Game.Grid.IndexToGridPosition(index))) survey = survey with { Fruit = survey.Fruit + 1 };
      survey = (tile.Kind, tile.Modifier) switch {
        (TileKind.Field, (int)FieldTileModifier.Fruit) => survey with { Fruit = survey.Fruit + 1 },
        (TileKind.Field, (int)FieldTileModifier.Crop) => survey with { Crops = survey.Crops + 1 },
        (TileKind.Forest, (int)ForestTileModifier.Animal) =>
          survey with { Animals = survey.Animals + 1, Forest = survey.Forest + 1 },
        (TileKind.Forest, _) => survey with { Forest = survey.Forest + 1 },
        (TileKind.Water, (int)WaterTileModifier.Fish) =>
          survey with { Fish = survey.Fish + 1, Water = survey.Water + 1 },
        (TileKind.Water, _) => survey with { Water = survey.Water + 1 },
        (TileKind.Ocean, (int)OceanTileModifier.Kelp) => survey with { Kelp = survey.Kelp + 1 },
        (TileKind.Mountain, (int)MountainTileModifier.Ore) => survey with { Ore = survey.Ore + 1 },
        _ => survey
      };
    }
    return survey;
  }

  private static bool TryAttack(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var worth = -turn.Nature.Nerve;
    var (bestFrom, bestTarget, bestScore) = (default(Vector2I), default(Vector2I), worth);
    foreach (var (from, _) in turn.Units) {
      if (SkipsAttack(turn, from)) continue;
      foreach (var target in Combat.TargetsOf(game, turn.BotId, from)) {
        if (!turn.Visible.Contains(game.Grid.GridPositionToIndex(target)) || turn.HasFailed($"attack:{from}:{target}") ||
            LeavesOpen(turn, from, target))
          continue;
        var score = ScoreAttack(turn, from, target);
        if (score > bestScore) (bestFrom, bestTarget, bestScore) = (from, target, score);
      }
    }

    return bestScore > worth && Strike(turn, bestFrom, bestTarget, out step);
  }

  private static bool Strike(BotTurn turn, Vector2I from, Vector2I target, out BotStepResult step) {
    step = default;
    var r = turn.Game.Attack(turn.BotId, from, target);
    if (r.Result != GameActionResult.Ok) return turn.Fail($"attack:{from}:{target}");
    step = turn.Step((viewerId, update) => turn.IsSeenBy(viewerId, from, target)
      ? new CombatPacket {
        GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, From = from, Target = target,
        AttackerHp = r.AttackerHp, DefenderHp = r.DefenderHp, AttackerKilled = r.AttackerKilled,
        DefenderKilled = r.DefenderKilled, AttackerPosition = r.AttackerPosition, Update = update
      }
      : null);
    return true;
  }

  /// <summary>Whoever isn't that good forgets about some of their units.</summary>
  private static bool SkipsAttack(BotTurn turn, Vector2I from) =>
    SlipOf(turn.Difficulty) is > 0.0 and var slip && !ThinksOf(turn, $"attack:{from}", 1.0 - slip);

  /// <summary>Whether something comes to a bot's mind this turn. What it has forgotten once it doesn't remember until the next one.</summary>
  private static bool ThinksOf(BotTurn turn, string idea, double chance) {
    if (!turn.Context.Thoughts.TryGetValue(idea, out var comes)) turn.Context.Thoughts[idea] = comes = turn.Context.Rng.NextDouble() < chance;
    return comes;
  }

  private static double ScoreAttack(BotTurn turn, Vector2I from, Vector2I target) {
    var game = turn.Game;
    var attacker = game.Troops[game.Troops[from].Type];
    if (attacker.Skills.HasSkill(Skill.Infiltrate)) {
      var revolt = Combat.ForecastRevolt(game, target);
      return 10.0 + (revolt.Rebels * 2.0) + revolt.Stars;
    }

    var defender = game.Troops[target];
    var defenderDef = game.Troops[defender.Type];
    var forecast = Combat.Forecast(game, from, target);
    if (forecast.Converts) return 12.0 + defenderDef.Cost;
    var score = (double)Math.Min(forecast.Damage, defender.Hp);
    score -= Math.Min(forecast.Retaliation, game.Troops[from].Hp) * (forecast.Dies ? 2.5 : 1.0);
    if (forecast.Freezes && !game.GetTroopStatus(target).HasFlag(TroopStatusFlags.Frozen))
      score += 3.0 + defenderDef.Attack;
    if (forecast.Poisons) score += 1.0;
    if (forecast.Kills) {
      score += turn.Difficulty >= 3 ? 20.0 : 12.0;
      if (attacker.Skills.HasSkill(Skill.Persist)) score += 15.0;
    }
    if (attacker.Skills.HasSkill(Skill.Splash)) score += EnemiesNear(turn, target, 1) * 2.0;
    // Whoever is at the gates comes first.
    if (turn.Difficulty >= CAREFUL && IsAtTheGates(turn, target)) score += 5.0;
    return score;
  }

  /// <summary>Skills that take a unit's turn, once there is nothing better to hit.</summary>
  private static bool TryAbilities(BotTurn turn, out BotStepResult step) {
    var game = turn.Game;
    foreach (var (position, troop) in turn.Units.ToList()) {
      var skills = game.Troops[troop.Type].Skills;
      if (skills.HasSkill(Skill.Explode) && EnemiesNear(turn, position, 1) >= 2 &&
          TryAct(turn, position, TileActionKind.Explode, out step))
        return true;
      if (skills.HasSkill(Skill.FreezeArea) && EnemiesNear(turn, position, 1) >= 2 &&
          TryAct(turn, position, TileActionKind.FreezeArea, out step))
        return true;
      if (skills.HasSkill(Skill.Heal) && CountComrades(turn, position, IsWounded) > 0 &&
          TryAct(turn, position, TileActionKind.HealOthers, out step))
        return true;
      if (skills.HasSkill(Skill.Boost) && EnemiesNear(turn, position, 4) > 0 &&
          CountComrades(turn, position, (_, _) => true) > 0 && TryAct(turn, position, TileActionKind.Swarm, out step))
        return true;
      // The crew is of more use ashore when there is something to take around the corner.
      if (skills.HasSkill(Skill.Carry) && game.NeighborsOf(position).Any(near => IsPrize(turn, near) || HoldsVisibleEnemy(turn, near)) &&
          TryAct(turn, position, TileActionKind.Disembark, out step))
        return true;
    }
    step = default;
    return false;
  }

  /// <summary>Nobody gets more for three stars than a polytaur, and it doesn't even need a city: that comes before anything one could build.</summary>
  private static bool TryEnchant(BotTurn turn, out BotStepResult step) {
    step = default;
    if (turn.Bot.Tribe != TribeType.Elyrion) return false;
    foreach (var index in turn.Visible) {
      if (turn.Game.Grid[index].Owner == turn.BotId && TryAct(turn, turn.Game.Grid.IndexToGridPosition(index), TileActionKind.EnchantAnimal, out step)) return true;
    }
    return false;
  }

  /// <summary>
  /// What to do with a turn that nobody has a better use for: Aquarion bring the water closer to what they want, and everybody else gets
  /// it out of their land again.
  /// </summary>
  private static bool TryShapeLand(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    bool IsWanted(Vector2I at) => IsPrize(turn, at) || HoldsVisibleEnemy(turn, at);
    foreach (var (position, troop) in turn.Units.ToList()) {
      if (IsWounded(game, position) || IsPrize(turn, position)) continue;
      if (turn.Bot.Tribe != TribeType.Aquarion) {
        if (game.Grid[position].Owner == turn.BotId && TryAct(turn, position, TileActionKind.Drain, out step)) return true;
        continue;
      }
      var wanted = Around(game, position, SHORE).Where(IsWanted).ToList();
      if (wanted.Count == 0) continue;
      if (Combat.CheckReady(game, turn.BotId, position) == GameActionResult.Ok) {
        var dry = Around(game, position, (int)game.Troops[troop.Type].Range).Where(at => Combat.CanDrench(game, turn.BotId, position, at) && !turn.HasFailed($"attack:{position}:{at}")).ToList();
        if (dry.Count > 0 && Strike(turn, position, dry.MinBy(at => wanted.Min(want => MatchExtensions.Distance(at, want))), out step)) return true;
      }
      if (TryAct(turn, position, TileActionKind.Flood, out step)) return true;
    }
    return false;
  }

  private static IEnumerable<Vector2I> Around(Game game, Vector2I center, int radius) =>
    from dy in Enumerable.Range(-radius, (radius * 2) + 1)
    from dx in Enumerable.Range(-radius, (radius * 2) + 1)
    let position = center + new Vector2I(dx, dy)
    where position != center && game.IsInside(position)
    select position;

  private static bool IsWounded(IMatch match, Vector2I position) =>
    match.Troops[position].Hp <= match.MaxHpAt(position) * WOUNDED;

  private static int CountComrades(BotTurn turn, Vector2I position, Func<IMatch, Vector2I, bool> condition) =>
    turn.Game.NeighborsOf(position)
      .Count(p => TileActions.IsComrade(turn.Game, position, p) && condition(turn.Game, p));

  private static bool TryMove(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var sights = LookAround(turn);
    var (bestFrom, bestTo, bestGain) = (default(Vector2I), default(Vector2I), 0.1);
    foreach (var (from, troop) in turn.Units) {
      if (!game.CanStillMove(from)) continue;
      // Stay to take what it stands on next turn, to open a ruin, to get back on its feet, or because somebody would walk in.
      if (IsPrize(turn, from) || (!troop.Attacked && StaysPut(turn, from)) || (IsGuarding(turn, from) && !CanReplace(turn, from))) continue;

      var definition = game.Troops[troop.Type];
      var duels = DuelsOf(turn, sights, from);
      var current = ScorePosition(turn, sights, from, definition) - RiskAt(turn, duels, from, from, false);
      foreach (var to in game.ReachableTiles(turn.BotId, from)) {
        if (turn.HasFailed($"move:{from}:{to}")) continue;
        var gain = ScorePosition(turn, sights, to, definition) - RiskAt(turn, duels, from, to, !troop.Attacked) - current;
        if (gain > bestGain) (bestFrom, bestTo, bestGain) = (from, to, gain);
      }
    }

    return bestGain > 0.1 && March(turn, bestFrom, bestTo, out step);
  }

  private static bool March(BotTurn turn, Vector2I from, Vector2I to, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var unaware = turn.Session.UnawareOf(from);
    if (game.MoveTroop(turn.BotId, from, to) != GameActionResult.Ok) return turn.Fail($"move:{from}:{to}");
    step = turn.Step((viewerId, update) =>
      turn.IsSeenBy(viewerId, from, to) && !(unaware.Contains(viewerId) && game.IsTroopHiddenFrom(viewerId, to))
        ? new TroopMovedPacket {
          GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, From = from, To = to, Update = update
        }
        : null);
    return true;
  }

  private static bool StaysPut(BotTurn turn, Vector2I position) =>
    turn.Game.Grid[position].Ruin || (IsWounded(turn.Game, position) && EnemiesNear(turn, position, 2) == 0);

  private readonly record struct Sights(List<Vector2I> Prizes, List<Vector2I> Ruins, List<Vector2I> Enemies, List<Vector2I> InNeed);

  /// <summary>Everything worth walking to that the bot has seen.</summary>
  private static Sights LookAround(BotTurn turn) {
    var sights = new Sights([], [], [], turn.Difficulty > 1 ? CitiesInNeed(turn) : []);
    foreach (var index in turn.Visible) {
      var position = turn.Game.Grid.IndexToGridPosition(index);
      if (IsPrize(turn, position)) sights.Prizes.Add(position);
      if (turn.Game.Grid[index].Ruin) sights.Ruins.Add(position);
      if (HoldsVisibleEnemy(turn, position)) sights.Enemies.Add(position);
    }
    return sights;
  }

  private static double ScorePosition(BotTurn turn, Sights sights, Vector2I position, Troop definition) {
    var game = turn.Game;
    var tile = game.Grid[position];
    var score = 0.0;
    if (IsPrize(turn, position)) score += 100.0;
    if (tile.Ruin) score += 80.0;
    if (sights.Prizes.Count > 0)
      score += Math.Max(0.0, 24.0 - (sights.Prizes.Min(p => MatchExtensions.Distance(position, p)) * 3.5));
    if (sights.Ruins.Count > 0)
      score += Math.Max(0.0, 18.0 - (sights.Ruins.Min(r => MatchExtensions.Distance(position, r)) * 3.0));
    if (sights.Enemies.Count > 0) {
      var distance = sights.Enemies.Min(e => MatchExtensions.Distance(position, e));
      // Archers and catapults don't have to stand in the front row.
      var isTooClose = definition.Range > 1 && distance == 1;
      if (definition.Skills.HasSkill(Skill.Dash) && distance <= (int)definition.Range) score += (isTooClose ? 11.0 : 16.0) * turn.Nature.Chase;
      else score += (Math.Max(0.0, 14.0 - (distance * 2.5)) * turn.Nature.Chase) - (isTooClose ? 6.0 : 0.0);
    }
    // Whoever can't help themselves has to be helped.
    if (sights.InNeed.Count > 0) score += Math.Max(0.0, 30.0 - (sights.InNeed.Min(c => MatchExtensions.Distance(position, c)) * 7.0));

    var radius = tile.Kind == TileKind.Mountain || definition.Skills.HasSkill(Skill.Scout) ? 2 : 1;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var p = position + new Vector2I(dx, dy);
        if (game.IsInside(p) && !turn.Visible.Contains(game.Grid.GridPositionToIndex(p))) score += 4.0 * turn.Nature.Wander;
      }
    }
    return score;
  }

  private static bool TryTrain(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var (bestCity, bestType, bestScore) = (default(Vector2I), default(TroopType), double.NegativeInfinity);
    foreach (var cityId in game.CityIdsOf(turn.BotId)) {
      var city = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
      if (game.Troops[city].IsValid()) continue;
      var isFrontline = HasVisibleEnemyNear(turn, city, 4);
      foreach (var type in _troopTypes) {
        if (turn.HasFailed($"train:{city}:{type}") ||
            Training.Check(game, turn.BotId, city, type) != GameActionResult.Ok)
          continue;
        var score = ScoreUnit(turn, type, isFrontline);
        if (score > bestScore) (bestCity, bestType, bestScore) = (city, type, score);
      }
    }

    return !double.IsNegativeInfinity(bestScore) && Train(turn, bestCity, bestType, out step);
  }

  private static bool Train(BotTurn turn, Vector2I city, TroopType type, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    if (game.TrainTroop(turn.BotId, city, type) != GameActionResult.Ok) return turn.Fail($"train:{city}:{type}");
    step = turn.Step((viewerId, update) =>
      turn.IsSeenBy(viewerId, city) && (viewerId == 0 || !game.IsTroopHiddenFrom(viewerId, city))
        ? new TroopTrainedPacket {
          GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, Position = city, TroopType = (uint)type, Update = update
        }
        : null);
    return true;
  }

  private static double ScoreUnit(BotTurn turn, TroopType type, bool isFrontline) {
    var unit = turn.Game.Troops[type];
    var score = (unit.Attack * 2.0) + (unit.Movement * 1.5) + unit.Range + (isFrontline ? 5.0 : 0.0) - (unit.Cost * 0.2);
    if (isFrontline && unit.Defense >= 3f) score += 2.0;
    if (!isFrontline && unit.Movement >= 2 && turn.Game.Turn <= 6) score += 3.0;
    // An army of one kind of unit is easy to beat.
    var army = turn.Units.Select(u => u.Troop.Type).ToList();
    score -= army.Count(t => t == type) * SAMENESS_PENALTY / Math.Max(3.0, army.Count);
    // Helpers and agents are for armies that already have somebody to help.
    if (unit.Skills.HasSkill(Skill.Heal) || unit.Skills.HasSkill(Skill.Boost) || unit.Skills.HasSkill(Skill.Infiltrate))
      score += army.Count >= 5 && turn.Context.Rng.NextDouble() < 0.3 ? 4.0 : -4.0;
    // Swimmers only pay off with a real sea in front of them.
    if (unit.Skills.HasSkill(Skill.Water)) score -= turn.Game.OwnedCities(turn.BotId) >= 2 ? 1.0 : 5.0;
    return score;
  }

  private static bool HoldsVisibleEnemy(BotTurn turn, Vector2I position) {
    var troop = turn.Game.Troops[position];
    return troop.IsValid() && troop.Player != (uint)turn.BotId && IsEnemy(turn, (int)troop.Player) &&
           turn.Visible.Contains(turn.Game.Grid.GridPositionToIndex(position)) &&
           !turn.Game.IsTroopHiddenFrom(turn.BotId, position);
  }

  private static bool HasVisibleEnemyNear(BotTurn turn, Vector2I center, int radius) =>
    EnemiesNear(turn, center, radius) > 0;

  private static int EnemiesNear(BotTurn turn, Vector2I center, int radius) {
    var count = 0;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var position = center + new Vector2I(dx, dy);
        if (turn.Game.IsInside(position) && HoldsVisibleEnemy(turn, position)) count++;
      }
    }
    return count;
  }
}
