namespace OpenPolytopia;

using System;

/// <summary>
/// Where a server is, the way players write it: a name, then a colon and a port if it is not the usual one. Without the
/// port, the domain itself may say which one to use.
/// </summary>
/// <param name="Host">Name or number, in lower case.</param>
/// <param name="Port">Only when the player wrote it.</param>
public readonly record struct ServerAddress(string Host, int? Port = null) {
  /// <summary>The server that the game comes with.</summary>
  public static ServerAddress Official { get; } = new("enn3.ovh");

  /// <summary>Nowhere else: who plays on this computer has the server inside the game, see <see cref="HomeServer"/>.</summary>
  public static ServerAddress Here { get; } = new("this computer");
  public bool IsHere => this == Here;

  /// <summary>Understands what a player wrote, or copied from somewhere.</summary>
  public static bool TryParse(string? text, out ServerAddress address) {
    address = Here;
    if (string.Equals(text?.Trim(), Here.Host, StringComparison.OrdinalIgnoreCase)) return true;
    address = default;
    var host = (text ?? "").Trim();
    if (host.IndexOf("://", StringComparison.Ordinal) is >= 0 and var scheme) host = host[(scheme + 3)..];
    host = host.TrimEnd('/');

    // The longest numbers are full of colons: with a port after them, they go in square brackets.
    int? port = null;
    var colon = host.LastIndexOf(':');
    if (host.StartsWith('[') ? colon > host.IndexOf(']') : colon >= 0 && colon == host.IndexOf(':')) {
      if (!int.TryParse(host[(colon + 1)..], out var number) || number is <= 0 or > ushort.MaxValue) return false;
      (port, host) = (number, host[..colon].TrimEnd());
    }
    if (host.StartsWith('[') && host.EndsWith(']')) host = host[1..^1];
    host = host.TrimEnd('.').ToLowerInvariant();
    if (Uri.CheckHostName(host) == UriHostNameType.Unknown) return false;
    address = new ServerAddress(host, port);
    return true;
  }

  public override string ToString() => Port is not { } port ? Host : Host.Contains(':') ? $"[{Host}]:{port}" : $"{Host}:{port}";
}
