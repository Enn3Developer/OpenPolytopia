namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;
using static GameTestFixture;

/// <summary>How a crew gets off its ship: on the shore, on the ice, and over the body of an enemy.</summary>
public class LandingTest {
  private static readonly Vector2I _sea = P(3, 4), _shore = P(4, 4);

  /// <summary>A strip of sea with a ship of the first player on it.</summary>
  private static Game Sailing(TroopType ship = TroopType.Rammer, TroopType crew = TroopType.Defender) {
    var game = NewDuel(TribeType.Kickoo);
    for (var y = 3; y <= 5; y++) game.Grid.ModifyTile(P(3, y), (ref Tile t) => t.Kind = TileKind.Water);
    game.Troops.SpawnTroop(_sea, 1, 0, ship);
    game.Board.ModifyTroopNote(_sea, (ref TroopNote note) => note.Carried = crew);
    game.Troops.ModifyTroop(_sea, (ref TroopData troop) => troop.Hp = 12);
    return game;
  }

  private static void Freeze(Game game, params Vector2I[] tiles) {
    foreach (var tile in tiles) {
      game.Grid.ModifyTile(tile, (ref Tile t) => t.Kind = TileKind.Water);
      game.Board.SetOverlay(tile, TileOverlay.Ice);
    }
  }

  [Theory]
  [InlineData(TileKind.Water)]
  [InlineData(TileKind.Ocean)]
  public void TestACrewGetsOffOnTheIce(TileKind below) {
    var game = Sailing();
    Freeze(game, _shore, P(5, 4));
    game.Grid.ModifyTile(_shore, (ref Tile t) => t.Kind = below);
    var reach = game.ReachableTiles(1, _sea);
    reach.ShouldContain(_shore);
    reach.ShouldNotContain(P(5, 4), "The ship stays where the ice begins");

    game.MoveTroop(1, _sea, _shore).ShouldBe(GameActionResult.Ok);
    (game.Troops[_shore].Type, game.Troops[_shore].Hp, game.IsFresh(_shore)).ShouldBe((TroopType.Defender, 12u, false));
    game.GetTroopNote(_shore).Carried.ShouldBeNull();
    // On the next turn they go on by foot.
    game.EndTurn(1);
    game.EndTurn(2);
    game.ReachableTiles(1, _shore).ShouldContain(P(5, 4));
  }

  [Theory]
  [InlineData(TroopType.Rammer, TroopType.Defender, false)]
  [InlineData(TroopType.Rammer, TroopType.Defender, true)]
  [InlineData(TroopType.Juggernaut, TroopType.Giant, false)]
  public void TestWhoeverWinsOnTheShoreGoesAshore(TroopType ship, TroopType crew, bool onIce) {
    var game = Sailing(ship, crew);
    if (onIce) Freeze(game, _shore);
    game.Troops.SpawnTroop(_shore, 2, 0, TroopType.Archer);
    game.Troops.ModifyTroop(_shore, (ref TroopData troop) => troop.Hp = 1);
    var result = game.Attack(1, _sea, _shore);
    (result.Result, result.DefenderKilled, result.AttackerPosition).ShouldBe((GameActionResult.Ok, true, _shore));
    (game.Troops[_shore].Type, game.Troops[_shore].Player, game.Troops[_sea].IsValid()).ShouldBe((crew, 1u, false));
    game.IsFresh(_shore).ShouldBeFalse();
  }

  [Fact]
  public void TestNobodyGoesAshoreWhereTheyCannotStand() {
    var game = Sailing();
    game.Grid.ModifyTile(_shore, (ref Tile t) => t.Kind = TileKind.Mountain);
    game.Troops.SpawnTroop(_shore, 2, 0, TroopType.Archer);
    game.Troops.ModifyTroop(_shore, (ref TroopData troop) => troop.Hp = 1);
    var result = game.Attack(1, _sea, _shore);
    (result.DefenderKilled, result.AttackerPosition).ShouldBe((true, _sea));
    game.Troops[_sea].Type.ShouldBe(TroopType.Rammer, "They haven't learned to climb");
  }

  [Fact]
  public void TestAtSeaTheShipJustGoesOn() {
    var game = Sailing();
    var other = P(3, 5);
    game.Troops.SpawnTroop(other, 2, 0, TroopType.Raft);
    game.Board.ModifyTroopNote(other, (ref TroopNote note) => note.Carried = TroopType.Warrior);
    game.Troops.ModifyTroop(other, (ref TroopData troop) => troop.Hp = 1);
    game.Attack(1, _sea, other).AttackerPosition.ShouldBe(other);
    (game.Troops[other].Type, game.GetTroopNote(other).Carried).ShouldBe((TroopType.Rammer, TroopType.Defender));
  }

  /// <summary>Whoever is far away with a cannon stays there.</summary>
  [Fact]
  public void TestBombersStayAtSea() {
    var game = Sailing(TroopType.Bomber);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, TroopType.Archer);
    game.Troops.ModifyTroop(P(5, 4), (ref TroopData troop) => troop.Hp = 1);
    game.Attack(1, _sea, P(5, 4)).AttackerPosition.ShouldBe(_sea);
  }
}
