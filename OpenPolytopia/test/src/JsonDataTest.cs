namespace OpenPolytopia;

using System;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Data;
using Godot;
using Shouldly;
using FileAccess = Godot.FileAccess;
#if TOOLS
using Data.Editor;
#endif

public class JsonDataTest(Node testScene) : TestClass(testScene) {
  private const string TROOPS = "res://resources/troops.json", TRIBES = "res://resources/tribes.json", TECH_TREE = "res://resources/tech_tree.json";

  private static void WithTempFile(string path, Action body) {
    try { body(); }
    finally { DirAccess.RemoveAbsolute(path); }
  }
  private static void AssertThrows<T>(params Action[] actions) where T : Exception {
    foreach (var action in actions) Should.Throw<T>(action);
  }

  [Test] public void TestHandlesOnlyTheDataFiles() {
    foreach (var (path, cls) in new[] { (TROOPS, nameof(TroopsResource)), (TRIBES, nameof(TribesResource)), (TECH_TREE, nameof(TechTreeResource)) }) {
      JsonData.Handles(path).ShouldBeTrue();
      JsonData.ResourceClassOf(path).ShouldBe(cls);
    }
    foreach (var other in new[] { "res://resources/other.json", "res://project.godot" }) JsonData.Handles(other).ShouldBeFalse();
  }
  [Test] public void TestLoadTroops() {
    var resource = JsonData.Load(TROOPS).ShouldBeOfType<TroopsResource>();
    resource.Troops.Count.ShouldBe(EmbeddedResources.LoadTroops().ShouldNotBeNull().Troops.Count);
    var warrior = resource.Troops.Single(t => t.Type == TroopType.Warrior);
    warrior.MaxHp.ShouldBe(10u);
    warrior.Attack.ShouldBe(2f);
    warrior.Skills.ShouldBe([(int)Skill.Dash, (int)Skill.Fortify]);
  }
  [Test] public void TestLoadTribes() {
    var imperius = JsonData.Load(TRIBES).ShouldBeOfType<TribesResource>().Tribes.Single(t => t.TribeType == TribeType.Imperius);
    imperius.StartingBranch.ShouldBe(BranchType.Organization);
    imperius.StartingStars.ShouldBe(5);
    imperius.FruitRate.ShouldBe(2.0f);
    imperius.AnimalRate.ShouldBe(0.5f);
    imperius.TechOverrides.ShouldBeEmpty();
  }
  [Test] public void TestLoadTechTree() {
    var climbing = JsonData.Load(TECH_TREE).ShouldBeOfType<TechTreeResource>().Branches.Single(b => b.Type == BranchType.Climbing);
    climbing.Nodes.Length.ShouldBe(SubTreeTech.MAX_NODES);
    climbing.Nodes[0].ShouldBe("climbing");
  }
  [Test] public void TestLoadOtherJson() => JsonData.Load("res://resources/other.json").ShouldBeNull();
  [Test] public void TestRoundTrip() {
    JsonData.Serialize(JsonData.Load(TROOPS)!).ShouldBe(EmbeddedResources.Serialize(EmbeddedResources.LoadTroops()!));
    JsonData.Serialize(JsonData.Load(TRIBES)!).ShouldBe(EmbeddedResources.Serialize(EmbeddedResources.LoadTribes()!));
    JsonData.Serialize(JsonData.Load(TECH_TREE)!).ShouldBe(EmbeddedResources.Serialize(EmbeddedResources.LoadTechTree()!));
  }
  [Test] public void TestSerializedFollowsTheSchema() {
    var json = JsonData.Serialize(JsonData.Load(TROOPS)!)!;
    EmbeddedResources.ParseTroops(json).ShouldNotBeNull().Troops.Count.ShouldBe(EmbeddedResources.LoadTroops()!.Troops.Count);
    foreach (var token in new[] { "\"mindBender\"", "\"dash\"" }) json.ShouldContain(token, Case.Sensitive);
    json.ShouldNotContain("\"Dash\"", Case.Sensitive);

    var tribes = JsonData.Serialize(JsonData.Load(TRIBES)!)!;
    tribes.ShouldContain("\"imperius\"", Case.Sensitive);
    foreach (var key in new[] { "\"spawn_rate\"", "\"terrain_rate\"" }) tribes.ShouldContain(key);
    var parsedTribes = EmbeddedResources.ParseTribes(tribes)!.Tribes;
    parsedTribes.Count.ShouldBe(Enum.GetValues<TribeType>().Length);
    foreach (var tribeType in new[] {
      TribeType.XinXi, TribeType.Zebasi, TribeType.Hoodrick,
      TribeType.AiMo, TribeType.Quetzali, TribeType.Yadakk
    }) parsedTribes.ShouldContain(t => t.TribeType == tribeType);
    parsedTribes.Single(t => t.TribeType == TribeType.Imperius).Tribe.TechOverrides.ShouldBeNull();
    foreach (var (tribeType, startingUnit) in new[] {
      (TribeType.Imperius, TroopType.Warrior),
      (TribeType.Oumaji, TroopType.Rider),
      (TribeType.Vengir, TroopType.Swordsman),
      (TribeType.Hoodrick, TroopType.Archer),
      (TribeType.Quetzali, TroopType.Defender)
    }) parsedTribes.Single(t => t.TribeType == tribeType).Tribe.StartingUnit.ShouldBe(startingUnit);
    var elyrion = parsedTribes.Single(t => t.TribeType == TribeType.Elyrion).Tribe;
    elyrion.StartingBranch.ShouldBe(BranchType.Hunting);
    var elyrionOverrides = elyrion.TechOverrides.ShouldNotBeNull();
    elyrionOverrides.Select(o => (o.Replaces, o.Id)).ShouldBe([
      ("hunting", "forest_magic"),
      ("forestry", "sanctuary"),
      ("chivalry", "dragon_taming")
    ]);
    var elyrionTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!).CreateTechTree(elyrion);
    elyrionTree.HasResearched("forest_magic").ShouldBeTrue();
    elyrionTree.CanResearch("sanctuary").ShouldBeTrue();
    elyrionTree.Find("dragon_taming").ShouldNotBeNull();
    elyrionTree.Find("hunting").ShouldBeNull();
    elyrionTree.Find("forestry").ShouldBeNull();
    elyrionTree.Find("chivalry").ShouldBeNull();
  }
  [Test] public void TestTechOverridesAreWritten() {
    var data = new TribeResource {
      TribeType = TribeType.Bardur,
      TechOverrides = [new TechOverrideResource { Replaces = "climbing", Id = "ice_fishing" }]
    }.ToData();
    data.Tribe.TechOverrides.ShouldNotBeNull().Single().Id.ShouldBe("ice_fishing");
    var json = EmbeddedResources.Serialize(new TribesSerializedData { Tribes = [data] });
    json.ShouldContain("\"tech_overrides\"");
    TribesResource.FromData(EmbeddedResources.ParseTribes(json)!).Tribes.Single().TechOverrides.Single().Replaces.ShouldBe("climbing");
  }
  [Test] public void TestEmptyElementsAreRejected() => AssertThrows<InvalidOperationException>(
    () => new TroopsResource { Troops = [null!] }.ToData(),
    () => new TribesResource { Tribes = [null!] }.ToData(),
    () => new TechTreeResource { Branches = [null!] }.ToData(),
    () => new TribeResource { TechOverrides = [null!] }.ToData(),
    () => new TroopResource { Skills = [999] }.ToData());
  [Test] public void TestSkillsAreEnumsInTheInspector() {
    var property = new TroopResource().GetPropertyList().Single(p => p["name"].AsString() == nameof(TroopResource.Skills));
    property["hint"].AsInt32().ShouldBe((int)PropertyHint.TypeString);
    var hint = property["hint_string"].AsString();
    hint.ShouldStartWith($"{(int)Variant.Type.Int}/{(int)PropertyHint.Enum}:");
    hint.ShouldContain(nameof(Skill.Dash));
  }
  [Test] public void TestSave() {
    const string path = "user://troops.json";
    var resource = (TroopsResource)JsonData.Load(TROOPS)!;
    resource.Troops[0].MaxHp = 42;
    JsonData.Save(resource, path);
    WithTempFile(path, () => {
      using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Read)) file.GetAsText().ShouldEndWith("\n");
      var back = (TroopsResource)JsonData.Load(path)!;
      back.Troops[0].MaxHp.ShouldBe(42u);
      JsonData.Serialize(back).ShouldBe(JsonData.Serialize(resource));
    });
  }
  [Test] public void TestSaveWithTheWrongName() => AssertThrows<ArgumentException>(
    () => JsonData.Save(new TroopsResource(), "user://tribes.json"),
    () => JsonData.Save(new TroopsResource(), "user://troops.tres"),
    () => JsonData.Save(new Resource(), "user://troops.json"));

#if TOOLS
  [Test] public void TestLoader() {
    var loader = new JsonDataLoader();
    loader._GetRecognizedExtensions().ShouldBe(["json"]);
    foreach (var (path, type, expected) in new[] {
      (TROOPS, "", true), (TROOPS, nameof(Resource), true),
      (TROOPS, nameof(PackedScene), false), ("res://resources/other.json", "", false)
    }) loader._RecognizePath(path, type).ShouldBe(expected);
    loader._GetResourceType(TROOPS).ShouldBe(nameof(Resource));
    loader._GetResourceType("res://resources/other.json").ShouldBe("");
    loader._GetResourceScriptClass(TRIBES).ShouldBe(nameof(TribesResource));
    loader._GetResourceUid(TROOPS).ShouldBe(ResourceUid.InvalidId);
    loader._Load(TECH_TREE, TECH_TREE, false, 0).As<GodotObject>().ShouldBeOfType<TechTreeResource>();
    loader._Load("res://resources/missing.json", "", false, 0).AsInt32().ShouldBe((int)Error.FileUnrecognized);
  }
  [Test] public void TestSaver() {
    const string path = "user://tribes.json";
    var saver = new JsonDataSaver();
    var resource = (TribesResource)JsonData.Load(TRIBES)!;
    saver._Recognize(resource).ShouldBeTrue();
    saver._Recognize(new Resource()).ShouldBeFalse();
    saver._GetRecognizedExtensions(resource).ShouldBe(["json"]);
    saver._GetRecognizedExtensions(new Resource()).ShouldBeEmpty();
    foreach (var (p, expected) in new[] { (path, true), ("user://backup.json", true), ("user://troops.json", false), ("user://tribes.tres", false) })
      saver._RecognizePath(resource, p).ShouldBe(expected);
    saver._Save(resource, path, 0).ShouldBe(Error.Ok);
    WithTempFile(path, () => JsonData.Load(path).ShouldBeOfType<TribesResource>());
    saver._Save(new TribesResource { Tribes = [null!] }, path, 0).ShouldBe(Error.CantCreate);
    FileAccess.FileExists(path).ShouldBeFalse();
  }
#endif
}
