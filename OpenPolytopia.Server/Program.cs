namespace OpenPolytopia.Server;

using System.Runtime.InteropServices;
using OpenPolytopia.Common.Network;

internal static class Program {
  private const string PORT_ENV = "OPENPOLYTOPIA_PORT";
  private const string BIND_ADDRESS_ENV = "OPENPOLYTOPIA_BIND_ADDRESS";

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

    using var gameServer = new GameServer(port, bindAddress);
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
    try {
      await gameServer.RunAsync();
    }
    finally {
      AppDomain.CurrentDomain.ProcessExit -= onProcessExit;
      runDone.Set();
    }
  }
}
