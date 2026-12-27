// cspell:ignore NXDOMAIN Idn
namespace OpenPolytopia.Common.Network;

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>
/// Finds out where the server of a domain really is, if its owner has written that down in an SRV record. Most of them haven't, and
/// nobody should have to wait for that: the first name server that knows is enough, and what it says is remembered.
/// </summary>
public sealed class ServiceLookup {
  public const string PREFIX = "_openpolytopia._tcp.";
  /// <summary>Longer than this nobody looks for it: then the game goes where the name itself leads.</summary>
  public static readonly TimeSpan TIMEOUT = TimeSpan.FromMilliseconds(2500);
  /// <summary>How long the name servers of this computer have before others are asked, too, and then the web.</summary>
  public TimeSpan Patience { get; init; } = TimeSpan.FromMilliseconds(400);
  private const ushort SRV = 33, SOA = 6, INTERNET = 1;
  private const int NO_ERROR = 0, NO_SUCH_NAME = 3;

  private static readonly HttpClient _web = new() { Timeout = Timeout.InfiniteTimeSpan };
  private static readonly IPEndPoint[] _public = [new(IPAddress.Parse("1.1.1.1"), 53), new(IPAddress.Parse("8.8.8.8"), 53)];

  /// <summary>The game goes to the same few servers all the time.</summary>
  public static ServiceLookup Shared { get; } = new();

  private readonly ConcurrentDictionary<string, Place?> _known = new(StringComparer.OrdinalIgnoreCase);
  private readonly Func<IEnumerable<IPEndPoint>> _near;
  private readonly IReadOnlyList<IPEndPoint> _far;
  private readonly Func<string, CancellationToken, Task<string>>? _askTheWeb;

  public readonly record struct Place(string Host, int Port);
  private readonly record struct Service(ushort Priority, ushort Weight, int Port, string Target);

  /// <param name="near">The name servers of this computer.</param>
  /// <param name="far">Whom to ask when those don't answer, or don't make sense.</param>
  /// <param name="askTheWeb">Asks for a name over the web, for lines where nobody else can be reached.</param>
  public ServiceLookup(Func<IEnumerable<IPEndPoint>>? near = null, IReadOnlyList<IPEndPoint>? far = null, Func<string, CancellationToken, Task<string>>? askTheWeb = null) =>
    (_near, _far, _askTheWeb) = (near ?? NameServers, far ?? _public, askTheWeb ?? (near == null ? AskCloudflareAsync : null));

  /// <summary>Where the server of a domain is, or null if it's where the domain is.</summary>
  public async Task<Place?> FindAsync(string host, CancellationToken ct = default) {
    var domain = host.Trim().TrimEnd('.');
    if (_known.TryGetValue(domain, out var known)) return known;
    using var life = CancellationTokenSource.CreateLinkedTokenSource(ct);
    life.CancelAfter(TIMEOUT);
    try {
      if (await AskAroundAsync(PREFIX + domain, life.Token) is not { } answer) return null;
      return _known[domain] = Best(answer);
    }
    catch (Exception e) when (e is OperationCanceledException or SocketException or HttpRequestException or JsonException) { return null; }
    // Whoever is still thinking about it doesn't have to any more.
    finally { await life.CancelAsync(); }
  }

  /// <summary>Whatever was known about a domain may be out of date: nobody was there.</summary>
  public void Forget(string host) => _known.TryRemove(host.Trim().TrimEnd('.'), out _);

  /// <summary>Returns what the first one says who knows; null if nobody does.</summary>
  private async Task<List<Service>?> AskAroundAsync(string name, CancellationToken ct) {
    if (Question(name, out var id) is not { } question) return null;
    var near = _near().ToList();
    List<Task<List<Service>?>> asked = [.. near.Select(server => AskAsync(server, question, id, ct))];
    Queue<Func<IEnumerable<Task<List<Service>?>>>> later = new([
      () => _far.Where(server => !near.Contains(server)).Select(server => AskAsync(server, question, id, ct)),
      () => _askTheWeb is { } web ? [ReadWebAsync(web, name, ct)] : [],
    ]);
    while (asked.Count > 0 || later.Count > 0) {
      ct.ThrowIfCancellationRequested();
      var next = asked.Count == 0 ? null : later.Count == 0 ? await Task.WhenAny(asked) : await FirstWithinAsync(asked, ct);
      if (next == null) {
        asked.AddRange(later.Dequeue()());
        continue;
      }
      asked.Remove(next);
      if (await next is { } answer) return answer;
    }
    return null;
  }

  private async Task<Task<List<Service>?>?> FirstWithinAsync(List<Task<List<Service>?>> asked, CancellationToken ct) {
    using var early = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var patience = Task.Delay(Patience, early.Token);
    var first = await Task.WhenAny([.. asked, patience]);
    await early.CancelAsync();
    return first as Task<List<Service>?>;
  }

  /// <summary>The one with the smallest number goes first; among equals the one that can carry more. Null when there is none.</summary>
  private static Place? Best(List<Service> services) => services
    .Select(service => service with { Target = service.Target.Trim().TrimEnd('.') })
    .Where(service => service.Target.Length > 0 && service.Port is > 0 and <= ushort.MaxValue)
    .OrderBy(service => service.Priority).ThenByDescending(service => service.Weight)
    .Select(service => (Place?)new Place(service.Target, service.Port)).FirstOrDefault();

  private static IEnumerable<IPEndPoint> NameServers() {
    var servers = new List<IPEndPoint>();
    try {
      foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces().Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)) {
        foreach (var address in adapter.GetIPProperties().DnsAddresses) {
          var server = new IPEndPoint(address, 53);
          if (address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6 && !servers.Contains(server)) servers.Add(server);
        }
      }
    }
    // Then there are the others.
    catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException) { }
    return servers;
  }

  /// <returns>What a name server knows; null if it doesn't answer, or not to this.</returns>
  private static async Task<List<Service>?> AskAsync(IPEndPoint server, byte[] question, ushort id, CancellationToken ct) {
    try {
      using var udp = new UdpClient(server.AddressFamily);
      // Only this one may answer.
      udp.Connect(server);
      await udp.SendAsync(question, ct);
      while (true) {
        var received = await udp.ReceiveAsync(ct);
        if (IsAnswer(received.Buffer, id)) return Read(received.Buffer);
      }
    }
    catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { return null; }
  }

  private static byte[]? Question(string name, out ushort id) {
    id = BinaryPrimitives.ReadUInt16BigEndian(RandomNumberGenerator.GetBytes(2));
    var labels = new List<byte[]>();
    try {
      foreach (var part in new IdnMapping().GetAscii(name).Split('.', StringSplitOptions.RemoveEmptyEntries)) {
        var label = Encoding.ASCII.GetBytes(part);
        if (label.Length is 0 or > 63) return null;
        labels.Add(label);
      }
    }
    catch (ArgumentException) { return null; }
    var length = labels.Sum(label => label.Length + 1) + 1;
    if (length > 255) return null;

    var packet = new byte[12 + length + 4];
    var span = packet.AsSpan();
    BinaryPrimitives.WriteUInt16BigEndian(span, id);
    BinaryPrimitives.WriteUInt16BigEndian(span[2..], 0x0100); // They may ask others in turn.
    BinaryPrimitives.WriteUInt16BigEndian(span[4..], 1);
    var offset = 12;
    foreach (var label in labels) {
      packet[offset++] = (byte)label.Length;
      label.CopyTo(span[offset..]);
      offset += label.Length;
    }
    offset++;
    BinaryPrimitives.WriteUInt16BigEndian(span[offset..], SRV);
    BinaryPrimitives.WriteUInt16BigEndian(span[(offset + 2)..], INTERNET);
    return packet;
  }

  private static bool IsAnswer(byte[] message, ushort id) =>
    message.Length >= 12 && BinaryPrimitives.ReadUInt16BigEndian(message) == id && (message[2] & 0x80) != 0;

  /// <summary>
  /// What an answer says. "There is none" is an answer as well, but only from somebody who has really looked: some boxes at home say it
  /// about everything that they have never heard of, and don't say who told them.
  /// </summary>
  private static List<Service>? Read(byte[] message) {
    var span = message.AsSpan();
    var code = span[3] & 0x0F;
    if ((span[2] & 0x02) != 0 || code is not (NO_ERROR or NO_SUCH_NAME)) return null;
    ushort Count(int at) => BinaryPrimitives.ReadUInt16BigEndian(message.AsSpan(at));
    var (questions, answers, authorities) = (Count(4), Count(6), Count(8));
    var offset = 12;
    for (var i = 0; i < questions; i++) {
      if (!TryReadName(message, ref offset, message.Length, out _) || (offset += 4) > message.Length) return null;
    }

    List<Service> services = [];
    var isSure = code == NO_SUCH_NAME;
    for (var i = 0; i < answers + authorities; i++) {
      if (!TryReadName(message, ref offset, message.Length, out _) || offset + 10 > message.Length) return null;
      var (type, order, size) = (Count(offset), Count(offset + 2), Count(offset + 8));
      offset += 10;
      var end = offset + size;
      if (end > message.Length) return null;
      if (type == SOA && i >= answers) isSure = true;
      if (type == SRV && order == INTERNET && size >= 7 && i < answers) {
        var target = offset + 6;
        if (TryReadName(message, ref target, end, out var name)) services.Add(new Service(Count(offset), Count(offset + 2), Count(offset + 4), name));
      }
      offset = end;
    }
    return services.Count > 0 || isSure ? services : null;
  }

  private static bool TryReadName(byte[] message, ref int offset, int limit, out string name) {
    name = "";
    var labels = new List<string>();
    var (cursor, jumps, length) = (offset, 0, 0);
    while (cursor < (jumps > 0 ? message.Length : limit)) {
      var size = message[cursor];
      if (size == 0) {
        if (jumps == 0) offset = cursor + 1;
        name = string.Join('.', labels);
        return true;
      }
      if ((size & 0xC0) == 0xC0) {
        // The rest stands somewhere before: always farther back, so that it ends.
        if (cursor + 1 >= (jumps > 0 ? message.Length : limit)) return false;
        var pointer = ((size & 0x3F) << 8) | message[cursor + 1];
        if (pointer >= cursor || jumps >= 16) return false;
        if (jumps++ == 0) offset = cursor + 2;
        cursor = pointer;
        continue;
      }
      if ((size & 0xC0) != 0 || ++cursor + size > (jumps > 0 ? message.Length : limit) || (length += size + 1) > 255) return false;
      labels.Add(Encoding.ASCII.GetString(message, cursor, size));
      cursor += size;
    }
    return false;
  }

  private static async Task<string> AskCloudflareAsync(string name, CancellationToken ct) {
    using var request = new HttpRequestMessage(HttpMethod.Get, $"https://cloudflare-dns.com/dns-query?name={Uri.EscapeDataString(name)}&type=SRV");
    request.Headers.Accept.ParseAdd("application/dns-json");
    using var response = await _web.SendAsync(request, ct);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsStringAsync(ct);
  }

  private static async Task<List<Service>?> ReadWebAsync(Func<string, CancellationToken, Task<string>> web, string name, CancellationToken ct) {
    try {
      using var document = JsonDocument.Parse(await web(name, ct));
      if (!document.RootElement.TryGetProperty("Status", out var status) || status.GetInt32() is not (NO_ERROR or NO_SUCH_NAME)) return null;
      if (!document.RootElement.TryGetProperty("Answer", out var answers) || answers.ValueKind != JsonValueKind.Array) return [];
      List<Service> services = [];
      foreach (var entry in answers.EnumerateArray()) {
        if (!entry.TryGetProperty("type", out var type) || type.GetInt32() != SRV || !entry.TryGetProperty("data", out var data)) continue;
        var parts = (data.GetString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4 && ushort.TryParse(parts[0], CultureInfo.InvariantCulture, out var priority) && ushort.TryParse(parts[1], CultureInfo.InvariantCulture, out var weight) &&
            int.TryParse(parts[2], CultureInfo.InvariantCulture, out var port))
          services.Add(new Service(priority, weight, port, parts[3]));
      }
      return services;
    }
    catch (Exception e) when (e is OperationCanceledException or HttpRequestException or JsonException or InvalidOperationException or FormatException) { return null; }
  }
}
