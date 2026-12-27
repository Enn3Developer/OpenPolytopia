namespace OpenPolytopia;

using System.Buffers.Binary;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What comes over the wire can be anything. Nobody has to understand it, but it may not hurt anybody either.</summary>
public class NonsenseTest {
  /// <summary>No packet that small has a reason to ask for more than this.</summary>
  private const long ENOUGH_MEMORY = 256 * 1024;

  public NonsenseTest() => PacketRegistrar.RegisterAllPackets();

  [Fact]
  public async Task TestABrokenFrameIsOnlyEverAProtocolViolation() {
    var rng = new Random(7);
    for (var id = 0u; id < 1000; id++) {
      if (PacketRegistrar.CreatePacket(id) is not { } packet) continue;
      var whole = PacketProtocol.FramePacket(Filler.Fill(packet))[8..];
      for (var i = 0; i < 120; i++) {
        var payload = i % 2 == 0 ? Noise(rng) : Scratched(rng, whole);
        var before = GC.GetAllocatedBytesForCurrentThread();
        try { await PacketProtocol.ReadPacketAsync(new MemoryStream(Frame(id, payload))); }
        catch (Common.Network.ProtocolViolationException) { }
        catch (Exception e) { Assert.Fail($"{packet.GetType().Name} from {Convert.ToHexString(payload)}: {e}"); }
        (GC.GetAllocatedBytesForCurrentThread() - before)
          .ShouldBeLessThan(ENOUGH_MEMORY, $"{packet.GetType().Name} from {Convert.ToHexString(payload)}");
      }
    }
  }

  private static byte[] Frame(uint id, byte[] payload) {
    var frame = new byte[payload.Length + 8];
    BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)payload.Length + 4);
    BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(4), id);
    payload.CopyTo(frame, 8);
    return frame;
  }

  /// <summary>Mostly small numbers: where a length is expected they do more harm than large ones.</summary>
  private static byte[] Noise(Random rng) {
    var noise = new byte[rng.Next(4) == 0 ? rng.Next(2000) : rng.Next(60)];
    for (var i = 0; i < noise.Length; i++) {
      noise[i] = rng.Next(12) switch { 0 => 255, 1 or 2 => (byte)rng.Next(20), 3 or 4 => (byte)rng.Next(256), _ => 0 };
    }
    return noise;
  }

  /// <summary>Something real that has been on the road for too long.</summary>
  private static byte[] Scratched(Random rng, byte[] whole) {
    if (whole.Length == 0) return [1];
    var scratched = whole.ToArray();
    for (var i = 0; i < 3; i++) scratched[rng.Next(scratched.Length)] = (byte)rng.Next(256);
    return rng.Next(3) == 0 ? scratched[..rng.Next(scratched.Length)] : scratched;
  }

  // Orders --------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// Somebody orders whatever they like in the middle of a match: places far away, units that don't exist, on turns of others.
  /// </summary>
  [Theory]
  [InlineData(1, MapType.Continents, TribeType.Bardur, TribeType.Cymanti, TribeType.Elyrion)]
  [InlineData(2, MapType.Archipelago, TribeType.Aquarion, TribeType.Kickoo)]
  [InlineData(3, MapType.Lakes, TribeType.Polaris, TribeType.Luxidoor, TribeType.Vengir, TribeType.AiMo)]
  public async Task TestOrdersWithoutSenseAreRefused(int seed, MapType map, params TribeType[] tribes) {
    var table = BotMatch.Table(map, 12, tribes);
    table.House = seed == 3 ? House.ALL : HouseRules.None;
    var match = await BotMatch.OfAsync(table, seed);
    var (rng, refused) = (new Random(seed), 0);
    foreach (var _ in match.Until(16)) {
      for (var i = 0; i < 12 && !match.Game.Over; i++) {
        var (what, order) = AnyOrder(rng, match.Game);
        try { if (order() != GameActionResult.Ok) refused++; }
        catch (Exception e) { Assert.Fail($"{what}, turn {match.Game.Turn}: {e}"); }
      }
    }
    refused.ShouldBeGreaterThan(1000);
  }

  private static (string What, Func<GameActionResult> Order) AnyOrder(Random rng, Game game) {
    var size = (int)game.Grid.Size;
    Vector2I Somewhere() => rng.Next(12) switch {
      0 => new(int.MinValue, 3),
      1 => new(int.MaxValue, int.MaxValue),
      2 => new(-1, 0),
      3 => new(size, size - 1),
      _ => new(rng.Next(size), rng.Next(size))
    };
    Vector2I Mine() => game.Troops.Troops().Where(unit => unit.Troop.Player == (uint)game.CurrentPlayer)
      .Select(unit => game.Grid.IndexToGridPosition(unit.Index)).OrderBy(_ => rng.Next()).Append(Somewhere()).First();
    var (who, from, to, number) = (rng.Next(10) == 0 ? rng.Next(-1, 9) : game.CurrentPlayer, Mine(), Somewhere(), rng.Next(-2, 80));
    return rng.Next(9) switch {
      0 => ($"{who} moves {from} to {to}", () => game.MoveTroop(who, from, to)),
      1 => ($"{who} attacks {to} from {from}", () => game.Attack(who, from, to).Result),
      2 => ($"{who} trains {number} in {to}", () => game.TrainTroop(who, to, (TroopType)number)),
      3 => ($"{who} learns nothing", () => game.ResearchTech(who, number % 2 == 0 ? "" : "\0")),
      4 => ($"{who} builds {number} at {to}", () => game.Build(who, to, (BuildingType)number).Result),
      5 => ($"{who} captures {from}", () => game.Capture(who, from).Result),
      6 => ($"{who} chooses {number} in {to}", () => game.ChooseCityReward(who, to, (uint)number)),
      7 => ($"{who} does {number} at {from}", () => game.PerformTileAction(who, from, (TileActionKind)number)),
      _ => ($"{who} tells {number} that {to.X}", () => game.PerformDiplomacyAction(who, number % 9, (DiplomacyAction)(to.X % 9))),
    };
  }
}
