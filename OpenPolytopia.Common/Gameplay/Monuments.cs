namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>How far a player is with the task that earns a monument.</summary>
public readonly record struct MonumentTask(Wonder Wonder, uint Progress, uint Goal, string? RequiredTech, bool Ready,
  bool Built);

/// <summary>Monuments: every one is earned with a task, costs nothing and can be built once.</summary>
public static class Monuments {
  public const uint LIGHTHOUSES = 4;
  private const uint PEACEFUL_TURNS = 5;
  private const uint STARS = 100;
  private const uint KILLS = 10;
  private const uint CONNECTED_CITIES = 5;
  private const uint CITY_LEVEL = 5;
  private const uint CONVERTS = 3;

  public static readonly IReadOnlyList<Wonder> All = [
    Wonder.ParkOfFortune, Wonder.GateOfPower, Wonder.GrandBazaar, Wonder.EmperorsTomb, Wonder.AltarOfPeace,
    Wonder.CultOfCiru, Wonder.EyeOfGod, Wonder.TowerOfWisdom,
  ];

  public static BuildingType BuildingOf(Wonder wonder) => wonder switch {
    Wonder.ParkOfFortune => BuildingType.ParkOfFortune,
    Wonder.AltarOfPeace => BuildingType.AltarOfPeace,
    Wonder.TowerOfWisdom => BuildingType.TowerOfWisdom,
    Wonder.GrandBazaar => BuildingType.GrandBazaar,
    Wonder.GateOfPower => BuildingType.GateOfPower,
    Wonder.EmperorsTomb => BuildingType.EmperorsTomb,
    Wonder.EyeOfGod => BuildingType.EyeOfGod,
    Wonder.CultOfCiru => BuildingType.CultOfCiru,
    _ => throw new ArgumentOutOfRangeException(nameof(wonder), wonder, "not a monument"),
  };

  public static uint Bit(Wonder wonder) => 1u << (int)wonder;

  /// <summary>
  /// The lighthouse on a tile, as a bit; 0 where there is none. They are in the four corners of every map that has something to discover.
  /// </summary>
  public static uint LighthouseAt(IMatch match, Vector2I position) {
    var last = (int)match.Grid.Size - 1;
    if (!match.HasLighthouses || last <= 0 || (position.X != 0 && position.X != last) || (position.Y != 0 && position.Y != last)) return 0;
    return 1u << ((position.X == 0 ? 0 : 1) + (position.Y == 0 ? 0 : 2));
  }

  public static GameActionResult CheckBuild(IMatch match, int playerId, Wonder wonder) {
    if (match.ProgressOf(playerId) is not { } player) return GameActionResult.NotInGame;
    if ((player.MonumentsBuilt & Bit(wonder)) != 0) return GameActionResult.BuildingAlreadyInCity;
    return (player.MonumentsReady & Bit(wonder)) != 0 ? GameActionResult.Ok : GameActionResult.TechLocked;
  }

  /// <summary>Every monument within reach in this match, with the progress made so far.</summary>
  public static IEnumerable<MonumentTask> TasksOf(IMatch match, int playerId) {
    if (match.ProgressOf(playerId) is not { } player) yield break;
    foreach (var wonder in All) {
      if (!IsWithinReach(match, playerId, wonder)) continue;
      var (progress, goal, tech) = Measure(match, playerId, player, wonder);
      var ready = (player.MonumentsReady & Bit(wonder)) != 0;
      yield return new MonumentTask(wonder, ready ? goal : Math.Min(progress, goal), goal, tech, ready,
        (player.MonumentsBuilt & Bit(wonder)) != 0);
    }
  }

  /// <summary>Whether a task is done right now; once it is, the monument stays available.</summary>
  public static bool IsEarned(IMatch match, int playerId, Wonder wonder) {
    if (match.ProgressOf(playerId) is not { } player || !IsWithinReach(match, playerId, wonder)) return false;
    var (progress, goal, tech) = Measure(match, playerId, player, wonder);
    return progress >= goal && (tech == null || match.Unlocks(playerId, tech));
  }

  /// <summary>Not every task is for everybody: Cymanti have one of their own, and without fog there are no lighthouses to find.</summary>
  private static bool IsWithinReach(IMatch match, int playerId, Wonder wonder) =>
    (wonder != Wonder.EyeOfGod || match.HasLighthouses) &&
    (match.Buildings[BuildingOf(wonder)] is not { } monument || monument.IsFor(match.TribeOf(playerId)));

  private static (uint Progress, uint Goal, string? RequiredTech) Measure(IMatch match, int playerId,
    PlayerProgress player, Wonder wonder) {
    switch (wonder) {
      case Wonder.AltarOfPeace:
        return (player.PeacefulTurns, PEACEFUL_TURNS, TechIds.MEDITATION);
      case Wonder.CultOfCiru:
        return (player.Converts, CONVERTS, TechIds.MEDITATION);
      case Wonder.EmperorsTomb:
        return ((uint)Math.Max(0, match.StarsOf(playerId)), STARS, TechIds.TRADE);
      case Wonder.GateOfPower:
        return (player.Kills, KILLS, null);
      case Wonder.EyeOfGod:
        return ((uint)System.Numerics.BitOperations.PopCount(player.Lighthouses), LIGHTHOUSES, null);
      case Wonder.GrandBazaar:
      case Wonder.ParkOfFortune: {
        var (connected, highest) = (0u, 0u);
        foreach (var cityId in match.CityIdsOf(playerId)) {
          if (match.FindCity(cityId) is not { } city) continue;
          if (city.Connected) connected++;
          highest = Math.Max(highest, (uint)city.Level);
        }
        return wonder == Wonder.GrandBazaar ? (connected, CONNECTED_CITIES, null) : (highest, CITY_LEVEL, null);
      }
      default: {
        var (known, total) = match.TechCountOf(playerId);
        return (known, total, TechIds.PHILOSOPHY);
      }
    }
  }
}
