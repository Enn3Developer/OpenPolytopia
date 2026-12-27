namespace OpenPolytopia;

using Godot;

/// <summary>Lines that look like words to whoever only sees them go by.</summary>
internal sealed partial class Scribble : Control {
  private static readonly float[] _words = [0.52f, 0f, 0.96f, 0.90f, 0.98f, 0.61f, 0f, 0.94f, 0.99f, 0.88f, 0.95f, 0.43f, 0f, 0.97f, 0.91f, 0.70f];

  public Scribble() => MouseFilter = MouseFilterEnum.Ignore;

  public override void _Draw() {
    for (var i = 0; i < _words.Length; i++)
      DrawRect(new Rect2(0f, 14f + (i * 31f), Size.X * _words[i], i == 0 ? 17f : 8f), new Color(UiTheme.InkFaint, i == 0 ? 0.55f : 0.32f));
  }
}
