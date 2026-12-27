namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The table on which a match is played again: a board of its own, and nobody who would hide their cards.</summary>
internal sealed partial class ReplayTable : Node3D {
  /// <summary>From here on there is no time to read numbers, and no point in hearing noises.</summary>
  private const float BLUR = 8f;
  /// <summary>Up to here one can hear and read everything.</summary>
  private const float CLEAR = 2f;
  /// <summary>Whoever only watches doesn't want to be shaken as much as somebody who fights.</summary>
  private const float SHAKE = 0.7f;

  private readonly BoardRenderer _board = new() { Name = "BoardRenderer" };
  private readonly IsometricCamera _camera;
  private readonly MatchStory _story;
  private float _speed = 1f;

  public ClientGameState State { get; } = new();

  /// <summary>Something worth a line, in its color, as long as there is time to read it.</summary>
  public event Action<string, Color>? OnNews;

  /// <summary>How long somebody needs who is on their way, see <see cref="MatchStory.Walk"/>.</summary>
  public float Walk => _story.Walk;

  /// <summary>How fast everything on it happens.</summary>
  public float Speed {
    set {
      (_speed, _board.Pace) = (value, value);
      _story.Silent = !IsClear;
    }
  }
  private bool IsClear => _speed <= CLEAR;

  /// <param name="size">How large the board is.</param>
  public ReplayTable(uint size) {
    Name = "ReplayTable";
    _camera = new IsometricCamera { Name = "IsometricCamera", PansWithArrows = false, Board = _board };
    _story = new MatchStory(State, _board);
    AddChild(_board);
    AddChild(_camera);
    _camera.ConfigureBounds(size);
  }

  public override void _Ready() {
    _story.OnNews += (news, color, loud) => { if (loud || IsClear) OnNews?.Invoke(news, color); };
    _story.OnShake += (strength, time) => { if (_speed < BLUR) _camera.Shake(strength * SHAKE, time / _speed); };
    _story.Listen();
  }

  public void ShowAll(float above, float below) => _camera.ShowWholeBoard(above, below);

  /// <summary>Lays the board as it was at some moment, without telling what happened in between.</summary>
  public void Lay(GameStatePacket still) {
    // Nobody is watching with an account of their own: every card is on the table.
    State.LoadState(still, uint.MaxValue);
    _board.Effects.Sweep();
    _board.RenderFull(State);
  }

  public void Tell(ReplayFrame frame) {
    if (IsClear) MakeNoise(frame);
    if (frame.ToPacket(State.GameId) is { } news) {
      _story.Tell(news);
      return;
    }
    State.ApplyTurnStarted(new TurnStartedPacket { Turn = frame.Turn, PlayerId = frame.CurrentPlayer, Update = frame.Update });
    _board.RefreshTiles(State, frame.Update.Tiles.Select(tile => tile.Index));
  }

  public void Celebrate(uint winner) => _board.Endings.Celebrate(State, winner);

  private void MakeNoise(ReplayFrame frame) {
    if (SoundManager.Instance is not { } sounds) return;
    switch (frame.Event) {
      case ReplayEvent.Move when State.IsInside(frame.From) && State.Troops[frame.From].Type.Floats(): sounds.PlaySplash(); break;
      case ReplayEvent.Move: sounds.PlayMove(); break;
      case ReplayEvent.Fight: sounds.PlayAttack(); break;
      case ReplayEvent.Train: sounds.PlayTrain(); break;
      case ReplayEvent.Research: sounds.PlayTech(); break;
      case ReplayEvent.Capture: sounds.PlayCapture(); break;
    }
  }
}
