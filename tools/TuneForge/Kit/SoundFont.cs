namespace TuneForge.Kit;

using System.Buffers.Binary;
using System.Text;

/// <summary>
/// A soundfont: recordings of real instruments, with the instructions to turn a few of them into every note. This reads the
/// SF2 format, version 2.04 and older; its compressed cousin, SF3, is not supported.
/// </summary>
public sealed class SoundFont {
  private readonly byte[] _file;
  private readonly Dictionary<string, (int Start, int Length)> _tables = [];
  private readonly Dictionary<(int Bank, int Program), int> _presets = [];
  private readonly Dictionary<(int Bank, int Program), IReadOnlyList<Region>> _regions = [];
  private readonly Dictionary<int, SampledSound> _sounds = [];
  private readonly Lock _gate = new();

  /// <summary>What the font calls itself, who made it and under which terms.</summary>
  public string Name { get; private set; } = "";
  public string Credits { get; private set; } = "";

  public static SoundFont Open(string path) => Read(File.ReadAllBytes(path));
  public static SoundFont Read(byte[] file) => new(file);

  // Fonts come from outside, and nothing they say is taken for granted: what is out of place ends in an exception.
  private SoundFont(byte[] file) {
    _file = file;
    if (Text(0, 4) != "RIFF" || Text(8, 4) != "sfbk") throw new InvalidDataException("This is not an SF2 soundfont");
    foreach (var list in Chunks(12, file.Length)) {
      if (list.Id != "LIST" || list.Length < 4) continue;
      foreach (var (id, start, length) in Chunks(list.Start + 4, list.Start + list.Length)) _tables[id] = (start, length);
    }
    foreach (var table in (string[])["phdr", "pbag", "pmod", "pgen", "inst", "ibag", "imod", "igen", "shdr", "smpl"]) {
      if (!_tables.ContainsKey(table)) throw new InvalidDataException($"The soundfont has no {table} table");
    }
    Name = Info("INAM");
    Credits = string.Join("; ", ((string[])[Info("IENG"), Info("ICOP"), Info("ICMT")]).Where(s => s.Length > 0));
    // The last record of every table only says where the one before it ends.
    for (var i = 0; i < (_tables["phdr"].Length / 38) - 1; i++) {
      var at = Row("phdr", 38, i);
      _presets[(U16(at + 22), U16(at + 20))] = i;
    }
  }

  /// <summary>All that a program is made of. Without that program, the plain one of the first bank does.</summary>
  public IReadOnlyList<Region> Find(int bank, int program) {
    lock (_gate) {
      if (!_presets.ContainsKey((bank, program))) bank = bank == 128 ? 128 : 0;
      if (!_presets.TryGetValue((bank, program), out var preset))
        throw new KeyNotFoundException($"The soundfont has no program {program} in bank {bank}");
      if (!_regions.TryGetValue((bank, program), out var regions))
        _regions[(bank, program)] = regions = [.. Assemble(preset)];
      if (regions.Count == 0) throw new InvalidDataException($"Program {program} of bank {bank} of the soundfont is empty");
      return regions;
    }
  }

  /// <summary>A preset is made of instruments, an instrument of recordings, and both have a say in each of them.</summary>
  private IEnumerable<Region> Assemble(int preset) {
    foreach (var outer in Zones("phdr", 38, 24, preset, "pbag", "pgen", "pmod", Region.INSTRUMENT)) {
      foreach (var inner in Zones("inst", 22, 20, outer.Values[Region.INSTRUMENT], "ibag", "igen", "imod", Region.RECORDING)) {
        var (lowKey, highKey) = Common(outer.Values, inner.Values, Region.KEYS);
        var (lowForce, highForce) = Common(outer.Values, inner.Values, Region.FORCES);
        if (lowKey > highKey || lowForce > highForce) continue;
        var values = Region.Defaults();
        foreach (var (what, amount) in inner.Values.Where(v => v.Key < values.Length)) values[what] = amount;
        foreach (var (what, amount) in outer.Values) {
          if (Region.Adds(what)) values[what] += amount;
        }
        List<Modulator> inside = [.. Modulator.Defaults.Where(d => !inner.Modulators.Any(d.IsReplacedBy)), .. inner.Modulators];
        yield return new Region(lowKey, highKey, lowForce, highForce, values, [.. inside, .. outer.Modulators], Sound(inner.Values[Region.RECORDING]));
      }
    }
  }

  private sealed record Zone(Dictionary<int, int> Values, List<Modulator> Modulators);

  /// <summary>
  /// Reads the zones of a preset or of an instrument. A first zone that leads nowhere holds what all the others share,
  /// unless they say otherwise.
  /// </summary>
  private IEnumerable<Zone> Zones(string owners, int size, int bagAt, int owner, string bags, string values, string modulators,
    int leadsTo) {
    var (first, last) = (U16(Row(owners, size, owner) + bagAt), U16(Row(owners, size, owner + 1) + bagAt));
    Zone? shared = null;
    for (var bag = first; bag < last; bag++) {
      var (start, next) = (Row(bags, 4, bag), Row(bags, 4, bag + 1));
      var zone = new Zone([], []);
      for (var i = U16(start); i < U16(next); i++) {
        var value = Row(values, 4, i);
        var what = U16(value);
        zone.Values[what] = what is Region.KEYS or Region.FORCES or Region.INSTRUMENT or Region.RECORDING ? U16(value + 2) : I16(value + 2);
      }
      for (var i = U16(start + 2); i < U16(next + 2); i++) {
        var m = Row(modulators, 10, i);
        zone.Modulators.Add(new Modulator(U16(m), U16(m + 2), I16(m + 4), U16(m + 6), U16(m + 8)));
      }
      if (!zone.Values.ContainsKey(leadsTo)) {
        if (bag == first) shared = zone;
        continue;
      }
      if (shared != null) {
        foreach (var (what, amount) in shared.Values) zone.Values.TryAdd(what, amount);
        zone.Modulators.AddRange([.. shared.Modulators.Where(s => !zone.Modulators.Any(s.IsReplacedBy))]);
      }
      yield return zone;
    }
  }

  private static (int Low, int High) Common(Dictionary<int, int> outer, Dictionary<int, int> inner, int what) {
    var (a, b) = (outer.GetValueOrDefault(what, 0x7F00), inner.GetValueOrDefault(what, 0x7F00));
    return (Math.Max(a & 0xFF, b & 0xFF), Math.Min(a >> 8, b >> 8));
  }

  private SampledSound Sound(int index) {
    if (_sounds.TryGetValue(index, out var known)) return known;
    var at = Row("shdr", 46, index);
    var (start, end, rate) = (I32(at + 20), I32(at + 24), I32(at + 36));
    var (data, size) = _tables["smpl"];
    if (start < 0 || end <= start || end > size / 2 || rate is < 400 or > 400_000)
      throw new InvalidDataException($"The recording {Text(at, 20)} is not where the soundfont says");
    var wave = new float[end - start];
    var fine = _tables.TryGetValue("sm24", out var extra) && extra.Length >= end ? extra.Start : -1;
    for (var i = 0; i < wave.Length; i++) {
      var value = I16(data + ((start + i) * 2)) * 256;
      if (fine >= 0) value += _file[fine + start + i];
      wave[i] = value / 8388608f;
    }
    var root = _file[at + 40];
    return _sounds[index] = new SampledSound(Text(at, 20), wave, I32(at + 28) - start, I32(at + 32) - start, rate, root > 127 ? 60 : root,
      (sbyte)_file[at + 41]);
  }

  private IEnumerable<(string Id, int Start, int Length)> Chunks(int from, int to) {
    while (from + 8 <= to) {
      var length = I32(from + 4);
      if (length < 0 || length > to - from - 8) throw new InvalidDataException("The soundfont is damaged or cut short");
      yield return (Text(from, 4), from + 8, length);
      from += 8 + length + (length & 1);
    }
  }

  /// <summary>Where a record of a table is.</summary>
  private int Row(string table, int size, int index) {
    var (start, length) = _tables[table];
    if (index < 0 || (index + 1) * (long)size > length) throw new InvalidDataException($"The soundfont asks for a {table} record it doesn't have");
    return start + (index * size);
  }

  private string Info(string id) => _tables.TryGetValue(id, out var at) ? Text(at.Start, at.Length).Trim() : "";

  private string Text(int at, int length) => at + length <= _file.Length
    ? new string([.. Encoding.Latin1.GetString(_file, at, length).TakeWhile(c => c != '\0').Where(c => !char.IsControl(c))])
    : throw new InvalidDataException("The soundfont is cut short");

  private int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(_file.AsSpan(at));
  private int I16(int at) => BinaryPrimitives.ReadInt16LittleEndian(_file.AsSpan(at));
  private int I32(int at) => BinaryPrimitives.ReadInt32LittleEndian(_file.AsSpan(at));
}

/// <summary>A recording of a single note.</summary>
/// <param name="Name">What the font calls it.</param>
/// <param name="Wave">The sound itself.</param>
/// <param name="LoopStart">Where the part that can be repeated forever starts.</param>
/// <param name="LoopEnd">Where it goes back to its start.</param>
/// <param name="Rate">Samples in a second.</param>
/// <param name="Pitch">The note that was played.</param>
/// <param name="Cents">How much to correct it, in hundredths of a semitone.</param>
public sealed record SampledSound(string Name, float[] Wave, int LoopStart, int LoopEnd, int Rate, int Pitch, int Cents);

/// <summary>A recording with the notes and the strengths it is meant for, and with everything that is done to it.</summary>
/// <param name="LowKey">Lowest note it is good for.</param>
/// <param name="HighKey">Highest note.</param>
/// <param name="LowForce">Softest touch, from 0 to 127.</param>
/// <param name="HighForce">Hardest touch.</param>
/// <param name="Values">The settings of the format, each at its own number.</param>
/// <param name="Modulators">What changes those settings from a note to another.</param>
/// <param name="Sound">The recording.</param>
public sealed record Region(int LowKey, int HighKey, int LowForce, int HighForce, int[] Values,
  IReadOnlyList<Modulator> Modulators, SampledSound Sound) {
  public const int START = 0, END = 1, LOOP_START = 2, LOOP_END = 3, START_FAR = 4, END_FAR = 12, LOOP_START_FAR = 45, LOOP_END_FAR = 50;
  public const int WOBBLE_TO_PITCH = 5, VIBRATO_TO_PITCH = 6, SHAPE_TO_PITCH = 7, CUTOFF = 8, RESONANCE = 9;
  public const int WOBBLE_TO_CUTOFF = 10, SHAPE_TO_CUTOFF = 11, WOBBLE_TO_VOLUME = 13, PAN = 17;
  public const int WOBBLE_DELAY = 21, WOBBLE_SPEED = 22, VIBRATO_DELAY = 23, VIBRATO_SPEED = 24;
  /// <summary>The shape that moves pitch and cutoff begins here, the one of the volume eight places later.</summary>
  public const int SHAPE = 25, VOLUME = 33;
  public const int INSTRUMENT = 41, KEYS = 43, FORCES = 44, FIXED_KEY = 46, FIXED_FORCE = 47, ATTENUATION = 48;
  public const int COARSE_TUNE = 51, FINE_TUNE = 52, RECORDING = 53, LOOPS = 54, SCALE = 56, ROOT = 58;
  private const int COUNT = 61;

  /// <summary>What a setting is worth when nobody mentions it.</summary>
  public static int[] Defaults() {
    var values = new int[COUNT];
    values[CUTOFF] = 13500;
    values[SCALE] = 100;
    foreach (var what in (int[])[FIXED_KEY, FIXED_FORCE, ROOT]) values[what] = -1;
    foreach (var what in (int[])[21, 23, 25, 26, 27, 28, 30, 33, 34, 35, 36, 38]) values[what] = -12000;
    return values;
  }

  /// <summary>Whether what a preset says is added to what its instrument says; the rest only makes sense in the latter.</summary>
  public static bool Adds(int what) => what is >= WOBBLE_TO_PITCH and < COUNT and not (END_FAR or KEYS or FORCES or INSTRUMENT
    or LOOP_START_FAR or FIXED_KEY or FIXED_FORCE or LOOP_END_FAR or RECORDING or LOOPS or 57 or ROOT);

  public bool Suits(int key, int force) => key >= LowKey && key <= HighKey && force >= LowForce && force <= HighForce;

  /// <summary>The settings for a certain note.</summary>
  public int[] For(int key, int force) {
    var values = (int[])Values.Clone();
    // Fonts are made by ear on sound cards that took this setting less seriously than the standard does.
    values[ATTENUATION] = (int)(values[ATTENUATION] * 0.4);
    foreach (var modulator in Modulators) {
      if (modulator.Target < values.Length) values[modulator.Target] += (int)Math.Round(modulator.Amount * modulator.Weigh(key, force));
    }
    return values;
  }
}

/// <summary>A rule that changes a setting with the note or with the touch: soft notes are also darker, for example.</summary>
/// <param name="Source">What it listens to, and with which curve.</param>
/// <param name="Target">The setting it changes.</param>
/// <param name="Amount">By how much at most.</param>
/// <param name="Second">Something else that scales it.</param>
/// <param name="Transform">2 to forget the sign of the result.</param>
public readonly record struct Modulator(int Source, int Target, int Amount, int Second, int Transform) {
  private const int TOUCH_TO_CUTOFF = 0x0102;

  /// <summary>The rules every font has unless it replaces them.</summary>
  public static readonly Modulator[] Defaults = [new(0x0502, Region.ATTENUATION, 960, 0, 0), new(TOUCH_TO_CUTOFF, Region.CUTOFF, -2400, 0, 0)];

  public bool IsReplacedBy(Modulator other) => other.Source == Source && other.Target == Target && other.Transform == Transform
    && (other.Second == Second || Source == TOUCH_TO_CUTOFF);

  public double Weigh(int key, int force) {
    var weight = Read(Source, key, force) * Read(Second, key, force);
    return Transform == 2 ? Math.Abs(weight) : weight;
  }

  private static double Read(int source, int key, int force) {
    if (source == 0) return 1;
    var (number, falls, isCentered, curve) = (source & 0x7F, (source & 0x100) != 0, (source & 0x200) != 0, source >> 10);
    // Nobody touches the knobs of the keyboard: they stay where they are when it is switched on.
    var x = (source & 0x80) != 0
      ? number switch { 7 => 100 / 127.0, 10 => 0.5, 11 => 1, _ => 0 }
      : number switch { 0 => 1, 2 => force / 127.0, 3 => key / 127.0, 14 => 0.5, _ => 0 };
    if (falls) x = 1 - x;
    if (!isCentered) return Bend(x, curve);
    x = (x * 2) - 1;
    return Math.Sign(x) * Bend(Math.Abs(x), curve);
  }

  private static double Bend(double x, int curve) => curve switch {
    1 => Concave(x),
    2 => 1 - Concave(1 - x),
    3 => x >= 0.5 ? 1 : 0,
    _ => x,
  };

  private static double Concave(double x) => x >= 1 ? 1 : Math.Clamp(-40.0 / 96 * Math.Log10(1 - x), 0, 1);
}
