namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The rulebook as a thing: a cover, two stacks of paper, the page on top of each, and the tabs of the chapters, which stick
/// out on the side where their pages are. Turning a page takes a sheet from one stack to the other.
/// </summary>
internal sealed partial class OpenBook : Control {
  /// <summary>What a pixel is in the room where the paper is filmed.</summary>
  public const float UNIT = 0.01f;

  /// <summary>The cover around the pages, how far the tabs stick out of it, and how tall they are.</summary>
  private const float COVER = 15f, TAB = 80f, TAB_HEIGHT = 84f, TAB_TOP = 22f;
  /// <summary>How much of a tab is glued below the page.</summary>
  private const float GLUE = 16f;
  private const float DEPTH = 8f;
  /// <summary>Sheets that can be in the air at the same time, and how much later each one leaves.</summary>
  private const int MOST_LEAVES = 3;
  private const float TURN_TIME = 0.64f, JUMP_TIME = 0.54f, DELAY = 0.085f;
  /// <summary>How high the corner of a page comes up when the pointer is on it.</summary>
  private const float PEEK = 0.25f, PEEK_TIME = 0.20f;
  private const double REHEARSAL = 0.1;

  /// <summary>Where the camera is: above the lower half of the book, like whoever reads it.</summary>
  private const float CAMERA_HEIGHT = 27f, CAMERA_DOWN = 1.6f;
  /// <summary>Room for the sheets that come up from the table, around the book.</summary>
  private const float ABOVE = 128f, BELOW = 26f, ASIDE = 26f;
  private const float FINEST = 3f;

  private static readonly Color _cloth = Color.FromHtml("#2C5F8A"), _ribbon = Color.FromHtml("#B8383D");
  private static readonly Chapter[] _chapters = Enum.GetValues<Chapter>();

  public static Vector2 Extent { get; } = new(2f * (BookPage.WIDTH + COVER + TAB), BookPage.HEIGHT + (2f * COVER) + DEPTH);
  private static readonly Vector2 _leafSize = new(BookPage.WIDTH + COVER + TAB, BookPage.HEIGHT);
  private static readonly Vector2 _spine = new(Extent.X * 0.5f, COVER);
  internal static Rect2 CoverPlace { get; } = new(TAB, 0f, Extent.X - (2f * TAB), Extent.Y);

  private readonly Spreads _spreads;
  private readonly Func<int, bool, BookPage> _print;
  private readonly ModelLibrary _models = new();
  private readonly List<Leaf> _leaves = [];
  private readonly Control _leftSide = Side(), _rightSide = Side();
  private readonly Shadows _shadows;
  private readonly Node _backstage = new();
  private readonly SubViewport _room = new() {
    OwnWorld3D = true, TransparentBg = true, MeshLodThreshold = 0f, GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
  };
  private readonly TextureRect _air = new() {
    MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Visible = false,
    Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/clear_air.gdshader") },
  };
  /// <summary>Places on a long way that nobody stops at.</summary>
  private readonly HashSet<int> _unread = [];
  /// <summary>Which spreads the pages on the two stacks belong to.</summary>
  private (int Left, int Right) _shown = (-1, -1);

  /// <summary>The pages that are open, or will be when all the paper has landed.</summary>
  public int Place { get; private set; }
  /// <summary>Whether there is a sheet between the two sides.</summary>
  public bool IsTurning => _leaves.Exists(leaf => !leaf.IsResting);
  public int SheetsInTheAir => _leaves.Count;

  /// <summary>Raised when somebody clicks on the tab of a chapter.</summary>
  public event Action<Chapter>? ChapterPicked;
  /// <summary>Raised as soon as other pages are on their way, and when all the paper is lying down again.</summary>
  public event Action? Turned, Landed;

  public OpenBook() : this(Spreads.Shared, (_, left) => new BookPage(left, 0, UiTheme.Brass, null), 0) { }

  /// <param name="spreads">The pages, in order.</param>
  /// <param name="print">Makes the left or the right page of a spread.</param>
  /// <param name="place">Where it is open.</param>
  public OpenBook(Spreads spreads, Func<int, bool, BookPage> print, int place) {
    (_spreads, _print, Place) = (spreads, print, Math.Clamp(place, 0, spreads.Count - 1));
    (Size, CustomMinimumSize) = (Extent, Extent);
    MouseFilter = MouseFilterEnum.Ignore;
    _shadows = new Shadows(_leaves);
  }

  private static Control Side() => new() { MouseFilter = MouseFilterEnum.Ignore };

  public override void _Ready() {
    // Whoever clicks on the paper, or on the cover, doesn't click on what is below the book.
    var cover = new Control { MouseFilter = MouseFilterEnum.Stop };
    AddChild(cover);
    (cover.Position, cover.Size) = (CoverPlace.Position, CoverPlace.Size);
    foreach (var layer in (Control[])[_leftSide, _rightSide, _shadows, _air]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    AddChild(_backstage);
    AddChild(_room);
    var region = new Rect2(-_leafSize.X - ASIDE, -(BookPage.HEIGHT * 0.5f) - ABOVE, (_leafSize.X + ASIDE) * 2f, BookPage.HEIGHT + ABOVE + BELOW);
    // It looks straight down, so that paper lying flat is just where it would be without a camera, but not from the middle.
    var camera = new Camera3D { Near = 1f, Far = CAMERA_HEIGHT + 2f };
    _room.AddChild(camera);
    var eye = new Vector2(0f, CAMERA_DOWN);
    camera.Transform = new Transform3D(new Basis(Vector3.Right, Vector3.Forward, Vector3.Up), new Vector3(eye.X, CAMERA_HEIGHT, eye.Y));
    var middle = (region.GetCenter() * UNIT) - eye;
    camera.SetFrustum(region.Size.Y * UNIT * camera.Near / CAMERA_HEIGHT, new Vector2(middle.X, -middle.Y) * camera.Near / CAMERA_HEIGHT, camera.Near, camera.Far);

    _air.Texture = _room.GetTexture();
    _air.SetAnchorsPreset(LayoutPreset.TopLeft);
    (_air.Position, _air.Size) = (_spine + new Vector2(0f, BookPage.HEIGHT * 0.5f) + region.Position, region.Size);
    LayPages();
    Rest();
  }

  public override void _ExitTree() => _models.Clear();

  // Turning ---------------------------------------------------------------------------------------------------------------

  /// <summary>Opens the book somewhere else: a sheet for the next pages, a few of them for the ones farther away.</summary>
  /// <param name="place">Where.</param>
  /// <param name="atOnce">Whether nobody has to see how.</param>
  public void GoTo(int place, bool atOnce = false) {
    place = Math.Clamp(place, 0, _spreads.Count - 1);
    if (place == Place) {
      // A corner that was only lifted falls back.
      foreach (var leaf in _leaves.Where(leaf => leaf.IsResting)) leaf.Go(leaf.Progress < 0.5f ? 0f : 1f, PEEK_TIME, Sink);
      if (_leaves.Count > 0) Wake();
      return;
    }
    var forward = place > Place;
    if (atOnce) {
      Land();
      Place = place;
      LayPages();
      Turned?.Invoke();
      return;
    }

    // The sheet whose corner is already up is the first to go. Whatever else is in the way has to be put down.
    var step = Math.Abs(place - Place) == 1;
    var lifted = _leaves is [var only] && !only.IsLanded && only.IsResting && step && (forward ? only.Before == Place : only.After == Place) ? only : null;
    var returning = _leaves is [var last] && !last.IsResting && step && last.IsGoingLeft != forward && (forward ? last.Before == Place : last.After == Place) ? last : null;
    if (lifted == null && returning == null && (_leaves.Exists(leaf => leaf.IsResting || leaf.IsGoingLeft != forward) || _leaves.Count >= MOST_LEAVES)) Land();

    var from = Place;
    Place = place;
    if ((lifted ?? returning) is { } sheet) {
      sheet.Go(forward ? 1f : 0f, TURN_TIME * (forward ? 1f - sheet.Progress : sheet.Progress), Pull);
    }
    else {
      foreach (var (leaf, i) in AddLeaves(from, place)) {
        leaf.Go(forward ? 1f : 0f, Math.Abs(place - from) == 1 ? TURN_TIME : JUMP_TIME, Pull, DELAY * i);
        // Whoever turns more than one hears all of them.
        if (i > 0) GetTree().CreateTimer(DELAY * i).Timeout += () => SoundManager.Instance?.PlayPage(0.6f);
      }
    }
    SoundManager.Instance?.PlayPage();
    LayPages();
    Wake();
    Turned?.Invoke();
  }

  public void Turn(bool forward) => GoTo(Place + (forward ? 1 : -1));

  /// <summary>Lifts the corner of a page a little, to see what comes next, or puts it down.</summary>
  public void Peek(bool forward, bool up) {
    if (up && _leaves is [{ IsLanded: false } falling] && falling.IsFromRight == forward && falling.IsGoingLeft != forward) {
      // It was falling back, and the hand is there again.
      falling.Go(forward ? PEEK : 1f - PEEK, PEEK_TIME, EaseOut);
      Wake();
      return;
    }
    if (IsTurning && up) return;
    if (!up) {
      foreach (var leaf in _leaves.Where(leaf => leaf.IsResting || !leaf.IsLanded && leaf.Progress is < 0.2f or > 0.8f)) leaf.Go(leaf.Progress < 0.5f ? 0f : 1f, PEEK_TIME, Sink);
      if (_leaves.Count > 0) Wake();
      return;
    }
    var other = Place + (forward ? 1 : -1);
    if (_leaves.Count > 0 || other < 0 || other >= _spreads.Count) return;
    foreach (var (leaf, _) in AddLeaves(Place, other)) leaf.Go(forward ? PEEK : 1f - PEEK, PEEK_TIME, EaseOut);
    LayPages();
    Wake();
  }

  /// <summary>Puts down whatever is in the air.</summary>
  private void Land() {
    foreach (var leaf in _leaves) leaf.Leave();
    _leaves.Clear();
    Rest();
  }

  /// <summary>
  /// Takes the sheets that are between two places, and tells which of them leaves first. When there would be too many, a few
  /// go for all of them, with something on them that looks like writing.
  /// </summary>
  private List<(Leaf Leaf, int Turn)> AddLeaves(int from, int to) {
    var forward = to > from;
    var (first, last) = forward ? (from, to) : (to, from);
    var sheets = Math.Min(last - first, MOST_LEAVES);
    // The tabs of the chapters that begin on the way go with them, a few each.
    var crossed = _chapters.Where(chapter => _spreads.BeginningOf(chapter) > first && _spreads.BeginningOf(chapter) <= last).ToList();
    var carried = crossed.Select((chapter, i) => (Chapter: chapter, Sheet: sheets - 1 - ((crossed.Count - 1 - i) * sheets / Math.Max(1, crossed.Count)))).ToList();
    var bounds = new int[sheets + 1];
    (bounds[0], bounds[sheets]) = (first, last);
    for (var i = 1; i < sheets; i++) {
      bounds[i] = carried.Where(tab => tab.Sheet < i).Select(tab => _spreads.BeginningOf(tab.Chapter)).Append(bounds[i - 1] + 1).Max();
      if (last - first > sheets) _unread.Add(bounds[i]);
    }

    var added = new List<(Leaf, int)>();
    for (var i = 0; i < sheets; i++) {
      var tabs = carried.Where(tab => tab.Sheet == i).Select(tab => tab.Chapter).ToList();
      var leaf = Cut(bounds[i], bounds[i + 1], forward, tabs, sheets == 1 ? Fineness : Sharpness);
      leaf.Enter(_backstage, _room);
      _leaves.Add(leaf);
      added.Add((leaf, forward ? i : sheets - 1 - i));
    }
    _leaves.Sort((a, b) => a.Before.CompareTo(b.Before));
    return added;
  }

  /// <summary>Makes the sheet between two spreads, with its tabs and what is printed on both sides.</summary>
  private Leaf Cut(int before, int after, bool fromRight, List<Chapter> tabs, float fine) =>
    new(_models, before, after, fromRight, LeafSide(Page(before, left: false), tabs, left: false), LeafSide(Page(after, left: true), tabs, left: true), _leafSize,
      [new Rect2(0f, 0f, BookPage.WIDTH, BookPage.HEIGHT), .. tabs.Select(chapter => new Rect2(BookPage.WIDTH, TabTop(chapter), _leafSize.X - BookPage.WIDTH, TAB_HEIGHT))], fine);

  /// <summary>A page that somebody can read, or one that goes by too fast.</summary>
  private BookPage Page(int place, bool left) => _unread.Contains(place) ? new BookPage(left, 0, UiTheme.Brass, new Scribble()) : _print(place, left);

  /// <summary>A side of a sheet: its tabs, and the page over them.</summary>
  private static Control LeafSide(BookPage page, List<Chapter> tabs, bool left) {
    var side = new Control { Size = _leafSize };
    foreach (var chapter in tabs) {
      var tab = new ChapterTab(chapter, left, () => { });
      side.AddChild(tab);
      tab.Position = new Vector2(left ? 0f : BookPage.WIDTH - GLUE, TabTop(chapter));
    }
    side.AddChild(page);
    page.Position = new Vector2(left ? _leafSize.X - BookPage.WIDTH : 0f, 0f);
    return side;
  }

  private static float TabTop(Chapter chapter) => TAB_TOP + ((int)chapter * (TAB_HEIGHT + 11f));

  /// <summary>Pixels of the screen for each of ours.</summary>
  private float Sharpness => Mathf.Clamp(IsInsideTree() ? GetViewportTransform().Scale.X : 1f, 1f, FINEST);

  /// <summary>
  /// Pixels that the paper is filmed with. While only a corner is lifted the page is still being read: it has to be as sharp as the
  /// ones that lie flat, and for that it takes more pixels than the screen has. On the finest screens nobody can tell.
  /// </summary>
  private float Fineness => Settings.Instance?.Lighter == true ? Sharpness : Mathf.Min(Sharpness * 2f, FINEST);

  /// <summary>
  /// Films a sheet that nobody sees, while everything is quiet: the room, the paper and the letters have to be ready for the first
  /// one that somebody turns.
  /// </summary>
  public void Rehearse() {
    if (_leaves.Count > 0) return;
    Furnish();
    var sheet = Cut(Place, Math.Min(Place + 1, _spreads.Count - 1), fromRight: true, [], Fineness);
    sheet.Enter(_backstage, _room);
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    GetTree().CreateTimer(REHEARSAL).Timeout += () => {
      if (!IsInstanceValid(this)) return;
      sheet.Leave();
      if (_leaves.Count == 0) Rest();
    };
  }

  private void Furnish() {
    // Where there are pixels to spare, they already smooth the edges.
    var spare = Fineness / Sharpness;
    _room.Msaa3D = spare > 1.9f ? Viewport.Msaa.Disabled : spare > 1.4f ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Msaa4X;
    _room.Size = (Vector2I)(_air.Size * Fineness).Ceil();
  }

  private void Wake() {
    Furnish();
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    SetProcess(true);
  }

  private void Rest() {
    _unread.Clear();
    _air.Visible = false;
    // Nobody pays for a room where nothing happens.
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    _shadows.QueueRedraw();
    SetProcess(false);
  }

  public override void _Process(double delta) {
    Advance((float)Math.Min(delta, 0.05));
    foreach (var leaf in _leaves) leaf.Expose();
  }

  internal void Advance(float delta) {
    // The pictures of the pages need a moment. Until then everything stays as it is.
    if (!_leaves.Exists(leaf => leaf.IsPrinted)) return;
    foreach (var leaf in _leaves.Where(leaf => leaf.IsPrinted)) leaf.Advance(delta);
    if (_leaves.RemoveAll(leaf => {
      if (!leaf.IsLanded) return false;
      leaf.Leave();
      return true;
    }) > 0) LayPages();
    if (_leaves.Count == 0) {
      Rest();
      LayPages();
      Landed?.Invoke();
      return;
    }
    LayPages();
    _air.Visible = true;
    // Sheets that lie on each other are in the order of their numbers, from above on the right and from below on the left:
    // what counts is on which side the paper leaves the spine.
    for (var i = 0; i < _leaves.Count; i++) _leaves[i].Show(0.004f * (1 + (_leaves[i].At(0.05f, 0.5f).X > 0f ? _leaves.Count - i : i)));
    _shadows.QueueRedraw();
    if (IsTurning) return;
    // A corner that is held up doesn't move.
    _room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    foreach (var leaf in _leaves) leaf.Hold();
    SetProcess(false);
  }

  /// <summary>Quickly up, because a hand is pulling, and then it only has to fall.</summary>
  private static float Pull(float t) => Mathf.Lerp(t, 1f - ((1f - t) * (1f - t)), 0.45f);
  private static float EaseOut(float t) => 1f - ((1f - t) * (1f - t));
  /// <summary>A corner that nobody holds any more: it takes a moment to fall, and the air below it stops it in the end.</summary>
  private static float Sink(float t) => t * t * (3f - (2f * t));

  // What lies flat -------------------------------------------------------------------------------------------------------------

  /// <summary>Puts on each stack the page that can be seen there, below the sheets that are in the air.</summary>
  private void LayPages() {
    (int Left, int Right) now = (Place, Place);
    if (_leaves.Find(leaf => leaf.IsPrinted) is { } first) now = (first.Before, _leaves.FindLast(leaf => leaf.IsPrinted)!.After);
    // Sheets without their pictures yet are still lying where they were.
    else if (_leaves.Count > 0) now.Left = now.Right = _leaves[0].IsFromRight ? _leaves[0].Before : _leaves[^1].After;
    if (now == _shown) return;
    if (now.Left != _shown.Left) Lay(_leftSide, now.Left, left: true);
    if (now.Right != _shown.Right) Lay(_rightSide, now.Right, left: false);
    _shown = now;
    QueueRedraw();
  }

  private void Lay(Control side, int spread, bool left) {
    Ui.Clear(side);
    var open = _chapters.LastOrDefault(chapter => _spreads.BeginningOf(chapter) <= spread, (Chapter)(-1));
    foreach (var chapter in _chapters) {
      if (_spreads.BeginningOf(chapter) <= spread != left) continue;
      var tab = new ChapterTab(chapter, left, () => ChapterPicked?.Invoke(chapter), isOpen: left && chapter == open);
      side.AddChild(tab);
      tab.Position = new Vector2(left ? 0f : _spine.X + BookPage.WIDTH - GLUE, COVER + TabTop(chapter));
    }
    var page = Page(spread, left);
    side.AddChild(page);
    page.Position = _spine - new Vector2(left ? BookPage.WIDTH : 0f, 0f);
  }

  public override void _Draw() {
    // The cover, with metal corners like everything that goes in the box.
    var cover = new CarvedBox {
      Face = _cloth, Light = _cloth.Lightened(0.30f), Side = _cloth.Darkened(0.50f), Caps = Color.FromHtml("#D9A23A"), Shadow = new Color(0.06f, 0.04f, 0.03f, 0.60f), Cut = 20f, Bevel = 2.5f, Depth = DEPTH, ShadowSize = 36f,
    };
    DrawStyleBox(cover, CoverPlace);
    DrawRect(new Rect2(_spine.X - 15f, 2.5f, 30f, Extent.Y - DEPTH - 2.5f), _cloth.Darkened(0.26f));
    // The ribbon hangs out of the spine.
    var (top, foot) = (Extent.Y - DEPTH - COVER - 4f, Extent.Y + 15f);
    Vector2[] ribbon = [new(_spine.X + 10f, top), new(_spine.X + 27f, top), new(_spine.X + 30f, foot), new(_spine.X + 20f, foot - 9f), new(_spine.X + 11f, foot + 2f)];
    DrawColoredPolygon(ribbon, _ribbon);
    DrawPolyline([ribbon[0], ribbon[4]], _ribbon.Lightened(0.22f), 1.5f, antialiased: true);
    DrawPolyline([ribbon[1], ribbon[2]], _ribbon.Darkened(0.30f), 1.5f, antialiased: true);

    // The more pages have gone by, the thicker the stack on the left.
    var read = _spreads.Count <= 1 ? 0f : (float)Math.Max(_shown.Left, 0) / (_spreads.Count - 1);
    DrawStack(left: true, 2 + Mathf.RoundToInt(5f * read));
    DrawStack(left: false, 2 + Mathf.RoundToInt(5f * (1f - read)));
  }

  private void DrawStack(bool left, int sheets) {
    for (var i = sheets; i > 0; i--) {
      var (out_, down) = (i * 1.45f, i * 0.75f);
      var x = left ? _spine.X - BookPage.WIDTH - out_ : _spine.X;
      var shade = (i % 2 == 0 ? UiTheme.PaperEdge : UiTheme.PaperShade).Darkened(0.02f * i);
      DrawStyleBox(new CarvedBox { Face = shade, Cut = 15f, Bevel = 0f, Depth = 0f }, new Rect2(x, _spine.Y + down, BookPage.WIDTH + out_, BookPage.HEIGHT));
    }
  }

  /// <summary>What the sheets in the air keep the light from.</summary>
  private sealed partial class Shadows : Control {
    private readonly List<Leaf> _leaves;

    public Shadows() : this([]) { }

    public Shadows(List<Leaf> leaves) {
      _leaves = leaves;
      MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw() {
      const int ROWS = 6, POINTS = 10;
      Span<(float Left, float Right, float High)> rows = stackalloc (float, float, float)[ROWS + 1];
      foreach (var leaf in _leaves) {
        if (!leaf.IsPrinted) continue;
        for (var row = 0; row <= ROWS; row++) {
          var (left, right, high) = (0f, 0f, 0f);
          for (var i = 1; i <= POINTS; i++) {
            var at = leaf.At(BookPage.WIDTH / _leafSize.X * i / POINTS, (float)row / ROWS) * _leafSize.X;
            // The lamp is on the left: the higher the paper, the farther to the right its shadow falls.
            (left, right, high) = (Mathf.Min(left, at.X), Mathf.Max(right, at.X + (at.Y * 0.34f)), Mathf.Max(high, at.Y));
          }
          rows[row] = (left, right, high);
        }
        for (var row = 0; row < ROWS; row++) {
          var (a, b) = (rows[row], rows[row + 1]);
          var (top, bottom) = (_spine.Y + (BookPage.HEIGHT * row / ROWS), _spine.Y + (BookPage.HEIGHT * (row + 1) / ROWS));
          Cast(top, bottom, (a.Right, b.Right), (6f + (a.High * 0.30f), 6f + (b.High * 0.30f)), 0.27f);
          Cast(top, bottom, (a.Left, b.Left), (-7f - (a.High * 0.22f), -7f - (b.High * 0.22f)), 0.20f);
        }
      }
    }

    /// <summary>Dark from the spine to where the paper ends, and then lighter and lighter.</summary>
    private void Cast(float top, float bottom, (float Top, float Bottom) edge, (float Top, float Bottom) fade, float dark) {
      Vector2 On(float x, float y) => new(_spine.X + Mathf.Clamp(x, -BookPage.WIDTH, BookPage.WIDTH), y);
      var (deep, soft, none) = (new Color(0.24f, 0.15f, 0.08f, dark), new Color(0.24f, 0.15f, 0.08f, dark * 0.36f), new Color(0.24f, 0.15f, 0.08f, 0f));
      Quad(On(0f, top), On(edge.Top, top), On(edge.Bottom, bottom), On(0f, bottom), deep, deep);
      var (middleTop, middleBottom) = (edge.Top + (fade.Top * 0.45f), edge.Bottom + (fade.Bottom * 0.45f));
      Quad(On(edge.Top, top), On(middleTop, top), On(middleBottom, bottom), On(edge.Bottom, bottom), deep, soft);
      Quad(On(middleTop, top), On(edge.Top + fade.Top, top), On(edge.Bottom + fade.Bottom, bottom), On(middleBottom, bottom), soft, none);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color near, Color far) {
      // Two corners in the same place make no shape at all.
      if (Mathf.Abs(b.X - a.X) + Mathf.Abs(c.X - d.X) < 0.5f) return;
      RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), [0, 1, 2, 0, 2, 3], [a, b, c, d], [near, far, far, near]);
    }
  }

  /// <summary>Lines that look like words to whoever only sees them go by.</summary>
  private sealed partial class Scribble : Control {
    private static readonly float[] _words = [0.52f, 0f, 0.96f, 0.90f, 0.98f, 0.61f, 0f, 0.94f, 0.99f, 0.88f, 0.95f, 0.43f, 0f, 0.97f, 0.91f, 0.70f];

    public Scribble() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw() {
      for (var i = 0; i < _words.Length; i++)
        DrawRect(new Rect2(0f, 14f + (i * 31f), Size.X * _words[i], i == 0 ? 17f : 8f), new Color(UiTheme.InkFaint, i == 0 ? 0.55f : 0.32f));
    }
  }

  /// <summary>A piece of painted wood with the name of a chapter, glued to its first sheet.</summary>
  private sealed partial class ChapterTab : Button {
    public ChapterTab() : this(Chapter.Rules, true, () => { }) { }

    public ChapterTab(Chapter chapter, bool left, Action picked, bool isOpen = false) {
      var paint = chapter.PaintOf();
      FocusMode = FocusModeEnum.None;
      MouseDefaultCursorShape = CursorShape.PointingHand;
      Size = CustomMinimumSize = new Vector2(TAB + COVER + GLUE, TAB_HEIGHT);
      // The open one is lit, the others wait.
      var color = isOpen ? paint : paint.Darkened(0.16f);
      foreach (var (state, look) in ((string, Color)[])[("normal", color), ("hover", paint.Lightened(0.08f)), ("pressed", paint.Darkened(0.2f)), ("focus", Colors.Transparent)])
        AddThemeStyleboxOverride(state, state == "focus" ? new StyleBoxEmpty() : CarvedBox.Painted(look, cut: 12f, depth: 4f, bevel: 2f));
      var name = Ui.Text(chapter.TabOf(), "CardName", UiTheme.Cream, HorizontalAlignment.Center);
      var content = Ui.Column(-3, Ui.Token(chapter.TokenOf(), 44f).Centered(), name);
      content.Alignment = BoxContainer.AlignmentMode.Center;
      AddChild(content);
      content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
      (content.OffsetLeft, content.OffsetRight, content.OffsetBottom) = (left ? 0f : GLUE, left ? -GLUE : 0f, -3f);
      Pressed += () => {
        SoundManager.Instance?.PlayClick();
        picked();
      };
    }
  }
}
