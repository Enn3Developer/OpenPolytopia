namespace OpenPolytopia;

using Godot;
using Updates;

/// <summary>The parcel on the table of the first screen, and when it's time to open it.</summary>
public partial class StartScreen {
  private readonly ParcelWindow _parcelWindow = new();
  /// <summary>The table. Somebody who only wants to see the profiles can do without it.</summary>
  private MenuBackdrop? _backdrop;
  private Button _parcelButton = null!;
  /// <summary>Which version the parcel on the table is about, and whether it has come back.</summary>
  private (string? Version, bool IsReturned) _parcel;
  private ParcelOffer _offer = null!;

  private void WaitForPost() {
    _backdrop = GetNodeOrNull<MenuBackdrop>("Backdrop");
    _offer = new ParcelOffer(_parcelWindow, (words, isBad) => SetStatus(words, isBad ? UiTheme.Danger : UiTheme.Brass));
    // What one touches is a button in front of the parcel: it's below everything else that is on the screen.
    _parcelButton = new Button { Flat = true, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, Visible = false };
    foreach (var state in (string[])["normal", "hover", "pressed", "focus"]) _parcelButton.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    _parcelButton.Pressed += () => {
      _backdrop?.TouchParcel();
      _parcelWindow.Open();
    };
    GetNode("Shade").AddSibling(_parcelButton);
    if (Postman.Instance is not { } postman) return;
    // What has arrived before the first screen has been there for a while.
    ShowParcel(lands: false);
    postman.Changed += OnPost;
    postman.OpenTheDoor();
  }

  private void OnPost() {
    ShowParcel(lands: true);
    _offer.Read();
  }

  private void ShowParcel(bool lands) {
    var update = Postman.Instance!.Delivery is { HasParcel: true } delivery ? delivery.Update : null;
    (string? Version, bool IsReturned) now = (update?.News!.Version, update?.Stage == Stage.Returned);
    if (now == _parcel) return;
    _parcel = now;
    _backdrop?.ShowParcel(now.Version, lands);
    _parcelButton.TooltipText = $"Version {now.Version} has arrived";
    // Something that didn't work isn't only for whoever happens to click on it.
    if (now.IsReturned) _parcelWindow.Open();
  }

  /// <summary>It follows the parcel, that moves as long as somebody looks around.</summary>
  public override void _Process(double delta) {
    if (_backdrop?.ParcelOnScreen is not { } place) {
      _parcelButton.Visible = false;
      return;
    }
    _parcelButton.Visible = true;
    (_parcelButton.Position, _parcelButton.Size) = (place.Position, place.Size);
  }
}
