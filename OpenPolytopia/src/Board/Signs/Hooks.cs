namespace OpenPolytopia;

using Godot;

/// <summary>
/// Hangs signs by the middle of their bottom from points of the board. All of them move by the same whole pixels while the camera does, and so does the
/// board: they never tremble against each other, or against their cities. What counts are the pixels of the screen, which can be a lot smaller than the
/// ones that the interface is measured in.
/// </summary>
/// <param name="Camera">Who looks at the board.</param>
/// <param name="Screen">How large the screen is.</param>
/// <param name="Scale">How large signs are at the moment.</param>
/// <param name="Pixels">How many pixels there are for each one of the interface.</param>
internal readonly record struct Hooks(Camera3D Camera, Vector2 Screen, float Scale, float Pixels) {
  /// <summary>The part of a piece that tells what it is.</summary>
  private const float FACE_SHARE = 0.42f, FACE_WIDTH = 0.36f;
  /// <summary>The dial of a warrior: how far it goes from the middle, in tiles; and up and down on the screen, compared with that.</summary>
  private const float DIAL_WIDTH = 0.25f, DIAL_DEPTH = 0.66f, DIAL_ENDS = 0.24f;
  /// <summary>Signs have a shadow, too: a sign has left the screen only when that has.</summary>
  private const float EDGE = 8f;

  private readonly Vector2 _origin = Camera.UnprojectPosition(Vector3.Zero);

  /// <summary>How large a tile is on the screen.</summary>
  public float Tile => Screen.Y / Camera.Size;

  /// <param name="sign">What to hang.</param>
  /// <param name="anchor">From which point of the board.</param>
  /// <param name="scale">How large.</param>
  /// <param name="lift">How far above it.</param>
  /// <param name="shift">How far to the right of it.</param>
  public void Hang(Control sign, Vector3 anchor, float scale, float lift = 0f, float shift = 0f) {
    var area = AreaOf(anchor, sign.Size * scale, lift, shift);
    sign.Visible = !Camera.IsPositionBehind(anchor) && area.Grow(EDGE).Intersects(new Rect2(Vector2.Zero, Screen));
    if (!sign.Visible) return;
    sign.Scale = new Vector2(scale, scale);
    sign.Position = Whole(area.Position - _origin) + Whole(_origin);
  }

  private Vector2 Whole(Vector2 place) => (place * Pixels).Round() / Pixels;

  /// <summary>What something as large as that covers when it hangs there.</summary>
  public Rect2 AreaOf(Vector3 anchor, Vector2 size, float lift = 0f, float shift = 0f) =>
    new(Camera.UnprojectPosition(anchor) - (size * new Vector2(0.5f, 1f)) + new Vector2(shift, -lift), size);

  /// <summary>What there is to see of a piece: its face, the rest of the body, and the dial at its feet.</summary>
  public (Rect2 Face, Rect2 Body, Rect2 Dial) Outline(Bystander piece) {
    var (top, foot) = (Camera.UnprojectPosition(piece.Place + new Vector3(0f, piece.Height, 0f)), Camera.UnprojectPosition(piece.Place));
    var (width, neck, radius) = (Tile * FACE_WIDTH * piece.Ring, Mathf.Lerp(top.Y, foot.Y, FACE_SHARE), Tile * DIAL_WIDTH * piece.Ring);
    return (
      new Rect2(top.X - (width * 0.5f), top.Y, width, neck - top.Y), new Rect2(top.X - (width * 0.5f), neck, width, foot.Y - neck),
      new Rect2(foot.X - radius, foot.Y - (radius * DIAL_ENDS), radius * 2f, radius * (DIAL_DEPTH + DIAL_ENDS)));
  }
}
