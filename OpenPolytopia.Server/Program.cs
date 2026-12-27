namespace OpenPolytopia.Server;

using System.Runtime.InteropServices;
using OpenPolytopia.Common.Network;

internal static class Program {
  private const string PORT_ENV = "OPENPOLYTOPIA_PORT";
  private const string BIND_ADDRESS_ENV = "OPENPOLYTOPIA_BIND_ADDRESS";
  /// <summary>How many people can play at the same time, for a computer that can take more of them than usual, or fewer.</summary>
  private const string MOST_PEOPLE_ENV = "OPENPOLYTOPIA_MAX_PLAYERS";

  private static async Task Main(string[] args) {
    var portValue = args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable(PORT_ENV);
    var port = NetworkConstants.DEFAULT_PORT;
    if (!string.IsNullOrWhiteSpace(portValue) &&
        (!int.TryParse(portValue, out port) || port is <= 0 or > ushort.MaxValue)) {
      Console.Error.WriteLine($"Invalid port: {portValue}");
      Environment.Exit(1);
    }

    var bindAddress = args.Length > 1 ? args[1] : Environment.GetEnvironmentVariable(BIND_ADDRESS_ENV);
    if (string.IsNullOrWhiteSpace(bindAddress)) bindAddress = null;

    var most = Environment.GetEnvironmentVariable(MOST_PEOPLE_ENV);
    var mostPeople = GameServer.MOST_PEOPLE;
    if (!string.IsNullOrWhiteSpace(most) && (!int.TryParse(most, out mostPeople) || mostPeople <= 0)) {
      Console.Error.WriteLine($"Invalid number of players: {most}");
      Environment.Exit(1);
    }

    using var gameServer = new GameServer(port, bindAddress) { MostPeople = mostPeople };
    using var runDone = new ManualResetEventSlim(false);
    var shutdownRequested = 0;

    void RequestShutdown(string signal) {
      if (Interlocked.Exchange(ref shutdownRequested, 1) == 0)
        Console.WriteLine($"Received {signal}; shutting down gracefully...");
      gameServer.Stop();
    }

    Console.CancelKeyPress += (_, e) => {
      e.Cancel = true;
      RequestShutdown("SIGINT");
    };

    using var sigTerm = !OperatingSystem.IsWindows()
      ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => {
        context.Cancel = true;
        RequestShutdown("SIGTERM");
      })
      : null;

    EventHandler onProcessExit = (_, _) => {
      RequestShutdown("ProcessExit");
      runDone.Wait(TimeSpan.FromSeconds(5));
    };
    AppDomain.CurrentDomain.ProcessExit += onProcessExit;
    try { await gameServer.RunAsync(); }
    catch (Exception e) {
      // Whoever looks after the server starts it again, but only if it says that it didn't want to stop.
      Console.Error.WriteLine($"The server has stopped: {e}");
      Environment.ExitCode = 1;
    }
    finally {
      AppDomain.CurrentDomain.ProcessExit -= onProcessExit;
      runDone.Set();
    }
  }
}
