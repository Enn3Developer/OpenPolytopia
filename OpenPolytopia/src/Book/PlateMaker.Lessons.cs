namespace OpenPolytopia;

using System.Linq;
using Common;
using Godot;

/// <summary>The scenes of the first chapter: each shows what the lesson is about, with the pieces of whoever is reading.</summary>
internal sealed partial class PlateMaker {
  private static readonly Color _go = Color.FromHtml("#FFF6DC"), _picked = Color.FromHtml("#F2BF4A"), _strike = Color.FromHtml("#E5433D");

  private Diorama OfLesson(ModelLibrary models, string lesson) {
    var home = Common;
    Diorama On(params string[] map) => new(models, home, color, map);
    // Next to each other from left to right, as if they were frames of a film.
    Diorama Film() => On("  .", " . ", ".  ");
    switch (lesson) {
      case Lessons.TURN:
        return On("..", "..").City(0, 0, 3, capital: true).Put("table/coins", 1, 1, 0.05f, 0.05f, 20f, 0.95f).Unit(TroopType.Warrior, 0, 1, FACING).Unit(TroopType.Rider, 1, 0, SIDEWAYS);
      case Lessons.MOVING: {
        var ground = On("f..", "..m", "...").Unit(TroopType.Rider, 1, 1, SIDEWAYS).Mark("select", 1, 1, _picked).Put("ground/*", 0, 2, -0.2f, -0.2f);
        foreach (var (x, y) in ((int, int)[])[(1, 0), (2, 0), (0, 1), (0, 2), (1, 2), (2, 2)]) ground.Mark("move", x, y, _go);
        return ground;
      }
      case Lessons.FOG:
        return On("???", "?m.", "?..").Unit(TroopType.Warrior, 1, 1, FACING + 180f, dx: 0.138f, dz: 0.138f, up: Diorama.ON_LEDGE).Put("buildings/ruin", 2, 1, yaw: 20f).Put("ground/*", 1, 2);
      case Lessons.VILLAGES:
        return Film().Put("buildings/village", 0, 2).Put("buildings/village", 1, 1, -0.10f, -0.10f, size: 0.80f).Unit(TroopType.Warrior, 1, 1, FACING, dx: 0.17f, dz: 0.17f).City(2, 0, 1).Unit(TroopType.Warrior, 2, 0, FACING, dx: 0.17f, dz: 0.17f, up: 0.02f)
          .Border(null, (2, 0));
      case Lessons.GROWING: {
        (int, int)[] land = [(0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2)];
        return On("m.b", "t.~", "...").City(1, 1, 3).Mine(0, 0).Put("crops/*", 1, 0, size: 1.22f).Put("animals/*", 2, 0, 0.13f, 0.13f, 40f, 1.18f).Put("buildings/lumber_hut", 0, 1, 0.09f, 0.09f, size: 0.9f)
          .Put("resources/fish", 2, 1, yaw: 30f, size: 1.15f).Farm(0, 2).Farm(1, 2).Put("fruit/*", 2, 2, yaw: 40f, size: 1.22f).Border(null, land);
      }
      case Lessons.GIFTS:
        return On("..", "..").City(0, 0, 5, capital: true, wall: true).City(1, 0, 3).City(0, 1, 1).Put("ground/*", 1, 1);
      case Lessons.LEARNING:
        return Film().Put("fruit/*", 0, 2, yaw: 40f, size: 1.22f).Farm(1, 1).Work(BuildingType.Windmill, 2, 0, 1);
      case Lessons.TRAINING:
        return On("..", "..").City(0, 0, 3).Unit(TroopType.Swordsman, 0, 0, FACING, dx: 0.17f, dz: 0.17f, up: 0.02f).Unit(TroopType.Archer, 1, 0, FACING).Unit(TroopType.Defender, 0, 1, FACING).Unit(TroopType.Warrior, 1, 1, FACING);
      case Lessons.FIGHTING:
        return On("f.", "..").Unit(TroopType.Swordsman, 0, 1, 118f, dx: 0.12f, dz: -0.12f).Unit(TroopType.Warrior, 1, 0, -28f, RivalTribe, Rival, -0.05f, 0.05f).Mark("select", 0, 1, _picked).Mark("attack", 1, 0, _strike)
          .Dial(TroopType.Swordsman, 0, 1, 11, book.Troops[TroopType.Swordsman].MaxHp, 0.12f, -0.12f).Dial(TroopType.Warrior, 1, 0, 6, book.Troops[TroopType.Warrior].MaxHp, -0.05f, 0.05f);
      case Lessons.TRADE:
        return On("..~", "..~", "..~").City(0, 0, 3, capital: true).Highway(0, 1, (0, -1), (0, 1)).City(0, 2, 2).Road(1, 0, (-1, 0), (1, 0)).Put("buildings/port", 2, 0, yaw: 90f, size: 1f)
          .Unit(TroopType.Raft, 2, 1, 20f, dz: 0.1f).Put("resources/fish", 2, 2, yaw: 30f, size: 1.1f).Put("ground/*", 1, 1).Put("ground/*", 1, 2, yaw: 80f);
      case Lessons.PEACE:
        return On("..", "..").City(0, 0, 3, capital: true, tint: Rival).Put("buildings/embassy", 0, 0, 0.36f, 0.36f, size: 0.72f, up: 0.02f).Unit(TroopType.Warrior, 0, 1, 90f, dx: 0.12f, dz: 0f).Unit(TroopType.Warrior, 1, 0, 0f, RivalTribe, Rival, 0f, 0.12f)
          .Put("ground/*", 1, 1, yaw: 40f, size: 1.2f);
      case Lessons.MONUMENTS: {
        var garden = On("...", "...", "...");
        var i = 0;
        foreach (var wonder in book.Wonders.Where(type => book.Buildings[type]!.IsFor(home))) {
          // The two corners on the sides stay free, so that the garden looks like one.
          if (i is 2 or 6) garden.Put("ground/*", i % 3, i++ / 3);
          garden.Put(Portraits.MonumentFile(wonder)!, i % 3, i++ / 3);
        }
        return garden;
      }
      case Lessons.WINNING:
        return On("..", "..").Put("tokens/trophy", 0, 0, 0.05f, 0.05f, 45f, 2.3f, 0.48f).Unit(TroopType.Knight, 1, 0, SIDEWAYS + 20f).Unit(TroopType.Archer, 0, 1, FACING).Unit(TroopType.Giant, 1, 1, FACING, dx: 0.1f, dz: 0.1f);
      case Lessons.HOME:
        return On(" ").Put("tokens/robot", 0, 0, -0.80f, 0.30f, 62f, 2.4f, 0.40f).Put("tokens/robot", 0, 0, 0.30f, -0.80f, 28f, 2.4f, 0.40f).Put("tokens/stool", 0, 0, -0.62f, -0.62f, 45f, 2.5f, 0.52f)
          .Put("table/cards", 0, 0, 0.55f, 0.35f, 45f, 0.8f).Put("table/mug", 0, 0, -0.10f, 0.80f, 120f, 0.7f);
      case Lessons.COMPANY:
        return On(" ").Put("tokens/face_laugh", 0, 0, -0.70f, 0.20f, 52f, 2.4f, 0.42f).Put("tokens/face_wow", 0, 0, 0.20f, -0.70f, 38f, 2.4f, 0.42f).Put("tokens/heart", 0, 0, 0.50f, 0.50f, 45f, 1.7f, 0.32f)
          .Put("table/meeples", 0, 0, -0.35f, 1.00f, 20f, 1.1f).Put("table/coins", 0, 0, 1.05f, -0.25f, 20f, 0.8f);
      case Lessons.HOUSE:
        return On(" ").Put("table/cards", 0, 0, -0.55f, -0.55f, 45f, 1.15f).Put("tokens/coin", 0, 0, -0.95f, 0.45f, 52f, 2.2f, 0.40f).Put("tokens/crown", 0, 0, 0.45f, -0.95f, 38f, 2.2f, 0.40f).Put("tokens/map", 0, 0, 0.55f, 0.55f, 45f, 2.2f, 0.40f)
          .Put("table/meeples", 0, 0, -0.45f, 1.15f, 20f, 1f).Put("table/coins", 0, 0, 1.25f, -0.15f, 20f, 0.75f);
      case Lessons.SET:
        return On(" ").Put("table/turntable", 0, 0, -0.32f, -0.32f, size: 1.05f).Unit(TroopType.Warrior, 0, 0, FACING, dx: -0.32f, dz: -0.32f, up: 0.16f, size: 1.2f)
          .Put("table/paint_pot", 0, 0, -0.55f, 0.95f, size: 1.15f).Put("table/paint_pot", 0, 0, 0.35f, 0.85f, size: 1.15f, tint: Color.FromHtml("#F2B02E")).Put("table/paint_pot", 0, 0, 0.95f, 0.15f, size: 1.15f, tint: Color.FromHtml("#E03A46"))
          .Put("table/brush", 0, 0, 0.72f, 0.72f, 100f, 0.8f, 0.05f, color);
      default:
        return On(" ").Put("table/mug", 0, 0, -0.75f, -0.45f, 200f, 0.9f).Put("table/cards", 0, 0, 0.75f, -0.75f, 30f, 0.9f).Put("table/meeples", 0, 0, -0.35f, 0.75f, 20f, 1.15f).Put("table/die", 0, 0, 0.55f, 0.35f, 34f, 0.9f)
          .Put("tokens/hourglass", 0, 0, 0.05f, -0.15f, 45f, 2.4f, 0.46f).Put("table/coins", 0, 0, 1.15f, -0.05f, 20f, 0.8f);
    }
  }

  /// <summary>Whoever is on the other side has another head, too.</summary>
  private TribeType RivalTribe => Common == TribeType.Bardur ? TribeType.Vengir : TribeType.Bardur;

  /// <summary>A picture of the whole company, for the first page.</summary>
  private Node3D Everybody(ModelLibrary models) {
    var scene = new Diorama(models, Land4, color, "...", "...", "...");
    (TroopType Type, TribeType Tribe, int X, int Y, uint Color, float Yaw)[] company = [
      (TroopType.Giant, TribeType.Bardur, 0, 0, 2, FACING), (TroopType.MindBender, TribeType.XinXi, 1, 0, 4, FACING), (TroopType.Knight, TribeType.Oumaji, 2, 0, 3, SIDEWAYS + 12f),
      (TroopType.Catapult, TribeType.Imperius, 0, 1, 1, 70f), (TroopType.FireDragon, TribeType.Elyrion, 1, 1, 5, SIDEWAYS), (TroopType.Defender, TribeType.Quetzali, 2, 1, 6, FACING),
      (TroopType.Archer, TribeType.Hoodrick, 0, 2, 7, FACING), (TroopType.Crab, TribeType.Aquarion, 1, 2, 10, FACING), (TroopType.Warrior, tribe == TribeType.Bardur ? TribeType.Imperius : Common, 2, 2, 1, FACING),
    ];
    foreach (var (type, head, x, y, paint, yaw) in company) scene.Unit(type, x, y, yaw, head, TechCatalog.SeatColor(paint));
    return scene.Finish();
  }
}
