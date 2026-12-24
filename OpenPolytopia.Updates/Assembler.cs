namespace OpenPolytopia.Updates;

using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

/// <summary>
/// Puts a package together in a folder, piece by piece: from what is already there, from the files of the version that is
/// installed, and from what arrives. Nothing has to be remembered about a job that was interrupted: whatever is in its place
/// and is what it should be, is done.
/// </summary>
public sealed class Assembler : IDisposable {
  /// <summary>A place in a file where a piece has to go. The same piece can be needed in many places.</summary>
  private struct Slot {
    public int File, Piece;
    public long Offset;
    public bool IsDone;
  }

  private readonly PackageIndex _index;
  private readonly string _folder;
  private readonly Slot[] _slots;
  /// <summary>Which slots every file has: they are one after the other.</summary>
  private readonly Range[] _ofFile;
  private readonly List<int>[] _ofPiece;
  private readonly Dictionary<string, int> _pieces;
  private readonly SafeFileHandle?[] _open;
  private readonly Lock _opening = new();

  /// <summary>Called after every piece of work, to give way to whoever is playing.</summary>
  public Action Breathe { get; init; } = () => { };

  /// <param name="index">What the package is made of.</param>
  /// <param name="folder">Where it's put together.</param>
  public Assembler(PackageIndex index, string folder) {
    ArgumentNullException.ThrowIfNull(index);
    (_index, _folder, _open, _ofFile) = (index, folder, new SafeFileHandle?[index.Files.Count], new Range[index.Files.Count]);
    _ofPiece = [.. index.Pieces.Select(_ => new List<int>(1))];
    _pieces = new Dictionary<string, int>(index.Pieces.Count);
    for (var i = 0; i < index.Pieces.Count; i++) _pieces[index.Pieces[i].Sha256] = i;
    _slots = new Slot[index.Files.Sum(file => file.Pieces.Count)];
    var next = 0;
    for (var file = 0; file < index.Files.Count; file++) {
      var (first, offset) = (next, 0L);
      foreach (var piece in index.Files[file].Pieces) {
        _ofPiece[piece].Add(next);
        _slots[next++] = new Slot { File = file, Piece = piece, Offset = offset };
        offset += index.Pieces[piece].Size;
      }
      _ofFile[file] = first..next;
    }
  }

  public void Dispose() {
    for (var i = 0; i < _open.Length; i++) {
      _open[i]?.Dispose();
      _open[i] = null;
    }
  }

  private string PathOf(int file) => Path.Combine(_folder, _index.Files[file].Path.Replace('/', Path.DirectorySeparatorChar));
  private bool IsDone(int file) {
    foreach (ref readonly var slot in _slots.AsSpan(_ofFile[file])) if (!slot.IsDone) return false;
    return true;
  }
  private bool IsMissing(int piece) => _ofPiece[piece].Exists(slot => !_slots[slot].IsDone);

  /// <summary>What still has to come from somewhere else, in the order in which it is in the file of the pieces.</summary>
  public IReadOnlyList<Courier.Part> Missing() {
    var offsets = _index.Offsets();
    return [.. Enumerable.Range(0, _ofPiece.Length).Where(IsMissing).Select(piece => new Courier.Part(offsets[piece], _index.Pieces[piece].Packed, piece))];
  }

  /// <summary>
  /// Keeps what is right from another time, and takes whatever is the same in the game that is installed: its files can have
  /// changed as much as they like, and come from any version.
  /// </summary>
  /// <param name="here">The files that are here, by their path in a package: the ones of the game, or of an update that has never got in.</param>
  /// <param name="stop">Nobody wants it any more.</param>
  public void TakeWhatIsHere(IEnumerable<KeyValuePair<string, string>> here, CancellationToken stop) {
    var places = here.Where(file => File.Exists(file.Value)).ToLookup(file => file.Key, file => file.Value);
    Directory.CreateDirectory(_folder);
    for (var file = 0; file < _open.Length; file++) {
      var path = PathOf(file);
      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      if (Compare(path, file, stop, i => _slots[i].IsDone = true)) continue;
      // The same file as before: on the disks of macOS a copy of it doesn't even take room.
      if (places[_index.Files[file].Path].FirstOrDefault(place => Compare(place, file, stop)) is not { } same) continue;
      File.Copy(same, path, overwrite: true);
      Disk.Release(path);
      foreach (ref var slot in _slots.AsSpan(_ofFile[file])) slot.IsDone = true;
    }
    foreach (var path in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Concat(places.SelectMany(place => place))) {
      if (!Enumerable.Range(0, _ofPiece.Length).Any(IsMissing)) return;
      using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 0, FileOptions.SequentialScan);
      Cutter.Cut(source, (_, data) => {
        if (_pieces.TryGetValue(PackageIndex.HashOf(data), out var piece)) Put(piece, data);
        Breathe();
      }, stop);
    }
  }

  /// <summary>Compares a file with one of the package, piece by piece. Returns whether it's exactly that one.</summary>
  private bool Compare(string path, int file, CancellationToken stop, Action<int>? found = null) {
    if (new FileInfo(path) is not { Exists: true } there || there.Length != _index.Files[file].Size) return false;
    using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.SequentialScan);
    var (buffer, isSame) = (ArrayPool<byte>.Shared.Rent(Cutter.MOST), true);
    try {
      var (first, count) = _ofFile[file].GetOffsetAndLength(_slots.Length);
      for (var i = first; i < first + count; i++) {
        stop.ThrowIfCancellationRequested();
        var piece = _index.Pieces[_slots[i].Piece];
        var data = buffer.AsSpan(0, piece.Size);
        if (RandomAccess.Read(handle, data, _slots[i].Offset) == data.Length && PackageIndex.HashOf(data) == piece.Sha256) found?.Invoke(i);
        else if (found == null) return false;
        else isSame = false;
        Breathe();
      }
      return isSame;
    }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
  }

  /// <summary>Takes a piece as it has arrived. Returns whether it's the one that it should be.</summary>
  public bool Receive(int piece, ReadOnlySpan<byte> packed) {
    var (size, name) = (_index.Pieces[piece].Size, _index.Pieces[piece].Sha256);
    if (packed.Length == size) return PackageIndex.HashOf(packed) == name && Put(piece, packed);
    var buffer = ArrayPool<byte>.Shared.Rent(size);
    try { return BrotliDecoder.TryDecompress(packed, buffer.AsSpan(0, size), out var written) && written == size && PackageIndex.HashOf(buffer.AsSpan(0, size)) == name && Put(piece, buffer.AsSpan(0, size)); }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
  }

  /// <summary>Writes a piece wherever it's needed.</summary>
  private bool Put(int piece, ReadOnlySpan<byte> data) {
    foreach (var i in _ofPiece[piece]) {
      if (_slots[i].IsDone) continue;
      try { RandomAccess.Write(Open(_slots[i].File), data, _slots[i].Offset); }
      // Whoever brought it has nothing to do with this: there is no point in bringing it again.
      catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new UpdateException(UpdateException.TroubleOf(e), e.Message, e); }
      _slots[i].IsDone = true;
    }
    return true;
  }

  private SafeFileHandle Open(int file) {
    lock (_opening) {
      if (_open[file] is { } open) return open;
      var handle = File.OpenHandle(PathOf(file), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
      // Longer or shorter files from another time keep whatever was right in them.
      if (RandomAccess.GetLength(handle) != _index.Files[file].Size) RandomAccess.SetLength(handle, _index.Files[file].Size);
      return _open[file] = handle;
    }
  }

  /// <summary>When everything is there: looks at every file as a whole, and makes sure that it's really on the disk. Files that aren't of the package go away.</summary>
  public void Finish(CancellationToken stop) {
    var paths = new HashSet<string>(_open.Length);
    for (var file = 0; file < _open.Length; file++) {
      paths.Add(PathOf(file));
      if (!IsDone(file)) throw new InvalidOperationException($"{_index.Files[file].Path} isn't complete");
      using (var handle = Open(file)) {
        if (HashOf(handle, stop) != _index.Files[file].Sha256) throw new UpdateException(Trouble.Forged, $"{_index.Files[file].Path} isn't what it should be, piece after piece");
        RandomAccess.FlushToDisk(handle);
      }
      _open[file] = null;
      Disk.SetRuns(PathOf(file), _index.Files[file].Runs);
    }
    foreach (var path in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories).Where(path => !paths.Contains(path)).ToList()) File.Delete(path);
  }

  private string HashOf(SafeFileHandle handle, CancellationToken stop) {
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var buffer = ArrayPool<byte>.Shared.Rent(Cutter.MOST);
    try {
      for (var offset = 0L; RandomAccess.Read(handle, buffer, offset) is > 0 and var read; offset += read) {
        stop.ThrowIfCancellationRequested();
        hash.AppendData(buffer, 0, read);
        Breathe();
      }
      return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
  }

  /// <summary>Which files aren't what they should be. The ones that are missing count too.</summary>
  /// <param name="index">What they should be.</param>
  /// <param name="placeOf">Where a file of the package is on the disk.</param>
  /// <param name="breathe">Called after every piece of work.</param>
  /// <param name="stop">Nobody wants to know any more.</param>
  public static IReadOnlyList<string> FindBroken(PackageIndex index, Func<string, string> placeOf, Action breathe, CancellationToken stop) {
    using var assembler = new Assembler(index, "") { Breathe = breathe };
    return [.. Enumerable.Range(0, index.Files.Count).Where(file => !assembler.Compare(placeOf(index.Files[file].Path), file, stop)).Select(file => index.Files[file].Path)];
  }
}
