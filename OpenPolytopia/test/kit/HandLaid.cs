namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// A match laid out by hand: a small board with nothing but fields, and on it only what somebody wants to look at. Alice, Bob, Clara and
/// Dario sit down in this order, and it's the turn of whoever looks.
/// </summary>
/// <param name="biome">What the land looks like where nobody says anything else.</param>
internal sealed class HandLaid(TribeType biome = TribeType.Imperius) {
  public const uint SIZE = 11, CELLS = SIZE * SIZE;
  public const ulong ID = 77;
  private static readonly string[] _names = ["Alice", "Bob", "Clara", "Dario"];

  private readonly Grid _grid = Bare(biome);
  private readonly TroopManager _troops = new(SIZE, GameData.Current.Troops);
  private readonly byte[] _covers = new byte[CELLS], _statuses = new byte[CELLS];
  private readonly List<GamePlayerData> _players = [];
  private byte[]? _known;
  private int _cities;

  private static Grid Bare(TribeType biome) {
    var grid = new Grid(SIZE);
    for (var i = 0u; i < CELLS; i++) grid[i] = new Tile(TileKind.Field) { Biome = biome };
    return grid;
  }

  public static uint IndexOf(Vector2I at) => (uint)((at.Y * SIZE) + at.X);

  /// <summary>Somebody sits down.</summary>
  public HandLaid Seat(TribeType tribe, IEnumerable<string>? knows = null, Action<GamePlayerData>? change = null) {
    var player = new GamePlayerData {
      PlayerId = (uint)_players.Count + 1, AccountId = (uint)_players.Count + 101, Name = _names[_players.Count], Tribe = (uint)tribe, Stars = 50,
      Alive = true, ResearchedTechs = [.. knows ?? []]
    };
    change?.Invoke(player);
    _players.Add(player);
    return this;
  }

  /// <summary>A city, or a village when it's nobody's. The first one has the number 1.</summary>
  public HandLaid City(Vector2I at, int owner, int level = 1, bool isCapital = false, bool isConnected = false, bool hasWall = false, int troops = 0) {
    var tile = new Tile(TileKind.Village) {
      City = ++_cities, Owner = owner, Biome = biome, Modifier = (int)(owner > 0 ? VillageTileModifier.City : VillageTileModifier.Village)
    };
    tile.SetCustomData(new CityData { Owner = owner, Level = owner > 0 ? level : 0, Capital = isCapital, Connected = isConnected, Wall = hasWall, Troops = troops });
    _grid[at] = tile;
    return this;
  }

  /// <summary>Some land, which is that of a city when it has a number.</summary>
  public HandLaid Land(Vector2I at, TileKind kind, int city = 0, int building = 0, int modifier = 0, bool roads = false, bool ruin = false,
    TribeType? looksLike = null, TileOverlay cover = TileOverlay.None) {
    var owner = 0;
    for (var i = 0u; i < CELLS && city > 0; i++)
      if (_grid[i] is { Kind: TileKind.Village } village && village.City == city) owner = village.Owner;
    _grid[at] = new Tile(kind) { Owner = owner, City = city, Building = building, Modifier = modifier, Roads = roads, Ruin = ruin, Biome = looksLike ?? biome };
    _covers[IndexOf(at)] = (byte)cover;
    return this;
  }

  public HandLaid Bridge(Vector2I at, int owner) {
    var tile = new Tile(TileKind.Water) { Owner = owner, Roads = true, Biome = biome };
    tile.SetCustomData(new BridgeData { Direction = BridgeDirection.Horizontal });
    _grid[at] = tile;
    return this;
  }

  /// <param name="at">Where.</param>
  /// <param name="type">Who.</param>
  /// <param name="player">Whose.</param>
  /// <param name="hp">How much health it has left, if it isn't all of it.</param>
  /// <param name="isVeteran">Whether it has seen a lot.</param>
  /// <param name="isSpent">Whether it has moved already.</param>
  /// <param name="status">What somebody has done to it.</param>
  public HandLaid Unit(Vector2I at, TroopType type, uint player = 1, uint? hp = null, bool isVeteran = false, bool isSpent = false,
    TroopStatusFlags status = TroopStatusFlags.None) {
    _troops.SpawnTroop(at, player, 1, type);
    _troops.ModifyTroop(at, (ref TroopData unit) => (unit.Hp, unit.Veteran, unit.Moved, unit.Attacked) = (hp ?? unit.Hp, isVeteran, isSpent, false));
    _statuses[IndexOf(at)] = (byte)status;
    return this;
  }

  /// <summary>There is fog, but not around here.</summary>
  public HandLaid Knows(Vector2I center, int radius) {
    _known ??= new byte[(CELLS + 7) / 8];
    for (var i = 0u; i < CELLS; i++)
      if (BoardSpace.Distance(center, _grid.IndexToGridPosition(i)) <= radius) _known[i >> 3] |= (byte)(1 << (int)(i & 7));
    return this;
  }

  /// <summary>What the server would send to a player.</summary>
  public GameStatePacket PacketFor(uint player) {
    var (tiles, units) = (new ulong[CELLS], new uint[CELLS]);
    for (var i = 0u; i < CELLS; i++) (tiles[i], units[i]) = (_grid[i].Raw, _troops[i].Raw);
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = ID, WorldSize = SIZE, Turn = 3, CurrentPlayer = player, MaxTurns = 30, Players = [.. _players],
      Tiles = tiles, Troops = units, TileOverlays = _covers, TroopStatuses = _statuses
    };
    if (_known != null) (packet.FogEnabled, packet.FogMask) = (true, _known);
    return packet;
  }

  /// <summary>The match as one of the players sees it.</summary>
  public ClientGameState For(uint player) {
    var state = new ClientGameState();
    state.LoadState(PacketFor(player), _players[(int)player - 1].AccountId);
    return state;
  }

  /// <summary>The match for somebody who only watches.</summary>
  public ClientGameState ForSpectator() {
    var packet = PacketFor(1);
    packet.IsSpectator = true;
    var state = new ClientGameState();
    state.LoadState(packet, 999);
    return state;
  }
}
