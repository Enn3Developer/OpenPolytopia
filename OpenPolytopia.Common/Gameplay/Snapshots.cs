namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Puts a match away, and opens it again, even if an older version of the game has put it away.</summary>
internal static class Snapshots {
  public static GameSnapshot Of(Game game) {
    var (board, settings) = (game.Board, game.Settings);
    var size = board.Grid.Size;
    var (tiles, troops) = (new ulong[size * size], new uint[size * size]);
    for (var index = 0u; index < tiles.Length; index++) (tiles[index], troops[index]) = (board.Grid[index].Raw, board.Troops[index].Raw);
    return new GameSnapshot {
      Version = GameSnapshot.CURRENT_VERSION, GridSize = size, Tiles = tiles, Troops = troops, CityIndexes = [.. board.Cities.Cities],
      Players = [.. game.Players.Select(Of)],
      MaxTurns = settings.MaxTurns, Mode = settings.Mode, MapType = settings.MapType, GloryScoreTarget = settings.GloryScoreTarget,
      MapSeed = settings.MapSeed, TribeDraftMode = settings.TribeDraftMode, FogEnabled = settings.FogEnabled,
      AllowSpectators = settings.AllowSpectators, SpectatorDelay = settings.SpectatorDelay, House = settings.House,
      Turn = game.Turn, CurrentPlayer = game.CurrentPlayer, Started = game.Started, Over = game.Over, Winner = game.Winner,
      TroopNotes = board.Notes, BuiltTurns = board.BuiltTurns, CentipedeChains = board.Tails,
      TileOverlays = board.CopyOverlays(), TroopStatuses = board.CopyStatuses(),
      PendingRewards = game.Gifts.ToSnapshot(),
      DiplomacyPairs = game.Diplomacy.Relations, Embassies = game.Diplomacy.Embassies, AttackLocks = game.Diplomacy.Locks,
    };
  }

  private static PlayerSnapshot Of(PlayerState player) => new() {
    Id = player.Id, Tribe = player.Tribe, TeamId = player.TeamId, BotDifficulty = player.BotDifficulty, Stars = player.Stars,
    Score = player.Score, Alive = player.Alive, ResearchedTechs = [.. player.TechTree.ResearchedIds()],
    ExploredTiles = [.. player.ExploredTiles.Order()], MetPlayers = [.. player.MetPlayers.Order()], Capital = player.Capital,
    Kills = player.Kills, PeacefulTurns = player.PeacefulTurns, Converts = player.Converts, Veterans = player.Veterans,
    LastAttackTurn = player.LastAttackTurn, Lighthouses = player.Lighthouses, MonumentsReady = player.MonumentsReady,
    MonumentsBuilt = player.MonumentsBuilt,
  };

  public static Game Open(GameSnapshot saved, GameData data) {
    ArgumentNullException.ThrowIfNull(data);
    Check(saved);
    var board = LayOut(saved, data);
    var players = saved.Players.Select(player => Seat(player, data, saved.Version)).ToList();
    var game = new Game(board, data, SettingsOf(saved), players, saved);
    for (var i = 0; i < players.Count; i++) Remember(game, players[i], saved.Players[i]);
    OldMatches.BringUpToDate(game, saved);
    if (game is { Started: true, Over: false }) game.Settle();
    return game;
  }

  private static void Check(GameSnapshot saved) {
    ArgumentNullException.ThrowIfNull(saved);
    ArgumentNullException.ThrowIfNull(saved.Tiles);
    ArgumentNullException.ThrowIfNull(saved.Troops);
    ArgumentNullException.ThrowIfNull(saved.CityIndexes);
    ArgumentNullException.ThrowIfNull(saved.Players);
    if (saved.Version is < GameSnapshot.OLDEST_VERSION or > GameSnapshot.CURRENT_VERSION)
      throw Refuse($"it has version {saved.Version}, and this one knows {GameSnapshot.OLDEST_VERSION} to {GameSnapshot.CURRENT_VERSION}");
    if (saved.GridSize == 0) throw Refuse("there is no board");

    var tiles = (int)(saved.GridSize * saved.GridSize);
    (string What, int Count)[] lists = [
      ("tiles", saved.Tiles.Length), ("places for troops", saved.Troops.Length), ("passengers", saved.CarriedTypes?.Length ?? 0),
      ("overlays", saved.TileOverlays?.Length ?? 0), ("statuses", saved.TroopStatuses?.Length ?? 0)
    ];
    foreach (var (what, count) in lists) {
      // Older matches don't know the last three.
      if (count != tiles && (count > 0 || what == lists[0].What || what == lists[1].What))
        throw Refuse($"a board of {saved.GridSize}x{saved.GridSize} has {tiles} {what}, and not {count}");
    }
    foreach (var index in saved.CityIndexes.Concat(saved.Players.SelectMany(player => player?.ExploredTiles ?? []))) {
      if (index >= tiles) throw Refuse($"there is no tile {index} on a board of {saved.GridSize}x{saved.GridSize}");
    }
  }

  private static InvalidDataException Refuse(string why) => new($"This match can't be opened: {why}");

  private static Board LayOut(GameSnapshot saved, GameData data) {
    var board = new Board(saved.GridSize, data);
    foreach (var index in saved.CityIndexes) board.Cities.RegisterCity(index);
    for (var index = 0u; index < saved.Tiles.Length; index++) {
      board.Grid[index] = new Tile { Raw = saved.Tiles[index] };
      board.Troops.SetRaw(index, saved.Troops[index]);
    }
    board.Restore(saved);
    return board;
  }

  private static GameSettings SettingsOf(GameSnapshot saved) => new() {
    MaxTurns = saved.MaxTurns, Mode = saved.Mode, MapType = saved.MapType, MapSeed = saved.MapSeed, TribeDraftMode = saved.TribeDraftMode,
    GloryScoreTarget = saved.GloryScoreTarget > 0 ? saved.GloryScoreTarget : GameSettings.DEFAULT_GLORY_SCORE_TARGET,
    FogEnabled = saved.FogEnabled ?? true, AllowSpectators = saved.AllowSpectators ?? true, SpectatorDelay = saved.SpectatorDelay,
    House = saved.House,
  };

  private static PlayerState Seat(PlayerSnapshot saved, GameData data, int version) {
    ArgumentNullException.ThrowIfNull(saved);
    ArgumentNullException.ThrowIfNull(saved.ResearchedTechs, nameof(saved));
    var tribe = data.Tribes[saved.Tribe] ?? throw Refuse($"there is no tribe {saved.Tribe}");
    var techTree = new TechTree(data.TechTree.ForTribe(tribe));
    foreach (var tech in saved.ResearchedTechs) {
      // Since the match was saved, the tribe may have got something of its own in the place of that technology.
      if (!techTree.Research(techTree.Definition.Resolve(OldMatches.TechNow(version, saved.Tribe, tech))))
        throw Refuse($"player {saved.Id} knows {tech}, and nobody can learn that");
    }
    return new PlayerState(saved.Id, saved.Tribe, saved.Stars, techTree, saved.TeamId, saved.BotDifficulty) {
      Alive = saved.Alive, Kills = saved.Kills, PeacefulTurns = saved.PeacefulTurns, Converts = saved.Converts, Veterans = saved.Veterans,
      LastAttackTurn = saved.LastAttackTurn, MonumentsReady = saved.MonumentsReady, MonumentsBuilt = saved.MonumentsBuilt,
      Score = saved.Score, Capital = saved.Capital, Lighthouses = saved.Lighthouses ?? 0,
    };
  }

  /// <summary>Tells a player again where they have been, and whom they have met there.</summary>
  private static void Remember(Game game, PlayerState player, PlayerSnapshot saved) {
    if (saved.ExploredTiles is { } explored) player.ExploredTiles.UnionWith(explored);
    else game.LookAround(player);
    foreach (var other in saved.MetPlayers ?? []) {
      if (other != player.Id && game[other] != null) player.MetPlayers.Add(other);
    }
  }
}
