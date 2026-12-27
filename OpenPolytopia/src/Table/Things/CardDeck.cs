namespace OpenPolytopia;

using System;
using Godot;

/// <summary>A deck of cards that have something to say. One of them is turned over at every touch.</summary>
internal sealed partial class CardDeck : TableThing {
  private const float THICK = 0.008f, TOP = 0.1485f + 0.018f, LIFT = 0.62f;
  /// <summary>Where the cards that have been read are.</summary>
  private static readonly Transform3D _read = new(new Basis(Vector3.Up, Mathf.DegToRad(38f)), new Vector3(0.62f, THICK, 0.30f));

  private static readonly StringName _tint = "tint";
  private static readonly Color[] _paints = [Color.FromHtml("#3DA3BC"), Color.FromHtml("#6CA04B"), Color.FromHtml("#B2503A"), Color.FromHtml("#7A57A5"), Color.FromHtml("#DF8338"), Color.FromHtml("#2D8989")];

  private readonly Track _track = null!;
  private readonly Node3D _card = null!, _last = null!;
  private int _paint;

  /// <summary>A card has been turned, and can be read. It comes with the color of its picture.</summary>
  public event Action<Color>? CardRead;

  public CardDeck() { }

  public CardDeck(ModelLibrary models) {
    Add(models["table/deck"]);
    _last = Add(models["table/card"], _paints[0]);
    _last.Transform = _read;
    _card = Add(models["table/card"], _paints[1]);
    _card.Visible = false;
    Body = new Aabb(new Vector3(-0.40f, 0f, -0.55f), new Vector3(1.42f, 0.20f, 1.40f));
    _track = AddTrack();
  }

  private static void Paint(Node3D card, Color paint) {
    foreach (var child in card.GetChildren()) (child as GeometryInstance3D)?.SetInstanceShaderParameter(_tint, paint);
  }

  /// <summary>The top one comes up, turns over on its way and falls on the ones that have been read.</summary>
  public override void Touch() {
    if (IsMoving) return;
    _paint = (_paint + Random.Shared.Next(1, _paints.Length)) % _paints.Length;
    Paint(_card, _paints[_paint]);
    // Face down on the deck; the axis that it turns around goes with it.
    var from = new Vector3(0f, TOP, 0f);
    var to = _read.Origin + new Vector3(0f, THICK * 2f, 0f);
    void At(float t) {
      var (over, along) = (Mathf.SmoothStep(0.12f, 0.80f, t), Mathf.SmoothStep(0.05f, 0.95f, t));
      var turn = new Basis(Vector3.Up, Mathf.DegToRad(38f * along)) * new Basis(Vector3.Back, Mathf.Pi * (1f - over));
      // The sine of π is a hair below zero, and a root of that is nowhere.
      var height = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.Pi)), 0.8f);
      _card.Transform = new Transform3D(turn, from.Lerp(to, along) + new Vector3(0f, LIFT * height, 0f));
    }
    At(0f);
    _card.Visible = true;
    SoundManager.Instance?.PlayCard();
    _track.Then(0.30f, t => At(0.5f * t)).Then(() => CardRead?.Invoke(_paints[_paint])).Then(0.30f, t => At(0.5f + (0.5f * t)));
    _track.Then(() => {
      Paint(_last, _paints[_paint]);
      _card.Visible = false;
    });
  }
}
