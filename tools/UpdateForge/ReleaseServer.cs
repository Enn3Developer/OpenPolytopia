namespace UpdateForge;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>What the server does when somebody asks for something. The usual thing is to be nice.</summary>
/// <param name="Status">Answers only this, for example 404 or 503.</param>
/// <param name="Location">Sends somewhere else.</param>
/// <param name="CutAfter">Closes the connection after so many bytes.</param>
/// <param name="Lies">Sends something else, as long as what was asked for.</param>
/// <param name="IgnoresRange">Sends the whole file, whatever part was asked for.</param>
/// <param name="Waits">Says nothing for this long.</param>
public sealed record Mood(int Status = 0, string? Location = null, int? CutAfter = null, bool Lies = false, bool IgnoresRange = false, TimeSpan Waits = default);

/// <summary>
/// Plays the part of GitHub on this computer, redirects included. The releases are folders with a version for a name.
/// </summary>
public sealed class ReleaseServer : IDisposable {
  private readonly TcpListener _door = new(IPAddress.Loopback, 0);
  private readonly CancellationTokenSource _end = new();
  private readonly string _folder;
  private long _sent;

  public ReleaseServer(string folder) {
    _folder = folder;
    _door.Start();
    _ = OpenAsync();
  }

  /// <summary>What is instead of <c>https://github.com/…/releases</c>.</summary>
  public string Address => $"http://127.0.0.1:{((IPEndPoint)_door.LocalEndpoint).Port}/releases";
  /// <summary>The version that is the last one.</summary>
  public string Latest { get; set; } = "";
  /// <summary>Asked before every answer, with the path and the first byte that somebody wants.</summary>
  public Func<string, long, Mood?> Feels { get; set; } = (_, _) => null;
  /// <summary>Everything that was asked for, in the order in which it was.</summary>
  public ConcurrentQueue<string> Asked { get; } = new();
  /// <summary>How many bytes of files have gone out.</summary>
  public long Sent => Interlocked.Read(ref _sent);

  public void Dispose() {
    _end.Cancel();
    _door.Stop();
  }

  private async Task OpenAsync() {
    while (!_end.IsCancellationRequested) {
      TcpClient guest;
      try { guest = await _door.AcceptTcpClientAsync(_end.Token); }
      catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { return; }
      _ = Task.Run(async () => {
        using (guest) try { while (await AnswerAsync(guest.GetStream())) { } }
          catch (Exception e) when (e is IOException or OperationCanceledException or SocketException) { }
      });
    }
  }

  /// <summary>Returns whether the connection stays open for something else.</summary>
  private async Task<bool> AnswerAsync(NetworkStream wire) {
    var lines = await ReadHeadAsync(wire);
    if (lines.Count == 0) return false;
    var path = Uri.UnescapeDataString(lines[0].Split(' ')[1]);
    var range = lines.Find(line => line.StartsWith("Range: bytes=", StringComparison.OrdinalIgnoreCase))?["Range: bytes=".Length..].Split('-');
    var from = range == null ? 0L : long.Parse(range[0], CultureInfo.InvariantCulture);
    Asked.Enqueue(range == null ? path : $"{path} {range[0]}-{range[1]}");
    var mood = Feels(path, from) ?? new Mood();
    if (mood.Waits > TimeSpan.Zero) await Task.Delay(mood.Waits, _end.Token);
    if (mood.Status > 0) return await SayAsync(wire, mood.Status, 0);
    if ((mood.Location ?? RedirectOf(path)) is { } location) return await SayAsync(wire, 302, 0, $"Location: {location}\r\n");
    var file = Path.Combine(_folder, path["/assets/".Length..].Replace('/', Path.DirectorySeparatorChar));
    if (!File.Exists(file)) return await SayAsync(wire, 404, 0);

    await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    var isPart = range != null && !mood.IgnoresRange;
    var to = isPart && range![1].Length > 0 ? Math.Min(long.Parse(range[1], CultureInfo.InvariantCulture), stream.Length - 1) : stream.Length - 1;
    if (!isPart) from = 0;
    if (isPart && from >= stream.Length) return await SayAsync(wire, 416, 0);
    stream.Position = from;
    await SayAsync(wire, isPart ? 206 : 200, to - from + 1, isPart ? $"Content-Range: bytes {from}-{to}/{stream.Length}\r\n" : "");
    var buffer = new byte[16 * 1024];
    for (var (left, sent) = (to - from + 1, 0L); left > 0;) {
      var length = (int)Math.Min(buffer.Length, left);
      if (mood.CutAfter is { } cut) length = (int)Math.Min(length, cut - sent);
      if (length <= 0) return false;
      length = await stream.ReadAsync(buffer.AsMemory(0, length), _end.Token);
      if (mood.Lies) for (var i = 0; i < length; i += 100) buffer[i] ^= 0x55;
      await wire.WriteAsync(buffer.AsMemory(0, length), _end.Token);
      Interlocked.Add(ref _sent, length);
      (left, sent) = (left - length, sent + length);
    }
    return true;
  }

  /// <summary>GitHub sends from the last release to one in particular, and from there to the server that has the files.</summary>
  private string? RedirectOf(string path) =>
    path.StartsWith("/releases/latest/download/", StringComparison.Ordinal) ? $"/releases/download/v{Latest}/{path["/releases/latest/download/".Length..]}" :
    path.StartsWith("/releases/download/v", StringComparison.Ordinal) ? $"/assets/{path["/releases/download/v".Length..]}" :
    path.StartsWith("/assets/", StringComparison.Ordinal) ? null : "/nowhere";

  private static async Task<bool> SayAsync(NetworkStream wire, int status, long length, string more = "") {
    await wire.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} {(HttpStatusCode)status}\r\nContent-Length: {length}\r\n{more}\r\n"));
    return true;
  }

  private async Task<List<string>> ReadHeadAsync(NetworkStream wire) {
    var (head, one) = (new StringBuilder(), new byte[1]);
    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) {
      if (await wire.ReadAsync(one, _end.Token) == 0) return [];
      head.Append((char)one[0]);
    }
    return [.. head.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries)];
  }
}
