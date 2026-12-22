namespace OpenPolytopia;

using System;
using Godot;

/// <summary>Window that asks before something that cannot be undone.</summary>
internal sealed partial class Question : Control {
  private const float WIDTH = 480f;

  private Control? _stage;
  private Action? _confirmed;

  public Question() => MouseFilter = MouseFilterEnum.Ignore;

  /// <summary>Whether it is waiting for an answer.</summary>
  public bool Asking => _stage != null;

  /// <param name="title">Name of the window.</param>
  /// <param name="words">What is going to happen.</param>
  /// <param name="answer">Word on the button that goes on with it.</param>
  /// <param name="confirmed">Called when that button is pressed.</param>
  public void Ask(string title, string words, string answer, Action confirmed) {
    Drop();
    _confirmed = confirmed;
    var no = Ui.Button("Cancel", "Button", Drop);
    var yes = Ui.Button(answer, "DangerButton", Confirm);
    foreach (var button in (Button[])[no, yes]) button.CustomMinimumSize = new Vector2(160f, 50f);
    var window = Ui.Panel("Modal", Ui.Column(20,
      Ui.NamePlate(Ui.Text(title), 56f, centered: true, room: 8f),
      Ui.Paragraph(words, align: HorizontalAlignment.Center).Sized(18),
      Ui.Row(14, no, yes).Centered()));
    window.CustomMinimumSize = new Vector2(WIDTH, 0f);

    _stage = Ui.Stage(window, Drop);
    _stage.Visible = true;
    AddChild(_stage);
    _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  public override void _Input(InputEvent @event) {
    if (_stage == null || @event is not InputEventKey { Pressed: true } key) return;
    if (key.Keycode == Key.Escape) Drop();
    else if (key.Keycode is Key.Enter or Key.KpEnter && !key.Echo) Confirm();
    GetViewport().SetInputAsHandled();
  }

  private void Confirm() {
    var confirmed = _confirmed;
    Drop();
    confirmed?.Invoke();
  }

  private void Drop() {
    _stage?.QueueFree();
    (_stage, _confirmed) = (null, null);
  }
}
