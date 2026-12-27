namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>What people on the same side get to see and hear, and the others don't.</summary>
public class TeamsServerTest {
  private const uint WORLD_SIZE = TestGames.WORLD_SIZE;

  [Fact]
  public async Task TestTeamsShareTheirSightButNotACloak() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("fog_one");
    using var p2 = await server.RegisterAsync("fog_two");
    using var p3 = await server.RegisterAsync("fog_three");

    var gameId = await TestGames.StartMatchAsync([p1, p2, p3], new() { MapSeed = 2025 }, teams: [1, 1, 2]);

    var s1 = await p1.GetStateAsync(gameId);
    var s2 = await p2.GetStateAsync(gameId);
    var s3 = await p3.GetStateAsync(gameId);

    s1.FogEnabled.ShouldBeTrue();
    s1.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);
    s2.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);
    s3.Players.Select(p => p.TeamId).ShouldBe([(byte)1, (byte)1, (byte)2]);

    // Teammates share identical fog masks and can see each other's starting positions.
    s1.FogMask.ShouldBe(s2.FogMask);
    var p1Start = s1.TroopsOf(1u).First();
    var p2Start = s2.TroopsOf(2u).First();
    var p3Start = s3.TroopsOf(3u).First();
    var p1Idx = (uint)((p1Start.Y * (int)WORLD_SIZE) + p1Start.X);
    var p2Idx = (uint)((p2Start.Y * (int)WORLD_SIZE) + p2Start.X);
    var p3Idx = (uint)((p3Start.Y * (int)WORLD_SIZE) + p3Start.X);

    s1.IsTileExplored(p2Idx).ShouldBeTrue();
    s2.IsTileExplored(p1Idx).ShouldBeTrue();
    s1.TroopAt(p2Start).Player.ShouldBe(2u);
    s2.TroopAt(p1Start).Player.ShouldBe(1u);

    // Enemy team 2 does not share team 1's fog.
    s3.FogMask.ShouldNotBe(s1.FogMask);
    var hiddenFromP3 = Enumerable.Range(0, (int)(WORLD_SIZE * WORLD_SIZE))
      .Select(i => (uint)i)
      .FirstOrDefault(i => s1.IsTileExplored(i) && !s3.IsTileExplored(i), uint.MaxValue);
    hiddenFromP3.ShouldNotBe(uint.MaxValue);
    s3.IsTileExplored(p3Idx).ShouldBeTrue();

    // Direct GameSession Cloak stealth masking check (BuildState + FilterUpdateFor).
    var gameManager = new GameManager();
    var session = await gameManager.CreateGameAsync(new LobbyData {
      Id = 42,
      MaxPlayers = 3,
      WorldSize = WORLD_SIZE,
      FogEnabled = true,
      Players = [
        new() { PlayerId = 10, Name = "One", Tribe = 0, TeamId = 1 },
        new() { PlayerId = 11, Name = "Two", Tribe = 0, TeamId = 1 },
        new() { PlayerId = 12, Name = "Three", Tribe = 0, TeamId = 2 }
      ]
    }, Field.Data, seed: 4096);

    var team1Units = session.Game.Troops.Troops()
      .Where(e => e.Troop.Player is 1u or 2u)
      .Select(e => session.Game.Grid.IndexToGridPosition(e.Index))
      .ToList();

    // Choose three horizontal tiles far (>2 Chebyshev) from all existing team 1 units.
    Vector2I cloakPos = default;
    Vector2I nearPos = default;
    Vector2I farPos = default;
    var foundTriple = false;
    for (var y = 0; y < (int)WORLD_SIZE && !foundTriple; y++) {
      for (var x = 0; x < (int)WORLD_SIZE - 2 && !foundTriple; x++) {
        var c = new Vector2I(x, y);
        var n = new Vector2I(x + 1, y);
        var f = new Vector2I(x + 2, y);
        if (session.Game.Troops[c].IsValid() || session.Game.Troops[n].IsValid() || session.Game.Troops[f].IsValid())
          continue;
        if (team1Units.Any(u => Math.Max(Math.Abs(u.X - c.X), Math.Abs(u.Y - c.Y)) <= 2))
          continue;
        if (team1Units.Any(u => Math.Max(Math.Abs(u.X - n.X), Math.Abs(u.Y - n.Y)) <= 1))
          continue;
        cloakPos = c;
        nearPos = n;
        farPos = f;
        foundTriple = true;
      }
    }
    foundTriple.ShouldBeTrue();

    // Normalize the three tiles to empty Field terrain and mark them explored by player 1.
    foreach (var pos in new[] { cloakPos, nearPos, farPos }) {
      session.Game.Grid.ModifyTile(pos, (ref Tile t) => {
        t.Kind = TileKind.Field;
        t.Modifier = 0;
        t.Building = 0;
        t.Ruin = false;
      });
      session.Game.Players[0].ExploredTiles.Add(session.Game.Grid.GridPositionToIndex(pos));
    }

    var cloakIdx = session.Game.Grid.GridPositionToIndex(cloakPos);
    session.Game.Players[2].ExploredTiles.Add(cloakIdx);
    session.Game.Troops.SpawnTroop(cloakPos, 3u, 0u, TroopType.Cloak);
    session.Game.Troops.SpawnTroop(farPos, 1u, 0u, TroopType.Warrior);
    session.TakeUpdate();

    // Far (>2 tiles from team 1): masked for both player 1 and teammate player 2, visible to owner player 3.
    var p1Hidden = session.BuildState(1);
    var p2Hidden = session.BuildState(2);
    var p3Owner = session.BuildState(3);
    p1Hidden.Troops[cloakIdx].ShouldBe(0u);
    p2Hidden.Troops[cloakIdx].ShouldBe(0u);
    var ownerCloak = new TroopData { Raw = p3Owner.Troops[cloakIdx] };
    ownerCloak.IsValid().ShouldBeTrue();
    ownerCloak.Type.ShouldBe(TroopType.Cloak);

    // Move friendly unit adjacent (distance 1) to enemy Cloak -> revealed in FilterUpdateFor and BuildState.
    session.Game.MoveTroop(1, farPos, nearPos).ShouldBe(GameActionResult.Ok);
    var revealUpdate = session.FilterUpdateFor(1, session.TakeUpdate());
    revealUpdate.Tiles.ShouldContain(t => t.Index == cloakIdx && new TroopData { Raw = t.Troop }.Type == TroopType.Cloak);
    new TroopData { Raw = session.BuildState(1).Troops[cloakIdx] }.Type.ShouldBe(TroopType.Cloak);

    // Move friendly unit back away (distance 2) -> re-masked back to 0u in FilterUpdateFor.
    session.Game.Troops.ModifyTroop(nearPos, (ref TroopData d) => d.Moved = false);
    session.Game.MoveTroop(1, nearPos, farPos).ShouldBe(GameActionResult.Ok);
    var hideUpdate = session.FilterUpdateFor(1, session.TakeUpdate());
    hideUpdate.Tiles.ShouldContain(t => t.Index == cloakIdx && t.Troop == 0u);
    session.BuildState(1).Troops[cloakIdx].ShouldBe(0u);
  }

  /// <summary>Without clouds everybody can see the tile: that's not a reason to tell the others where one is going.</summary>
  [Fact]
  public async Task TestPointingAtATileIsOnlyForTheTeam() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("finger_one");
    using var p2 = await server.RegisterAsync("finger_two");
    using var p3 = await server.RegisterAsync("finger_three");
    var gameId = await TestGames.StartMatchAsync([p1, p2, p3], new() { MapSeed = 7777, FogEnabled = false }, teams: [1, 1, 2]);
    var target = (await p3.GetStateAsync(gameId)).TroopsOf(3u).First();

    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = target, PingKind = 1 });
    await p1.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == target);
    await p2.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == target);
    await p3.SendAsync(new MapPingPacket { GameId = gameId, Tile = target, PingKind = 2 });
    // The first one that arrives is their own.
    (await p3.ExpectAsync<MapPingPacket>(p => p.GameId == gameId)).SenderId.ShouldBe(3u);
    await p1.ShouldNotHearAsync<MapPingPacket>(gameId, p => p.GameId == gameId);
  }

  [Fact]
  public async Task TestNobodyPointsIntoTheFog() {
    await using var server = await TestServer.StartTempAsync();
    using var p1 = await server.RegisterAsync("ping_one");
    using var p2 = await server.RegisterAsync("ping_two");
    using var p3 = await server.RegisterAsync("ping_three");

    var gameId = await TestGames.StartMatchAsync([p1, p2, p3], new() { MapSeed = 7777 }, teams: [1, 1, 2]);

    var s1 = await p1.GetStateAsync(gameId);
    var s2 = await p2.GetStateAsync(gameId);
    var s3 = await p3.GetStateAsync(gameId);

    var p1Cap = s1.TroopsOf(1u).First();
    var p2Cap = s2.TroopsOf(2u).First();
    var p3Cap = s3.TroopsOf(3u).First();
    var p2CapIdx = (uint)((p2Cap.Y * (int)WORLD_SIZE) + p2Cap.X);
    var p3CapIdx = (uint)((p3Cap.Y * (int)WORLD_SIZE) + p3Cap.X);

    // Verify fixture prerequisites: team 1 sees P2's capital but not P3's; P3 does not see P2's.
    s1.IsTileExplored(p3CapIdx).ShouldBeFalse();
    s2.IsTileExplored(p3CapIdx).ShouldBeFalse();
    s1.IsTileExplored(p2CapIdx).ShouldBeTrue();
    s3.IsTileExplored(p2CapIdx).ShouldBeFalse();
    s1.IsTileExplored((uint)((p1Cap.Y * (int)WORLD_SIZE) + p1Cap.X)).ShouldBeTrue();

    // Ping on P3's unexplored capital must be dropped for everyone.
    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = p3Cap, PingKind = 1 });
    await p1.ShouldNotHearAsync<MapPingPacket>(gameId, p => p.Tile == p3Cap);
    await p2.ShouldNotHearAsync<MapPingPacket>(gameId, p => p.Tile == p3Cap);
    await p3.ShouldNotHearAsync<MapPingPacket>(gameId, p => p.Tile == p3Cap);

    // Ping on P2's capital (visible to P1 via shared team fog) reaches P1 and P2, not P3.
    await p1.SendAsync(new MapPingPacket { GameId = gameId, Tile = p2Cap, PingKind = 2 });
    var p1Ping = await p1.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p2Cap);
    var p2Ping = await p2.ExpectAsync<MapPingPacket>(p => p.GameId == gameId && p.Tile == p2Cap);
    p1Ping.SenderId.ShouldBe(1u);
    p1Ping.PingKind.ShouldBe(2u);
    p2Ping.SenderId.ShouldBe(1u);
    p2Ping.PingKind.ShouldBe(2u);
    await p3.ShouldNotHearAsync<MapPingPacket>(gameId, p => p.Tile == p2Cap);
  }
}
