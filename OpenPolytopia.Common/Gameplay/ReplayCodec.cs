namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Turns frames into bytes and back. Only what is different from the frame before is written, so both ways have to
/// remember the board as they left it.
/// </summary>
internal sealed class ReplayCodec {
  [Flags]
  private enum TileField : byte { Tile = 1, Troop = 2, Note = 4, Overlay = 8, Status = 16, Built = 32 }

  [Flags]
  private enum PlayerField : ushort {
    Stars = 1, Score = 2, Alive = 4, Techs = 8, Kills = 16, Lighthouses = 32, MonumentsReady = 64, MonumentsBuilt = 128,
    Embassies = 256, PeaceAllies = 512
  }

  private readonly TileUpdate[] _tiles;
  private readonly SortedDictionary<uint, GamePlayerData> _players = [];
  private readonly uint _gridSize;

  public uint Turn { get; private set; }
  public uint CurrentPlayer { get; private set; }

  public ReplayCodec(uint gridSize, IEnumerable<uint> players) {
    _gridSize = gridSize;
    _tiles = [.. Enumerable.Range(0, (int)(gridSize * gridSize)).Select(index => new TileUpdate { Index = (uint)index })];
    foreach (var id in players) _players[id] = new GamePlayerData { PlayerId = id, Alive = true };
  }

  public void Write(BinaryWriter writer, ReplayFrame frame) {
    writer.Write((byte)frame.Event);
    Put(writer, frame.Player);
    var (hasFrom, hasTo) = ReplayFrame.PlacesOf(frame.Event);
    if (hasFrom) Put(writer, IndexOf(frame.From));
    if (hasTo) Put(writer, IndexOf(frame.To));
    Put(writer, (uint)frame.Numbers.Length);
    foreach (var number in frame.Numbers) Put(writer, number);
    if (frame.Event == ReplayEvent.Research) writer.Write(frame.Tech);
    WriteTiles(writer, frame.Update.Tiles);
    WritePlayers(writer, frame.Update.Players);
    Put(writer, (uint)frame.Update.ExplorerTrail.Length);
    foreach (var index in frame.Update.ExplorerTrail) Put(writer, index);
    Remember(frame.Event, frame.Player, frame.Numbers);
  }

  public ReplayFrame Read(BinaryReader reader) {
    var kind = (ReplayEvent)reader.ReadByte();
    if (!Enum.IsDefined(kind)) throw new InvalidDataException($"Unknown replay event {kind}");
    var player = Get(reader);
    var (hasFrom, hasTo) = ReplayFrame.PlacesOf(kind);
    var from = hasFrom ? PositionOf(Get(reader)) : default;
    var to = hasTo ? PositionOf(Get(reader)) : default;
    var numbers = ReadList(reader);
    var tech = kind == ReplayEvent.Research ? reader.ReadString() : "";
    var update = new GameUpdate();
    ReadTiles(reader, update.Tiles);
    ReadPlayers(reader, update.Players);
    update.ExplorerTrail = ReadList(reader);
    Remember(kind, player, numbers);
    return new ReplayFrame {
      Event = kind, Player = player, From = from, To = to, Numbers = numbers, Tech = tech, Update = update, Turn = Turn,
      CurrentPlayer = CurrentPlayer
    };
  }

  /// <summary>A turn says which one it is; so does a board, that has no other way to tell.</summary>
  private void Remember(ReplayEvent kind, uint player, uint[] numbers) {
    if (kind is ReplayEvent.Turn or ReplayEvent.Board && numbers.Length > 0) (Turn, CurrentPlayer) = (numbers[0], player);
  }

  // Tiles ------------------------------------------------------------------------------------------------------------

  /// <summary>Whether anything on a tile isn't as it was the last time.</summary>
  public bool IsNews(TileUpdate tile) => ChangesOf(tile, _tiles[tile.Index]) != 0;

  private static TileField ChangesOf(TileUpdate now, TileUpdate old) =>
    (now.Tile != old.Tile ? TileField.Tile : 0) | (now.Troop != old.Troop ? TileField.Troop : 0) |
    (now.TroopNote != old.TroopNote ? TileField.Note : 0) | (now.Overlay != old.Overlay ? TileField.Overlay : 0) |
    (now.TroopStatus != old.TroopStatus ? TileField.Status : 0) | (now.BuiltTurn != old.BuiltTurn ? TileField.Built : 0);

  private void WriteTiles(BinaryWriter writer, List<TileUpdate> tiles) {
    var news = tiles.Where(IsNews).OrderBy(tile => tile.Index).DistinctBy(tile => tile.Index).ToList();
    Put(writer, (uint)news.Count);
    var next = 0u;
    foreach (var tile in news) {
      var changes = ChangesOf(tile, _tiles[tile.Index]);
      Put(writer, tile.Index - next);
      next = tile.Index + 1;
      writer.Write((byte)changes);
      if (changes.HasFlag(TileField.Tile)) writer.Write(tile.Tile);
      if (changes.HasFlag(TileField.Troop)) writer.Write(tile.Troop);
      if (changes.HasFlag(TileField.Note)) writer.Write(tile.TroopNote);
      if (changes.HasFlag(TileField.Overlay)) writer.Write(tile.Overlay);
      if (changes.HasFlag(TileField.Status)) writer.Write(tile.TroopStatus);
      if (changes.HasFlag(TileField.Built)) Put(writer, tile.BuiltTurn);
      _tiles[tile.Index] = tile;
    }
  }

  private void ReadTiles(BinaryReader reader, List<TileUpdate> tiles) {
    var count = Get(reader);
    var next = 0u;
    for (var i = 0u; i < count; i++) {
      var index = next + Get(reader);
      if (index >= _tiles.Length) throw new InvalidDataException("A replay goes out of its board");
      next = index + 1;
      var changes = (TileField)reader.ReadByte();
      var old = _tiles[index];
      var tile = new TileUpdate {
        Index = index,
        Tile = changes.HasFlag(TileField.Tile) ? reader.ReadUInt64() : old.Tile,
        Troop = changes.HasFlag(TileField.Troop) ? reader.ReadUInt32() : old.Troop,
        TroopNote = changes.HasFlag(TileField.Note) ? reader.ReadUInt32() : old.TroopNote,
        Overlay = changes.HasFlag(TileField.Overlay) ? reader.ReadByte() : old.Overlay,
        TroopStatus = changes.HasFlag(TileField.Status) ? reader.ReadByte() : old.TroopStatus,
        BuiltTurn = changes.HasFlag(TileField.Built) ? Get(reader) : old.BuiltTurn,
      };
      _tiles[index] = tile;
      tiles.Add(tile);
    }
  }

  // Players ------------------------------------------------------------------------------------------------------------

  private static PlayerField ChangesOf(GamePlayerData now, GamePlayerData old) =>
    (now.Stars != old.Stars ? PlayerField.Stars : 0) | (now.Score != old.Score ? PlayerField.Score : 0) |
    (now.Alive != old.Alive ? PlayerField.Alive : 0) |
    (!now.ResearchedTechs.SequenceEqual(old.ResearchedTechs) ? PlayerField.Techs : 0) |
    (now.Kills != old.Kills ? PlayerField.Kills : 0) |
    (now.Lighthouses != old.Lighthouses ? PlayerField.Lighthouses : 0) |
    (now.MonumentsReady != old.MonumentsReady ? PlayerField.MonumentsReady : 0) |
    (now.MonumentsBuilt != old.MonumentsBuilt ? PlayerField.MonumentsBuilt : 0) |
    (!now.Embassies.SequenceEqual(old.Embassies) ? PlayerField.Embassies : 0) |
    (!now.PeaceAllies.SequenceEqual(old.PeaceAllies) ? PlayerField.PeaceAllies : 0);

  private void WritePlayers(BinaryWriter writer, List<GamePlayerData> players) {
    var news = players.Where(player => _players.TryGetValue(player.PlayerId, out var old) && ChangesOf(player, old) != 0)
      .ToList();
    Put(writer, (uint)news.Count);
    foreach (var player in news) {
      var old = _players[player.PlayerId];
      var changes = ChangesOf(player, old);
      Put(writer, player.PlayerId);
      Put(writer, (uint)changes);
      if (changes.HasFlag(PlayerField.Stars)) PutSigned(writer, player.Stars - old.Stars);
      if (changes.HasFlag(PlayerField.Score)) PutSigned(writer, player.Score - old.Score);
      if (changes.HasFlag(PlayerField.Alive)) writer.Write(player.Alive);
      if (changes.HasFlag(PlayerField.Techs)) {
        // Nobody forgets anything, unless the rules have changed in the meantime: then a name that is empty starts the list again.
        List<string> added = [.. player.ResearchedTechs.Except(old.ResearchedTechs)];
        if (old.ResearchedTechs.Except(player.ResearchedTechs).Any()) added = ["", .. player.ResearchedTechs];
        Put(writer, (uint)added.Count);
        foreach (var tech in added) writer.Write(tech);
      }
      if (changes.HasFlag(PlayerField.Kills)) Put(writer, player.Kills);
      if (changes.HasFlag(PlayerField.Lighthouses)) Put(writer, player.Lighthouses);
      if (changes.HasFlag(PlayerField.MonumentsReady)) Put(writer, player.MonumentsReady);
      if (changes.HasFlag(PlayerField.MonumentsBuilt)) Put(writer, player.MonumentsBuilt);
      if (changes.HasFlag(PlayerField.Embassies)) PutList(writer, player.Embassies);
      if (changes.HasFlag(PlayerField.PeaceAllies)) PutList(writer, player.PeaceAllies);
      _players[player.PlayerId] = Copy(player);
    }
  }

  private void ReadPlayers(BinaryReader reader, List<GamePlayerData> players) {
    var count = Get(reader);
    for (var i = 0u; i < count; i++) {
      if (!_players.TryGetValue(Get(reader), out var old)) throw new InvalidDataException("A replay without its player");
      var changes = (PlayerField)Get(reader);
      var player = Copy(old);
      if (changes.HasFlag(PlayerField.Stars)) player.Stars += GetSigned(reader);
      if (changes.HasFlag(PlayerField.Score)) player.Score += GetSigned(reader);
      if (changes.HasFlag(PlayerField.Alive)) player.Alive = reader.ReadBoolean();
      if (changes.HasFlag(PlayerField.Techs)) {
        for (var left = Get(reader); left > 0; left--) {
          if (reader.ReadString() is { Length: > 0 } tech) player.ResearchedTechs.Add(tech);
          else player.ResearchedTechs.Clear();
        }
      }
      if (changes.HasFlag(PlayerField.Kills)) player.Kills = Get(reader);
      if (changes.HasFlag(PlayerField.Lighthouses)) player.Lighthouses = Get(reader);
      if (changes.HasFlag(PlayerField.MonumentsReady)) player.MonumentsReady = Get(reader);
      if (changes.HasFlag(PlayerField.MonumentsBuilt)) player.MonumentsBuilt = Get(reader);
      if (changes.HasFlag(PlayerField.Embassies)) player.Embassies = [.. ReadList(reader)];
      if (changes.HasFlag(PlayerField.PeaceAllies)) player.PeaceAllies = [.. ReadList(reader)];
      _players[player.PlayerId] = player;
      players.Add(player);
    }
  }

  private static GamePlayerData Copy(GamePlayerData player) => new() {
    PlayerId = player.PlayerId, Stars = player.Stars, Score = player.Score, Alive = player.Alive, Kills = player.Kills,
    ResearchedTechs = [.. player.ResearchedTechs], Lighthouses = player.Lighthouses,
    MonumentsReady = player.MonumentsReady, MonumentsBuilt = player.MonumentsBuilt, Embassies = [.. player.Embassies],
    PeaceAllies = [.. player.PeaceAllies]
  };

  // Numbers: most of them are small, and take a single byte ---------------------------------------------------------------

  private uint IndexOf(Vector2I position) => ((uint)position.Y * _gridSize) + (uint)position.X;

  private Vector2I PositionOf(uint index) => index < _tiles.Length
    ? new Vector2I((int)(index % _gridSize), (int)(index / _gridSize))
    : throw new InvalidDataException("A replay goes out of its board");

  private static void Put(BinaryWriter writer, uint value) => writer.Write7BitEncodedInt(unchecked((int)value));
  private static uint Get(BinaryReader reader) => unchecked((uint)reader.Read7BitEncodedInt());
  private static void PutSigned(BinaryWriter writer, int value) =>
    writer.Write7BitEncodedInt((value << 1) ^ (value >> 31));
  private static int GetSigned(BinaryReader reader) {
    var raw = Get(reader);
    return (int)(raw >> 1) ^ -(int)(raw & 1);
  }

  private static void PutList(BinaryWriter writer, List<uint> values) {
    Put(writer, (uint)values.Count);
    foreach (var value in values) Put(writer, value);
  }

  private static uint[] ReadList(BinaryReader reader) {
    var count = Get(reader);
    // No list in a match is longer than this: more would be a broken recording asking for all the memory there is.
    if (count > ushort.MaxValue) throw new InvalidDataException("A replay with an endless list");
    var values = new uint[count];
    for (var i = 0; i < values.Length; i++) values[i] = Get(reader);
    return values;
  }
}
