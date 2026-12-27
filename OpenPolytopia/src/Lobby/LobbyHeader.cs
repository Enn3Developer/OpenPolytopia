namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

internal enum LobbyTab { Play, Leaderboard, Profile }

/// <summary>What is above everything else: the name of the game, the tabs, and the ways out.</summary>
internal sealed partial class LobbyHeader : HBoxContainer {
  private readonly Dictionary<LobbyTab, Button> _tabs = [];
  private readonly Button _chat;
  private readonly TextureRect _news = Ui.NewsDot();

  public event Action<LobbyTab>? TabPressed;
  public event Action<bool>? ChatToggled;
  public event Action? SettingsPressed, LeavePressed;

  public LobbyHeader(ParcelWindow parcel) {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", 10);
    var session = Session.Current;
    foreach (var (tab, name) in ((LobbyTab, string)[])[(LobbyTab.Play, "Play"), (LobbyTab.Leaderboard, "Leaderboard"), (LobbyTab.Profile, "Profile & History")]) {
      _tabs[tab] = Ui.Toggle(name, "WoodTabButton", _ => { });
      _tabs[tab].Pressed += () => TabPressed?.Invoke(tab);
    }
    _tabs[LobbyTab.Profile].AddChild(_news);
    _chat = Ui.Toggle("Chat", "FloatButton", isOpen => ChatToggled?.Invoke(isOpen));
    _chat.Dress(PortraitStudio.Token("bubble"), 32);
    var settings = Ui.TokenButton("", "FloatButton", "gear", 32, () => SettingsPressed?.Invoke(), "Settings");
    settings.AddChild(new ParcelSign(parcel));
    var leave = Ui.Button("Profiles", "FloatButton", () => LeavePressed?.Invoke());
    leave.Dress(Ui.PieceOf(session.Profile?.Name ?? ""), 36);
    // Alone there is nobody to talk to, and nobody to be better than.
    _chat.Visible = _tabs[LobbyTab.Leaderboard].Visible = !session.AtHome;
    foreach (var button in (Button[])[_chat, settings, leave]) button.CustomMinimumSize = new Vector2(0f, 56f);
    foreach (var part in (Control[])[Ui.Picture(PortraitStudio.Wordmark(), 236f, 56f), new Control().Grow(), Ui.Panel("Plaque", Ui.Row(2, [.. _tabs.Values])), new Control().Grow(), _chat, settings, leave]) AddChild(part);
    settings.LeaveRulebook();
  }

  /// <summary>Whether somebody is reading the chat.</summary>
  public bool IsChatOpen { get => _chat.ButtonPressed; set => _chat.ButtonPressed = value; }

  public int Unread { set => _chat.Text = value > 0 ? $"Chat ({value})" : "Chat"; }

  /// <summary>Whether there is a medal that nobody has looked at yet.</summary>
  public bool HasNews { get => _news.Visible; set => _news.Visible = value; }

  public void Mark(LobbyTab open) {
    foreach (var (tab, button) in _tabs) button.SetPressedNoSignal(tab == open);
  }
}
