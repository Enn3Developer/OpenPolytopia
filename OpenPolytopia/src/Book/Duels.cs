namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// An empty field where two units fight one against one, as many times as needed, by the rules of the match. This is how
/// the rulebook knows who is good against whom.
/// </summary>
internal sealed class Duels {
  private const uint SIZE = 4;
  /// <summary>After this many blows it's a draw: they will be friends.</summary>
  private const int PATIENCE = 24;

  /// <summary>As far from each other as anybody can shoot: from there everybody attacks from as far as they can.</summary>
  private static readonly Vector2I _here = Vector2I.Zero, _there = new(3, 3);

  private static readonly TroopType[] _army = [
    TroopType.Warrior, TroopType.Archer, TroopType.Defender, TroopType.Rider, TroopType.Swordsman, TroopType.Catapult, TroopType.Knight, TroopType.MindBender, TroopType.Giant,
  ];
  private static readonly TroopType[] _fleet = [TroopType.Raft, TroopType.Scout, TroopType.Rammer, TroopType.Bomber, TroopType.Juggernaut];

  private readonly ClientGameState _field = new();

  public Duels() {
    var ground = new ulong[SIZE * SIZE];
    Array.Fill(ground, new Tile(TileKind.Field).Raw);
    _field.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, WorldSize = SIZE, Turn = 1, Tiles = ground, Troops = new uint[SIZE * SIZE], FogEnabled = false,
      Players = [new GamePlayerData { PlayerId = 1, Alive = true }, new GamePlayerData { PlayerId = 2, Alive = true }],
    }, 0);
  }

  /// <summary>Who a unit should look for, the best prey first, and who it should keep away from, the cheapest first.</summary>
  public (List<TroopType> Good, List<TroopType> Bad) Of(TroopType type) {
    var others = (_field.Troops[type].Skills.HasSkill(Skill.Water) ? _fleet : _army).Where(other => other != type).ToList();
    var converts = _field.Troops[type].Skills.HasSkill(Skill.Convert);
    return ([.. others.Where(other => converts || Beats(type, other)).OrderByDescending(WorthOf)], [.. others.Where(other => Beats(other, type)).OrderBy(WorthOf)]);
  }

  /// <summary>What a blow does and what comes back, when both are healthy and in the open.</summary>
  public (uint Damage, uint Retaliation) Blow(TroopType attacker, TroopType defender) {
    Face(attacker, defender);
    return _field.ImagineDuel(_here, _there) is { } blow ? (blow.ExpectedDamage, blow.RetaliationDamage) : (0, 0);
  }

  private float WorthOf(TroopType type) => _field.Troops[type] is var troop && troop.Super ? 100f : Math.Max(troop.Cost, troop.UpgradeCost);

  /// <summary>Whether a unit wins no matter who begins, or needs one blow where the other one needs more.</summary>
  private bool Beats(TroopType type, TroopType other) =>
    (Fight(type, other) && !Fight(other, type)) || (KillsAtOnce(type, other) && !KillsAtOnce(other, type));

  private bool KillsAtOnce(TroopType type, TroopType other) {
    Face(type, other);
    return Strike(_here, _there) && !IsStanding(_there);
  }

  /// <summary>Whether whoever strikes first wins.</summary>
  private bool Fight(TroopType first, TroopType second) {
    Face(first, second);
    for (var blow = 0; blow < PATIENCE; blow++) {
      var (from, to) = blow % 2 == 0 ? (_here, _there) : (_there, _here);
      Strike(from, to);
      if (!IsStanding(to)) return to == _there;
      if (!IsStanding(from)) return from == _there;
    }
    return false;
  }

  private bool IsStanding(Vector2I at) => _field.Troops[at].Hp > 0;

  private void Face(TroopType one, TroopType other) {
    foreach (var (at, player, type) in ((Vector2I, uint, TroopType)[])[(_here, 1, one), (_there, 2, other)])
      _field.Troops.ModifyTroop(at, (ref TroopData troop) => troop = new TroopData { Player = player, Type = type, Hp = _field.Troops[type].MaxHp });
  }

  /// <summary>One turn of a unit. Returns whether it has done anything.</summary>
  private bool Strike(Vector2I from, Vector2I to) {
    var strikes = _field.Troops[_field.Troops[from].Type].Skills.HasSkill(Skill.DoubleAttack) ? 2 : 1;
    for (var i = 0; i < strikes && IsStanding(to) && IsStanding(from); i++) {
      if (_field.ImagineDuel(from, to) is not { } blow || (blow.ExpectedDamage == 0 && blow.RetaliationDamage == 0)) return false;
      Hurt(to, blow.ExpectedDamage);
      Hurt(from, blow.RetaliationDamage);
    }
    return true;
  }

  private void Hurt(Vector2I at, uint damage) => _field.Troops.ModifyTroop(at, (ref TroopData troop) => troop.Hp -= Math.Min(troop.Hp, damage));
}
