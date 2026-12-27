namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A drawer of the workbench: things that can be taken out, and what stands on the table next to it to show what comes of that. For another drawer it
/// takes another one of these, and a place in the list of the <see cref="WorkbenchWindow"/>.
/// </summary>
internal abstract class Drawer {
  /// <summary>Something that lies in there.</summary>
  /// <param name="Button">What somebody presses to take it.</param>
  /// <param name="Name">What it's called.</param>
  /// <param name="IsTaken">Whether it's what the player has now.</param>
  /// <param name="Show">Has it look like what it is now.</param>
  private sealed record Thing(Button Button, string Name, Func<bool> IsTaken, Action? Show);

  private readonly List<Thing> _things = [];

  /// <summary>What it says on the tab, and over the whole workbench as long as it's open.</summary>
  public abstract string Name { get; }
  public abstract string Title { get; }

  /// <summary>What it says below: the name of what somebody points at or, if there isn't anything, of what they have.</summary>
  public event Action<string>? Said;
  /// <summary>Raised whenever the player has something else than before.</summary>
  public event Action? Marked;

  /// <summary>Whether something is going on that nobody walks away from.</summary>
  public virtual bool IsBusy => false;
  /// <summary>How many things are in there.</summary>
  internal int Count => _things.Count;

  /// <summary>Puts on the table what the drawer is about, or leaves there what fits.</summary>
  /// <param name="now">What is there now.</param>
  public abstract Control Lay(Control? now);
  /// <summary>Puts everything into it.</summary>
  protected abstract Control Fill();
  /// <summary>The die decides.</summary>
  public abstract void Roll();
  /// <summary>What there is to say about something with that name.</summary>
  protected virtual string Describe(string name) => name;
  /// <summary>What it says as long as nobody points at anything.</summary>
  protected virtual string Taken => _things.Find(thing => thing.IsTaken())?.Name ?? "";

  /// <summary>Pulls it out.</summary>
  /// <returns>Everything that is in there.</returns>
  public Control Open() {
    _things.Clear();
    var inside = Fill();
    Mark();
    return inside;
  }

  /// <summary>Shows what the player has now.</summary>
  protected void Mark() {
    foreach (var thing in _things) {
      if (thing.Button is PaintDot dot) dot.IsTaken = thing.IsTaken();
      else thing.Button.ThemeTypeVariation = thing.IsTaken() ? "CardPrimaryButton" : "CardButton";
      thing.Show?.Invoke();
    }
    Say(Taken);
    Marked?.Invoke();
  }

  /// <summary>Empties a part of it: whatever was in there is gone.</summary>
  protected void Empty(Control part) {
    _things.RemoveAll(thing => part.IsAncestorOf(thing.Button));
    Ui.Clear(part);
  }

  private void Say(string name) => Said?.Invoke(name.Length > 0 ? Describe(name) : "");

  protected static GridContainer Shelf(int columns, int gap) {
    var shelf = Ui.Grid(columns, gap, gap).Centered();
    shelf.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    return shelf;
  }

  /// <summary>Something whose name is written below when the pointer is on it.</summary>
  protected T Named<T>(T button, string name, Func<bool> isTaken, Action? show = null) where T : Button {
    button.SetMeta("name", name);
    button.MouseEntered += () => Say(name);
    button.MouseExited += () => Say(Taken);
    _things.Add(new Thing(button, name, isTaken, show));
    return button;
  }

  /// <summary>Something with a picture that says what it is.</summary>
  protected Button Pictured(string name, Vector2 size, Func<Texture2D> picture, float width, Func<bool> isTaken, Action take) {
    var button = Ui.Button("", "CardButton", take);
    button.CustomMinimumSize = size;
    var print = Ui.Picture(picture(), width, width);
    button.AddChild(print);
    print.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
    (print.OffsetLeft, print.OffsetRight, print.OffsetTop, print.OffsetBottom) = (-width * 0.5f, width * 0.5f, -width * 0.5f, width * 0.5f);
    return Named(button, name, isTaken, () => PortraitStudio.Hang(print, picture()));
  }

  /// <summary>Something that has its name written on it.</summary>
  protected Button Written(string name, Vector2 size, Func<bool> isTaken, Action take) {
    var button = Ui.Button(name, "CardButton", take);
    button.CustomMinimumSize = size;
    _things.Add(new Thing(button, "", isTaken, null));
    return button;
  }

  protected static T Any<T>() where T : struct, Enum => Any(Enum.GetValues<T>());
  protected static T Any<T>(IReadOnlyList<T> things) => things[Random.Shared.Next(things.Count)];
}
