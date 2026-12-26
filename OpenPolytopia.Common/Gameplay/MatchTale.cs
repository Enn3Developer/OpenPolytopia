namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What somebody has done in a match, in numbers.</summary>
public sealed class PlayerTale : INetworkSerializable {
  public uint PlayerId;
  public uint Tribe;
  /// <summary>Points at the beginning of every turn, and at the end. Whoever is out before the others has fewer of them.</summary>
  public uint[] Scores = [];
  /// <summary>Enemy units taken down.</summary>
  public uint Kills;
  public uint Attacks;
  /// <summary>Units that somebody else took down, or took away.</summary>
  public uint Lost;
  public uint Trained;
  /// <summary>What they have put up and is there to stay: no roads, and no fruit.</summary>
  public uint Built;
  public uint Techs;
  /// <summary>Cities taken from somebody else.</summary>
  public uint Taken;
  /// <summary>Villages that nobody had yet.</summary>
  public uint Villages;
  public uint CapitalsTaken;
  public bool LostCapital;
  /// <summary>Tiles that their units have walked, all together.</summary>
  public uint Steps;
  /// <summary>The most units they had at the same time.</summary>
  public uint MostUnits;
  /// <summary>The same for super units.</summary>
  public uint Giants;
  /// <summary>Turns that began with nobody else as high up.</summary>
  public uint TurnsAhead;
  /// <summary>Whether they had a ship or a port at any time.</summary>
  public bool Sailed;
  /// <summary>The turn they went out in; 0 if they were there until the end.</summary>
  public uint OutAt;
  /// <summary>Whether nobody has beaten them: they gave up, or ran out of time.</summary>
  public bool Left;

  public void Serialize(List<byte> bytes) {
    Scores.Serialize(bytes);
    foreach (var number in (uint[])[PlayerId, Kills, Attacks, Lost, Trained, Built, Techs, Taken, Villages, CapitalsTaken, Steps, MostUnits, Giants, TurnsAhead, OutAt, Tribe]) number.Serialize(bytes);
    foreach (var fact in (bool[])[LostCapital, Sailed, Left]) fact.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Scores = UIntArraySerialization.Read(bytes, ref index);
    var numbers = new uint[16];
    for (var i = 0; i < numbers.Length; i++) numbers[i] = UIntSerialization.Read(bytes, ref index);
    (PlayerId, Kills, Attacks, Lost, Trained) = (numbers[0], numbers[1], numbers[2], numbers[3], numbers[4]);
    (Built, Techs, Taken, Villages, CapitalsTaken) = (numbers[5], numbers[6], numbers[7], numbers[8], numbers[9]);
    (Steps, MostUnits, Giants, TurnsAhead, OutAt, Tribe) = (numbers[10], numbers[11], numbers[12], numbers[13], numbers[14], numbers[15]);
    LostCapital.Deserialize(bytes, ref index);
    Sailed.Deserialize(bytes, ref index);
    Left.Deserialize(bytes, ref index);
  }
}

/// <summary>A match that is over, told in a few numbers for whoever has no time to watch it all again.</summary>
public sealed class MatchTale : INetworkSerializable {
  private static readonly TroopManager _pieces = Pieces();

  /// <summary>Everybody who played; nobody, when there is no recording to read.</summary>
  public List<PlayerTale> Players = [];
  /// <summary>Whether it was written down from the first turn: otherwise some of the numbers are too low.</summary>
  public bool IsWhole;
  /// <summary>Who has taken down the first unit, and when; 0 when nobody has.</summary>
  public uint FirstBlood, FirstBloodTurn;
  /// <summary>How many times the same city has been taken, at most.</summary>
  public uint MostTaken;

  public PlayerTale? this[uint playerId] => Players.Find(player => player.PlayerId == playerId);

  public void Serialize(List<byte> bytes) {
    Players.Serialize(bytes);
    IsWhole.Serialize(bytes);
    FirstBlood.Serialize(bytes);
    FirstBloodTurn.Serialize(bytes);
    MostTaken.Serialize(bytes);
  }

  public void Deserialize(byte[] bytes, ref uint index) {
    Players.Deserialize(bytes, ref index);
    IsWhole.Deserialize(bytes, ref index);
    FirstBlood.Deserialize(bytes, ref index);
    FirstBloodTurn.Deserialize(bytes, ref index);
    MostTaken.Deserialize(bytes, ref index);
  }

  private static TroopManager Pieces() {
    var troops = new TroopManager(1);
    if (EmbeddedResources.LoadTroops() is { } data) troops.RegisterTroops(data);
    return troops;
  }

  /// <summary>Reads a recording from the first page to the last.</summary>
  public static MatchTale Of(MatchReplayPacket recording) => Of(Replay.Read(recording));

  /// <summary>The same for a recording that has been opened already; without one there is nothing to tell.</summary>
  public static MatchTale Of(Replay? replay) => replay != null ? new Reader(replay).Read() : new MatchTale();

  /// <summary>Goes through a match with the board in front, because the recording only says what changes.</summary>
  private sealed class Reader(Replay replay) {
    private readonly ulong[] _tiles = new ulong[replay.GridSize * replay.GridSize];
    private readonly uint[] _troops = new uint[replay.GridSize * replay.GridSize];
    private readonly SortedDictionary<uint, PlayerTale> _tales = new(replay.Players.ToDictionary(player => player.PlayerId, player => new PlayerTale { PlayerId = player.PlayerId, Tribe = player.Tribe }));
    private readonly Dictionary<uint, List<uint>> _scores = replay.Players.ToDictionary(player => player.PlayerId, _ => new List<uint>());
    private readonly Dictionary<uint, uint> _points = [];
    private readonly HashSet<uint> _out = [];
    private readonly Dictionary<uint, uint> _units = [], _giants = [], _before = [];
    private readonly Dictionary<uint, uint> _changes = [];
    private readonly MatchTale _tale = new();

    public MatchTale Read() {
      var turn = 0u;
      foreach (var frame in replay.Frames) {
        if (frame.Turn != turn) {
          // Whatever happens in this frame already belongs to the new turn.
          if (turn != 0) TakeScores();
          turn = frame.Turn;
        }
        Tell(frame);
        if (_scores.Values.All(scores => scores.Count == 0)) TakeScores();
      }
      TakeScores(isOver: true);
      _tale.IsWhole = replay.Frames[0] is { Event: ReplayEvent.Board, Turn: 1 } && replay.Frames.Any(frame => frame.Event == ReplayEvent.Turn);
      foreach (var (id, tale) in _tales) tale.Scores = [.. _scores[id]];
      _tale.Players = [.. _tales.Values];
      _tale.MostTaken = _changes.Values.DefaultIfEmpty().Max();
      return _tale;
    }

    private void TakeScores(bool isOver = false) {
      var standing = _scores.Keys.Where(id => !_out.Contains(id)).Select(id => (Id: id, Points: _points.GetValueOrDefault(id))).ToList();
      foreach (var (id, points) in standing) _scores[id].Add(points);
      var best = standing.Select(player => player.Points).DefaultIfEmpty().Max();
      if (!isOver && standing.Count(player => player.Points == best) == 1) _tales[standing.Find(player => player.Points == best).Id].TurnsAhead++;
    }

    private void Tell(ReplayFrame frame) {
      if (_tales.TryGetValue(frame.Player, out var actor)) Tell(actor, frame);
      _before.Clear();
      foreach (var (id, count) in _units) _before[id] = count;
      foreach (var tile in frame.Update.Tiles) Lay(tile);
      foreach (var player in frame.Update.Players) {
        if (!_tales.TryGetValue(player.PlayerId, out var tale)) continue;
        (_points[player.PlayerId], tale.Kills, tale.Techs) = ((uint)Math.Max(0, player.Score), player.Kills, (uint)player.ResearchedTechs.Count);
        if (_tale.FirstBlood == 0 && player.Kills > 0) (_tale.FirstBlood, _tale.FirstBloodTurn) = (player.PlayerId, frame.Turn);
        if (player.Alive || !_out.Add(player.PlayerId)) continue;
        // The line of who goes out ends where they fell.
        (tale.OutAt, tale.Left) = (frame.Turn, frame.Event == ReplayEvent.Elimination && frame.Player == player.PlayerId);
      }
      foreach (var (id, tale) in _tales) {
        var (units, had) = (_units.GetValueOrDefault(id), _before.GetValueOrDefault(id));
        // Who sends a unit away hasn't lost it, and who is out has lost much more than units.
        if (units < had && !_out.Contains(id) && (frame.Player != id || frame.Event == ReplayEvent.Fight)) tale.Lost += had - units;
        (tale.MostUnits, tale.Giants) = (Math.Max(tale.MostUnits, units), Math.Max(tale.Giants, _giants.GetValueOrDefault(id)));
      }
    }

    private void Tell(PlayerTale actor, ReplayFrame frame) {
      switch (frame.Event) {
        case ReplayEvent.Move:
          actor.Steps += (uint)MatchExtensions.Distance(frame.From, frame.To);
          break;
        case ReplayEvent.Fight:
          actor.Attacks++;
          break;
        case ReplayEvent.Train:
          actor.Trained++;
          break;
        case ReplayEvent.Build when (BuildingType)frame.Numbers[0] is not (BuildingType.Fruit or BuildingType.Hunting or BuildingType.Fishing or BuildingType.Road or BuildingType.Bridge):
          actor.Built++;
          break;
        case ReplayEvent.Capture: {
          var place = ((uint)frame.From.Y * replay.GridSize) + (uint)frame.From.X;
          if (frame.Numbers[0] == 0) {
            actor.Villages++;
            break;
          }
          actor.Taken++;
          _changes[place] = _changes.GetValueOrDefault(place) + 1;
          if (!new Tile { Raw = _tiles[place] }.GetCustomData<CityData>().Capital) break;
          actor.CapitalsTaken++;
          if (_tales.TryGetValue(frame.Numbers[0], out var loser)) loser.LostCapital = true;
          break;
        }
        default: break;
      }
    }

    private void Lay(TileUpdate update) {
      Count(new TroopData { Raw = _troops[update.Index] }, -1);
      (_tiles[update.Index], _troops[update.Index]) = (update.Tile, update.Troop);
      var (tile, troop) = (new Tile { Raw = update.Tile }, new TroopData { Raw = update.Troop });
      Count(troop, 1);
      if (Construction.IsPort(tile) && _tales.TryGetValue((uint)tile.Owner, out var harbor)) harbor.Sailed = true;
      if (troop.IsValid() && _pieces[troop.Type].Skills.HasSkill(Skill.Carry) && _tales.TryGetValue(troop.Player, out var sailor)) sailor.Sailed = true;
    }

    /// <summary>The tail of a centipede comes and goes with it: it isn't a unit of its own.</summary>
    private void Count(TroopData troop, int change) {
      if (!troop.IsValid() || troop.Type == TroopType.Segment) return;
      _units[troop.Player] = (uint)(_units.GetValueOrDefault(troop.Player) + change);
      if (_pieces[troop.Type].Super) _giants[troop.Player] = (uint)(_giants.GetValueOrDefault(troop.Player) + change);
    }
  }
}
