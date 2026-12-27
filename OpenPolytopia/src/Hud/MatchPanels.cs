namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>The whole board, small.</summary>
internal sealed partial class MapPanel : SidePanel {
  private readonly MinimapOverlay _map = new();

  public event Action<Vector2I>? TilePicked;

  public MapPanel() {
    _map.OnTileSelected += tile => TilePicked?.Invoke(tile);
    Lay("Map", _map);
  }

  public override void Refresh(ClientGameState state, Vector2I? selected) => _map.Refresh(state, selected);
}

/// <summary>The monuments: the ones that can be built come first, then the closest; the ones that are built already close the list.</summary>
internal sealed partial class MonumentsPanel : SidePanel {
  private const float PICTURE = 62f;

  private readonly VBoxContainer _list = Ui.Column(8);

  public MonumentsPanel() => Lay("Monuments", Ui.Scroll(_list, Scoreboard.LONGEST));

  public override void Refresh(ClientGameState state, Vector2I? selected) {
    Ui.Clear(_list);
    if (state.IsSpectator || state.MyPlayerId == 0) {
      _list.AddChild(Ui.Paragraph("Only who plays has monuments to earn.", "Caption"));
      return;
    }
    foreach (var task in Monuments.TasksOf(state, (int)state.MyPlayerId).OrderBy(task => task.Built).ThenByDescending(task => task.Ready).ThenByDescending(task => (float)task.Progress / task.Goal))
      _list.AddChild(Card(state, task));
  }

  private static PanelContainer Card(ClientGameState state, MonumentTask task) {
    var id = state.MyPlayerId;
    var picture = Ui.Picture(Portraits.Building(Monuments.BuildingOf(task.Wonder), state.TribeOf(id), state.ColorOf(id)), PICTURE, PICTURE);
    if (!task.Ready) picture.Modulate = new Color(0.62f, 0.60f, 0.58f, 0.75f);
    var words = Ui.Column(2, Ui.Text(TechCatalog.WonderName(task.Wonder), "Strong")).Grow();
    if (task.Built) words.AddChild(Ui.Text("Built", "Caption", UiTheme.Success));
    else if (task.Ready) words.AddChild(Ui.Paragraph("Ready: choose an empty field of yours, or shallow water", "Caption"));
    else {
      words.AddChild(Ui.Paragraph(TechCatalog.WonderTask(task.Wonder), "Caption"));
      var bar = new ProgressBar {
        MaxValue = task.Goal, Value = task.Progress, ShowPercentage = false, CustomMinimumSize = new Vector2(0f, 9f), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter,
      };
      words.AddChild(Ui.Row(9, bar.Grow(), Ui.Text($"{task.Progress} / {task.Goal}", "Pill")));
      if (task.RequiredTech is { } tech && !state.Unlocks((int)id, tech))
        words.AddChild(Ui.Text($"It needs {TechCatalog.TechDisplayName(state.TechTreeOf(id).Definition.Resolve(tech))}", "Caption", UiTheme.Danger));
    }
    return Ui.Panel(task is { Ready: true, Built: false } ? "InsetMine" : "Inset", Ui.Row(12, picture, words));
  }
}

/// <summary>What has happened so far, the last thing first.</summary>
internal sealed partial class Diary : SidePanel {
  private const int LONGEST = 8;

  private readonly VBoxContainer _list = Ui.Column(8);
  private readonly List<(string Message, Color Accent)> _log = [];

  internal IReadOnlyList<(string Message, Color Accent)> Log => _log;

  public Diary() {
    Lay("What happened", _list);
    Write();
  }

  public void Add(string message, Color accent) {
    _log.Add((message, accent));
    if (_log.Count > LONGEST) _log.RemoveAt(0);
    Write();
  }

  private void Write() {
    Ui.Clear(_list);
    if (_log.Count == 0) _list.AddChild(Ui.Text("Nothing happened yet.", "Caption"));
    foreach (var (message, accent) in Enumerable.Reverse(_log)) {
      var dot = Ui.Icon("dot", 12f, accent);
      dot.SizeFlagsVertical = SizeFlags.ShrinkBegin;
      _list.AddChild(Ui.Row(10, Ui.Margin(0, 7, 0, 0, dot), Ui.Paragraph(message)));
    }
  }
}

/// <summary>What people have written to each other.</summary>
internal sealed partial class ChatPanel : SidePanel {
  private const int MOST_MESSAGES = 30, LONGEST_MESSAGE = 200;
  private const float HEIGHT = 260f;

  private readonly VBoxContainer _list = Ui.Column(10);
  private readonly ScrollContainer _scroll;
  private readonly LineEdit _input = new LineEdit { PlaceholderText = "Write a message", MaxLength = LONGEST_MESSAGE }.Grow();
  private int _unread;

  public event Action<string>? Submitted;
  /// <summary>How many messages nobody has read yet.</summary>
  public event Action<int>? UnreadChanged;

  public ChatPanel() {
    _scroll = Ui.Scroll(_list, HEIGHT);
    _input.TextSubmitted += _ => Submit();
    _input.GuiInput += ev => {
      if (ev is not InputEventKey { Pressed: true, Keycode: Key.Escape }) return;
      _input.ReleaseFocus();
      GetViewport().SetInputAsHandled();
    };
    Lay("Match chat", Ui.Column(12, _scroll, _input));
  }

  /// <param name="sender">The name of who has written it.</param>
  /// <param name="text">What it says.</param>
  /// <param name="color">The color of the name.</param>
  /// <param name="isNews">Whether somebody should go and read it. Nobody has to do that for what the bots were mumbling.</param>
  public void Add(string sender, string text, Color color, bool isNews) {
    _list.AddChild(Ui.Column(-2, Ui.Text(sender, "Strong", UiTheme.OnPaper(color)), Ui.Paragraph(text)));
    while (_list.GetChildCount() > MOST_MESSAGES) {
      var oldest = _list.GetChild(0);
      _list.RemoveChild(oldest);
      oldest.QueueFree();
    }
    if (Visible) Callable.From(ScrollToTheEnd).CallDeferred();
    else if (isNews) CountUnread(_unread + 1);
  }

  public override void Opened() {
    CountUnread(0);
    Callable.From(ScrollToTheEnd).CallDeferred();
  }

  private void CountUnread(int count) => UnreadChanged?.Invoke(_unread = count);

  private void Submit() {
    if (_input.Text.Trim() is not { Length: > 0 } words) return;
    _input.Text = "";
    SoundManager.Instance?.PlayClick();
    Submitted?.Invoke(words);
  }

  private void ScrollToTheEnd() => _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
}

/// <summary>What can be thrown at the others, a click for each; and somebody to ask when there is nobody to throw anything at.</summary>
internal sealed partial class ReactionBox : SidePanel {
  private static readonly (Reaction Reaction, string Token, string Meaning)[] _reactions = [
    (Reaction.Laugh, "face_laugh", "Ha!"), (Reaction.Cry, "face_cry", "Oh no"), (Reaction.Angry, "face_angry", "You'll pay for this"), (Reaction.Wow, "face_wow", "I didn't expect that"),
    (Reaction.Heart, "heart", "Thank you"), (Reaction.Trophy, "trophy", "Well played"), (Reaction.Hourglass, "hourglass", "We're not getting any younger"), (Reaction.Duck, "duck", "Quack"),
  ];

  private readonly Button _advice;

  public event Action<Reaction>? Thrown;
  public event Action? AdviceAsked;

  /// <summary>Whether there is a bot that may help.</summary>
  public bool GivesAdvice {
    set => _advice.Visible = value;
  }

  public ReactionBox() {
    var tokens = new GridContainer { Columns = 4, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) tokens.AddThemeConstantOverride(side, 8);
    foreach (var (reaction, token, meaning) in _reactions) {
      var button = Ui.TokenButton("", "SmallButton", token, 46, () => {
        Choose(null);
        Thrown?.Invoke(reaction);
      }, meaning);
      button.CustomMinimumSize = new Vector2(62f, 62f);
      button.IconAlignment = HorizontalAlignment.Center;
      tokens.AddChild(button);
    }
    _advice = Ui.TokenButton("Ask for advice", "SmallButton", "robot", 26, () => {
      Choose(null);
      AdviceAsked?.Invoke();
    });
    LayPlain(Ui.Column(10, tokens, _advice));
  }

  /// <summary>The model of a token, or null for one that this version doesn't know.</summary>
  public static string? TokenOf(Reaction reaction) => Array.Find(_reactions, known => known.Reaction == reaction).Token;
}
