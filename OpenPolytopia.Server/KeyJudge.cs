namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Every tribe has a box with a lock on the workbench, and this is who hands out the keys. What it takes to get one is something else for each of
/// them, and nobody gets told: there is only a riddle on the box. Whoever goes on reading here can't forget it again.
/// </summary>
public static class KeyJudge {
  /// <summary>How much of it there has to be in a single match, see <see cref="Count(Replay, TribeType, uint)"/>.</summary>
  public static uint Enough(TribeType tribe) => tribe switch {
    // Cities at the same time: one pot and six cups.
    TribeType.Imperius => 7,
    // Animals that have been hunted.
    TribeType.Bardur => 8,
    // Riders and knights at the same time.
    TribeType.Oumaji => 8,
    // Cities with walls on a shore, at the same time.
    TribeType.Kickoo => 3,
    // Enemies that fall in a single turn.
    TribeType.Vengir => 4,
    // Fire dragons at the same time.
    TribeType.Elyrion => 2,
    // Mountains that somebody has stood on.
    TribeType.XinXi => 10,
    // Farms at the same time.
    TribeType.Zebasi => 12,
    // Enemies that fall by the arrows of archers in a forest.
    TribeType.Hoodrick => 5,
    // Turns in a row without a step or a blow.
    TribeType.AiMo => 5,
    // Blows that one and the same piece has taken, and it's still there.
    TribeType.Quetzali => 7,
    // Cities that hang on one thread when it's over.
    TribeType.Yadakk => 5,
    // How much of the square is frozen, in percent.
    TribeType.Polaris => 60,
    // Cities at the same time, without a dry spot in any of them.
    TribeType.Aquarion => 5,
    // Segments that one centipede pulls.
    TribeType.Cymanti => 4,
    // Capitals taken by a warrior.
    TribeType.Luxidoor => 1,
    _ => uint.MaxValue,
  };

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
  public static uint Count(Replay replay, TribeType tribe, uint playerId) => new Reader(replay, tribe, playerId).Read();

  /// <summary>Goes through a match with the board in front, as <see cref="MatchTale"/> does, and only looks at one of the players.</summary>
  private sealed class Reader(Replay replay, TribeType tribe, uint me) {
    private const uint DEFENDER_KILLED = 2, ADVANCED = 4;
    /// <summary>With fewer pieces than this there is nothing that could move.</summary>
    private const int SOMETHING_TO_MOVE = 4;

    private readonly int _size = (int)replay.GridSize;
    private readonly Tile[] _tiles = new Tile[replay.GridSize * replay.GridSize];
    private readonly TroopData[] _troops = new TroopData[replay.GridSize * replay.GridSize];
    private readonly TileOverlay[] _overlays = new TileOverlay[replay.GridSize * replay.GridSize];
    private readonly HashSet<int> _cold = [.. replay.Players.Where(player => (TribeType)player.Tribe == TribeType.Polaris).Select(player => (int)player.PlayerId)];
    /// <summary>Tiles that count at the moment, and those that spoil it.</summary>
    private readonly HashSet<uint> _counted = [], _dry = [];
    /// <summary>How many blows every piece has taken, by where it stands.</summary>
    private readonly Dictionary<uint, uint> _blows = [];
    private uint _best, _soFar, _kills;
    /// <summary>Whether it is their turn, and whether a piece of theirs has gone anywhere in it.</summary>
    private bool _wasTheirs, _hasMoved;

    public uint Read() {
      foreach (var frame in replay.Frames) {
        Before(frame);
        foreach (var update in frame.Update.Tiles) {
          (_tiles[update.Index], _troops[update.Index], _overlays[update.Index]) = (new Tile { Raw = update.Tile }, new TroopData { Raw = update.Troop }, (TileOverlay)update.Overlay);
          if (tribe == TribeType.Cymanti && Mine(update.Index)?.Type == TroopType.Centipede) Take(new TroopNote { Raw = update.TroopNote }.Tail);
        }
        After(frame);
      }
      return _best;
    }

    private void Take(uint count) => _best = Math.Max(_best, count);
    private uint IndexOf(Vector2I at) => (uint)((at.Y * _size) + at.X);
    /// <summary>The piece of the player on a tile.</summary>
    private TroopData? Mine(uint index) => _troops[index].IsValid() && _troops[index].Player == me ? _troops[index] : null;

    /// <summary>What can only be seen as long as everybody is where they were.</summary>
    private void Before(ReplayFrame frame) {
      var isTheirs = frame.Player == me;
      switch (frame.Event) {
        case ReplayEvent.Board or ReplayEvent.Turn:
          // The turn that ends here, if it was theirs.
          if (tribe == TribeType.AiMo && _wasTheirs) {
            _soFar = !_hasMoved && Enumerable.Range(0, _troops.Length).Count(i => Mine((uint)i) != null) >= SOMETHING_TO_MOVE ? _soFar + 1 : 0;
            Take(_soFar);
          }
          (_wasTheirs, _hasMoved) = (isTheirs, false);
          if (tribe == TribeType.Vengir) _soFar = 0;
          break;
        case ReplayEvent.Build when isTheirs && tribe == TribeType.Bardur && (BuildingType)frame.Numbers[0] == BuildingType.Hunting:
          Take(++_soFar);
          break;
        case ReplayEvent.Capture when isTheirs && tribe == TribeType.Luxidoor && frame.Numbers[0] != 0 && Mine(IndexOf(frame.From))?.Type == TroopType.Warrior
            && _tiles[IndexOf(frame.From)].GetCustomData<CityData>().Capital:
          Take(++_soFar);
          break;
        case ReplayEvent.Fight when isTheirs && tribe == TribeType.Hoodrick && (frame.Numbers[2] & DEFENDER_KILLED) != 0 && Mine(IndexOf(frame.From))?.Type == TroopType.Archer
            && _tiles[IndexOf(frame.From)].Kind == TileKind.Forest:
          Take(++_soFar);
          break;
        case ReplayEvent.Fight when tribe == TribeType.Quetzali && !isTheirs && Mine(IndexOf(frame.To)) != null:
          _blows[IndexOf(frame.To)] = _blows.GetValueOrDefault(IndexOf(frame.To)) + 1;
          break;
        default: break;
      }
      _hasMoved |= isTheirs && frame.Event is ReplayEvent.Move or ReplayEvent.Fight or ReplayEvent.Capture;
      if (isTheirs && tribe == TribeType.Quetzali && (frame.Event == ReplayEvent.Move || (frame.Event == ReplayEvent.Fight && (frame.Numbers[2] & ADVANCED) != 0)) && _blows.Remove(IndexOf(frame.From), out var taken))
        _blows[IndexOf(frame.To)] = taken;
    }

    private void After(ReplayFrame frame) {
      if (tribe == TribeType.Vengir && frame.Update.Players.Find(player => player.PlayerId == me) is { } own) {
        // What falls while the others are playing has only run into them, and what fell before somebody began to write is nobody's news.
        if (frame.CurrentPlayer == me && frame.Event != ReplayEvent.Board) Take(_soFar += own.Kills - Math.Min(own.Kills, _kills));
        _kills = own.Kills;
      }
      if (tribe == TribeType.Quetzali) {
        foreach (var at in _blows.Keys.Where(at => Mine(at) == null).ToList()) _blows.Remove(at);
        Take(_blows.Values.DefaultIfEmpty().Max());
      }
      foreach (var update in frame.Update.Tiles) {
        if (Counts(update.Index)) _counted.Add(update.Index);
        // Where somebody has stood they have stood.
        else if (tribe != TribeType.XinXi) _counted.Remove(update.Index);
        if (tribe == TribeType.Aquarion && _tiles[update.Index] is { Kind: TileKind.Field or TileKind.Forest } land && land.Owner == (int)me && _overlays[update.Index] != TileOverlay.Flooded) _dry.Add(update.Index);
        else _dry.Remove(update.Index);
      }
      if (_dry.Count == 0) Take((uint)(tribe == TribeType.Polaris ? _counted.Count * 100 / _tiles.Length : _counted.Count));
    }

    private bool Counts(uint index) {
      var tile = _tiles[index];
      var isTheirs = tile.Owner == (int)me;
      return tribe switch {
        TribeType.Imperius or TribeType.Aquarion => isTheirs && tile.Kind == TileKind.Village,
        TribeType.Kickoo => isTheirs && tile.Kind == TileKind.Village && tile.GetCustomData<CityData>().Wall && IsByTheWater((int)index),
        TribeType.Zebasi => isTheirs && tile.Kind == TileKind.Field && tile.Building == (int)FieldTileBuilding.Farm,
        TribeType.Oumaji => Mine(index)?.Type is TroopType.Rider or TroopType.Knight,
        TribeType.Elyrion => Mine(index)?.Type == TroopType.FireDragon,
        TribeType.XinXi => tile.Kind == TileKind.Mountain && Mine(index) != null,
        // As the ice bank counts, all over the board.
        TribeType.Polaris => TroopMovement.IsWater(tile) ? _overlays[index] == TileOverlay.Ice : tile is { Kind: TileKind.Village, Owner: > 0 } ? _cold.Contains(tile.Owner) : tile.Biome == TribeType.Polaris,
        _ => false,
      };
    }

    private bool IsByTheWater(int index) {
      var (x, y) = (index % _size, index / _size);
      return Compass.Points.Any(way => x + way.X >= 0 && x + way.X < _size && y + way.Y >= 0 && y + way.Y < _size && TroopMovement.IsWater(_tiles[((y + way.Y) * _size) + x + way.X]));
    }
  }
}
