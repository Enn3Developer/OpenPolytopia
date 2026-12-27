namespace OpenPolytopia.Common;

using System;
using Gameplay;

/// <summary>How long people have for a turn.</summary>
public enum TurnTimerMode : uint {
  /// <summary>Everybody is there, and has a minute and whatever they have saved.</summary>
  Live = 0,
  /// <summary>A day for every turn.</summary>
  Daily = 1,
  /// <summary>
  /// As long as they like. That only works in the same room: anywhere else somebody would go away, and nobody could go on.
  /// </summary>
  None = 2,
}

/// <summary>Who may play which tribe.</summary>
public enum TribeDraft : byte {
  /// <summary>Everybody plays what they want.</summary>
  Free = 0,
  /// <summary>Everybody plays another one.</summary>
  Unique = 1,
  /// <summary>Everybody plays what the host plays.</summary>
  Mirror = 2,
}

/// <summary>
/// What people agree on before a match, apart from who sits where. A table has them, and so has whoever sets one or wants to change it:
/// what is the same for all of them only has to be written once.
/// </summary>
public readonly record struct TableRules {
  /// <summary>How many seats there are.</summary>
  public uint MaxPlayers { get; init; }
  public uint WorldSize { get; init; }
  public TurnTimerMode Timer { get; init; }
  public GameMode Mode { get; init; }
  public MapType Map { get; init; }
  /// <summary>The same number always gives the same map; 0 is a surprise.</summary>
  public int MapSeed { get; init; }
  public TribeDraft Draft { get; init; }
  public bool HasFog { get; init; }
  public bool AllowsSpectators { get; init; }
  /// <summary>Whether whoever watches sees everything two turns late.</summary>
  public bool DelaysSpectators { get; init; }
  /// <summary>How many teams there are, 0 when everybody plays alone.</summary>
  public byte Teams { get; init; }
  public HouseRules House { get; init; }

  /// <param name="isAtHome">Whether everybody is in the same room.</param>
  public bool IsValid(bool isAtHome) =>
    LobbyRules.IsValidLobby(MaxPlayers, WorldSize) && LobbyRules.IsValidTeams(Teams) && House.IsValid() && Enum.IsDefined(Mode) &&
    Enum.IsDefined(Map) && Enum.IsDefined(Draft) && Enum.IsDefined(Timer) && (isAtHome || Timer != TurnTimerMode.None);

  /// <summary>The same for the match itself.</summary>
  /// <param name="turns">After how many it ends, when that is something else than usual.</param>
  public GameSettings ToSettings(uint? turns = null) => new() {
    Mode = Mode, MapType = Map, MapSeed = MapSeed, TribeDraftMode = (byte)Draft, FogEnabled = HasFog, AllowSpectators = AllowsSpectators,
    SpectatorDelay = DelaysSpectators, House = House,
    MaxTurns = turns ?? (Mode == GameMode.Perfection ? GameSettings.DEFAULT_PERFECTION_TURNS : 0)
  };
}
