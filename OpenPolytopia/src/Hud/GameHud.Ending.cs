namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// The end of a match: who has won and the points of everybody, how they got there, and whatever is worth remembering. The new
/// medals come down on both sides of the window, where they are in nobody's way.
/// </summary>
public partial class GameHud {
  private const float ENDING_WIDTH = 792f, STANDINGS_WIDTH = 354f, STORY_HEIGHT = 232f;
  /// <summary>The head of who has won, and how much of it is above the window.</summary>
  private const float WINNER = 136f, WINNER_ABOVE = 86f;
  /// <summary>Their coat of arms, which leans against it.</summary>
  private const float ARMS = 66f;
  /// <summary>From the edges of the window to what is in it, and what is left for that.</summary>
  private const float INSIDE = 30f, INNER_WIDTH = ENDING_WIDTH - 76f;
  private const int AWARDS_GAP = 10;
  /// <summary>How far from the best score somebody can be, and still have come close.</summary>
  private const float CLOSE = 0.85f;
  /// <summary>When the first medal comes down, and how long the next one waits.</summary>
  private const float FIRST_MEDAL = 0.9f, NEXT_MEDAL = 1.05f;

  /// <summary>How large the place of a player is, so that as many as possible can be seen: up to how many there are, the head, the room around it and the letters.</summary>
  private readonly record struct RankSize(int Most, float Head, float Room, int Font);
  private static readonly RankSize[] _rankSizes = [new(2, 84f, 14f, 23), new(3, 51f, 11f, 20), new(4, 38f, 7.5f, 17), new(5, 32f, 5f, 17), new(int.MaxValue, 27f, 4f, 16)];
  private static readonly Dictionary<(float, bool), CarvedBox> _rankStyles = [];

  /// <summary>What is said to who hasn't won. Everybody has had a match like that.</summary>
  private static readonly string[] _nextTime = ["Next time", "Good fight", "Well played"];

  private Control _gameOverOverlay = null!;
  private Medallion _gameOverHead = null!;
  private TextureRect _gameOverArms = null!;
  private Label _gameOverTitle = null!, _gameOverSubtitle = null!, _versusLabel = null!;
  private VBoxContainer _gameOverLeaderboard = null!;
  private ScrollContainer _gameOverScroll = null!;
  private ScoreStrip _strip = null!;
  private HBoxContainer _awards = null!;
  private Button _rematchButton = null!, _shareButton = null!;
  private readonly List<MedalColumn> _medalColumns = [];

  private EndingPacket? _ending;
  private DailyPacket? _today;
  private bool _todayAlone;
  /// <summary>The match that the window tells about: if it's shown again, nothing happens twice.</summary>
  private ulong _endedGame;

  private Control BuildEnding() {
    _gameOverHead = new Medallion(WINNER, UiTheme.PaperShade);
    _gameOverHead.AddChild(_gameOverArms = Ui.Picture(Crests.Picture(default, UiTheme.PaperShade), ARMS, ARMS));
    (_gameOverArms.Position, _gameOverArms.Size) = (new Vector2(WINNER - (ARMS * 0.72f), WINNER - (ARMS * 1.02f)), new Vector2(ARMS, ARMS));
    _gameOverTitle = Ui.Text("", "Display", align: HorizontalAlignment.Center);
    _gameOverSubtitle = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
    _versusLabel = Ui.Text("", "Strong", align: HorizontalAlignment.Center);
    _gameOverLeaderboard = Ui.Column(5);
    _gameOverScroll = Ui.Scroll(_gameOverLeaderboard);
    _strip = new ScoreStrip { Visible = false }.Grow();
    _awards = Ui.Row(AWARDS_GAP);
    _awards.Alignment = BoxContainer.AlignmentMode.Center;
    var window = Ui.Panel("Modal", Ui.Column(14,
      Ui.Column(-7, Ui.Overhang(_gameOverHead, new Vector2(WINNER, WINNER - WINNER_ABOVE - INSIDE), new Vector2(0f, -WINNER_ABOVE - INSIDE)).Centered(), _gameOverTitle, Ui.Column(-1, _gameOverSubtitle, _versusLabel)),
      Ui.Row(18, _gameOverScroll, _strip),
      _awards,
      Ui.Row(12,
        _rematchButton = Ui.Button("Rematch", "PrimaryButton", () => OnRematchPressed?.Invoke()).Grow(),
        _shareButton = Ui.Button("Copy Result", "PrimaryButton", () => OnShareResultPressed?.Invoke(), tooltip: "As a picture").Grow(),
        Ui.Button("Watch Replay", "Button", () => OnWatchReplayPressed?.Invoke()).Grow(),
        Ui.Button("Back to Lobby", "Button", () => OnBackToLobbyPressed?.Invoke()).Grow())));
    window.CustomMinimumSize = new Vector2(ENDING_WIDTH, 0f);
    var stage = Ui.Stage(window, top: WINNER_ABOVE);
    AddChild(stage);
    stage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    stage.Resized += PlaceMedals;
    return stage;
  }

  public void ShowGameOver(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    ClearTheView();
    _lastState = state;
    if (_endedGame != state.GameId) TakeMedalsAway();
    _endedGame = state.GameId;

    var winner = state.GetPlayer(state.Winner);
    var (title, words) = Verdict(state, winner);
    // A long name makes the letters smaller, and not the window larger.
    _gameOverTitle.Fit(title, INNER_WIDTH, 60);
    _gameOverSubtitle.Fit(words, INNER_WIDTH, 18);
    ((Control)_gameOverHead.GetParent()).Visible = winner != null;
    if (winner != null) {
      var color = TechCatalog.ColorOf(winner.PlayerId, winner.Paint);
      (_gameOverHead.Disc, _gameOverHead.Portrait) = (color, PortraitStudio.Head(Edition.Of(winner), color));
      _gameOverArms.Texture = Crests.Picture(winner.Kit, color);
    }
    (_rematchButton.Visible, _shareButton.Visible) = (!IsToday && !state.IsSpectator, false);
    if (IsToday && _today != null) ShowDailyResult(_today, _todayAlone);
    ShowStandings(state);
    var isNew = !_gameOverOverlay.Visible;
    _gameOverOverlay.Visible = true;
    if (isNew) TellStory();
  }

  /// <summary>What else there is to say about a match that is over: it can come before the window, or after it.</summary>
  public void ShowEnding(EndingPacket ending) {
    ArgumentNullException.ThrowIfNull(ending);
    EnsureBuilt();
    if (_ending?.GameId == ending.GameId || (_lastState != null && _lastState.GameId != ending.GameId)) return;
    _ending = ending;
    if (_gameOverOverlay.Visible) TellStory();
  }

  /// <summary>How the match of the day went, compared to everybody else. It's played once: there is no rematch.</summary>
  /// <param name="today">The match, and the best of today.</param>
  /// <param name="alone">Whether there is nobody else to compare it to.</param>
  public void ShowDailyResult(DailyPacket today, bool alone = false) {
    ArgumentNullException.ThrowIfNull(today);
    if (!_built) return;
    (_today, _todayAlone) = (today, alone);
    (_rematchButton.Visible, _shareButton.Visible) = (false, today.MyPlace > 0);
    if (today.MyPlace == 0) return;
    var streak = today.Streak > 1 ? $", {today.Streak} days in a row" : "";
    _gameOverSubtitle.Fit(alone ? $"That was today's match{streak}. There is another one tomorrow." : today.HowMany == 1 ? $"You're the first one to finish today's match{streak}." : $"{LobbyScreen.Ordinal(today.MyPlace)} of {today.HowMany} in today's match{streak}.", INNER_WIDTH, 18);
  }

  /// <summary>What there is to show around once the match of the day is over.</summary>
  internal ResultCard.Result? Result => _today is { MyPlace: > 0 } today ? new ResultCard.Result(today, _todayAlone, _ending?.GameId == _endedGame ? _ending.Tale : null) : null;

  /// <summary>Around a computer everybody is looking: it's not about who happens to be sitting there. Who only watches has nothing to win.</summary>
  private (string Title, string Words) Verdict(ClientGameState state, GamePlayerData? winner) {
    if (winner == null) return ("Game over", "The match has ended.");
    // Teams win together.
    var name = winner.TeamId > 0 ? $"Team {winner.TeamId}" : PlayerDisplayName(winner);
    if (IsShared || state.IsSpectator || state.MyPlayer is not { } me) return ($"{name} wins", $"After {state.Turn} turns.");
    if (winner == me || state.AreTeammates(me.PlayerId, winner.PlayerId)) return ("Victory", winner.TeamId > 0 ? "Your team conquered the square." : "You conquered the square.");
    var words = $"{name} wins the match.";
    return me.Alive && me.Score > 0 && me.Score >= winner.Score * CLOSE ? ("So close", words) : (_nextTime[state.GameId % (ulong)_nextTime.Length], words);
  }

  // The points -------------------------------------------------------------------------------------------------------------------

  /// <summary>Whoever is looking: the player, or everybody around the computer.</summary>
  private List<uint> PeopleHere(ClientGameState state) =>
    IsShared ? [.. state.Players.Where(player => !player.IsBot).Select(player => player.PlayerId)] : state.IsSpectator || state.MyPlayerId == 0 ? [] : [state.MyPlayerId];

  private void ShowStandings(ClientGameState state) {
    Ui.Clear(_gameOverLeaderboard);
    var (ranked, here) = (SortedPlayers(state), PeopleHere(state));
    var size = _rankSizes.First(size => ranked.Count <= size.Most);
    _gameOverLeaderboard.AddThemeConstantOverride("separation", ranked.Count > 5 ? 4 : 6);
    Control? mine = null;
    for (var i = 0; i < ranked.Count; i++) {
      var row = BuildStanding(i + 1, ranked[i], here.Contains(ranked[i].PlayerId), size);
      _gameOverLeaderboard.AddChild(row);
      if (ranked[i].PlayerId == state.MyPlayerId) mine = row;
    }
    // When they don't all fit, the first one that everybody looks for is their own.
    if (mine is { } own && ranked.Count > 6) Callable.From(() => { if (IsInstanceValid(own) && own.GetParent() == _gameOverLeaderboard) _gameOverScroll.EnsureControlVisible(own); }).CallDeferred();
  }

  /// <summary>When it's over nobody is more out than anybody else: who went out, and when, can be seen in the story.</summary>
  private PanelContainer BuildStanding(int rank, GamePlayerData player, bool mine, RankSize size) {
    var color = TechCatalog.ColorOf(player.PlayerId, player.Paint);
    var place = Ui.Text($"{rank}", "Number", UiTheme.InkSoft, HorizontalAlignment.Center).Sized(size.Font + 1);
    place.CustomMinimumSize = new Vector2(size.Font + 7f, 0f);
    var name = Ui.Text(PlayerDisplayName(player), "Strong").Sized(size.Font).Grow();
    (name.ClipText, name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    var content = Ui.Row(9, place, new Medallion(size.Head, color, PortraitStudio.Head(Edition.Of(player), color)), name);
    if (player.TeamId > 0) content.AddChild(Ui.Pill($"T{player.TeamId}", BoardRenderer.TeamColor(player.TeamId)));
    if (player.IsBot) content.AddChild(Ui.Token("robot", 20f));
    content.AddChild(Ui.Text($"{player.Score}", "Number").Sized(size.Font + 2));
    var row = Ui.Panel("Inset", content);
    row.AddThemeStyleboxOverride("panel", RankStyle(size.Room, mine));
    row.TooltipText = Tell(player);
    return row;
  }

  /// <summary>What there is to know about a player when it's over: what they were, how it ended for them, and what came before it.</summary>
  private string Tell(GamePlayerData player) {
    var lines = new List<string> { $"{PlayerDisplayName(player)}, {TechCatalog.TribeName((TribeType)player.Tribe)}{(player.IsBot ? ", a bot" : "")}{(player.TeamId > 0 ? $", team {player.TeamId}" : "")}" };
    if (EndingOf(_lastState)?.Tale[player.PlayerId] is { OutAt: > 0 } tale) lines.Add(tale.Left ? $"Left on turn {tale.OutAt}" : $"Out on turn {tale.OutAt}");
    if (VersusOf(player) is { } versus && _lastState!.MyPlayer is { } me) lines.Add($"So far {(IsShared ? PlayerDisplayName(me) : "you've")} won {versus.Won}, and {PlayerDisplayName(player)} {versus.Lost}");
    return string.Join("\n", lines);
  }

  private static CarvedBox RankStyle(float room, bool mine) {
    if (_rankStyles.TryGetValue((room, mine), out var style)) return style;
    var face = mine ? Color.FromHtml("#FBDF9C") : UiTheme.PaperShade;
    return _rankStyles[(room, mine)] = new CarvedBox {
      Face = face, Light = face, Side = face, Cut = 9f, Bevel = 0f, Depth = 0f, ContentMarginLeft = 10f, ContentMarginRight = 13f, ContentMarginTop = room, ContentMarginBottom = room,
    };
  }

  // How it went --------------------------------------------------------------------------------------------------------------------

  private EndingPacket? EndingOf(ClientGameState? state) => state != null && _ending?.GameId == state.GameId ? _ending : null;
  private HeadToHead? VersusOf(GamePlayerData player) => player.IsBot || player.AccountId == 0 ? null : EndingOf(_lastState)?.Versus.Find(versus => versus.AccountId == player.AccountId && versus.Won + versus.Lost > 0);

  private void TellStory() {
    if (_lastState is not { } state || EndingOf(state) is not { } ending) {
      (_strip.Visible, _awards.Visible, _versusLabel.Visible) = (false, false, false);
      LayStory();
      return;
    }
    var here = PeopleHere(state);
    _strip.Show(ending.Tale, state.Players, here, state.Winner);
    _strip.Visible = _strip.HasStory;
    Ui.Clear(_awards);
    foreach (var award in Awards.Pick(ending.Tale, state.Players, state.Winner, here, state.GameId)) _awards.AddChild(AwardCard(award));
    _awards.Visible = _awards.GetChildCount() > 0;
    _versusLabel.Fit(TellVersus(state), INNER_WIDTH, 17);
    _versusLabel.Visible = _versusLabel.Text.Length > 0;
    ShowStandings(state);
    LayStory();
    LetMedalsDown(ending, state);
  }

  /// <summary>Next to the story there is less room for the points than without it.</summary>
  private void LayStory() {
    var count = _gameOverLeaderboard.GetChildCount();
    _gameOverScroll.SizeFlagsHorizontal = _strip.Visible ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill;
    var size = _rankSizes.First(size => count <= size.Most);
    var needed = (count * (size.Head + (size.Room * 2f))) + ((count - 1) * (count > 5 ? 4f : 6f));
    _gameOverScroll.CustomMinimumSize = new Vector2(STANDINGS_WIDTH, Mathf.Min(needed, STORY_HEIGHT));
    _strip.CustomMinimumSize = _strip.CustomMinimumSize with { Y = _strip.Visible ? Mathf.Clamp(needed, 190f, STORY_HEIGHT) : 0f };
  }

  private Control AwardCard(Award award) {
    var (title, who, why) = (Ui.Text(award.Title, "Caption").Sized(14), Ui.Text(award.Who, "Strong").Sized(17), Ui.Text(award.Why, "Caption", UiTheme.Ink).Sized(14));
    foreach (var line in (Label[])[title, who, why]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    why.Visible = award.Why.Length > 0;
    var lines = Ui.Column(-4, title, who, why).Grow();
    lines.Alignment = BoxContainer.AlignmentMode.Center;
    var card = Ui.Panel("Inset", Ui.Row(10, Ui.Token(award.Token, 46f, award.Player == 0 ? UiTheme.Sea : _lastState?.ColorOf(award.Player) ?? UiTheme.Sea), lines));
    card.CustomMinimumSize = new Vector2(Mathf.Floor((INNER_WIDTH - (AWARDS_GAP * (Awards.MOST - 1))) / Awards.MOST), 0f);
    card.AddThemeStyleboxOverride("panel", RankStyle(6f, false));
    card.TooltipText = $"{award.Title}\n{award.Who}, {award.Why}";
    return card;
  }

  /// <summary>How two people stand after this one, if it was between two people: "That makes 5 to 3 for Dario".</summary>
  private string TellVersus(ClientGameState state) {
    if (state.MyPlayer is not { } me || state.IsSpectator) return "";
    var others = state.Players.Where(player => !player.IsBot && player != me).ToList();
    // With more people around only one of them has a reason to count: whoever has just beaten the player.
    var other = others.Count == 1 ? others[0] : IsShared ? null : others.Find(player => player.PlayerId == state.Winner);
    if (other == null || VersusOf(other) is not { } versus) return "";
    var (mine, theirs) = (IsShared ? PlayerDisplayName(me) : "you", PlayerDisplayName(other));
    // Around a table with others it takes a name to know who it's about.
    var isAlone = state.Players.Count == 2;
    if (versus.Won == versus.Lost) return isAlone ? $"That makes {versus.Won} all." : $"That makes {versus.Won} all between {mine} and {theirs}.";
    var (leader, loser) = versus.Won > versus.Lost ? (mine, theirs) : (theirs, mine);
    return $"That makes {Math.Max(versus.Won, versus.Lost)} to {Math.Min(versus.Won, versus.Lost)} for {leader}{(isAlone ? "" : $", against {loser}")}.";
  }

  // Medals -------------------------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// The new ones, from the most ordinary to the rarest, which stay if there are too many. Around a computer people who have got
  /// the same one share it here, and have their own on their shelf.
  /// </summary>
  private List<HungMedal> NewMedals(EndingPacket ending, ClientGameState state) {
    string NameOf(MedalEntry entry) => PlayerDisplayName(state.Players.FirstOrDefault(player => player.AccountId == entry.AccountId));
    var medals = ending.Medals.GroupBy(entry => entry.Medal).OrderBy(same => same.Key)
      .Select(same => new HungMedal(MedalCatalog.Of(same.Key), IsShared ? LobbyScreen.List([.. same.Select(NameOf)]) : "")).ToList();
    var left = medals.Count - (2 * MedalColumn.MOST);
    if (left <= 0) return medals;
    medals.RemoveRange(0, left);
    medals[^1] = medals[^1] with { Note = $"And {left} more on {(IsShared ? "the shelves" : "your shelf")}" };
    return medals;
  }

  /// <summary>One at a time, first on the right and then on the left. Whoever is in a hurry finds them on their shelf.</summary>
  private void LetMedalsDown(EndingPacket ending, ClientGameState state) {
    TakeMedalsAway();
    var medals = NewMedals(ending, state);
    for (var side = 0; side < 2; side++) {
      var column = medals.Where((_, i) => i % 2 == side).ToList();
      if (column.Count == 0) continue;
      var hanging = new MedalColumn(column, FIRST_MEDAL + (side * NEXT_MEDAL), NEXT_MEDAL * 2f) { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorBottom = 1f };
      _gameOverOverlay.AddChild(hanging);
      _medalColumns.Add(hanging);
    }
    PlaceMedals();
  }

  /// <summary>In the middle of what is left on both sides of the window, but not too far away on a wide screen.</summary>
  private void PlaceMedals() {
    var middle = (ENDING_WIDTH * 0.5f) + Mathf.Clamp((_gameOverOverlay.Size.X - ENDING_WIDTH) * 0.25f, MedalColumn.WIDTH * 0.5f, MedalColumn.WIDTH * 0.75f);
    for (var side = 0; side < _medalColumns.Count; side++) {
      var (column, x) = (_medalColumns[side], side == 0 ? middle : -middle);
      (column.OffsetLeft, column.OffsetRight, column.OffsetTop, column.OffsetBottom) = (x - (MedalColumn.WIDTH * 0.5f), x + (MedalColumn.WIDTH * 0.5f), 0f, 0f);
    }
  }

  private void TakeMedalsAway() {
    foreach (var column in _medalColumns) column.QueueFree();
    _medalColumns.Clear();
  }
}
