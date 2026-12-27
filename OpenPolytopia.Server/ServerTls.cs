namespace OpenPolytopia.Server;

using System.Net;
using System.Security.Cryptography.X509Certificates;

/// <summary>Who the server is.</summary>
/// <param name="Certificate">Its own certificate, with the key.</param>
/// <param name="Chain">Those between it and an authority that everybody knows.</param>
public sealed record ServerIdentity(X509Certificate2 Certificate, X509Certificate2Collection Chain) : IDisposable {
  public void Dispose() {
    Certificate.Dispose();
    foreach (var other in Chain) other.Dispose();
  }
}

/// <summary>Loads and validates the TLS configuration of the server.</summary>
public static class ServerTls {
  public const string CERTIFICATE_PATH_ENV = "OPENPOLYTOPIA_TLS_CERTIFICATE";
  public const string CERTIFICATE_PASSWORD_ENV = "OPENPOLYTOPIA_TLS_PASSWORD";

  public static ServerIdentity? LoadIdentity() {
    var path = Environment.GetEnvironmentVariable(CERTIFICATE_PATH_ENV);
    if (string.IsNullOrWhiteSpace(path)) return null;
    if (!File.Exists(path))
      throw new FileNotFoundException($"{CERTIFICATE_PATH_ENV} points to a file that doesn't exist", path);
    X509Certificate2Collection all;
    try { all = X509CertificateLoader.LoadPkcs12CollectionFromFile(path, Environment.GetEnvironmentVariable(CERTIFICATE_PASSWORD_ENV)); }
    catch (Exception e) { throw new InvalidOperationException($"Failed to load the TLS certificate from '{path}': {e.Message}", e); }
    if (all.FirstOrDefault(one => one.HasPrivateKey) is not { } certificate) {
      foreach (var other in all) other.Dispose();
      throw new InvalidOperationException($"The TLS certificate at '{path}' has no private key");
    }
    all.Remove(certificate);
    return new ServerIdentity(certificate, all);
  }

  public static void Validate(string? bindAddress, ServerIdentity? identity) {
    if (identity != null || IsLoopback(bindAddress)) return;
    throw new InvalidOperationException(
      $"Refusing to listen on '{bindAddress ?? "*"}' without TLS: accounts send passwords and tokens over " +
      $"this connection. Set {CERTIFICATE_PATH_ENV} to a .pfx file (and {CERTIFICATE_PASSWORD_ENV} to its " +
      "password) or bind to 127.0.0.1 for local development.");
  }

  public static ServerIdentity? LoadAndValidate(string? bindAddress) {
    var identity = LoadIdentity();
    Validate(bindAddress, identity);
    return identity;
  }

  private static bool IsLoopback(string? bindAddress) =>
    !string.IsNullOrWhiteSpace(bindAddress) && IPAddress.TryParse(bindAddress, out var ip) && IPAddress.IsLoopback(ip);
}
