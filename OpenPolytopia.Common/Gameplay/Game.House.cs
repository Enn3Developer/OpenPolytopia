namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the <see cref="HouseRules"/> of a table do to a match.</summary>
public partial class Game {
  /// <summary>How many places the postman looks at before he drops a parcel.</summary>
  private const int LOOKS = 12;

  private readonly List<Vector2I> _bangs = [];

  /// <summary>Where pieces have gone off since somebody asked the last time, one after the other.</summary>
  public List<Vector2I> TakeBangs() {
    var bangs = _bangs.ToList();
    _bangs.Clear();
    return bangs;
  }

  /// <summary>What it says on the die, or 0 where nobody rolls any.</summary>
  private byte Roll() => Settings.House.Has(HouseRules.RollForIt) ? (byte)Random.Next(1, 7) : (byte)0;

  /// <summary>Something has fallen, and hurts whoever is next to it. That can go on for a while.</summary>
  private void GoOff(Vector2I position, PlayerState? by) {
    _bangs.Add(position);
    foreach (var neighbor in this.NeighborsOf(position).ToList()) Hurt(neighbor, House.BANG, by);
  }

  /// <summary>Whoever has been beaten works for the winner from now on, with half of their health.</summary>
  private void Enlist(PlayerState player, Vector2I from, Vector2I target) {
    player.Kills++;
    Board.ModifyTroopNote(from, (ref TroopNote note) => note.Kills++);
    ChangeSides(player, from, target);
    foreach (var part in Board.WholeBodyOf(target)) {
      var health = Math.Max(1u, this.MaxHpAt(part) / 2);
      Troops.ModifyTroop(part, (ref TroopData data) => data.Hp = health);
    }
  }

  private void BeginRound() {
    if (Settings.House.Has(HouseRules.SpecialDelivery) && Turn % House.POST == 0) Deliver();
  }

  /// <summary>Drops a parcel on land that belongs to nobody, as far from one player as from the other if that can be done. Everybody sees where.</summary>
  private void Deliver() {
    bool IsFree(Vector2I at) => !Troops[at].IsValid() && GetOverlay(at) != TileOverlay.Flooded && Grid[at] is {
      Kind: TileKind.Field or TileKind.Forest, Owner: 0, City: 0, Building: 0, Modifier: 0, Wonder: Wonder.None, Ruin: false, Roads: false
    };
    int WayTo(Vector2I at, PlayerState player) => CityIdsOf(player.Id)
      .Select(id => MatchExtensions.Distance(at, Grid.IndexToGridPosition(Cities.GetIndex(id)))).DefaultIfEmpty((int)Grid.Size).Min();
    int Unfairness(Vector2I at) {
      var ways = Players.Where(player => player.Alive).Select(player => WayTo(at, player)).ToList();
      return ways.Max() - ways.Min();
    }
    var tiles = Enumerable.Range(0, (int)(Grid.Size * Grid.Size)).Select(index => Grid.IndexToGridPosition((uint)index));
    var free = tiles.Where(IsFree).ToList();
    if (free.Count == 0) return;
    var place = Enumerable.Range(0, LOOKS).Select(_ => free[Random.Next(free.Count)]).MinBy(Unfairness);
    Grid.ModifyTile(place, (ref Tile t) => t.Ruin = true);
    // That's how one tells it from what has always been there.
    Board.SetBuiltTurn(Grid.GridPositionToIndex(place), Turn);
    foreach (var player in Players) RevealAround(player, place, radius: 0, isStart: true);
  }

  /// <summary>Puts the big brother of a tribe next to its capital. Where there is no room for him he takes the place of whoever is at the gates.</summary>
  private void BringBigBrother(PlayerState player, Vector2I capital) {
    var type = Troops.VariantFor(player.Tribe, TroopType.Giant);
    var middle = new Vector2I((int)Grid.Size / 2, (int)Grid.Size / 2);
    var room = this.NeighborsOf(capital).Where(at => !Troops[at].IsValid() && this.CanStand(player.Id, type, at))
      .OrderBy(at => (middle - at).LengthSquared()).ToList();
    if (room.Count == 0) Board.Remove(capital);
    Troops.SpawnTroop(room.Count == 0 ? capital : room[0], (uint)player.Id, 0, type);
  }
}
