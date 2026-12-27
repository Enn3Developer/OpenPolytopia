namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What the things that do nothing special do when somebody pushes them.</summary>
internal enum Push {
  /// <summary>Heavy ones lean on an edge of their foot and come back.</summary>
  Rocks,
  /// <summary>Light ones leap on the spot.</summary>
  Hops,
  /// <summary>Flat round ones go around on their rim.</summary>
  Rattles,
  /// <summary>Long ones that lie on their side turn on the cloth.</summary>
  Spins,
  /// <summary>Paper on the cloth: there is nothing to push.</summary>
  Stays,
}
