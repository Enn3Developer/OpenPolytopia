using System.Diagnostics;
using TuneForge.Instruments;
using TuneForge.Kit;
using TuneForge.Score;
using TuneForge.Sounds;
using TuneForge.Tunes;

// Usage: dotnet run -c Release --project tools/TuneForge -- --soundfont file.sf2 [--force] [--only text,text] [--out folder] [--midi folder] [--sounds]
//
// Existing music is never touched unless --force is given: the .wav files in the repository are the source of truth and
// may have been replaced by something played for real. --midi also writes the scores, for any music program to open.
// With --sounds it records the sound effects instead, with the same options.
// Most instruments are recordings from a soundfont, which is too big to live in the repository: the message below says
// where to get it. TUNEFORGE_SOUNDFONT can hold its path instead of the option.
const string missing = """
  The instruments are missing: this needs a General MIDI soundfont in SF2 format, and the music of the game was made with
  MuseScore_General.sf2 (206 MB, MIT license). Get it from

    https://ftp.osuosl.org/pub/musescore/soundfont/MuseScore_General/

  put it anywhere outside of the repository and pass it with --soundfont <path>, or in TUNEFORGE_SOUNDFONT.
  """;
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
  foreach (var effect in Shelf.All(font)) {
    if (only != null && !only.Split(',').Any(part => effect.Name.Contains(part, StringComparison.OrdinalIgnoreCase))) continue;
    foreach (var (name, take) in effect.Files.Select((name, i) => (name, i))) {
      var file = Path.Combine(output, name + ".wav");
      if (File.Exists(file) && !force) {
        Console.WriteLine($"{name}: kept as it is");
        continue;
      }
      var sound = Booth.Record(effect, font, take);
      File.WriteAllBytes(file, Wav.Encode([sound], false, ("INAM", name), ("IART", "OpenPolytopia"), ("ICOP", $"Instruments from {players}")));
      Console.WriteLine($"{name}: {(double)sound.Length / Sound.RATE:F2}s, {Loudness.Loudest(sound, 0.2):F1} LUFS at its loudest, peak {Sound.ToDecibels(sound.Max(Math.Abs)):F1} dB");
    }
  }
  return 0;
}

foreach (var tune in Catalog.All(new Band(font))) {
  if (only != null && !only.Split(',').Any(part => tune.Name.Contains(part, StringComparison.OrdinalIgnoreCase))) continue;
  foreach (var slip in Proof.Read(tune)) Console.WriteLine($"  {tune.Name}: {slip}");
  if (Option("--midi") is { } scores) {
    Directory.CreateDirectory(scores);
    File.WriteAllBytes(Path.Combine(scores, tune.Name + ".mid"), Midi.Encode(tune));
  }

  var file = Path.Combine(output, tune.Name + ".wav");
  if (File.Exists(file) && !force) {
    Console.WriteLine($"{tune.Name}: kept as it is");
    continue;
  }
  var clock = Stopwatch.StartNew();
  var music = Studio.Record(tune);
  File.WriteAllBytes(file, Wav.Encode(music.Left, music.Right, tune.Loops,
    ("INAM", tune.Title), ("IART", "OpenPolytopia"), ("ICOP", $"Instruments from {players}")));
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
