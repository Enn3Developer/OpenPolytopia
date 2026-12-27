namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Movement, combat, and training actions.</summary>
public partial class Game {
  private const int MAX_CITY_TROOPS = 31;

  public GameActionResult MoveTroop(int playerId, Vector2I from, Vector2I to) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(from) || !IsInside(to)) return GameActionResult.InvalidPosition;

    var troop = Troops[from];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (troop.Moved || GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen)) return GameActionResult.TroopAlreadyMoved;
    if (GetTroopNote(from).Dragged) return GameActionResult.Unreachable;
    if (!this.CanStillMove(from)) return GameActionResult.TroopAlreadyAttacked;
    var path = this.FindPath(_movement, from, to, _tileOverlays, _troopStatuses);
    if (path.Count == 0) return GameActionResult.Unreachable;
    // Somebody the player couldn't see is already there.
    if (Troops[to].IsValid()) return GameActionResult.HiddenEnemy;

    var isSoaked = path.Exists(step => GetOverlay(step) == TileOverlay.Flooded);
    // The cold doesn't wait for whoever brings it to arrive somewhere.
    if (Troops[troop.Type].Skills.HasSkill(Skill.AutoFreeze)) {
      foreach (var step in path.SkipLast(1)) FreezeAround(player, step);
    }
    Step(from, to);
    Face(to, to - (path.Count > 1 ? path[^2] : from));
    Arrive(player, from, to);
    if (Troops[to].IsValid()) BlowBubble(player, to, isSoaked);
    Settle();
    return GameActionResult.Ok;
  }

  public AttackResult Attack(int playerId, Vector2I from, Vector2I target) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedAttack(turnResult);
    var check = Combat.Check(this, playerId, from, target);
    if (check != GameActionResult.Ok) return RejectedAttack(check);

    if (Combat.CanDrench(this, playerId, from, target)) {
      Face(from, Compass.Towards(from, target));
      Flood(target);
      SpendAttack(from, Troops[Troops[from].Type].Skills, kills: false);
      Settle();
      return new AttackResult(GameActionResult.Ok, Troops[from].Hp, 0, false, false, from);
    }

    var infiltrates = Troops[Troops[from].Type].Skills.HasSkill(Skill.Infiltrate);
    TriggerHostileWar(playerId, infiltrates ? this.CityAt(target)!.Value.Owner : (int)Troops[target].Player);
    Face(from, Compass.Towards(from, target));
    // Segments can only look at what is in front of them.
    if (Troops[target].IsValid() && !GetTroopNote(target).Dragged) Face(target, Compass.Towards(target, from));
    var result = infiltrates ? ResolveInfiltrate(player, from, target) : ResolveAttack(player, from, target);
    Settle();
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
    Settle();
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
  private void Step(Vector2I from, Vector2I to) {
    Troops.MoveTroop(from, to);
    MoveTroopAuxState(from, to);
    DragTail(from, to);
  }

  private void Face(Vector2I position, Vector2I way) =>
    ModifyTroopNote(position, (ref TroopNote note) => note.Facing = way);

  /// <summary>
  /// Makes room for somebody who appears on the tile of a troop: it is pushed out of the way, without spending its turn
  /// or turning around. With nowhere to go, it is gone.
  /// </summary>
  private void PushAside(Vector2I position, PlayerState newcomer) {
    if (!Troops[position].IsValid()) return;
    if (this.FindRoomNextTo(position, newcomer.Id) is not { } room) {
      RemoveTroop(Grid.GridPositionToIndex(position));
      return;
    }
    var (before, facing) = (Troops[position], this.FacingAt(position));
    Troops.MoveTroop(position, room);
    MoveTroopAuxState(position, room);
    Face(room, facing);
    Reattach(position, room);
    if (this[(int)before.Player] is not { } owner) return;
    if (Troops[before.Type].Skills.HasSkill(Skill.Carry) && TroopMovement.IsLanding(Grid[room], GetOverlay(room))) Disembark(owner, room);
    Troops.ModifyTroop(room, (ref TroopData data) => (data.Moved, data.Attacked) = (before.Moved, before.Attacked));
    RevealAround(owner, room, VisionRadiusAt(room, Troops[room].Type));
  }

  /// <summary>What happens when a troop gets to a tile: it changes form on the shore and makes itself felt.</summary>
  private void Arrive(PlayerState player, Vector2I from, Vector2I to) {
    var type = Troops[to].Type;
    var skills = Troops[type].Skills;
    var tile = Grid[to];
    if (this.EmbarksAt(player.Id, type, to) && this.FitsOnAShip(to)) Embark(to);
    else if (skills.HasSkill(Skill.Carry) && TroopMovement.IsLanding(tile, GetOverlay(to))) Disembark(player, to);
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

  /// <summary>
  /// Aquarion who know their waterways get a bubble whenever they swim onto flooded land. It takes them further until somebody hits
  /// it, or until they touch dry land.
  /// </summary>
  private void BlowBubble(PlayerState player, Vector2I position, bool isSoaked) {
    if (TroopMovement.IsGround(Grid[position]) && GetOverlay(position) != TileOverlay.Flooded)
      ClearTroopStatus(position, TroopStatusFlags.Bubbled);
    else if (isSoaked && player.Tribe == TribeType.Aquarion && player.TechTree.Unlocks(TechIds.ROADS) &&
             Troops[Troops[position].Type].Skills.HasSkill(Skill.Amphibious))
      AddTroopStatus(position, TroopStatusFlags.Bubbled);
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
    // However many there are around, only the strongest one gets to sting.
    var stingers = enemies.Where(enemy => Troops[enemy].IsValid() && Troops[Troops[enemy].Type].Skills.HasSkill(Skill.Tentacles) &&
                                          !GetTroopStatus(enemy).HasFlag(TroopStatusFlags.Frozen)).ToList();
    if (stingers.Count > 0 && Troops[position].IsValid()) Lash(stingers.MaxBy(stinger => LashOf(stinger, position)), position);
  }

  private List<Vector2I> EnemiesAround(int playerId, Vector2I position) =>
    [.. this.NeighborsOf(position).Where(p => Troops[p].IsValid() &&
                                              !this.AreFriends(playerId, (int)Troops[p].Player) &&
                                              !IsAttackLocked(playerId, (int)Troops[p].Player))];

  private void Stomp(PlayerState player, Vector2I position, TroopType stomper) {
    var (hp, maxHp) = (Troops[position].Hp, this.MaxHpAt(position));
    foreach (var enemy in EnemiesAround(player.Id, position)) {
      if (!Troops[enemy].IsValid()) continue;
      BreakPeacefulStreak(player);
      TriggerHostileWar(player.Id, (int)Troops[enemy].Player);
      var damage = Combat.HalfDamage(this, Troops[stomper].Attack, hp, maxHp, enemy);
      Hurt(enemy, damage, player, position);
    }
  }

  private void Lash(Vector2I from, Vector2I target) {
    if (this[(int)Troops[from].Player] is not { } owner || !Troops[target].IsValid()) return;
    TriggerHostileWar(owner.Id, (int)Troops[target].Player);
    BreakPeacefulStreak(owner);
    Hurt(target, LashOf(from, target), owner, from);
  }

  private uint LashOf(Vector2I from, Vector2I target) =>
    Combat.HalfDamage(this, Combat.AttackOf(this, from), Troops[from].Hp, this.MaxHpAt(from), target);

  /// <summary>Lets the water in. A road at the bottom of a lake is of no use to anybody.</summary>
  private void Flood(Vector2I position) {
    if (!Combat.CanFlood(this, position)) return;
    SetOverlay(position, TileOverlay.Flooded);
    Grid.ModifyTile(position, (ref Tile t) => t.Roads = false);
  }

  /// <summary>Algae cover a piece of water, with a fruit on top if nothing has been built there.</summary>
  private void GrowAlgae(Vector2I position) {
    if (!TroopMovement.IsWater(Grid[position]) || GetOverlay(position) != TileOverlay.None) return;
    SetOverlay(position, TileOverlay.Algae);
    if (Grid[position] is { Building: 0, Wonder: Wonder.None, Ruin: false }) Grid.ModifyTile(position, (ref Tile t) => SetNectar(ref t, true));
  }

  /// <summary>Takes health from a troop. Returns whether that was the end of it.</summary>
  private bool Hurt(Vector2I target, uint damage, PlayerState? by = null, Vector2I? from = null,
    bool strikesBack = false) {
    var troop = Troops[target];
    if (!troop.IsValid() || damage == 0) return false;
    if (damage < troop.Hp) {
      Troops.ModifyTroop(target, (ref TroopData data) => data.Hp -= damage);
      // Whatever makes a unit faster lasts until somebody attacks it.
      if (!strikesBack) ClearTroopStatus(target, TroopStatusFlags.Boosted | TroopStatusFlags.Bubbled);
      return false;
    }

    var wasPoisoned = GetTroopStatus(target).HasFlag(TroopStatusFlags.Poisoned);
    RemoveTroop(Grid.GridPositionToIndex(target));
    if (wasPoisoned) Rot(target);
    if (by != null && by.Id != (int)troop.Player) by.Kills++;
    if (from is { } killer && Troops[killer].IsValid()) ModifyTroopNote(killer, (ref TroopNote note) => note.Kills++);
    if (Settings.House.Has(HouseRules.Fireworks)) GoOff(target, by);
    return true;
  }

  /// <summary>Something grows out of whatever died poisoned: algae in the water, spores on land.</summary>
  private void Rot(Vector2I position) {
    if (TroopMovement.IsWater(Grid[position])) GrowAlgae(position);
    else if (Grid[position].Kind != TileKind.Village && GetOverlay(position) == TileOverlay.None)
      SetOverlay(position, TileOverlay.Spores);
  }

  private AttackResult ResolveAttack(PlayerState player, Vector2I from, Vector2I target) {
    var attacker = Troops[from];
    var definition = Troops[attacker.Type];
    var skills = definition.Skills;
    var roll = definition.Attack > 0f ? Roll() : (byte)0;
    var forecast = Combat.Forecast(this, from, target, roll: roll);
    var defender = this[(int)Troops[target].Player];
    var (attack, maxHp) = (Combat.AttackOf(this, from), this.MaxHpAt(from));
    if (definition.Attack > 0f) BreakPeacefulStreak(player);

    // Whoever eats their enemies doesn't take them in.
    var keeps = forecast.Kills && Settings.House.Has(HouseRules.FindersKeepers) && !skills.HasSkill(Skill.Eat);
    if (keeps) Enlist(player, from, target);
    var kills = !keeps && Hurt(target, forecast.Damage, player, from);
    if (forecast.Freezes) AddTroopStatus(target, TroopStatusFlags.Frozen);
    if (forecast.Poisons) AddTroopStatus(target, TroopStatusFlags.Poisoned);
    if (roll != House.MISS && skills.HasSkill(Skill.Drench)) Flood(target);
    if (roll != House.MISS && skills.HasSkill(Skill.Splash)) {
      foreach (var enemy in EnemiesAround(player.Id, target)) {
        if (!Troops[enemy].IsValid()) continue;
        // Toxic splashes sicken the neighbors, the others hurt them.
        if (skills.HasSkill(Skill.Poison)) AddTroopStatus(enemy, TroopStatusFlags.Poisoned);
        else Hurt(enemy, Combat.HalfDamage(this, attack, attacker.Hp, maxHp, enemy), player, from);
      }
    }
    // Whoever was too close to somebody who has gone off isn't there any more.
    if (!Troops[from].IsValid()) return new AttackResult(GameActionResult.Ok, 0, Troops[target].Hp, true, kills, from, roll);
    if (forecast.Converts) Convert(player, from, target);

    var defenderHp = Troops[target].Hp;
    if (forecast.Retaliation > 0 && Hurt(from, forecast.Retaliation, defender, target, strikesBack: true))
      return new AttackResult(GameActionResult.Ok, 0, Troops[target].Hp, true, kills || !Troops[target].IsValid(), from, roll);
    if (forecast.PoisonsBack) AddTroopStatus(from, TroopStatusFlags.Poisoned);

    SpendAttack(from, skills, kills || keeps);
    var advances = kills && definition.Range == 1 && CanAdvance(player, from, target);
    if (advances) Advance(player, from, target);
    var position = advances ? target : from;
    return new AttackResult(GameActionResult.Ok, Troops[position].Hp, defenderHp, !Troops[position].IsValid(), kills,
      position, roll);
  }

  private void BreakPeacefulStreak(PlayerState player) {
    player.LastAttackTurn = Turn;
    player.PeacefulTurns = 0;
  }

  /// <summary>Writes down what an attack leaves a unit with: another strike, a way out, or nothing.</summary>
  private void SpendAttack(Vector2I position, Skill[] skills, bool kills) {
    var strikesAgain = (kills && skills.HasSkill(Skill.Persist)) ||
                       (skills.HasSkill(Skill.DoubleAttack) && !GetTroopNote(position).StruckOnce);
    if (skills.HasSkill(Skill.DoubleAttack) || skills.HasSkill(Skill.Explode))
      ModifyTroopNote(position, (ref TroopNote note) => note.StruckOnce = true);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Attacked = !strikesAgain;
      if (strikesAgain) data.Moved = true;
      else if (skills.HasSkill(Skill.Escape)) data.Moved = false;
    });
  }

  /// <summary>
  /// Whether a troop could take the place of whoever it has just beaten. A crew that has won on land goes ashore. Whoever eats their
  /// enemies has a tail afterwards, and with that nobody goes aboard.
  /// </summary>
  private bool CanAdvance(PlayerState player, Vector2I from, Vector2I target) {
    var type = Troops[from].Type;
    return this.CanStand(player.Id, type, target) || this.CanLand(from, target) ||
           (!Troops[type].Skills.HasSkill(Skill.Eat) && this.EmbarksAt(player.Id, type, target));
  }

  /// <summary>Takes the ground of a beaten enemy.</summary>
  private void Advance(PlayerState player, Vector2I from, Vector2I target) {
    var attacker = Troops[from];
    if (Troops[attacker.Type].Skills.HasSkill(Skill.Eat) && Troops.IsRegistered(TroopType.Segment)) {
      Troops.MoveTroop(from, target);
      MoveTroopAuxState(from, target);
      GrowTail(player, from, target);
    }
    else {
      Step(from, target);
    }
    Troops.ModifyTroop(target, (ref TroopData data) => data.Moved = attacker.Moved);
    var isSoaked = GetOverlay(target) == TileOverlay.Flooded;
    Arrive(player, from, target);
    if (Troops[target].IsValid()) BlowBubble(player, target, isSoaked);
  }

  /// <summary>
  /// Talks an enemy into changing sides: it moves in with whoever did the talking. A centipede comes along as a whole,
  /// whatever part of it was convinced.
  /// </summary>
  private void Convert(PlayerState player, Vector2I from, Vector2I target) {
    player.Converts++;
    ChangeSides(player, from, target);
  }

  private void ChangeSides(PlayerState player, Vector2I from, Vector2I target) {
    foreach (var part in WholeBodyOf(target)) {
      var converted = Troops[part];
      MoveIntoCity(part, Troops[from].City);
      Troops.ModifyTroop(part, (ref TroopData data) => data.Player = (uint)player.Id);
      SpendTurn(part);
      ModifyTroopNote(part, (ref TroopNote note) => note.StruckOnce = false);
      RevealAround(player, part, VisionRadiusAt(part, converted.Type));
    }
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
    if (agent.HasSkill(Skill.Poison) && Troops[target].IsValid()) AddTroopStatus(target, TroopStatusFlags.Poisoned);

    var left = forecast.Rebels;
    if (agent.HasSkill(Skill.Fly)) {
      SpawnRebels(player, target, TroopType.InsectEgg, ref left);
    }
    else if (agent.HasSkill(Skill.Amphibious)) {
      SpawnRebels(player, target, TroopType.MermaidDagger, ref left);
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
    foreach (var offset in Compass.Points) {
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
  bool AttackerKilled, bool DefenderKilled, Vector2I AttackerPosition, byte Roll = 0);
