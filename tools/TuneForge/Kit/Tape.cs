namespace TuneForge.Kit;

using System.Diagnostics;
using System.Globalization;

/// <summary>
/// Turns a finished tune into an Ogg Vorbis file, ten times smaller. Writing that format takes an encoder, and whoever works
/// on this game already has one: the movie writer of Godot. So a project of three files plays the tune in front of a black
/// window, as small as a movie can be, and the pictures are thrown away.
/// </summary>
/// <param name="godot">The editor: its program, or the whole <c>.app</c> on a Mac. That is started in the background, and still
/// comes to the front for a few seconds: nothing to do while somebody is typing.</param>
public sealed class Tape(string godot) {
  private const int PATIENCE = 180_000;
  private const long ENDLESS = 100_000_000;

  /// <param name="wav">The tune as a WAV file.</param>
  /// <param name="quality">From 0 to 1: 0.6 is about 190 kbit/s when a lot is going on, and less when it isn't.</param>
  /// <param name="comments">What the file says about itself: TITLE, ARTIST and so on.</param>
  public byte[] Press(byte[] wav, double quality, params (string Name, string Text)[] comments) {
    var folder = Directory.CreateTempSubdirectory("tape").FullName;
    try {
      string Within(string name) => Path.Combine(folder, name);
      File.WriteAllBytes(Within("tune.wav"), wav);
      File.WriteAllText(Within("project.godot"), string.Create(CultureInfo.InvariantCulture, $$"""
        config_version=5

        [application]
        run/main_scene="res://tape.tscn"

        [audio]
        driver/mix_rate={{Sound.RATE}}

        [display]
        window/size/viewport_width=16
        window/size/viewport_height=16
        window/size/borderless=true
        window/size/no_focus=true

        [debug]
        file_logging/enable_file_logging.pc=false

        [editor]
        movie_writer/mix_rate={{Sound.RATE}}
        movie_writer/speaker_mode=0
        movie_writer/video_quality=0.0
        movie_writer/ogv/audio_quality={{quality:0.##}}

        [rendering]
        renderer/rendering_method="gl_compatibility"

        """));
      File.WriteAllText(Within("tape.tscn"), """
        [gd_scene load_steps=2 format=3]

        [ext_resource type="Script" path="res://tape.gd" id="1"]

        [node name="Tape" type="AudioStreamPlayer"]
        script = ExtResource("1")

        """);
      File.WriteAllText(Within("tape.gd"), """
        extends AudioStreamPlayer

        func _ready() -> void:
        	stream = AudioStreamWAV.load_from_file("res://tune.wav")
        	finished.connect(get_tree().quit)
        	play()

        """);
      Film(folder, Within("movie.ogv"));
      return Ogg.SoundOf(File.ReadAllBytes(Within("movie.ogv")), comments);
    }
    finally {
      Directory.Delete(folder, recursive: true);
    }
  }

  /// <summary>
  /// Runs Godot until the tune is over. It always makes sixty pictures in a second: with any other number its movies have no
  /// end, and a disk is soon full. Whatever grows like that is stopped.
  /// </summary>
  private void Film(string folder, string movie) {
    var isApp = godot.TrimEnd('/').EndsWith(".app", StringComparison.OrdinalIgnoreCase);
    string[] options = ["--path", folder, "--position", "40,40", "--disable-vsync", "--write-movie", movie];
    // Its home is the same folder: nothing is left behind.
    using var process = Process.Start(isApp
      ? new ProcessStartInfo("open", ["-g", "-n", "-a", godot, "--env", $"HOME={folder}", "--args", .. options])
      : new ProcessStartInfo(godot, options) { Environment = { ["HOME"] = folder } })!;
    var clock = Stopwatch.StartNew();
    // "open" could wait for the end by itself, but every now and then it never comes back. It leaves as soon as Godot is there, and
    // from then on it takes somebody who looks: no other program has this movie in its command line.
    while (!process.WaitForExit(200) || (isApp && IsRunning(movie, clock))) {
      if (process.HasExited) Thread.Sleep(200);
      if (clock.ElapsedMilliseconds < PATIENCE && (!File.Exists(movie) || new FileInfo(movie).Length < ENDLESS)) continue;
      if (isApp) Process.Start("pkill", ["-f", "--", movie]).WaitForExit();
      if (!process.HasExited) process.Kill(entireProcessTree: true);
      throw new TimeoutException("Godot doesn't come to the end of the movie");
    }
    if (!File.Exists(movie)) throw new FileNotFoundException("Godot has not written a movie: is it 4.5 or newer?", movie);
  }

  /// <summary>Whether somebody is still busy with a movie. Whoever has just been started may take a moment to show up.</summary>
  private static bool IsRunning(string movie, Stopwatch clock) {
    const long moment = 5000;
    using var search = Process.Start(new ProcessStartInfo("pgrep", ["-f", "--", movie]) { RedirectStandardOutput = true })!;
    search.StandardOutput.ReadToEnd();
    search.WaitForExit();
    return search.ExitCode == 0 || (!File.Exists(movie) && clock.ElapsedMilliseconds < moment);
  }
}
