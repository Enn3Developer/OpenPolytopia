namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Every tribe has a box with a lock on the workbench, and this is who hands out the keys. What it takes to get one is something else for
/// each of them, and nobody gets told: there is only a riddle on the box. Whoever goes on reading here can't forget it again.
/// </summary>
public static class KeyJudge {
  /// <summary>What it takes to get a key.</summary>
  /// <param name="Enough">How much of it there has to be in a single match.</param>
  /// <param name="Watch">Whoever goes through the recording and counts it. Nobody, when the board at the end says it all.</param>
  private sealed record Riddle(uint Enough, Func<Watcher>? Watch);

  private static readonly Dictionary<TribeType, Riddle> _riddles = new() {
    // Cities at the same time: one pot and six cups.
    [TribeType.Imperius] = new(7, () => new Collection((it, at) => it.IsMyCity(at))),
    // Animals that have been hunted.
    [TribeType.Bardur] = new(8, () => new Tally((_, frame) =>
      frame.Event == ReplayEvent.Build && (BuildingType)frame.Numbers[0] == BuildingType.Hunting)),
    // Riders and knights at the same time.
    [TribeType.Oumaji] = new(8, () => new Collection((it, at) => it.Mine(at)?.Type is TroopType.Rider or TroopType.Knight)),
    // Cities with walls on a shore, at the same time.
    [TribeType.Kickoo] = new(3, () => new Collection((it, at) => it.IsMyCity(at) && it.CityAt(at).Wall && it.IsByTheWater(at))),
    // Enemies that fall in a single turn.
    [TribeType.Vengir] = new(4, () => new Rampage()),
    // Fire dragons at the same time.
    [TribeType.Elyrion] = new(2, () => new Collection((it, at) => it.Mine(at)?.Type == TroopType.FireDragon)),
    // Mountains that somebody has stood on.
    [TribeType.XinXi] = new(10, () => new Collection((it, at) => it.Mine(at) != null && it.Board.TileAt(at).Kind == TileKind.Mountain) {
      IsForever = true
    }),
    // Farms at the same time.
    [TribeType.Zebasi] = new(12, () => new Collection((it, at) => it.IsMine(at) &&
      it.Board.TileAt(at) is { Kind: TileKind.Field, Building: (int)FieldTileBuilding.Farm })),
    // Enemies that fall by the arrows of archers in a forest.
    [TribeType.Hoodrick] = new(5, () => new Tally((it, frame) => frame.HasKilled && it.Board.IndexOf(frame.From) is var from &&
      it.Mine(from)?.Type == TroopType.Archer && it.Board.TileAt(from).Kind == TileKind.Forest)),
    // Turns in a row without a step or a blow.
    [TribeType.AiMo] = new(5, () => new Stillness()),
    // Blows that one and the same piece has taken, and it's still there.
    [TribeType.Quetzali] = new(7, () => new Dents()),
    // Cities that hang on one thread when it's over.
    [TribeType.Yadakk] = new(5, null),
    // How much of the square is frozen, in percent.
    [TribeType.Polaris] = new(60, () => new Collection((it, at) => it.IsFrozen(at)) { IsPercentage = true }),
    // Cities at the same time, without a dry spot in any of them.
    [TribeType.Aquarion] = new(5, () => new Collection((it, at) => it.IsMyCity(at)) { Spoils = (it, at) => it.IsMine(at) && it.IsDry(at) }),
    // Segments that one centipede pulls.
    [TribeType.Cymanti] = new(4, () => new LongestTail()),
    // Capitals taken by a warrior.
    [TribeType.Luxidoor] = new(1, () => new Tally((it, frame) => frame.Event == ReplayEvent.Capture && frame.Numbers[0] != 0 &&
      it.Board.IndexOf(frame.From) is var city && it.Mine(city)?.Type == TroopType.Warrior && it.CityAt(city).Capital)),
  };

  /// <summary>How much of it there has to be in a single match, see <see cref="Count(Replay, TribeType, uint)"/>.</summary>
  public static uint Enough(TribeType tribe) => _riddles.TryGetValue(tribe, out var riddle) ? riddle.Enough : uint.MaxValue;

  /// <summary>Sitting still is only an art if it works.</summary>
  public static bool NeedsVictory(TribeType tribe) => tribe == TribeType.AiMo;

  /// <summary>How far somebody has got in a match with what their tribe would have to do.</summary>
  /// <param name="game">The match as it is at the end.</param>
  /// <param name="replay">Everything that has happened in it.</param>
  /// <param name="playerId">Who.</param>
  public static uint Count(Game game, Replay? replay, int playerId) => game[playerId]?.Tribe switch {
    null => 0,
    TribeType.Yadakk => (uint)TradeNetwork.CitiesOf(game, playerId).Count,
    { } tribe => replay == null ? 0 : Count(replay, tribe, (uint)playerId),
  };

  /// <summary>The same for everything that can be read in the recording alone.</summary>
  public static uint Count(Replay replay, TribeType tribe, uint playerId) {
    if (_riddles.GetValueOrDefault(tribe)?.Watch?.Invoke() is not { } watcher) return 0;
    watcher.SitDown(replay, playerId);
    foreach (var frame in replay.Frames) {
      watcher.Before(frame);
      foreach (var tile in frame.Update.Tiles) watcher.Board.Lay(tile);
      watcher.After(frame);
    }
    return watcher.Best;
  }

  /// <summary>
  /// Goes through a match with the board in front, as <see cref="MatchTale"/> does, and only looks at one of the players.
  /// </summary>
  private abstract class Watcher {
    private HashSet<int> _cold = [];

    public ReplayBoard Board { get; private set; } = new(0);
    protected uint Me { get; private set; }
    /// <summary>The most that there has been.</summary>
    public uint Best { get; private set; }

    public void SitDown(Replay replay, uint player) {
      (Board, Me) = (new ReplayBoard(replay.GridSize), player);
      _cold = [.. replay.Players.Where(other => (TribeType)other.Tribe == TribeType.Polaris).Select(other => (int)other.PlayerId)];
    }

    /// <summary>What can only be seen as long as everybody is where they were.</summary>
    public virtual void Before(ReplayFrame frame) { }
    /// <summary>What can be seen when the board has changed.</summary>
    public virtual void After(ReplayFrame frame) { }

    protected void Take(uint count) => Best = Math.Max(Best, count);

    /// <summary>The piece of the player on a tile.</summary>
    public TroopData? Mine(uint at) => Board.TroopAt(at) is var troop && troop.IsValid() && troop.Player == Me ? troop : null;
    public bool IsMine(uint at) => Board.TileAt(at).Owner == (int)Me;
    public bool IsMyCity(uint at) => IsMine(at) && Board.TileAt(at).Kind == TileKind.Village;
    public CityData CityAt(uint at) => Board.TileAt(at).GetCustomData<CityData>();
    public bool IsDry(uint at) => Board.TileAt(at).Kind is TileKind.Field or TileKind.Forest && Board.OverlayAt(at) != TileOverlay.Flooded;

    /// <summary>As the ice bank counts, all over the board.</summary>
    public bool IsFrozen(uint at) {
      var tile = Board.TileAt(at);
      return TroopMovement.IsWater(tile) ? Board.OverlayAt(at) == TileOverlay.Ice
        : tile is { Kind: TileKind.Village, Owner: > 0 } ? _cold.Contains(tile.Owner) : tile.Biome == TribeType.Polaris;
    }

    public bool IsByTheWater(uint at) => Compass.Points.Any(way => Board.PositionOf(at) + way is var near && Board.IsInside(near) &&
      TroopMovement.IsWater(Board.TileAt(Board.IndexOf(near))));
  }

  /// <summary>Tiles that are like that at the same time.</summary>
  private sealed class Collection(Func<Watcher, uint, bool> counts) : Watcher {
    private readonly HashSet<uint> _collected = [], _spoilt = [];

    /// <summary>Whether a tile stays in it for good: where somebody has stood they have stood.</summary>
    public bool IsForever { get; init; }
    /// <summary>Whether it's about how much of the board it is.</summary>
    public bool IsPercentage { get; init; }
    /// <summary>As long as there is a tile like that nothing counts.</summary>
    public Func<Watcher, uint, bool>? Spoils { get; init; }

    public override void After(ReplayFrame frame) {
      foreach (var tile in frame.Update.Tiles) {
        if (counts(this, tile.Index)) _collected.Add(tile.Index);
        else if (!IsForever) _collected.Remove(tile.Index);
        if (Spoils?.Invoke(this, tile.Index) == true) _spoilt.Add(tile.Index);
        else _spoilt.Remove(tile.Index);
      }
      if (_spoilt.Count == 0) Take((uint)(IsPercentage ? _collected.Count * 100 / Board.Count : _collected.Count));
    }
  }

  /// <summary>Things that the player does, one after the other.</summary>
  private sealed class Tally(Func<Watcher, ReplayFrame, bool> counts) : Watcher {
    private uint _count;

    public override void Before(ReplayFrame frame) {
      if (frame.Player == Me && counts(this, frame)) Take(++_count);
    }
  }

  private sealed class LongestTail : Watcher {
    public override void After(ReplayFrame frame) {
      foreach (var tile in frame.Update.Tiles.Where(tile => Mine(tile.Index)?.Type == TroopType.Centipede))
        Take(new TroopNote { Raw = tile.TroopNote }.Tail);
    }
  }

  /// <summary>Notices when a turn begins and ends. The board can be laid once more in the middle of one.</summary>
  private abstract class TurnWatcher : Watcher {
    private (uint Player, uint Turn) _now;

    protected bool IsMyTurn => _now.Player == Me;
    protected virtual void BeginTurn() { }
    protected virtual void EndTurn() { }

    public override void Before(ReplayFrame frame) {
      var next = (frame.CurrentPlayer, frame.Turn);
      // The last turn ends together with the match.
      if (frame.Event == ReplayEvent.End) EndTurn();
      if (frame.Event is not (ReplayEvent.Board or ReplayEvent.Turn) || next == _now) return;
      EndTurn();
      _now = next;
      BeginTurn();
    }
  }

  private sealed class Rampage : TurnWatcher {
    private uint _count, _kills;

    protected override void BeginTurn() => _count = 0;

    public override void After(ReplayFrame frame) {
      if (frame.Update.Players.Find(player => player.PlayerId == Me) is not { } own) return;
      // What falls while the others are playing has only run into them, and what fell before somebody began to write is nobody's news.
      if (frame.CurrentPlayer == Me && frame.Event != ReplayEvent.Board) Take(_count += own.Kills - Math.Min(own.Kills, _kills));
      _kills = own.Kills;
    }
  }

  private sealed class Stillness : TurnWatcher {
    /// <summary>With fewer pieces than this there is nothing that could move.</summary>
    private const int SOMETHING_TO_MOVE = 4;

    private uint _count;
    private bool _hasMoved;

    public override void Before(ReplayFrame frame) {
      base.Before(frame);
      _hasMoved |= frame.Player == Me && frame.Event is ReplayEvent.Move or ReplayEvent.Fight or ReplayEvent.Capture;
    }

    protected override void BeginTurn() => _hasMoved = false;

    protected override void EndTurn() {
      if (!IsMyTurn) return;
      var pieces = Enumerable.Range(0, Board.Count).Count(at => Mine((uint)at) != null);
      _count = !_hasMoved && pieces >= SOMETHING_TO_MOVE ? _count + 1 : 0;
      Take(_count);
    }
  }

  private sealed class Dents : Watcher {
    /// <summary>How many blows every piece has taken, by where it stands.</summary>
    private readonly Dictionary<uint, uint> _blows = [];

    public override void Before(ReplayFrame frame) {
      var (from, to) = (Board.IndexOf(frame.From), Board.IndexOf(frame.To));
      if (frame.Player != Me) {
        if (frame.Event == ReplayEvent.Fight && Mine(to) != null) _blows[to] = _blows.GetValueOrDefault(to) + 1;
      }
      else if ((frame.Event == ReplayEvent.Move || frame.HasMovedIn) && _blows.Remove(from, out var taken)) _blows[to] = taken;
      if (_blows.Count > 0) Follow(frame);
    }

    public override void After(ReplayFrame frame) {
      foreach (var at in _blows.Keys.Where(at => Mine(at) == null).ToList()) _blows.Remove(at);
      Take(_blows.Values.DefaultIfEmpty().Max());
    }

    /// <summary>
    /// Whoever has to make room for a newcomer, or to go home after a treaty, takes its dents along. Nobody writes down where it goes: it's
    /// the one that looks the same, on a tile where there was nobody.
    /// </summary>
    private void Follow(ReplayFrame frame) {
      var isTreaty = frame.Event == ReplayEvent.Diplomacy;
      TroopData? Now(uint at) => frame.Update.Tiles.Find(tile => tile.Index == at) is { } tile ? new TroopData { Raw = tile.Troop } : null;
      var arrivals = frame.Update.Tiles
        .Where(tile => !Board.TroopAt(tile.Index).IsValid() && new TroopData { Raw = tile.Troop }.Player == Me).ToList();
      foreach (var at in _blows.Keys.ToList()) {
        var hasToGo = frame.Event switch {
          ReplayEvent.Reward or ReplayEvent.Action => at == Board.IndexOf(frame.From),
          // Whoever didn't choose what a city gives gets it at the end of the turn.
          ReplayEvent.Turn or ReplayEvent.Board => Board.TileAt(at).Kind == TileKind.Village,
          _ => isTreaty && Now(at)?.Raw == 0,
        };
        if (!hasToGo) continue;
        var before = Board.TroopAt(at);
        int Distance(TileUpdate tile) => MatchExtensions.Distance(Board.PositionOf(at), Board.PositionOf(tile.Index));
        var place = arrivals.Where(tile => isTreaty ? Unlike(before, tile) < 3 : Distance(tile) == 1).OrderBy(tile => Unlike(before, tile))
          .ThenBy(Distance).FirstOrDefault();
        if (place != null) {
          arrivals.Remove(place);
          _blows[place.Index] = _blows[at];
        }
        // With nowhere to go it's gone, and the giant in its place has just come out of the box.
        else if (before.Type == TroopType.Giant || Now(at)?.Type != TroopType.Giant) continue;
        _blows.Remove(at);
      }
    }

    /// <summary>How little a piece looks like another one: 0 when they are the same, 3 when they can't be.</summary>
    private static int Unlike(TroopData before, TileUpdate tile) {
      var now = new TroopData { Raw = tile.Troop };
      return now.Raw == before.Raw ? 0 : now.Type != before.Type ? 3 : now.City != before.City || now.Veteran != before.Veteran ? 2 : 1;
    }
  }
}
