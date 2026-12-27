namespace OpenPolytopia;

using System;
using Godot;
using Updates;

/// <summary>
/// The parcel on the table of the first screen. What one touches is a button in front of it, that follows the parcel as long as somebody looks around.
/// </summary>
internal sealed partial class ParcelOnTheTable : Button {
  /// <summary>The table. Somebody who only wants to see the profiles can do without it.</summary>
  private readonly MenuBackdrop? _table;
  private readonly ParcelWindow _window = null!;
  private readonly ParcelOffer _offer = null!;
  /// <summary>Which version it is about, and whether it has come back.</summary>
  private (string? Version, bool IsReturned) _parcel;

  public ParcelOnTheTable() { }

  /// <param name="table">Where it is.</param>
  /// <param name="window">What opens when somebody touches it.</param>
  /// <param name="say">Tells somebody on the screen what there is to know about a server and its version.</param>
  public ParcelOnTheTable(MenuBackdrop? table, ParcelWindow window, Action<string, bool> say) {
    (_table, _window, _offer) = (table, window, new ParcelOffer(window, say));
    (Flat, FocusMode, MouseDefaultCursorShape, Visible) = (true, FocusModeEnum.None, CursorShape.PointingHand, false);
    foreach (var state in (string[])["normal", "hover", "pressed", "focus"]) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    Pressed += () => {
      _table?.TouchParcel();
      _window.Open();
    };
  }

  public override void _Ready() {
    if (Postman.Instance is not { } postman) return;
    // What has arrived before the first screen has been there for a while.
    Look(lands: false);
    postman.Changed += OnPost;
    postman.OpenTheDoor();
  }

  public override void _ExitTree() {
    if (Postman.Instance is { } postman) postman.Changed -= OnPost;
  }

  /// <summary>A server speaks another language: maybe what is in the parcel helps.</summary>
  public void TurnedAway(ServerAddress server) => _offer.TurnedAway(server);

  private void OnPost() {
    Look(lands: true);
    _offer.Read();
  }

  /// <summary>Shows what there is to know about it now.</summary>
  /// <param name="lands">Whether it has just come through the door.</param>
  private void Look(bool lands) {
    var update = Postman.Instance!.Delivery is { HasParcel: true } delivery ? delivery.Update : null;
    (string? Version, bool IsReturned) now = (update?.News!.Version, update?.Stage == Stage.Returned);
    if (now == _parcel) return;
    _parcel = now;
    _table?.ShowParcel(now.Version, lands);
    TooltipText = $"Version {now.Version} has arrived";
    // Something that didn't work isn't only for whoever happens to click on it.
    if (now.IsReturned) _window.Open();
  }

  public override void _Process(double delta) {
    Visible = _table?.ParcelOnScreen != null;
    if (_table?.ParcelOnScreen is { } place) (Position, Size) = (place.Position, place.Size);
  }
}
