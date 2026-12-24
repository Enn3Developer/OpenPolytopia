namespace OpenPolytopia;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Server;
using FileAccess = System.IO.FileAccess;

/// <summary>
/// The server for who plays on this computer: the same one that runs on the internet, inside the game and with a database of
/// its own. It's there only while somebody plays with it, and nobody else can reach it. When the game is open more than once
/// only the first one has it, because there is only one database: the others play with that one.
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
          using var key = TakeKey(path);
          if (key == null) {
            // It may go away at any time, and then the next one who asks has to look again.
            lock (_lock) if (_port == opened.Task) _port = null;
            opened.TrySetResult(await AskAtTheDoorAsync(path, life.Token));
            return;
          }
          File.Delete(DoorOf(path));
          using var server = new GameServer(0, "127.0.0.1", path) { HousePassword = PASSWORD };
          using var end = life.Token.Register(server.Stop);
          var serving = server.RunAsync();
          var port = await server.Listening;
          WriteOnTheDoor(path, port);
          opened.TrySetResult(port);
          await serving;
        }
        catch (Exception e) {
          if (!opened.TrySetException(e)) GD.PushError($"The matches of this computer have stopped: {e}");
        }
      });
      return _port;
    }
  }

  private static string DoorOf(string path) => path + ".port";

  /// <summary>Whoever holds it is the only one who touches the database. Null if somebody else has it.</summary>
  internal static IDisposable? TakeKey(string path) {
    try { return new FileStream(path + ".key", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
    catch (IOException) { return null; }
  }

  /// <summary>Says where the server is to the other copies of the game.</summary>
  internal static void WriteOnTheDoor(string path, int port) {
    // Whoever is reading must never find half a number.
    File.WriteAllText(DoorOf(path) + "~", $"{port}");
    File.Move(DoorOf(path) + "~", DoorOf(path), overwrite: true);
  }

  /// <summary>Where the server of the other copy is. It may still be opening.</summary>
  private static async Task<int> AskAtTheDoorAsync(string path, CancellationToken life) {
    for (var i = 0; i < 100; i++) {
      try { if (int.TryParse(await File.ReadAllTextAsync(DoorOf(path), life), out var port)) return port; }
      catch (IOException) { }
      await Task.Delay(100, life);
    }
    throw new IOException("Another copy of the game has the matches of this computer, and doesn't answer");
  }

  /// <summary>Everything is saved after every move: there is nothing to wait for.</summary>
  public static void Close() {
    lock (_lock) {
      _life.Cancel();
      _port = null;
    }
  }
}
