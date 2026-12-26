namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;
using static SoundManager;

/// <summary>The sounds of the table: all of them are there, begin when they are asked to, and never get stuck.</summary>
public class SoundManagerTest(Node testScene) : TestClass(testScene) {
  private const string FOLDER = "res://assets/sounds/";

  /// <summary>Who hits something wants to hear it now: this is less than a frame.</summary>
  private const double LATEST_START = 0.012;

  private static IEnumerable<string> Files => Enum.GetValues<SoundClip>().SelectMany(clip => Enumerable.Range(0, TakesOf(clip)).Select(take => PathOf(clip, take)));

  /// <summary>Seconds that a sound can go on. What is heard all the time has to be over soon.</summary>
  private static double LongestOf(SoundClip clip) => clip switch {
    SoundClip.Click => 0.25,
    SoundClip.Knock or SoundClip.Select => 0.5,
    SoundClip.Move or SoundClip.Attack or SoundClip.Error or SoundClip.Clink or SoundClip.Glass or SoundClip.Tinkle or SoundClip.Book or SoundClip.Shut or SoundClip.Breath => 0.7,
    SoundClip.Kill or SoundClip.Build or SoundClip.Train or SoundClip.Splash or SoundClip.Rustle or SoundClip.Card or SoundClip.Page or SoundClip.Match => 1.2,
    SoundClip.Victory or SoundClip.Defeat => 2.0,
    _ => 1.7,
  };

  [Test]
  public void TestEverySoundIsThereAndNothingElse() {
    foreach (var file in Files) ResourceLoader.Exists(file).ShouldBeTrue($"{file} is missing: tools/TuneForge --sounds makes it");
    var kept = DirAccess.GetFilesAt(FOLDER).Where(name => name.EndsWith(".wav", StringComparison.Ordinal)).Select(name => FOLDER + name);
    kept.ShouldBe(Files, ignoreOrder: true, "Nobody plays the others");
  }

  /// <summary>Looks at the files themselves: what Godot makes of them is smaller, and can't be read sample by sample.</summary>
  [Test]
  public void TestSoundsBeginAtOnceAndEndQuietly() {
    foreach (var clip in Enum.GetValues<SoundClip>()) {
      for (var take = 0; take < TakesOf(clip); take++) {
        var file = PathOf(clip, take);
        var wave = Read(file, out var rate);
        var peak = wave.Max(Math.Abs);
        ((double)wave.Length / rate).ShouldBeInRange(0.05, LongestOf(clip), $"{file} takes too long, or no time at all");
        peak.ShouldBeInRange(0.25f, 0.9f, $"{file} can't be heard, or is cut by the speakers");
        ((double)Array.FindIndex(wave, x => Math.Abs(x) > peak * 0.05f) / rate).ShouldBeLessThan(LATEST_START, $"{file} begins with silence");
        Math.Abs(wave[0]).ShouldBeLessThan(0.05f, $"{file} begins with a click");
        wave[^100..].Max(Math.Abs).ShouldBeLessThan(peak * 0.02f, $"{file} is cut off");
      }
    }
  }

  [Test]
  public void TestNobodyHearsTheSameTakeTwiceInARow() => WithSounds((sounds, players) => {
    foreach (var (clip, play) in new (SoundClip, Action)[] {
      (SoundClip.Click, sounds.PlayClick), (SoundClip.Knock, () => sounds.PlayKnock(0.5f)), (SoundClip.Move, sounds.PlayMove),
      (SoundClip.Attack, sounds.PlayAttack), (SoundClip.Splash, sounds.PlaySplash), (SoundClip.Card, sounds.PlayCard), (SoundClip.Page, () => sounds.PlayPage()),
    }) {
      TakesOf(clip).ShouldBeGreaterThan(2);
      var heard = new HashSet<AudioStream>();
      AudioStream? before = null;
      for (var i = 0; i < 60; i++) {
        var now = Heard(players, play);
        now.ShouldNotBe(before, $"{clip} twice in a row");
        heard.Add(before = now);
      }
      heard.Count.ShouldBe(TakesOf(clip), $"Some takes of {clip} are never heard");
    }
  });

  [Test]
  public void TestEverySoundIsPlayedOnItsOwnBus() => WithSounds((sounds, players) => {
    Action[] all = [
      sounds.PlayClick, () => sounds.PlayKnock(1f), sounds.PlaySelect, sounds.PlayMove, sounds.PlaySplash, sounds.PlayAttack, sounds.PlayKill,
      sounds.PlayConvert, sounds.PlayBuild, sounds.PlayTrain, sounds.PlayTech, sounds.PlayCapture, sounds.PlayLevelUp, sounds.PlayRuin,
      sounds.PlayYourTurn, sounds.PlayError, sounds.PlayVictory, sounds.PlayDefeat, () => sounds.PlayClink(1f), () => sounds.PlayRustle(1f),
      sounds.PlayBreath, sounds.PlayRing, () => sounds.PlayPage(), () => sounds.PlayGlass(1f), () => sounds.PlayTinkle(1f), sounds.PlayCard, () => sounds.PlayBook(),
      sounds.PlayShut, sounds.PlayMatch, sounds.PlayPurr, sounds.PlayMew, sounds.PlayNeedle, sounds.PlayCrank,
    ];
    var heard = all.Select(play => Heard(players, play).ResourcePath).ToArray();
    heard.Distinct().Count().ShouldBe(Enum.GetValues<SoundClip>().Length, "Two different things sound the same");
    Files.ShouldBe(Files.Union(heard), "Somebody plays what isn't on the list");
    players.ShouldAllBe(player => player.Bus == "Effects");
  });

  /// <summary>A soft knock is the same knock from further away, and a small glass is a higher one.</summary>
  [Test]
  public void TestStrengthAndPitchAreHeard() => WithSounds((sounds, players) => {
    AudioStreamPlayer Player(Action play) {
      Heard(players, play);
      return players.Single(player => player.Stream != null);
    }
    Player(() => sounds.PlayKnock(1f)).VolumeDb.ShouldBe(0f, 0.01f);
    Player(() => sounds.PlayKnock(0.5f)).VolumeDb.ShouldBe(-6.02f, 0.01f);
    Player(() => sounds.PlayClink(1f, 1.5f)).PitchScale.ShouldBe(1.5f, 0.05f);
  });

  [Test]
  public void TestALotOfThingsCanFallAtOnce() => WithSounds((sounds, players) => {
    for (var i = 0; i < players.Count * 3; i++) sounds.PlayKnock(0.4f);
    players.ShouldAllBe(player => player.Stream != null);
  });

  /// <summary>What is heard when something is asked for and nothing else is going on.</summary>
  private static AudioStream Heard(List<AudioStreamPlayer> players, Action play) {
    foreach (var player in players) {
      player.Stop();
      player.Stream = null;
    }
    play();
    return players.Single(player => player.Stream != null).Stream;
  }

  private void WithSounds(Action<SoundManager, List<AudioStreamPlayer>> test) {
    var sounds = new SoundManager();
    TestScene.AddChild(sounds);
    try { test(sounds, [.. sounds.GetChildren().Cast<AudioStreamPlayer>()]); }
    finally { sounds.QueueFree(); }
  }

  private static float[] Read(string file, out int rate) {
    var sound = AudioStreamWav.LoadFromFile(ProjectSettings.GlobalizePath(file)).ShouldNotBeNull($"{file} can't be read");
    (sound.Format, sound.Stereo).ShouldBe((AudioStreamWav.FormatEnum.Format16Bits, false), $"{file} has to be mono");
    (rate, var data) = (sound.MixRate, sound.Data);
    return [.. Enumerable.Range(0, data.Length / 2).Select(i => BitConverter.ToInt16(data, i * 2) / 32768f)];
  }
}
