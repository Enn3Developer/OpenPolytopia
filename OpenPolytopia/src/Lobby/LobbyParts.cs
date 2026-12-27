namespace OpenPolytopia;

using Godot;

/// <summary>Pieces that several parts of the lobby are made of.</summary>
internal static class LobbyParts {
  public const float SIDE_WIDTH = 372f;
  /// <summary>Room for the names of the fields on the side.</summary>
  public const float FIELD_LABEL = 62f;

  /// <summary>Something from the table and a few words, where a list is empty.</summary>
  public static Control Nothing(string prop, string text) => Nothing(PortraitStudio.Model("table/" + prop, MySet.Color), text);

  public static Control Nothing(Texture2D thing, string text) {
    var picture = Ui.Picture(thing, 96f, 96f);
    var words = Ui.Paragraph(text, "Caption", HorizontalAlignment.Center);
    words.CustomMinimumSize = new Vector2(260f, 0f);
    return Ui.Margin(10, 26, 10, 10, Ui.Column(6, picture, words));
  }

  /// <summary>Lines that end with an ellipsis instead of making their row wider.</summary>
  public static void Clip(params Label[] lines) {
    foreach (var line in lines) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
  }

  public static HBoxContainer Field(string label, Control input) {
    var text = Ui.Text(label, "Strong");
    text.CustomMinimumSize = new Vector2(FIELD_LABEL, 0f);
    return Ui.Row(12, text, input.Grow());
  }

  /// <summary>Puts something into a corner of whatever it's added to.</summary>
  public static T Corner<T>(this T control, Control.SizeFlags across, Control.SizeFlags down) where T : Control {
    (control.SizeFlagsHorizontal, control.SizeFlagsVertical) = (across, down);
    return control;
  }

  /// <summary>Nobody reads the beginning of a long conversation.</summary>
  public static void Forget(this VBoxContainer list, int most) {
    while (list.GetChildCount() > most) {
      var oldest = list.GetChild(0);
      list.RemoveChild(oldest);
      oldest.QueueFree();
    }
  }
}
