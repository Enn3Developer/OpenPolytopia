namespace OpenPolytopia;

using System;
using Updates;

/// <summary>
/// A server that turns somebody away because of their version is the best reason for a new one. If there is one that helps, this is
/// the moment to open the parcel; if there isn't, it's the server that is behind, and that is worth knowing too.
/// </summary>
/// <param name="window">Where the parcel is opened.</param>
/// <param name="say">Tells the player what has come out: the words, and whether it's bad news.</param>
internal sealed class ParcelOffer(ParcelWindow window, Action<string, bool> say) {
  private ServerAddress _server;
  private DateTime? _since;

  /// <summary>It has just happened.</summary>
  public void TurnedAway(ServerAddress server) {
    (_server, _since) = (server, DateTime.Now);
    Postman.Instance?.Look();
    Read();
  }

  /// <summary>There is something new to say about the updates.</summary>
  public void Read() {
    if (_since is not { } since || Postman.Instance?.Delivery is not { } delivery) return;
    if (delivery is { HasParcel: true, IsForeign: true, Update.Stage: not Stage.Returned }) {
      _since = null;
      say($"{_server} runs another version. A newer one is waiting in the parcel", false);
      window.Open($"Different version on {_server}. This update might match.");
    }
    // Somebody has looked after it happened, and there is nothing newer than this.
    else if (delivery.Update is { Stage: Stage.Resting, Trouble: Trouble.None, Looked: { } looked } && looked >= since) {
      _since = null;
      say($"You are on the latest ({delivery.Version}). {_server} is still on an older version.", true);
    }
  }
}
