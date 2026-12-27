namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>A finished match as it has been filmed: what happened when, how fast it runs, and where it is now. It knows nothing about boards and buttons.</summary>
internal sealed class Film {
  /// <summary>Seconds that nobody minds to spend on a match that is over: longer ones start faster.</summary>
  private const float PATIENCE = 150f;
  /// <summary>Between somebody who gets there and whatever comes next.</summary>
  private const float BREATH = 0.14f;
  /// <summary>How far it may fall behind, in seconds, when a board takes long to lay: that slows the match down, and not the whole game.</summary>
  private const float LAG = 0.25f;

  private static readonly float[] _speeds = [1f, 2f, 4f, 8f, 16f];

  private readonly MatchReplayPacket _packet;
  private readonly IReadOnlyList<ReplayFrame> _frames;
  /// <summary>When every frame begins, in seconds at normal speed, and when the last one ends.</summary>
  private readonly float[] _starts;
  private int _speed;
  /// <summary>How long the last one stays, and how much of that is left.</summary>
  private float _stay, _left;

  public Film(MatchReplayPacket packet) {
    _packet = packet;
    _frames = Replay.Read(packet)?.Frames ?? [];
    // The frames only know what changes: names, tribes, teams and paints come with the replay.
    var known = packet.Players.ToDictionary(player => player.PlayerId);
    foreach (var player in _frames.SelectMany(frame => frame.Update.Players)) {
      if (known.TryGetValue(player.PlayerId, out var meta)) (player.Name, player.Tribe, player.TeamId, player.Paint, player.Kit) = (meta.Name, meta.Tribe, meta.TeamId, meta.Paint, meta.Kit);
    }
    _starts = new float[_frames.Count + 1];
    for (var i = 0; i < _frames.Count; i++) _starts[i + 1] = _starts[i] + (i == 0 ? 0f : LengthOf(_frames[i]));
    _speed = Array.FindIndex(_speeds, speed => Length / speed <= PATIENCE) is >= 0 and var enough ? enough : _speeds.Length - 1;
    JumpTo(1);
  }

  /// <summary>Whether there is something to see, and whether it's more than one picture.</summary>
  public bool IsEmpty => _frames.Count == 0;
  public bool IsMoving => _frames.Count > 1;
  /// <summary>How long it is, in seconds at normal speed.</summary>
  private float Length => _starts[^1];
  public uint LastTurn => _frames[^1].Turn;

  /// <summary>How many frames have been told so far.</summary>
  public int Told { get; private set; }
  /// <summary>Whether the last one has been told, and whether everybody has had the time to see it.</summary>
  public bool IsAtTheEnd => Told >= _frames.Count;
  public bool IsOver => IsAtTheEnd && _left <= 0f;
  /// <summary>Whether it's time for the next one.</summary>
  public bool IsDue => !IsAtTheEnd && _left <= 0f;

  /// <summary>Where it is, from 0 to 1.</summary>
  public float Moment => Length <= 0f ? 1f : Mathf.Lerp(_starts[Told], _starts[Math.Max(0, Told - 1)], _stay > 0f ? Mathf.Clamp(_left / _stay, 0f, 1f) : 0f) / Length;

  public float Speed => _speeds[_speed];
  public void ChangeSpeed() => _speed = (_speed + 1) % _speeds.Length;

  /// <summary>Some time goes by.</summary>
  public void Pass(float seconds) => _left = Mathf.Max(_left - (seconds * Speed), -LAG * Speed);

  /// <summary>Takes the next frame.</summary>
  public ReplayFrame Next() {
    var frame = _frames[Told++];
    _stay = LengthOf(frame);
    _left += _stay;
    return frame;
  }

  /// <summary>Not everybody walks as fast as wood hops: the last frame stays until they are there.</summary>
  /// <param name="walk">How long they need.</param>
  public void WaitFor(float walk) {
    var longer = walk + BREATH - _stay;
    if (walk <= 0f || longer <= 0f) return;
    (_stay, _left) = (_stay + longer, _left + longer);
  }

  /// <summary>Goes to when so many frames have been told: at least the first one, or there would be no board.</summary>
  public void JumpTo(int told) => (Told, _left) = (Math.Clamp(told, Math.Min(1, _frames.Count), _frames.Count), 0f);

  /// <summary>How many frames have been told at a moment from 0 to 1.</summary>
  public int At(float moment) {
    var at = Array.BinarySearch(_starts, moment * Length);
    return Math.Max(1, at >= 0 ? at : ~at - 1);
  }

  /// <summary>How many have been told at the beginning of the next turn; or, the other way round, of this one, and then of the one before.</summary>
  public int TurnFrom(int told, bool forward) {
    bool Begins(int i) => i == 0 || _frames[i].Turn != _frames[i - 1].Turn;
    return 1 + (forward
      ? Enumerable.Range(told, _frames.Count - told).FirstOrDefault(Begins, _frames.Count - 1)
      : Enumerable.Range(0, Math.Max(0, told - 1)).LastOrDefault(Begins, 0));
  }

  /// <summary>Seconds that a frame needs to be understood.</summary>
  private static float LengthOf(ReplayFrame frame) => frame.Event switch {
    ReplayEvent.Move => BREATH + (0.17f * MatchExtensions.Distance(frame.From, frame.To)),
    ReplayEvent.Fight => 0.65f,
    // Whoever goes needs some time to do it.
    ReplayEvent.Capture => frame.ToPacket(0) is CityCapturedPacket { EliminatedPlayer: not 0 } ? 1.90f : 0.90f,
    ReplayEvent.Elimination => 1.90f,
    ReplayEvent.Research or ReplayEvent.Reward or ReplayEvent.Diplomacy or ReplayEvent.Board => 0.50f,
    ReplayEvent.Build or ReplayEvent.Train or ReplayEvent.Action => 0.36f,
    ReplayEvent.Turn => 0.28f,
    _ => 0.60f,
  };

  /// <summary>The whole match as it is now, for somebody who hasn't seen anything of it.</summary>
  public GameStatePacket Still() {
    var cells = _packet.GridSize * _packet.GridSize;
    var last = _frames[Told - 1];
    var players = _packet.Players.ToDictionary(player => player.PlayerId, player => new GamePlayerData {
      PlayerId = player.PlayerId, Name = player.Name, Tribe = player.Tribe, TeamId = player.TeamId, Alive = true, Paint = player.Paint, Kit = player.Kit
    });
    var still = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = _packet.GameId, WorldSize = _packet.GridSize, IsSpectator = true, Turn = last.Turn, CurrentPlayer = last.CurrentPlayer,
      // Only where there was some fog is there a lighthouse to find.
      FogEnabled = _frames.Any(frame => frame.Update.Players.Any(player => player.Lighthouses != 0)),
      Tiles = new ulong[cells], Troops = new uint[cells], TileOverlays = new byte[cells], TroopStatuses = new byte[cells], TroopNotes = new uint[cells], BuiltTurns = new uint[cells],
    };
    foreach (var update in _frames.Take(Told).Select(frame => frame.Update)) {
      foreach (var tile in update.Tiles) {
        (still.Tiles[tile.Index], still.Troops[tile.Index], still.TileOverlays[tile.Index]) = (tile.Tile, tile.Troop, tile.Overlay);
        (still.TroopStatuses[tile.Index], still.TroopNotes[tile.Index], still.BuiltTurns[tile.Index]) = (tile.TroopStatus, tile.TroopNote, tile.BuiltTurn);
      }
      foreach (var player in update.Players) players[player.PlayerId] = player;
    }
    still.Players = [.. players.Values];
    return still;
  }

  /// <summary>The points of everybody at the beginning of each turn, and at the end.</summary>
  public List<ReplayTimeline.Sample> Scores() {
    var samples = new List<ReplayTimeline.Sample>();
    var scores = _packet.Players.ToDictionary(player => player.PlayerId, _ => 0);
    var turn = 0u;
    void Take(int frame) => samples.Add(new(Length <= 0f ? 0f : _starts[frame] / Length, turn, [.. _packet.Players.Select(player => scores[player.PlayerId])]));
    for (var i = 0; i < _frames.Count; i++) {
      foreach (var player in _frames[i].Update.Players) scores[player.PlayerId] = player.Alive ? player.Score : 0;
      if (_frames[i].Turn == turn) continue;
      turn = _frames[i].Turn;
      Take(i);
    }
    Take(_frames.Count);
    return samples;
  }
}
