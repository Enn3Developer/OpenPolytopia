namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Who is winning: planks in the colors of the players that grow with their points, and overtake each other.</summary>
public sealed partial class ReplayRace : Control {
  private const float WIDTH = 330f;
  private const float ROW = 48f;
  private const float TIGHT_ROW = 38f;
  private const int CROWD = 8;
  private const float SHORTEST = 150f;
  private const float LONGEST = 236f;
  private const float SPEED = 9f;

  private readonly List<Plank> _planks = [];

  public ReplayRace() {
    MouseFilter = MouseFilterEnum.Ignore;
    CustomMinimumSize = new Vector2(WIDTH, 0f);
  }

  public void Show(IReadOnlyList<ReplayPlayerMeta> players) {
    Ui.Clear(this);
    _planks.Clear();
    var row = players.Count > CROWD ? TIGHT_ROW : ROW;
    foreach (var player in players) {
      var plank = new Plank(player, row);
      _planks.Add(plank);
      AddChild(plank);
    }
    CustomMinimumSize = new Vector2(WIDTH, row * players.Count);
  }

  /// <summary>Tells how things are now; the planks get there on their own, or at once when the match has jumped.</summary>
  public void Refresh(ClientGameState state, bool atOnce) {
    var best = Math.Max(1, _planks.Max(plank => state.GetPlayer(plank.Player)?.Score ?? 0));
    foreach (var plank in _planks) {
      var player = state.GetPlayer(plank.Player);
      plank.Score = Math.Max(0, player?.Score ?? 0);
      plank.Length = Mathf.Lerp(SHORTEST, LONGEST, plank.Score / (float)best);
      plank.Alive = player?.Alive ?? false;
      plank.OnTheMove = !state.Over && state.CurrentPlayerId == plank.Player;
    }
    var place = 0;
    foreach (var plank in _planks.OrderByDescending(plank => plank.Alive).ThenByDescending(plank => plank.Score).ThenBy(plank => plank.Player)) plank.Place = place++;
    if (atOnce) foreach (var plank in _planks) plank.Settle(1f);
  }

  public override void _Process(double delta) {
    var step = 1f - Mathf.Exp(-SPEED * (float)delta);
    foreach (var plank in _planks) plank.Settle(step);
  }

  private sealed partial class Plank : Control {
    private const int FONT = 18;
    private const float PULLED_OUT = 14f;

    private readonly string _name = "";
    private readonly Color _ground;
    private readonly float _row;
    private readonly float _head;
    private readonly byte _team;
    private float _length = SHORTEST;
    private float _score;

    public uint Player { get; }
    public int Score { get; set; }
    public float Length { get; set; } = SHORTEST;
    public int Place { get; set; }
    public bool Alive { get; set; } = true;
    public bool OnTheMove { get; set; }

    public Plank() { }

    public Plank(ReplayPlayerMeta player, float row) {
      var color = TechCatalog.ColorOf(player.PlayerId, player.Paint);
      (Player, _row, _head, _team) = (player.PlayerId, row, row - 2f, player.TeamId);
      _name = string.IsNullOrWhiteSpace(player.Name) ? $"Player {player.PlayerId}" : player.Name;
      _ground = UiTheme.Ground(color);
      MouseFilter = MouseFilterEnum.Ignore;
      Size = new Vector2(WIDTH, row);
      var tribe = Enum.IsDefined((TribeType)player.Tribe) ? (TribeType)player.Tribe : TribeType.Imperius;
      var medallion = new Medallion(_head, color, PortraitStudio.Head(tribe, color));
      AddChild(medallion);
      medallion.Size = new Vector2(_head, _head);
    }

    /// <summary>Goes some of the way to where it has to be.</summary>
    public void Settle(float step) {
      Position = Position.Lerp(new Vector2(OnTheMove ? PULLED_OUT : 0f, Place * _row), step);
      Modulate = Modulate.Lerp(Alive ? Colors.White : new Color(0.62f, 0.62f, 0.62f, 0.62f), step);
      var (length, score) = (Mathf.Lerp(_length, Length, step), Mathf.Abs(Score - _score) < 1f ? Score : Mathf.Lerp(_score, Score, step));
      if (Mathf.Abs(length - _length) < 0.05f && score == _score) return;
      (_length, _score) = (length, score);
      QueueRedraw();
    }

    public override void _Draw() {
      var font = GetThemeFont("font", "BadgeLabel");
      var tall = _row - 12f;
      var top = (_row - tall) * 0.5f;
      var middle = top + (tall * 0.5f) - 1.5f;
      var baseline = middle + ((font.GetAscent(FONT) - font.GetDescent(FONT)) * 0.5f);
      var plank = new Rect2(_head * 0.5f, top, _length - (_head * 0.5f), tall);
      DrawStyleBox(UiTheme.Sign(_ground), plank);
      var room = plank.End.X - _head - 14f - (_team > 0 ? 30f : 0f);
      DrawString(font, new Vector2(_head + 6f, baseline), Fit(font, _name, room), HorizontalAlignment.Left, -1, FONT, UiTheme.TextOn(_ground));
      if (_team > 0) {
        DrawStyleBox(UiTheme.Sign(UiTheme.Ground(BoardRenderer.TeamColor(_team))), new Rect2(plank.End.X - 33f, top + 5f, 26f, tall - 12f));
        DrawString(font, new Vector2(plank.End.X - 29f, baseline - 1f), $"T{_team}", HorizontalAlignment.Left, -1, FONT - 3, UiTheme.Cream);
      }
      var points = Alive ? $"{Mathf.RoundToInt(_score)}" : "out";
      var at = new Vector2(plank.End.X + 9f, baseline);
      DrawStringOutline(font, at, points, HorizontalAlignment.Left, -1, FONT + 1, 7, UiTheme.InkDeep);
      DrawString(font, at, points, HorizontalAlignment.Left, -1, FONT + 1, UiTheme.Cream);
    }

    private static string Fit(Font font, string text, float room) {
      if (font.GetStringSize(text, HorizontalAlignment.Left, -1, FONT).X <= room) return text;
      while (text.Length > 1 && font.GetStringSize(text + "…", HorizontalAlignment.Left, -1, FONT).X > room) text = text[..^1];
      return text.TrimEnd() + "…";
    }
  }
}
