namespace OpenPolytopia;

using Godot;

/// <summary>A small parcel on the corner of a button, for the screens where there is no table to put a big one on.</summary>
internal sealed partial class ParcelSign : Button {
  private const float SIDE = 34f;

  private readonly ParcelWindow _window;

  public ParcelSign(ParcelWindow window) {
    _window = window;
    (ThemeTypeVariation, FocusMode, MouseDefaultCursorShape, CustomMinimumSize) = ("IconButton", FocusModeEnum.None, CursorShape.PointingHand, new Vector2(SIDE, SIDE));
    foreach (var state in (string[])["normal", "hover", "pressed", "hover_pressed"]) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
    var picture = Ui.Token("parcel", SIDE);
    AddChild(picture);
    picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
    (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (-SIDE + 10f, 10f, -SIDE + 10f, 10f);
    Pressed += () => {
      SoundManager.Instance?.PlayClick();
      _window.Open();
    };
  }

  public override void _EnterTree() {
    if (Postman.Instance is not { } postman) {
      Visible = false;
      return;
    }
    postman.Changed += Read;
    Read();
  }

  public override void _ExitTree() {
    if (Postman.Instance is { } postman) postman.Changed -= Read;
  }

  private void Read() {
    var delivery = Postman.Instance!.Delivery;
    Visible = delivery.HasParcel;
    if (Visible) TooltipText = $"A parcel has arrived: version {delivery.Update.News!.Version}";
  }
}
