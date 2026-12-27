namespace OpenPolytopia;

using System;
using Godot;

/// <summary>A piece of painted wood with the name of a chapter, glued to its first sheet.</summary>
internal sealed partial class ChapterTab : Button {
  /// <summary>How tall it is, how far it sticks out of the cover, and how much of it is glued below the page.</summary>
  public const float HEIGHT = 84f, OUTSIDE = 80f, GLUE = 16f;

  public ChapterTab() : this(Chapter.Rules, true, () => { }) { }

  public ChapterTab(Chapter chapter, bool left, Action picked, bool isOpen = false) {
    var paint = chapter.PaintOf();
    FocusMode = FocusModeEnum.None;
    MouseDefaultCursorShape = CursorShape.PointingHand;
    Size = CustomMinimumSize = new Vector2(OUTSIDE + OpenBook.COVER + GLUE, HEIGHT);
    // The open one is lit, the others wait.
    var color = isOpen ? paint : paint.Darkened(0.16f);
    foreach (var (state, look) in ((string, Color)[])[("normal", color), ("hover", paint.Lightened(0.08f)), ("pressed", paint.Darkened(0.2f)), ("focus", Colors.Transparent)])
      AddThemeStyleboxOverride(state, state == "focus" ? new StyleBoxEmpty() : CarvedBox.Painted(look, cut: 12f, depth: 4f, bevel: 2f));
    var name = Ui.Text(chapter.TabOf(), "CardName", UiTheme.Cream, HorizontalAlignment.Center);
    var content = Ui.Column(-3, Ui.Token(chapter.TokenOf(), 44f).Centered(), name);
    content.Alignment = BoxContainer.AlignmentMode.Center;
    this.Cover(content);
    (content.OffsetLeft, content.OffsetRight, content.OffsetBottom) = (left ? 0f : GLUE, left ? -GLUE : 0f, -3f);
    Pressed += () => {
      SoundManager.Instance?.PlayClick();
      picked();
    };
  }
}
