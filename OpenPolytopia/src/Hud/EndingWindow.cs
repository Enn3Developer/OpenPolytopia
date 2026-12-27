namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The end of a match: who has won and the points of everybody, how they got there, and whatever is worth remembering. The new
/// medals come down on both sides of the window, where they are in nobody's way.
/// </summary>
internal sealed partial class EndingWindow : Control {
  private const float WIDTH = 792f, STANDINGS_WIDTH = 354f, STORY_HEIGHT = 232f, SHORTEST_STORY = 190f;
  /// <summary>The head of who has won, and how much of it is above the window.</summary>
  private const float WINNER = 136f, WINNER_ABOVE = 86f;
  /// <summary>Their coat of arms, which leans against it.</summary>
  private const float ARMS = 66f;
  /// <summary>From the edges of the window to what is in it, and what is left for that.</summary>
  private const float INSIDE = 30f, INNER_WIDTH = WIDTH - 76f;
  private const int AWARDS_GAP = 10, TITLE = 60, WORDS = 18, VERSUS = 17;
  /// <summary>How far from the best score somebody can be, and still have come close.</summary>
  private const float CLOSE = 0.85f;
  /// <summary>When the first medal comes down, and how long the next one waits.</summary>
  private const float FIRST_MEDAL = 0.9f, NEXT_MEDAL = 1.05f;

  /// <summary>How large the place of a player is, so that as many as possible can be seen: up to how many there are, the head, the room around it and the letters.</summary>
  private readonly record struct RankSize(int Most, float Head, float Room, int Font) {
    private static readonly RankSize[] _all = [new(2, 84f, 14f, 23), new(3, 51f, 11f, 20), new(4, 38f, 7.5f, 17), new(5, 32f, 5f, 17), new(int.MaxValue, 27f, 4f, 16)];

    public static RankSize For(int players) => _all.First(size => players <= size.Most);
    public static int GapFor(int players) => players > 5 ? 4 : 6;
  }

  private static readonly Dictionary<(float, bool), CarvedBox> _rankStyles = [];
  /// <summary>What is said to who hasn't won. Everybody has had a match like that.</summary>
  private static readonly string[] _nextTime = ["Next time", "Good fight", "Well played"];

  private readonly Medallion _head = new(WINNER, UiTheme.PaperShade);
  private readonly TextureRect _arms = Ui.Picture(Crests.Picture(default, UiTheme.PaperShade), ARMS, ARMS);
  private readonly ScrollContainer _scroll;
  private readonly Button _rematch, _share;
  private readonly Control _stage;

  private ClientGameState? _state;
  private EndingPacket? _ending;
  private DailyPacket? _today;
  private bool _isAloneToday;
  /// <summary>The match that the window tells about: if it's shown again, nothing happens twice.</summary>
  private ulong _endedGame;

  public event Action? RematchPressed, SharePressed, ReplayPressed, LobbyPressed;

  /// <summary>Whether it's the match of the day.</summary>
  public bool IsToday { get; set; }
  /// <summary>Whether several people are playing at this computer.</summary>
  public bool IsShared { get; set; }

  internal Label Title { get; } = Ui.Text("", "Display", align: HorizontalAlignment.Center);
  internal Label Subtitle { get; } = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
  internal Label Versus { get; } = Ui.Text("", "Strong", align: HorizontalAlignment.Center);
  internal VBoxContainer Standings { get; } = Ui.Column(5);
  internal ScoreStrip Strip { get; } = new ScoreStrip { Visible = false }.Grow();
  internal HBoxContainer Prizes { get; } = Ui.Row(AWARDS_GAP);
  internal List<MedalColumn> Medals { get; } = [];

  public EndingWindow() {
    (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
    _head.AddChild(_arms);
    (_arms.Position, _arms.Size) = (new Vector2(WINNER - (ARMS * 0.72f), WINNER - (ARMS * 1.02f)), new Vector2(ARMS, ARMS));
    _scroll = Ui.Scroll(Standings);
    Prizes.Alignment = BoxContainer.AlignmentMode.Center;
    var window = Ui.Panel("Modal", Ui.Column(14,
      Ui.Column(-7, Ui.Overhang(_head, new Vector2(WINNER, WINNER - WINNER_ABOVE - INSIDE), new Vector2(0f, -WINNER_ABOVE - INSIDE)).Centered(), Title, Ui.Column(-1, Subtitle, Versus)),
      Ui.Row(18, _scroll, Strip),
      Prizes,
      Ui.Row(12,
        _rematch = Ui.Button("Rematch", "PrimaryButton", () => RematchPressed?.Invoke()).Grow(),
        _share = Ui.Button("Copy Result", "PrimaryButton", () => SharePressed?.Invoke(), tooltip: "As a picture").Grow(),
        Ui.Button("Watch Replay", "Button", () => ReplayPressed?.Invoke()).Grow(),
        Ui.Button("Back to Lobby", "Button", () => LobbyPressed?.Invoke()).Grow())));
    window.CustomMinimumSize = new Vector2(WIDTH, 0f);
    _stage = this.Cover(Ui.Stage(window, top: WINNER_ABOVE));
    _stage.Visible = true;
    _stage.Resized += PlaceMedals;
  }

  public void Show(ClientGameState state) {
    _state = state;
    if (_endedGame != state.GameId) TakeMedalsAway();
    _endedGame = state.GameId;

    var winner = state.GetPlayer(state.Winner);
    var (title, words) = Verdict(state, winner);
    // A long name makes the letters smaller, and not the window larger.
    Title.Fit(title, INNER_WIDTH, TITLE);
    Subtitle.Fit(words, INNER_WIDTH, WORDS);
    ((Control)_head.GetParent()).Visible = winner != null;
    if (winner != null) {
      var color = TechCatalog.ColorOf(winner.PlayerId, winner.Paint);
      (_head.Disc, _head.Portrait) = (color, PortraitStudio.Head(Edition.Of(winner), color));
      _arms.Texture = Crests.Picture(winner.Kit, color);
    }
    (_rematch.Visible, _share.Visible) = (!IsToday && !state.IsSpectator, false);
    if (IsToday && _today != null) Tell(_today, _isAloneToday);
    ShowStandings(state);
    var isNew = !Visible;
    Visible = true;
    if (isNew) TellStory();
  }

  /// <summary>What else there is to say about a match that is over: it can come before the window, or after it.</summary>
  /// <param name="ending">What the server remembers.</param>
  /// <param name="match">The match on the board, or 0 if there is none.</param>
  public void Tell(EndingPacket ending, ulong match) {
    if (_ending?.GameId == ending.GameId || (match != 0 && match != ending.GameId)) return;
    _ending = ending;
    if (Visible) TellStory();
  }

  /// <summary>How the match of the day went, compared to everybody else. It's played once: there is no rematch.</summary>
  /// <param name="today">The match, and the best of today.</param>
  /// <param name="isAlone">Whether there is nobody else to compare it to.</param>
  public void Tell(DailyPacket today, bool isAlone) {
    (_today, _isAloneToday) = (today, isAlone);
    (_rematch.Visible, _share.Visible) = (false, today.MyPlace > 0);
    if (today.MyPlace == 0) return;
    var streak = today.Streak > 1 ? $", {today.Streak} days in a row" : "";
    Subtitle.Fit(isAlone ? $"That was today's match{streak}. There is another one tomorrow."
      : today.HowMany == 1 ? $"You're the first one to finish today's match{streak}."
      : $"{LobbyScreen.Ordinal(today.MyPlace)} of {today.HowMany} in today's match{streak}.", INNER_WIDTH, WORDS);
  }

  /// <summary>What there is to show around once the match of the day is over.</summary>
  public ResultCard.Result? Result => _today is { MyPlace: > 0 } today ? new ResultCard.Result(today, _isAloneToday, _ending?.GameId == _endedGame ? _ending.Tale : null) : null;

  /// <summary>Around a computer everybody is looking: it's not about who happens to be sitting there. Who only watches has nothing to win.</summary>
  private (string Title, string Words) Verdict(ClientGameState state, GamePlayerData? winner) {
    if (winner == null) return ("Game over", "The match has ended.");
    // Teams win together.
    var name = winner.TeamId > 0 ? $"Team {winner.TeamId}" : People.NameOf(winner);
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
    Ui.Clear(Standings);
    var (ranked, here) = (People.Ranked(state), PeopleHere(state));
    var size = RankSize.For(ranked.Count);
    Standings.AddThemeConstantOverride("separation", RankSize.GapFor(ranked.Count));
    Control? mine = null;
    for (var i = 0; i < ranked.Count; i++) {
      var row = Standing(i + 1, ranked[i], here.Contains(ranked[i].PlayerId), size);
      Standings.AddChild(row);
      if (ranked[i].PlayerId == state.MyPlayerId) mine = row;
    }
    // When they don't all fit, the first one that everybody looks for is their own.
    if (mine is { } own && ranked.Count > 6) Callable.From(() => { if (IsInstanceValid(own) && own.GetParent() == Standings) _scroll.EnsureControlVisible(own); }).CallDeferred();
  }

  /// <summary>When it's over nobody is more out than anybody else: who went out, and when, can be seen in the story.</summary>
  private PanelContainer Standing(int rank, GamePlayerData player, bool isMine, RankSize size) {
    var color = TechCatalog.ColorOf(player.PlayerId, player.Paint);
    var place = Ui.Text($"{rank}", "Number", UiTheme.InkSoft, HorizontalAlignment.Center).Sized(size.Font + 1);
    place.CustomMinimumSize = new Vector2(size.Font + 7f, 0f);
    var name = Ui.Text(People.NameOf(player), "Strong").Sized(size.Font).Grow();
    (name.ClipText, name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    var content = Ui.Row(9, place, new Medallion(size.Head, color, PortraitStudio.Head(Edition.Of(player), color)), name);
    if (player.TeamId > 0) content.AddChild(Ui.Pill($"T{player.TeamId}", BoardRenderer.TeamColor(player.TeamId)));
    if (player.IsBot) content.AddChild(Ui.Token("robot", 20f));
    content.AddChild(Ui.Text($"{player.Score}", "Number").Sized(size.Font + 2));
    var row = Ui.Panel("Inset", content);
    row.AddThemeStyleboxOverride("panel", RankStyle(size.Room, isMine));
    row.TooltipText = Describe(player);
    return row;
  }

  /// <summary>What there is to know about a player when it's over: what they were, how it ended for them, and what came before it.</summary>
  private string Describe(GamePlayerData player) {
    var name = People.NameOf(player);
    var lines = new List<string> { $"{name}, {TechCatalog.TribeName((TribeType)player.Tribe)}{(player.IsBot ? ", a bot" : "")}{(player.TeamId > 0 ? $", team {player.TeamId}" : "")}" };
    if (Ending?.Tale[player.PlayerId] is { OutAt: > 0 } tale) lines.Add(tale.Left ? $"Left on turn {tale.OutAt}" : $"Out on turn {tale.OutAt}");
    if (VersusOf(player) is { } versus && _state?.MyPlayer is { } me) lines.Add($"So far {(IsShared ? People.NameOf(me) : "you've")} won {versus.Won}, and {name} {versus.Lost}");
    return string.Join("\n", lines);
  }

  private static CarvedBox RankStyle(float room, bool isMine) {
    if (_rankStyles.TryGetValue((room, isMine), out var style)) return style;
    var face = isMine ? Color.FromHtml("#FBDF9C") : UiTheme.PaperShade;
    return _rankStyles[(room, isMine)] = new CarvedBox {
      Face = face, Light = face, Side = face, Cut = 9f, Bevel = 0f, Depth = 0f, ContentMarginLeft = 10f, ContentMarginRight = 13f, ContentMarginTop = room, ContentMarginBottom = room,
    };
  }

  // How it went --------------------------------------------------------------------------------------------------------------------

  /// <summary>What the server remembers of the match in the window, if it has said it already.</summary>
  private EndingPacket? Ending => _state != null && _ending?.GameId == _state.GameId ? _ending : null;
  private HeadToHead? VersusOf(GamePlayerData player) =>
    player.IsBot || player.AccountId == 0 ? null : Ending?.Versus.Find(versus => versus.AccountId == player.AccountId && versus.Won + versus.Lost > 0);

  private void TellStory() {
    if (_state is not { } state || Ending is not { } ending) {
      (Strip.Visible, Prizes.Visible, Versus.Visible) = (false, false, false);
      LayStory();
      return;
    }
    var here = PeopleHere(state);
    Strip.Show(ending.Tale, state.Players, here, state.Winner);
    Strip.Visible = Strip.HasStory;
    Ui.Clear(Prizes);
    foreach (var award in Awards.Pick(ending.Tale, state.Players, state.Winner, here, state.GameId)) Prizes.AddChild(Card(state, award));
    Prizes.Visible = Prizes.GetChildCount() > 0;
    Versus.Fit(DescribeVersus(state), INNER_WIDTH, VERSUS);
    Versus.Visible = Versus.Text.Length > 0;
    ShowStandings(state);
    LayStory();
    LetMedalsDown(ending, state);
  }

  /// <summary>Next to the story there is less room for the points than without it.</summary>
  private void LayStory() {
    var count = Standings.GetChildCount();
    var size = RankSize.For(count);
    var needed = (count * (size.Head + (size.Room * 2f))) + ((count - 1) * RankSize.GapFor(count));
    _scroll.SizeFlagsHorizontal = Strip.Visible ? SizeFlags.Fill : SizeFlags.ExpandFill;
    _scroll.CustomMinimumSize = new Vector2(STANDINGS_WIDTH, Mathf.Min(needed, STORY_HEIGHT));
    Strip.CustomMinimumSize = Strip.CustomMinimumSize with { Y = Strip.Visible ? Mathf.Clamp(needed, SHORTEST_STORY, STORY_HEIGHT) : 0f };
  }

  private static PanelContainer Card(ClientGameState state, Award award) {
    var (title, who, why) = (Ui.Text(award.Title, "Caption").Sized(14), Ui.Text(award.Who, "Strong").Sized(17), Ui.Text(award.Why, "Caption", UiTheme.Ink).Sized(14));
    foreach (var line in (Label[])[title, who, why]) (line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    why.Visible = award.Why.Length > 0;
    var lines = Ui.Column(-4, title, who, why).Grow();
    lines.Alignment = BoxContainer.AlignmentMode.Center;
    var card = Ui.Panel("Inset", Ui.Row(10, Ui.Token(award.Token, 46f, award.Player == 0 ? UiTheme.Sea : state.ColorOf(award.Player)), lines));
    card.CustomMinimumSize = new Vector2(Mathf.Floor((INNER_WIDTH - (AWARDS_GAP * (Awards.MOST - 1))) / Awards.MOST), 0f);
    card.AddThemeStyleboxOverride("panel", RankStyle(6f, false));
    card.TooltipText = $"{award.Title}\n{award.Who}, {award.Why}";
    return card;
  }

  /// <summary>How two people stand after this one, if it was between two people: "That makes 5 to 3 for Dario".</summary>
  private string DescribeVersus(ClientGameState state) {
    if (state.MyPlayer is not { } me || state.IsSpectator) return "";
    var others = state.Players.Where(player => !player.IsBot && player != me).ToList();
    // With more people around only one of them has a reason to count: whoever has just beaten the player.
    var other = others.Count == 1 ? others[0] : IsShared ? null : others.Find(player => player.PlayerId == state.Winner);
    if (other == null || VersusOf(other) is not { } versus) return "";
    var (mine, theirs) = (IsShared ? People.NameOf(me) : "you", People.NameOf(other));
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
  internal List<HungMedal> NewMedals(EndingPacket ending, ClientGameState state) {
    string NameOf(MedalEntry entry) => People.NameOf(state.Players.FirstOrDefault(player => player.AccountId == entry.AccountId));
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
      _stage.AddChild(hanging);
      Medals.Add(hanging);
    }
    PlaceMedals();
  }

  /// <summary>In the middle of what is left on both sides of the window, but not too far away on a wide screen.</summary>
  private void PlaceMedals() {
    var middle = (WIDTH * 0.5f) + Mathf.Clamp((_stage.Size.X - WIDTH) * 0.25f, MedalColumn.WIDTH * 0.5f, MedalColumn.WIDTH * 0.75f);
    for (var side = 0; side < Medals.Count; side++) {
      var (column, x) = (Medals[side], side == 0 ? middle : -middle);
      (column.OffsetLeft, column.OffsetRight, column.OffsetTop, column.OffsetBottom) = (x - (MedalColumn.WIDTH * 0.5f), x + (MedalColumn.WIDTH * 0.5f), 0f, 0f);
    }
  }

  private void TakeMedalsAway() {
    foreach (var column in Medals) column.QueueFree();
    Medals.Clear();
  }
}
