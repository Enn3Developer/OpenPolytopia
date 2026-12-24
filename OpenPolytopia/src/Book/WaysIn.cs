namespace OpenPolytopia;

using System;
using Godot;

/// <summary>Where the rulebook can be picked up from: a button next to another one, or a card that it knows something about.</summary>
internal static class WaysIn {
  private const float GAP = 10f, MARK = 30f;

  /// <summary>Puts the rulebook on the left of a button, as tall as that one.</summary>
  public static Button LeaveRulebook(this Button neighbor, string text = "") {
    var button = Ui.TokenButton(text, "FloatButton", "rulebook", text.Length > 0 ? 36 : 32, () => Rulebook.Instance?.Open(), "How to play, and everything there is in the box (F1)");
    button.CustomMinimumSize = new Vector2(0f, neighbor.CustomMinimumSize.Y);
    var place = neighbor.GetParent();
    place.AddChild(button);
    place.MoveChild(button, neighbor.GetIndex());
    if (place is Container) return button;

    // Nobody keeps them next to each other there: it follows the other one.
    void Follow() => button.Position = neighbor.Position - new Vector2(button.Size.X + GAP, 0f);
    neighbor.ItemRectChanged += Follow;
    button.Resized += Follow;
    Follow();
    return button;
  }

  /// <summary>
  /// While the pointer is on a card, a small book in its corner opens the page about it. So do the right button of the mouse
  /// and F1.
  /// </summary>
  /// <param name="card">What the pointer has to be on.</param>
  /// <param name="subject">The entry about it, asked every time because cards can change.</param>
  /// <param name="top">How far below the upper edge the small book is.</param>
  /// <param name="on">Where to put it, if the card has a part that moves.</param>
  public static void Explains(this Control card, Func<string> subject, float top = 6f, Control? on = null) {
    void Open() => Rulebook.Instance?.Open(subject());
    var mark = Ui.IconButton("book", Open, "Read about it in the rulebook (right click)");
    // Whoever goes from the card to the mark is still on the card. But a button lets a click go on to what is around it, and
    // whoever wants to read about a card doesn't want to play it.
    (mark.MouseFilter, mark.Visible) = (Control.MouseFilterEnum.Pass, false);
    mark.GuiInput += input => {
      if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click) return;
      mark.AcceptEvent();
      if (!click.Pressed && new Rect2(Vector2.Zero, mark.Size).HasPoint(click.Position)) mark.EmitSignal(BaseButton.SignalName.Pressed);
    };
    // Some cards are dark, and it has to be seen on all of them.
    mark.AddThemeStyleboxOverride("normal", new CarvedBox { Face = UiTheme.Paper, Cut = 8f, Bevel = 0f, Depth = 0f });
    (on ?? card).AddChild(mark);
    mark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
    (mark.OffsetLeft, mark.OffsetRight, mark.OffsetTop, mark.OffsetBottom) = (-MARK - 5f, -5f, top, top + MARK);

    card.MouseEntered += () => {
      mark.MoveToFront();
      mark.Visible = true;
      Rulebook.Instance?.Point(card, subject);
    };
    card.MouseExited += () => {
      mark.Visible = false;
      Rulebook.Instance?.LookAway(card);
    };
    card.TreeExiting += () => Rulebook.Instance?.LookAway(card);
    card.GuiInput += input => {
      if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
      Open();
      card.AcceptEvent();
    };
  }
}
