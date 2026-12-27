namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Something that a unit does right where it stands.</summary>
/// <param name="Suits">Whether it makes sense for this unit and this place, and if not, why.</param>
internal sealed record UnitAction(Func<UnitAction.Case, GameActionResult> Suits) {
  /// <summary>What the unit has to be good at. For anybody else there is no such thing.</summary>
  private Skill? Needs { get; init; }
  /// <summary>What one has to know for it.</summary>
  private string? Tech { get; init; }
  /// <summary>Whether a tribe does this at all.</summary>
  private Func<TribeType, bool> IsFor { get; init; } = _ => true;
  /// <summary>Whether a segment can do it on its own, without its head.</summary>
  private bool NeedsNoHead { get; init; }
  /// <summary>What a raft becomes with it.</summary>
  public TroopType? Ship { get; private init; }
  /// <summary>Whether the unit still has it in it. Most things take a whole turn.</summary>
  private Func<Case, bool> HasTime { get; init; } = it => it.Match.IsFresh(it.At);

  private static readonly Dictionary<TileActionKind, UnitAction> _all = new() {
    [TileActionKind.Disband] = new(_ => GameActionResult.Ok) { Tech = TechIds.FREE_SPIRIT },
    [TileActionKind.Recover] = new(it => IfUseful(TileActions.NeedsRest(it.Match, it.At))),
    [TileActionKind.Promote] = new(CanBePromoted) { HasTime = _ => true },
    [TileActionKind.UpgradeScout] = UpgradeTo(TroopType.Scout),
    [TileActionKind.UpgradeRammer] = UpgradeTo(TroopType.Rammer),
    [TileActionKind.UpgradeBomber] = UpgradeTo(TroopType.Bomber),
    [TileActionKind.ExamineRuin] = new(it => it.Tile.Ruin ? GameActionResult.Ok : GameActionResult.WrongTile),
    [TileActionKind.HarvestStarfish] = new(CanPickUpStarfish),
    [TileActionKind.Disembark] = new(CanDisembark),
    // There is always strength left for this, also after a blow.
    [TileActionKind.Explode] = new(it => it.Has(Skill.Explode) ? GameActionResult.Ok : GameActionResult.CannotAttack) {
      NeedsNoHead = true, HasTime = it => (!it.Unit.Attacked || it.Match.GetTroopNote(it.At).StruckOnce) && !it.IsFrozen
    },
    [TileActionKind.HealOthers] = new(it => IfUseful(it.Comrades.Any(at => TileActions.NeedsRest(it.Match, at)))) { Needs = Skill.Heal },
    [TileActionKind.Swarm] = new(it => IfUseful(it.Comrades.Any(at => !it.Match.GetTroopStatus(at).HasFlag(TroopStatusFlags.Boosted)))) {
      Needs = Skill.Boost
    },
    [TileActionKind.FreezeArea] = new(_ => GameActionResult.Ok) { Needs = Skill.FreezeArea },
    // Whoever is quick enough to attack after a move has time for this as well.
    [TileActionKind.BreakIce] = new(CanBreakIce) {
      HasTime = it => it.Match.IsFresh(it.At) || (!it.Unit.Attacked && !it.IsFrozen && it.Has(Skill.Dash))
    },
    // Aquarion let water in and never out, and with everybody else it's the other way around.
    [TileActionKind.Flood] = new(it => Combat.CanFlood(it.Match, it.At) ? GameActionResult.Ok : GameActionResult.WrongTile) {
      Tech = TechIds.ROADS, IsFor = tribe => tribe.LivesInWater()
    },
    [TileActionKind.Drain] = new(CanDrain),
  };

  /// <summary>Null for everything that is done to the land.</summary>
  public static UnitAction? Of(TileActionKind kind) => _all.GetValueOrDefault(kind);

  /// <summary>Whether a player can have the unit on a tile do it, and if not, why.</summary>
  public GameActionResult Check(IMatch match, int player, Vector2I at) {
    if (!IsFor(match.TribeOf(player)) || (Tech is { } tech && !match.Unlocks(player, tech))) return GameActionResult.TechLocked;
    var it = new Case(match, player, at, match.Troops[at]);
    if (!it.Unit.IsValid()) return GameActionResult.NoTroop;
    if (it.Unit.Player != (uint)player) return GameActionResult.NotTroopOwner;
    if (it.Unit.Type == TroopType.Segment && !NeedsNoHead) return GameActionResult.InvalidTroopType;
    if (Needs is { } skill && !it.Has(skill)) return GameActionResult.InvalidParameters;
    var suits = Suits(it);
    return suits != GameActionResult.Ok ? suits : HasTime(it) ? GameActionResult.Ok : GameActionResult.TroopAlreadyActed;
  }

  /// <summary>A unit that is asked to do something.</summary>
  public readonly record struct Case(IMatch Match, int Player, Vector2I At, TroopData Unit) {
    public Tile Tile => Match.Grid[At];
    public bool IsFrozen => Match.GetTroopStatus(At).HasFlag(TroopStatusFlags.Frozen);
    public bool Has(Skill skill) => Match.Troops[Unit.Type].Skills.HasSkill(skill);

    /// <summary>Whoever is on its side and stands next to it.</summary>
    public IEnumerable<Vector2I> Comrades {
      get {
        var (match, at) = (Match, At);
        return match.NeighborsOf(at).Where(near => TileActions.IsComrade(match, at, near));
      }
    }
  }

  private static GameActionResult IfUseful(bool isUseful) => isUseful ? GameActionResult.Ok : GameActionResult.NothingToDo;

  private static GameActionResult CanBePromoted(Case it) {
    if (it.Unit.Veteran || it.Match.Troops[it.Unit.Type].Skills.NeverPromotes()) return GameActionResult.NothingToDo;
    return it.Match.GetTroopNote(it.At).Kills >= TileActions.KILLS_TO_PROMOTE ? GameActionResult.Ok : GameActionResult.NotEnoughKills;
  }

  /// <summary>However somebody has got to a starfish, aboard, on the ice or by air, they can pick it up.</summary>
  private static GameActionResult CanPickUpStarfish(Case it) {
    if (!TroopMovement.IsWater(it.Tile) || it.Tile.Modifier != (int)WaterTileModifier.Star) return GameActionResult.WrongTile;
    return it.Match.Unlocks(it.Player, TechIds.NAVIGATION) ? GameActionResult.Ok : GameActionResult.TechLocked;
  }

  private static GameActionResult CanDisembark(Case it) {
    if (!it.Has(Skill.Carry)) return GameActionResult.InvalidTroopType;
    return (TroopMovement.IsGround(it.Tile) || TroopMovement.IsBridge(it.Tile)) &&
           it.Match.CanStand(it.Player, it.Match.GetTroopNote(it.At).Carried ?? TroopType.Warrior, it.At)
      ? GameActionResult.Ok
      : GameActionResult.WrongTile;
  }

  /// <summary>Whoever carries the cold along doesn't break it. What is below the unit is no reason to begin.</summary>
  private static GameActionResult CanBreakIce(Case it) => it.Match.TribeOf(it.Player).BringsFrost() || it.Has(Skill.AutoFreeze)
    ? GameActionResult.InvalidParameters
    : IfUseful(TileActions.IceAround(it.Match, it.At).Any(ice => ice != it.At));

  private static GameActionResult CanDrain(Case it) {
    if (it.Match.TribeOf(it.Player).LivesInWater()) return GameActionResult.InvalidParameters;
    if (it.Match.GetOverlay(it.At) != TileOverlay.Flooded || Construction.IsPort(it.Tile)) return GameActionResult.WrongTile;
    // Ships can do it as well: the crew gets off. Whatever only swims would be left high and dry.
    if (it.Has(Skill.Carry)) return CanDisembark(it);
    return it.Has(Skill.Water) ? GameActionResult.InvalidTroopType : GameActionResult.Ok;
  }

  /// <summary>What a raft can be made into, at home and by whoever knows how that ship is built.</summary>
  private static UnitAction UpgradeTo(TroopType ship) => new(it => {
    if (it.Unit.Type != TroopType.Raft) return GameActionResult.InvalidTroopType;
    if (it.Match.Troops[ship].RequiredTech is { } tech && !it.Match.Unlocks(it.Player, tech)) return GameActionResult.TechLocked;
    return it.Tile.Owner == it.Player ? GameActionResult.Ok : GameActionResult.TileNotOwned;
  }) { Ship = ship, HasTime = _ => true };
}
