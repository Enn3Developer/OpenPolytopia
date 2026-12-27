namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;
using static Nodes;

/// <summary>Somebody watches a match from before 0.4.0. Its recording only knows whose land was whose, every three turns.</summary>
public class ReplayOverlayTest(Node testScene) : TestClass(testScene) {
  private const int SIZE = 11, PICTURES = 6;

  private static MatchReplayPacket OldRecording() {
    (Vector2I At, byte Owner)[] capitals = [(new(2, 2), 1), (new(8, 2), 2), (new(2, 8), 3), (new(8, 8), 4)];
    var land = new byte[SIZE * SIZE];
    Array.Fill(land, (byte)TileKind.Field);
    for (var i = 0; i < SIZE; i++) land[(5 * SIZE) + i] = land[(i * SIZE) + 5] = (byte)TileKind.Water;
    foreach (var (at, _) in capitals) land[(at.Y * SIZE) + at.X] = (byte)TileKind.Village;

    using var pictures = new MemoryStream();
    using (var gzip = new GZipStream(pictures, CompressionLevel.Fastest, leaveOpen: true)) {
      using var writer = new BinaryWriter(gzip);
      writer.Write((uint)PICTURES);
      for (var picture = 0; picture < PICTURES; picture++) {
        writer.Write((uint)((picture * 3) + 1));
        var owners = new byte[SIZE * SIZE];
        for (var i = 0; i < owners.Length; i++) {
          var at = new Vector2I(i % SIZE, i / SIZE);
          foreach (var (city, owner) in capitals) {
            if (BoardSpace.Distance(at, city) > Math.Min(4, picture + 1)) continue;
            // Five bits for whose it is, and three for how large the city is.
            owners[i] = (byte)(owner | ((at == city ? Math.Min(5, picture + 1) : 0) << 5));
          }
        }
        writer.Write(owners);
        foreach (var (_, owner) in capitals) writer.Write(400 + (picture * (250 + (owner * 30))));
      }
    }
    TribeType[] tribes = [TribeType.Polaris, TribeType.Aquarion, TribeType.Cymanti, TribeType.Elyrion];
    return new MatchReplayPacket {
      Result = GameActionResult.Ok, GameId = 9042, GridSize = SIZE, StaticTerrain = land, CompressedFrames = pictures.ToArray(),
      Players = [.. tribes.Select((tribe, i) => new ReplayPlayerMeta { PlayerId = (uint)i + 1, Name = $"{tribe}", Tribe = (uint)tribe, TeamId = (byte)(1 + (i / 2)) })]
    };
  }

  private void WithReplay(MatchReplayPacket recording, Action<ReplayOverlay, List<bool>> test) {
    var replay = new ReplayOverlay();
    TestScene.AddChild(replay);
    var toggled = new List<bool>();
    replay.OnToggled += toggled.Add;
    try {
      replay.Open(recording);
      test(replay, toggled);
    }
    finally { replay.QueueFree(); }
  }

  [Test]
  public void TestAnOldMatchCanBeWatched() => WithReplay(OldRecording(), (replay, toggled) => {
    (replay.Visible, toggled.Count).ShouldBe((true, 1));
    All<BoardRenderer>(replay).Count.ShouldBe(1, "It plays on a board of its own");
    void Says(int turn) => All<Label>(replay).Select(label => label.Text).ShouldContain($"Turn {turn} of 16");
    Button About(string what) => All<Button>(replay).Single(button => button.TooltipText.StartsWith(what, StringComparison.Ordinal));
    var (play, next, previous) = (About("Pause"), About("Next turn"), About("Previous turn"));
    Says(1);
    play.TooltipText.ShouldBe("Pause (Space)");
    Press(play);
    play.TooltipText.ShouldBe("Play (Space)");

    var speed = All<Button>(replay).Single(button => button.Text == "1×");
    foreach (var faster in (string[])["2×", "4×", "8×", "16×", "1×"]) {
      Press(speed);
      speed.Text.ShouldBe(faster);
    }

    for (var i = 0; i < 3; i++) Press(next);
    replay._Process(0.02);
    Says(10);
    Press(previous);
    replay._Process(0.02);
    Says(7);
    Press(play);
    for (var i = 0; i < 200; i++) replay._Process(0.05);
    Says(16);
    play.TooltipText.ShouldBe("Watch again (Space)");

    Press(All<Button>(replay).Single(button => button.Text == "Close"));
    (replay.Visible, toggled.Count).ShouldBe((false, 2));
  });

  [Test]
  public void TestWhatNobodyCanReadIsNoMatch() {
    var broken = OldRecording();
    broken.CompressedFrames = [0x00, 0x01, 0x02];
    WithReplay(broken, (replay, _) => {
      All<Label>(replay).Single(label => label.Text == "This match wasn't recorded").Visible.ShouldBeTrue();
      replay.Close();
      replay.Visible.ShouldBeFalse();
    });
  }
}
