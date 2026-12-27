namespace OpenPolytopia;

using System.Security.Cryptography;
using System.Text.Json;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>
/// Whole matches between bots that go as they have always gone: the board, what is saved of it, every word that every player gets to hear,
/// and the recording. Whoever tidies up the rules or the server changes nothing here.
/// </summary>
public class GoldenMatchesTest {
  private const string MATCHES = "golden_matches.txt", MAPS = "golden_maps.txt";
  private const uint LAST = 26;

  /// <summary>
  /// A bit of everything: all the tribes, all the maps, tables of two to six, good and bad bots, and every third time all the house rules.
  /// </summary>
  private static LobbyData TableOf(int seed) {
    var tribes = Enumerable.Range(0, 2 + (seed % 5)).Select(i => (TribeType)((seed + (i * 5)) % 16)).ToArray();
    var table = BotMatch.Table((MapType)(seed % 6), (uint)(11 + (seed % 6)), tribes);
    table.House = seed % 3 == 0 ? House.ALL : HouseRules.None;
    for (var i = 0; i < table.Players.Count; i++) table.Players[i].BotDifficulty = (byte)(1 + ((seed + i) % 4));
    return table;
  }

  [Theory]
  [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6)]
  [InlineData(7), InlineData(8), InlineData(9), InlineData(10), InlineData(11), InlineData(12)]
  public async Task TestAMatchGoesAsItHasAlwaysGone(int seed) {
    PacketRegistrar.RegisterAllPackets();
    var match = await BotMatch.OfAsync(TableOf(seed), seed);
    using var news = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach (var move in match.Until(LAST)) {
      foreach (var player in match.Game.Players)
        if (match.NewsFor(player.Id, move) is { } packet) news.AppendData(PacketProtocol.FramePacket(packet));
      match.Session.Record(move.Story, move.Update);
    }

    void Check(string what, ReadOnlySpan<byte> now, string why) =>
      Golden.ShouldBeAsBefore(MATCHES, $"{seed}.{what}", $"turn {match.Game.Turn} {Golden.HashOf(now)}", why);
    Check("snapshot", JsonSerializer.SerializeToUtf8Bytes(match.Game.ToSnapshot()), "the rules have changed, or how a match is saved");
    Check("news", news.GetHashAndReset(), "somebody hears about something else than before");
    Check("recording", Story(match.Session), "whoever watches it again sees another match");
  }

  /// <summary>What a recording says once it's unpacked: how small it gets depends on the computer.</summary>
  private static byte[] Story(GameSession session) {
    var players = session.Game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe });
    var replay = Replay.Read(new MatchReplayPacket {
      GridSize = session.Game.Grid.Size, Players = [.. players], CompressedFrames = session.Recording!
    }).ShouldNotBeNull();
    List<byte> told = [];
    foreach (var frame in replay.Frames) {
      if (frame.ToPacket(1) is { } packet) PacketProtocol.FramePacket(packet, told);
      else frame.Update.Serialize(told);
    }
    return [.. told];
  }

  /// <summary>The same number gives the same map, for whoever writes it down and for everybody who plays the match of the day.</summary>
  [Theory]
  [InlineData(MapType.Continents), InlineData(MapType.Dryland), InlineData(MapType.Lakes)]
  [InlineData(MapType.Archipelago), InlineData(MapType.Pangea), InlineData(MapType.WaterWorld)]
  public async Task TestASeedGivesTheSameMap(MapType map) {
    foreach (var (size, players) in ((uint, int)[])[(11, 2), (13, 5), (16, 4), (18, 9), (24, 16)]) {
      var tribes = Enumerable.Range(0, players).Select(i => (TribeType)(((int)size + (i * 3)) % 16)).ToArray();
      var laid = (await GameManager.LayAsync(BotMatch.Table(map, size, tribes), GameData.LoadEmbedded(), seed: (int)size * 7)).Game;
      var tiles = Enumerable.Range(0, (int)(size * size)).SelectMany(index => BitConverter.GetBytes(laid.Grid[(uint)index].Raw)).ToArray();
      Golden.ShouldBeAsBefore(MAPS, $"{map}.{size}", Golden.HashOf(tiles), "a number that somebody has written down gives another map now");
    }
  }
}
