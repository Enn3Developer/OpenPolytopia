using System.Diagnostics;
using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;
using TuneForge.Sounds;
using TuneForge.Tunes;

// Usage: dotnet run -c Release --project tools/TuneForge -- --soundfont file.sf2 [--force] [--only text,text] [--out folder] [--midi folder]
//          [--ogg path/to/Godot] [--sounds]
//
// Existing music is never touched unless --force is given: the .wav files in the repository are the source of truth and
// may have been replaced by something played for real. --midi also writes the scores, for any music program to open.
// With --sounds it records the sound effects instead, with the same options.
//
// The tunes of the tribes are so many that they live here as .ogg files, ten times smaller than the others. They are written
// with --ogg and the path of Godot 4.5 or newer (/Applications/Godot.app on a Mac): it is the only program around here with an
// encoder for them, inside of the movie writer. It plays each tune once in front of a tiny black window, a few seconds each,
// and the sound is cut out of the movie. The window needs a screen, so this doesn't work where there is none.
//   dotnet run -c Release --project tools/TuneForge -- --soundfont file.sf2 --ogg /Applications/Godot.app --force --only sand
//
// Most instruments are recordings from a soundfont, which is too big to live in the repository: the message below says
// where to get it. TUNEFORGE_SOUNDFONT can hold its path instead of the option.
const string missing = """
  The instruments are missing: this needs a General MIDI soundfont in SF2 format, and the music of the game was made with
  MuseScore_General.sf2 (206 MB, MIT license). Get it from

    https://ftp.osuosl.org/pub/musescore/soundfont/MuseScore_General/

  put it anywhere outside of the repository and pass it with --soundfont <path>, or in TUNEFORGE_SOUNDFONT.
  """;
// About 170 kbit/s for this kind of music.
const double QUALITY = 0.6;
if ((Option("--soundfont") ?? Environment.GetEnvironmentVariable("TUNEFORGE_SOUNDFONT")) is not { Length: > 0 } path || !File.Exists(path)) {
  Console.Error.WriteLine(missing);
  return 1;
}

var force = args.Contains("--force");
var only = Option("--only");
var isSounds = args.Contains("--sounds");
var output = Option("--out") ?? Path.Combine(FindRepository(), "OpenPolytopia", "assets", isSounds ? "sounds" : "music");
Directory.CreateDirectory(output);

var font = SoundFont.Open(path);
Console.WriteLine($"Playing with {font.Name} by {font.Credits}");
// Who played is written in the files themselves.
var players = font.Name.StartsWith("MuseScore_General", StringComparison.Ordinal)
  ? "MuseScore_General (S. Christian Collins), FluidR3 (Frank Wen) and FluidR3Mono (Michael Cowgill), MIT license"
  : $"{font.Name} ({font.Credits})";

if (isSounds) {
  Booth.RecordAll(font, output, force, only, players);
  return 0;
}

var tape = Option("--ogg") is { } godot ? new Tape(godot) : null;
var (format, other) = tape != null ? (".ogg", ".wav") : (".wav", ".ogg");

foreach (var tune in Catalog.All(new Band(font))) {
  if (only != null && !only.Split(',').Any(part => tune.Name.Contains(part, StringComparison.OrdinalIgnoreCase))) continue;
  foreach (var slip in Proof.Read(tune)) Console.WriteLine($"  {tune.Name}: {slip}");
  if (Option("--midi") is { } scores) {
    Directory.CreateDirectory(scores);
    File.WriteAllBytes(Path.Combine(scores, tune.Name + ".mid"), Midi.Encode(tune));
  }

  var file = Path.Combine(output, tune.Name + format);
  if (File.Exists(file) && !force) {
    Console.WriteLine($"{tune.Name}: kept as it is");
    continue;
  }
  if (File.Exists(Path.ChangeExtension(file, other))) {
    Console.WriteLine($"{tune.Name}: kept as it is, in {other}. Those are written {(tape == null ? "with" : "without")} --ogg");
    continue;
  }
  var clock = Stopwatch.StartNew();
  var music = Studio.Record(tune);
  var bytes = Wav.Encode(music.Left, music.Right, tune.Loops, ("INAM", tune.Title), ("IART", "OpenPolytopia"), ("ICOP", $"Instruments from {players}"));
  if (tape != null) bytes = tape.Press(bytes, QUALITY, ("TITLE", tune.Title), ("ARTIST", "OpenPolytopia"), ("COPYRIGHT", $"Instruments from {players}"));
  File.WriteAllBytes(file, bytes);
  Console.WriteLine($"{tune.Name}: {music.Seconds:F1}s, {music.Loudness:F1} LUFS, peak {Sound.ToDecibels(music.Peak):F1} dB, played in {clock.Elapsed.TotalSeconds:F1}s");
}
return 0;

string? Option(string name) {
  var at = Array.IndexOf(args, name);
  return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string FindRepository() {
  for (var dir = new DirectoryInfo(Environment.CurrentDirectory); dir != null; dir = dir.Parent) {
    if (File.Exists(Path.Combine(dir.FullName, "OpenPolytopia.sln")) && Directory.Exists(Path.Combine(dir.FullName, "tools"))) return dir.FullName;
  }
  throw new DirectoryNotFoundException("Run this from inside the OpenPolytopia repository, or pass --out.");
}
