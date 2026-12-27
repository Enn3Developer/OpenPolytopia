namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>The matches that the player is in the middle of, and the ones of the others that they can watch.</summary>
internal sealed partial class GamesPanel : PanelContainer {
  private readonly Session _session = Session.Current;
  private readonly Button _mineTab, _othersTab;
  private readonly Control _mineView, _othersView;
  private readonly VBoxContainer _mine = Ui.Column(7), _others = Ui.Column(7);
  private readonly Label _status = Ui.Paragraph("", "Caption");
  /// <summary>A match that is waiting for whoever is here.</summary>
  private ulong _calling;

  /// <summary>Somebody wants to go on with a match, or to watch it.</summary>
  public event Action<ulong, bool>? OpenPressed;
  public event Action<MyGameInfo>? ResignPressed;

  public GamesPanel() {
    _mineTab = Ui.Toggle("Your matches", "TabButton", _ => Choose(watching: false));
    _othersTab = Ui.Toggle("Spectate", "TabButton", _ => Choose(watching: true));
    _othersTab.Visible = !_session.AtHome;
    _mineView = Ui.Column(8, Ui.Scroll(_mine).Tall(), _status).Tall();
    _othersView = Ui.Scroll(_others).Tall();
    AddChild(Ui.Column(12, Ui.Row(6, _mineTab.Grow(), _othersTab.Grow()), _mineView, _othersView));
    this.Tall();
    Choose(watching: false);
  }

  private void Choose(bool watching) {
    _mineTab.SetPressedNoSignal(!watching);
    _othersTab.SetPressedNoSignal(watching);
    (_mineView.Visible, _othersView.Visible) = (!watching, watching);
  }

  public void Say(string words) => _status.Text = words;

  /// <summary>The row of a match knocks as soon as it's up to date: somebody is waiting there.</summary>
  public void Call(ulong match) => _calling = match;

  public void RefreshMine() {
    Ui.Clear(_mine);
    var games = _session.MyGames.OrderByDescending(IsMyTurn).ThenByDescending(game => game.GameId).ToList();
    foreach (var game in games) {
      var row = Row(game);
      _mine.AddChild(row);
      if (game.GameId != _calling || !IsMyTurn(game)) continue;
      Knock(row);
      _calling = 0;
    }
    var waiting = games.Count(IsMyTurn);
    _mineTab.Text = waiting > 0 ? $"Your matches ({waiting})" : "Your matches";
    if (games.Count == 0) _mine.AddChild(LobbyParts.Nothing("meeples", "Matches you're in show up here."));
  }

  private static void Knock(Control row) {
    row.Resized += () => row.PivotOffset = row.Size * 0.5f;
    var knocks = row.CreateTween();
    for (var i = 0; i < 3; i++) {
      knocks.TweenProperty(row, "scale", Vector2.One, 0.3).From(new Vector2(1.035f, 1.09f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
      knocks.TweenInterval(0.1);
    }
  }

  private GamePlayerInfo? MeIn(MyGameInfo game) => game.Players.FirstOrDefault(player => player.AccountId == _session.PlayerId);
  private static GamePlayerInfo? CurrentIn(MyGameInfo game) => game.Players.FirstOrDefault(player => player.PlayerId == game.CurrentPlayer);
  /// <summary>At this computer any person is as good as another.</summary>
  private bool IsMyTurn(MyGameInfo game) => CurrentIn(game) is { Alive: true, IsBot: false } current && (_session.AtHome || current == MeIn(game));

  /// <summary>A match has the name of its table. It also says who is in it, and whose turn it is.</summary>
  private PanelContainer Row(MyGameInfo game) {
    var (me, isMine, current) = (MeIn(game), IsMyTurn(game), CurrentIn(game));
    var rival = game.Players.Where(player => player != me).OrderBy(player => player.IsBot).FirstOrDefault() ?? game.Players[0];
    var color = Palette.Of(rival.PlayerId, rival.Paint);
    var head = new Medallion(42f, color, PortraitStudio.Head(Edition.Of(rival), color)) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    var note = isMine && current != me ? $"{current!.Name}'s turn"
      : me is not { Alive: true } ? $"Knocked out, turn {game.Turn}"
      : $"{(isMine ? "Your" : $"{current?.Name}'s")} turn{TimeLeft(game)}";
    var (title, rivals, words) = (Ui.Text(game.Name, "Strong"), Ui.Text($"With {Rivals(game)}", "Caption"), Ui.Text(note, "Caption"));
    if (isMine) words.Paint(UiTheme.OnPaper(UiTheme.Success));
    LobbyParts.Clip(title, rivals, words);
    var open = Ui.Button(isMine ? "Play" : "Open", isMine ? "SmallPrimaryButton" : "SmallButton", () => OpenPressed?.Invoke(game.GameId, false));
    (open.CustomMinimumSize, open.SizeFlagsVertical) = (new Vector2(66f, 38f), SizeFlags.ShrinkCenter);
    var row = Ui.Row(9, head, Ui.Column(-2, rivals, words).Grow());
    if (me is { Alive: true }) row.AddChild(Ui.IconButton("flag", () => ResignPressed?.Invoke(game), "Resign"));
    row.AddChild(open);
    var panel = Ui.Panel(isMine ? "InsetMine" : "Inset", Ui.Column(1, title, row));
    panel.TooltipText = $"{TableWords.MapOf((MapType)game.MapType, game.WorldSize)}, {TableWords.ModeName((GameMode)game.GameMode)}, turn {game.Turn}\n"
                        + string.Join("\n", game.Players.Select(player => $"{(player == me ? "You" : player.Name)}, {TableWords.TribeOf(player.Tribe)}{(player.Alive ? "" : ", out")}"));
    return panel;
  }

  /// <summary>People by name, bots by number.</summary>
  private string Rivals(MyGameInfo game) {
    var others = game.Players.Where(player => player.AccountId != _session.PlayerId).ToList();
    var bots = others.Count(player => player.IsBot);
    var names = others.Where(player => !player.IsBot).Select(player => player.Name).ToList();
    if (bots > 0) names.Add(bots == 1 ? "a bot" : $"{bots} bots");
    return Phrases.List(names);
  }

  private string TimeLeft(MyGameInfo game) => game.TimerMode != (uint)TurnTimerMode.Daily || _session.TimeLeft(game) is not { } left ? ""
    : left <= TimeSpan.Zero ? ", time's up" : left.TotalHours >= 1 ? $", {(int)left.TotalHours} h left" : $", {(int)left.TotalMinutes} min left";

  public void ShowOthers(IEnumerable<ActiveGameInfo> games) {
    Ui.Clear(_others);
    foreach (var game in games.OrderBy(game => game.GameId)) {
      var watch = Ui.Button("Watch", "SmallButton", () => OpenPressed?.Invoke(game.GameId, true), "eye");
      watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      var note = $"{TableWords.ModeName((GameMode)game.GameMode)}, turn {game.Turn}, {game.AliveCount}/{game.PlayerCount} alive{(game.SpectatorDelayed ? ", 2-turn delay" : "")}";
      var (title, words) = (Ui.Text(game.Name, "Strong"), Ui.Text(note, "Caption"));
      LobbyParts.Clip(title, words);
      var row = Ui.Panel("Inset", Ui.Column(0, title, Ui.Row(10, words.Grow(), watch)));
      row.TooltipText = $"{game.Name}\n{TableWords.MapOf((MapType)game.MapType, game.WorldSize)}";
      _others.AddChild(row);
    }
    if (_others.GetChildCount() == 0) _others.AddChild(LobbyParts.Nothing("compass", "No matches to watch right now."));
  }
}
