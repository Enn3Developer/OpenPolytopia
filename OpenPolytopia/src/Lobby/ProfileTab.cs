namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>What remains of the matches that are over: numbers, medals, and the matches themselves.</summary>
internal sealed partial class ProfileTab : HBoxContainer {
  private const uint LENGTH = 20;

  private readonly Session _session = Session.Current;
  private readonly VBoxContainer _rows = Ui.Column(7), _numbers = Ui.Column(10);
  private readonly MedalShelf _shelf = new();
  private readonly Label _status = Ui.Text("", "Caption");
  private readonly Label _duels, _crowds, _teams, _record, _bestScore, _medals;

  public event Action? LogoutPressed;
  /// <summary>There are medals that nobody has looked at yet, or not any more.</summary>
  public event Action<bool>? NewsChanged;

  public ProfileTab() {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", 24);
    // Between people in the same room nobody keeps a ranking, and nobody needs a password.
    var isAway = !_session.AtHome;
    // cspell:ignore Ffa
    _duels = Number("1v1 Elo", "sword", isAway);
    _crowds = Number("FFA Elo", "crown", isAway);
    _teams = Number("Team Elo", "shield", isAway);
    _record = Number("Won / lost", "trophy");
    _bestScore = Number("Best score", "star");
    _medals = Number("Medals", "medal");
    var me = _session.Profile;
    var (name, server) = (Ui.Text(me?.Name ?? "", "Title").Grow(), Ui.Text(me?.Server.ToString() ?? "", "Caption").Grow());
    (name.ClipText, server.ClipText) = (true, true);
    var logout = Ui.Button("Log out", "QuietButton", () => LogoutPressed?.Invoke(), tooltip: "You'll need your password again");
    (logout.SizeFlagsHorizontal, logout.Visible) = (SizeFlags.ShrinkBegin, isAway);
    var profile = Ui.Sheet("Your profile", Ui.Column(12, Ui.Row(14, Ui.Picture(Ui.PieceOf(me?.Name ?? ""), 64f, 64f), Ui.Column(-2, name, server).Grow()), _numbers, logout));
    (profile.CustomMinimumSize, profile.SizeFlagsVertical) = (new Vector2(LobbyParts.SIDE_WIDTH, 0f), SizeFlags.ShrinkBegin);
    AddChild(profile);
    // The shelf goes above the matches that its medals come from.
    AddChild(Ui.Column(36, _shelf, Ui.Sheet("Recent matches", Ui.Column(10, Ui.Scroll(_rows).Tall(), _status)).Tall()).Grow());
  }

  private Label Number(string caption, string token, bool counts = true) {
    var value = Ui.Text("0", "Number", align: HorizontalAlignment.Right);
    var row = Ui.Panel("Inset", Ui.Row(12, Ui.Token(token, 34f), Ui.Text(caption, "Strong").Grow(), value));
    row.Visible = counts;
    _numbers.AddChild(row);
    return value;
  }

  /// <summary>Asks for everything on it.</summary>
  public void Refresh() {
    Say("Loading...");
    _session.RequestMatchHistory(0, LENGTH);
    _session.Chronicle.RequestMedals(looking: true);
  }

  /// <summary>Under the matches, as long as there is something to say: they need all the room there is.</summary>
  public void Say(string words) => (_status.Text, _status.Visible) = (words, words.Length > 0);

  public void Show(MedalsPacket shelf) {
    // Keys don't hang here: they belong to the workbench.
    var medals = shelf.Medals.Where(medal => !Editions.IsKey(medal.Medal)).ToList();
    _medals.Text = $"{medals.Count} / {MedalCatalog.All.Count}";
    NewsChanged?.Invoke(!Visible && medals.Exists(medal => medal.IsNew));
    // New ones wait for somebody to look at them.
    _shelf.Show(new MedalsPacket { Matches = shelf.Matches, Streak = shelf.Streak, Tribes = shelf.Tribes, Medals = [.. medals.Where(medal => Visible || !medal.IsNew)] });
  }

  public void Show(MatchHistoryPacket history) {
    (_duels.Text, _crowds.Text, _teams.Text) = ($"{history.Elo1v1}", $"{history.EloFfa}", $"{history.EloTeam}");
    (_record.Text, _bestScore.Text) = ($"{history.Wins} / {history.Losses}", Phrases.Points(history.HighestScore));
    Ui.Clear(_rows);
    Say("");
    if (history.Matches.Count == 0) _rows.AddChild(LobbyParts.Nothing("notebook", "Finished matches are kept here."));
    foreach (var match in history.Matches) _rows.AddChild(Row(match));
  }

  private PanelContainer Row(MatchHistoryEntry match) {
    var rules = $"{TableWords.ModeName((GameMode)match.GameMode)}, {TableWords.MapOf((MapType)match.MapType, match.WorldSize)}";
    List<string> notes = [match.Name.Length > 0 ? $"{rules}, {Phrases.Count(match.Turns, "turn")}" : Phrases.Count(match.Turns, "turn")];
    if (!string.IsNullOrWhiteSpace(match.Summary)) notes.Add(match.Summary);
    var (title, note) = (Ui.Text(match.Name.Length > 0 ? match.Name : rules, "Strong").Sized(18), Ui.Text(string.Join(". ", notes), "Caption"));
    LobbyParts.Clip(title, note);
    (note.TooltipText, note.MouseFilter) = (match.Summary, MouseFilterEnum.Pass);
    var row = Ui.Row(14, Ui.Token(match is { IsRanked: true, MyEloDelta: > 0 } ? "trophy" : "map", 38f), Ui.Column(-1, title, note).Grow());
    if (match.IsRanked) row.AddChild(Ui.Pill($"{match.MyEloDelta:+0;−0;0} Elo", match.MyEloDelta >= 0 ? UiTheme.Success : UiTheme.Danger));
    else if (!_session.AtHome) row.AddChild(Ui.Pill("Unranked", UiTheme.InkFaint));
    if (match.HasReplay) {
      var watch = Ui.Button("Watch Replay", "SmallButton", () => {
        Say("Loading the replay...");
        _session.RequestMatchReplay(match.GameId);
      }, "film");
      watch.SizeFlagsVertical = SizeFlags.ShrinkCenter;
      row.AddChild(watch);
    }
    return Ui.Panel("Inset", row);
  }
}
