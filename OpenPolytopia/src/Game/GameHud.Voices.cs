namespace OpenPolytopia;

using System;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>
/// What is said at the table, next to the head of who says it, people and bots alike. It stays as long as it takes to read
/// it, and the chat keeps it for later.
/// </summary>
public partial class GameHud {
  private const int MOST_VOICES = 3;
  private const float VOICES_TOP = 104f, VOICE_WIDTH = 272f;
  private const double READING_SECONDS = 2.6, SECONDS_PER_LETTER = 0.06;

  private VBoxContainer _voices = null!;

  private void BuildVoices() {
    _voices = Ui.Column(10);
    Pin(_voices, Control.LayoutPreset.TopLeft, VOICES_TOP, _top);
  }

  private void ShowVoice(GamePlayerData player, string text) {
    while (_voices.GetChildCount() >= MOST_VOICES) {
      var oldest = _voices.GetChild(0);
      _voices.RemoveChild(oldest);
      oldest.QueueFree();
    }
    var color = TechCatalog.PlayerColor(player.PlayerId);
    var head = new Medallion(50f, color, PortraitStudio.Head((TribeType)player.Tribe, color)) { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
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
    head.PivotOffset = new Vector2(25f, 50f);
    var life = voice.CreateTween();
    life.TweenProperty(head, "scale", Vector2.One, 0.22).From(new Vector2(0.7f, 0.7f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    life.Parallel().TweenProperty(bubble, "modulate", Colors.White, 0.12).SetDelay(0.08);
    life.Parallel().TweenProperty(bubble, "scale", Vector2.One, 0.3).SetDelay(0.08).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    life.TweenInterval(READING_SECONDS + (text.Length * SECONDS_PER_LETTER));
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
