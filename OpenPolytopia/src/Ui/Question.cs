namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>Window that asks before something that cannot be undone, or for a name.</summary>
internal sealed partial class Question : Dialog {
  private const float WIDTH = 480f;

  private Action? _confirmed;
  private LineEdit? _input;

  /// <param name="title">Name of the window.</param>
  /// <param name="words">What is going to happen.</param>
  /// <param name="answer">Word on the button that goes on with it.</param>
  /// <param name="confirmed">Called when that button is pressed.</param>
  public void Ask(string title, string words, string answer, Action confirmed) {
    Close();
    _confirmed = confirmed;
    Open(title, words, null, Ui.Button(answer, "DangerButton", Confirm));
  }

  /// <param name="title">Name of the window.</param>
  /// <param name="words">What the name is for.</param>
  /// <param name="known">Names that are only a click away.</param>
  /// <param name="answer">Word on the button that goes on with it.</param>
  /// <param name="problem">What is wrong with a name, if anything.</param>
  /// <param name="named">Called with the name.</param>
  /// <param name="now">The name there is now.</param>
  /// <param name="longest">How many letters there is room for.</param>
  public void AskName(string title, string words, IReadOnlyList<string> known, string answer, Func<string, string?> problem, Action<string> named, string now = "", int longest = AccountRules.MAX_USERNAME_LENGTH) {
    Close();
    var input = _input = new LineEdit { Text = now, PlaceholderText = "Name", MaxLength = longest, CustomMinimumSize = new Vector2(0f, 46f) };
    var wrong = Ui.Text("", "Caption", UiTheme.Danger, HorizontalAlignment.Center);
    void Choose(string name) {
      if (problem(name) is { } trouble) {
        wrong.Text = trouble;
        return;
      }
      Close();
      named(name);
    }
    _confirmed = () => Choose(input.Text.Trim());
    var names = Ui.Row(8, [.. known.Select(name => Ui.Button(name, "SmallButton", () => Choose(name)))]).Centered();
    names.Visible = known.Count > 0;
    Open(title, words, Ui.Column(10, input, names, wrong), Ui.Button(answer, "PrimaryButton", Confirm));
    input.GrabFocus();
    input.SelectAll();
  }

  private void Open(string title, string words, Control? more, Button yes) {
    var no = Ui.Button("Cancel", "Button", Close);
    foreach (var button in (Button[])[no, yes]) button.CustomMinimumSize = new Vector2(160f, 50f);
    var content = Ui.Column(20, Ui.NamePlate(Ui.Text(title), 56f, centered: true, room: 8f), Ui.Paragraph(words, align: HorizontalAlignment.Center).Sized(18));
    if (more != null) content.AddChild(more);
    content.AddChild(Ui.Row(14, no, yes).Centered());
    var window = Ui.Panel("Modal", content);
    window.CustomMinimumSize = new Vector2(WIDTH, 0f);
    Furnish(window);
    Appear();
  }

  protected override bool Takes(InputEventKey key) {
    if (key.Keycode == Key.Escape) Close();
    else if (key.Keycode is Key.Enter or Key.KpEnter && !key.Echo) Confirm();
    // Somebody is writing a name.
    else return _input == null;
    return true;
  }

  private void Confirm() {
    var confirmed = _confirmed;
    // Names may still be wrong: then the window stays.
    if (_input == null) Close();
    confirmed?.Invoke();
  }

  protected override void OnVanished() => (_confirmed, _input) = (null, null);
}
