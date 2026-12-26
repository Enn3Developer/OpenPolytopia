namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Common;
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
    var tribes = Enum.GetValues<TribeType>();
    var tunes = Enum.GetValues<Mood>().SelectMany(mood => MusicPlayer.TunesFor(mood, _winterNight, tribes)).Distinct().ToArray();
    tunes.ShouldBe(Records.ALL.Select(record => record.Tune), ignoreOrder: true, "Whatever can be played is on the shelf, and the other way round");
    Records.ALL.Select(record => record.Title).ShouldBeUnique();
    tribes.Select(Records.TuneOf).ShouldBeUnique("Every tribe has a tune of its own");
    foreach (var record in Records.ALL) {
      var stream = ResourceLoader.Load<AudioStream>(MusicPlayer.PathOf(record.Tune)).ShouldNotBeNull($"{record.Tune} is missing");
      MusicPlayer.TitleOf(stream).ShouldBe(record.Title, "The label and the file have to agree");
      var isMoment = record.Tribe != null || record.Tune is EVENING or WINTER;
      if (!isMoment) continue;
      (stream is AudioStreamWav { LoopMode: not AudioStreamWav.LoopModeEnum.Disabled } or AudioStreamOggVorbis { Loop: true }).ShouldBeFalse($"{record.Title} has an ending, and leaves room for the others");
      stream.GetLength().ShouldBeInRange(60.0, 200.0, record.Title);
    }
  }

  /// <summary>Everybody brings their own music along, and whoever plays has theirs first.</summary>
  [Test]
  public void TestTribesBringTheirMusic() {
    var company = (TribeType[])[TribeType.Bardur, TribeType.Kickoo, TribeType.Zebasi];
    MusicPlayer.TunesFor(Mood.Match, _day, company).ShouldBe([.. MusicPlayer.TunesFor(Mood.Match, _day), "bear_with_me", "high_tide_low_stakes", "sunburn_season"]);
    MusicPlayer.TunesFor(Mood.War, _day, company).ShouldBe(MusicPlayer.TunesFor(Mood.War, _day), "A war sounds the same for everybody");

    var (band, before) = (MusicPlayer.Instance!, MusicPlayer.Instance!.Mood);
    var titles = new List<string>();
    void Write() => titles.Add(band.Title);
    void Hurry() {
      for (var i = 0; i < 2000 && band.IsProcessing(); i++) {
        band._Process(60.0);
        OS.DelayMsec(2);
      }
    }
    // Whoever wants silence gets it, also when a tune is already on its way.
    band.Play(Mood.Silence);
    band.Play(Mood.Menu);
    band.Play(Mood.Silence);
    Hurry();
    (band.Now, band.Title).ShouldBe((null, ""));
    band.TitleChanged += Write;
    try {
      At(_christmasEve, TableLight.LikeOutside, () => {
        band.Welcome([TribeType.Bardur, TribeType.Kickoo, TribeType.Bardur]);
        band.Company.ShouldBe([TribeType.Bardur, TribeType.Kickoo]);
        band.Play(Mood.Match);
        Hurry();
        titles[^1].ShouldBe("Bear With Me", "Not even snow comes before that");
        (band.Now!.Tribe, band.Title).ShouldBe((TribeType.Bardur, "Bear With Me"));
        band.Skip();
        Hurry();
        titles[^1].ShouldNotBe("Bear With Me");

        // At a shared computer it's the turn of the other one: the band doesn't begin anew.
        band.Welcome([TribeType.Kickoo, TribeType.Bardur]);
        band.Company[0].ShouldBe(TribeType.Kickoo);
        typeof(MusicPlayer).GetField("_opening", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(band).ShouldBeNull();
        band.Welcome([TribeType.Zebasi, TribeType.Bardur]);
        band.Skip();
        Hurry();
        titles[^1].ShouldBe("Sunburn Season", "This is another match");

        // There is only one record for a war, but somebody wants to hear something else.
        band.Play(Mood.War);
        Hurry();
        titles[^1].ShouldBe("Splinters");
        for (var i = 0; i < 6; i++) {
          var last = titles[^1];
          band.Skip();
          Hurry();
          titles[^1].ShouldNotBe(last);
          titles[^1].ShouldNotBeOneOf("Last Piece Standing", "Back in the Box");
        }
        band.Play(Mood.Match);

        // Whoever has asked for a record hears all of it, whatever happens on the board, unless it's the end.
        band.PutOn(Records.Find("sand_in_the_dice")!);
        Hurry();
        titles[^1].ShouldBe("Sand in the Dice");
        band.Play(Mood.War);
        band.Play(Mood.Match);
        Hurry();
        titles[^1].ShouldBe("Sand in the Dice");
        band.Play(Mood.Victory);
        Hurry();
        titles[^1].ShouldBe("Last Piece Standing");
      });
    }
    finally {
      band.TitleChanged -= Write;
      band.Welcome([]);
      band.Play(Mood.Silence);
      band.Play(before);
    }
  }

  [Test]
  public void TestWhatIsPutAwayStaysThere() {
    var settings = Settings.Instance!;
    var before = settings.PutAway;
    try {
      settings.PutAway = ["firewood", "splinters", "bear_with_me"];
      MusicPlayer.TunesFor(Mood.Match, _day, [TribeType.Bardur]).ShouldBe(["one_more_turn", "the_painted_sea"]);
      MusicPlayer.TunesFor(Mood.War).ShouldBeEmpty();
      settings.PutAway = [.. Records.ALL.Select(record => record.Tune)];
      new Playlist().Next(Mood.Match, _winterNight).ShouldBeNull("Some like it quiet");
    }
    finally { settings.PutAway = before; }
  }
}
