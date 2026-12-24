namespace OpenPolytopia;

using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.Unicode;
using Common;
using Shouldly;

public class TechTreeTest {
  private static readonly JsonSerializerOptions _techTreeOptions = JsonOpts(TechTreeGenerationContext.Default);
  private static readonly JsonSerializerOptions _tribeOptions = JsonOpts(TribeGenerationContext.Default);
  private readonly TechTreeDefinition _definition = TechTreeDefinition.FromSerializedData(LoadRaw());

  private static JsonSerializerOptions JsonOpts(IJsonTypeInfoResolver resolver) => new() {
    Encoder = JavaScriptEncoder.Create(UnicodeRanges.All), TypeInfoResolver = resolver, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
  };

  private static TechTreeSerializedData LoadRaw() => EmbeddedResources.LoadTechTree().ShouldNotBeNull();

  private static Tribe MakeTribe(BranchType branch = BranchType.Climbing, TechOverride[]? overrides = null) => new() {
    StartingBranch = branch, StartingStars = 5, TechOverrides = overrides is null ? [] : [.. overrides],
    SpawnRate = new() { FruitRate = 1f, CropRate = 1f, AnimalRate = 1f, FishRate = 1f, MineralRate = 1f },
    TerrainRate = new() { ForestRate = 1f, MountainRate = 1f, WaterRate = 1f }
  };

  [Fact]
  public void TestDefaultTreeTiersAndOperations() {
    (_definition[BranchType.Climbing].Count, _definition[BranchType.Climbing][0], _definition[BranchType.Organization][4])
      .ShouldBe((SubTreeTech.MAX_NODES, "climbing", "diplomacy"));

    var techTree = _definition.CreateTechTree();
    var climbing = techTree[BranchType.Climbing];
    climbing.HasResearched("climbing").ShouldBeFalse();
    (climbing.Research("climbing"), climbing.HasResearched("climbing")).ShouldBe((true, true));
    (climbing.Research("swimming"), climbing.HasResearched("swimming")).ShouldBe((false, false));
    Should.Throw<ArgumentOutOfRangeException>(() => techTree[(BranchType)42]);

    (string Id, uint Cities, uint? Cost)[] costs = [
      ("climbing", 1, 5u), ("climbing", 2, 6u), ("mining", 2, 8u), ("smithery", 2, 10u), ("swimming", 2, null)
    ];
    foreach (var (id, cities, cost) in costs) {
      climbing.ComputeCost(id, cities).ShouldBe(cost);
    }

    uint[] expectedTiers = [0, 1, 1, 2, 2];
    int[] expectedParents = [-1, 0, 0, 1, 2];
    climbing.Nodes.Count.ShouldBe(SubTreeTech.MAX_NODES);
    for (var i = 0; i < SubTreeTech.MAX_NODES; i++) {
      (SubTreeTech.TierOf(i), SubTreeTech.ParentOf(i), climbing.Nodes[i].Tier)
        .ShouldBe((expectedTiers[i], expectedParents[i], expectedTiers[i]));
    }
    Should.Throw<ArgumentOutOfRangeException>(() => SubTreeTech.TierOf(SubTreeTech.MAX_NODES));
    Should.Throw<ArgumentOutOfRangeException>(() => SubTreeTech.ParentOf(SubTreeTech.MAX_NODES));
    _definition.CreateTechTree()[BranchType.Climbing].HasResearched("climbing").ShouldBeFalse();

    var branch = _definition.CreateTechTree()[BranchType.Climbing];
    branch.CanResearch("mining").ShouldBeFalse();
    branch.Research("climbing");
    branch.CanResearch("mining").ShouldBeTrue();
    branch.Research("meditation");
    branch.CanResearch("smithery").ShouldBeFalse();
    branch.Research("mining");
    branch.CanResearch("smithery").ShouldBeTrue();

    var tree = _definition.CreateTechTree();
    (tree.Find("mining")?.Id, tree.Find("swimming")?.Id).ShouldBe(("mining", (string?)null));
    (tree.HasResearched("sailing"), tree.CanResearch("sailing")).ShouldBe((false, false));
    (tree.Research("fishing"), tree.CanResearch("sailing")).ShouldBe((true, true));
    (tree.Research("sailing"), tree.HasResearched("sailing")).ShouldBe((true, true));
    (tree.ComputeCost("sailing", 2), tree.ComputeCost("swimming", 2), tree.Research("swimming")).ShouldBe(((uint?)8u, (uint?)null, false));
  }

  [Fact]
  public void TestValidationAndSerializedMutations() {
    string[][] badNodes = [
      ["climbing"], ["climbing", "mining", "meditation", "smithery", ""],
      ["climbing", "mining", "meditation", "smithery", null!],
      ["climbing", "climbing", "meditation", "smithery", "philosophy"]
    ];
    foreach (var nodes in badNodes) {
      Should.Throw<ArgumentException>(() => new SubTreeTech(nodes));
    }

    Action[] nullCalls = [
      () => TechTreeDefinition.FromSerializedData(null!), () => _definition.Override(null!),
      () => _ = new SubTreeTech(null!), () => _ = new TechTree(null!)
    ];
    foreach (var call in nullCalls) {
      Should.Throw<ArgumentNullException>(call);
    }

    Action<TechTreeSerializedData>[] mutations = [
      d => d.Branches.RemoveAt(0),
      d => d.Branches.Add(new BranchSerializedData { Type = (BranchType)42, Nodes = ["a", "b", "c", "d", "e"] }),
      d => d.Branches[0].Nodes[1] = null!, d => d.Branches.Add(d.Branches[0]),
      d => d.Branches[0].Nodes.RemoveAt(0), d => d.Branches[1].Nodes[0] = d.Branches[0].Nodes[0]
    ];
    foreach (var mutate in mutations) {
      var data = LoadRaw();
      mutate(data);
      Should.Throw<ArgumentException>(() => TechTreeDefinition.FromSerializedData(data));
    }

    var jsonData = JsonSerializer.Deserialize<TechTreeSerializedData>(
      """{"branches": [{"type": 42, "nodes": ["a", "b", "c", "d", "e"]}]}""", _techTreeOptions).ShouldNotBeNull();
    jsonData.Branches[0].Type.ShouldBe((BranchType)42);
    Should.Throw<ArgumentException>(() => TechTreeDefinition.FromSerializedData(jsonData));
  }

  [Theory]
  [InlineData("""{"branches": null}""")]
  [InlineData("""{"branches": [{"type": "climbing", "nodes": null}]}""")]
  [InlineData("""{"branches": [null]}""")]
  public void TestNullTreeFromJson(string json) =>
    Should.Throw<ArgumentNullException>(() =>
      TechTreeDefinition.FromSerializedData(JsonSerializer.Deserialize<TechTreeSerializedData>(json, _techTreeOptions).ShouldNotBeNull()));

  [Fact]
  public void TestOverridesAndTribes() {
    var overridden = _definition.Override([new TechOverride { Replaces = "fishing", Id = "free_diving" }]);
    (overridden[BranchType.Fishing].Count, overridden[BranchType.Fishing][0], overridden[BranchType.Fishing][1])
      .ShouldBe((SubTreeTech.MAX_NODES, "free_diving", "sailing"));
    overridden.CreateTechTree()[BranchType.Fishing].ComputeCost("free_diving", 2).ShouldBe(6u);
    _definition[BranchType.Fishing][0].ShouldBe("fishing");

    var chained = _definition.Override([
      new TechOverride { Replaces = "fishing", Id = "free_diving" },
      new TechOverride { Replaces = "free_diving", Id = "deep_diving" }
    ]);
    chained[BranchType.Fishing][0].ShouldBe("deep_diving");
    Should.Throw<ArgumentNullException>(() => _definition.Override([null!]));

    var tree = _definition.CreateTechTree(MakeTribe());
    tree.ResearchedIds().ShouldBe(["climbing"]);
    (tree[BranchType.Climbing].HasResearched("climbing"), tree[BranchType.Climbing].HasResearched("mining")).ShouldBe((true, false));

    var overriddenTree = _definition.CreateTechTree(MakeTribe(BranchType.Fishing, [new TechOverride { Replaces = "fishing", Id = "free_diving" }]));
    (overriddenTree[BranchType.Fishing].HasResearched("free_diving"), overriddenTree[BranchType.Fishing].HasResearched("fishing")).ShouldBe((true, false));

    Should.Throw<ArgumentException>(() => new TribeManager().RegisterTribe(TribeType.Imperius, MakeTribe((BranchType)42)));
    var manager = new TribeManager();
    var tribe = MakeTribe();
    manager.RegisterTribe(TribeType.Imperius, tribe);
    Should.Throw<ArgumentException>(() => manager.RegisterTribe(TribeType.Imperius, tribe));
    Should.Throw<ArgumentNullException>(() => manager.RegisterTribe(TribeType.Imperius, null!));
    Should.Throw<ArgumentNullException>(() => manager.RegisterTribes(null!));

    var data = new BranchSerializedData { Type = BranchType.Climbing, Nodes = [.. _definition[BranchType.Climbing]] };
    JsonSerializer.Serialize(data, _techTreeOptions).ShouldContain("\"climbing\"", Case.Sensitive);
    JsonSerializer.Deserialize<BranchSerializedData>("""{"type": "climbing", "nodes": []}""", _techTreeOptions)
      .ShouldNotBeNull().Type.ShouldBe(BranchType.Climbing);

    var resManager = new TribeManager();
    resManager.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    foreach (var (type, t) in resManager.Tribes) {
      var start = _definition.CreateTechTree(t);
      if (t.StartingBranch is not { } branch) {
        start.ResearchedIds().ShouldBeEmpty(type.ToString());
        continue;
      }
      start.ResearchedIds().ShouldHaveSingleItem($"{type} doesn't start with one technology");
      start.Unlocks(t.StartingTech ?? _definition[branch][0]).ShouldBeTrue(type.ToString());
    }
    var imperius = resManager[TribeType.Imperius].ShouldNotBeNull();
    imperius.StartingBranch.ShouldBe(BranchType.Organization);
    _definition.CreateTechTree(imperius)[BranchType.Organization].HasResearched("organization").ShouldBeTrue();

    // Who starts further down the branch can climb back to what comes before, and pays for it like anybody else.
    var vengir = _definition.CreateTechTree(resManager[TribeType.Vengir]);
    (vengir.Unlocks(TechIds.SMITHERY), vengir.HasResearched("mining"), vengir.CanResearch("mining"), vengir.CanResearch(TechIds.CLIMBING))
      .ShouldBe((true, false, true, true));
    vengir.Research("mining").ShouldBeTrue();
    Should.Throw<ArgumentException>(() => _definition.CreateTechTree(new Tribe {
      StartingBranch = BranchType.Climbing, StartingTech = "fishing", StartingStars = 5, SpawnRate = tribe.SpawnRate, TerrainRate = tribe.TerrainRate
    }));
  }

  [Theory]
  [InlineData("swimming", "free_diving")]
  [InlineData("fishing", "mining")]
  [InlineData("fishing", "")]
  [InlineData("fishing", null)]
  [InlineData("", "free_diving")]
  [InlineData(null, "free_diving")]
  public void TestInvalidOverrides(string? replaces, string? id) =>
    Should.Throw<ArgumentException>(() => _definition.Override([new TechOverride { Replaces = replaces!, Id = id! }]));

  [Theory]
  [InlineData("""{"tribes": null}""")]
  [InlineData("""{"tribes": [null]}""")]
  [InlineData("""{"tribes": [{"tribe_type": "imperius", "tribe": null}]}""")]
  public void TestNullTribeFromJson(string json) =>
    Should.Throw<ArgumentNullException>(() =>
      new TribeManager().RegisterTribes(JsonSerializer.Deserialize<TribesSerializedData>(json, _tribeOptions).ShouldNotBeNull()));
}
