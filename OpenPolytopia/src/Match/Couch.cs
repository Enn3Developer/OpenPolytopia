namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>Several people at the same computer: at the end of a turn the lid of the box falls, and the next one takes it away.</summary>
internal sealed partial class Couch : CanvasLayer {
  private const int ABOVE_EVERYTHING = 30;
  private const double PASS_DELAY = 0.9;

  private readonly Session _session = Session.Current;
  private readonly ClientGameState _state;

  internal BoxLid Lid { get; } = new();

  /// <summary>Raised when somebody would rather go back to the lobby.</summary>
  public event Action? Left;

  public Couch(ClientGameState state) {
    (_state, Name, Layer) = (state, "Couch", ABOVE_EVERYTHING);
    this.Cover(Lid).OnLeft += () => Left?.Invoke();
  }

  /// <summary>Whether there is somebody else at this computer who plays in this match.</summary>
  public bool IsShared => _session.AtHome && !_state.IsSpectator && _state.Players.Count(player => !player.IsBot) > 1;

  /// <summary>Whether nobody can see the board.</summary>
  public bool IsCovered => Lid.IsDown;

  /// <summary>When it's somebody else's turn, and they are here, what is on screen is not for the one who is looking.</summary>
  public void PassOn() {
    if (!IsShared || _state.Over || _state.IsMyTurn || _state.CurrentPlayer is not { IsBot: false, Alive: true } next) return;
    // Whoever has just played wants to see how it ended.
    GetTree().CreateTimer(PASS_DELAY).Timeout += () => {
      if (IsInstanceValid(this) && IsInsideTree() && !IsCovered && !_state.Over && _state.CurrentPlayerId == next.PlayerId) AskFor(next, _state.Turn, falls: true);
    };
  }

  /// <summary>
  /// A match that several people play opens with the lid on: somebody has to say that they are the one who can look. Who has just
  /// done it sees it go away.
  /// </summary>
  public void Uncover(GameStatePacket now) {
    var isSure = _session.JustSatDown;
    _session.JustSatDown = false;
    if (!IsShared || now.Over || _state.MyPlayer is not { } me) return;
    var asked = now.Players.FirstOrDefault(player => player.PlayerId == now.CurrentPlayer && player is { IsBot: false, Alive: true }) ?? me;
    AskFor(asked, now.Turn, falls: false);
    if (isSure && asked.PlayerId == _state.MyPlayerId) Lid.Open();
  }

  private void AskFor(GamePlayerData player, uint turn, bool falls) =>
    Lid.Ask(People.NameOf(player), Edition.Of(player), _state.ColorOf(player.PlayerId), turn, () => {
      if (player.PlayerId == _state.MyPlayerId) Lid.Open();
      else _session.SitDown(_state.GameId, player.PlayerId);
    }, falls);
}
