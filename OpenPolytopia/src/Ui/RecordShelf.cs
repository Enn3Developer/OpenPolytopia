namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// The shelf with all the records. A click puts one on; the ones that the player doesn't want to hear are put away, and come out only when
/// somebody asks for them.
/// </summary>
internal sealed partial class RecordShelf : Control {
  private const float SIDE = 106f, DISC = 94f, HEAD = 56f;
  private const int IN_A_ROW = 9;
  /// <summary>Turns of the disc that is playing, in a second.</summary>
  private const float SPEED = 33.3f / 60f;
  private const float ASLEEP = 0.34f;

  private readonly Dictionary<Record, (Button Card, TextureRect Disc)> _cards = [];
  private Control _stage = null!;
  private Label _title = null!, _note = null!;
  private CheckBox _isInTheMix = null!;
  private Button _next = null!;
  private Record? _pointed, _chosen;
  private bool _reading;

  public RecordShelf() => MouseFilter = MouseFilterEnum.Ignore;

  public bool Shown => _stage.Visible;

  public override void _Ready() {
    var shelf = new GridContainer { Columns = IN_A_ROW, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) shelf.AddThemeConstantOverride(side, 7);
    foreach (var record in Records.ALL) shelf.AddChild(Sleeve(record));

    (_title, _note) = (Ui.Text("", "Title").Sized(30), Ui.Text("", "Caption"));
    _isInTheMix = new CheckBox { Text = "In the mix", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = "Whether it comes up on its own" };
    _isInTheMix.Toggled += Mix;
    _next = Ui.Button("Something else", "SmallButton", () => MusicPlayer.Instance?.Skip());
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, 48f);
    var words = Ui.Column(-4, _title, _note).Grow();
    words.CustomMinimumSize = new Vector2(0f, 62f);
    words.Alignment = BoxContainer.AlignmentMode.Center;
    foreach (var control in (Control[])[_isInTheMix, _next]) control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    done.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    _stage = Ui.Stage(Ui.Panel("Modal", Ui.Column(14, Ui.NamePlate(Ui.Text("Records"), 56f, centered: true, room: 6f), shelf, Ui.Row(18, words, _isInTheMix, _next, done))), Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    SetProcess(false);
  }

  /// <summary>Whom a record is about, or when it's played.</summary>
  private static string NoteOf(Record record) => record.Tribe is { } tribe ? TechCatalog.TribeName(tribe) : record.Tune switch {
    Records.THEME => "Before a match",
    Records.EVENING => "After dark",
    Records.WINTER => "In winter",
    Records.WAR => "For a war",
    Records.VICTORY => "For who wins",
    Records.DEFEAT => "For who doesn't",
    _ => "Any time",
  };

  /// <summary>A record in front of its sleeve: the label has the color of a tribe, and their head sticks out.</summary>
  private Button Sleeve(Record record) {
    var card = Ui.Button("", "CardButton", () => PutOn(record));
    card.CustomMinimumSize = new Vector2(SIDE, SIDE);
    TextureRect Hang(Texture2D texture, float size, Vector2 middle) {
      var picture = Ui.Picture(texture, size, size);
      card.AddChild(picture);
      (picture.Position, picture.Size, picture.PivotOffset) = (middle - (Vector2.One * size * 0.5f), Vector2.One * size, Vector2.One * size * 0.5f);
      return picture;
    }
    var disc = Hang(PortraitStudio.Model("table/record", record.Paint, 45f, -90f), DISC, new Vector2(SIDE * 0.46f, SIDE * 0.47f));
    Hang(record.Tribe is { } tribe ? PortraitStudio.Head(tribe, record.Paint) : PortraitStudio.Token(record.Token), HEAD, new Vector2(SIDE * 0.74f, SIDE * 0.72f));
    card.MouseEntered += () => Point(record);
    card.MouseExited += () => Point(null);
    _cards[record] = (card, disc);
    return card;
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }

  public void Open() {
    if (Shown || MusicPlayer.Instance is not { } band) return;
    (_chosen, _pointed) = (band.Now, null);
    band.TitleChanged += Follow;
    _stage.Visible = true;
    SetProcess(true);
    Write();
  }

  public void Close() {
    if (!Shown) return;
    _stage.Visible = false;
    SetProcess(false);
    if (MusicPlayer.Instance is { } band) band.TitleChanged -= Follow;
  }

  public override void _ExitTree() {
    if (_stage != null) Close();
  }

  public override void _Process(double delta) {
    if (MusicPlayer.Instance?.Now is { } now && _cards.TryGetValue(now, out var playing)) playing.Disc.Rotation = Mathf.PosMod(playing.Disc.Rotation + (float)(delta * SPEED * Math.Tau), Mathf.Tau);
  }

  private void Follow() {
    if (MusicPlayer.Instance?.Now is { } now) _chosen = now;
    Write();
  }

  private void Point(Record? record) {
    _pointed = record;
    Write();
  }

  private void PutOn(Record record) {
    if (MusicPlayer.Instance is not { } band || band.Now == record) return;
    // Nobody puts on a record to hear nothing.
    if (Settings.Instance is { } settings) {
      if (settings.Muted) settings.Muted = false;
      if (settings.Music <= 0f) settings.Music = 0.5f;
    }
    _chosen = record;
    SoundManager.Instance?.PlayNeedle();
    band.PutOn(record);
    Write();
  }

  private void Mix(bool isIn) {
    if (_reading || (_pointed ?? _chosen) is not { } record || Settings.Instance is not { } settings) return;
    SoundManager.Instance?.PlayClick();
    settings.PutAway = isIn ? [.. settings.PutAway.Where(tune => tune != record.Tune)] : [.. settings.PutAway.Append(record.Tune).Distinct()];
    Write();
  }

  /// <summary>Tells about the record below the pointer, or about the one that is playing.</summary>
  private void Write() {
    var (away, now) = (Settings.Instance?.PutAway ?? [], MusicPlayer.Instance?.Now);
    foreach (var (record, (card, disc)) in _cards) {
      card.ThemeTypeVariation = record == now ? "CardPrimaryButton" : "CardButton";
      foreach (var child in card.GetChildren()) ((CanvasItem)child).Modulate = new Color(1f, 1f, 1f, away.Contains(record.Tune) ? ASLEEP : 1f);
      if (record != now) disc.Rotation = 0f;
    }
    var about = _pointed ?? _chosen;
    (_title.Text, _note.Text) = (about?.Title ?? "Pick a record", about == null ? "" : NoteOf(about));
    _isInTheMix.Visible = _chosen != null;
    _next.Visible = now != null;
    _reading = true;
    if ((_pointed ?? _chosen) is { } one) _isInTheMix.ButtonPressed = !away.Contains(one.Tune);
    _reading = false;
  }
}
