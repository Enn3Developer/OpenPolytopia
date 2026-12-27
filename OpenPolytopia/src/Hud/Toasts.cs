namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What everybody should notice, one piece of news after the other. Each stays for as long as it takes to read it.</summary>
internal sealed partial class Toasts : PanelContainer {
  private const float FADE_IN = 0.16f, STAYS = 2.6f, STAYS_WHEN_OTHERS_WAIT = 1.5f, FADE_OUT = 0.40f;
  private const int MOST_WAITING = 5;

  private readonly Queue<(string Message, Color Accent)> _waiting = new();
  private readonly TextureRect _dot = Ui.Icon("dot", 14f, UiTheme.Sea);
  private readonly Label _words = Ui.Text("", "OnWoodStrong");
  private bool _isTalking;

  /// <summary>What nobody has had the time to read yet.</summary>
  internal IEnumerable<string> Waiting => _waiting.Select(news => news.Message);

  public Toasts() {
    (ThemeTypeVariation, MouseFilter, Visible) = ("Toast", MouseFilterEnum.Ignore, false);
    AddChild(Ui.Row(11, _dot, _words));
  }

  public void Say(string message, Color accent) {
    if (_waiting.Count >= MOST_WAITING) _waiting.Dequeue();
    _waiting.Enqueue((message, accent));
    if (!_isTalking) SayNext();
  }

  /// <summary>Forgets the news that nobody has had the time to read, except for the last.</summary>
  public void Skip() {
    while (_waiting.Count > 1) _waiting.Dequeue();
  }

  private void SayNext() {
    _isTalking = Visible = _waiting.TryDequeue(out var next);
    if (!_isTalking) return;
    (_words.Text, _dot.Modulate, Modulate) = (next.Message, next.Accent, Colors.Transparent);
    var life = CreateTween();
    life.TweenProperty(this, "modulate", Colors.White, FADE_IN).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    life.TweenInterval(_waiting.Count > 0 ? STAYS_WHEN_OTHERS_WAIT : STAYS);
    life.TweenProperty(this, "modulate:a", 0f, FADE_OUT).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    life.TweenCallback(Callable.From(SayNext));
  }
}

/// <summary>Tells everybody whose turn begins.</summary>
internal sealed partial class TurnBanner : PanelContainer {
  private const float FADE_IN = 0.24f, STAYS = 1.1f, FADE_OUT = 0.35f;

  private readonly Label _title = Ui.Text("", "Display", align: HorizontalAlignment.Center), _subtitle = Ui.Text("", "Heading", align: HorizontalAlignment.Center);
  private Tween? _life;

  public TurnBanner() {
    (ThemeTypeVariation, MouseFilter, Visible) = ("Ribbon", MouseFilterEnum.Ignore, false);
    AddChild(Ui.Column(-8, _title, _subtitle));
  }

  public void Announce(string title, string subtitle, Color accent) {
    _life?.Kill();
    var ground = UiTheme.Ground(accent);
    (_title.Text, _subtitle.Text, SelfModulate) = (title, subtitle, ground);
    foreach (var words in (Label[])[_title, _subtitle]) words.Paint(UiTheme.TextOn(ground));
    Visible = true;
    (PivotOffset, Modulate, Scale) = (GetCombinedMinimumSize() * 0.5f, Colors.Transparent, new Vector2(0.8f, 0.8f));

    _life = CreateTween();
    _life.TweenProperty(this, "modulate", Colors.White, FADE_IN * 0.7f);
    _life.Parallel().TweenProperty(this, "scale", Vector2.One, FADE_IN).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    _life.TweenInterval(STAYS);
    _life.TweenProperty(this, "modulate:a", 0f, FADE_OUT).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _life.TweenCallback(Callable.From(Hide));
  }
}
