namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// As long as it's there the game goes on, but nothing is drawn. Where there is no graphics card every picture of a table takes
/// seconds, and most tests don't look at it.
/// </summary>
internal sealed class EyesClosed : IDisposable {
  private readonly bool _wereOpen = RenderingServer.RenderLoopEnabled;

  public EyesClosed() => RenderingServer.RenderLoopEnabled = false;

  public void Dispose() => RenderingServer.RenderLoopEnabled = _wereOpen;
}
