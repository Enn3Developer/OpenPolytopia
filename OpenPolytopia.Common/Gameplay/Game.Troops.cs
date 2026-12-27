namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Troops that aren't fighting: they walk, sail, rest and grow up.</summary>
public partial class Game {
  /// <summary>Health that a healer gives to everybody around.</summary>
  private const uint HEAL_OTHERS = 4;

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

  public GameActionResult MoveTroop(int playerId, Vector2I from, Vector2I to) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!Board.IsInside(from) || !Board.IsInside(to)) return GameActionResult.InvalidPosition;

    var troop = Troops[from];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (troop.Moved || GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen)) return GameActionResult.TroopAlreadyMoved;
    if (GetTroopNote(from).Dragged) return GameActionResult.Unreachable;
    if (!this.CanStillMove(from)) return GameActionResult.TroopAlreadyAttacked;
    var path = this.FindPath(_movement, from, to, Board.Overlays, Board.Statuses);
    if (path.Count == 0) return GameActionResult.Unreachable;
    // Somebody the player couldn't see is already there.
    if (Troops[to].IsValid()) return GameActionResult.HiddenEnemy;

    var isSoaked = path.Exists(step => GetOverlay(step) == TileOverlay.Flooded);
    // The cold doesn't wait for whoever brings it to arrive somewhere.
    if (Troops[troop.Type].Skills.HasSkill(Skill.AutoFreeze)) {
      foreach (var step in path.SkipLast(1)) FreezeAround(player, step);
    }
    Board.Move(from, to);
    Troops.ModifyTroop(to, (ref TroopData data) => data.Moved = true);
    Board.Face(to, to - (path.Count > 1 ? path[^2] : from));
    Arrive(player, from, to);
    if (Troops[to].IsValid()) BlowBubble(player, to, isSoaked);
    Settle();
    return GameActionResult.Ok;
  }

  public HashSet<Vector2I> ReachableTiles(int playerId, Vector2I from) =>
    Board.IsInside(from) && Troops[from].Player == (uint)playerId
      ? this.ReachableTiles(_movement, from, Board.Overlays, Board.Statuses)
      : [];

  /// <summary>Puts a new unit on the board that has to wait for the next turn to act.</summary>
  private void SpawnSpent(PlayerState player, Vector2I position, TroopType type, uint cityId = 0) {
    Troops.SpawnTroop(position, (uint)player.Id, 0, type);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });
    Board.MoveIn(position, cityId);
    RevealAround(player, position, VisionRadiusAt(position, type));
  }

  /// <summary>
  /// Makes room for somebody who appears on the tile of a troop: it is pushed out of the way, without spending its turn
  /// or turning around. With nowhere to go, it is gone.
  /// </summary>
  private void PushAside(Vector2I position, PlayerState newcomer) {
    if (!Troops[position].IsValid()) return;
    if (this.FindRoomNextTo(position, newcomer.Id) is not { } room) {
      Board.Remove(position);
      return;
    }
    var before = Troops[position];
    Board.Face(position, this.FacingAt(position));
    Board.Push(position, room);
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
      Board.ClearTroopStatus(position, TroopStatusFlags.Bubbled);
    else if (isSoaked && player.Tribe.LivesInWater() && player.TechTree.Unlocks(TechIds.ROADS) &&
             Troops[Troops[position].Type].Skills.HasSkill(Skill.Amphibious))
      Board.AddTroopStatus(position, TroopStatusFlags.Bubbled);
  }

  private void Embark(Vector2I position) {
    var troop = Troops[position];
    Board.ModifyTroopNote(position, (ref TroopNote note) => note.Carried = troop.Type);
    ChangeForm(position, Troops[troop.Type].BoardsAs ?? TroopType.Raft);
  }

  private void Disembark(PlayerState player, Vector2I position) {
    var ship = Troops[position];
    // Matches from before passengers were written down only know the ship.
    var passenger = GetTroopNote(position).Carried ?? ship.Type switch {
      TroopType.Juggernaut => TroopType.Giant,
      TroopType.Dinghy => TroopType.Cloak,
      TroopType.Pirate => TroopType.Dagger,
      _ => player.TechTree.Unlocks(TechIds.SMITHERY) ? TroopType.Swordsman : TroopType.Warrior,
    };
    Board.ModifyTroopNote(position, (ref TroopNote note) => note.Carried = null);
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

  private void SpendTurn(Vector2I position) => Troops.ModifyTroop(position, (ref TroopData data) => {
    if (!data.IsValid()) return;
    data.Moved = true;
    data.Attacked = true;
  });

  /// <summary>Gives a young unit another turn of age; when it is time it turns into its next form, wounds included.</summary>
  private void GrowUp(uint index) {
    var troop = Troops[index];
    if (Troops[troop.Type].GrowsInto is not { } grown) return;
    var (position, age) = (Grid.IndexToGridPosition(index), Board.GetTroopNote(index).Growth + 1);
    var isGrown = age >= Troops[troop.Type].GrowthTurns;
    Board.ModifyTroopNote(index, (ref TroopNote note) => note.Growth = isGrown ? 0 : age);
    if (!isGrown) return;

    var wounds = this.MaxHpAt(position) - Math.Min(troop.Hp, this.MaxHpAt(position));
    Troops.ModifyTroop(index, (ref TroopData data) => data.Type = grown);
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(index, (ref TroopData data) => data.Hp = maxHp > wounds ? maxHp - wounds : 1);
    if (this[(int)troop.Player] is { } owner) RevealAround(owner, position, VisionRadiusAt(position, grown));
  }

  // Health ---------------------------------------------------------------------------------------------------------------

  /// <summary>Gives a troop a night's rest: it shakes off poison, or gets some health back.</summary>
  private void Rest(Vector2I position) => Heal(position, TileActions.RecoveryAt(this, position));

  private void Heal(Vector2I position, uint amount) {
    if (GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)) {
      Board.ClearTroopStatus(position, TroopStatusFlags.Poisoned);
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

  /// <summary>Units that did nothing all turn get some health back; healers without a task look after their neighbors.</summary>
  private void RestIdleTroops(PlayerState player) {
    var idle = Troops.Troops()
      .Where(e => e.Troop.Player == (uint)player.Id)
      .Select(e => Grid.IndexToGridPosition(e.Index))
      .Where(position => this.IsFresh(position))
      .ToList();
    foreach (var position in idle) Rest(position);
    foreach (var position in idle) {
      if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Heal)) HealAround(position);
    }
  }

  /// <summary>Whoever ends the turn on the mycelium of a friend, or next to it, feels better.</summary>
  private void SootheByMycelium(PlayerState player) {
    foreach (var (index, _) in Troops.Troops().Where(e => e.Troop.Player == (uint)player.Id).ToList()) {
      var position = Grid.IndexToGridPosition(index);
      if (this.NeighborsOf(position).Append(position).Any(at => Construction.IsMycelium(Grid[at]) &&
                                                               Grid[at].Owner != 0 &&
                                                               this.AreFriends(player.Id, Grid[at].Owner)))
        Heal(position, Construction.MYCELIUM_HEALTH);
    }
  }

  private void ThawTroops(int playerId) {
    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.Player == (uint)playerId) Board.ClearTroopStatus(Grid.IndexToGridPosition(index), TroopStatusFlags.Frozen);
    }
  }

  private void Promote(Vector2I position) {
    Troops.ModifyTroop(position, (ref TroopData data) => data.Veteran = true);
    var maxHp = this.MaxHpAt(position);
    Troops.ModifyTroop(position, (ref TroopData data) => data.Hp = maxHp);
    if (this[(int)Troops[position].Player] is not { } owner) return;
    var name = (owner.Veterans++ % VeteranNames.COUNT) + 1;
    Board.ModifyTroopNote(position, (ref TroopNote note) => note.Name = name);
  }
}
