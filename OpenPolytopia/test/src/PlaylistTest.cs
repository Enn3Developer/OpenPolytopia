namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>Which tune is played when: what the hour and the calendar have a say in, and what they are not allowed to do.</summary>
public class PlaylistTest(Node testScene) : TestClass(testScene) {
  private const string EVENING = "sleep_on_it", WINTER = "happily_snowed_in";
  private static readonly DateTime _summerNoon = new(2026, 6, 21, 12, 0, 0), _christmasEve = new(2026, 12, 24, 19, 0, 0);
  private static readonly Moment _day = new(false, Occasion.None), _night = new(true, Occasion.None), _winterDay = new(false, Occasion.Winter), _winterNight = new(true, Occasion.Winter);

  /// <summary>Another hour of another day, with the light that the player wants. Everything comes back in the end.</summary>
  private static void At(DateTime moment, TableLight light, Action test) {
    var settings = Settings.Instance!;
    var before = settings.Light;
    try {
      TableClock.Set(moment);
      settings.Light = light;
      test();
    }
    finally {
      settings.Light = before;
      TableClock.Set(null);
    }
  }

  [Test]
  public void TestSomeTunesBelongToAMoment() {
    foreach (var mood in (Mood[])[Mood.Menu, Mood.Match]) {
      var usual = MusicPlayer.TunesFor(mood, _day);
      usual.ShouldBe(MusicPlayer.TunesFor(mood));
      usual.Intersect([EVENING, WINTER]).ShouldBeEmpty();
      MusicPlayer.TunesFor(mood, _night).ShouldBe([EVENING, .. usual]);
      MusicPlayer.TunesFor(mood, _winterDay).ShouldBe([WINTER, .. usual]);
      MusicPlayer.TunesFor(mood, new Moment(true, Occasion.Winter | Occasion.NewYear)).ShouldBe([WINTER, EVENING, .. usual]);
      MusicPlayer.TunesFor(mood, new Moment(false, Occasion.Halloween)).ShouldBe(usual);
    }
    foreach (var mood in (Mood[])[Mood.Silence, Mood.War, Mood.Victory, Mood.Defeat])
      MusicPlayer.TunesFor(mood, _winterNight).ShouldBe(MusicPlayer.TunesFor(mood), $"{mood} is the same at any hour");
  }

  [Test]
  public void TestTheMomentIsTheOneOnTheTable() {
    At(_summerNoon, TableLight.LikeOutside, () => Moment.Now.ShouldBe(_day));
    At(_summerNoon.Date, TableLight.LikeOutside, () => Moment.Now.ShouldBe(_night));
    At(_christmasEve, TableLight.LikeOutside, () => Moment.Now.ShouldBe(_winterNight));
    // Whoever has stopped the clock of the light has stopped the one of the music too, but not the calendar.
    At(_summerNoon, TableLight.Night, () => Moment.Now.ShouldBe(_night));
    At(_christmasEve, TableLight.Day, () => Moment.Now.ShouldBe(_winterDay));
  }

  [Test]
  public void TestNothingComesBackBeforeEverythingElse() {
    for (var evening = 0; evening < 20; evening++) {
      var playlist = new Playlist();
      var played = Enumerable.Range(0, 15).Select(_ => playlist.Next(Mood.Match, _winterNight)!).ToList();
      played[..2].ShouldBe([WINTER, EVENING], "What belongs to the moment goes first");
      for (var i = 0; i + 5 <= played.Count; i++) played.GetRange(i, 5).Distinct().Count().ShouldBe(5, string.Join(", ", played));
    }
    Enumerable.Range(0, 100).Select(_ => new Playlist().Next(Mood.Match, _day)).Distinct().Count().ShouldBe(3, "The others come in any order");
    new Playlist().Next(Mood.Silence, _winterNight).ShouldBeNull();
  }

  [Test]
  public void TestWhatWasHeardInTheMenuDoesNotOpenTheMatch() {
    var playlist = new Playlist();
    playlist.Next(Mood.Menu, _night).ShouldBe(EVENING);
    playlist.HasMore(Mood.Menu, _night).ShouldBeTrue("There is still the main theme");
    var match = Enumerable.Range(0, 4).Select(_ => playlist.Next(Mood.Match, _night)!).ToList();
    match.IndexOf(EVENING).ShouldBe(3);

    playlist = new Playlist();
    playlist.Next(Mood.Match, _day).ShouldNotBe(EVENING);
    playlist.Next(Mood.Match, _night).ShouldBe(EVENING, "It has just got dark");
    playlist.Next(Mood.Menu, _day);
    playlist.HasMore(Mood.Menu, _day).ShouldBeFalse("By day there is only one tune for the menus, and it goes round and round");
  }

  /// <summary>The band is the one of the game, but nobody waits for its music.</summary>
  [Test]
  public void TestNobodyStopsInTheMiddleOfATune() {
    var band = MusicPlayer.Instance.ShouldNotBeNull();
    var titles = new List<string>();
    void Write() => titles.Add(band.Title);
    // Tunes are read from the disk little by little; the break between two of them goes by in no time.
    void Hurry() {
      for (var i = 0; i < 2000 && band.IsProcessing(); i++) {
        band._Process(60.0);
        OS.DelayMsec(2);
      }
    }
    band.Play(Mood.Silence);
    band.TitleChanged += Write;
    try {
      At(_summerNoon, TableLight.LikeOutside, () => {
        band.Play(Mood.Menu);
        Hurry();
        titles.ShouldBe(["Opening the Box"]);
        for (var round = 0; round < 5; round++) band.OnRound();
        titles.Count.ShouldBe(1, "There is nothing else to play");
      });
      At(_christmasEve, TableLight.LikeOutside, () => {
        band.Play(Mood.Menu);
        Hurry();
        titles.Count.ShouldBe(1, "It got dark and it's snowing, but the tune isn't over");
        band.OnRound();
        titles.ShouldBe(["Opening the Box", ""], "Back at its beginning it leaves room for the others");
        Hurry();
        // Which of the two depends on what somebody has already heard today.
        titles[2..].ShouldHaveSingleItem().ShouldBeOneOf("Happily Snowed In", "Sleep on It");
      });
    }
    finally {
      band.TitleChanged -= Write;
      band.Play(Mood.Silence);
    }
  }

  [Test]
  public void TestAllTunesAreThereAndTellTheirName() {
    var tunes = Enum.GetValues<Mood>().SelectMany(mood => MusicPlayer.TunesFor(mood, _winterNight)).Distinct().ToArray();
    tunes.Length.ShouldBe(9);
    var streams = tunes.ToDictionary(tune => tune, tune => ResourceLoader.Load<AudioStreamWav>(MusicPlayer.PathOf(tune)).ShouldNotBeNull($"{tune} is missing"));
    streams.Values.Select(MusicPlayer.TitleOf).Distinct().Count().ShouldBe(tunes.Length);
    foreach (var (tune, title) in ((string, string)[])[(EVENING, "Sleep on It"), (WINTER, "Happily Snowed In")]) {
      MusicPlayer.TitleOf(streams[tune]).ShouldBe(title);
      streams[tune].LoopMode.ShouldBe(AudioStreamWav.LoopModeEnum.Disabled, "It has an ending, and leaves room for the others");
      streams[tune].GetLength().ShouldBeInRange(60.0, 130.0);
    }
  }
}
