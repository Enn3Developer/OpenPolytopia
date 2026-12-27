namespace OpenPolytopia.Common.Gameplay;

using Godot;

/// <summary>Who comes next, and whether that was the end.</summary>
public readonly record struct EndTurnResult(GameActionResult Result, uint Turn, int NextPlayer, bool GameOver, int Winner);

/// <summary>What is left of both sides after a fight, and where the attacker is now.</summary>
public readonly record struct AttackResult(GameActionResult Result, uint AttackerHp, uint DefenderHp, bool AttackerKilled,
  bool DefenderKilled, Vector2I AttackerPosition, byte Roll = 0);

/// <summary>What a new building has done for its city.</summary>
public readonly record struct BuildResult(GameActionResult Result, uint CityId, uint Population, uint LevelsGained);

/// <summary>Whose city it was, whether that was the last one they had, and how much land has come with it.</summary>
public readonly record struct CaptureResult(GameActionResult Result, uint CityId, int PreviousOwner, int EliminatedPlayer,
  uint ClaimedTiles);
