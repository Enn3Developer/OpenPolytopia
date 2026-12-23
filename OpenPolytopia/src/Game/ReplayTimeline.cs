namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A match in a strip of painted wood: the turns go from left to right, and every player has as much of the height as
/// they had of the points. What is still to come lies in the shade. Clicking on it, or dragging, goes to that moment.
/// </summary>
public sealed partial class ReplayTimeline : Control {
  /// <summary>How things stood at a moment, which goes from 0 to 1.</summary>
  public readonly record struct Sample(float At, uint Turn, int[] Scores);

  private const float HEIGHT = 44f;
  private const float RIM = 5f;
  private const int FILM_WIDTH = 1200;
  private const int FILM_HEIGHT = 60;

  private readonly CarvedBox _groove = new() { Face = Color.FromHtml("#2C1C14"), Light = Color.FromHtml("#1B100B"), Side = Color.FromHtml("#7A5740"), Cut = 9f, Bevel = 2f, Depth = 2f };
  private static readonly Color _shade = new(0.36f, 0.33f, 0.34f);

  private IReadOnlyList<Sample> _samples = [];
  private ImageTexture? _film;
  private float _moment;
  private bool _dragging;

  /// <summary>The player wants to see another moment of the match.</summary>
  public event Action<float>? OnPicked;

  /// <summary>Where the match is, from 0 to 1.</summary>
  public float Moment {
    get => _moment;
    set {
      if (Mathf.IsEqualApprox(_moment, value)) return;
      _moment = Mathf.Clamp(value, 0f, 1f);
      QueueRedraw();
    }
  }

  public ReplayTimeline() {
    CustomMinimumSize = new Vector2(320f, HEIGHT);
    SizeFlagsHorizontal = SizeFlags.ExpandFill;
    SizeFlagsVertical = SizeFlags.ShrinkCenter;
    MouseDefaultCursorShape = CursorShape.PointingHand;
    TextureFilter = TextureFilterEnum.LinearWithMipmaps;
  }

  public void Show(IReadOnlyList<Sample> samples, IReadOnlyList<Color> colors) {
    _samples = samples;
    _film = samples.Count == 0 || colors.Count == 0 ? null : ImageTexture.CreateFromImage(Paint(samples, colors));
    _moment = 0f;
    QueueRedraw();
  }

  private static Image Paint(IReadOnlyList<Sample> samples, IReadOnlyList<Color> colors) {
    var shares = samples.Select(sample => {
      var total = sample.Scores.Sum(score => Math.Max(0, score));
      return sample.Scores.Select(score => total == 0 ? 1f / colors.Count : Math.Max(0, score) / (float)total).ToArray();
    }).ToList();
    var film = Image.CreateEmpty(FILM_WIDTH, FILM_HEIGHT, false, Image.Format.Rgb8);
    var next = 0;
    for (var x = 0; x < FILM_WIDTH; x++) {
      var at = x / (FILM_WIDTH - 1f);
      while (next < samples.Count && samples[next].At <= at) next++;
      var (left, right) = (Math.Max(0, next - 1), Math.Min(next, samples.Count - 1));
      var gap = samples[right].At - samples[left].At;
      var way = gap <= 0f ? 0f : (at - samples[left].At) / gap;
      var top = 0f;
      for (var player = 0; player < colors.Count; player++) {
        var share = Mathf.Lerp(shares[left][player], shares[right][player], way) * FILM_HEIGHT;
        var (from, to) = (Mathf.RoundToInt(top), player == colors.Count - 1 ? FILM_HEIGHT : Mathf.RoundToInt(top + share));
        if (to > from) {
          film.FillRect(new Rect2I(x, from, 1, to - from), colors[player]);
          // A thin line of light between one and the next, as if they were strips of different wood.
          film.SetPixel(x, from, colors[player].Lightened(0.35f));
          film.SetPixel(x, to - 1, colors[player].Darkened(0.35f));
        }
        top += share;
      }
    }
    return film;
  }

  /// <summary>The turn that was being played at a moment.</summary>
  private uint TurnAt(float moment) {
    var turn = _samples.Count > 0 ? _samples[0].Turn : 0u;
    foreach (var sample in _samples) {
      if (sample.At > moment) break;
      turn = sample.Turn;
    }
    return turn;
  }

  private float MomentAt(float x) => Mathf.Clamp((x - RIM) / Mathf.Max(1f, Size.X - (RIM * 2f)), 0f, 1f);

  public override string _GetTooltip(Vector2 atPosition) => _film == null ? "" : $"Turn {TurnAt(MomentAt(atPosition.X))}";

  public override void _GuiInput(InputEvent @event) {
    switch (@event) {
      case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
        _dragging = button.Pressed && _film != null;
        if (_dragging) OnPicked?.Invoke(MomentAt(button.Position.X));
        AcceptEvent();
        break;
      case InputEventMouseMotion motion when _dragging:
        OnPicked?.Invoke(MomentAt(motion.Position.X));
        AcceptEvent();
        break;
    }
  }

  public override void _Draw() {
    DrawStyleBox(_groove, new Rect2(Vector2.Zero, Size));
    if (_film == null) return;
    var inside = new Rect2(RIM, RIM, Size.X - (RIM * 2f), Size.Y - (RIM * 2f) - 2f);
    var film = _film.GetSize();
    var seen = inside.Size.X * _moment;
    DrawTextureRectRegion(_film, inside, new Rect2(Vector2.Zero, film), _shade);
    if (seen > 0.5f) DrawTextureRectRegion(_film, new Rect2(inside.Position, new Vector2(seen, inside.Size.Y)), new Rect2(0f, 0f, film.X * _moment, film.Y));
    foreach (var sample in _samples) {
      if (sample.Turn % 5 != 0 || sample.At is <= 0f or >= 1f) continue;
      var x = inside.Position.X + (inside.Size.X * sample.At);
      DrawLine(new Vector2(x, inside.Position.Y), new Vector2(x, inside.End.Y), new Color(UiTheme.InkDeep, 0.40f), 1.5f);
    }
    DrawStyleBox(UiTheme.Sign(UiTheme.BrassLight), new Rect2(inside.Position.X + seen - 5f, -4f, 11f, Size.Y + 7f));
  }
}
