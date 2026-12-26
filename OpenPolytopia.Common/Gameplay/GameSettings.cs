namespace OpenPolytopia.Common.Gameplay;

public enum GameMode : uint { Might = 0, Perfection = 1, Glory = 2 }

public enum MapType : uint { Continents = 0, Dryland = 1, Lakes = 2, Archipelago = 3, Pangea = 4, WaterWorld = 5 }

public class GameSettings {
  public const uint DEFAULT_PERFECTION_TURNS = 30;
  public const int DEFAULT_GLORY_SCORE_TARGET = 10_000;

  public uint MaxTurns { get; init; }
  public GameMode Mode { get; init; } = GameMode.Might;
  public MapType MapType { get; init; } = MapType.Continents;
  public int GloryScoreTarget { get; init; } = DEFAULT_GLORY_SCORE_TARGET;
  public int MapSeed { get; init; }
  public byte TribeDraftMode { get; init; }
  public bool FogEnabled { get; init; } = true;
  public bool AllowSpectators { get; init; } = true;
  public bool SpectatorDelay { get; init; }
  /// <summary>What the table has agreed on.</summary>
  public HouseRules House { get; init; }

  public uint EffectiveMaxTurns => Mode == GameMode.Perfection && MaxTurns == 0 ? DEFAULT_PERFECTION_TURNS : MaxTurns;
}
