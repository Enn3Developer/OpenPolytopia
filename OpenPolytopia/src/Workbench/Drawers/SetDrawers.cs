namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Godot;

/// <summary>A drawer with something for the pieces. They stand on the turntable next to it, and whatever is taken out is on them right away.</summary>
/// <param name="tribe">Whose pieces they are.</param>
internal abstract class SetDrawer(Func<TribeType> tribe) : Drawer {
  private const float DOT = 30f;
  private const int DOTS_IN_A_ROW = 10;

  protected TribeType Tribe => tribe();
  protected SetStage? Stage { get; private set; }

  public override string Title => "Your set";

  public override Control Lay(Control? now) => Stage = now as SetStage ?? new SetStage(Tribe, MySet.Kit, MySet.Color);

  protected void Take(Kit kit) {
    MySet.Paint(kit);
    Stage?.Show(MySet.Kit, MySet.Color);
    Mark();
  }

  protected Button Pictured(string name, Vector2 size, Func<Texture2D> picture, float width, Func<Kit, bool> isTaken, Func<Kit, Kit> take) =>
    Pictured(name, size, picture, width, () => isTaken(MySet.Kit), () => Take(take(MySet.Kit)));

  /// <summary>All the paints once more, as small as they can be, for the parts of a crest.</summary>
  protected Control Dots(Func<Kit, byte> which, Func<Kit, byte, Kit> take) {
    var shelf = Shelf(DOTS_IN_A_ROW, 7);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      var dot = Named(new PaintDot(Palette.OfPaint(paint), DOT), Paints.All[paint].Name, () => which(MySet.Kit) == paint);
      dot.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        Take(take(MySet.Kit, paint));
      };
      shelf.AddChild(dot);
    }
    return shelf;
  }

  /// <summary>A set that nobody would have thought of, but not one that nobody could look at.</summary>
  public override void Roll() {
    static byte Another(params byte[] others) => Any([.. Enumerable.Range(1, Paints.COUNT).Select(i => (byte)i).Where(paint => !others.Any(other => Paints.AreAlike(paint, other)))]);
    var paint = Another(Math.Max((byte)1, MySet.Kit.Paint));
    var second = Another(paint);
    Take(new Kit {
      Paint = paint, SecondPaint = second, Ink = Another(paint, second), Shape = Any<CrestShape>(), Pattern = Any<CrestPattern>(), Symbol = Any([.. SymbolDrawer.All]),
      Stand = Any<StandWood>(), Cheer = Any<Cheer>(), Special = MySet.Kit.Special,
    });
  }
}

/// <param name="tribe">Whose pieces they are.</param>
/// <param name="isLate">Whether there is a match going on: its pieces have been painted already.</param>
internal sealed class PaintDrawer(Func<TribeType> tribe, Func<bool> isLate) : SetDrawer(tribe) {
  private const float POT = 74f;
  private const int IN_A_ROW = 5;

  public override string Name => "Paint";
  protected override string Describe(string name) => isLate() ? $"{name} waits for your next match" : name;

  protected override Control Fill() {
    var shelf = Shelf(IN_A_ROW, 8);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      shelf.AddChild(Pictured(Paints.All[paint].Name, new Vector2(POT + 18f, POT + 12f), () => PortraitStudio.Model("table/paint_pot", Palette.OfPaint(paint), 45f, -34f), POT,
        kit => kit.Paint == paint || (kit.Paint == 0 && paint == 1), kit => kit with { Paint = paint }));
    }
    return shelf;
  }
}

internal sealed class CrestDrawer(Func<TribeType> tribe) : SetDrawer(tribe) {
  private const float BOARD = 64f;

  public override string Name => "Crest";

  protected override Control Fill() {
    var shapes = Shelf(Enum.GetValues<CrestShape>().Length, 8);
    foreach (var shape in Enum.GetValues<CrestShape>()) {
      shapes.AddChild(Pictured(shape.ToString(), new Vector2(BOARD + 24f, BOARD + 14f), () => Crests.Picture(MySet.Kit with { Shape = shape }, MySet.Color), BOARD,
        kit => kit.Shape == shape, kit => kit with { Shape = shape }));
    }
    var patterns = Shelf(5, 8);
    foreach (var pattern in Enum.GetValues<CrestPattern>()) {
      patterns.AddChild(Pictured(Phrases.Spaced(pattern.ToString()), new Vector2(BOARD + 24f, BOARD + 8f), () => Crests.Picture(MySet.Kit with { Pattern = pattern }, MySet.Color), BOARD - 4f,
        kit => kit.Pattern == pattern, kit => kit with { Pattern = pattern }));
    }
    // A second paint on a plain board wouldn't be seen: it gets a pattern, too.
    return Ui.Column(12, shapes, Ui.Rule(), patterns, Dots(kit => kit.SecondPaint, (kit, paint) => kit with { SecondPaint = paint, Pattern = kit.Pattern == CrestPattern.Plain ? CrestPattern.Half : kit.Pattern }));
  }
}

internal sealed class SymbolDrawer(Func<TribeType> tribe) : SetDrawer(tribe) {
  private const float SIDE = 58f;
  private const int IN_A_ROW = 8;

  public override string Name => "Symbol";
  public static CrestSymbol[] All => [.. Enum.GetValues<CrestSymbol>().Where(symbol => symbol != CrestSymbol.None)];

  protected override Control Fill() {
    var shelf = Shelf(IN_A_ROW, 5);
    foreach (var symbol in All) {
      // Whoever takes it twice puts it back, as long as there is something else on the board.
      shelf.AddChild(Pictured(Phrases.Spaced(symbol.ToString()), new Vector2(SIDE, SIDE + 2f), () => PortraitStudio.Model($"crest/symbol_{symbol.ToString().ToLowerInvariant()}", UiTheme.InkDeep, 45f, -4f), SIDE - 18f,
        kit => kit.Symbol == symbol, kit => kit with { Symbol = kit.Symbol == symbol && kit.Pattern != CrestPattern.Plain ? CrestSymbol.None : symbol }));
    }
    return Ui.Column(12, shelf, Dots(kit => kit.Ink, (kit, paint) => kit with { Ink = paint, Symbol = kit.Symbol == CrestSymbol.None ? CrestSymbol.Star : kit.Symbol }));
  }
}

internal sealed class StandDrawer(Func<TribeType> tribe) : SetDrawer(tribe) {
  public override string Name => "Stand";

  protected override Control Fill() {
    var shelf = Shelf(4, 10);
    foreach (var wood in Enum.GetValues<StandWood>()) {
      shelf.AddChild(Pictured(Crests.NameOf(wood), new Vector2(112f, 142f), () => PortraitStudio.Fitting($"stand/{Tribe}/{MySet.Color.ToHtml()}/{wood}", models => {
        var figure = models.PlaceUnit(TroopType.Archer, Tribe, MySet.Color, stand: Crests.ColorOf(wood));
        figure.RotationDegrees = new Vector3(0f, 45f, 0f);
        return figure;
      }, -44f), 106f, kit => kit.Stand == wood, kit => kit with { Stand = wood }));
    }
    return shelf;
  }
}

internal sealed class PartyDrawer(Func<TribeType> tribe) : SetDrawer(tribe) {
  public override string Name => "Party";

  protected override Control Fill() {
    var shelf = Shelf(2, 12);
    foreach (var cheer in Enum.GetValues<Cheer>()) {
      shelf.AddChild(Written(Cheers.NameOf(cheer), new Vector2(236f, 74f), () => MySet.Kit.Cheer == cheer, () => {
        // Whoever takes the same one again wants to see it once more.
        if (MySet.Kit.Cheer == cheer) Stage?.Cheer();
        else Take(MySet.Kit with { Cheer = cheer });
      }));
    }
    return shelf;
  }
}
