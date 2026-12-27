namespace OpenPolytopia;

using System;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What there is to say about what somebody can do, and about what they can't.</summary>
internal static class ActionWords {
  /// <summary>Why a card can't be played, in as few words as fit on it.</summary>
  public const string NOT_YOUR_TURN = "Not your turn", NEXT_TURN = "Next turn", CITY_TAKEN = "City tile occupied", NO_WATER = "Needs water next to the city";

  /// <summary>The same for everything that depends on what the rules say; null if nothing is missing.</summary>
  /// <param name="result">What they say.</param>
  /// <param name="cost">What the card costs.</param>
  /// <param name="tech">Which technology it takes.</param>
  public static string? Missing(GameActionResult result, uint cost, string? tech) => result switch {
    GameActionResult.Ok => null,
    GameActionResult.NotEnoughStars => $"Need {Phrases.Count(cost, "coin")}",
    GameActionResult.TechLocked when tech != null => $"Requires {TechWords.NameOf(tech)}",
    GameActionResult.BuildingAlreadyInCity => "Already built in city",
    GameActionResult.CityFull => "City is full",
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
      case TileActionKind.BurnForest: return "Leaves a field with crops";
      case TileActionKind.ClearForest: return "";
      case TileActionKind.DestroyBuilding: return match.Grid[position].Ruin ? "With whatever is inside" : "The people it brought leave with it";
      case TileActionKind.Decompose: return "Gone at the end of the turn, and its price comes back";
      case TileActionKind.Fertilize: return "Crops for this field";
      case TileActionKind.Flood: return "";
      case TileActionKind.Drain: return "";
      case TileActionKind.Disembark: return "";
      case TileActionKind.BreakIce: return "All of it, around the unit";
      case TileActionKind.Explode: return "Hurts and poisons every enemy next to it";
      case TileActionKind.Recover:
        return match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)
          ? "No more poison"
          : $"+{Math.Min(TileActions.RecoveryAt(match, position), match.MaxHpAt(position) - match.Troops[position].Hp)} health";
      case TileActionKind.Promote: return "All the health back, and 5 more";
      case TileActionKind.HealOthers: return "+4 health for the units next to it";
      case TileActionKind.Swarm: return "+1 movement for the units next to it";
      case TileActionKind.ExamineRuin: return "";
      case TileActionKind.HarvestStarfish: return "";
      case TileActionKind.EnchantAnimal: return "A Polytaur takes its place";
      case TileActionKind.FreezeArea: return "Water, land and enemies next to it";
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
    RuinReward.Population => "people looking for a home: +3 population",
    RuinReward.Explorer => "an explorer who knows the way",
    RuinReward.Veteran => "a veteran who joins you",
    RuinReward.LostCity => "a sunken city",
    _ => "nothing",
  };

  /// <summary>Why something doesn't work.</summary>
  public static string WhyNot(GameActionResult result) => result switch {
    GameActionResult.Ok => "Action succeeded.",
    GameActionResult.GameNotFound => "Game not found.",
    GameActionResult.NotInGame => "You are not in this game.",
    GameActionResult.GameOver => "This game is already over.",
    GameActionResult.NotYourTurn => "It is not your turn.",
    GameActionResult.PlayerEliminated => "You have been eliminated.",
    GameActionResult.InvalidPosition => "That tile is outside the map.",
    GameActionResult.NoTroop => "There is no unit on that tile.",
    GameActionResult.NotTroopOwner => "That unit belongs to another player.",
    GameActionResult.TroopAlreadyMoved => "That unit has already moved.",
    GameActionResult.TroopAlreadyAttacked => "That unit has already attacked.",
    GameActionResult.TroopAlreadyActed => "That unit has already acted this turn.",
    GameActionResult.Unreachable => "That unit cannot reach that tile.",
    GameActionResult.CannotAttack => "That unit cannot attack.",
    GameActionResult.NoTarget => "There is no target unit there.",
    GameActionResult.OutOfRange => "Target is out of range.",
    GameActionResult.NotEnemy => "You can only attack enemy units.",
    GameActionResult.NotEnoughStars => "Not enough coins.",
    GameActionResult.TechNotFound => "Technology not found.",
    GameActionResult.TechAlreadyResearched => "Technology is already researched.",
    GameActionResult.TechLocked => "Research the required technology first.",
    GameActionResult.InvalidBuilding => "Invalid building type.",
    GameActionResult.WrongTile => "That cannot be done on this tile.",
    GameActionResult.TileNotOwned => "You do not own this tile.",
    GameActionResult.TileNotInCity => "This tile does not belong to your city.",
    GameActionResult.TileOccupied => "That tile is already occupied.",
    GameActionResult.MissingResource => "This tile does not have the required resource.",
    GameActionResult.BuildingAlreadyInCity => "This city already has that building.",
    GameActionResult.NotACity => "That tile is not a city.",
    GameActionResult.CityNotOwned => "You do not own that city.",
    GameActionResult.CityFull => "This city cannot support more units.",
    GameActionResult.TroopNotTrainable => "That unit cannot be trained.",
    GameActionResult.InvalidTroopType => "Invalid unit type.",
    GameActionResult.NotACaptureTarget => "There is nothing to capture here.",
    GameActionResult.InvalidParameters => "Invalid action parameters.",
    GameActionResult.DiplomacyBlocked => "You cannot do that to them now.",
    GameActionResult.HiddenEnemy => "Something is hiding there!",
    GameActionResult.NothingToDo => "There is nothing to gain from it.",
    GameActionResult.NotEnoughKills => "That unit needs more victories first.",
    GameActionResult.SpectatorsNotAllowed => "They would rather play without spectators.",
    _ => $"Action failed ({result}).",
  };
}
