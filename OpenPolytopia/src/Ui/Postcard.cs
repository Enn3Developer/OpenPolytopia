namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>What has become of the card with the result of the day.</summary>
internal enum Shared {
  /// <summary>Whoever wanted it left in the meantime.</summary>
  Nothing,
  /// <summary>The card itself can be pasted.</summary>
  Picture,
  /// <summary>Only the words can, and the card is with the other pictures.</summary>
  WordsAndFile,
  /// <summary>Only the words can, and there is no place for the card either.</summary>
  Words
}

/// <summary>
/// A picture of the table to keep: printed on thick paper with a line below, saved with the other pictures of the computer, and
/// thrown on the table for a moment so that everybody can see how it came out.
/// </summary>
public sealed partial class Postcard : Control {
  private const string FOLDER = "OpenPolytopia";
  /// <summary>The paper around the picture, in pixels of the file.</summary>
  private const int WIDTH = 1600, EDGE = 44, FOOT = 128;
  private const float SHOWN_WIDTH = 400f, TILT = -4f, LEFT = 34f, BOTTOM = 40f;
  private const double FALL = 0.3, STAY = 3.4;

  private readonly Panel _print = new() { MouseFilter = MouseFilterEnum.Stop, Visible = false, MouseDefaultCursorShape = CursorShape.PointingHand };
  private readonly TextureRect _face = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
  private Tween? _life;
  private string _path = "";

  /// <summary>Where the pictures of this computer are.</summary>
  internal static string? Album { get; set; }

  /// <summary>How a picture gets to where other programs can paste it from; returns whether it did.</summary>
  internal static Func<Image, bool> Copy { get; set; } = PictureClipboard.TryCopy;
  /// <summary>The same for words.</summary>
  internal static Action<string> CopyWords { get; set; } = DisplayServer.ClipboardSet;

  /// <summary>Whether one is being made right now.</summary>
  public bool IsBusy { get; private set; }

  public Postcard() {
    MouseFilter = MouseFilterEnum.Ignore;
    AddChild(_print);
    _print.AddChild(_face);
    _face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    _print.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Cream, ShadowColor = new Color(0f, 0f, 0f, 0.4f), ShadowSize = 12, ShadowOffset = new Vector2(3f, 7f) });
    _print.GuiInput += input => {
      if (_path.Length > 0 && input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) OS.ShellShowInFileManager(_path);
    };
  }

  /// <summary>Prints a picture, saves it and shows it. Returns where it is, or null if there is no place for it.</summary>
  public async Task<string?> MakeAsync(Image picture, string title, string note) {
    IsBusy = true;
    try {
      if (await PrintAsync(picture, title, note) is not { } card || Save(card, title) is not { } path) return null;
      Drop(card, path);
      return path;
    }
    finally { IsBusy = false; }
  }

  /// <summary>
  /// Makes the card with the result of the day, ready to be pasted wherever somebody wants to show it. Where pictures can't be copied
  /// it's kept with the others, and what can be pasted are the words.
  /// </summary>
  internal async Task<Shared> ShareAsync(ResultCard.Result result) {
    IsBusy = true;
    try {
      if (await ResultCard.PrintAsync(this, result) is not { } card) return Shared.Nothing;
      if (Copy(card)) {
        Drop(card);
        return Shared.Picture;
      }
      CopyWords(Lobby.DailyResult(result.Today, result.IsAlone));
      if (Save(card, result.Today.Name) is not { } path) return Shared.Words;
      Drop(card, path);
      return Shared.WordsAndFile;
    }
    finally { IsBusy = false; }
  }

  /// <summary>The whole card, or null if the table went away in the meantime.</summary>
  private async Task<Image?> PrintAsync(Image picture, string title, string note) {
    var height = Mathf.RoundToInt(WIDTH * picture.GetHeight() / (float)picture.GetWidth());
    var room = new SubViewport { Size = new Vector2I(WIDTH + (EDGE * 2), height + EDGE + FOOT), RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Disable3D = true };
    var paper = new ColorRect { Color = UiTheme.Cream };
    var photo = new TextureRect { Texture = ImageTexture.CreateFromImage(picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
    var (name, words) = (Ui.Text(title, "Title", UiTheme.Ink).Sized(50), Ui.Text(note, "Strong", UiTheme.InkSoft, HorizontalAlignment.Right).Sized(30));
    foreach (var child in (Control[])[paper, photo, name, words]) {
      child.Theme = Theme ?? ThemeDB.GetProjectTheme();
      room.AddChild(child);
    }
    (paper.Position, paper.Size) = (Vector2.Zero, room.Size);
    (photo.Position, photo.Size) = (new Vector2(EDGE, EDGE), new Vector2(WIDTH, height));
    foreach (var line in (Label[])[name, words]) {
      (line.Position, line.Size) = (new Vector2(EDGE + 6, EDGE + height), new Vector2(WIDTH - 12, FOOT));
      line.VerticalAlignment = VerticalAlignment.Center;
    }
    AddChild(room);
    for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    if (!IsInstanceValid(room)) return null;
    var card = room.GetTexture().GetImage();
    room.QueueFree();
    return card;
  }

  private static string? Save(Image card, string title) {
    try {
      var folder = Album ?? Path.Combine(OS.GetSystemDir(OS.SystemDir.Pictures) is { Length: > 0 } pictures ? pictures : ProjectSettings.GlobalizePath("user://"), FOLDER);
      Directory.CreateDirectory(folder);
      var path = FreeName(folder, title);
      return card.SavePng(path) == Error.Ok ? path : null;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      GD.PushWarning($"This picture has nowhere to go: {e.Message}");
      return null;
    }
  }

  /// <summary>A name that no other picture has.</summary>
  internal static string FreeName(string folder, string title) {
    // Names of matches can have anything in them, names of files can't.
    var name = string.Concat(title.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '\'')).Trim();
    if (name.Length == 0) name = FOLDER;
    var path = Path.Combine(folder, name + ".png");
    for (var number = 2; File.Exists(path); number++) path = Path.Combine(folder, $"{name} {number}.png");
    return path;
  }

  /// <param name="card">What everybody gets to see.</param>
  /// <param name="path">Where it is, if it has been kept.</param>
  private void Drop(Image card, string path = "") {
    _path = path;
    (_print.TooltipText, _print.MouseDefaultCursorShape) = path.Length > 0 ? ("Show it in its folder", CursorShape.PointingHand) : ("Paste it wherever you like", CursorShape.Arrow);
    // Shown much smaller than it is.
    card.GenerateMipmaps();
    _face.Texture = ImageTexture.CreateFromImage(card);
    _print.Size = new Vector2(SHOWN_WIDTH, SHOWN_WIDTH * card.GetHeight() / card.GetWidth());
    _print.PivotOffset = _print.Size * 0.5f;
    var place = new Vector2(LEFT, Size.Y - BOTTOM - _print.Size.Y);
    (_print.Position, _print.Modulate, _print.Visible) = (place, Colors.White, true);
    _life?.Kill();
    _life = CreateTween();
    // Thrown there, and pulled away by a corner once everybody has seen it.
    _life.TweenMethod(Callable.From<float>(t => {
      _print.Scale = Vector2.One * Mathf.Lerp(1.7f, 1f, t);
      _print.RotationDegrees = Mathf.Lerp(14f, TILT, t);
      _print.Modulate = new Color(1f, 1f, 1f, Mathf.Min(1f, t * 3f));
    }), 0f, 1f, FALL).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _life.TweenCallback(Callable.From(() => SoundManager.Instance?.PlayKnock(0.3f)));
    _life.TweenInterval(STAY);
    _life.TweenMethod(Callable.From<float>(t => {
      _print.Position = place + new Vector2(-_print.Size.X * 1.4f * t, _print.Size.Y * 0.35f * t);
      _print.RotationDegrees = Mathf.Lerp(TILT, TILT - 16f, t);
    }), 0f, 1f, 0.42).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _life.TweenCallback(Callable.From(() => _print.Visible = false));
  }
}
