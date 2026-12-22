namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Movement, combat, and training actions.</summary>
public partial class Game {
  private const int MAX_CITY_TROOPS = 31;

  private static readonly Vector2I[] _clockwiseFromNorth = [
    new(0, -1), new(1, -1), new(1, 0), new(1, 1),
    new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1),
  ];

  public GameActionResult MoveTroop(int playerId, Vector2I from, Vector2I to) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(from) || !IsInside(to)) return GameActionResult.InvalidPosition;

    var troop = Troops[from];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (troop.Moved || GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen)) return GameActionResult.TroopAlreadyMoved;
    if (!this.CanStillMove(from)) return GameActionResult.TroopAlreadyAttacked;
    if (!ReachableTiles(playerId, from).Contains(to)) return GameActionResult.Unreachable;
    // Somebody the player couldn't see is already there.
    if (Troops[to].IsValid()) return GameActionResult.HiddenEnemy;

    Step(player, from, to);
    Arrive(player, from, to);
    CheckTasks();
    return GameActionResult.Ok;
  }

  public AttackResult Attack(int playerId, Vector2I from, Vector2I target) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedAttack(turnResult);
    var check = Combat.Check(this, playerId, from, target);
    if (check != GameActionResult.Ok) return RejectedAttack(check);

    var infiltrates = Troops[Troops[from].Type].Skills.HasSkill(Skill.Infiltrate);
    TriggerHostileWar(playerId, infiltrates ? this.CityAt(target)!.Value.Owner : (int)Troops[target].Player);
    var result = infiltrates ? ResolveInfiltrate(player, from, target) : ResolveAttack(player, from, target);
    CheckTasks();
    return result;
  }

  public GameActionResult TrainTroop(int playerId, Vector2I city, TroopType type) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    var check = Training.Check(this, playerId, city, type);
    if (check != GameActionResult.Ok) return check;

    player.Stars -= (int)Troops[type].Cost;
    SpawnSpent(player, city, type, (uint)Grid[city].City);
    ApplyTentacles(player, city);
    CheckTasks();
    return GameActionResult.Ok;
  }

  public HashSet<Vector2I> ReachableTiles(int playerId, Vector2I from) =>
    IsInside(from) && Troops[from].Player == (uint)playerId
      ? this.ReachableTiles(_movement, from, _tileOverlays, _troopStatuses)
      : [];

  /// <summary>The most health a unit of this kind can have; see <see cref="MatchExtensions.MaxHpAt"/> for ships.</summary>
  public uint MaxHpOf(TroopData troop) =>
    Troops[troop.Type].MaxHp + (troop.Veteran ? TroopManager.VETERAN_HP : 0u);

  /// <summary>Puts a new unit on the board that has to wait for the next turn to act.</summary>
  private void SpawnSpent(PlayerState player, Vector2I position, TroopType type, uint cityId = 0) {
    Troops.SpawnTroop(position, (uint)player.Id, 0, type);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });
    MoveIntoCity(position, cityId);
    player.Score.AddScore(ScoreType.TroopSpawned(1, Troops[type].Cost));
    RevealAround(player, position, VisionRadiusAt(position, type));
  }

  /// <summary>Frees the place a unit takes up in its city.</summary>
  private void LeaveHome(TroopData troop) {
    if (troop.City != 0)
      Cities.ModifyCity(troop.City, (ref CityData city) => city.Troops = Math.Max(city.Troops - 1, 0));
  }

  /// <summary>Gives a unit a city to belong to; independent ones answer to nobody.</summary>
  private void MoveIntoCity(Vector2I position, uint cityId) {
    LeaveHome(Troops[position]);
    if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Independent)) cityId = 0;
    Troops.ModifyTroop(position, (ref TroopData data) => data.City = cityId);
    if (cityId != 0)
      Cities.ModifyCity(cityId, (ref CityData city) => city.Troops = Math.Min(city.Troops + 1, MAX_CITY_TROOPS));
  }

  /// <summary>Takes a troop from a tile to another, with everything it drags along.</summary>
  private void Step(PlayerState player, Vector2I from, Vector2I to) {
    var type = Troops[from].Type;
    Troops.MoveTroop(from, to);
    MoveTroopAuxState(from, to);
    if (type == TroopType.Centipede) MoveCentipedeChain(from, to, player);
    else if (type == TroopType.Segment) DetachSegment(Grid.GridPositionToIndex(from));
  }

  /// <summary>Moves a troop out of the way, to a tile next to its own, without spending its turn.</summary>
  private bool PushAside(Vector2I position) {
    if (this.FindRoomNextTo(position) is not { } room) return false;
    var before = Troops[position];
    Troops.MoveTroop(position, room);
    MoveTroopAuxState(position, room);
    RelocateTroopInCentipedeChains(Grid.GridPositionToIndex(position), Grid.GridPositionToIndex(room));
    Troops.ModifyTroop(room, (ref TroopData data) => data.Moved = before.Moved);
    if (this[(int)before.Player] is { } owner) RevealAround(owner, room, VisionRadiusAt(room, before.Type));
    return true;
  }

  /// <summary>What happens when a troop gets to a tile: it changes form on the shore and makes itself felt.</summary>
  private void Arrive(PlayerState player, Vector2I from, Vector2I to) {
    var type = Troops[to].Type;
    var skills = Troops[type].Skills;
    var tile = Grid[to];
    if (skills.Walks() && GetOverlay(to) != TileOverlay.Ice &&
        TroopMovement.IsFriendlyPort(tile, (uint)player.Id, (a, b) => this.AreFriends((int)a, (int)b)))
      Embark(to);
    else if (skills.HasSkill(Skill.Carry) && TroopMovement.IsGround(tile)) Disembark(player, to);
    else if (skills.HasSkill(Skill.Skate) && !(TroopMovement.IsWater(tile) && GetOverlay(to) == TileOverlay.Ice))
      Troops.ModifyTroop(to, (ref TroopData data) => data.Attacked = true);

    RevealAround(player, to, VisionRadiusAt(to, Troops[to].Type));
    if (skills.HasSkill(Skill.Algae)) GrowAlgae(from);
    // A giant lands as hard in the sea as it does on the shore.
    var stomper = skills.HasSkill(Skill.Stomp) ? type : Troops[to].Type;
    if (Troops[stomper].Skills.HasSkill(Skill.Stomp)) Stomp(player, to, stomper);
    ShapeSurroundings(player, to);
    ApplyTentacles(player, to);
    TryApplyFungiPoison(player, to);
  }

  private void Embark(Vector2I position) {
    var troop = Troops[position];
    ModifyTroopNote(position, (ref TroopNote note) => note.Carried = troop.Type);
    ChangeForm(position, Troops[troop.Type].BoardsAs ?? TroopType.Raft);
  }

  private void Disembark(PlayerState player, Vector2I position) {
    var ship = Troops[position];
    // Matches from before passengers were written down only know the ship.
    var passenger = CarriedTypeAt(position) ?? ship.Type switch {
      TroopType.Juggernaut => TroopType.Giant,
      TroopType.Dinghy => TroopType.Cloak,
      TroopType.Pirate => TroopType.Dagger,
      _ => player.TechTree.Unlocks(TechIds.SMITHERY) ? TroopType.Swordsman : TroopType.Warrior,
    };
    ModifyTroopNote(position, (ref TroopNote note) => note.Carried = null);
    ChangeForm(position, passenger);
  }

  /// <summary>Changes what a unit is on its way between land and sea: same health, turn over.</summary>
  private void ChangeForm(Vector2I position, TroopType type) {
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Type = type;
      data.Moved = true;
      data.Attacked = true;
    });
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(position, (ref TroopData data) => data.Hp = Math.Min(data.Hp, maxHp));
  }

  /// <summary>Ice, water and algae that some units bring along wherever they go.</summary>
  private void ShapeSurroundings(PlayerState player, Vector2I position) {
    var skills = Troops[Troops[position].Type].Skills;
    if (skills.HasSkill(Skill.AutoFreeze)) FreezeAround(player, position);
    if (skills.HasSkill(Skill.AutoFlood)) Flood(position);
    if (skills.HasSkill(Skill.Algae)) GrowAlgae(position);
  }

  /// <summary>Tentacles sting enemies as soon as they are close, no matter who came to whom.</summary>
  private void ApplyTentacles(PlayerState player, Vector2I position) {
    var enemies = EnemiesAround(player.Id, position);
    if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Tentacles)) {
      foreach (var enemy in enemies) Lash(position, enemy);
    }
    foreach (var enemy in enemies) {
      if (Troops[enemy].IsValid() && Troops[Troops[enemy].Type].Skills.HasSkill(Skill.Tentacles) &&
          !GetTroopStatus(enemy).HasFlag(TroopStatusFlags.Frozen))
        Lash(enemy, position);
    }
  }

  private List<Vector2I> EnemiesAround(int playerId, Vector2I position) =>
    [.. this.NeighborsOf(position).Where(p => Troops[p].IsValid() &&
                                              !this.AreFriends(playerId, (int)Troops[p].Player) &&
                                              !IsAttackLocked(playerId, (int)Troops[p].Player))];

  private void Stomp(PlayerState player, Vector2I position, TroopType stomper) {
    foreach (var enemy in EnemiesAround(player.Id, position)) {
      BreakPeacefulStreak(player);
      TriggerHostileWar(player.Id, (int)Troops[enemy].Player);
      var damage = Combat.HalfDamage(this, Troops[stomper].Attack, Troops[position].Hp, this.MaxHpAt(position), enemy);
      Hurt(enemy, damage, player, position);
    }
  }

  private void Lash(Vector2I from, Vector2I target) {
    if (this[(int)Troops[from].Player] is not { } owner || !Troops[target].IsValid()) return;
    TriggerHostileWar(owner.Id, (int)Troops[target].Player);
    var damage = Combat.HalfDamage(this, Combat.AttackOf(this, from), Troops[from].Hp, this.MaxHpAt(from), target);
    Hurt(target, damage, owner, from);
  }

  private void Flood(Vector2I position) {
    if (TroopMovement.IsGround(Grid[position])) SetOverlay(position, TileOverlay.Flooded);
  }

  private void GrowAlgae(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position]) || GetOverlay(position) != TileOverlay.None) return;
    SetOverlay(position, TileOverlay.Algae);
    ConnectCymantiCities();
  }

  private void ConnectCymantiCities() {
    foreach (var player in Players) {
      if (player is { Alive: true, Tribe: TribeType.Cymanti }) UpdateCityConnections(player);
    }
  }

  /// <summary>Takes health from a troop. Returns whether that was the end of it.</summary>
  private bool Hurt(Vector2I target, uint damage, PlayerState? by = null, Vector2I? from = null,
    bool strikesBack = false) {
    var troop = Troops[target];
    if (!troop.IsValid() || damage == 0) return false;
    if (damage < troop.Hp) {
      Troops.ModifyTroop(target, (ref TroopData data) => data.Hp -= damage);
      // A boost lasts until somebody attacks the unit.
      if (!strikesBack) ClearTroopStatus(target, TroopStatusFlags.Boosted);
      return false;
    }

    var wasPoisoned = GetTroopStatus(target).HasFlag(TroopStatusFlags.Poisoned);
    RemoveTroop(Grid.GridPositionToIndex(target));
    if (wasPoisoned) Rot(target);
    if (by != null) by.Kills++;
    if (from is { } killer && Troops[killer].IsValid()) ModifyTroopNote(killer, (ref TroopNote note) => note.Kills++);
    return true;
  }

  /// <summary>Something grows out of whatever died poisoned: algae in the water, spores on land.</summary>
  private void Rot(Vector2I position) {
    if (TroopMovement.IsWater(Grid[position])) GrowAlgae(position);
    else if (Grid[position].Kind != TileKind.Village && GetOverlay(position) == TileOverlay.None)
      SetOverlay(position, TileOverlay.Spores);
  }

  private AttackResult ResolveAttack(PlayerState player, Vector2I from, Vector2I target) {
    var forecast = Combat.Forecast(this, from, target);
    var attacker = Troops[from];
    var definition = Troops[attacker.Type];
    var skills = definition.Skills;
    var defender = this[(int)Troops[target].Player];
    var (attack, maxHp) = (Combat.AttackOf(this, from), this.MaxHpAt(from));
    if (definition.Attack > 0f) BreakPeacefulStreak(player);

    var kills = Hurt(target, forecast.Damage, player, from);
    if (forecast.Freezes) AddTroopStatus(target, TroopStatusFlags.Frozen);
    if (forecast.Poisons) AddTroopStatus(target, TroopStatusFlags.Poisoned);
    if (skills.HasSkill(Skill.Drench)) Flood(target);
    if (skills.HasSkill(Skill.Splash)) {
      foreach (var enemy in EnemiesAround(player.Id, target)) {
        // Toxic splashes sicken the neighbors, the others hurt them.
        if (skills.HasSkill(Skill.Poison)) AddTroopStatus(enemy, TroopStatusFlags.Poisoned);
        else Hurt(enemy, Combat.HalfDamage(this, attack, attacker.Hp, maxHp, enemy), player, from);
      }
    }
    if (forecast.Converts) Convert(player, from, target);

    var defenderHp = Troops[target].Hp;
    if (forecast.Retaliation > 0 && Hurt(from, forecast.Retaliation, defender, target, strikesBack: true))
      return new AttackResult(GameActionResult.Ok, 0, defenderHp, true, kills, from);

    SpendAttack(from, skills, kills);
    var advances = kills && definition.Range == 1 && CanAdvance(player, attacker.Type, target);
    if (advances) Advance(player, from, target);
    var position = advances ? target : from;
    return new AttackResult(GameActionResult.Ok, Troops[position].Hp, defenderHp, !Troops[position].IsValid(), kills,
      position);
  }

  private void BreakPeacefulStreak(PlayerState player) {
    player.LastAttackTurn = Turn;
    player.PeacefulTurns = 0;
  }

  /// <summary>Writes down what an attack leaves a unit with: another strike, a way out, or nothing.</summary>
  private void SpendAttack(Vector2I position, Skill[] skills, bool kills) {
    var strikesAgain = (kills && skills.HasSkill(Skill.Persist)) ||
                       (skills.HasSkill(Skill.DoubleAttack) && !GetTroopNote(position).StruckOnce);
    if (skills.HasSkill(Skill.DoubleAttack))
      ModifyTroopNote(position, (ref TroopNote note) => note.StruckOnce = true);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Attacked = !strikesAgain;
      if (strikesAgain) data.Moved = true;
      else if (skills.HasSkill(Skill.Escape)) data.Moved = false;
    });
  }

  private bool CanAdvance(PlayerState player, TroopType type, Vector2I target) =>
    this.CanStand(player.Id, type, target) ||
    (Troops[type].Skills.Walks() && TroopMovement.IsFriendlyPort(Grid[target], (uint)player.Id,
      (a, b) => this.AreFriends((int)a, (int)b)));

  /// <summary>Takes the ground of a beaten enemy.</summary>
  private void Advance(PlayerState player, Vector2I from, Vector2I target) {
    var attacker = Troops[from];
    if (Troops[attacker.Type].Skills.HasSkill(Skill.Eat) && Troops.IsRegistered(TroopType.Segment)) {
      Troops.MoveTroop(from, target);
      MoveTroopAuxState(from, target);
      GrowTail(player, from, target);
    }
    else {
      Step(player, from, target);
    }
    Troops.ModifyTroop(target, (ref TroopData data) => data.Moved = attacker.Moved);
    Arrive(player, from, target);
  }

  /// <summary>A centipede that has eaten leaves a new segment where it was, in front of the others.</summary>
  private void GrowTail(PlayerState player, Vector2I segment, Vector2I head) {
    Troops.SpawnTroop(segment, (uint)player.Id, 0, TroopType.Segment);
    Troops.ModifyTroop(segment, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });
    if (!_centipedeChains.Remove(Grid.GridPositionToIndex(segment), out var chain)) chain = [];
    chain.Insert(0, Grid.GridPositionToIndex(segment));
    _centipedeChains[Grid.GridPositionToIndex(head)] = chain;
  }

  /// <summary>Talks an enemy into changing sides: it moves in with whoever did the talking.</summary>
  private void Convert(PlayerState player, Vector2I from, Vector2I target) {
    var converted = Troops[target];
    var cost = Troops[converted.Type].Cost;
    this[(int)converted.Player]?.Score.AddScore(ScoreType.LoseTroop(cost));
    player.Score.AddScore(ScoreType.TroopSpawned(1, cost));
    RemoveFromCentipedeChains(Grid.GridPositionToIndex(target));
    MoveIntoCity(target, Troops[from].City);
    Troops.ModifyTroop(target, (ref TroopData data) => {
      data.Player = (uint)player.Id;
      data.Moved = true;
      data.Attacked = true;
    });
    RevealAround(player, target, VisionRadiusAt(target, converted.Type));
  }

  /// <summary>An agent slips into a city and starts a revolt: some stars, a blow to whoever holds it, and rebels.</summary>
  private AttackResult ResolveInfiltrate(PlayerState player, Vector2I from, Vector2I target) {
    var agent = Troops[Troops[from].Type].Skills;
    var forecast = Combat.ForecastRevolt(this, target);
    var victim = this[this.CityAt(target)!.Value.Owner];
    RemoveTroop(Grid.GridPositionToIndex(from));
    if (victim != null) victim.Stars -= forecast.Stars;
    player.Stars += forecast.Stars;
    var kills = Hurt(target, forecast.Damage, player);

    var left = forecast.Rebels;
    if (agent.HasSkill(Skill.Fly)) {
      SpawnRebels(player, target, TroopType.InsectEgg, ref left);
    }
    else {
      var (first, second) = agent.HasSkill(Skill.Water)
        ? (TroopType.Pirate, TroopType.Dagger)
        : (TroopType.Dagger, TroopType.Pirate);
      SpawnRebels(player, target, first, ref left);
      SpawnRebels(player, target, second, ref left);
    }
    return new AttackResult(GameActionResult.Ok, 0u, Troops[target].Hp, true, kills, from);
  }

  private void SpawnRebels(PlayerState player, Vector2I city, TroopType type, ref int left) {
    foreach (var offset in _clockwiseFromNorth) {
      var position = city + offset;
      if (left == 0) return;
      if (!IsInside(position) || Troops[position].IsValid() || !this.CanStand(player.Id, type, position)) continue;
      Troops.SpawnTroop(position, (uint)player.Id, 0, type);
      Troops.ModifyTroop(position, (ref TroopData data) => data.Moved = true);
      RevealAround(player, position, VisionRadiusAt(position, type));
      left--;
    }
  }

  private static AttackResult RejectedAttack(GameActionResult result) => new(result, 0, 0, false, false, default);
}

public readonly record struct AttackResult(GameActionResult Result, uint AttackerHp, uint DefenderHp,
  bool AttackerKilled, bool DefenderKilled, Vector2I AttackerPosition);
