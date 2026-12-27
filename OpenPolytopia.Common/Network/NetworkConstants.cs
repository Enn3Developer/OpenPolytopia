namespace OpenPolytopia.Common.Network;

public static class NetworkConstants {
  public const string VERSION = "0.6.0";
  public const int DEFAULT_PORT = 6969;
  /// <summary>What a server may send: replays are long.</summary>
  public const uint MAX_PACKET_SIZE = 1024 * 1024;
  /// <summary>What a client may send. Nothing that anybody can ask for takes more than a thousandth of this.</summary>
  public const uint MAX_REQUEST_SIZE = 64 * 1024;
}
