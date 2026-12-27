namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Everything that isn't needed every turn: the other panels, the windows, and the ways out of the match.</summary>
internal sealed partial class MatchMenu : SidePanel {
  /// <summary>All of the menu has to fit above the token that ends the turn.</summary>
  private const float ROW = 36f, WIDTH = 290f;
  private const int TOKEN = 27;
  private const ulong BETWEEN_MEASURES_MS = 1000;

  private readonly List<(Label Hint, Shortcut Shortcut)> _hints = [];
  private readonly Dictionary<SidePanel, Button> _toggles = [];
  private readonly Button _set, _lobby, _resign;
  private readonly TextureRect _keyNews = Ui.NewsDot();
  private readonly Label _distance = Ui.Text("", "Caption", UiTheme.InkFaint, HorizontalAlignment.Right);
  private ulong _measureAt;

  public event Action? CapitalPressed, PicturePressed, RulebookPressed, WorkbenchPressed, SettingsPressed, LobbyPressed, ResignPressed;

  /// <summary>It has no plate with a name on its edge, so it can be a little higher.</summary>
  internal override float Top => 84f;

  /// <summary>Whoever only watches leaves with another button, and has nothing to give up.</summary>
  public bool IsForPlayers {
    set => _lobby.Visible = _resign.Visible = value;
  }

  public MatchMenu(SidePanel players, SidePanel monuments, SidePanel chat, SidePanel map, SidePanel diary) {
    Button Goes(string text, string token, Action pressed, Shortcut? key = null) => Row(Ui.Button(text, "RowButton", () => {
      Choose(null);
      pressed();
    }), token, key);
    _set = Goes(WorkbenchWindow.INVITATION, "bucket", () => WorkbenchPressed?.Invoke());
    _set.AddChild(_keyNews);
    _lobby = Row(Ui.Button("Lobby", "RowButton", () => LobbyPressed?.Invoke()), "door");
    _resign = Row(Ui.Button("Resign", "RowButton", () => ResignPressed?.Invoke()), "flag");
    LayPlain(Ui.Column(0,
      Opens("Players", "meeple", players), Opens("Monuments", "trophy", monuments), Opens("Chat", "bubble", chat), Opens("Map", "map", map, Shortcut.Map), Opens("What happened", "chronicle", diary),
      Row(Ui.Button("Go to capital", "RowButton", () => CapitalPressed?.Invoke()), "crown", Shortcut.Capital),
      Goes("Take a picture", "camera", () => PicturePressed?.Invoke(), Shortcut.Picture),
      Ui.Rule(),
      Goes("Rulebook", "rulebook", () => RulebookPressed?.Invoke(), Shortcut.Rulebook), _set, Goes("Settings", "gear", () => SettingsPressed?.Invoke()),
      _lobby, _resign, Ui.Margin(0, 6, 14, 2, _distance)), WIDTH);
  }

  private Button Opens(string text, string token, SidePanel panel, Shortcut? key = null) =>
    _toggles[panel] = Row(Ui.Toggle(text, "RowButton", on => Choose(on ? panel : null)), token, key);

  private Button Row(Button row, string token, Shortcut? key = null) {
    row.Dress(PortraitStudio.Token(token), TOKEN);
    row.Alignment = HorizontalAlignment.Left;
    row.CustomMinimumSize = new Vector2(0f, ROW);
    if (key is not { } shortcut) return row;
    var hint = Ui.Text(Shortcuts.NameOf(shortcut), "Caption", UiTheme.InkFaint, HorizontalAlignment.Right);
    _hints.Add((hint, shortcut));
    row.AddChild(hint);
    hint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    hint.OffsetRight = -14f;
    return row;
  }

  /// <summary>Shows which of the others is open.</summary>
  public void Mark(SidePanel? open) {
    foreach (var (panel, toggle) in _toggles) toggle.SetPressedNoSignal(panel == open);
  }

  public void CountUnread(SidePanel chat, int messages) => _toggles[chat].Text = messages > 0 ? $"Chat ({messages})" : "Chat";

  /// <summary>Which keys do the same as the menu, and what the player paints with: both may have changed since it was open.</summary>
  public override void Opened() {
    MeasureDistance();
    _set.Icon = WorkbenchWindow.Sign;
    _keyNews.Visible = WorkbenchWindow.HasNews(Session.Current.Chronicle.Medals);
    foreach (var (hint, shortcut) in _hints) hint.Text = Shortcuts.NameOf(shortcut);
  }

  public override void _Process(double delta) {
    if (Visible && Time.GetTicksMsec() >= _measureAt) MeasureDistance();
  }

  /// <summary>How far away the server is, for whoever wonders why things take their time. At home it's in the same room.</summary>
  private void MeasureDistance() {
    _measureAt = Time.GetTicksMsec() + BETWEEN_MEASURES_MS;
    var session = Session.Current;
    _distance.Visible = session is { RoundTrip: not null, AtHome: false };
    if (session.RoundTrip is { } there) _distance.Text = $"{session.Server.Host}, {there.TotalMilliseconds:F0} ms";
  }
}
