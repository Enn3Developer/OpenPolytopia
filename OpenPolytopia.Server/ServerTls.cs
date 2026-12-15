namespace OpenPolytopia.Server;

using System.Net;
using System.Security.Cryptography.X509Certificates;

/// <summary>Loads and validates the TLS configuration of the server.</summary>
public static class ServerTls {
  public const string CERTIFICATE_PATH_ENV = "OPENPOLYTOPIA_TLS_CERTIFICATE";
  public const string CERTIFICATE_PASSWORD_ENV = "OPENPOLYTOPIA_TLS_PASSWORD";

  public static X509Certificate2? LoadCertificate() {
    var path = Environment.GetEnvironmentVariable(CERTIFICATE_PATH_ENV);
    if (string.IsNullOrWhiteSpace(path)) return null;
    if (!File.Exists(path))
      throw new FileNotFoundException($"{CERTIFICATE_PATH_ENV} points to a file that doesn't exist", path);
    X509Certificate2 certificate;
    try { certificate = X509CertificateLoader.LoadPkcs12FromFile(path, Environment.GetEnvironmentVariable(CERTIFICATE_PASSWORD_ENV)); }
    catch (Exception e) { throw new InvalidOperationException($"Failed to load the TLS certificate from '{path}': {e.Message}", e); }
    if (!certificate.HasPrivateKey) {
      certificate.Dispose();
      throw new InvalidOperationException($"The TLS certificate at '{path}' has no private key");
    }
    return certificate;
  }

  public static void Validate(string? bindAddress, X509Certificate2? certificate) {
    if (certificate != null || IsLoopback(bindAddress)) return;
    throw new InvalidOperationException(
      $"Refusing to listen on '{bindAddress ?? "*"}' without TLS: accounts send passwords and tokens over " +
      $"this connection. Set {CERTIFICATE_PATH_ENV} to a .pfx file (and {CERTIFICATE_PASSWORD_ENV} to its " +
      "password) or bind to 127.0.0.1 for local development.");
  }

  public static X509Certificate2? LoadAndValidate(string? bindAddress) {
    var certificate = LoadCertificate();
    try {
      Validate(bindAddress, certificate);
      return certificate;
    }
    catch {
      certificate?.Dispose();
      throw;
    }
  }

  private static bool IsLoopback(string? bindAddress) =>
    !string.IsNullOrWhiteSpace(bindAddress) && IPAddress.TryParse(bindAddress, out var ip) && IPAddress.IsLoopback(ip);
}
