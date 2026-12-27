namespace OpenPolytopia;

using Godot;

/// <summary>
/// The air over the open book: a room where sheets of real paper are filmed from above while they are turned. Paper that lies flat is just where it would
/// be without a camera. Nobody pays for the room as long as nothing happens in there.
/// </summary>
internal sealed partial class BookAir : TextureRect {
  /// <summary>Where the camera is: above the lower half of the book, like whoever reads it.</summary>
  private const float CAMERA_HEIGHT = 27f, CAMERA_DOWN = 1.6f;
  /// <summary>Room for the sheets that come up from the table, around the book.</summary>
  private const float ABOVE = 128f, BELOW = 26f, ASIDE = 26f;
  private const float FINEST = 3f;

  private readonly SubViewport _room = new() {
    OwnWorld3D = true, TransparentBg = true, MeshLodThreshold = 0f, GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
  };

  /// <summary>Pixels of the screen for each of ours.</summary>
  public float Sharpness => Mathf.Clamp(IsInsideTree() ? GetViewportTransform().Scale.X : 1f, 1f, FINEST);

  /// <summary>
  /// Pixels that the paper is filmed with. While only a corner is lifted the page is still being read: it has to be as sharp as the
  /// ones that lie flat, and for that it takes more pixels than the screen has. On the finest screens nobody can tell.
  /// </summary>
  public float Fineness => Settings.Instance?.Lighter == true ? Sharpness : Mathf.Min(Sharpness * 2f, FINEST);

  /// <summary>Where the paper is.</summary>
  public Node Room => _room;

  public BookAir() {
    (MouseFilter, ExpandMode, Visible) = (MouseFilterEnum.Ignore, ExpandModeEnum.IgnoreSize, false);
    Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/clear_air.gdshader") };
  }

  public override void _Ready() {
    AddChild(_room);
    var region = new Rect2(-OpenBook.LeafSize.X - ASIDE, -(BookPage.HEIGHT * 0.5f) - ABOVE, (OpenBook.LeafSize.X + ASIDE) * 2f, BookPage.HEIGHT + ABOVE + BELOW);
    // It looks straight down, but not from the middle.
    var camera = new Camera3D { Near = 1f, Far = CAMERA_HEIGHT + 2f };
    _room.AddChild(camera);
    var eye = new Vector2(0f, CAMERA_DOWN);
    camera.Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Forward, Vector3.Up), new Vector3(eye.X, CAMERA_HEIGHT, eye.Y));
    var middle = (region.GetCenter() * OpenBook.UNIT) - eye;
    camera.SetFrustum(region.Size.Y * OpenBook.UNIT * camera.Near / CAMERA_HEIGHT, new Vector2(middle.X, -middle.Y) * camera.Near / CAMERA_HEIGHT, camera.Near, camera.Far);

    Texture = _room.GetTexture();
    SetAnchorsPreset(LayoutPreset.TopLeft);
    (Position, Size) = (OpenBook.Spine + new Vector2(0f, BookPage.HEIGHT * 0.5f) + region.Position, region.Size);
  }

  /// <summary>Something moves in there from now on.</summary>
  public void Film() {
    // Where there are pixels to spare, they already smooth the edges.
    var spare = Fineness / Sharpness;
    _room.Msaa3D = spare > 1.9f ? Viewport.Msaa.Disabled : spare > 1.4f ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Msaa4X;
    _room.Size = (Vector2I)(Size * Fineness).Ceil();
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
  }

  /// <summary>What is in there stays where it is: one more picture is enough.</summary>
  public void Hold() => _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

  /// <summary>There is nothing to see any more.</summary>
  public void Clear() => (Visible, _room.RenderTargetUpdateMode) = (false, SubViewport.UpdateMode.Disabled);
}
