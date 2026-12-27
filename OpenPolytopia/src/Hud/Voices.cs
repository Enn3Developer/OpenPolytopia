namespace OpenPolytopia;

using System;
using Common.Network.Packets;
using Godot;

/// <summary>
/// What is said at the table, next to the head of who says it, people and bots alike. It stays as long as it takes to read
/// it, and the chat keeps it for later.
/// </summary>
internal sealed partial class Voices : VBoxContainer {
  public const float TOP = 104f;
  private const int MOST = 3;
  private const float WIDTH = 272f, HEAD = 50f;
  private const double READING_SECONDS = 2.6, SECONDS_PER_LETTER = 0.06, TOKEN_SECONDS = 4.2;

  /// <summary>Somebody wants to read again what has been said.</summary>
  public event Action? Pressed;

  public Voices() {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", 10);
  }

  /// <summary>Somebody has thrown a token on their coaster.</summary>
  /// <param name="player">Who.</param>
  /// <param name="token">Its model.</param>
  public void Throw(GamePlayerData player, string token) {
    var (head, color) = Speaker(player);
    var voice = Ui.Row(4, head, new TossedToken("tokens/" + token, color));
    AddChild(voice);
    var life = Speak(voice, head);
    life.TweenInterval(TOKEN_SECONDS);
    Leave(voice, life);
  }

  public void Say(GamePlayerData player, string text) {
    var (head, color) = Speaker(player);
    head.SizeFlagsVertical = SizeFlags.ShrinkBegin;
    var words = Ui.Paragraph(text);
    words.CustomMinimumSize = new Vector2(Mathf.Min(WIDTH, 34f + (text.Length * 8.4f)), 0f);
    var bubble = new Bubble();
    bubble.AddChild(Ui.Column(-3, Ui.Text(People.NameOf(player), "Pill", UiTheme.OnPaper(color).Darkened(0.2f)), words));
    var voice = Ui.Row(14, head, bubble);
    (voice.MouseDefaultCursorShape, voice.MouseFilter) = (CursorShape.PointingHand, MouseFilterEnum.Stop);
    voice.GuiInput += ev => {
      if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Pressed?.Invoke();
    };
    AddChild(voice);

    // It comes out of the mouth of who speaks, more or less.
    bubble.Resized += () => bubble.PivotOffset = new Vector2(-14f, 24f);
    (bubble.Scale, bubble.Modulate) = (new Vector2(0.4f, 0.4f), Colors.Transparent);
    var life = Speak(voice, head);
    life.Parallel().TweenProperty(bubble, "modulate", Colors.White, 0.12).SetDelay(0.08);
    life.Parallel().TweenProperty(bubble, "scale", Vector2.One, 0.3).SetDelay(0.08).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    life.TweenInterval(READING_SECONDS + (text.Length * SECONDS_PER_LETTER));
    Leave(voice, life);
  }

  /// <summary>The head of who speaks, once the oldest voice has made room for it.</summary>
  private (Medallion Head, Color Color) Speaker(GamePlayerData player) {
    while (GetChildCount() >= MOST) {
      var oldest = GetChild(0);
      RemoveChild(oldest);
      oldest.QueueFree();
    }
    var color = TechCatalog.ColorOf(player.PlayerId, player.Paint);
    return (new Medallion(HEAD, color, PortraitStudio.Head(Edition.Of(player), color)) { SizeFlagsVertical = SizeFlags.ShrinkCenter }, color);
  }

  /// <summary>The head comes up first.</summary>
  private static Tween Speak(Control voice, Control head) {
    head.PivotOffset = new Vector2(HEAD * 0.5f, HEAD);
    var life = voice.CreateTween();
    life.TweenProperty(head, "scale", Vector2.One, 0.22).From(new Vector2(0.7f, 0.7f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    return life;
  }

  private static void Leave(Control voice, Tween life) {
    life.TweenProperty(voice, "modulate:a", 0f, 0.35);
    life.TweenCallback(Callable.From(voice.QueueFree));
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
