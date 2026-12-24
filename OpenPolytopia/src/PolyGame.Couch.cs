namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>Several people at the same computer: at the end of a turn the lid of the box falls, and the next one takes it away.</summary>
public partial class PolyGame {
  private const double PASS_DELAY = 0.9;

  private BoxLid _lid = null!;
  /// <summary>Somebody else is sitting down: what comes next is for them.</summary>
  private bool _passing;

  /// <summary>Whether there is somebody else at this computer who plays in this match.</summary>
  private bool IsShared => _network.AtHome && !_state.IsSpectator && _state.Players.Count(p => !p.IsBot) > 1;

  private void BuildLid() {
    var layer = new CanvasLayer { Name = "LidLayer", Layer = 30 };
    AddChild(layer);
    _lid = new BoxLid();
    layer.AddChild(_lid);
    _lid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    _lid.OnLeft += ReturnToLobby;
    Sub(() => _network.OnSatDown += OnSatDown, () => _network.OnSatDown -= OnSatDown);
  }

  /// <summary>When it's somebody else's turn, and they are here, what is on screen is not for the one who is looking.</summary>
  private void MaybePassTheComputer() {
    if (!IsShared || IsCatchingUp || _state.Over || _state.IsMyTurn || _state.CurrentPlayer is not { IsBot: false, Alive: true } next) return;
    // Whoever has just played wants to see how it ended.
    GetTree().CreateTimer(PASS_DELAY).Timeout += () => {
      if (IsInstanceValid(this) && IsInsideTree() && !_lid.IsDown && !_state.Over && _state.CurrentPlayerId == next.PlayerId) AskFor(next, _state.Turn, falls: true);
    };
  }

  private void AskFor(GamePlayerData player, uint turn, bool falls) =>
    _lid.Ask(_story.PlayerName(player.PlayerId), (TribeType)player.Tribe, TechCatalog.PlayerColor(player.PlayerId), turn, () => {
      if (player.PlayerId == _state.MyPlayerId) _lid.Open();
      else _network.SitDown(_state.GameId, player.PlayerId);
    }, falls);

  private void OnSatDown(ulong gameId) {
    if (gameId == _state.GameId && gameId != 0) _passing = true;
  }

  /// <summary>Everything about the match starts over, in the eyes of who is there now. The lid stays until it's ready.</summary>
  private void ChangeSeats() {
    NetworkNode.JustSatDown = true;
    GetTree().ChangeSceneToFile("res://src/PolyGame.tscn");
  }

  /// <summary>
  /// A match that several people play opens with the lid on: somebody has to say that they are the one who can look. Who has just
  /// done it sees it go away.
  /// </summary>
  private void UncoverTheTable(GameStatePacket now) {
    var sure = NetworkNode.JustSatDown;
    NetworkNode.JustSatDown = false;
    if (!IsShared || now.Over || _state.MyPlayer is not { } me) return;
    var asked = now.Players.FirstOrDefault(p => p.PlayerId == now.CurrentPlayer && p is { IsBot: false, Alive: true }) ?? me;
    AskFor(asked, now.Turn, falls: false);
    if (sure && asked.PlayerId == _state.MyPlayerId) _lid.Open();
  }
}
