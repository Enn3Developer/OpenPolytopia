namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;
using Gameplay;

/// <summary>
/// Chooses where everybody starts, all together: as far from each other as the land allows, give or take a tile so that maps are not all
/// alike. One at a time, whoever comes second would be close to a first one who got the middle of the map.
/// </summary>
internal sealed class HomePlanner(MapDraft draft) {
  private const int EDGE_MARGIN = 2;
  /// <summary>How many plans are made before one of the best is taken.</summary>
  private const int PLANS = 24;
  /// <summary>How much of the distance in a regular grid is good enough to stop looking for more land.</summary>
  private const float SPREAD = 0.75f;
  /// <summary>Land right around a capital that is as good as if it was all land.</summary>
  private const int GOOD_LAND = 7;

  // On continents: how far around a capital there should be land, and how much of it; what makes a coast; and how much closer to each other
  // people may start in a plan that is still one of the best.
  private const int ROOM = 2;
  private const int GOOD_ROOM = 16;
  private const int COAST_LAND = 5, COAST_WATER = 2;
  private const int SLACK = 2;
  /// <summary>Continents aren't all of the same size: some more land is no reason to put two people on one of them.</summary>
  private const float VARIETY = 0.3f;
  private const int TOO_CLOSE = 3;

  /// <summary>
  /// Which piece of land every tile belongs to, or -1, and how large they are. Two tiles hang together if they touch at a side.
  /// </summary>
  private readonly (int[] PieceOf, List<int> Sizes, int Largest) _land = FindPieces(draft);

  /// <summary>Where the main land is too small for all of them, some start on an island of their own.</summary>
  public List<uint> PlanOnLand() {
    if (draft.Players.Count < 2) return [];
    var everywhere = AllTiles().Where(tile => draft.DistanceToEdge(tile) >= EDGE_MARGIN).ToList();
    var land = everywhere.Where(tile => draft.Grid[tile].Kind == TileKind.Field).ToList();
    var mainland = land.Where(IsOnALargePiece).ToList();

    // The distance between the corners of a regular grid with room for everybody.
    var corners = (int)Math.Ceiling(Math.Sqrt(draft.Players.Count));
    var wanted = (draft.Size - 1 - (2 * EDGE_MARGIN)) / Math.Max(1, corners - 1) * SPREAD;
    (List<uint> Spots, int Nearest) plan = ([], 0);
    foreach (var candidates in (List<uint>[])[mainland, land, everywhere]) {
      if (plan.Nearest >= wanted) break;
      if (BestPlan(candidates) is var other && other.Nearest > plan.Nearest) plan = other;
    }
    return plan.Spots;
  }

  private (List<uint> Spots, int Nearest) BestPlan(List<uint> candidates) {
    var players = draft.Players.Count;
    if (candidates.Count < players) return ([], 0);
    var land = candidates.ConvertAll(LandAt);
    var plans = new List<(List<uint> Spots, int Nearest)>();
    for (var attempt = 0; attempt < PLANS; attempt++) {
      var spots = new List<uint> { draft.Pick(candidates) };
      while (spots.Count < players) spots.Add(FarFrom(candidates, land, spots));
      // Now that there is somebody to stay away from, everybody has another chance: the first one was only a guess.
      for (var i = 0; i < spots.Count * 2; i++) {
        spots.RemoveAt(0);
        spots.Add(FarFrom(candidates, land, spots));
      }
      plans.Add((spots, spots.Min(a => spots.Where(b => b != a).Select(b => draft.Distance(a, b)).DefaultIfEmpty(0).Min())));
    }
    var best = plans.Max(plan => plan.Nearest);
    return draft.Pick(plans.Where(plan => plan.Nearest >= best - 1).ToList());
  }

  /// <summary>A spot about as far as possible from the ones already taken, on good land if there is a choice.</summary>
  /// <param name="candidates">Where somebody could live.</param>
  /// <param name="land">How much land there is around each of them.</param>
  /// <param name="taken">Where somebody lives already.</param>
  private uint FarFrom(List<uint> candidates, List<int> land, List<uint> taken) {
    var distances = new int[candidates.Count];
    for (var i = 0; i < distances.Length; i++) {
      distances[i] = int.MaxValue;
      foreach (var spot in taken) distances[i] = Math.Min(distances[i], draft.Distance(candidates[i], spot));
    }
    var (farthest, most) = (distances.Max(), 0);
    var best = new List<uint>();
    for (var i = 0; i < distances.Length; i++) {
      // Where somebody lives already there is no room, unless there is nothing else.
      if (distances[i] < farthest - 1 || (distances[i] == 0 && farthest > 0) || land[i] < most) continue;
      if (land[i] > most) best.Clear();
      most = land[i];
      best.Add(candidates[i]);
    }
    return draft.Pick(best);
  }

  /// <summary>How much land there is on a spot and right around it. More than enough is as good as enough.</summary>
  private int LandAt(uint spot) => Math.Min(GOOD_LAND, draft.CountLand(spot, 1));

  /// <summary>Somewhere to live for one more, without a plan: as far as possible from everybody who has a capital already.</summary>
  public uint FindSpot() {
    var candidates = Candidates();
    return FarFrom(candidates, candidates.ConvertAll(LandAt), draft.Capitals);
  }

  private List<uint> Candidates() {
    var fields = AllTiles().Where(tile => draft.Grid[tile] is { Kind: TileKind.Field, Owner: 0 }).ToList();
    (Func<uint, bool> Suits, uint Margin)[] wishes = [
      (tile => draft.ZoneOf(tile) == Zone.Free && IsOnALargePiece(tile), EDGE_MARGIN),
      (tile => draft.ZoneOf(tile) == Zone.Free && !draft.IsCorner(tile), EDGE_MARGIN),
      (tile => draft.ZoneOf(tile) == Zone.Free && !draft.IsCorner(tile), 1),
      (tile => draft.ZoneOf(tile) <= Zone.Border && !draft.IsCorner(tile), 0)
    ];
    foreach (var (suits, margin) in wishes) {
      if (fields.Where(tile => draft.DistanceToEdge(tile) >= margin && suits(tile)).ToList() is { Count: > 0 } found) return found;
    }

    // However crowded it is, rather somebody close by than a corner: that belongs to the lighthouse.
    bool IsUnclaimed(uint tile) => !draft.IsCorner(tile) && draft.Grid[tile] is { Kind: not TileKind.Village, Owner: 0 };
    var unclaimed = AllTiles().Where(IsUnclaimed).ToList();
    var free = unclaimed.Where(tile => draft.ZoneOf(tile) == Zone.Free).ToList();
    var pool = free.Count > 0 ? free : unclaimed;
    if (pool.Count == 0) throw new InvalidOperationException("not enough tiles to place all the capitals");
    var spot = draft.Pick(pool);
    draft.SetKind(spot, TileKind.Field);
    return [spot];
  }

  /// <summary>
  /// Gives every player a continent; they share one only when there are not enough. Everybody starts as far from the others as their
  /// continents allow, give or take a little so that maps are not all alike.
  /// </summary>
  public List<uint> PlanOnContinents() {
    List<uint> BestOf(List<uint> continent) => draft.Type == MapType.Pangea ? CoastOf(continent) : RoomiestOf(continent);
    var spots = AllTiles().Where(tile => draft.Continents[tile] != MapDraft.SEA && draft.DistanceToEdge(tile) >= EDGE_MARGIN)
      .GroupBy(tile => draft.Continents[tile]).ToDictionary(continent => continent.Key, continent => BestOf([.. continent]));
    if (spots.Count == 0) return [];

    var plans = Enumerable.Range(0, PLANS).Select(_ => PlanOnce(ChooseHomes(spots))).ToList();
    var best = plans.Max(plan => plan.Nearest);
    // Too many players for the land there is: the usual way of placing them copes better.
    if (best <= TOO_CLOSE && draft.Players.Count > 1) return [];
    return draft.Pick(plans.Where(plan => plan.Nearest >= best - Math.Min(SLACK, best / 5)).ToList()).Spots;
  }

  /// <summary>Deals the continents out, one each while they last; after that, the ones with more land for everybody.</summary>
  private List<List<uint>> ChooseHomes(Dictionary<int, List<uint>> spots) {
    var land = draft.Continents.Where(continent => continent != MapDraft.SEA).CountBy(continent => continent).ToDictionary();
    var guests = spots.Keys.ToDictionary(continent => continent, _ => 0);
    var homes = new List<List<uint>>(draft.Players.Count);
    foreach (var _ in draft.Players) {
      var room = spots.Keys.ToDictionary(continent => continent, continent => land[continent] / (float)(guests[continent] + 1));
      var most = room.Values.Max();
      var home = draft.Pick(room.Keys.Where(continent => room[continent] >= most * (1f - VARIETY)).ToList());
      guests[home]++;
      homes.Insert(draft.Dice.Next(homes.Count + 1), spots[home]);
    }
    return homes;
  }

  private (List<uint> Spots, int Nearest) PlanOnce(List<List<uint>> homes) {
    var plan = homes.ConvertAll(draft.Pick);
    for (var round = 0; round < 2; round++) {
      for (var i = 0; i < plan.Count && plan.Count > 1; i++) {
        var others = plan.Where((_, player) => player != i).ToList();
        var distances = homes[i].ConvertAll(spot => others.Min(other => draft.Distance(spot, other)));
        var farthest = distances.Max();
        plan[i] = draft.Pick(homes[i].Where((_, spot) => distances[spot] >= farthest - 1).ToList());
      }
    }
    return (plan, plan.SelectMany((a, i) => plan.Skip(i + 1).Select(b => draft.Distance(a, b))).DefaultIfEmpty(int.MaxValue).Min());
  }

  /// <summary>The spots by the sea that still have some land around them, or all of them when there is none.</summary>
  private List<uint> CoastOf(List<uint> spots) {
    var coast = spots.Where(spot => draft.CountLand(spot, 1) is >= COAST_LAND and <= 9 - COAST_WATER).ToList();
    return coast.Count >= draft.Players.Count ? coast : spots;
  }

  /// <summary>The spots with land all around them, or the best ones when there is none.</summary>
  private List<uint> RoomiestOf(List<uint> spots) {
    int Room(uint spot) => (LandAt(spot) * 100) + Math.Min(GOOD_ROOM, draft.CountLand(spot, ROOM));
    var rooms = spots.ConvertAll(Room);
    var best = rooms.Max();
    return [.. spots.Where((_, i) => rooms[i] == best)];
  }

  private IEnumerable<uint> AllTiles() {
    for (var tile = 0u; tile < draft.Tiles; tile++) yield return tile;
  }

  /// <summary>Whether a tile is on the largest piece of land, or on one that is nearly as good.</summary>
  private bool IsOnALargePiece(uint tile) {
    var piece = _land.PieceOf[tile];
    return piece >= 0 && (piece == _land.Largest || _land.Sizes[piece] >= Math.Max(9, (int)draft.Tiles / (draft.Players.Count * 4)));
  }

  private static (int[] PieceOf, List<int> Sizes, int Largest) FindPieces(MapDraft draft) {
    var pieceOf = new int[draft.Tiles];
    Array.Fill(pieceOf, -1);
    var sizes = new List<int>();
    for (var start = 0u; start < draft.Tiles; start++) {
      if (pieceOf[start] >= 0 || !draft.IsLand(start)) continue;
      pieceOf[start] = sizes.Count;
      var pending = new Queue<uint>([start]);
      var size = 0;
      while (pending.TryDequeue(out var tile)) {
        size++;
        foreach (var next in draft.Around(tile, 1)) {
          if (pieceOf[next] >= 0 || !draft.IsLand(next) || !draft.IsBeside(tile, next)) continue;
          pieceOf[next] = sizes.Count;
          pending.Enqueue(next);
        }
      }
      sizes.Add(size);
    }
    return (pieceOf, sizes, sizes.Count > 0 ? sizes.IndexOf(sizes.Max()) : -1);
  }
}
