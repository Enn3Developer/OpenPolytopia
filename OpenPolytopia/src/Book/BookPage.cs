namespace OpenPolytopia;

using Godot;

/// <summary>One side of a sheet: the paper, what is printed on it, and its number.</summary>
internal sealed partial class BookPage : Control {
  public const float WIDTH = 532f, HEIGHT = 604f;
  /// <summary>What is left white: towards the edge of the book, towards the spine, above and below.</summary>
  private const float OUTER = 38f, INNER = 44f, ABOVE = 25f, BELOW = 38f;
  /// <summary>The corners that hands have worn out, and the line printed around the page.</summary>
  private const float CUT = 15f, FRAME = 13f;
  /// <summary>From here on what is left of a page looks empty.</summary>
  private const float EMPTY = 104f;

  /// <summary>How dark the paper gets on its way down to the spine: from where, and how much.</summary>
  private static readonly (float At, float Dark)[] _valley = [(0f, 0.36f), (12f, 0.21f), (30f, 0.105f), (58f, 0.035f), (96f, 0f)];
  private static readonly Color _shade = Color.FromHtml("#6B4A2C");

  private readonly bool _left;
  private readonly Color _ink;

  /// <summary>What there is to fill on a page.</summary>
  public static Vector2 Room { get; } = new(WIDTH - OUTER - INNER, HEIGHT - ABOVE - BELOW);

  /// <summary>What is printed on it.</summary>
  public Control? Print { get; }

  public BookPage() : this(true, 0, UiTheme.Brass, null) { }

  /// <param name="left">Which side of the book it is on.</param>
  /// <param name="number">Its number, or 0 for the ones that don't have it.</param>
  /// <param name="paint">The color of its chapter.</param>
  /// <param name="print">What is on it.</param>
  public BookPage(bool left, int number, Color paint, Control? print) {
    (_left, _ink, Print) = (left, UiTheme.PaperEdge.Lerp(paint, 0.10f), print);
    Size = CustomMinimumSize = new Vector2(WIDTH, HEIGHT);
    MouseFilter = MouseFilterEnum.Ignore;
    if (print != null) {
      AddChild(print);
      (print.Position, print.Size) = (new Vector2(left ? OUTER : INNER, ABOVE), Room);
      // Until it knows its letters it takes more room than it needs, and by itself it wouldn't give it back.
      print.MinimumSizeChanged += () => print.Size = Room;
      if (print is Container words) words.SortChildren += QueueRedraw;
    }
    if (number == 0) return;
    var label = Ui.Text($"{number}", "Caption", UiTheme.InkFaint, left ? HorizontalAlignment.Left : HorizontalAlignment.Right);
    AddChild(label);
    (label.Position, label.Size) = (new Vector2(left ? FRAME + 12f : WIDTH - FRAME - 72f, HEIGHT - FRAME - 27f), new Vector2(60f, 24f));
  }

  /// <summary>The outline of the paper, a little smaller if asked.</summary>
  private Vector2[] Outline(float inset, float cut) {
    // Drawn for the right page, from the top of the spine around to the bottom of it.
    Vector2[] line = [new(0f, inset), new(WIDTH - inset - cut, inset), new(WIDTH - inset, inset + (cut * 0.92f)), new(WIDTH - inset, HEIGHT - inset - (cut * 1.08f)), new(WIDTH - inset - (cut * 1.1f), HEIGHT - inset), new(0f, HEIGHT - inset)];
    if (!_left) return line;
    for (var i = 0; i < line.Length; i++) line[i].X = WIDTH - line[i].X;
    return line;
  }

  /// <summary>Where the words end long before the page does, a flourish says that there is nothing missing.</summary>
  private void DrawTailpiece() {
    if (Print is not Container || Print.GetChildCount() == 0 || Print.GetChild(-1) is not Control last) return;
    var end = last.Position.Y + last.Size.Y;
    if (end < 1f || end > Room.Y - EMPTY) return;
    var middle = Print.Position + new Vector2(Room.X * 0.5f, end + (EMPTY * 0.42f));
    var star = new Vector2[9];
    for (var i = 0; i < star.Length; i++) star[i] = middle + (Vector2.Up.Rotated(i * Mathf.Pi / 4f) * (i % 2 == 0 ? 9f : 3.2f));
    DrawColoredPolygon(star[..8], _ink);
    DrawPolyline(star, _ink, 1f, antialiased: true);
    foreach (var side in (float[])[-1f, 1f])
      DrawPolylineColors([middle + new Vector2(side * 19f, 0f), middle + new Vector2(side * 60f, 0f), middle + new Vector2(side * 118f, 0f)], [_ink, _ink, new Color(_ink, 0f)], 1.6f, antialiased: true);
  }

  public override void _Draw() {
    var paper = Outline(0f, CUT);
    DrawColoredPolygon(paper, UiTheme.Paper);
    // Light comes from above: the edges on the other side are in the shade. All of the line is on the paper, so that a sheet
    // that turns takes it along.
    var edge = Outline(1.2f, CUT);
    DrawPolyline(edge[..3], Colors.White, 1.6f, antialiased: true);
    DrawPolyline(edge[2..], UiTheme.PaperEdge.Darkened(0.10f), 1.6f, antialiased: true);
    DrawPolyline(Outline(FRAME, CUT * 0.7f), _ink, 1.4f, antialiased: true);
    DrawTailpiece();
    for (var i = 0; i + 1 < _valley.Length; i++) {
      var ((near, dark), (far, light)) = (_valley[i], _valley[i + 1]);
      if (_left) (near, far) = (WIDTH - near, WIDTH - far);
      var (deep, faint) = (new Color(_shade, dark), new Color(_shade, light));
      DrawPolygon([new(near, 0f), new(far, 0f), new(far, HEIGHT), new(near, HEIGHT)], [deep, faint, faint, deep]);
    }
  }
}
