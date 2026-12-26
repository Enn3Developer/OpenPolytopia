namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What an attack does, before it happens.</summary>
public readonly record struct CombatForecast(uint Damage, uint Retaliation, bool Kills, bool Dies, bool Converts,
  bool Freezes, bool Poisons, bool PoisonsBack = false);

/// <summary>What a unit gets out of slipping into a city.</summary>
public readonly record struct RevoltForecast(int Stars, int Rebels, uint Damage);

/// <summary>Who can hit whom, how hard, and what comes back.</summary>
public static class Combat {
  /// <summary>What it's worth to know how to fortify in a city, or to stand where the land helps.</summary>
  public const float TERRAIN_BONUS = 1.5f;
  /// <summary>The same behind the walls of a city.</summary>
  public const float WALL_BONUS = 4f;
  private const float POISON_PENALTY = 0.5f;
  /// <summary>The attack of a revolt on whoever holds the city.</summary>
  private const float REVOLT_ATTACK = 2f;
  private const int MAX_REBELS = 5;

  public static float AttackOf(IMatch match, Vector2I position) => match.Troops[match.Troops[position].Type].Attack;

  /// <summary>How much a troop's defense is multiplied where it stands.</summary>
  public static float DefenseBonus(IMatch match, Vector2I position) {
    var bonus = CoverAt(match, position);
    return match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned) ? bonus * POISON_PENALTY : bonus;
  }

  /// <summary>What the place where a troop stands does for its defense: 1 is nothing.</summary>
  public static float CoverAt(IMatch match, Vector2I position) {
    var defender = match.Troops[position];
    if (!defender.IsValid()) return 1f;
    if (match.CityAt(position) is not { } city) return match.IsCovered(position) ? TERRAIN_BONUS : 1f;
    return city.Owner == (int)defender.Player && match.Troops[defender.Type].Skills.HasSkill(Skill.Fortify)
      ? city.Wall ? WALL_BONUS : TERRAIN_BONUS
      : 1f;
  }

  /// <summary>Whether the people of the troop on a tile have learned how to defend themselves on that kind of ground.</summary>
  public static bool KnowsTheGround(IMatch match, Vector2I position) {
    var owner = (int)match.Troops[position].Player;
    if (match.GetOverlay(position) == TileOverlay.Flooded && match.TribeOf(owner) == TribeType.Aquarion && match.Unlocks(owner, TechIds.AQUATISM)) return true;
    var tech = match.Grid[position].Kind switch {
      TileKind.Forest => TechIds.ARCHERY,
      TileKind.Mountain => TechIds.CLIMBING,
      TileKind.Water or TileKind.Ocean => TechIds.AQUATISM,
      _ => null,
    };
    return tech != null && match.Unlocks(owner, tech);
  }

  /// <summary>
  /// Whether a player knows what lies between two tiles: nobody shoots across land that they have never seen, even if there is
  /// somebody behind it that they can see. Where the line runs right between two tiles, one of them is enough.
  /// </summary>
  public static bool SeesTheWay(IMatch match, int playerId, Vector2I from, Vector2I target) {
    var distance = MatchExtensions.Distance(from, target);
    if (distance < 2) return true;
    var isExplored = match.ExploredBy(playerId);
    bool Knows(Vector2 place) => isExplored(match.Grid.GridPositionToIndex(new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Y))));
    var nudge = new Vector2(0.01f, 0.01f);
    for (var step = 1; step < distance; step++) {
      var place = (Vector2)from + ((Vector2)(target - from) * step / distance);
      if (!Knows(place - nudge) && !Knows(place + nudge)) return false;
    }
    return true;
  }

  /// <summary>Whether a player can order the troop on <paramref name="from"/> to go for <paramref name="target"/>.</summary>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I from, Vector2I target) {
    if (!match.IsInside(from) || !match.IsInside(target)) return GameActionResult.InvalidPosition;
    var ready = CheckReady(match, playerId, from);
    if (ready != GameActionResult.Ok) return ready;

    var attacker = match.Troops[from];
    var definition = match.Troops[attacker.Type];
    var inRange = MatchExtensions.Distance(from, target) <= (int)definition.Range;
    if (definition.Skills.HasSkill(Skill.Infiltrate)) {
      if (!inRange) return GameActionResult.OutOfRange;
      if (match.CityAt(target) is not { } city) return GameActionResult.NoTarget;
      if (city.Owner == 0 || city.Owner == playerId) return GameActionResult.NotEnemy;
      return IsOffLimits(match, playerId, city.Owner) ? GameActionResult.DiplomacyBlocked : GameActionResult.Ok;
    }

    var defender = match.Troops[target];
    inRange = inRange && SeesTheWay(match, playerId, from, target);
    if (CanDrench(match, playerId, from, target)) return inRange ? GameActionResult.Ok : GameActionResult.OutOfRange;
    if (!defender.IsValid()) return GameActionResult.NoTarget;
    if (defender.Player == attacker.Player) return GameActionResult.NotEnemy;
    // Whoever can't be seen isn't there, as far as the attacker is told.
    if (match.IsTroopHiddenFrom(playerId, target) ||
        !match.ExploredBy(playerId)(match.Grid.GridPositionToIndex(target)))
      return GameActionResult.NoTarget;
    if (IsOffLimits(match, playerId, (int)defender.Player)) return GameActionResult.DiplomacyBlocked;
    return inRange ? GameActionResult.Ok : GameActionResult.OutOfRange;
  }

  /// <summary>
  /// Whether a troop would only wet the ground if it went for a tile: there is land that isn't flooded yet, nobody on it as far as
  /// its owner can tell, and it doesn't belong to anybody who would mind and can't be attacked.
  /// </summary>
  public static bool CanDrench(IMatch match, int playerId, Vector2I from, Vector2I target) =>
    match.Troops[match.Troops[from].Type].Skills.HasSkill(Skill.Drench) && CanFlood(match, target) &&
    (!match.Troops[target].IsValid() || match.IsTroopHiddenFrom(playerId, target)) &&
    !match.AreAtPeace(playerId, match.Grid[target].Owner) && !match.IsAttackLocked(playerId, match.Grid[target].Owner) &&
    match.ExploredBy(playerId)(match.Grid.GridPositionToIndex(target));

  /// <summary>Whether water would stay on a tile. It runs off mountains, and people keep it out of their cities.</summary>
  public static bool CanFlood(IMatch match, Vector2I position) =>
    match.Grid[position].Kind is TileKind.Field or TileKind.Forest && match.GetOverlay(position) != TileOverlay.Flooded;

  /// <summary>Whether a troop can attack at all this turn, targets aside.</summary>
  public static GameActionResult CheckReady(IMatch match, int playerId, Vector2I from) {
    var attacker = match.Troops[from];
    if (!attacker.IsValid()) return GameActionResult.NoTroop;
    if (attacker.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (attacker.Attacked || match.GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen))
      return GameActionResult.TroopAlreadyAttacked;

    var definition = match.Troops[attacker.Type];
    if (attacker.Moved && !definition.Skills.HasSkill(Skill.Dash)) return GameActionResult.TroopAlreadyMoved;
    var canStrike = definition.Range > 0 && (definition.Attack > 0f || definition.Skills.HasSkill(Skill.Convert) ||
                                             definition.Skills.HasSkill(Skill.Infiltrate));
    return canStrike ? GameActionResult.Ok : GameActionResult.CannotAttack;
  }

  /// <summary>Everybody a troop could attack right now.</summary>
  public static IEnumerable<Vector2I> TargetsOf(IMatch match, int playerId, Vector2I from) {
    if (!match.IsInside(from) || CheckReady(match, playerId, from) != GameActionResult.Ok) yield break;
    var range = (int)match.Troops[match.Troops[from].Type].Range;
    for (var dy = -range; dy <= range; dy++) {
      for (var dx = -range; dx <= range; dx++) {
        var target = from + new Vector2I(dx, dy);
        if (match.IsInside(target) && Check(match, playerId, from, target) == GameActionResult.Ok && !CanDrench(match, playerId, from, target)) yield return target;
      }
    }
  }

  /// <summary>The outcome of an attack between two troops, as both sides stand now.</summary>
  /// <param name="match">The match.</param>
  /// <param name="from">Who attacks.</param>
  /// <param name="target">Who is attacked.</param>
  /// <param name="distance">Tiles between them when the attack comes; as many as there are now if it isn't given.</param>
  /// <param name="roll">What it says on the die, where blows are rolled. Whoever only wants to know what to expect doesn't throw it.</param>
  public static CombatForecast Forecast(IMatch match, Vector2I from, Vector2I target, int? distance = null, int roll = 0) {
    var attacker = match.Troops[from];
    var defender = match.Troops[target];
    var skills = match.Troops[attacker.Type].Skills;
    var defenderDef = match.Troops[defender.Type];
    var attack = AttackOf(match, from);
    if (attack <= 0f) return new CombatForecast(0, 0, false, false, skills.HasSkill(Skill.Convert), false, false);

    DamageCalculator.ComputeMeleeDamage(attack, attacker.Hp, match.MaxHpAt(from), defenderDef.Defense, defender.Hp,
      match.MaxHpAt(target), out var damage, out var retaliation, DefenseBonus(match, target));
    damage = roll switch { House.MISS => 0, House.BULLSEYE => damage * 2, _ => damage };
    var kills = damage >= defender.Hp;
    var converts = !kills && skills.HasSkill(Skill.Convert);
    // Whoever changes sides, freezes on the spot or never saw it coming doesn't strike back, and neither does who has no idea of what
    // there is where the blow came from.
    var strikesBack = !kills && !converts && !skills.HasSkill(Skill.Surprise) && !skills.HasSkill(Skill.Freeze) &&
                      !defenderDef.Skills.HasSkill(Skill.Stiff) &&
                      !match.GetTroopStatus(target).HasFlag(TroopStatusFlags.Frozen) &&
                      match.ExploredBy((int)defender.Player)(match.Grid.GridPositionToIndex(from)) &&
                      (distance ?? MatchExtensions.Distance(from, target)) <= (int)defenderDef.Range;
    if (!strikesBack) retaliation = 0;
    var dies = retaliation >= attacker.Hp;
    return new CombatForecast(damage, retaliation, kills, dies, converts,
      !kills && roll != House.MISS && skills.HasSkill(Skill.Freeze), !kills && roll != House.MISS && skills.HasSkill(Skill.Poison),
      retaliation > 0 && !dies && defenderDef.Skills.HasSkill(Skill.Poison));
  }

  /// <summary>Half of a full attack on a troop: splashes, explosions, stomps and tentacles.</summary>
  public static uint HalfDamage(IMatch match, float attack, uint hp, uint maxHp, Vector2I target) {
    var defender = match.Troops[target];
    return DamageCalculator.ComputeSplashDamage(attack, hp, maxHp, match.Troops[defender.Type].Defense, defender.Hp,
      match.MaxHpAt(target), DefenseBonus(match, target));
  }

  /// <summary>What a revolt in a city is worth.</summary>
  public static RevoltForecast ForecastRevolt(IMatch match, Vector2I target) {
    if (match.CityAt(target) is not { Owner: > 0 } city) return default;
    var cityId = (uint)match.Grid[target].City;
    var stars = Math.Clamp(match.StarsOf(city.Owner), 0, Economy.YieldOf(match, cityId));
    var troop = match.Troops[target];
    var damage = troop.IsValid() && (int)troop.Player == city.Owner
      ? DamageCalculator.ComputeRangedDamage(REVOLT_ATTACK, 1, 1, match.Troops[troop.Type].Defense, troop.Hp,
        match.MaxHpAt(target), DefenseBonus(match, target))
      : 0u;
    return new RevoltForecast(stars, Math.Clamp(city.Level, 1, MAX_REBELS), damage);
  }

  private static bool IsOffLimits(IMatch match, int playerId, int otherId) =>
    match.AreFriends(playerId, otherId) || match.IsAttackLocked(playerId, otherId);
}
