namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Godot;
using Shouldly;

public class TerrainGenerationNodeTest(Node testScene) : TestClass(testScene) {
  private static async Task WithNodeAsync(Func<TerrainGenerationNode, Task> body, params int[] tribes) {
    var node = new TerrainGenerationNode { GenerateOnReady = false, GridSize = 16, Seed = 42, PlayerTribes = tribes };
    try { await body(node); }
    finally { node.Free(); }
  }

  [Test] public Task TestGenerateMap() => WithNodeAsync(async node => {
    var emitted = false;
    node.MapGenerated += () => emitted = true;
    await node.GenerateMapAsync();
    emitted.ShouldBeTrue();
    node.Grid.ShouldNotBeNull();
    node.CityManager.ShouldNotBeNull();
    node.Players.ShouldNotBeNull().Length.ShouldBe(2);
    node.TribeManager[TribeType.Imperius].ShouldNotBeNull();
    node.CityManager.Cities.Count(i => node.Grid[i].GetCustomData<CityData>().Capital).ShouldBe(2);
  }, (int)TribeType.Imperius, (int)TribeType.Bardur);

  [Test] public Task TestRegenerate() => WithNodeAsync(async node => {
    await node.GenerateMapAsync();
    var firstGrid = node.Grid;
    await node.GenerateMapAsync();
    node.Grid.ShouldNotBeSameAs(firstGrid);
  }, (int)TribeType.Imperius);

  [Test] public Task TestQueuedGeneration() => WithNodeAsync(async node => {
    var generated = 0;
    node.MapGenerated += () => generated++;
    await Task.WhenAll(node.GenerateMapAsync(), node.GenerateMapAsync());
    generated.ShouldBe(2);
  }, (int)TribeType.Imperius);

  [Test] public Task TestInvalidPlayers() => WithNodeAsync(
    node => Should.ThrowAsync<InvalidOperationException>(node.GenerateMapAsync));
  [Test] public Task TestInvalidTribe() => WithNodeAsync(
    node => Should.ThrowAsync<InvalidOperationException>(node.GenerateMapAsync), 40);
}
