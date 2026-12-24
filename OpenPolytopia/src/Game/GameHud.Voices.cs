namespace OpenPolytopia;

using System;
using Common;
using Common.Network.Packets;
using System.Linq;
using Godot;

/// <summary>
/// What is said at the table, next to the head of who says it, people and bots alike. It stays as long as it takes to read
/// it, and the chat keeps it for later.
/// </summary>
public partial class GameHud {
  private const int MOST_VOICES = 3;
  private const float VOICES_TOP = 104f, VOICE_WIDTH = 272f;
  private const double READING_SECONDS = 2.6, SECONDS_PER_LETTER = 0.06, TOKEN_SECONDS = 4.2;

  private static readonly (Reaction Reaction, string Token, string Meaning)[] _reactions = [
    (Reaction.Laugh, "face_laugh", "Ha!"), (Reaction.Cry, "face_cry", "Oh no"), (Reaction.Angry, "face_angry", "You'll pay for this"), (Reaction.Wow, "face_wow", "I didn't expect that"),
    (Reaction.Heart, "heart", "Thank you"), (Reaction.Trophy, "trophy", "Well played"), (Reaction.Hourglass, "hourglass", "We're not getting any younger"), (Reaction.Duck, "duck", "Quack"),
  ];

  private VBoxContainer _voices = null!;
  private Control _reactionsPanel = null!;
  private Button _reactionButton = null!, _adviceButton = null!;

  private void BuildVoices() {
    _voices = Ui.Column(10);
    Pin(_voices, Control.LayoutPreset.TopLeft, VOICES_TOP, _top);
  }

  /// <summary>What can be thrown, a click for each.</summary>
  private void BuildReactions() {
    var tokens = new GridContainer { Columns = 4, MouseFilter = Control.MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) tokens.AddThemeConstantOverride(side, 8);
    foreach (var (reaction, token, meaning) in _reactions) {
      var button = Ui.TokenButton("", "SmallButton", token, 46, () => {
        OpenSide(null);
        OnReactionThrown?.Invoke(reaction);
      }, meaning);
      button.CustomMinimumSize = new Vector2(62f, 62f);
      button.IconAlignment = HorizontalAlignment.Center;
      tokens.AddChild(button);
    }
    _adviceButton = Ui.TokenButton("Ask for advice", "SmallButton", "robot", 26, () => {
      OpenSide(null);
      OnAdviceAsked?.Invoke();
    }, "One of the bots tells you what it would do (H)");
    var panel = Ui.Panel("", Ui.Column(10, tokens, _adviceButton));
    panel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
    panel.Visible = false;
    _side.AddChild(panel);
    _reactionsPanel = panel;
  }

  public void ToggleReactions() {
    EnsureBuilt();
    _adviceButton.Visible = CanAskAdvice;
    if (_lastState is { IsSpectator: false }) OpenSide(_reactionsPanel.Visible ? null : _reactionsPanel);
  }

  /// <summary>
  /// Whether some bot could help without being unfair to somebody: it has to be the player's turn, with no other people in the
  /// match, or only the ones around this computer. The match of the day is for one's own head.
  /// </summary>
  public bool CanAskAdvice =>
    _lastState is { IsMyTurn: true } state && !IsToday && state.Players.Any(p => p is { IsBot: true, Alive: true }) &&
    (IsShared || state.Players.All(p => p.IsBot || !p.Alive || p.PlayerId == state.MyPlayerId));

  /// <summary>What a bot has to say to who has asked: it speaks even when bots have to be quiet.</summary>
  public void ShowAdvice(GamePlayerData adviser, string words) {
    EnsureBuilt();
    ShowVoice(adviser, words);
  }

  /// <summary>Somebody has thrown a token on their coaster.</summary>
  public void ShowReaction(GamePlayerData player, Reaction reaction) {
    EnsureBuilt();
    var token = Array.Find(_reactions, known => known.Reaction == reaction).Token;
    if (token == null) return;
    var (head, color) = Speaker(player);
    var voice = Ui.Row(4, head, new TossedToken("tokens/" + token, color));
    _voices.AddChild(voice);
    var life = Speak(voice, head);
    life.TweenInterval(TOKEN_SECONDS);
    Leave(voice, life);
  }

  /// <summary>The head of who speaks, once the oldest voice has made room for it.</summary>
  private (Medallion Head, Color Color) Speaker(GamePlayerData player) {
    while (_voices.GetChildCount() >= MOST_VOICES) {
      var oldest = _voices.GetChild(0);
      _voices.RemoveChild(oldest);
      oldest.QueueFree();
    }
    var color = TechCatalog.PlayerColor(player.PlayerId);
    var head = new Medallion(50f, color, PortraitStudio.Head((TribeType)player.Tribe, color)) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
    return (head, color);
  }

  /// <summary>The head comes up first.</summary>
  private static Tween Speak(Control voice, Control head) {
    head.PivotOffset = new Vector2(25f, 50f);
    var life = voice.CreateTween();
    life.TweenProperty(head, "scale", Vector2.One, 0.22).From(new Vector2(0.7f, 0.7f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    return life;
  }

  private static void Leave(Control voice, Tween life) {
    life.TweenProperty(voice, "modulate:a", 0f, 0.35);
    life.TweenCallback(Callable.From(voice.QueueFree));
  }

  private void ShowVoice(GamePlayerData player, string text) {
    var (head, color) = Speaker(player);
    head.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
    var words = Ui.Paragraph(text);
    words.CustomMinimumSize = new Vector2(Mathf.Min(VOICE_WIDTH, 34f + (text.Length * 8.4f)), 0f);
    var bubble = new Bubble();
    bubble.AddChild(Ui.Column(-3, Ui.Text(PlayerDisplayName(player), "Pill", UiTheme.OnPaper(color).Darkened(0.2f)), words));
    var voice = Ui.Row(14, head, bubble);
    voice.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    voice.MouseFilter = Control.MouseFilterEnum.Stop;
    voice.TooltipText = "Open the chat";
    voice.GuiInput += ev => {
      if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) OpenSide(_chatPanel);
    };
    _voices.AddChild(voice);

    // It comes out of the mouth of who speaks, more or less.
    bubble.Resized += () => bubble.PivotOffset = new Vector2(-14f, 24f);
    (bubble.Scale, bubble.Modulate) = (new Vector2(0.4f, 0.4f), Colors.Transparent);
    var life = Speak(voice, head);
    life.Parallel().TweenProperty(bubble, "modulate", Colors.White, 0.12).SetDelay(0.08);
    life.Parallel().TweenProperty(bubble, "scale", Vector2.One, 0.3).SetDelay(0.08).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    life.TweenInterval(READING_SECONDS + (text.Length * SECONDS_PER_LETTER));
    Leave(voice, life);
  }

  /// <summary>A note with a corner that points at who is speaking.</summary>
  private sealed partial class Bubble : PanelContainer {
    public Bubble() {
      MouseFilter = MouseFilterEnum.Ignore;
      SizeFlagsVertical = SizeFlags.ShrinkBegin;
      AddThemeStyleboxOverride("panel", new CarvedBox {
        Face = UiTheme.Paper, Cut = 8f, Bevel = 0f, Depth = 3f, ContentMarginLeft = 13f, ContentMarginRight = 14f, ContentMarginTop = 6f, ContentMarginBottom = 9f,
      });
    }

    public override void _Draw() => DrawColoredPolygon([new Vector2(1f, 15f), new Vector2(-11f, 23f), new Vector2(1f, 30f)], UiTheme.Paper);
  }
}
