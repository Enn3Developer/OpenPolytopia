namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>The cards on the chairs of a table: who sits there, in which paint, and whatever can be changed about them.</summary>
internal sealed partial class Seats : HFlowContainer {
  /// <summary>Whether a bot can be changed there or not, the third line of all the cards is as high.</summary>
  private const float LINE = 32f;
  private const float NARROW = 100f;

  /// <summary>
  /// How large a seat is, so that all of them can be seen: up to how many there are, the card, the head, the piece where
  /// nobody is, the crown, the pencil and the levels of a bot.
  /// </summary>
  private readonly record struct SeatSize(int Most, float Width, float Head, float Piece, float Crown, float Pencil, float Levels, float Crest) {
    public bool IsNarrow => Levels < NARROW;
  }
  private static readonly SeatSize[] _sizes = [new(4, 186f, 112f, 100f, 34f, 32f, 108f, 27f), new(8, 186f, 92f, 78f, 30f, 32f, 108f, 24f), new(int.MaxValue, 118f, 58f, 46f, 22f, 25f, 84f, 18f)];

  private readonly Session _session = Session.Current;
  private readonly MyTable _mine;
  private string _onShow = "";

  /// <summary>Somebody wants another tribe or another paint, or their chair is needed.</summary>
  public event Action<LobbyPlayerData>? TribePressed, PaintPressed, FreePressed;
  public event Action? FriendPressed, WorkbenchPressed, SeatRemoved;

  public Seats(MyTable mine) {
    (_mine, MouseFilter) = (mine, MouseFilterEnum.Ignore);
    AddThemeConstantOverride("h_separation", 8);
    AddThemeConstantOverride("v_separation", 10);
  }

  /// <summary>The next time all the cards are made again, whatever is on them.</summary>
  public void Forget() => _onShow = "";

  public void Show(LobbyData table) {
    // Whoever is choosing something on a card would lose it if the cards were made again for no reason.
    var decides = _mine.Decides(table);
    var state = string.Join("|", table.Players.Select(player => $"{player.PlayerId} {player.Name} {player.Tribe} {player.Ready} {player.TeamId} {player.BotDifficulty} {player.Online} {player.Paint} {player.Kit.GetHashCode()}"))
                + $"|{table.MaxPlayers} {decides} {table.Host?.PlayerId} {table.Starting} {table.Teams} {table.TribeDraftMode}";
    if (state == _onShow) return;
    _onShow = state;
    Ui.Clear(this);
    var size = _sizes.First(seat => table.MaxPlayers <= seat.Most);
    // People of the same team sit next to each other.
    foreach (var player in table.Players.OrderBy(player => table.Teams > 0 && player.TeamId == 0 ? LobbyRules.MAX_TEAMS + 1 : player.TeamId)) AddChild(Seat(table, player, size));
    for (var i = table.PlayersCount; i < table.MaxPlayers; i++) AddChild(FreeSeat(table, decides && !table.Starting, size));
  }

  private PanelContainer Seat(LobbyData table, LobbyPlayerData player, SeatSize size) {
    var (color, isMe, decides) = (TableWords.ColorOf(table, player), _mine.IsMe(player), _mine.Decides(table) && !table.Starting);
    var words = Ui.Column(2, Ui.Spacer(), HeadOf(table, player, size), SignOf(player, color, size), StateOf(table, player, decides, size));
    if (table.Teams > 0) words.AddChild(TeamSign(table, player, !table.Starting && (isMe || decides)));
    var seat = Ui.Panel(isMe ? "InsetMine" : "Inset", words);
    seat.CustomMinimumSize = new Vector2(size.Width, 0f);
    seat.TooltipText = $"{player.Name}, {TableWords.TribeOf(player.Tribe)}{(player.IsBot ? $"\n{TableWords.TemperOf(player.Name)}" : Past(player))}";
    if (player == table.Host) {
      var crown = Ui.Token("crown", size.Crown).Corner(SizeFlags.ShrinkBegin, SizeFlags.ShrinkBegin);
      (crown.MouseFilter, crown.TooltipText) = (MouseFilterEnum.Pass, "The host");
      seat.AddChild(crown);
    }
    if (decides && !isMe) {
      seat.AddChild(Ui.IconButton("close", () => FreePressed?.Invoke(player), player.IsBot ? "Take the bot away" : "Give this seat to somebody else").Corner(SizeFlags.ShrinkEnd, SizeFlags.ShrinkBegin));
    }
    return seat;
  }

  /// <summary>The portrait, with the pencil and the paint of whoever may change them.</summary>
  private MarginContainer HeadOf(LobbyData table, LobbyPlayerData player, SeatSize size) {
    var color = TableWords.ColorOf(table, player);
    var portrait = new Medallion(size.Head, color, PortraitStudio.Head(Edition.Of(player), color));
    if (!player.Online) portrait.Modulate = new Color(1f, 1f, 1f, 0.45f);
    var head = Ui.InOnePlace(portrait).Centered();
    var canChange = !table.Starting && _mine.SpeaksFor(table, player);
    // In a mirror match only the host chooses, and does it for everybody.
    if (canChange && (table.TribeDraftMode != TableWords.DRAFT_MIRROR || player == table.Host)) {
      var change = Ui.Button("", "SmallButton", () => TribePressed?.Invoke(player), "pencil", "Change tribe").Corner(SizeFlags.ShrinkEnd, SizeFlags.ShrinkEnd);
      change.CustomMinimumSize = new Vector2(size.Pencil, size.Pencil - 2f);
      if (size.IsNarrow) change.AddThemeConstantOverride("icon_max_width", 13);
      head.AddChild(change);
    }
    var paint = new PaintDot(color, size.Pencil - 2f).Corner(SizeFlags.ShrinkBegin, SizeFlags.ShrinkEnd);
    if (canChange) {
      paint.TooltipText = "Take another paint";
      paint.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        PaintPressed?.Invoke(player);
      };
    }
    else paint.MouseFilter = MouseFilterEnum.Ignore;
    head.AddChild(paint);
    return head;
  }

  /// <summary>The name, next to the coat of arms.</summary>
  private static HBoxContainer SignOf(LobbyPlayerData player, Color color, SeatSize size) {
    var name = Ui.Text(player.Name, "Strong", align: HorizontalAlignment.Center);
    (name.ClipText, name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
    var sign = Ui.Row(4, Ui.Picture(Crests.Picture(player.Kit, color), size.Crest, size.Crest), name).Centered();
    var wide = name.GetThemeFont("font").GetStringSize(player.Name, fontSize: name.GetThemeFontSize("font_size")).X + 2f;
    name.CustomMinimumSize = new Vector2(Mathf.Min(wide, size.Width - size.Crest - 26f), 0f);
    return sign;
  }

  /// <summary>How somebody is doing, how strong a bot is, or the way to the workbench for who is sitting on their own chair.</summary>
  private Control StateOf(LobbyData table, LobbyPlayerData player, bool decides, SeatSize size) {
    Control state = _mine.IsMe(player) && !table.Starting ? WayToTheWorkbench(size)
      : decides && player.IsBot ? Levels(player, size)
      : Ui.Text(WordsFor(table, player), "Pill", player.Ready ? UiTheme.Success : UiTheme.InkSoft, HorizontalAlignment.Center);
    if (decides) state.CustomMinimumSize = state.CustomMinimumSize with { Y = LINE };
    return state;
  }

  private string WordsFor(LobbyData table, LobbyPlayerData player) =>
    player.IsBot ? TableWords.NameOf(player)
    : player == table.Host && (player.Online || _session.AtHome) ? "Host"
    : _session.AtHome ? "At this computer"
    : !player.Online ? "Away" : player.Ready ? "Ready" : "Not ready";

  /// <summary>
  /// Whoever waits for the others has time to paint. Nobody has to tell them on their own chair whether they are ready: they have just said so.
  /// </summary>
  private Button WayToTheWorkbench(SeatSize size) {
    var way = Ui.Button(size.IsNarrow ? "Paint" : WorkbenchWindow.INVITATION, "SmallButton", () => WorkbenchPressed?.Invoke()).Centered();
    way.Dress(WorkbenchWindow.Sign, size.IsNarrow ? 16 : 19);
    if (size.IsNarrow) way.Sized(12);
    way.CustomMinimumSize = new Vector2(0f, LINE);
    return way;
  }

  private OptionButton Levels(LobbyPlayerData bot, SeatSize size) {
    var levels = Ui.Choice(TableWords.LEVELS.Select(level => (level.Label, (int)level.Difficulty)), level => {
      if (Settings.Instance is { } settings) settings.BotDifficulty = (byte)level;
      _mine.ChangeSeat(bot, seat => seat.BotDifficulty = (byte)level);
    }, size.Levels).Sized(size.IsNarrow ? 12 : 15).Centered();
    levels.FitToLongestItem = false;
    if (size.IsNarrow) levels.AddThemeConstantOverride("arrow_margin", 5);
    levels.Choose(bot.BotDifficulty);
    return levels;
  }

  /// <summary>The team is written on a sign: a click moves on to the next one.</summary>
  private Button TeamSign(LobbyData table, LobbyPlayerData player, bool canChange) {
    var sign = Ui.Button(player.TeamId == 0 ? "Alone" : $"Team {player.TeamId}", "SmallButton", () => {
      var next = (byte)((player.TeamId % table.Teams) + 1);
      if (_mine.IsMe(player)) _session.SetTeam(table.Id, next);
      else _mine.ChangeSeat(player, seat => seat.TeamId = next);
    });
    var color = player.TeamId == 0 ? UiTheme.PaperEdge : BoardRenderer.TeamColor(player.TeamId).Darkened(0.12f);
    foreach (var state in (string[])["normal", "hover", "pressed", "disabled"]) sign.AddThemeStyleboxOverride(state, UiTheme.Sign(state == "hover" ? color.Lightened(0.12f) : color));
    foreach (var state in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_disabled_color"]) sign.AddThemeColorOverride(state, Colors.White);
    (sign.Disabled, sign.CustomMinimumSize) = (!canChange, new Vector2(86f, 28f));
    return sign.Centered();
  }

  private PanelContainer FreeSeat(LobbyData table, bool decides, SeatSize size) {
    var meeple = Ui.Token("meeple", size.Piece, UiTheme.PaperEdge);
    meeple.Modulate = new Color(1f, 1f, 1f, 0.55f);
    Control words = decides
      ? Ui.Button("+ Add Bot", "SmallPrimaryButton", () => _session.AddBot(table.Id, Settings.Instance?.BotDifficulty ?? 2)).OnlyOnce().Centered()
      : Ui.Text("Free seat", "Caption", UiTheme.InkFaint, HorizontalAlignment.Center);
    if (decides && _session.AtHome) words = Ui.Column(6, words, Ui.Button("+ Add Friend", "SmallButton", () => FriendPressed?.Invoke()).Centered());
    var seat = Ui.Panel("Inset", Ui.Column(8, Ui.Spacer(), meeple.Centered(), words));
    (seat.CustomMinimumSize, seat.SelfModulate) = (new Vector2(size.Width, size.Head + 72f), new Color(1f, 1f, 1f, 0.5f));
    if (decides && table.MaxPlayers > LobbyRules.MIN_PLAYERS) seat.AddChild(Ui.IconButton("close", () => SeatRemoved?.Invoke(), "Take this seat away").Corner(SizeFlags.ShrinkEnd, SizeFlags.ShrinkBegin));
    return seat;
  }

  /// <summary>How the matches with somebody have gone so far, for whoever is about to play another one.</summary>
  private string Past(LobbyPlayerData player) => _session.Chronicle.Against(player.PlayerId) is { } versus ? $"\nSo far you've won {versus.Won}, and {player.Name} {versus.Lost}" : "";
}
