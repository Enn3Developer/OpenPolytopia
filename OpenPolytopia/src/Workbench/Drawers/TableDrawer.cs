namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>Everything around the board: the cloth and what is woven into it, the drinks, the plants and the cats. A corner of the table shows what it looks like.</summary>
internal sealed class TableDrawer : Drawer {
  private const float DOT = 40f, CUP = 66f, PET = 44f;

  private TableStage? _corner;

  public override string Name => "Table";
  public override string Title => "Your table";

  private static TableLook Now => Settings.Instance?.Look ?? TableLook.Usual;

  public override Control Lay(Control? now) => _corner = now as TableStage ?? new TableStage(Now, MySet.Color);

  protected override Control Fill() {
    var cloths = Shelf(TableLook.CLOTHS.Count, 9);
    for (var i = 0; i < TableLook.CLOTHS.Count; i++) {
      var (which, cloth) = (i, TableLook.CLOTHS[i]);
      var dot = Named(new PaintDot(cloth.Felt, DOT), cloth.Name, () => Now.Cloth == which);
      dot.Pressed += () => Take(Now with { Cloth = which });
      cloths.AddChild(dot);
    }
    var weaves = Shelf(3, 8);
    foreach (var weave in Enum.GetValues<Weave>()) weaves.AddChild(Written(Phrases.Spaced(weave.ToString()), new Vector2(158f, 44f), () => Now.Weave == weave, () => Take(Now with { Weave = weave })));
    var drinks = Shelf(6, 5);
    foreach (var drink in Enum.GetValues<Drink>()) {
      drinks.AddChild(Card(NameOf(drink), CUP, drink == Drink.Nothing ? null : () => PortraitStudio.Model(Refreshment.FileOf(drink), Colors.White, drink == Drink.Mug ? 200f : 45f, -26f),
        () => Now.Drink == drink, () => Now with { Drink = drink }));
    }
    var friends = Shelf(9, 3);
    foreach (var plant in Enum.GetValues<Plant>()) {
      friends.AddChild(Card(plant == Plant.None ? "No plant" : plant.ToString(), PET, plant == Plant.None ? null : () => PortraitStudio.Model(plant == Plant.Cactus ? "table/cactus" : "table/bonsai", MySet.Color, 45f, -14f),
        () => Now.Plant == plant, () => Now with { Plant = plant }));
    }
    foreach (var cat in Enum.GetValues<Cat>()) {
      friends.AddChild(Card(NameOf(cat), PET, cat == Cat.None ? null : () => PortraitStudio.Model("table/cat_head_awake", SleepingCat.ColorOf(cat), 45f, -8f), () => Now.Cat == cat, () => Now with { Cat = cat }));
    }
    return Ui.Column(17, cloths, weaves, Ui.Rule(), drinks, friends);
  }

  /// <summary>A thing for the table; without a picture it's the place where nothing stands.</summary>
  private Button Card(string name, float side, Func<Texture2D>? picture, Func<bool> isTaken, Func<TableLook> with) {
    var card = Pictured(name, new Vector2(side + 14f, side + 12f), picture ?? (() => UiTheme.Icon("close")), picture == null ? 24f : side, isTaken, () => Take(with()));
    if (picture == null) card.GetChild<TextureRect>(0).Modulate = UiTheme.InkFaint;
    return card;
  }

  private static string NameOf(Drink drink) => drink switch {
    Drink.Mug => "A mug of something hot",
    Drink.Tea => "Tea",
    Drink.Espresso => "Espresso, with a cookie",
    Drink.Lemonade => "Lemonade",
    Drink.Stein => "Something with foam",
    _ => "Nothing to drink",
  };
  private static string NameOf(Cat cat) => cat == Cat.None ? "No cat" : $"A {cat.ToString().ToLowerInvariant()} cat";

  private void Take(TableLook look) {
    if (Settings.Instance is not { } settings) return;
    settings.Look = look;
    _corner?.Show(look);
    Mark();
  }

  /// <summary>Another table: another cloth for sure, and maybe another cat. Nobody loses theirs to a die, though, and nobody goes thirsty.</summary>
  public override void Roll() {
    static int Another(int but, int of) => (but + Random.Shared.Next(1, of)) % of;
    Take(new TableLook(Another(Now.Cloth, TableLook.CLOTHS.Count), (Weave)Another((int)Now.Weave, Enum.GetValues<Weave>().Length), (Drink)Random.Shared.Next((int)Drink.Nothing), Any<Plant>(),
      Now.Cat == Cat.None ? Cat.None : (Cat)Random.Shared.Next(1, Enum.GetValues<Cat>().Length)));
  }
}
