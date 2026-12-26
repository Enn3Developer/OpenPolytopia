namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What can be done with a key, and could be done with another one.</summary>
public enum Shortcut { NextUnit, EndTurn, Technologies, Map, Capital, Picture, Token, Advice, Rulebook, Sound, FullScreen }

/// <summary>
/// Which key does what. Every player may have it their own way: a key that already does something changes places with the other one, so that
/// nothing is ever left without a key.
/// </summary>
internal static class Shortcuts {
  private static readonly Dictionary<Shortcut, Key> _usual = new() {
    [Shortcut.NextUnit] = Key.Space, [Shortcut.EndTurn] = Key.Enter, [Shortcut.Technologies] = Key.T, [Shortcut.Map] = Key.G, [Shortcut.Capital] = Key.C, [Shortcut.Picture] = Key.P,
    [Shortcut.Token] = Key.E, [Shortcut.Advice] = Key.H, [Shortcut.Rulebook] = Key.F1, [Shortcut.Sound] = Key.M, [Shortcut.FullScreen] = Key.F11,
  };

  /// <summary>These look around on the board, go back, or do nothing on their own.</summary>
  private static readonly HashSet<Key> _taken = [
    Key.None, Key.Unknown, Key.Escape, Key.W, Key.A, Key.S, Key.D, Key.Up, Key.Down, Key.Left, Key.Right, Key.Equal, Key.Minus, Key.KpAdd, Key.KpSubtract,
    Key.Shift, Key.Ctrl, Key.Alt, Key.Meta, Key.Capslock, Key.Numlock, Key.Scrolllock, Key.Print, Key.Pause, Key.Menu,
  ];

  public static Key Of(Shortcut shortcut) => Settings.Instance?.KeyFor(shortcut) is { } key && CanBe(key) ? key : _usual[shortcut];
  public static bool CanBe(Key key) => !_taken.Contains(key);
  public static bool AreUsual => _usual.All(pair => Of(pair.Key) == pair.Value);

  public static string NameOf(Shortcut shortcut) => NameOf(Of(shortcut));
  public static string NameOf(Key key) => OS.GetKeycodeString(key);

  /// <summary>What somebody who presses a key wants; nothing if it's a key for the computer, or for nobody.</summary>
  public static Shortcut? Meant(InputEventKey key) {
    if (key.CtrlPressed || key.MetaPressed || key.AltPressed) return null;
    var pressed = Plain(key.Keycode);
    foreach (var shortcut in _usual.Keys) if (Of(shortcut) == pressed) return shortcut;
    return null;
  }

  public static bool Is(this InputEventKey key, Shortcut shortcut) => Meant(key) == shortcut;

  /// <summary>Tells on a button which key does the same. It looks again whenever the pointer comes: by then it may be another one.</summary>
  /// <param name="button">The button.</param>
  /// <param name="shortcut">What it does.</param>
  /// <param name="words">What else there is to say about it.</param>
  public static T TellsKey<T>(this T button, Shortcut shortcut, string words = "") where T : Button {
    void Write() => button.TooltipText = words.Length == 0 ? NameOf(shortcut) : $"{words} ({NameOf(shortcut)})";
    Write();
    button.MouseEntered += Write;
    return button;
  }

  /// <summary>Whoever ends their turn on the number pad ends it, too.</summary>
  public static Key Plain(Key key) => key == Key.KpEnter ? Key.Enter : key;

  /// <summary>Gives something another key.</summary>
  /// <returns>What has the old one now, if the two have changed places.</returns>
  public static Shortcut? Assign(Shortcut shortcut, Key key) {
    if (Settings.Instance is not { } settings || !CanBe(key = Plain(key))) return null;
    var (old, other) = (Of(shortcut), _usual.Keys.Where(one => one != shortcut && Of(one) == key).Cast<Shortcut?>().FirstOrDefault());
    if (other is { } moved) settings.KeepKey(moved, old);
    settings.KeepKey(shortcut, key);
    return other;
  }

  public static void Reset() {
    foreach (var (shortcut, key) in _usual) Settings.Instance?.KeepKey(shortcut, key);
  }
}

/// <summary>What is written on a key: always the same, or whatever does something now.</summary>
internal readonly record struct KeyCap(Shortcut? Shortcut, string Text) {
  public static implicit operator KeyCap(Shortcut shortcut) => new(shortcut, "");
  public static implicit operator KeyCap(string text) => new(null, text);
  public override string ToString() => Shortcut is { } shortcut ? Shortcuts.NameOf(shortcut) : Text;
}
