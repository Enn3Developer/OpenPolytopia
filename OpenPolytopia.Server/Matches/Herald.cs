namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// What a player gets to hear about something that has happened, or null when they don't. Player 0 is whoever writes everything down.
/// </summary>
public delegate IPacket? Teller(int viewer, GameUpdate update);

/// <summary>What has come of an order.</summary>
/// <param name="Result">Whether the rules have allowed it.</param>
/// <param name="Tell">Who hears what about it; nothing when they haven't, or when the match is over because of it.</param>
/// <param name="EndsTurn">Whether it's somebody else's turn now.</param>
public readonly record struct Outcome(GameActionResult Result, Teller? Tell = null, bool EndsTurn = false);

/// <summary>
/// Carries out what a player wants, and knows who may hear about it. People and bots have the same one, because the fog is the same for all
/// of them. Whoever invents a new kind of order has to think about who may know, and only has to do it here.
/// </summary>
internal static class Herald {
  public static Outcome Move(GameSession match, int player, Vector2I from, Vector2I to) {
    var unaware = match.UnawareOf(from);
    return Announce(match.Game.MoveTroop(player, from, to), (viewer, update) =>
      IsSeenBy(match, viewer, player, from, to) && !(unaware.Contains(viewer) && match.Game.IsTroopHiddenFrom(viewer, to))
        ? new TroopMovedPacket { GameId = match.Id, PlayerId = (uint)player, From = from, To = to, Update = update }
        : null);
  }

  public static Outcome Attack(GameSession match, int player, Vector2I from, Vector2I target) {
    var fight = match.Game.Attack(player, from, target);
    return Announce(fight.Result, (viewer, update) => IsSeenBy(match, viewer, player, from, target)
      ? new CombatPacket {
        GameId = match.Id, PlayerId = (uint)player, From = from, Target = target, AttackerHp = fight.AttackerHp,
        DefenderHp = fight.DefenderHp, AttackerKilled = fight.AttackerKilled, DefenderKilled = fight.DefenderKilled,
        AttackerPosition = fight.AttackerPosition, Roll = fight.Roll, Update = update
      }
      : null);
  }

  public static Outcome Train(GameSession match, int player, Vector2I city, TroopType type) =>
    Announce(match.Game.TrainTroop(player, city, type), (viewer, update) =>
      IsSeenBy(match, viewer, player, city) && (viewer == 0 || !match.Game.IsTroopHiddenFrom(viewer, city))
        ? new TroopTrainedPacket { GameId = match.Id, PlayerId = (uint)player, Position = city, TroopType = (uint)type, Update = update }
        : null);

  /// <summary>Opponents have to find out on their own what somebody has learned.</summary>
  public static Outcome Learn(GameSession match, int player, string tech) =>
    Announce(match.Game.ResearchTech(player, tech), (viewer, update) => viewer == 0 || match.KnowsLessonsOf(viewer, player)
      ? new TechResearchedPacket { GameId = match.Id, PlayerId = (uint)player, TechId = tech, Update = update }
      : null);

  public static Outcome Build(GameSession match, int player, Vector2I position, BuildingType building) =>
    Announce(match.Game.Build(player, position, building).Result, (viewer, update) => IsSeenBy(match, viewer, player, position)
      ? new BuildingBuiltPacket {
        GameId = match.Id, PlayerId = (uint)player, Position = position, Building = (uint)building,
        Update = update
      }
      : null);

  /// <summary>Whoever has lost the city always hears about it.</summary>
  public static Outcome Capture(GameSession match, int player, Vector2I position) {
    var capture = match.Game.Capture(player, position);
    return Announce(capture.Result, (viewer, update) => viewer == capture.PreviousOwner || IsSeenBy(match, viewer, player, position)
      ? new CityCapturedPacket {
        GameId = match.Id, PlayerId = (uint)player, Position = position, PreviousOwner = (uint)capture.PreviousOwner,
        EliminatedPlayer = (uint)capture.EliminatedPlayer, Update = update
      }
      : null);
  }

  public static Outcome ChooseGift(GameSession match, int player, Vector2I city, uint choice) =>
    Announce(match.Game.ChooseCityReward(player, city, choice, out var level), (viewer, update) => IsSeenBy(match, viewer, player, city)
      ? new CityRewardChosenPacket {
        GameId = match.Id, PlayerId = (uint)player, Position = city, Level = (uint)level, Choice = choice, Update = update
      }
      : null);

  /// <summary>What somebody unseen does to the land can be seen, but not that it was them.</summary>
  public static Outcome Act(GameSession match, int player, Vector2I position, TileActionKind action) {
    var unaware = match.UnawareOf(position);
    return Announce(match.Game.PerformTileAction(player, position, action, out var detail), (viewer, update) =>
      IsSeenBy(match, viewer, player, position) && !unaware.Contains(viewer)
        ? new TileActionAppliedPacket {
          GameId = match.Id, PlayerId = (uint)player, Position = position, Action = (uint)action, Detail = detail, Update = update
        }
        : null);
  }

  /// <summary>Everybody hears about treaties, and about broken ones.</summary>
  public static Outcome Negotiate(GameSession match, int player, int target, DiplomacyAction action) {
    var result = match.Game.PerformDiplomacyAction(player, target, action);
    if (result != GameActionResult.Ok) return new Outcome(result);
    var state = (byte)match.Game.Diplomacy.StateOf(player, target);
    return Announce(result, (_, update) => new DiplomacyActionSuccessPacket {
      GameId = match.Id, PlayerId = (uint)player, TargetPlayerId = (uint)target, Action = (byte)action, NewState = state, Update = update
    });
  }

  public static Outcome EndTurn(GameSession match, int player) {
    var result = match.Game.EndTurn(player).Result;
    return result == GameActionResult.Ok ? NextTurn(match) : new Outcome(result);
  }

  /// <summary>Whose turn it is now, however the last one has ended.</summary>
  public static Outcome NextTurn(GameSession match) {
    if (match.Game.Over) return new Outcome(GameActionResult.Ok, EndsTurn: true);
    var (turn, next) = (match.Game.Turn, (uint)match.Game.CurrentPlayer);
    return new Outcome(GameActionResult.Ok, (_, update) => new TurnStartedPacket {
      GameId = match.Id, Turn = turn, PlayerId = next, Update = update
    }, EndsTurn: true);
  }

  /// <summary>Somebody is out of the match, or has given up.</summary>
  public static Teller Farewell(GameSession match, int player) => (_, update) => new PlayerEliminatedPacket {
    GameId = match.Id, PlayerId = (uint)player, Update = update
  };

  private static Outcome Announce(GameActionResult result, Teller tell) => result == GameActionResult.Ok ? new(result, tell) : new(result);

  /// <summary>
  /// Whether somebody gets to know about something that a player has done on one of these tiles: they have to have seen the land.
  /// </summary>
  private static bool IsSeenBy(GameSession match, int viewer, int player, params ReadOnlySpan<Vector2I> positions) {
    if (viewer == 0 || viewer == player) return true;
    foreach (var position in positions) {
      if (match.HasExplored(viewer, position)) return true;
    }
    return false;
  }
}
