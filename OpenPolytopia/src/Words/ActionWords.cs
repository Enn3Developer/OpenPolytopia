namespace OpenPolytopia;

using System;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What there is to say about what somebody can do, and about what they can't.</summary>
internal static class ActionWords {
  /// <summary>Why a card can't be played, in as few words as fit on it.</summary>
  public const string NOT_YOUR_TURN = "Not your turn", NEXT_TURN = "Next turn", CITY_TAKEN = "City tile has a unit", NO_WATER = "Needs water next to the city";

  /// <summary>The same for everything that depends on what the rules say; null if nothing is missing.</summary>
  /// <param name="result">What they say.</param>
  /// <param name="cost">What the card costs.</param>
  /// <param name="tech">Which technology it takes.</param>
  public static string? Missing(GameActionResult result, uint cost, string? tech) => result switch {
    GameActionResult.Ok => null,
    GameActionResult.NotEnoughStars => $"Need {Phrases.Count(cost, "coin")}",
    GameActionResult.TechLocked when tech != null => $"Requires {TechWords.NameOf(tech)}",
    GameActionResult.BuildingAlreadyInCity => "This city already has one",
    GameActionResult.CityFull => "No room for more units",
    _ => WhyNot(result),
  };

  public static string NameOf(TileActionKind action) => action switch {
    TileActionKind.HarvestStarfish => "Collect Starfish",
    TileActionKind.Swarm => "Boost Others",
    TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
      UnitWords.NameOf(TileActions.UpgradeOf(action)),
    _ => Phrases.Spaced(action.ToString()),
  };

  /// <summary>The same, for a tile where there may be something else than usual.</summary>
  public static string NameFor(IMatch match, Vector2I position, TileActionKind action) =>
    action == TileActionKind.ExamineRuin && Construction.IsParcel(match, position) ? "Open Parcel" : NameOf(action);

  /// <summary>What an action does, with the numbers of the tile it is for.</summary>
  public static string HintFor(IMatch match, Vector2I position, TileActionKind action) {
    switch (action) {
      case TileActionKind.Disband: return "";
      case TileActionKind.GrowForest: return "";
      case TileActionKind.BurnForest: return "Leaves a crop field behind";
      case TileActionKind.ClearForest: return "";
      case TileActionKind.DestroyBuilding: return match.Grid[position].Ruin ? "Plus what's in the ruin" : "The people it brought leave with it";
      case TileActionKind.Decompose: return "Gone when your turn ends; you get every coin back";
      case TileActionKind.Fertilize: return "Plants crops here";
      case TileActionKind.Flood: return "";
      case TileActionKind.Drain: return "";
      case TileActionKind.Disembark: return "";
      case TileActionKind.BreakIce: return "Breaks the ice all around the unit";
      case TileActionKind.Explode: return "Hurts and poisons enemies next to it. The unit dies";
      case TileActionKind.Recover:
        return match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)
          ? "Cures poison"
          : $"+{Math.Min(TileActions.RecoveryAt(match, position), match.MaxHpAt(position) - match.Troops[position].Hp)} health";
      case TileActionKind.Promote: return "Back to full health, plus 5 more";
      case TileActionKind.HealOthers: return "Units next to it heal 4";
      case TileActionKind.Swarm: return "Units next to it get +1 movement";
      case TileActionKind.ExamineRuin: return "";
      case TileActionKind.HarvestStarfish: return "";
      case TileActionKind.EnchantAnimal: return "Turns into a Polytaur";
      case TileActionKind.FreezeArea: return "Water, land, and enemies next to it";
      case TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber: {
        var ship = match.Troops[TileActions.UpgradeOf(action)];
        return UnitWords.NumbersOf(ship);
      }
      default: return "";
    }
  }

  /// <summary>What was in a ruin.</summary>
  public static string RewardOf(RuinReward reward) => reward switch {
    RuinReward.Stars => $"+{TileActions.RUIN_STARS} coins",
    RuinReward.Tech => "a forgotten technology",
    RuinReward.Population => "people looking for a home: +3 in your capital",
    RuinReward.Explorer => "an explorer who clears the fog",
    RuinReward.Veteran => "a veteran who joins you",
    RuinReward.LostCity => "a sunken city",
    _ => "nothing",
  };

  /// <summary>Why something doesn't work.</summary>
  public static string WhyNot(GameActionResult result) => result switch {
    GameActionResult.Ok => "Action succeeded.",
    GameActionResult.GameNotFound => "Match not found.",
    GameActionResult.NotInGame => "You aren't in this match.",
    GameActionResult.GameOver => "This match is already over.",
    GameActionResult.NotYourTurn => "Wait for your turn.",
    GameActionResult.PlayerEliminated => "Your tribe is already out.",
    GameActionResult.InvalidPosition => "That tile is off the board.",
    GameActionResult.NoTroop => "No unit stands on that tile.",
    GameActionResult.NotTroopOwner => "Another player owns that unit.",
    GameActionResult.TroopAlreadyMoved => "This unit already moved.",
    GameActionResult.TroopAlreadyAttacked => "This unit has already attacked.",
    GameActionResult.TroopAlreadyActed => "This unit has already acted this turn.",
    GameActionResult.Unreachable => "This unit can't reach that tile.",
    GameActionResult.CannotAttack => "This unit can't attack.",
    GameActionResult.NoTarget => "Nobody to attack on that tile.",
    GameActionResult.OutOfRange => "Too far away to hit.",
    GameActionResult.NotEnemy => "You can only attack enemy units.",
    GameActionResult.NotEnoughStars => "Not enough coins.",
    GameActionResult.TechNotFound => "Technology not found.",
    GameActionResult.TechAlreadyResearched => "You already learned this technology.",
    GameActionResult.TechLocked => "Learn the technology before it first.",
    GameActionResult.InvalidBuilding => "Not a valid building.",
    GameActionResult.WrongTile => "That doesn't work on this tile.",
    GameActionResult.TileNotOwned => "You don't own that tile.",
    GameActionResult.TileNotInCity => "That tile isn't part of your city.",
    GameActionResult.TileOccupied => "Something is already on that tile.",
    GameActionResult.MissingResource => "This tile doesn't have the right resource.",
    GameActionResult.BuildingAlreadyInCity => "Your city already has one of those.",
    GameActionResult.NotACity => "That tile isn't a city.",
    GameActionResult.CityNotOwned => "You don't own that city.",
    GameActionResult.CityFull => "No room for more units in this city.",
    GameActionResult.TroopNotTrainable => "You can't train this unit.",
    GameActionResult.InvalidTroopType => "Not a valid unit.",
    GameActionResult.NotACaptureTarget => "There is nothing to capture here.",
    GameActionResult.InvalidParameters => "Invalid action parameters.",
    GameActionResult.DiplomacyBlocked => "You can't do that to them right now.",
    GameActionResult.HiddenEnemy => "Something is hiding there!",
    GameActionResult.NothingToDo => "That won't do anything for you.",
    GameActionResult.NotEnoughKills => "Earn more victories with this unit first.",
    GameActionResult.SpectatorsNotAllowed => "This match is closed to spectators.",
    _ => $"Action failed ({result}).",
  };
}
