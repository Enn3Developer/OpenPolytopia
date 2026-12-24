namespace OpenPolytopia;

using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Server;

/// <summary>
/// The server for who plays on this computer: the same one that runs on the internet, inside the game and with a database of
/// its own. It's there only while somebody plays with it, and nobody else can reach it.
/// </summary>
public static class HomeServer {
  /// <summary>Accounts here are names on a list: whoever is at the computer can take any of them.</summary>
  internal const string PASSWORD = "the door is always open";

  private static readonly object _lock = new();
  private static Task<int>? _port;
  private static Task _running = Task.CompletedTask;
  private static CancellationTokenSource _life = new();

  /// <summary>Where the matches are kept. Tests have a file of their own.</summary>
  internal static string FilePath { get; set; } = "user://this_computer.db";

  /// <summary>Opens it, unless it's open already, and says at which port.</summary>
  public static Task<int> OpenAsync() {
    lock (_lock) {
      if (_port is { IsFaulted: false } open) return open;
      var (before, path) = (_running, ProjectSettings.GlobalizePath(FilePath));
      var opened = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
      var life = _life = new CancellationTokenSource();
      _port = opened.Task;
      _running = Task.Run(async () => {
        // The one before has to be out of the way: they share the database.
        try { await before; }
        catch (Exception) { }
        try {
          using var server = new GameServer(0, "127.0.0.1", path) { HousePassword = PASSWORD };
          using var end = life.Token.Register(server.Stop);
          var serving = server.RunAsync();
          opened.TrySetResult(await server.Listening);
          await serving;
        }
        catch (Exception e) {
          if (!opened.TrySetException(e)) GD.PushError($"The matches of this computer have stopped: {e}");
        }
      });
      return _port;
    }
  }

  /// <summary>Everything is saved after every move: there is nothing to wait for.</summary>
  public static void Close() {
    lock (_lock) {
      _life.Cancel();
      _port = null;
    }
  }
}
