namespace OpenPolytopia.Common.Network;

using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

/// <summary>
/// What is waiting to be sent to somebody, frame by frame. There is only so much room for each of them: whoever doesn't read what everybody
/// else keeps telling them has to go some day. What they have asked for themselves they get, but one thing after the other, see
/// <see cref="CalmAsync"/>.
/// </summary>
public sealed class Backlog {
  /// <summary>Much more than anybody ever misses during a hiccup, and still little enough for a thousand people.</summary>
  private const int MOST_FRAMES = 256, MOST_BYTES = 4 * 1024 * 1024;
  /// <summary>With no more than this in front of it, the next answer can come.</summary>
  private const int CALM = 256 * 1024;

  private readonly Channel<byte[]> _frames = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(MOST_FRAMES) { SingleReader = true });
  private readonly Lock _lock = new();
  private TaskCompletionSource? _calm;
  private int _bytes;
  private bool _isClosed;

  /// <summary>Puts a frame at the end. Returns whether there was still room for it.</summary>
  public bool TryAdd(byte[] frame) {
    lock (_lock) {
      if (_isClosed || _bytes + frame.Length > MOST_BYTES || !_frames.Writer.TryWrite(frame)) return false;
      _bytes += frame.Length;
      return true;
    }
  }

  /// <summary>Waits until there is something to send. Returns false when nothing will come any more.</summary>
  public ValueTask<bool> WaitAsync(CancellationToken ct = default) => _frames.Reader.WaitToReadAsync(ct);

  /// <summary>Takes the first frame out, if it isn't longer than this.</summary>
  public bool TryTake(int longest, [NotNullWhen(true)] out byte[]? frame) {
    frame = null;
    if (!_frames.Reader.TryPeek(out var next) || next.Length > longest || !_frames.Reader.TryRead(out frame)) return false;
    lock (_lock) {
      _bytes -= frame.Length;
      if (_bytes <= CALM) CalmDown();
    }
    return true;
  }

  /// <summary>
  /// Waits until most of what is in here has left. Whoever wants something else has to read first what they have asked for before:
  /// otherwise a few of them could fill all the memory there is.
  /// </summary>
  public Task CalmAsync() {
    lock (_lock) {
      if (_isClosed || _bytes <= CALM) return Task.CompletedTask;
      _calm ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      return _calm.Task;
    }
  }

  /// <summary>Nothing more comes in. What is there still goes out.</summary>
  public void Close() {
    lock (_lock) {
      _isClosed = true;
      _frames.Writer.TryComplete();
      CalmDown();
    }
  }

  private void CalmDown() {
    _calm?.TrySetResult();
    _calm = null;
  }
}
