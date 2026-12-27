namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// Takes pictures of the 3D models for the interface, so cards and medallions always show the real pieces in
/// the color of their player. Pictures are taken once and shared; until one is ready its texture is empty.
/// </summary>
public partial class PortraitStudio : Node {
  private const string SET = "res://assets/stage/portrait.tscn";
  private const int BOOTHS = 3;
  private const int FILM = 288;
  private const int BLANK = 96;
  private const int DARK = 2;
  /// <summary>
  /// Big pictures take up a lot of memory, and so do the ones that come in as many versions as there are paints: only the last ones are kept
  /// for who comes back.
  /// </summary>
  private const int PLATES = 14, FITTINGS = 64;
  private const float DISTANCE = 6f;
  private const float FRONT = 45f;

  private sealed record Order(ImageTexture Print, Func<ModelLibrary, Node3D> Pose, float Pitch, Vector2I Film);

  private sealed class Booth {
    public required SubViewport Room { get; init; }
    public required Camera3D Camera { get; init; }
    public Order? Current;
    public Node3D? Model;
    public ulong Shot;
  }

  private static readonly Dictionary<string, ImageTexture> _album = [];
  private static readonly Queue<Order> _orders = [];
  /// <summary>The big ones, and those of what somebody tries on: the last one asked for is at the end.</summary>
  private static readonly List<string> _plates = [];
  /// <summary>Pictures of things that somebody only tries on, the oldest first.</summary>
  internal static List<string> Fittings { get; } = [];
  /// <summary>Those that haven't been taken yet, and the frames where they are going to hang.</summary>
  private static readonly Dictionary<ImageTexture, List<TextureRect>> _blank = [];
  private static PortraitStudio? _instance;

  private readonly ModelLibrary _models = new();
  private readonly List<Booth> _booths = [];

  /// <summary>Whether some picture has been asked for and is not ready yet.</summary>
  internal static bool Busy => _orders.Count > 0 || (IsInstanceValid(_instance) && _instance!._booths.Exists(booth => booth.Current != null));

  /// <summary>
  /// Whether nobody takes pictures: whoever asks gets an empty one. Tests that only read what is written don't want to wait
  /// for hundreds of them, and without a screen there is nothing to see.
  /// </summary>
  internal static bool Closed { get; set; } = DisplayServer.GetName() == "headless";

  // Orders -----------------------------------------------------------------------------------------------------

  public static Texture2D Unit(TroopType type, Edition edition, Color color) =>
    Take($"unit/{type}/{edition.File}/{color.ToHtml()}", models => {
      var figure = models.PlaceUnit(type, edition, color);
      figure.RotationDegrees = new Vector3(0f, type.IsLong() ? 8f : 38f, 0f);
      return figure;
    }, -20f);

  public static Texture2D Head(Edition edition, Color color) =>
    Take($"head/{edition.File}/{color.ToHtml()}", models => {
      var head = models[ModelFiles.HeadOf(edition)].Place(color);
      head.RotationDegrees = new Vector3(0f, 34f, 0f);
      return head;
    }, -10f);

  /// <summary>Any model by name, for example <c>buildings/farm</c>.</summary>
  public static Texture2D Model(string name, Color color, float yaw = 0f, float pitch = -30f) =>
    Take($"{name}/{color.ToHtml()}/{yaw}/{pitch}", models => {
      var piece = models[name].Place(color);
      piece.RotationDegrees = new Vector3(0f, yaw, 0f);
      return piece;
    }, pitch);

  /// <summary>One of the little things carved to be used as an icon: <c>heart</c>, <c>sword</c>, <c>book</c>…</summary>
  public static Texture2D Token(string name, Color? color = null) => Model("tokens/" + name, color ?? UiTheme.Sea, FRONT, -10f);

  /// <summary>Several models together. The key must change whenever the picture has to.</summary>
  public static Texture2D Scene(string key, Func<ModelLibrary, Node3D> pose, float pitch = -30f) => Take("scene/" + key, pose, pitch);

  /// <summary>The name of the game in painted wooden letters: the only picture that is not square.</summary>
  public static Texture2D Wordmark() => Take("wordmark", models => {
    var letters = models["table/wordmark"].Place(Colors.White);
    letters.RotationDegrees = new Vector3(0f, FRONT, 0f);
    return letters;
  }, -16f, new Vector2I(1600, 330));

  /// <summary>Like <see cref="Scene"/>, for what somebody is only trying on: there are too many combinations to keep all of them.</summary>
  public static Texture2D Fitting(string key, Func<ModelLibrary, Node3D> pose, float pitch = -30f) => Take(Keep("fitting/" + key, Fittings, FITTINGS), pose, pitch);

  /// <summary>A big picture of a whole scene, for the pages of a book: as wide and high as the film if there is enough to see.</summary>
  public static Texture2D Plate(string key, Func<ModelLibrary, Node3D> pose, Vector2I film, float pitch) => Take(Keep("plate/" + key, _plates, PLATES), pose, pitch, film);

  /// <summary>
  /// Hangs another picture in a frame as soon as it has been taken. Until then the old one stays there: nobody wants to look at an empty wall
  /// for a quarter of a second at every change.
  /// </summary>
  public static void Hang(TextureRect frame, Texture2D print) {
    ArgumentNullException.ThrowIfNull(frame);
    foreach (var waiting in _blank.Values) waiting.Remove(frame);
    if (frame.Texture != null && print is ImageTexture still && _blank.TryGetValue(still, out var frames)) frames.Add(frame);
    else frame.Texture = print;
  }

  /// <summary>Puts a picture at the end of a shelf, and takes the ones off that nobody has asked for in a long time.</summary>
  private static string Keep(string key, List<string> shelf, int most) {
    shelf.Remove(key);
    shelf.Add(key);
    // Whoever is still showing it keeps it alive.
    for (; shelf.Count > most; shelf.RemoveAt(0)) _album.Remove(shelf[0]);
    return key;
  }

  /// <summary>Lets go of the big pictures: nobody is looking at them any more.</summary>
  public static void ForgetPlates() {
    foreach (var key in _plates) _album.Remove(key);
    _plates.Clear();
  }

  private static ImageTexture Take(string key, Func<ModelLibrary, Node3D> pose, float pitch, Vector2I? film = null) {
    if (_album.TryGetValue(key, out var print)) return print;
    print = ImageTexture.CreateFromImage(Image.CreateEmpty(BLANK, BLANK, false, Image.Format.Rgba8));
    if (Closed) return print;
    (_album[key], _blank[print]) = (print, []);

    _orders.Enqueue(new Order(print, pose, pitch, film ?? new Vector2I(FILM, FILM)));
    if (_instance == null || !IsInstanceValid(_instance)) {
      _instance = new PortraitStudio { Name = "PortraitStudio", ProcessMode = ProcessModeEnum.Always };
      if (Engine.GetMainLoop() is SceneTree tree) tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
    }
    _instance.SetProcess(true);
    return print;
  }

  // Shooting ----------------------------------------------------------------------------------------------------

  public override void _Ready() {
    var set = GD.Load<PackedScene>(SET);
    for (var i = 0; i < BOOTHS; i++) {
      var room = new SubViewport {
        Size = new Vector2I(FILM, FILM),
        OwnWorld3D = true,
        TransparentBg = true,
        Msaa3D = Viewport.Msaa.Msaa4X,
        // Taken once and seen from close by: with every detail.
        MeshLodThreshold = 0f,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        GuiDisableInput = true,
      };
      AddChild(room);
      var stage = set.Instantiate<Node3D>();
      room.AddChild(stage);
      _booths.Add(new Booth { Room = room, Camera = stage.GetNode<Camera3D>("Camera") });
    }
  }

  public override void _ExitTree() {
    _models.Clear();
    _album.Clear();
    _plates.Clear();
    Fittings.Clear();
    _blank.Clear();
    _orders.Clear();
    if (_instance == this) _instance = null;
  }

  public override void _Process(double delta) {
    var busy = false;
    foreach (var booth in _booths) {
      if (booth.Current != null && Engine.GetFramesDrawn() >= (int)booth.Shot + 2) Develop(booth);
      if (booth.Current == null && _orders.TryDequeue(out var order)) Pose(booth, order);
      busy |= booth.Current != null;
    }
    // A model that is missing is done at once, and there may be others waiting behind it.
    if (busy || _orders.Count > 0) return;
    // Until somebody asks for another picture the rooms can do without their light, which takes up video memory.
    foreach (var booth in _booths) booth.Room.Size = new Vector2I(DARK, DARK);
    SetProcess(false);
  }

  private void Pose(Booth booth, Order order) {
    booth.Current = order;
    booth.Room.Size = order.Film;
    booth.Model = order.Pose(_models);
    booth.Room.AddChild(booth.Model);

    // Fit the model in the frame, seen from the same side as the board.
    var view = new Basis(Vector3.Up, Mathf.DegToRad(45f)) * new Basis(Vector3.Right, Mathf.DegToRad(order.Pitch));
    var (low, high) = (new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), new Vector3(float.MinValue, float.MinValue, float.MinValue));
    Measure(booth.Model, Transform3D.Identity, view.Inverse(), ref low, ref high);
    if (low.X > high.X) {
      // The model is missing, and the library has already said so: the picture stays empty.
      booth.Model.QueueFree();
      Deliver(order.Print);
      (booth.Model, booth.Current) = (null, null);
      return;
    }
    var middle = (low + high) * 0.5f;
    booth.Camera.Size = Mathf.Max((high.X - low.X) * order.Film.Y / order.Film.X, high.Y - low.Y) * 1.02f;
    booth.Camera.Transform = new Transform3D(view, view * new Vector3(middle.X, middle.Y, high.Z + DISTANCE));
    booth.Camera.Far = DISTANCE + (high.Z - low.Z) + 1f;
    booth.Room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    booth.Shot = (ulong)Engine.GetFramesDrawn();
  }

  private static void Measure(Node node, Transform3D parent, Basis toView, ref Vector3 low, ref Vector3 high) {
    var at = node is Node3D spatial ? parent * spatial.Transform : parent;
    if (node is MeshInstance3D { Mesh: { } mesh }) Measure(mesh, toView, at, ref low, ref high);
    else if (node is MultiMeshInstance3D { Visible: true, Multimesh: { Mesh: { } copied } many }) {
      for (var i = 0; i < many.VisibleInstanceCount; i++) Measure(copied, toView, at * many.GetInstanceTransform(i), ref low, ref high);
    }
    foreach (var child in node.GetChildren()) Measure(child, at, toView, ref low, ref high);
  }

  private static void Measure(Mesh mesh, Basis toView, Transform3D at, ref Vector3 low, ref Vector3 high) {
    var box = mesh.GetAabb();
    for (var i = 0; i < 8; i++) {
      var corner = toView * (at * box.GetEndpoint(i));
      (low, high) = (low.Min(corner), high.Max(corner));
    }
  }

  private static void Develop(Booth booth) {
    var image = booth.Room.GetTexture()?.GetImage();
    if (image != null && booth.Current != null) booth.Current.Print.SetImage(Trim(image));
    if (booth.Current != null) Deliver(booth.Current.Print);
    booth.Model?.QueueFree();
    (booth.Model, booth.Current) = (null, null);
  }

  /// <summary>Hangs a picture wherever somebody is waiting for it.</summary>
  internal static void Deliver(ImageTexture print) {
    if (!_blank.Remove(print, out var frames)) return;
    foreach (var frame in frames) if (IsInstanceValid(frame)) frame.Texture = print;
  }

  /// <summary>Cuts the empty space around the subject; a square film gives a square picture.</summary>
  private static Image Trim(Image image) {
    if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
    var used = image.GetUsedRect();
    if (used.Size.X == 0) return image;

    // The viewport leaves colors multiplied by their coverage: undo it, or edges would turn dark.
    var data = image.GetData();
    for (var i = 0; i < data.Length; i += 4) {
      var alpha = data[i + 3];
      if (alpha is 0 or 255) continue;
      for (var k = 0; k < 3; k++) data[i + k] = (byte)Math.Min(255, data[i + k] * 255 / alpha);
    }
    image = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
    image.FixAlphaEdges();

    var square = image.GetWidth() == image.GetHeight();
    var side = Math.Max(used.Size.X, used.Size.Y);
    var size = (square ? new Vector2I(side, side) : used.Size) + new Vector2I(4, 4);
    var print = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
    print.BlitRect(image, used, new Vector2I((size.X - used.Size.X) / 2, size.Y - used.Size.Y - 2));
    print.GenerateMipmaps();
    return print;
  }
}
