namespace OpenPolytopia.Updates;

using System.Buffers;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;

/// <summary>
/// Brings things from the server of the releases. Connections break, and that is nothing special: it goes on from where it was,
/// as long as something keeps arriving from time to time.
/// </summary>
public sealed class Courier : IDisposable {
  /// <summary>Pieces that are this close come in the same trip: what is between them costs less than asking again.</summary>
  private const int NEIGHBORS = 48 * 1024;
  /// <summary>Longer trips would only make it worse when one is interrupted.</summary>
  private const int LONGEST_TRIP = 4 * 1024 * 1024;
  private const int TOGETHER = 3, MOST_REDIRECTS = 6;

  private static readonly TimeSpan[] _patience = [.. Enumerable.Range(0, 6).Select(i => TimeSpan.FromSeconds(1 << i))];

  private readonly Feed _feed;
  private readonly HttpClient _http;
  /// <summary>Where GitHub has sent us for the file that comes in parts. The address is only good for a while.</summary>
  private readonly ConcurrentDictionary<Uri, Uri> _forwarded = new();

  /// <summary>How long to wait after each failure in a row, before giving up. Tests are in a hurry.</summary>
  public IReadOnlyList<TimeSpan> Patience { get; init; } = _patience;
  /// <summary>A server that says nothing for this long won't say anything any more.</summary>
  public TimeSpan Silence { get; init; } = TimeSpan.FromSeconds(30);

  /// <param name="feed">Whom to ask.</param>
  /// <param name="version">The version of the game: it's all that the server gets to know.</param>
  public Courier(Feed feed, string version) {
    _feed = feed;
    // Every redirect is looked at before it's followed.
    _http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(15), MaxConnectionsPerServer = TOGETHER }) { Timeout = Timeout.InfiniteTimeSpan };
    _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("OpenPolytopia", version));
  }

  public void Dispose() => _http.Dispose();

  /// <summary>Brings a small file, all of it.</summary>
  /// <param name="address">Where it is.</param>
  /// <param name="longest">With one byte more than this, something is wrong.</param>
  /// <param name="stop">Nobody wants it any more.</param>
  public Task<byte[]> FetchAsync(Uri address, int longest, CancellationToken stop) => InsistAsync(async _ => {
    // The last release is another one from time to time: nobody has to remember where it was.
    _forwarded.TryRemove(address, out Uri? _);
    using var response = await AskAsync(address, null, stop);
    if (response.StatusCode != HttpStatusCode.OK) throw Refused(address, response);
    await using var body = await response.Content.ReadAsStreamAsync(stop);
    using var file = new MemoryStream();
    var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
    try {
      while (await ReadAsync(body, buffer, stop) is > 0 and var read) {
        file.Write(buffer, 0, read);
        if (file.Length > longest) throw new UpdateException(Trouble.Forged, $"{address} is longer than {longest} bytes");
      }
    }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
    if (response.Content.Headers.ContentLength is { } length && length != file.Length) throw new IOException($"{address} ended after {file.Length} bytes of {length}");
    return file.ToArray();
  }, stop);

  /// <summary>A part of a file that somebody wants.</summary>
  /// <param name="Offset">Where it begins.</param>
  /// <param name="Length">How long it is.</param>
  /// <param name="Id">What the one who wants it calls it.</param>
  public readonly record struct Part(long Offset, int Length, int Id) {
    public long End => Offset + Length;
  }

  /// <summary>Whoever takes the parts that arrive. They come in any order, from more than one thread. Whoever doesn't like one says no, and it's brought again.</summary>
  public delegate bool Receiver(int id, ReadOnlySpan<byte> data);

  /// <summary>The server doesn't know how to send a part of a file, or somebody on the way doesn't let it.</summary>
  private sealed class OnlyWholeException : Exception;

  /// <summary>Brings parts of a file, neighbors together and a few at the same time.</summary>
  /// <param name="address">Where the file is.</param>
  /// <param name="parts">What is needed, in the order in which it is in the file.</param>
  /// <param name="receive">Who takes it.</param>
  /// <param name="stop">Nobody wants it any more. What has arrived until then has been received.</param>
  public async Task FetchAsync(Uri address, IReadOnlyList<Part> parts, Receiver receive, CancellationToken stop) {
    var arrived = new ConcurrentDictionary<int, bool>();
    bool Take(int id, ReadOnlySpan<byte> data) => receive(id, data) && (arrived[id] = true);
    try { await ShareAsync(address, new ConcurrentQueue<List<Part>>(Trips(parts)), Take, stop); }
    catch (OnlyWholeException) {
      // Everything passes by once, and we take what we want on the way.
      if (parts.Where(part => !arrived.ContainsKey(part.Id)).ToList() is { Count: > 0 } rest) await TravelAsync(address, rest, receive, isWholeFine: true, stop);
    }
  }

  private async Task ShareAsync(Uri address, ConcurrentQueue<List<Part>> trips, Receiver receive, CancellationToken stop) {
    using var ending = CancellationTokenSource.CreateLinkedTokenSource(stop);
    var workers = Enumerable.Range(0, TOGETHER).Select(_ => Task.Run(async () => {
      try { while (trips.TryDequeue(out var trip)) await TravelAsync(address, trip, receive, isWholeFine: false, ending.Token); }
      catch {
        // The others don't have to find out by themselves that there is no point.
        await ending.CancelAsync();
        throw;
      }
    }, CancellationToken.None)).ToArray();
    try { await Task.WhenAll(workers); }
    catch (Exception) {
      stop.ThrowIfCancellationRequested();
      // The one that has given up knows why; the rest only stopped because of it, each in its own way.
      var problems = workers.Select(worker => worker.Exception?.InnerException).OfType<Exception>().ToList();
      throw problems.Find(problem => problem is UpdateException or OnlyWholeException) ?? problems[0];
    }
  }

  private static IEnumerable<List<Part>> Trips(IReadOnlyList<Part> parts) {
    List<Part> trip = [];
    foreach (var part in parts) {
      if (trip.Count > 0 && (part.Offset - trip[^1].End > NEIGHBORS || part.End - trip[0].Offset > LONGEST_TRIP)) {
        yield return trip;
        trip = [];
      }
      trip.Add(part);
    }
    if (trip.Count > 0) yield return trip;
  }

  /// <summary>One trip, as many times as it takes. What has already been received isn't asked for again.</summary>
  private Task<bool> TravelAsync(Uri address, List<Part> parts, Receiver receive, bool isWholeFine, CancellationToken stop) {
    var done = 0;
    return InsistAsync(async progress => {
      using var response = await AskAsync(address, new RangeHeaderValue(parts[done].Offset, parts[^1].End - 1), stop);
      var at = response.StatusCode switch {
        HttpStatusCode.PartialContent when response.Content.Headers.ContentRange?.From == parts[done].Offset => parts[done].Offset,
        HttpStatusCode.OK when isWholeFine || parts[done].Offset == 0 => 0L,
        HttpStatusCode.OK => throw new OnlyWholeException(),
        HttpStatusCode.PartialContent => throw new IOException($"{address} has sent another part than the one it was asked for"),
        _ => throw Refused(address, response),
      };
      await using var body = await response.Content.ReadAsStreamAsync(stop);
      var buffer = ArrayPool<byte>.Shared.Rent(Cutter.MOST);
      try {
        while (done < parts.Count) {
          var part = parts[done];
          while (at < part.Offset) at += await ReadAsync(body, buffer.AsMemory(0, (int)Math.Min(buffer.Length, part.Offset - at)), stop) is > 0 and var skipped ? skipped : throw Cut(address);
          for (var filled = 0; filled < part.Length;) filled += await ReadAsync(body, buffer.AsMemory(filled, part.Length - filled), stop) is > 0 and var read ? read : throw Cut(address);
          at = part.End;
          if (!receive(part.Id, buffer.AsSpan(0, part.Length))) throw new UpdateException(Trouble.Forged, $"{address} has something else at {part.Offset} than what was promised");
          done++;
          progress();
        }
      }
      finally { ArrayPool<byte>.Shared.Return(buffer); }
      return true;
    }, stop);
  }

  private static IOException Cut(Uri address) => new($"The connection with {address.Host} was cut");

  /// <summary>Tries again until it works, or until it has failed too many times without getting anywhere.</summary>
  private async Task<T> InsistAsync<T>(Func<Action, Task<T>> work, CancellationToken stop) {
    UpdateException? verdict = null;
    for (var failures = 0; ; failures++) {
      try { return await work(() => (failures, verdict) = (0, null)); }
      // On Windows somebody who hangs up in the middle of a word can also look like a thing that isn't there any more.
      catch (Exception e) when (!stop.IsCancellationRequested && e is HttpRequestException or IOException or ObjectDisposedException or OperationCanceledException or UpdateException { Trouble: Trouble.Forged }) {
        // Whatever was wrong, the next address may be better.
        _forwarded.Clear();
        // Whoever has seen that something is wrong with it still knows, even if the last try ends with a broken connection.
        verdict ??= e as UpdateException;
        if (failures >= Patience.Count) throw verdict ?? new UpdateException(Trouble.Offline, e.Message, e);
        await Task.Delay(Patience[failures], stop);
      }
    }
  }

  /// <summary>Asks for a file or for a part of it, and goes where it's sent as long as that is allowed.</summary>
  private async Task<HttpResponseMessage> AskAsync(Uri address, RangeHeaderValue? range, CancellationToken stop) {
    var target = _forwarded.GetValueOrDefault(address, address);
    for (var i = 0; i < MOST_REDIRECTS; i++) {
      if (!_feed.Allows(target)) throw new UpdateException(Trouble.Forged, $"{address.Host} sends to {target.Host}, and nobody has to go there");
      using var request = new HttpRequestMessage(HttpMethod.Get, target);
      request.Headers.Range = range;
      using var silence = CancellationTokenSource.CreateLinkedTokenSource(stop);
      silence.CancelAfter(Silence);
      var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token);
      if (response is not { StatusCode: HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect, Headers.Location: { } location }) {
        if (response.IsSuccessStatusCode) _forwarded[address] = target;
        return response;
      }
      response.Dispose();
      target = new Uri(target, location);
    }
    throw new UpdateException(Trouble.Missing, $"{address} only sends from one place to another");
  }

  /// <summary>What isn't there won't be there in a moment either. Everything else may only be a bad day.</summary>
  private static Exception Refused(Uri address, HttpResponseMessage response) => response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.RequestedRangeNotSatisfiable
    ? new UpdateException(Trouble.Missing, $"{address} isn't there ({(int)response.StatusCode})")
    : new HttpRequestException($"{address} answers {(int)response.StatusCode}");

  private async ValueTask<int> ReadAsync(Stream body, Memory<byte> buffer, CancellationToken stop) {
    using var silence = CancellationTokenSource.CreateLinkedTokenSource(stop);
    silence.CancelAfter(Silence);
    return await body.ReadAsync(buffer, silence.Token);
  }
}
