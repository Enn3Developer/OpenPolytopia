namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What the player can do with the interface: choices, layers of a tile, windows, keys.</summary>
public class InterfaceTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11;
  private const uint ME = 1;
  private const uint ACCOUNT = 101;
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

  private static readonly Vector2I _capital = new(3, 3);
  private static readonly Vector2I _enemy = new(8, 8);

  // Settings and music -------------------------------------------------------------------------------------------

  [Test]
  public void TestVolumesReachTheBuses() {
    var settings = Settings.Instance.ShouldNotBeNull("The settings must always be in the tree");
    var (music, effects, muted) = (settings.Music, settings.Effects, settings.Muted);
    var changes = 0;
    void Count() => changes++;
    settings.Changed += Count;
    try {
      settings.Music = 1f;
      BusVolume("Music").ShouldBe(0f, 0.01f);
      settings.Music = 0.5f;
      BusVolume("Music").ShouldBeInRange(-13f, -11f);
      settings.Music = 0f;
      BusVolume("Music").ShouldBeLessThan(-60f);
      settings.Music = 7f;
      settings.Music.ShouldBe(1f);

      settings.Effects = 0.25f;
      BusVolume("Effects").ShouldBeInRange(-25f, -23f);
      settings.Muted = true;
      AudioServer.IsBusMute(AudioServer.GetBusIndex("Master")).ShouldBeTrue();
      settings.Muted = false;
      AudioServer.IsBusMute(AudioServer.GetBusIndex("Master")).ShouldBeFalse();
      changes.ShouldBe(7);
    }
    finally {
      settings.Changed -= Count;
      (settings.Music, settings.Effects, settings.Muted) = (music, effects, muted);
    }
  }

  private static float BusVolume(string bus) => AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(bus));

  [Test]
  public void TestSettingsWindowFollowsTheSettings() => WithHost(host => {
    var settings = Settings.Instance!;
    var (music, follow, light) = (settings.Music, settings.Follow, settings.Light);
    try {
      var window = new SettingsWindow();
      host.AddChild(window);
      window.Shown.ShouldBeFalse();
      window.Open();
      window.Shown.ShouldBeTrue();
      var slider = All<HSlider>(window).First();
      slider.Value = 0.3;
      settings.Music.ShouldBe(0.3f, 0.001f);
      settings.Music = 0.8f;
      slider.Value.ShouldBe(0.8, 0.001);
      All<CheckBox>(window).Single(box => box.Text.StartsWith("Follow", StringComparison.Ordinal)).ButtonPressed = !follow;
      settings.Follow.ShouldBe(!follow);

      var lights = All<OptionButton>(window).ShouldHaveSingleItem();
      Enumerable.Range(0, lights.ItemCount).Select(lights.GetItemText).ShouldBe(["Like outside", "Day", "Evening", "Night"]);
      foreach (var choice in Enum.GetValues<TableLight>()) {
        lights.EmitSignal(OptionButton.SignalName.ItemSelected, lights.GetItemIndex((int)choice));
        settings.Light.ShouldBe(choice);
        lights.GetSelectedId().ShouldBe((int)choice);
      }
      window.Close();
      settings.Music = 0.1f;
      slider.Value.ShouldBe(0.8, 0.001, "A closed window has nothing to follow");
    }
    finally {
      (settings.Music, settings.Follow, settings.Light) = (music, follow, light);
    }
  });

  [Test]
  public void TestEveryMoodHasTunesWithAName() {
    var titles = new HashSet<string>();
    foreach (var mood in Enum.GetValues<Mood>().Where(mood => mood != Mood.Silence)) {
      var tunes = MusicPlayer.TunesFor(mood);
      tunes.ShouldNotBeEmpty();
      foreach (var tune in tunes) {
        var stream = ResourceLoader.Load<AudioStream>(MusicPlayer.PathOf(tune)).ShouldNotBeNull($"{tune} is missing");
        var title = MusicPlayer.TitleOf(stream);
        title.ShouldNotBeEmpty();
        titles.Add(title).ShouldBeTrue($"Two tunes are called {title}");
      }
    }
  }

  [Test]
  public void TestTunesSayTheirOwnTitle() {
    var tune = new AudioStreamWav { ResourcePath = "res://not_there/rain_on_the_board.wav" };
    MusicPlayer.TitleOf(tune).ShouldBe("Rain On The Board");
    tune.Tags = new Godot.Collections.Dictionary { ["title"] = "Rain on the Board, Again" };
    MusicPlayer.TitleOf(tune).ShouldBe("Rain on the Board, Again");
  }

  [Test]
  public void TestSettingsWindowTellsWhatIsPlaying() => WithHost(host => {
    var band = MusicPlayer.Instance.ShouldNotBeNull();
    var fade = typeof(MusicPlayer).GetMethod("FadeTo", ANY)!;
    var window = new SettingsWindow();
    host.AddChild(window);
    try {
      window.Open();
      var tune = ResourceLoader.Load<AudioStream>(MusicPlayer.PathOf("splinters"));
      fade.Invoke(band, [tune]);
      var title = MusicPlayer.TitleOf(tune);
      band.Title.ShouldBe(title);
      All<Label>(window).ShouldContain(label => label.Text == title && label.Visible);
      fade.Invoke(band, [null]);
      band.Title.ShouldBeEmpty();
      All<Label>(window).ShouldNotContain(label => label.Text == title);
    }
    finally {
      fade.Invoke(band, [null]);
      window.Close();
    }
  });

  [Test]
  public void TestLighterGraphicsLeaveShadowsOut() => WithHost(host => {
    var settings = Settings.Instance!;
    var lighter = settings.Lighter;
    try {
      settings.Lighter = false;
      var board = new BoardRenderer();
      host.AddChild(board);
      var lamp = board.GetNode<DirectionalLight3D>("Stage/Lamp");
      lamp.ShadowEnabled.ShouldBeTrue();
      settings.Lighter = true;
      lamp.ShadowEnabled.ShouldBeFalse();
      TestScene.GetTree().Root.Msaa3D.ShouldBe(Viewport.Msaa.Disabled);
      settings.Lighter = false;
      lamp.ShadowEnabled.ShouldBeTrue();
      TestScene.GetTree().Root.Scaling3DScale.ShouldBe(1f);
    }
    finally {
      settings.Lighter = lighter;
    }
  });

  [Test]
  public void TestWarDrumsNeedMoreThanASkirmish() {
    var drums = new WarDrums();
    drums.Fight();
    drums.Fight();
    drums.War.ShouldBeFalse();
    drums.NewTurn();
    drums.Fight();
    drums.War.ShouldBeFalse("Old skirmishes are forgotten");
    drums.Fight();
    drums.Fight();
    drums.War.ShouldBeTrue();
    drums.NewTurn();
    drums.War.ShouldBeTrue("A war doesn't end with one quiet turn");
    drums.NewTurn();
    drums.War.ShouldBeFalse();
    drums.Fight(3);
    drums.War.ShouldBeTrue("Losing a city is enough");
    for (var i = 0; i < 20; i++) drums.Fight();
    for (var i = 0; i < 3; i++) drums.NewTurn();
    drums.War.ShouldBeFalse("Even the longest war ends in three quiet turns");
  }

  // Tribes ----------------------------------------------------------------------------------------------------------

  [Test]
  public void TestTribePicker() => WithHost(host => {
    var picker = new TribePicker();
    host.AddChild(picker);
    var picked = new List<TribeType>();
    picker.Picked += picked.Add;
    picker.Open(Enum.GetValues<TribeType>(), TribeType.Bardur, Colors.Blue, tribe => tribe == TribeType.Vengir ? "Clara" : null);
    picker.Shown.ShouldBeTrue();

    Button Card(string name) => All<Button>(picker).Single(card => All<Label>(card).Any(label => label.Text == name));
    Card("Vengir").Disabled.ShouldBeTrue();
    Card("Vengir").TooltipText.ShouldContain("Clara");
    All<Label>(picker).ShouldContain(label => label.Text.StartsWith("Starts with Hunting", StringComparison.Ordinal));
    Card("Quetzali").EmitSignal(Control.SignalName.MouseEntered);
    All<Label>(picker).ShouldContain(label => label.Text.StartsWith("Starts with Strategy, a Defender", StringComparison.Ordinal));

    // The die has no say about tribes that somebody else plays, and doesn't waste a throw on the one there is.
    var die = All<RollingDie>(picker).Single();
    for (var i = 0; i < 40; i++) {
      die.Throw();
      while (die.IsInTheAir) die.Advance(1f / 60f);
      var chosen = All<Button>(picker).Single(card => card.ThemeTypeVariation == "CardPrimaryButton");
      All<Label>(chosen).Single().Text.ShouldNotBeOneOf("Bardur", "Vengir");
    }

    Card("Bardur").EmitSignal(BaseButton.SignalName.Pressed);
    picker.Shown.ShouldBeFalse();
    picked.ShouldBeEmpty("It is the tribe the player already has");
    picker.Open(Enum.GetValues<TribeType>(), TribeType.Bardur, Colors.Blue, _ => null);
    Card("Xin-Xi").EmitSignal(BaseButton.SignalName.Pressed);
    picked.ShouldBe([TribeType.XinXi]);
  });

  [Test]
  public void TestRoomShowsTheTribeOfTheSeat() => WithHost(host => {
    var network = new NetworkNode { AutoConnect = false };
    host.AddChild(network);
    var lobbies = (List<LobbyData>)typeof(NetworkNode).GetField("_lobbies", ANY)!.GetValue(null)!;
    var account = typeof(NetworkNode).GetField("_accountId", ANY)!;
    var mine = Settings.Instance!.Tribe;
    try {
      account.SetValue(null, ACCOUNT);
      var room = new LobbyData { Id = 4, MaxPlayers = 3, WorldSize = 11 };
      room.Players.Add(new LobbyPlayerData { PlayerId = 7, Name = "Clara", Tribe = (uint)TribeType.Oumaji });
      room.Players.Add(new LobbyPlayerData { PlayerId = ACCOUNT, Name = "Alice", Tribe = (uint)TribeType.Hoodrick });
      lobbies.Add(room);

      var lobby = new Lobby();
      host.AddChild(lobby);
      All<Button>(lobby).Single(button => button.Text == "Go back").EmitSignal(BaseButton.SignalName.Pressed);
      bool Sits(string seat) => All<PanelContainer>(lobby).Any(panel => panel.IsVisibleInTree() && panel.TooltipText == seat);
      Sits("Alice, Hoodrick").ShouldBeTrue();

      // The answer of the server changes the seat.
      room.Players[1].Tribe = (uint)TribeType.Kickoo;
      Raise(network, "OnLobbiesChanged");
      Sits("Alice, Kickoo").ShouldBeTrue();

      // In a mirror match only the host has a choice.
      int Choices() => All<Button>(lobby).Count(button => button.IsVisibleInTree() && button.TooltipText == "Change tribe");
      Choices().ShouldBe(1);
      room.TribeDraftMode = 2;
      Raise(network, "OnLobbiesChanged");
      Choices().ShouldBe(0);
    }
    finally {
      lobbies.Clear();
      account.SetValue(null, 0u);
      Settings.Instance!.Tribe = mine;
    }
  });

  // The board ---------------------------------------------------------------------------------------------------------

  [Test]
  public void TestUnitAndCityOnTheSameTile() => WithHost(host => {
    var state = BuildState();
    var hud = new GameHud();
    host.AddChild(hud);
    var asked = 0;
    hud.OnLayerToggled += () => asked++;

    hud.RefreshState(state, _capital);
    Texts(hud).ShouldContain("Warrior");
    All<ActionCard>(hud).ShouldBeEmpty("A healthy unit in its own city has nothing special to do");

    hud.RefreshState(state, _capital, ground: true);
    Texts(hud).ShouldContain("Level 2");
    Texts(hud).ShouldContain("Move the unit to train another");
    var under = All<Button>(hud).Single(button => button.TooltipText.EndsWith("(click the tile again)", StringComparison.Ordinal));
    under.TooltipText.ShouldStartWith("Warrior");
    under.EmitSignal(BaseButton.SignalName.Pressed);
    asked.ShouldBe(1);
  });

  [Test]
  public void TestWhatWasMissedIsToldFromWhereItWasLeft() {
    var story = typeof(NetworkNode).GetField("_missed", ANY)!;
    GameStatePacket Left() {
      var then = BuildPacket();
      (then.Turn, then.CurrentPlayer) = (1, 2);
      return then;
    }
    MissedNews Missed(uint turn) {
      var missed = new MissedNews(77, 2);
      missed.Take(Left()).ShouldBeTrue();
      missed.Take(new ChatMessagePacket { GameId = 77, SenderId = 102, SenderName = "Bob", Text = "Too slow!" }).ShouldBeTrue();
      missed.Take(new TurnStartedPacket { GameId = 77, Turn = turn, PlayerId = 1, Update = new GameUpdate() }).ShouldBeTrue();
      missed.Take(BuildPacket()).ShouldBeFalse("That is how it is now");
      return missed;
    }
    try {
      story.SetValue(null, Missed(2));
      WithMatch(game => {
        var state = (ClientGameState)typeof(PolyGame).GetField("_state", ANY)!.GetValue(game)!;
        var hud = All<GameHud>(game).Single();
        void Wait(double seconds) => typeof(PolyGame).GetMethod("TellNews", ANY)!.Invoke(game, [seconds]);
        bool Away() => All<Label>(hud).Any(label => label.Text == "While you were away" && label.IsVisibleInTree());
        (state.Turn, state.CurrentPlayerId, Away()).ShouldBe((1u, 2u, true));
        Wait(0.9);
        Texts(hud).ShouldContain("Too slow!");
        state.Turn.ShouldBe(1u, "One thing at a time");
        for (var i = 0; i < 20; i++) Wait(0.2);
        (state.Turn, state.CurrentPlayerId, Away()).ShouldBe((BuildPacket().Turn, BuildPacket().CurrentPlayer, false));

        // The connection comes and goes: there is more to tell, and somebody who doesn't want to hear it.
        story.SetValue(null, Missed(3));
        typeof(PolyGame).GetMethod("OnGameState", ANY)!.Invoke(game, [BuildPacket()]);
        (state.Turn, Away()).ShouldBe((1u, true));
        All<Button>(hud).Single(button => button.TooltipText == "Go to how it is now (Space)").EmitSignal(BaseButton.SignalName.Pressed);
        (state.Turn, Away()).ShouldBe((BuildPacket().Turn, false));
      });
    }
    finally { story.SetValue(null, null); }
  }

  /// <summary>There are buttons on the right of the plaque that says whose turn it is, and names can have 32 letters.</summary>
  [Test, Timeout(40_000)]
  public async Task TestTheClockIsNeverBelowTheButtons() {
    using var eyes = new EyesClosed();
    var hud = new GameHud();
    TestScene.AddChild(hud);
    T Part<T>(string field) => (T)typeof(GameHud).GetField(field, ANY)!.GetValue(hud)!;
    try {
      foreach (var name in (string[])["Bob", "Master_Of_The_Meeple", "Grandmaster of All Wooden Meeples"]) {
        foreach (var (turns, mode, left) in ((uint, uint, long)[])[(0, 0, 45_000), (30, 0, 45_000), (30, 1, 90_000_000), (30, 1, 5_400_000)]) {
          var packet = BuildPacket();
          (packet.CurrentPlayer, packet.Turn, packet.MaxTurns) = (2, 12, turns);
          packet.Players.First(player => player.PlayerId == 2).Name = name;
          var state = new ClientGameState();
          state.LoadState(packet, 1);
          hud.RefreshState(state, null);
          hud.UpdateClock(mode, 2, left, true, false);
          for (var i = 0; i < 3; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
          var (plaque, buttons, words) = (Part<PanelContainer>("_turnPlaque").GetGlobalRect(), Part<Button>("_reactionButton").GetGlobalRect(), Part<Label>("_turnLabel"));
          plaque.End.X.ShouldBeLessThan(buttons.Position.X, $"{name}, {turns} turns, clock {left}");
          words.Text.ShouldStartWith(name[..Math.Min(name.Length, 8)]);
          words.Text.ShouldEndWith("'s turn");
          words.GetThemeFontSize("font_size").ShouldBeGreaterThanOrEqualTo(15);
        }
      }
      Part<Label>("_turnLabel").Text.ShouldContain("…");
    }
    finally { hud.QueueFree(); }
  }

  [Test]
  public void TestAnotherMatchCallsWithoutGettingInTheWay() => WithMatch(game => {
    void Call(string who) => typeof(PolyGame).GetMethod("OnCalledBack", ANY)!.Invoke(game, [new YourTurnPacket { GameId = 78, GameName = "Siege the Day", PlayerName = who }]);
    var hud = All<GameHud>(game).Single();
    Call("Dario");
    Texts(hud).ShouldContain("It's Dario's turn in Siege the Day");
    hud.IsModalOpen.ShouldBeFalse();
  });

  /// <summary>A whole match on the screen, as if a server had just sent it.</summary>
  private void WithMatch(Action<PolyGame> test) => WithMatchAsync(game => {
    test(game);
    return Task.CompletedTask;
  }).GetAwaiter().GetResult();

  /// <summary>The same for whoever has to wait for something: meanwhile nobody looks at it.</summary>
  private async Task WithMatchAsync(Func<PolyGame, Task> test) {
    var host = new Node3D();
    TestScene.AddChild(host);
    host.AddChild(new NetworkNode { AutoConnect = false });
    var active = typeof(NetworkNode).GetField("_activeGameState", ANY)!;
    var account = typeof(NetworkNode).GetField("_accountId", ANY)!;
    try {
      active.SetValue(null, BuildPacket());
      account.SetValue(null, ACCOUNT);
      var game = new PolyGame();
      host.AddChild(game);
      await test(game);
    }
    finally {
      active.SetValue(null, null);
      account.SetValue(null, 0u);
      host.QueueFree();
    }
  }

  /// <summary>
  /// The card of a unit covers half of its tile, and the board slides away below the pointer. Whoever clicks again wants to see the
  /// ground, and not to send the unit to whatever is there now.
  /// </summary>
  [Test, Timeout(60_000)]
  public async Task TestASecondClickMeansTheSameTile() {
    using var eyes = new EyesClosed();
    await WithMatchAsync(async game => {
      T Of<T>(string field) => (T)typeof(PolyGame).GetField(field, ANY)!.GetValue(game)!;
      var (camera, hud, screen) = (game.GetNode<IsometricCamera>("IsometricCamera"), game.GetNode<GameHud>("GameHud"), game.GetViewport().GetVisibleRect().Size);
      Task Until(Func<bool> done, string what) => FakeServer.UntilAsync(TestScene, done, what);
      Vector2 PlaceOf(Vector2I tile) => camera.Camera.UnprojectPosition(new Vector3(tile.X, 0.25f, tile.Y) * BoardRenderer.TILE_SIZE);
      Vector2I? Below(Vector2 spot) => (Vector2I?)typeof(IsometricCamera).GetMethod("PickTile", ANY)!.Invoke(camera, [spot]);
      void PointAt(Vector2 spot) => game.GetViewport().PushInput(new InputEventMouseMotion { Position = spot, GlobalPosition = spot }, true);
      void Click(Vector2 spot) {
        foreach (var down in (bool[])[true, false]) game.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = spot, GlobalPosition = spot }, true);
      }

      void Settle() {
        for (var i = 0; i < 40; i++) camera._Process(0.1);
      }

      // Where will the card be? Then the capital goes there, with its middle just below the edge.
      hud.RefreshState(Of<ClientGameState>("_state"), _capital);
      for (var i = 0; i < 3; i++) await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame);
      var card = hud.Opened().First();
      hud.RefreshState(Of<ClientGameState>("_state"), null);
      typeof(IsometricCamera).GetField("_targetSize", ANY)!.SetValue(camera, 5f);
      camera.FocusOnTile(_capital, instant: true);
      Settle();
      typeof(IsometricCamera).GetMethod("PanByScreenVector", ANY)!.Invoke(camera, [PlaceOf(_capital) - new Vector2(card.GetCenter().X, card.Position.Y + 6f)]);
      Settle();
      PlaceOf(_capital).DistanceTo(new Vector2(card.GetCenter().X, card.Position.Y + 6f)).ShouldBeLessThan(2f, "The board is too small to go there");
      var spot = PlaceOf(_capital) - new Vector2(0f, 20f);
      Below(spot).ShouldBe(_capital);

      // Whoever moves on at once is already aiming at something: that stays where it is.
      Click(spot);
      Of<Vector2I?>("_selectedTile").ShouldBe(_capital);
      PointAt(spot - new Vector2(40f, 60f));
      Of<ulong>("_clickedAt").ShouldBe(0ul);
      PointAt(spot);
      Click(spot);
      Click(spot);
      Of<Vector2I?>("_selectedTile").ShouldBeNull();

      Click(spot);
      Of<HashSet<Vector2I>>("_reachableTiles").Count.ShouldBe(8);
      await Until(() => Of<bool>("_hasSlid"), "The board never slides");
      Settle();
      var under = Below(spot).ShouldNotBeNull();
      Of<HashSet<Vector2I>>("_reachableTiles").ShouldContain(under, "It would be an order: this test looks at the wrong place");
      PointAt(spot + new Vector2(2f, 1f));
      Of<Vector2I?>("_hoveredTile").ShouldBe(_capital, "A hand that rests on the mouse isn't pointing at anything else");
      Click(spot);
      (Of<Vector2I?>("_selectedTile"), Of<bool>("_looksAtGround"), Of<ulong>("_orderedAt")).ShouldBe((_capital, true, 0ul));

      // Away and back again: now it's really about the other one.
      PointAt(spot - new Vector2(0f, 90f));
      Of<bool>("_hasSlid").ShouldBeFalse();
      PointAt(spot);
      Of<Vector2I?>("_hoveredTile").ShouldBe(under);
      Click(spot);
      Of<Vector2I?>("_selectedTile").ShouldBe(under);

      // Fingers touch something else without going there first.
      typeof(PolyGame).GetField("_hasSlid", ANY)!.SetValue(game, true);
      var touched = Below(spot - new Vector2(0f, 90f)).ShouldNotBeNull();
      Click(spot - new Vector2(0f, 90f));
      (Of<Vector2I?>("_selectedTile"), touched == under).ShouldBe((touched, false));
    });
  }

  [Test]
  public void TestClicksGoThroughTheLayersOfATile() => WithMatch(game => {
    var click = typeof(PolyGame).GetMethod("HandleTileClicked", ANY)!;
    (Vector2I? Tile, bool Ground, int Moves) Selection() => (
      (Vector2I?)typeof(PolyGame).GetField("_selectedTile", ANY)!.GetValue(game),
      (bool)typeof(PolyGame).GetField("_looksAtGround", ANY)!.GetValue(game)!,
      ((HashSet<Vector2I>)typeof(PolyGame).GetField("_reachableTiles", ANY)!.GetValue(game)!).Count);

    click.Invoke(game, [_capital]);
    Selection().ShouldBe((_capital, false, 8));
    click.Invoke(game, [_capital]);
    Selection().ShouldBe((_capital, true, 0));
    click.Invoke(game, [_capital]);
    Selection().ShouldBe((null, false, 0));

    // Without a unit there is only one layer.
    click.Invoke(game, [new Vector2I(0, 6)]);
    Selection().ShouldBe((new Vector2I(0, 6), false, 0));
    click.Invoke(game, [new Vector2I(0, 6)]);
    Selection().Tile.ShouldBeNull();
  });

  [Test]
  public void TestNotebookAndMapOnTheTableOpenTheirPanels() => WithMatch(game => {
    var (hud, table) = (game.GetNode<GameHud>("GameHud"), game.GetNode<BoardRenderer>("BoardRenderer").Things);
    var (notebook, scroll) = (All<Notebook>(table).Single(), All<Scroll>(table).Single());
    (bool Log, bool Map) Open() => (((Control)typeof(GameHud).GetField("_activityPanel", ANY)!.GetValue(hud)!).Visible, ((Control)typeof(GameHud).GetField("_mapPanel", ANY)!.GetValue(hud)!).Visible);

    Open().ShouldBe((false, false));
    notebook.Poke();
    (Open(), notebook.IsOpen).ShouldBe(((true, false), true));
    // Only one panel at a time, and the notebook follows them however they are closed.
    scroll.Poke();
    (Open(), notebook.IsOpen).ShouldBe(((false, true), false));
    notebook.Poke();
    hud.CloseSidePanel().ShouldBeTrue();
    (Open(), notebook.IsOpen).ShouldBe(((false, false), false));
    All<Button>(hud).Single(button => button.Text == "What happened").ButtonPressed = true;
    notebook.IsOpen.ShouldBeTrue("The menu opens it as well");
  });

  [Test]
  public void TestResultsWaitForTheEndOnTheBoard() => WithMatch(game => {
    var hud = game.GetNode<GameHud>("GameHud");
    bool AreShown() => ((Control)typeof(GameHud).GetField("_gameOverOverlay", ANY)!.GetValue(hud)!).Visible;
    Timer? Curtain() => (Timer?)typeof(PolyGame).GetField("_curtain", ANY)!.GetValue(game);
    void End(uint winner) => typeof(PolyGame).GetMethod("OnGameOver", ANY)!.Invoke(game, [new GameOverPacket { GameId = 77, Winner = winner, Players = BuildPacket().Players }]);
    void Click() => game._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });

    hud.ToggleMinimap();
    End(ME);
    AreShown().ShouldBeFalse("The board has something to say first");
    ((Control)typeof(GameHud).GetField("_mapPanel", ANY)!.GetValue(hud)!).Visible.ShouldBeFalse("Nothing covers it");
    var curtain = Curtain().ShouldNotBeNull();
    curtain.WaitTime.ShouldBeInRange(1.5, 6.0);
    Click();
    AreShown().ShouldBeFalse("The last order was a click too");
    // Whoever has seen enough goes on.
    curtain.WaitTime += 2.0;
    Click();
    (AreShown(), Curtain()).ShouldBe((true, null));

    hud.GetType().GetField("_gameOverOverlay", ANY)!.GetValue(hud).ShouldBeAssignableTo<Control>()!.Visible = false;
    End(ME);
    Curtain().ShouldNotBeNull().EmitSignal(Timer.SignalName.Timeout);
    AreShown().ShouldBeTrue("Or waits until the end");
  });

  [Test]
  public void TestOnlyYourOwnCitiesTellHowManyUnitsTheyHave() => WithHost(host => {
    var state = BuildState();
    var hud = new GameHud();
    host.AddChild(hud);
    bool TellsUnits(Vector2I city) {
      hud.RefreshState(state, city, ground: true);
      return All<Label>(hud).Any(label => label.IsVisibleInTree() && label.Text.EndsWith(" units", StringComparison.Ordinal));
    }
    TellsUnits(_capital).ShouldBeTrue();
    TellsUnits(_enemy).ShouldBeFalse();
    state.ApplyGameOver(new GameOverPacket { GameId = 77, Winner = ME, Players = [.. state.Players] });
    TellsUnits(_enemy).ShouldBeFalse("The board isn't sent again at the end");
  });

  [Test]
  public void TestSelectedCityShowsItsLand() => WithHost(host => {
    var state = BuildState();
    var board = new BoardRenderer();
    host.AddChild(board);
    board.RenderFull(state);
    int Marks() => board.GetNode("Highlights").GetChildCount();

    board.UpdateHighlights(state, _capital, [], []);
    var plain = Marks();
    board.UpdateHighlights(state, _capital, [], [], selectedCity: 1);
    // Three tiles on each side, and four corners.
    (Marks() - plain).ShouldBeGreaterThanOrEqualTo(12 + 4);
    board.UpdateHighlights(state, null, [], []);
    Marks().ShouldBe(0);
  });

  [Test]
  public void TestMonumentsPanelTellsTheProgress() => WithHost(host => {
    var state = BuildState(me => {
      me.Kills = 7;
      me.MonumentsReady = Monuments.Bit(Wonder.ParkOfFortune);
    });
    var hud = new GameHud();
    host.AddChild(hud);
    hud.RefreshState(state, null);
    All<Button>(hud).Single(button => button.Text == "Monuments").ButtonPressed = true;

    var texts = Texts(hud);
    texts.ShouldContain("7 / 10");
    texts.ShouldContain("It needs Meditation");
    texts.IndexOf("Park of Fortune").ShouldBeLessThan(texts.IndexOf("Gate of Power"), "What can be built comes first");
    texts.IndexOf("Gate of Power").ShouldBeLessThan(texts.IndexOf("Altar of Peace"), "Then the closest");
    hud.CloseSidePanel().ShouldBeTrue();
  });

  [Test]
  public void TestPurseExplainsTheIncome() => WithHost(host => {
    var hud = new GameHud();
    host.AddChild(hud);
    hud.RefreshState(BuildState(), null);
    All<PanelContainer>(hud).ShouldContain(panel => panel.TooltipText.StartsWith("Coins every turn\nCities: +", StringComparison.Ordinal));
  });

  // Pieces --------------------------------------------------------------------------------------------------------------

  private static ClientGameState BuildState(Action<GamePlayerData>? change = null) {
    var state = new ClientGameState();
    state.LoadState(BuildPacket(change), ACCOUNT);
    return state;
  }

  /// <summary>A field with the capitals of two players, each with a warrior in it.</summary>
  private static GameStatePacket BuildPacket(Action<GamePlayerData>? change = null) {
    var grid = new Grid(SIZE);
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field) { Biome = TribeType.Imperius };
    foreach (var (at, player) in ((Vector2I, int)[])[(_capital, 1), (_enemy, 2)]) {
      for (var y = -1; y <= 1; y++) {
        for (var x = -1; x <= 1; x++) grid[at + new Vector2I(x, y)] = new Tile(TileKind.Field) { Biome = TribeType.Imperius, Owner = player, City = player };
      }
      var city = new Tile(TileKind.Village) { Biome = TribeType.Imperius, Owner = player, City = player, Modifier = (int)VillageTileModifier.City };
      city.SetCustomData(new CityData { Owner = player, Level = 2, Capital = true, Troops = 1 });
      grid[at] = city;
      troops.SpawnTroop(at, (uint)player, (uint)player, TroopType.Warrior);
      troops.ModifyTroop(at, (ref TroopData troop) => (troop.Moved, troop.Attacked) = (false, false));
    }

    var me = new GamePlayerData { PlayerId = ME, AccountId = ACCOUNT, Name = "Alice", Tribe = (uint)TribeType.Imperius, Stars = 20, Alive = true, ResearchedTechs = ["organization"] };
    change?.Invoke(me);
    var cells = SIZE * SIZE;
    var (tiles, pieces) = (new ulong[cells], new uint[cells]);
    for (var i = 0u; i < cells; i++) (tiles[i], pieces[i]) = (grid[i].Raw, troops[i].Raw);
    return new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 77, WorldSize = SIZE, Turn = 5, CurrentPlayer = ME, Tiles = tiles, Troops = pieces,
      Players = [me, new GamePlayerData { PlayerId = 2, AccountId = 102, Name = "Bob", Tribe = (uint)TribeType.Bardur, Stars = 5, Alive = true, ResearchedTechs = ["hunting"] }],
    };
  }

  private void WithHost(Action<Node> test) {
    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      test(host);
    }
    finally {
      host.QueueFree();
    }
  }

  private static void Raise(NetworkNode network, string name) => ((Action?)typeof(NetworkNode).GetField(name, ANY)!.GetValue(network))?.Invoke();

  private static List<string> Texts(Node root) => [.. All<Label>(root).Where(label => label.IsVisibleInTree()).Select(label => label.Text)];

  private static List<T> All<T>(Node root) where T : Node {
    var found = new List<T>();
    void Look(Node node) {
      if (node is T match) found.Add(match);
      foreach (var child in node.GetChildren()) Look(child);
    }
    Look(root);
    return found;
  }
}
