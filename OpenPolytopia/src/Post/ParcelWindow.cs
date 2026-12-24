namespace OpenPolytopia;

using System;
using System.Globalization;
using Godot;
using Updates;

/// <summary>
/// What is in the parcel, how much of it is still on its way, and the one button that makes sense now. Below that is what the
/// player can choose about new versions in general: it's also the window that the settings open.
/// </summary>
internal sealed partial class ParcelWindow : Control {
  private const float WIDTH = 580f, PICTURE = 132f;

  private static readonly (Habit Habit, string Name)[] _habits = [(Habit.OnTheirOwn, "On their own"), (Habit.AskFirst, "Ask me first"), (Habit.Never, "Never")];

  private readonly Label _title = Ui.Text("", "OnWood"), _version = Ui.Text("", "Display"), _date = Ui.Text("", "Caption"), _line = Ui.Paragraph(""), _warning = Ui.Paragraph("");
  private readonly TextureRect _picture = Ui.Picture(PortraitStudio.Scene("delivery", Parcel.Pose, -26f), PICTURE, PICTURE);
  private readonly VBoxContainer _headlines = Ui.Column(4);
  private readonly ProgressBar _progress = new() { ShowPercentage = false, CustomMinimumSize = new Vector2(0f, 14f), MouseFilter = MouseFilterEnum.Ignore };
  private readonly Button _deed, _later, _look, _count;
  private readonly OptionButton _habit;
  private readonly Control _stage, _choices;
  private Delivery? _shown;
  private string? _reason;
  /// <summary>Whether the new version is ready, but stays packed without a yes.</summary>
  private bool _canWait;

  public bool Shown => _stage.Visible;

  public ParcelWindow() {
    MouseFilter = MouseFilterEnum.Ignore;
    _deed = Ui.Button("", "PrimaryButton", Do);
    _later = Ui.Button("Later", "Button", () => {
      // "Next time" is a yes too.
      if (_canWait) Postman.Instance?.Agree();
      Close();
    });
    foreach (var button in (Button[])[_deed, _later]) button.CustomMinimumSize = new Vector2(150f, 50f);
    _habit = new OptionButton { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(176f, 0f) };
    foreach (var (habit, words) in _habits) _habit.AddItem(words, (int)habit);
    _habit.TooltipText = "On their own: they arrive while you do something else, and unpack themselves the next time you open the game.\nThe ones that not everybody can play with always wait for a yes.";
    _habit.ItemSelected += item => {
      SoundManager.Instance?.PlayClick();
      if (Postman.Instance is { } postman) postman.Habit = (Habit)_habit.GetItemId((int)item);
    };
    _look = Ui.Button("Look now", "QuietButton", () => Postman.Instance?.Look(), tooltip: "Check for updates. GitHub only gets to know which version you have");
    _count = Ui.Button("Count the pieces", "QuietButton", () => Postman.Instance?.CountPieces(), tooltip: "Verify the files of the game, and replace the broken ones");
    _line.AddThemeFontSizeOverride("font_size", 17);
    _warning.AddThemeFontSizeOverride("font_size", 17);
    _version.AddThemeFontSizeOverride("font_size", 46);
    _warning.Paint(UiTheme.OnPaper(UiTheme.Brass));

    var name = Ui.Column(-6, _version, _date).Grow();
    name.Alignment = BoxContainer.AlignmentMode.Center;
    _choices = Ui.Column(12, Ui.Rule(), Ui.Row(10, Ui.Text("New versions arrive", "Strong"), _habit, new Control().Grow(), _look, _count));
    var window = Ui.Panel("Modal", Ui.Column(14,
      Ui.NamePlate(_title, 56f, centered: true, room: 6f),
      Ui.Row(18, name, Ui.Overhang(_picture, new Vector2(PICTURE, 78f), new Vector2(0f, -46f))),
      _headlines, _progress, _line, _warning,
      Ui.Row(12, _deed, _later).Centered(), _choices));
    window.CustomMinimumSize = new Vector2(WIDTH, 0f);
    _stage = Ui.Stage(window, Close);
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  public override void _EnterTree() {
    if (Postman.Instance is { } postman) postman.Changed += Read;
  }

  public override void _ExitTree() {
    if (Postman.Instance is { } postman) postman.Changed -= Read;
  }

  /// <param name="reason">Why it opens, if nobody has asked for it.</param>
  public void Open(string? reason = null) {
    _reason = reason;
    _stage.Visible = true;
    _shown = null;
    Read();
  }

  /// <summary>Whoever has read that something didn't work doesn't have to read it again.</summary>
  public void Close() {
    if (!Shown) return;
    _stage.Visible = false;
    Postman.Instance?.Acknowledge();
  }

  private void Do() {
    if (_shown == null || Postman.Instance is not { } postman) return;
    switch (ParcelWords.Button(_shown).Deed) {
      case ParcelDeed.Restart:
        // Whoever restarts now has said yes, whatever it is.
        postman.Agree();
        // It takes a moment until somebody has answered, and whoever has pressed a button wants to see that something happens.
        (_deed.Text, _deed.Disabled) = ("Unpacking...", true);
        var pause = CreateTween();
        pause.TweenInterval(0.1);
        pause.TweenCallback(Callable.From(() => {
          if (postman.Restart()) return;
          _shown = null;
          Read();
        }));
        break;
      case ParcelDeed.BringIt or ParcelDeed.TryAgain: postman.Agree(); break;
      case ParcelDeed.TryNow: postman.Look(); break;
      case ParcelDeed.ShowByHand: postman.ShowByHand(); break;
      case ParcelDeed.Download: Postman.OpenDownloads(); break;
    }
  }

  private void Read() {
    if (!Shown || Postman.Instance?.Delivery is not { } delivery || delivery == _shown) return;
    _shown = delivery;
    var (update, news) = (delivery.Update, delivery.HasParcel ? delivery.Update.News : null);
    _title.Text = news == null ? "Updates" : update.Stage == Stage.Returned ? "Back to the sender" : "A parcel for you";
    _version.Text = news?.Version ?? delivery.Version;
    _date.Text = news == null ? "The version you have" : string.Create(CultureInfo.InvariantCulture, $"Sent on {news.Date:d MMMM}. You have {delivery.Version}");
    _picture.GetParent<Control>().Visible = news != null;
    Ui.Clear(_headlines);
    if (update.Stage != Stage.Returned) foreach (var line in news?.Headlines ?? []) _headlines.AddChild(Ui.Row(9, Ui.Token("star", 20f), Ui.Paragraph(line, "Strong").Sized(16)));
    _headlines.Visible = _headlines.GetChildCount() > 0;
    // Nobody wants to see a bar that has just begun and doesn't know where it ends.
    _progress.Visible = update is { Stage: Stage.Arriving, Total: > 0 };
    (_progress.MaxValue, _progress.Value) = (Math.Max(1, update.Total), update.Done);
    _line.Text = _reason == null ? ParcelWords.Line(delivery) : $"{_reason} {ParcelWords.Line(delivery)}";
    _warning.Text = ParcelWords.Warning(delivery) ?? "";
    _warning.Visible = _warning.Text.Length > 0;

    var (deed, text) = ParcelWords.Button(delivery);
    (_deed.Visible, _deed.Text, _deed.Disabled) = (deed != ParcelDeed.None, text, false);
    _canWait = update.Stage == Stage.Ready && !delivery.IsWelcome;
    _later.Text = _canWait ? "Next time" : deed == ParcelDeed.None ? "Fine" : deed == ParcelDeed.TryAgain ? "Leave it" : "Later";
    _habit.Select(_habit.GetItemIndex((int)delivery.Habit));
    _choices.Visible = delivery.Obstacle is Obstacle.None;
    _look.Disabled = update.Stage is Stage.Looking or Stage.Counting or Stage.Trying || update is { Stage: Stage.Arriving, Trouble: Trouble.None };
    _count.Disabled = _look.Disabled;
  }

  public override void _Input(InputEvent @event) {
    if (!Shown || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    Close();
    GetViewport().SetInputAsHandled();
  }
}
