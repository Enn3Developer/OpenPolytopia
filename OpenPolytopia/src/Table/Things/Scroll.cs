namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>An old map. Whoever pulls it wants to see where everything is.</summary>
internal sealed partial class Scroll : TableThing {
  private readonly Track _track = null!;

  public event Action? Asked;

  public Scroll() { }
  public Scroll(ModelLibrary models) {
    Add(models["table/scroll"]);
    _track = AddTrack();
  }

  public override void Touch() {
    Asked?.Invoke();
    if (IsMoving) return;
    SoundManager.Instance?.PlayRustle(1f);
    Hop(_track, Whole, 0.09f, knock: 0.25f);
  }
}
