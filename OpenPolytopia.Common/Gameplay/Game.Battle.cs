namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Fights: blows, blasts and tentacles, agents who start a revolt, and enemies who change sides.</summary>
public partial class Game {
  public AttackResult Attack(int playerId, Vector2I from, Vector2I target) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedAttack(turnResult);
    var check = Combat.Check(this, playerId, from, target);
    if (check != GameActionResult.Ok) return RejectedAttack(check);

    if (Combat.CanDrench(this, playerId, from, target)) {
      Board.Face(from, Compass.Towards(from, target));
      Flood(target);
      SpendAttack(from, Troops[Troops[from].Type].Skills, kills: false);
      Settle();
      return new AttackResult(GameActionResult.Ok, Troops[from].Hp, 0, false, false, from);
    }

    var infiltrates = Troops[Troops[from].Type].Skills.HasSkill(Skill.Infiltrate);
    GoToWar(playerId, infiltrates ? this.CityAt(target)!.Value.Owner : (int)Troops[target].Player);
    Board.Face(from, Compass.Towards(from, target));
    // Segments can only look at what is in front of them.
    if (Troops[target].IsValid() && !GetTroopNote(target).Dragged) Board.Face(target, Compass.Towards(target, from));
    var result = infiltrates ? ResolveInfiltrate(player, from, target) : ResolveAttack(player, from, target);
    Settle();
    return result;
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
    if (forecast.Freezes) Board.AddTroopStatus(target, TroopStatusFlags.Frozen);
    if (forecast.Poisons) Board.AddTroopStatus(target, TroopStatusFlags.Poisoned);
    if (roll != House.MISS && skills.HasSkill(Skill.Drench)) Flood(target);
    if (roll != House.MISS && skills.HasSkill(Skill.Splash)) {
      foreach (var enemy in EnemiesAround(player.Id, target)) {
        if (!Troops[enemy].IsValid()) continue;
        // Toxic splashes sicken the neighbors, the others hurt them.
        if (skills.HasSkill(Skill.Poison)) Board.AddTroopStatus(enemy, TroopStatusFlags.Poisoned);
        else Hurt(enemy, Combat.HalfDamage(this, attack, attacker.Hp, maxHp, enemy), player, from);
      }
    }
    // Whoever was too close to somebody who has gone off isn't there any more.
    if (!Troops[from].IsValid()) return new AttackResult(GameActionResult.Ok, 0, Troops[target].Hp, true, kills, from, roll);
    if (forecast.Converts) Convert(player, from, target);

    var defenderHp = Troops[target].Hp;
    if (forecast.Retaliation > 0 && Hurt(from, forecast.Retaliation, defender, target, strikesBack: true))
      return new AttackResult(GameActionResult.Ok, 0, Troops[target].Hp, true, kills || !Troops[target].IsValid(), from, roll);
    if (forecast.PoisonsBack) Board.AddTroopStatus(from, TroopStatusFlags.Poisoned);

    SpendAttack(from, skills, kills || keeps);
    var advances = kills && definition.Range == 1 && CanAdvance(player, from, target);
    if (advances) Advance(player, from, target);
    var position = advances ? target : from;
    return new AttackResult(GameActionResult.Ok, Troops[position].Hp, defenderHp, !Troops[position].IsValid(), kills,
      position, roll);
  }

  /// <summary>Whoever attacks somebody is at war with them, whatever they have agreed on before.</summary>
  private void GoToWar(int attacker, int defender) {
    if (attacker != defender && !AreTeammates(attacker, defender)) Diplomacy.GoToWar(attacker, defender, Turn);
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
      Board.ModifyTroopNote(position, (ref TroopNote note) => note.StruckOnce = true);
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
    if (Troops[Troops[from].Type].Skills.HasSkill(Skill.Eat)) Board.Grow(from, target);
    else Board.Move(from, target);
    var isSoaked = GetOverlay(target) == TileOverlay.Flooded;
    Arrive(player, from, target);
    if (Troops[target].IsValid()) BlowBubble(player, target, isSoaked);
  }

  /// <summary>Takes health from a troop. Returns whether that was the end of it.</summary>
  private bool Hurt(Vector2I target, uint damage, PlayerState? by = null, Vector2I? from = null,
    bool strikesBack = false) {
    var troop = Troops[target];
    if (!troop.IsValid() || damage == 0) return false;
    if (damage < troop.Hp) {
      Troops.ModifyTroop(target, (ref TroopData data) => data.Hp -= damage);
      // Whatever makes a unit faster lasts until somebody attacks it.
      if (!strikesBack) Board.ClearTroopStatus(target, TroopStatusFlags.Boosted | TroopStatusFlags.Bubbled);
      return false;
    }

    var wasPoisoned = GetTroopStatus(target).HasFlag(TroopStatusFlags.Poisoned);
    Board.Remove(target);
    if (wasPoisoned) Rot(target);
    if (by != null && by.Id != (int)troop.Player) by.Kills++;
    if (from is { } killer && Troops[killer].IsValid()) Board.ModifyTroopNote(killer, (ref TroopNote note) => note.Kills++);
    if (Settings.House.Has(HouseRules.Fireworks)) GoOff(target, by);
    return true;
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
      GoToWar(player.Id, (int)Troops[enemy].Player);
      var damage = Combat.HalfDamage(this, Troops[stomper].Attack, hp, maxHp, enemy);
      Hurt(enemy, damage, player, position);
    }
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

  private void Lash(Vector2I from, Vector2I target) {
    if (this[(int)Troops[from].Player] is not { } owner || !Troops[target].IsValid()) return;
    GoToWar(owner.Id, (int)Troops[target].Player);
    BreakPeacefulStreak(owner);
    Hurt(target, LashOf(from, target), owner, from);
  }

  private uint LashOf(Vector2I from, Vector2I target) =>
    Combat.HalfDamage(this, Combat.AttackOf(this, from), Troops[from].Hp, this.MaxHpAt(from), target);

  /// <summary>Blows a unit up; a segment sets off all the ones behind it.</summary>
  private void Explode(PlayerState player, Vector2I position) {
    List<Vector2I> fuse = [position];
    if (Troops[position].Type == TroopType.Segment) fuse.AddRange(Board.CutTail(position));
    foreach (var charge in fuse) BlowUp(player, charge);
  }

  private void BlowUp(PlayerState player, Vector2I position) {
    var troop = Troops[position];
    var (attack, maxHp) = (Combat.AttackOf(this, position), this.MaxHpAt(position));
    var enemies = EnemiesAround(player.Id, position);
    Board.Remove(position);
    BreakPeacefulStreak(player);
    foreach (var enemy in enemies) {
      if (!Troops[enemy].IsValid()) continue;
      GoToWar(player.Id, (int)Troops[enemy].Player);
      if (!Hurt(enemy, Combat.HalfDamage(this, attack, troop.Hp, maxHp, enemy), player))
        Board.AddTroopStatus(enemy, TroopStatusFlags.Poisoned);
    }
    Rot(position);
  }

  /// <summary>Fungi on land, and the clathrus at sea, are bad company for enemies who don't fly over them.</summary>
  private void TryApplyFungiPoison(PlayerState player, Vector2I position) {
    var troop = Troops[position];
    if (player.Tribe.GrowsFungi() || !troop.IsValid() || Troops[troop.Type].Skills.HasSkill(Skill.Fly)) return;
    if (Construction.TypeAt(this, position) is not (BuildingType.Fungi or BuildingType.Clathrus)) return;
    var owner = Grid[position].Owner;
    if (owner != 0 && !this.AreFriends(player.Id, owner)) Board.AddTroopStatus(position, TroopStatusFlags.Poisoned);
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
    foreach (var part in Board.WholeBodyOf(target)) {
      var converted = Troops[part];
      Board.MoveIn(part, Troops[from].City);
      Troops.ModifyTroop(part, (ref TroopData data) => data.Player = (uint)player.Id);
      SpendTurn(part);
      Board.ModifyTroopNote(part, (ref TroopNote note) => note.StruckOnce = false);
      RevealAround(player, part, VisionRadiusAt(part, converted.Type));
    }
  }

  /// <summary>An agent slips into a city and starts a revolt: some stars, a blow to whoever holds it, and rebels.</summary>
  private AttackResult ResolveInfiltrate(PlayerState player, Vector2I from, Vector2I target) {
    var agent = Troops[Troops[from].Type].Skills;
    var forecast = Combat.ForecastRevolt(this, target);
    var victim = this[this.CityAt(target)!.Value.Owner];
    Board.Remove(from);
    if (victim != null) victim.Stars -= forecast.Stars;
    player.Stars += forecast.Stars;
    var kills = Hurt(target, forecast.Damage, player);
    if (agent.HasSkill(Skill.Poison) && Troops[target].IsValid()) Board.AddTroopStatus(target, TroopStatusFlags.Poisoned);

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
      if (!Board.IsInside(position) || Troops[position].IsValid() || !this.CanStand(player.Id, type, position)) continue;
      Troops.SpawnTroop(position, (uint)player.Id, 0, type);
      Troops.ModifyTroop(position, (ref TroopData data) => data.Moved = true);
      RevealAround(player, position, VisionRadiusAt(position, type));
      left--;
    }
  }

  private static AttackResult RejectedAttack(GameActionResult result) => new(result, 0, 0, false, false, default);
}
