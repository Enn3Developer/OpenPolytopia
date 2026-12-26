namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>The special editions: who is in them, the boxes that they come in, and the drawer with the riddles.</summary>
public class EditionsTest(Node testScene) : TestClass(testScene) {
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
  private const float FRAME = 1f / 60f;
  private static readonly TribeType[] _tribes = Enum.GetValues<TribeType>();
  private readonly ModelLibrary _models = new();

  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static T Field<T>(object of, string name) => (T)of.GetType().GetField(name, ANY)!.GetValue(of)!;

  // Who is in there ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>Everybody that a tribe can have, as the files are called. Those of the ground and the ones that explore count too.</summary>
  private static List<string> CastOf(TribeType tribe) {
    var troops = Almanac.Shared.Troops;
    var bodies = Enum.GetValues<TroopType>().Where(type => troops.IsRegistered(type) && troops.BelongsTo(tribe, type)).Select(type => ModelLibrary.UnitFile(type)).Append("units/explorer");
    // Its rings and its tail are pieces of their own.
    return [.. tribe == TribeType.Cymanti ? bodies.Concat(["units/link", "units/tail"]) : bodies];
  }

  [Test]
  public void TestEveryBoxHasAWholeCastInIt() {
    var missing = new List<string>();
    foreach (var tribe in _tribes) {
      var (usual, special, file) = ((Edition)tribe, new Edition(tribe, true), ModelLibrary.TribeFile(tribe));
      (usual.File, special.File).ShouldBe((file, file + "_special"));
      missing.AddRange(((string[])[$"heads/{special.File}", $"cities/{special.File}_hall", $"cities/{special.File}_house"]).Where(model => !ResourceLoader.Exists($"res://assets/models/{model}.glb")));
      var cast = CastOf(tribe);
      cast.Count.ShouldBeGreaterThan(17, $"{tribe}");
      foreach (var body in cast) {
        ModelLibrary.BodyFile(body, usual).ShouldBe(body);
        if (ModelLibrary.BodyFile(body, special) == body) missing.Add($"{body} of {tribe}");
      }
    }
    missing.ShouldBeEmpty();
  }

  /// <summary>How much of a model has the color of its owner, for whoever looks at it from above.</summary>
  private static (float Dyed, int Triangles) Study(PieceModel model) {
    var (dyed, triangles) = (0f, 0);
    foreach (var part in model.Parts) {
      for (var surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++) {
        var arrays = part.Mesh.SurfaceGetArrays(surface);
        var (points, places, order) = (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(), arrays[(int)Mesh.ArrayType.Index].AsInt32Array());
        triangles += order.Length / 3;
        for (var i = 0; i < order.Length; i += 3) {
          var (a, b, c) = (points[order[i]], points[order[i + 1]], points[order[i + 2]]);
          var face = (c - a).Cross(b - a) * 0.5f;
          // In the last row of the palette, but not the four paints for stands of walnut and of ice.
          if (face.Y > 0f && places[order[i]] is { Y: > 15f / 16f, X: < 0.25f or > 0.75f }) dyed += face.Y;
        }
      }
    }
    return (dyed, triangles);
  }

  /// <summary>The box around a model that is somewhere else, and may be turned: a box around its box would be too large.</summary>
  private static Aabb Around(PieceModel model, Transform3D at) => model.Parts
    .SelectMany(part => Enumerable.Range(0, part.Mesh.GetSurfaceCount()).SelectMany(i => part.Mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array()).Select(point => new Aabb(at * part.Transform * point, Vector3.Zero)))
    .Aggregate((one, other) => one.Merge(other));

  private static float Reach(Aabb box) => ((Vector3[])[box.Position, box.End]).Max(at => Mathf.Max(Mathf.Abs(at.X), Mathf.Abs(at.Z)));

  [Test]
  public void TestEverybodyCanSeeWhoseItIs() {
    var wrong = new List<string>();
    void Check(bool good, string what) {
      if (!good) wrong.Add(what);
    }
    foreach (var tribe in _tribes) {
      var (file, special) = (ModelLibrary.TribeFile(tribe), new Edition(tribe, true));
      foreach (var (part, most, wide) in ((string, int, float)[])[($"heads/{file}", 3600, 0f), ($"cities/{file}_hall", 6200, 0.235f), ($"cities/{file}_house", 1700, 0.131f)]) {
        var name = part.Insert(part.IndexOf('/') + 1 + file.Length, "_special");
        var (before, model) = (_models[part], _models[name]);
        var (old, now) = (Study(before), Study(model));
        Check(now.Dyed > old.Dyed * 0.4f, $"{name}: too little of the color of its owner");
        Check(now.Triangles <= most, $"{name}: {now.Triangles} triangles");
        if (wide > 0f) Check(Reach(model.Box) < Mathf.Max(wide, Reach(before.Box) + 0.004f), $"{name}: reaches out to {Reach(model.Box):0.000}");
        else Check(model.Box.Size.Y < before.Box.Size.Y + 0.13f, $"{name}: too high");
      }
      // A body counts together with the head that it wears.
      (float Dyed, int Triangles, Aabb Box, float Height) Whole(string body, Edition edition) {
        var model = _models[body];
        var ((dyed, triangles), box, height) = (Study(model), model.Box, model.Height);
        if (!model.Sockets.TryGetValue("head", out var neck)) return (dyed, triangles, box, height);
        var head = _models["heads/" + edition.File];
        return (dyed + (Study(head).Dyed * neck.Basis.Scale.X * neck.Basis.Scale.X), triangles, box.Merge(Around(head, neck)), Mathf.Max(height, neck.Origin.Y + (head.Height * neck.Basis.Scale.Y)));
      }
      foreach (var body in CastOf(tribe)) {
        var name = ModelLibrary.BodyFile(body, special);
        if (name == body) continue;
        var (old, now) = (Whole(body, tribe), Whole(name, special));
        Check(now.Dyed > old.Dyed * 0.45f || old.Dyed < 0.004f, $"{name}: too little of the color of its owner");
        Check(now.Triangles < 11_200, $"{name}: {now.Triangles} triangles");
        Check(Reach(now.Box) < Mathf.Max(Reach(old.Box) + 0.055f, 0.305f), $"{name}: reaches out to {Reach(now.Box):0.000} and not {Reach(old.Box):0.000}");
        Check(now.Height < old.Height + 0.125f && now.Height > old.Height * 0.58f, $"{name}: {now.Height:0.000} high and not {old.Height:0.000}");
      }
    }
    wrong.ShouldBeEmpty();
  }

  [Test]
  public void TestWhoeverChangesSidesStaysWhoTheyWere() {
    var geese = new Edition(TribeType.Imperius, true);
    // Nobody has ever told a story about geese with tentacles.
    ModelLibrary.UnitFile(TroopType.Jelly, geese).ShouldBe("units/jelly");
    ModelLibrary.UnitFile(TroopType.Polytaur, geese).ShouldBe("units/polytaur");
    ModelLibrary.UnitFile(TroopType.Warrior, geese).ShouldBe("units/imperius_special/warrior");
    var figure = _models.PlaceUnit(TroopType.Polytaur, geese, Colors.Blue);
    var head = _models["heads/imperius_special"].Parts[0].Mesh;
    All<MeshInstance3D>(figure).ShouldContain(mesh => mesh.Mesh == head, "Under another head");
    figure.Free();
    _models.UnitHeight(TroopType.Warrior, geese).ShouldBeGreaterThan(0.5f);
    _models.RingSize(TroopType.Warrior, geese).ShouldBeInRange(0.92f, 1.2f);
  }

  // Words ----------------------------------------------------------------------------------------------------------------------------------

  [Test]
  public void TestTheRiddlesAreFair() {
    // How much is enough is decided in one place, and written in another.
    foreach (var (tribe, number, enough) in ((TribeType, string, uint)[])[
      (TribeType.Imperius, "six", 7), (TribeType.Bardur, "Eight", 8), (TribeType.Oumaji, "Eight", 8), (TribeType.Kickoo, "Three", 3), (TribeType.Vengir, "four", 4), (TribeType.Elyrion, "two", 2), (TribeType.XinXi, "Ten", 10),
      (TribeType.Zebasi, "Twelve", 12), (TribeType.Hoodrick, "Five", 5), (TribeType.AiMo, "five", 5), (TribeType.Quetzali, "Seven", 7), (TribeType.Yadakk, "fifth", 5), (TribeType.Polaris, "Half", 60), (TribeType.Aquarion, "five", 5),
      (TribeType.Cymanti, "Four", 4), (TribeType.Luxidoor, "pawn", 1),
    ]) {
      EditionCatalog.Of(tribe).Riddle.ShouldContain(number);
      KeyJudge.Enough(tribe).ShouldBe(enough, $"{tribe}");
    }
    var sheets = _tribes.Select(EditionCatalog.Of).ToList();
    sheets.Select(sheet => sheet.Name).ShouldBeUnique();
    foreach (var sheet in sheets) {
      sheet.Words.ShouldNotBeEmpty();
      foreach (var word in sheet.Name.Split(' ', '-').Where(word => word.Length > 4)) sheet.Riddle.Contains(word, StringComparison.OrdinalIgnoreCase).ShouldBeFalse($"The riddle of {sheet.Name} gives away what's in the box");
    }
  }

  [Test]
  public void TestAKeyKeepsItsSecret() {
    foreach (var tribe in _tribes) {
      var sheet = MedalCatalog.Of(Editions.KeyOf(tribe));
      (sheet.Medal, sheet.Model).ShouldBe((Editions.KeyOf(tribe), "medals/key"));
      foreach (var secret in (string[])[TechCatalog.TribeName(tribe), EditionCatalog.Of(tribe).Name]) $"{sheet.Name} {sheet.Words}".ShouldNotContain(secret);
    }
    MedalCatalog.All.ShouldNotContain(sheet => Editions.IsKey(sheet.Medal));
  }

  // The box ----------------------------------------------------------------------------------------------------------------------------------

  private void WithBox(Action<BoxStage> test) {
    var stage = new BoxStage();
    TestScene.AddChild(stage);
    try { test(stage); }
    finally { stage.Free(); }
  }

  private static float Rest(BoxStage stage, float most = 12f) {
    var time = 0f;
    for (; stage.IsProcessing() && time < most; time += FRAME) stage.Advance(FRAME);
    return time;
  }

  [Test]
  public void TestABoxOpensOnceAndForAll() => WithBox(stage => {
    var opened = 0;
    stage.Opened += () => opened++;
    var edition = new Edition(TribeType.Imperius, true);
    stage.Show(edition, BoxState.Locked, default, Colors.Blue);
    Rest(stage).ShouldBeLessThan(2f);
    stage.Open();
    Rest(stage).ShouldBeLessThan(2f);
    (stage.Now, opened).ShouldBe(((TribeType.Imperius, BoxState.Locked, false), 0), "Nobody has the key");

    stage.Show(edition, BoxState.Ready, default, Colors.Blue);
    Rest(stage, 5f).ShouldBeGreaterThan(4.9f, "Somebody in there can't wait");
    stage.Open();
    stage.Open();
    for (var time = 0f; time < 1.5f; time += FRAME) stage.Advance(FRAME);
    opened.ShouldBe(0, "First the lock has to come off");
    Rest(stage, 40f).ShouldBeInRange(9f, 18f, "Everybody comes by once, and then there's peace");
    (stage.Now, opened).ShouldBe(((TribeType.Imperius, BoxState.Open, false), 1));
    stage.Open();
    Rest(stage).ShouldBeLessThan(0.1f);
    opened.ShouldBe(1);
  });

  [Test]
  public void TestEverybodyWhoWasInThereComesBy() {
    foreach (var tribe in _tribes) WithBox(stage => {
      stage.Show(new Edition(tribe, true), BoxState.Ready, default, Colors.Blue);
      stage.Open();
      var box = Field<System.Collections.IList>(stage, "_boxes")[0]!;
      var seen = new HashSet<TroopType>();
      TroopType[] Both() => [.. ((string[])["_front", "_back"]).Select(name => Field<TroopType[]>(box, name)).Select(row => row[Field<int>(box, "_shown") % row.Length])];
      for (var time = 0f; stage.IsProcessing() && time < 40f; time += FRAME) {
        stage.Advance(FRAME);
        if (box.GetType().GetProperty("State")!.GetValue(box) is BoxState.Open) seen.UnionWith(Both());
      }
      var troops = Almanac.Shared.Troops;
      seen.ShouldBe(Enum.GetValues<TroopType>().Where(type => type != TroopType.Segment && troops.IsRegistered(type) && troops.BelongsTo(tribe, type)), ignoreOrder: true, $"{tribe}");
      Field<int>(box, "_shown").ShouldBe(0, "The first ones are back");

      // After that whoever knocks sees the next two, and after the last ones it begins again.
      var first = Both();
      for (var i = 0; i < 3; i++) {
        typeof(BoxStage).GetMethod("Poke", ANY)!.Invoke(stage, null);
        Rest(stage).ShouldBeLessThan(6f);
      }
      Both().ShouldNotBe(first);
      foreach (var figure in Field<System.Collections.IList>(box, "_figures")) {
        var node = (Node3D)figure!.GetType().GetProperty("Node")!.GetValue(figure)!;
        node.Visible.ShouldBeTrue();
      }
    });
  }

  private static List<object> Boxes(BoxStage stage) => [.. Field<System.Collections.IList>(stage, "_boxes").Cast<object>()];
  private static Node3D[] Figures(object box) => [.. Field<System.Collections.IList>(box, "_figures").Cast<object>().Select(figure => (Node3D)figure.GetType().GetProperty("Node")!.GetValue(figure)!)];

  /// <summary>As long as the box is closed they wear what everybody has. Nobody sees them change, and nobody sees the old ones.</summary>
  [Test]
  public void TestTheyDressBeforeTheyComeOut() => WithBox(stage => {
    stage.Show(TribeType.Polaris, BoxState.Ready, default, Colors.Blue);
    for (var time = 0f; time < 1f; time += FRAME) stage.Advance(FRAME);
    var box = Boxes(stage).Single();
    stage.Show(new Edition(TribeType.Polaris, true), BoxState.Ready, default, Colors.Blue);
    var dressed = Figures(box);
    dressed.ShouldAllBe(figure => !figure.Visible, "Nobody has seen anything yet");
    stage.Open().ShouldBeTrue();
    var special = _models["cities/polaris_special_hall"].Parts[0].Mesh;
    All<MeshInstance3D>(dressed[0]).ShouldContain(mesh => mesh.Mesh == special);
    while (stage.Now!.Value.State != BoxState.Open) stage.Advance(FRAME);
    for (var time = 0f; time < 1.5f; time += FRAME) {
      stage.Advance(FRAME);
      Figures(box).ShouldBe(dressed, "They are still landing");
    }
    dressed.ShouldAllBe(figure => figure.Visible);
  });

  /// <summary>Whoever turns the key while the box is still falling has turned it.</summary>
  [Test]
  public void TestTheKeyWaitsForTheBox() => WithBox(stage => {
    var opened = 0;
    stage.Opened += () => opened++;
    stage.Show(TribeType.Bardur, BoxState.Locked, default, Colors.Blue);
    stage.Advance(FRAME);
    stage.Show(new Edition(TribeType.Imperius, true), BoxState.Ready, default, Colors.Blue);
    Field<Node3D>(Boxes(stage)[^1], "_floor").Position.Y.ShouldBeGreaterThan(2f, "It comes from above, from the very first picture on");
    (stage.Open(), stage.Open()).ShouldBe((true, false), "It's in the lock already");
    for (var time = 0f; time < 0.6f; time += FRAME) stage.Advance(FRAME);
    opened.ShouldBe(0);
    for (var time = 0f; time < 2.6f; time += FRAME) stage.Advance(FRAME);
    opened.ShouldBe(1);
    stage.Now!.Value.State.ShouldBe(BoxState.Open);
  });

  /// <summary>What is taken away stays closed, and goes up from where it was.</summary>
  [Test]
  public void TestABoxThatIsTakenAwayStaysShut() => WithBox(stage => {
    var opened = 0;
    stage.Opened += () => opened++;
    var (heights, random) = (new Dictionary<object, float>(), new Random(8));
    void Watch(float seconds) {
      for (var time = 0f; time < seconds; time += FRAME) {
        stage.Advance(FRAME);
        foreach (var box in Boxes(stage)) {
          var height = Field<Node3D>(box, "_floor").Position.Y;
          if (heights.TryGetValue(box, out var before)) Mathf.Abs(height - before).ShouldBeLessThan(0.25f, "Nothing gets that far in a sixtieth of a second");
          heights[box] = height;
        }
      }
    }
    for (var i = 0; i < 30; i++) {
      stage.Show(new Edition(_tribes[i % 3], true), BoxState.Ready, default, Colors.Red);
      if (i % 2 == 0) stage.Open().ShouldBeTrue();
      Watch(random.NextSingle() * 1.4f);
    }
    stage.Show(new Edition(TribeType.Kickoo, true), BoxState.Locked, default, Colors.Red);
    Watch(6f);
    (opened, Boxes(stage).Count).ShouldBe((0, 1));
  });

  [Test]
  public void TestWhoeverIsInAHurryGetsTheRightBox() => WithBox(stage => {
    var random = new Random(3);
    for (var i = 0; i < 40; i++) {
      stage.Show(new Edition(i % 2 == 0 ? TribeType.Imperius : TribeType.Bardur, random.Next(2) == 0), (BoxState)random.Next(3), default, Colors.Red);
      for (var frames = random.Next(30); frames > 0; frames--) stage.Advance(FRAME);
    }
    stage.Show(new Edition(TribeType.Bardur, true), BoxState.Open, default, Colors.Red);
    Rest(stage).ShouldBeLessThan(4f);
    stage.Now.ShouldBe((TribeType.Bardur, BoxState.Open, false));
    Field<System.Collections.IList>(stage, "_boxes").Count.ShouldBe(1, "The others are gone");
  });

  // The drawer -------------------------------------------------------------------------------------------------------------------------------

  private void WithDrawer(MedalsPacket keys, Action<WorkbenchWindow, Func<string, Button>> test) {
    var file = MySet.FilePath;
    MySet.FilePath = "user://sets_editions.cfg";
    MySet.Leave();
    var bench = new WorkbenchWindow { Keys = () => keys };
    bench.OpenedHere += tribe => keys.Medals.Find(key => key.Medal == Editions.KeyOf(tribe))!.IsNew = false;
    TestScene.AddChild(bench);
    try {
      bench.Open(TribeType.Bardur);
      Tab(bench, "Boxes").ButtonPressed = true;
      test(bench, name => All<Button>(Field<Control>(bench, "_drawer")).First(button => button.Text == name || (button.HasMeta("name") && button.GetMeta("name").AsString() == name)));
    }
    finally {
      bench.Free();
      DirAccess.RemoveAbsolute(MySet.FilePath);
      MySet.FilePath = file;
      MySet.Leave();
    }
  }

  /// <summary>The same, for whoever takes a moment between two clicks: whatever has gone from the drawer is really gone then.</summary>
  private async Task WithDrawerAsync(MedalsPacket keys, Func<WorkbenchWindow, Func<string, Button>, Func<Task>, Task> test) {
    var file = MySet.FilePath;
    MySet.FilePath = "user://sets_editions.cfg";
    MySet.Leave();
    var bench = new WorkbenchWindow { Keys = () => keys };
    bench.OpenedHere += tribe => keys.Medals.Find(key => key.Medal == Editions.KeyOf(tribe))!.IsNew = false;
    TestScene.AddChild(bench);
    try {
      using var eyes = new EyesClosed();
      bench.Open(TribeType.Bardur);
      Tab(bench, "Boxes").ButtonPressed = true;
      await test(bench, name => All<Button>(Field<Control>(bench, "_drawer")).First(button => button.Text == name || (button.HasMeta("name") && button.GetMeta("name").AsString() == name)), async () => {
        for (var i = 0; i < 2; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      });
    }
    finally {
      bench.Free();
      DirAccess.RemoveAbsolute(MySet.FilePath);
      MySet.FilePath = file;
      MySet.Leave();
    }
  }

  private static void Pass(WorkbenchWindow bench, float seconds) {
    for (var time = 0f; time < seconds; time += FRAME) Field<BoxStage>(bench, "_box").Advance(FRAME);
  }

  [Test]
  public async Task TestTheChoiceIsMarkedEveryTime() => await WithDrawerAsync(new MedalsPacket { Medals = [KeyTo(TribeType.Imperius, isNew: true), KeyTo(TribeType.Bardur, isNew: true), KeyTo(TribeType.Kickoo, isNew: false)] }, async (bench, find, wait) => {
    bool IsMarked(string name) => find(name).ThemeTypeVariation == "CardPrimaryButton";
    async Task Click(string name) {
      Press(find(name));
      await wait();
    }
    foreach (var tribe in (TribeType[])[TribeType.Imperius, TribeType.Bardur]) {
      var (name, special) = (TechCatalog.TribeName(tribe), EditionCatalog.Of(tribe).Name);
      await Click(name);
      await Click("Turn the key");
      Pass(bench, 3f);
      await wait();
      (MySet.Kit.IsSpecial(tribe), IsMarked(special), IsMarked("Wood"), IsMarked(name)).ShouldBe((true, true, false, true), $"{tribe}");
      await Click("Wood");
      (MySet.Kit.IsSpecial(tribe), IsMarked(special), IsMarked("Wood")).ShouldBe((false, false, true), $"{tribe}");
      // Somewhere else and back again.
      await Click(TechCatalog.TribeName(TribeType.Kickoo));
      await Click(name);
      await Click(special);
      (MySet.Kit.IsSpecial(tribe), IsMarked(special), IsMarked("Wood")).ShouldBe((true, true, false), $"{tribe}");
      await Click(TechCatalog.TribeName(TribeType.Kickoo));
    }
    // Nothing that has gone is remembered: the shelf, and the two choices of the box on the table.
    Field<System.Collections.ICollection>(bench, "_things").Count.ShouldBe(_tribes.Length + 2);
    Field<System.Collections.ICollection>(bench, "_pictures").Count.ShouldBe(_tribes.Length + 2);
  });

  [Test]
  public async Task TestNobodyRunsAwayFromAnOpeningBox() => await WithDrawerAsync(new MedalsPacket { Medals = [KeyTo(TribeType.Imperius, isNew: true), KeyTo(TribeType.Bardur, isNew: true)] }, async (bench, find, wait) => {
    Press(find(TechCatalog.TribeName(TribeType.Bardur)));
    // It hasn't even landed.
    Press(find("Turn the key"));
    foreach (var other in (TribeType[])[TribeType.Imperius, TribeType.Kickoo]) for (var i = 0; i < 4; i++) {
      Press(find(TechCatalog.TribeName(other)));
      Pass(bench, 0.2f);
      await wait();
      Field<TribeType>(bench, "_picked").ShouldBe(TribeType.Bardur);
    }
    Pass(bench, 2f);
    (MySet.Kit.Special, Field<bool>(bench, "_isOpening")).ShouldBe((new Kit().With(TribeType.Bardur, true).Special, false), "Only the one that the key was for");
    Press(find(TechCatalog.TribeName(TribeType.Imperius)));
    find("Turn the key").Disabled.ShouldBeFalse("That key is still waiting");
  });

  private static readonly MedalsPacket _waiting = new() { Medals = [KeyTo(TribeType.Kickoo, isNew: true)] };

  /// <summary>The server may not have heard that a box is open, if the line was down at that moment.</summary>
  [Test]
  public void TestAnOpenBoxDoesNotLockItselfAgain() => WithDrawer(_waiting, (bench, find) => {
    find("Turn the key").Disabled.ShouldBeFalse();
    WorkbenchWindow.HasNews(_waiting).ShouldBeTrue();
    MySet.Paint(MySet.Kit.With(TribeType.Kickoo, true));
    WorkbenchWindow.HasNews(_waiting).ShouldBeFalse();
    Press(find(TechCatalog.TribeName(TribeType.Kickoo)));
    Leaflet(bench).ShouldContain(EditionCatalog.Of(TribeType.Kickoo).Words);
    Press(find("Wood"));
    MySet.Kit.Special.ShouldBe((ushort)0);
  });

  private static Button Tab(WorkbenchWindow bench, string name) => All<Button>(bench).Single(button => button.Text == name && button.ToggleMode);
  private static string Leaflet(WorkbenchWindow bench) => string.Join(" ", All<Label>(Field<Control>(bench, "_leaflet")).Where(label => !label.IsQueuedForDeletion()).Select(label => label.Text));
  private static MedalEntry KeyTo(TribeType tribe, bool isNew) => new() { Medal = Editions.KeyOf(tribe), IsNew = isNew };
  private static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);

  [Test]
  public void TestALockedBoxHasNothingButARiddle() => WithDrawer(new MedalsPacket { Medals = [new MedalEntry { Medal = Medal.Quack, IsNew = true }] }, (bench, find) => {
    All<Button>(Field<Control>(bench, "_drawer")).Count().ShouldBe(_tribes.Length);
    foreach (var tribe in _tribes) {
      Press(find(TechCatalog.TribeName(tribe)));
      var words = Leaflet(bench);
      words.ShouldContain(EditionCatalog.Of(tribe).Riddle);
      foreach (var secret in (string[])[EditionCatalog.Of(tribe).Name, EditionCatalog.Of(tribe).Words]) words.ShouldNotContain(secret);
      Field<BoxStage>(bench, "_box").Now!.Value.ShouldBe((tribe, BoxState.Locked, Field<BoxStage>(bench, "_box").Now!.Value.IsBusy));
    }
    MySet.Kit.Special.ShouldBe((ushort)0);
    // The die shows another one, and gives nothing away.
    var before = Field<TribeType>(bench, "_picked");
    typeof(WorkbenchWindow).GetMethod("TakeAnything", ANY)!.Invoke(bench, null);
    Field<TribeType>(bench, "_picked").ShouldNotBe(before);
    (MySet.Kit, MySet.IsPainted).ShouldBe((default, false));
  });

  [Test]
  public void TestTheKeyOpensTheBoxAndThenItIsUpToThePlayer() => WithDrawer(new MedalsPacket { Medals = [KeyTo(TribeType.Imperius, isNew: true), KeyTo(TribeType.Bardur, isNew: false)] }, (bench, find) => {
    Field<TribeType>(bench, "_picked").ShouldBe(TribeType.Imperius, "Whatever knocks comes first");
    Leaflet(bench).ShouldNotContain(EditionCatalog.Of(TribeType.Imperius).Name);
    var box = Field<BoxStage>(bench, "_box");
    Press(find("Turn the key"));
    // It takes a moment, and nobody runs away in the middle of it.
    Tab(bench, "Paint").ButtonPressed = true;
    Field<BoxStage>(bench, "_box").ShouldBeSameAs(box);
    Leaflet(bench).ShouldNotContain(EditionCatalog.Of(TribeType.Imperius).Name);
    MySet.Kit.IsSpecial(TribeType.Imperius).ShouldBeFalse();
    for (var time = 0f; time < 2.2f; time += FRAME) box.Advance(FRAME);
    Leaflet(bench).ShouldContain(EditionCatalog.Of(TribeType.Imperius).Words);
    MySet.Kit.IsSpecial(TribeType.Imperius).ShouldBeTrue("Who has waited for it that long wants to play with it");
    bench.Get("visible").AsBool().ShouldBeTrue();

    Press(find("Wood"));
    MySet.Kit.IsSpecial(TribeType.Imperius).ShouldBeFalse();
    Press(find(EditionCatalog.Of(TribeType.Imperius).Name));
    Press(find(TechCatalog.TribeName(TribeType.Bardur)));
    Press(find(EditionCatalog.Of(TribeType.Bardur).Name));
    (MySet.Kit.Special, box.Now!.Value.State).ShouldBe(((ushort)3, BoxState.Open), "One doesn't have anything to do with the other");
    // The die of the other drawers leaves it alone.
    Tab(bench, "Paint").ButtonPressed = true;
    typeof(WorkbenchWindow).GetMethod("TakeAnything", ANY)!.Invoke(bench, null);
    MySet.Kit.Special.ShouldBe((ushort)3);
  });

  [Test]
  public void TestWhoeverLeavesInTheMiddleStillHasTheKey() {
    var keys = new MedalsPacket { Medals = [KeyTo(TribeType.Imperius, isNew: true)] };
    WithDrawer(keys, (bench, find) => {
      WorkbenchWindow.HasNews(keys).ShouldBeTrue();
      Press(find("Turn the key"));
      Field<BoxStage>(bench, "_box").Advance(FRAME);
      bench.Close();
      (WorkbenchWindow.HasNews(keys), MySet.Kit.Special).ShouldBe((true, (ushort)0));
      bench.Open(TribeType.Kickoo);
      Tab(bench, "Boxes").ButtonPressed.ShouldBeTrue("Something is still knocking");
      find("Turn the key").Disabled.ShouldBeFalse();
    });
    WorkbenchWindow.HasNews(new MedalsPacket { Medals = [new MedalEntry { Medal = Medal.Quack, IsNew = true }, KeyTo(TribeType.Bardur, isNew: false)] }).ShouldBeFalse();
    WorkbenchWindow.HasNews(null).ShouldBeFalse();
  }

  [Test]
  public void TestTheKitSaysWhoPlaysWithWhat() {
    var kit = new Kit().With(TribeType.Bardur, true);
    new Edition(TribeType.Bardur, kit).IsSpecial.ShouldBeTrue();
    new Edition(TribeType.Kickoo, kit).IsSpecial.ShouldBeFalse();
    Edition.Of(new GamePlayerData { Tribe = (uint)TribeType.Bardur, Kit = kit }).ShouldBe(new Edition(TribeType.Bardur, true));
    Edition.Of(new LobbyPlayerData { Tribe = (uint)TribeType.Kickoo, Kit = kit }).ShouldBe((Edition)TribeType.Kickoo);
    Edition.Of(new GamePlayerInfo { Tribe = (uint)TribeType.Bardur, Kit = kit }).ShouldBe(new Edition(TribeType.Bardur, true));
    Edition.Of(new ReplayPlayerMeta { Tribe = (uint)TribeType.Bardur }).ShouldBe((Edition)TribeType.Bardur);
  }

  /// <summary>Whoever chooses a tribe for a bot doesn't lend it their own pieces.</summary>
  [Test]
  public void TestTheBoxesOfTheHostAreNotForBots() {
    var file = MySet.FilePath;
    MySet.FilePath = "user://sets_editions.cfg";
    MySet.Leave();
    var picker = new TribePicker();
    TestScene.AddChild(picker);
    try {
      MySet.Paint(MySet.Kit.With(TribeType.Bardur, true));
      foreach (var (kit, isSpecial) in ((Kit?, bool)[])[(null, true), (default(Kit), false), (default(Kit).With(TribeType.Bardur, true), true)]) {
        picker.Open([TribeType.Bardur, TribeType.Kickoo], TribeType.Bardur, Colors.Teal, _ => null, "Tim Burr", kit: kit);
        // One on the card, and one next to what there is to say about it.
        var portraits = All<Medallion>(picker).Where(head => !head.IsQueuedForDeletion()).Select(head => head.Portrait).ToList();
        portraits.Count(portrait => portrait == PortraitStudio.Head(new Edition(TribeType.Bardur, isSpecial), Colors.Teal)).ShouldBe(2);
        portraits.ShouldNotContain(PortraitStudio.Head(new Edition(TribeType.Bardur, !isSpecial), Colors.Teal));
      }
    }
    finally {
      picker.Free();
      DirAccess.RemoveAbsolute(MySet.FilePath);
      MySet.FilePath = file;
      MySet.Leave();
    }
  }
}
