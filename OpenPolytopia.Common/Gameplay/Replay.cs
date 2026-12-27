namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using OpenPolytopia.Common.Network.Packets;

/// <summary>A match written down from beginning to end, ready to be watched again.</summary>
public sealed record Replay(uint GridSize, uint MaxTurns, IReadOnlyList<ReplayPlayerMeta> Players,
  IReadOnlyList<ReplayFrame> Frames) {
  /// <summary>First number of a recording: the ones made before 0.4.0 start with how many frames they have.</summary>
  internal const uint MAGIC = 0x5250_4F01;
  internal const uint MAX_GRID_SIZE = 64;
  private const int MAX_LENGTH = 64 * 1024 * 1024;
  private const int MAX_OLD_FRAMES = 4096;
  private const int OWNER_MASK = 0x1F;
  private const int LEVEL_SHIFT = 5;

  /// <summary>Reads a recording; null when there is nothing in it, or when it is broken.</summary>
  public static Replay? Read(MatchReplayPacket packet) {
    if (packet.CompressedFrames.Length == 0 || packet.GridSize is 0 or > MAX_GRID_SIZE) return null;
    try {
      using var reader = new BinaryReader(Unpack(packet.CompressedFrames));
      var first = reader.ReadUInt32();
      var (maxTurns, frames) = first == MAGIC ? ReadFrames(reader, packet.GridSize) : (0u, ReadOldFrames(reader, first, packet));
      return frames.Count > 0 ? new Replay(packet.GridSize, maxTurns, packet.Players, frames) : null;
    }
    catch (Exception e) when (e is InvalidDataException or IOException or FormatException or ArgumentException) {
      return null;
    }
  }

  internal static MemoryStream Unpack(byte[] packed) {
    using var gzip = new GZipStream(new MemoryStream(packed, writable: false), CompressionMode.Decompress);
    var unpacked = new MemoryStream();
    var buffer = new byte[16 * 1024];
    while (gzip.Read(buffer, 0, buffer.Length) is > 0 and var read) {
      if (unpacked.Length + read > MAX_LENGTH) throw new InvalidDataException("A replay too long to be true");
      unpacked.Write(buffer, 0, read);
    }
    unpacked.Position = 0;
    return unpacked;
  }

  internal static (uint GridSize, uint MaxTurns, uint[] Players) ReadHeader(BinaryReader reader) {
    var (gridSize, maxTurns) = (reader.ReadUInt32(), reader.ReadUInt32());
    var players = new uint[reader.ReadByte()];
    for (var i = 0; i < players.Length; i++) players[i] = reader.ReadUInt32();
    return (gridSize, maxTurns, players);
  }

  private static (uint MaxTurns, List<ReplayFrame> Frames) ReadFrames(BinaryReader reader, uint expectedSize) {
    var (gridSize, maxTurns, players) = ReadHeader(reader);
    if (gridSize != expectedSize) throw new InvalidDataException("A replay of another board");
    var codec = new ReplayCodec(gridSize, players);
    var frames = new List<ReplayFrame>();
    while (reader.BaseStream.Position < reader.BaseStream.Length) frames.Add(codec.Read(reader));
    return (maxTurns, frames);
  }

  // Before 0.4.0 only the borders were written down, once every turn --------------------------------------------------------

  private static List<ReplayFrame> ReadOldFrames(BinaryReader reader, uint count, MatchReplayPacket packet) {
    if (count > MAX_OLD_FRAMES) throw new InvalidDataException("Unknown kind of replay");
    var cells = (int)(packet.GridSize * packet.GridSize);
    var old = new List<(uint, byte[], int[])>();
    for (var i = 0u; i < count; i++) {
      var turn = reader.ReadUInt32();
      var tiles = reader.ReadBytes(cells);
      if (tiles.Length < cells) throw new EndOfStreamException();
      old.Add((turn, tiles, [.. packet.Players.Select(_ => reader.ReadInt32())]));
    }
    return FromBorders(packet.StaticTerrain, packet.Players, old);
  }

  /// <summary>Makes frames out of who had what at every turn: no units, but the land and the cities are there.</summary>
  /// <param name="terrain">The kind of every tile.</param>
  /// <param name="players">Who played, in the order of the scores.</param>
  /// <param name="turns">For every turn, a byte per tile with its owner and the level of its city, and the scores.</param>
  public static List<ReplayFrame> FromBorders(byte[] terrain, IReadOnlyList<ReplayPlayerMeta> players,
    IReadOnlyList<(uint Turn, byte[] Tiles, int[] Scores)> turns) {
    if (turns.Any(turn => turn.Tiles.Length > terrain.Length)) throw new InvalidDataException("A replay without its land");
    var tribes = players.ToDictionary(player => (int)player.PlayerId, player => (TribeType)player.Tribe);
    // Every town keeps the same number through the whole match.
    var towns = Enumerable.Range(0, terrain.Length)
      .Where(i => terrain[i] == (byte)TileKind.Village || turns.Any(turn => i < turn.Tiles.Length && turn.Tiles[i] >> LEVEL_SHIFT > 0))
      .Select((tile, order) => (tile, order)).ToDictionary(town => town.tile, town => town.order + 1);
    var frames = new List<ReplayFrame>(turns.Count);
    foreach (var (turn, tiles, scores) in turns) {
      var update = new GameUpdate {
        Players = [.. players.Zip(scores, (player, score) => new GamePlayerData {
          PlayerId = player.PlayerId, Alive = true, Score = score
        })]
      };
      for (var i = 0; i < tiles.Length; i++) {
        var (owner, level) = (tiles[i] & OWNER_MASK, tiles[i] >> LEVEL_SHIFT);
        var tile = new Tile((TileKind)terrain[i]) {
          Owner = owner, Biome = tribes.GetValueOrDefault(owner, TribeType.Imperius)
        };
        if (towns.TryGetValue(i, out var town)) {
          (tile.Kind, tile.City) = (TileKind.Village, town);
          tile.SetCustomData(new CityData { Owner = owner, Level = level });
        }
        update.Tiles.Add(new TileUpdate { Index = (uint)i, Tile = tile.Raw });
      }
      frames.Add(new ReplayFrame { Event = ReplayEvent.Board, Numbers = [turn], Turn = turn, Update = update });
    }
    return frames;
  }
}

/// <summary>A part of a recording that isn't finished yet, for whoever keeps it in the meantime.</summary>
/// <param name="Number">Where it goes. If there is something at that place already, this takes the place of it and of everything behind it.</param>
/// <param name="Bytes">What is written on it.</param>
/// <param name="IsBound">Whether many loose pages have been pressed together to this one.</param>
public sealed record ReplayPage(int Number, byte[] Bytes, bool IsBound);

/// <summary>Writes a match down while it is being played.</summary>
#pragma warning disable CA1001 // Its streams are nothing but memory.
public sealed class ReplayRecorder {
#pragma warning restore CA1001
  /// <summary>Frames are pressed together a pile at a time: the longer the pile, the better they fit.</summary>
  private const int PILE = 48 * 1024;
  /// <summary>What still fits in a packet. No match gets there, unless bots play it forever.</summary>
  private const int MAX_LENGTH = 900 * 1024;

  private readonly MemoryStream _pressed = new();
  private readonly MemoryStream _loose = new();
  private readonly BinaryWriter _writer;
  private readonly ReplayCodec _codec;
  private byte[]? _whole;
  /// <summary>What has been bound and not given away yet, see <see cref="TakePages"/>.</summary>
  private readonly List<ReplayPage> _bound = [];
  /// <summary>The numbers of the next page, and of the first one that is still loose.</summary>
  private int _next, _firstLoose;
  /// <summary>How much of what is loose has been given away.</summary>
  private long _given;

  public uint Turn => _codec.Turn;
  public uint CurrentPlayer => _codec.CurrentPlayer;

  public ReplayRecorder(uint gridSize, uint maxTurns, IReadOnlyCollection<uint> players) : this(gridSize, players) {
    _writer.Write(Replay.MAGIC);
    _writer.Write(gridSize);
    _writer.Write(maxTurns);
    _writer.Write((byte)players.Count);
    foreach (var player in players) _writer.Write(player);
  }

  private ReplayRecorder(uint gridSize, IEnumerable<uint> players) {
    _codec = new ReplayCodec(gridSize, players);
    _writer = new BinaryWriter(_loose);
  }

  /// <summary>Goes on from the pages that another recorder has given away.</summary>
  public static ReplayRecorder Resume(IReadOnlyList<ReplayPage> pages) {
    ArgumentNullException.ThrowIfNull(pages);
    using var pressed = new MemoryStream();
    using var loose = new MemoryStream();
    foreach (var page in pages) (page.IsBound ? pressed : loose).Write(page.Bytes);
    using var all = pressed.Length > 0 ? Replay.Unpack(pressed.ToArray()) : new MemoryStream();
    all.Position = all.Length;
    loose.WriteTo(all);
    all.Position = 0;

    using var reader = new BinaryReader(all);
    if (reader.ReadUInt32() != Replay.MAGIC) throw new InvalidDataException("Not a recording");
    var (gridSize, _, players) = Replay.ReadHeader(reader);
    if (gridSize is 0 or > Replay.MAX_GRID_SIZE) throw new InvalidDataException("A replay of an impossible board");
    var recorder = new ReplayRecorder(gridSize, players);
    while (all.Position < all.Length) recorder._codec.Read(reader);
    pressed.WriteTo(recorder._pressed);
    loose.WriteTo(recorder._loose);
    (recorder._given, recorder._next) = (loose.Length, pages[^1].Number + 1);
    recorder._firstLoose = pages.FirstOrDefault(page => !page.IsBound)?.Number ?? recorder._next;
    return recorder;
  }

  /// <summary>Whether a board is different from the one that was written down last.</summary>
  public bool IsNews(GameUpdate update) => update.Tiles.Exists(_codec.IsNews);

  public void Add(ReplayFrame frame) {
    if (_pressed.Length > MAX_LENGTH) return;
    _whole = null;
    _codec.Write(_writer, frame);
    if (_loose.Length < PILE) return;
    var pile = Press(CompressionLevel.SmallestSize);
    _pressed.Write(pile);
    _loose.SetLength(0);
    _bound.Add(new ReplayPage(_firstLoose, pile, IsBound: true));
    (_next, _firstLoose, _given) = (_firstLoose + 1, _firstLoose + 1, 0);
  }

  /// <summary>
  /// Everything that has been written since the last time that somebody asked. Whoever puts the pages together, see <see cref="ReplayPage"/>,
  /// has the whole recording without writing all of it again after every step.
  /// </summary>
  public List<ReplayPage> TakePages() {
    List<ReplayPage> pages = [.. _bound];
    _bound.Clear();
    if (_loose.Length > _given) pages.Add(new ReplayPage(_next++, _loose.GetBuffer()[(int)_given..(int)_loose.Length], IsBound: false));
    _given = _loose.Length;
    return pages;
  }

  /// <summary>Everything so far.</summary>
  public byte[] ToArray() => _whole ??= [.. _pressed.ToArray(), .. _loose.Length > 0 ? Press(CompressionLevel.Optimal) : []];

  private byte[] Press(CompressionLevel level) {
    using var output = new MemoryStream();
    using (var gzip = new GZipStream(output, level, leaveOpen: true)) _loose.WriteTo(gzip);
    return output.ToArray();
  }
}
