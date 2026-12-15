namespace OpenPolytopia.Server;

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
    Console.CancelKeyPress += (_, e) => {
      e.Cancel = true;
      gameServer.Stop();
    };
    await gameServer.RunAsync();
  }
}
