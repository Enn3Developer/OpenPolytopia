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
      say($"{_server} plays another version of the game. There is a newer one in the parcel", false);
      window.Open($"{_server} plays another version, and this could be it.");
    }
    // Somebody has looked after it happened, and there is nothing newer than this.
    else if (delivery.Update is { Stage: Stage.Resting, Trouble: Trouble.None, Looked: { } looked } && looked >= since) {
      _since = null;
      say($"{_server} plays an older version of the game: you have the last one ({delivery.Version})", true);
    }
  }
}
