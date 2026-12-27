namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The board with everything on it: the land and its cities, the troops, and what is written down about each tile. There is more to a troop
/// than the piece on its tile, so it's moved and taken away here, and nothing that belongs to it is left behind.
/// </summary>
public sealed class Board {
  private readonly TroopNote[] _notes;
  private readonly byte[] _overlays;
  private readonly byte[] _statuses;
  private readonly uint[] _builtTurns;
  /// <summary>The segments behind every head of a centipede that has some, the closest first.</summary>
  private readonly Dictionary<uint, List<uint>> _tails = [];

  public Grid Grid { get; }
  public CityManager Cities { get; }
  public TroopManager Troops { get; }

  /// <summary>One with nothing on it yet.</summary>
  public Board(uint size, GameData data) : this(new Grid(size), data) { }

  private Board(Grid grid, GameData data) : this(grid, new CityManager(grid), new TroopManager(grid.Size, data.Troops)) { }

  /// <summary>One on which somebody has already laid out some land, and maybe a few cities and troops.</summary>
  public Board(Grid grid, CityManager cities, TroopManager troops) {
    ArgumentNullException.ThrowIfNull(grid);
    ArgumentNullException.ThrowIfNull(cities);
    ArgumentNullException.ThrowIfNull(troops);
    if (troops.Size != grid.Size)
      throw new ArgumentException($"the land has {grid.Size} tiles on each side, and the troops have {troops.Size}", nameof(troops));
    (Grid, Cities, Troops) = (grid, cities, troops);
    var tiles = grid.Size * grid.Size;
    (_notes, _overlays, _statuses, _builtTurns) = (new TroopNote[tiles], new byte[tiles], new byte[tiles], new uint[tiles]);
  }

  public bool IsInside(Vector2I position) => (uint)position.X < Grid.Size && (uint)position.Y < Grid.Size;

  // What is written down about the tiles ------------------------------------------------------------------------------

  /// <summary>What lies on top of the land.</summary>
  public TileOverlay GetOverlay(Vector2I position) =>
    IsInside(position) ? GetOverlay(Grid.GridPositionToIndex(position)) : TileOverlay.None;

  /// <inheritdoc cref="GetOverlay(Vector2I)"/>
  public TileOverlay GetOverlay(uint index) => index < _overlays.Length ? (TileOverlay)_overlays[index] : TileOverlay.None;

  public void SetOverlay(Vector2I position, TileOverlay overlay) {
    if (IsInside(position)) _overlays[Grid.GridPositionToIndex(position)] = (byte)overlay;
  }

  /// <summary>All of them, as the rules for movement want them. Nobody writes in there.</summary>
  internal byte[] Overlays => _overlays;

  public byte[] CopyOverlays() => [.. _overlays];

  /// <summary>The turn a building went up; 0 when there is none, or nobody remembers.</summary>
  public uint GetBuiltTurn(Vector2I position) => IsInside(position) ? _builtTurns[Grid.GridPositionToIndex(position)] : 0;

  /// <inheritdoc cref="GetBuiltTurn(Vector2I)"/>
  public uint GetBuiltTurn(uint index) => index < _builtTurns.Length ? _builtTurns[index] : 0;

  public void SetBuiltTurn(uint index, uint turn) => _builtTurns[index] = turn;

  // What is written down about the troops -----------------------------------------------------------------------------

  /// <summary>What has happened to a troop.</summary>
  public TroopStatusFlags GetTroopStatus(Vector2I position) =>
    IsInside(position) ? GetTroopStatus(Grid.GridPositionToIndex(position)) : TroopStatusFlags.None;

  /// <inheritdoc cref="GetTroopStatus(Vector2I)"/>
  public TroopStatusFlags GetTroopStatus(uint index) =>
    index < _statuses.Length ? (TroopStatusFlags)_statuses[index] : TroopStatusFlags.None;

  public void SetTroopStatus(Vector2I position, TroopStatusFlags status) {
    if (IsInside(position)) _statuses[Grid.GridPositionToIndex(position)] = (byte)status;
  }

  public void AddTroopStatus(Vector2I position, TroopStatusFlags status) => SetTroopStatus(position, GetTroopStatus(position) | status);
  public void ClearTroopStatus(Vector2I position, TroopStatusFlags status) => SetTroopStatus(position, GetTroopStatus(position) & ~status);

  /// <summary>All of them, as the rules for movement want them. Nobody writes in there.</summary>
  internal byte[] Statuses => _statuses;

  public byte[] CopyStatuses() => [.. _statuses];

  /// <summary>What a troop carries along, and its place in a centipede.</summary>
  public TroopNote GetTroopNote(Vector2I position) => IsInside(position) ? GetTroopNote(Grid.GridPositionToIndex(position)) : default;

  /// <inheritdoc cref="GetTroopNote(Vector2I)"/>
  public TroopNote GetTroopNote(uint index) {
    if (index >= _notes.Length) return default;
    var note = _notes[index];
    (note.Tail, note.Dragged) = PlaceInCentipede(index);
    return note;
  }

  public void ModifyTroopNote(Vector2I position, ActionRef<TroopNote> callback) =>
    ModifyTroopNote(Grid.GridPositionToIndex(position), callback);
  public void ModifyTroopNote(uint index, ActionRef<TroopNote> callback) => callback(ref _notes[index]);

  /// <summary>Turns a troop towards somewhere, one of <see cref="Compass.Points"/>.</summary>
  public void Face(Vector2I position, Vector2I way) => ModifyTroopNote(position, (ref TroopNote note) => note.Facing = way);

  // Troops that come and go -------------------------------------------------------------------------------------------

  /// <summary>
  /// The only way for a troop to get to another tile on its own feet: everything about it comes along, and what it may still do stays as it
  /// is. The head of a centipede drags its segments behind it, and each goes where the one in front of it was.
  /// </summary>
  public void Move(Vector2I from, Vector2I to) {
    var free = Grid.GridPositionToIndex(from);
    Shift(free, Grid.GridPositionToIndex(to));
    if (!_tails.Remove(free, out var tail)) return;
    for (var i = 0; i < tail.Count; i++) {
      Shift(tail[i], free);
      Troops.ModifyTroop(free, (ref TroopData segment) => segment.Moved = true);
      (tail[i], free) = (free, tail[i]);
    }
    _tails[Grid.GridPositionToIndex(to)] = tail;
    LineUp(to);
  }

  /// <summary>
  /// The way for a troop that is moved by somebody else. A part of a centipede keeps its place in it, and the others stay where they are.
  /// </summary>
  public void Push(Vector2I from, Vector2I to) {
    var (old, now) = (Grid.GridPositionToIndex(from), Grid.GridPositionToIndex(to));
    Shift(old, now);
    if (_tails.Remove(old, out var tail)) _tails[now] = tail;
    foreach (var segments in _tails.Values) {
      var place = segments.IndexOf(old);
      if (place >= 0) segments[place] = now;
    }
    LineUp(WholeBodyOf(to)[0]);
  }

  /// <summary>
  /// A centipede that has eaten goes on without its tail: a new segment grows where its head was, in front of the others.
  /// </summary>
  public void Grow(Vector2I from, Vector2I to) {
    var index = Grid.GridPositionToIndex(from);
    Shift(index, Grid.GridPositionToIndex(to));
    Troops.SpawnTroop(from, Troops[to].Player, 0, TroopType.Segment);
    Troops.ModifyTroop(from, (ref TroopData segment) => (segment.Moved, segment.Attacked) = (true, true));
    if (!_tails.Remove(index, out var tail)) tail = [];
    tail.Insert(0, index);
    _tails[Grid.GridPositionToIndex(to)] = tail;
    LineUp(to);
  }

  /// <summary>
  /// Takes a troop off the board, with its place in its city. The segments behind a part of a centipede go on as one of their own.
  /// </summary>
  public void Remove(Vector2I position) {
    var index = Grid.GridPositionToIndex(position);
    if (!Troops[index].IsValid()) return;
    LeaveHome(Troops[index]);
    (_notes[index], _statuses[index]) = (default, 0);
    Troops.DeleteTroop(position);
    if (CutTail(position) is { Count: > 0 } behind) GrowHead(behind);
  }

  /// <summary>Gives a troop a city to belong to, or none; independent ones answer to nobody.</summary>
  public void MoveIn(Vector2I position, uint cityId) {
    LeaveHome(Troops[position]);
    if (Troops[Troops[position].Type].Skills.HasSkill(Skill.Independent)) cityId = 0;
    Troops.ModifyTroop(position, (ref TroopData troop) => troop.City = cityId);
    if (cityId != 0) Cities.ModifyCity(cityId, (ref CityData city) => city.Troops++);
  }

  /// <summary>Frees the place that a troop takes up in its city.</summary>
  private void LeaveHome(TroopData troop) {
    if (troop.City != 0) Cities.ModifyCity(troop.City, (ref CityData city) => city.Troops--);
  }

  private void Shift(uint from, uint to) {
    if (Troops[to].IsValid()) throw new InvalidOperationException($"There is somebody on tile {to} already");
    Troops.SetRaw(to, Troops[from].Raw);
    Troops.SetRaw(from, 0);
    (_notes[to], _notes[from]) = (_notes[from], default);
    (_statuses[to], _statuses[from]) = (_statuses[from], 0);
  }

  // Centipedes: a head that takes the orders, and segments that walk in the footsteps of the one in front --------------

  /// <summary>What hangs from the head of a centipede, the closest first; nothing for any other troop.</summary>
  public IReadOnlyList<Vector2I> SegmentsOf(Vector2I head) =>
    IsInside(head) && _tails.TryGetValue(Grid.GridPositionToIndex(head), out var tail) ? [.. tail.Select(Grid.IndexToGridPosition)] : [];

  /// <summary>All the tiles of the centipede that has a part on this one, head first; any other troop is alone.</summary>
  public IReadOnlyList<Vector2I> WholeBodyOf(Vector2I position) {
    var index = Grid.GridPositionToIndex(position);
    foreach (var (head, segments) in _tails) {
      if (head == index || segments.Contains(index)) return [Grid.IndexToGridPosition(head), .. segments.Select(Grid.IndexToGridPosition)];
    }
    return [position];
  }

  /// <summary>Takes a part out of its centipede. Returns what was hanging from it, and isn't a part of anything any more.</summary>
  internal List<Vector2I> CutTail(Vector2I position) {
    var index = Grid.GridPositionToIndex(position);
    if (_tails.Remove(index, out var tail)) return [.. tail.Select(Grid.IndexToGridPosition)];
    foreach (var (head, segments) in _tails) {
      var place = segments.IndexOf(index);
      if (place < 0) continue;
      var behind = segments[(place + 1)..];
      segments.RemoveRange(place, segments.Count - place);
      if (segments.Count == 0) _tails.Remove(head);
      return [.. behind.Select(Grid.IndexToGridPosition)];
    }
    return [];
  }

  /// <summary>
  /// Makes a centipede out of segments that have lost theirs: the first one is the head from now on, with the wounds it had.
  /// </summary>
  internal void GrowHead(IReadOnlyList<Vector2I> parts) {
    var head = parts[0];
    var wounds = Troops.MaxHpOf(Troops[head]) - Math.Min(Troops[head].Hp, Troops.MaxHpOf(Troops[head]));
    Troops.ModifyTroop(head, (ref TroopData part) => part.Type = TroopType.Centipede);
    var maxHp = Troops.MaxHpOf(Troops[head]);
    Troops.ModifyTroop(head, (ref TroopData part) => part.Hp = maxHp - wounds);
    if (parts.Count > 1) Tie(head, parts.Skip(1));
  }

  /// <summary>Hangs some segments behind a head.</summary>
  internal void Tie(Vector2I head, IEnumerable<Vector2I> segments) =>
    _tails[Grid.GridPositionToIndex(head)] = [.. segments.Select(Grid.GridPositionToIndex)];

  /// <summary>Every segment looks at the part it hangs from.</summary>
  internal void LineUp(Vector2I head) {
    var front = head;
    foreach (var segment in SegmentsOf(head)) {
      Face(segment, Compass.Towards(segment, front));
      front = segment;
    }
  }

  /// <summary>How many segments follow a part of a centipede, and whether it follows somebody itself.</summary>
  private (uint Behind, bool Dragged) PlaceInCentipede(uint index) {
    if (_tails.TryGetValue(index, out var tail)) return ((uint)tail.Count, false);
    foreach (var segments in _tails.Values) {
      var place = segments.IndexOf(index);
      if (place >= 0) return ((uint)(segments.Count - place - 1), true);
    }
    return (0, false);
  }

  // Put away and laid out again ---------------------------------------------------------------------------------------

  internal Dictionary<uint, uint>? Notes => Sparse(_notes.Select(note => note.Raw));
  internal Dictionary<uint, uint>? BuiltTurns => Sparse(_builtTurns);
  internal Dictionary<uint, uint[]>? Tails =>
    _tails.Count > 0 ? _tails.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()) : null;

  /// <summary>
  /// Writes down again what was written about the tiles; the centipedes take a closer look, see <see cref="OldMatches"/>.
  /// </summary>
  internal void Restore(GameSnapshot saved) {
    foreach (var (index, note) in saved.TroopNotes ?? []) {
      if (index < _notes.Length) _notes[index] = new TroopNote { Raw = note };
    }
    foreach (var (index, turn) in saved.BuiltTurns ?? []) {
      if (index < _builtTurns.Length) _builtTurns[index] = turn;
    }
    saved.TileOverlays?.CopyTo(_overlays, 0);
    saved.TroopStatuses?.CopyTo(_statuses, 0);
  }

  /// <summary>Keeps only the tiles that have something to say.</summary>
  private static Dictionary<uint, uint>? Sparse(IEnumerable<uint> values) {
    var written = new Dictionary<uint, uint>();
    var index = 0u;
    foreach (var value in values) {
      if (value != 0) written.Add(index, value);
      index++;
    }
    return written.Count > 0 ? written : null;
  }
}
