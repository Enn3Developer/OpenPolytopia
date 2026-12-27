namespace OpenPolytopia.Common.Gameplay;

using System;
using Godot;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What can happen in a match. The numbers are in every recording: new ones go at the end.</summary>
public enum ReplayEvent : byte {
  /// <summary>The whole board at once: the beginning, or a match that somebody started to write down later.</summary>
  Board, Turn, Move, Fight, Train, Research, Build, Capture, Reward, Action, Diplomacy, Elimination, End
}

/// <summary>One thing that happened in a match, with everything that changed because of it.</summary>
public sealed record ReplayFrame {
  private const uint ATTACKER_KILLED = 1;
  private const uint DEFENDER_KILLED = 2;
  private const uint ADVANCED = 4;

  public required ReplayEvent Event { get; init; }
  /// <summary>Who did it; for a new turn, whose turn it is.</summary>
  public uint Player { get; init; }
  public Vector2I From { get; init; }
  public Vector2I To { get; init; }
  /// <summary>What each event has to say besides where it happened, see <see cref="Of"/>.</summary>
  public uint[] Numbers { get; init; } = [];
  public string Tech { get; init; } = "";
  public GameUpdate Update { get; init; } = new();

  /// <summary>The turn it happened in; known only when it is read back.</summary>
  public uint Turn { get; init; }
  /// <summary>Whose turn it was; known only when it is read back.</summary>
  public uint CurrentPlayer { get; init; }

  /// <summary>In a fight: whether whoever was attacked has fallen, and whether the others have gone there.</summary>
  public bool HasKilled => Event == ReplayEvent.Fight && (Number(2) & DEFENDER_KILLED) != 0;
  /// <inheritdoc cref="HasKilled"/>
  public bool HasMovedIn => Event == ReplayEvent.Fight && (Number(2) & ADVANCED) != 0;

  private uint Number(int at) => at < Numbers.Length ? Numbers[at] : 0;

  /// <summary>Whether <see cref="From"/> is a tile of the board for this event, and whether <see cref="To"/> is.</summary>
  internal static (bool From, bool To) PlacesOf(ReplayEvent kind) => kind switch {
    ReplayEvent.Move or ReplayEvent.Fight => (true, true),
    ReplayEvent.Train or ReplayEvent.Build or ReplayEvent.Capture or ReplayEvent.Reward or ReplayEvent.Action =>
      (true, false),
    _ => (false, false),
  };

  /// <summary>The news that everybody gets when something happens, as a frame; null when it isn't worth writing down.</summary>
  public static ReplayFrame? Of(IPacket packet, GameUpdate update) => packet switch {
    TurnStartedPacket p => new() { Event = ReplayEvent.Turn, Player = p.PlayerId, Numbers = [p.Turn], Update = update },
    TroopMovedPacket p => new() {
      Event = ReplayEvent.Move, Player = p.PlayerId, From = p.From, To = p.To, Update = update
    },
    CombatPacket p => new() {
      Event = ReplayEvent.Fight, Player = p.PlayerId, From = p.From, To = p.Target, Update = update,
      Numbers = [p.AttackerHp, p.DefenderHp,
        (p.AttackerKilled ? ATTACKER_KILLED : 0) | (p.DefenderKilled ? DEFENDER_KILLED : 0) |
        (p.AttackerPosition != p.From ? ADVANCED : 0), .. p.Roll > 0 ? [p.Roll] : Array.Empty<uint>()]
    },
    TroopTrainedPacket p => At(ReplayEvent.Train, p.PlayerId, p.Position, update, p.TroopType),
    TechResearchedPacket p => new() {
      Event = ReplayEvent.Research, Player = p.PlayerId, Tech = p.TechId, Update = update
    },
    BuildingBuiltPacket p => At(ReplayEvent.Build, p.PlayerId, p.Position, update, p.Building),
    CityCapturedPacket p =>
      At(ReplayEvent.Capture, p.PlayerId, p.Position, update, p.PreviousOwner, p.EliminatedPlayer),
    CityRewardChosenPacket p => At(ReplayEvent.Reward, p.PlayerId, p.Position, update, p.Level, p.Choice),
    TileActionAppliedPacket p => At(ReplayEvent.Action, p.PlayerId, p.Position, update, p.Action, p.Detail),
    DiplomacyActionSuccessPacket p => new() {
      Event = ReplayEvent.Diplomacy, Player = p.PlayerId, Numbers = [p.TargetPlayerId, p.Action, p.NewState],
      Update = update
    },
    PlayerEliminatedPacket p => new() { Event = ReplayEvent.Elimination, Player = p.PlayerId, Update = update },
    _ => null,
  };

  private static ReplayFrame At(ReplayEvent kind, uint player, Vector2I place, GameUpdate update, params uint[] numbers) =>
    new() { Event = kind, Player = player, From = place, Numbers = numbers, Update = update };

  /// <summary>The same news again, for whoever watches the match later; null for the frames that only set the board.</summary>
  public IPacket? ToPacket(ulong gameId) => Event switch {
    ReplayEvent.Turn => new TurnStartedPacket { GameId = gameId, Turn = Number(0), PlayerId = Player, Update = Update },
    ReplayEvent.Move => new TroopMovedPacket { GameId = gameId, PlayerId = Player, From = From, To = To, Update = Update },
    ReplayEvent.Fight => new CombatPacket {
      GameId = gameId, PlayerId = Player, From = From, Target = To, AttackerHp = Number(0), DefenderHp = Number(1),
      AttackerKilled = (Number(2) & ATTACKER_KILLED) != 0, DefenderKilled = HasKilled,
      AttackerPosition = HasMovedIn ? To : From, Roll = (byte)Number(3), Update = Update
    },
    ReplayEvent.Train => new TroopTrainedPacket {
      GameId = gameId, PlayerId = Player, Position = From, TroopType = Number(0), Update = Update
    },
    ReplayEvent.Research => new TechResearchedPacket {
      GameId = gameId, PlayerId = Player, TechId = Tech, Update = Update
    },
    ReplayEvent.Build => new BuildingBuiltPacket {
      GameId = gameId, PlayerId = Player, Position = From, Building = Number(0), Update = Update
    },
    ReplayEvent.Capture => new CityCapturedPacket {
      GameId = gameId, PlayerId = Player, Position = From, PreviousOwner = Number(0), EliminatedPlayer = Number(1),
      Update = Update
    },
    ReplayEvent.Reward => new CityRewardChosenPacket {
      GameId = gameId, PlayerId = Player, Position = From, Level = Number(0), Choice = Number(1), Update = Update
    },
    ReplayEvent.Action => new TileActionAppliedPacket {
      GameId = gameId, PlayerId = Player, Position = From, Action = Number(0), Detail = Number(1), Update = Update
    },
    ReplayEvent.Diplomacy => new DiplomacyActionSuccessPacket {
      GameId = gameId, PlayerId = Player, TargetPlayerId = Number(0), Action = (byte)Number(1),
      NewState = (byte)Number(2), Update = Update
    },
    ReplayEvent.Elimination => new PlayerEliminatedPacket { GameId = gameId, PlayerId = Player, Update = Update },
    _ => null,
  };
}
