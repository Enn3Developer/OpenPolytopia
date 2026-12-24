namespace OpenPolytopia;

using System.Linq;
using Common;
using Godot;

/// <summary>
/// Puts up the notes of the first match next to what they are about, one at a time, and takes them down when what they
/// say has been done. What to say is up to <see cref="FirstSteps"/>.
/// </summary>
internal sealed partial class StepNotes : Control {
  private const float GAP = 34f, MARGIN = 14f;
  /// <summary>How long it waits after another one, and after the turn has come back.</summary>
  private const double PAUSE = 0.28, LONG_PAUSE = 0.95, GREETING = 1.5;

  /// <summary>Where a note can be, seen from what it's about: the first ones are better.</summary>
  private static readonly Vector2[] _sides = [new(1f, -1f), new(-1f, -1f), new(1f, 0f), new(-1f, 0f), new(0f, -1f), new(1f, 1f), new(-1f, 1f), new(0f, 1f)];

  private readonly GameHud _hud;
  private FirstSteps _steps = new();
  private ClientGameState? _state;
  private (Vector2I? Tile, bool Ground) _selected;
  private Hint? _hint;
  private PaperNote? _note;
  private Tween? _pause;
  private bool _playing;
  private (Rect2 Target, Vector2 Screen, Vector2 Note)? _place;
  /// <summary>The side where it hangs now: it only changes for one that is much better.</summary>
  private int? _side;

  /// <summary>What is being said now.</summary>
  internal Hint? Shown => _hint;
  internal PaperNote? Paper => _note;

  public StepNotes() : this(null!) { }

  public StepNotes(GameHud hud) {
    _hud = hud;
    MouseFilter = MouseFilterEnum.Ignore;
  }

  public override void _Ready() => SetProcess(_note != null);

  public override void _EnterTree() {
    if (Settings.Instance is { } settings) {
      _steps = new FirstSteps(settings.NotesDone);
      settings.Changed += Reconsider;
    }
    if (Rulebook.Instance is { } book) book.Opened += Read;
  }

  public override void _ExitTree() {
    if (Settings.Instance is { } settings) settings.Changed -= Reconsider;
    if (Rulebook.Instance is { } book) book.Opened -= Read;
  }

  /// <summary>Somebody has changed their mind about the notes, maybe in the settings.</summary>
  private void Reconsider() {
    if (Settings.Instance!.NotesDone != _steps.Done) _steps = new FirstSteps(Settings.Instance.NotesDone);
    if (_state != null) Look(_state, _selected.Tile, _selected.Ground);
  }

  private void Read() {
    if (_hint?.Step != Steps.Read) return;
    _steps.Finish(Steps.Read);
    Remember();
  }

  /// <summary>Has another look at the match, after anything has changed.</summary>
  public void Look(ClientGameState state, Vector2I? selected, bool ground) {
    (_state, _selected) = (state, (selected, ground));
    if (Settings.Instance is not { Notes: true } settings) {
      Say(null);
      return;
    }
    var done = _steps.Done;
    var hint = _steps.Look(state, selected, ground);
    var returns = state.IsMyTurn && !_playing;
    _playing = state.IsMyTurn;
    Say(hint, returns);
    // The first match is over, and everybody who gets to the end of one knows how it goes.
    if (state.Over && !state.IsSpectator && state.MyPlayerId != 0) settings.Notes = false;
    else if (_steps.Done != done) Remember();
  }

  private void Remember() {
    if (Settings.Instance is not { } settings || settings.NotesDone == _steps.Done) return;
    if (_steps.IsOver) settings.Notes = false;
    else settings.NotesDone = _steps.Done;
  }

  private void Say(Hint? hint, bool greets = false) {
    if (hint == _hint) return;
    var done = _hint is { } old && _steps.Done.HasFlag(old.Step);
    _note?.Leave(done);
    (_hint, _note, _place, _side) = (hint, null, null, null);
    _pause?.Kill();
    SetProcess(false);
    if (hint == null || !IsInsideTree()) return;
    _pause = CreateTween();
    _pause.TweenInterval(greets ? GREETING : done ? LONG_PAUSE : PAUSE);
    _pause.TweenCallback(Callable.From(() => PutUp(hint)));
  }

  internal void PutUp(Hint hint) {
    _note = new PaperNote(hint.Words, () => {
      _steps.Finish(hint.Step);
      Remember();
      Reconsider();
    }, () => Settings.Instance!.Notes = false);
    AddChild(_note);
    _note.Visible = false;
    SetProcess(true);
  }

  // Where it hangs --------------------------------------------------------------------------------------------------------

  /// <summary>The board moves under the notes, and buttons come and go: whoever points at something has to follow it.</summary>
  public override void _Process(double delta) {
    if (_note is not { } note || _hint is not { } hint) return;
    // A note about something that can't be seen would only be in the way.
    if (TargetOf(hint) is not { } target || !new Rect2(Vector2.Zero, Size).HasPoint(target.GetCenter())) {
      note.Visible = false;
      return;
    }
    var place = (target, Size, note.Size);
    if (_place == place && note.Visible) return;
    // The paper gets its size a moment after its words: until then no side is better than another.
    if (_place?.Note != note.Size) _side = null;
    _place = place;
    var spot = Spotted(target, note.Size);
    var middle = target.GetCenter();
    var near = middle.Clamp(spot, spot + note.Size);
    // As far as the edge of what it's about, but never a very long nose.
    var way = middle - near;
    var reach = way.Length() - (Mathf.Min(target.Size.X, target.Size.Y) * 0.42f);
    note.Settle(spot, reach < 6f ? null : near + (way.Normalized() * Mathf.Min(reach, GAP * 2f)));
    if (note.Visible) return;
    note.Visible = true;
    note.Arrive();
    _steps.Show(hint.Step);
  }

  private Rect2? TargetOf(Hint hint) {
    if (hint.Spot != Spot.Tile) return _hud.PlaceOf(hint.Spot);
    if (GetViewport().GetCamera3D() is not { } camera) return null;
    var corner = new Vector3(hint.Tile.X, 0f, hint.Tile.Y) * BoardRenderer.TILE_SIZE;
    var middle = camera.UnprojectPosition(corner);
    var half = camera.UnprojectPosition(corner + (new Vector3(0.5f, 0f, -0.5f) * BoardRenderer.TILE_SIZE)).X - middle.X;
    // Pieces and trees stand on it.
    return new Rect2(middle.X - half, middle.Y - (half * 0.95f), half * 2f, half * 1.45f);
  }

  /// <summary>The best place for a note: on the screen, next to what it's about, and not in front of anything that matters.</summary>
  private Vector2 Spotted(Rect2 target, Vector2 size) {
    var screen = new Rect2(MARGIN, MARGIN + 24f, Size.X - (MARGIN * 2f), Size.Y - (MARGIN * 2f) - 24f);
    var taken = _hud.Taken().Append(target).ToList();
    if (_hint is { Spot: Spot.Tile } hint && _selected is { Tile: { } picked, Ground: false } && picked != hint.Tile)
      taken.AddRange(_state!.GetReachableTiles(picked).Append(picked).Select(tile => TargetOf(hint with { Tile = tile })).OfType<Rect2>());
    Rect2 At(Vector2 side) {
      // At the corners it can come a little closer.
      var way = (target.Size * (side.X != 0f && side.Y != 0f ? 0.30f : 0.5f)) + (size * 0.5f) + new Vector2(GAP, GAP);
      return new Rect2(target.GetCenter() - (size * 0.5f) + (side * way), size);
    }
    // Where there is no room it's pushed back into the screen, and that's where it could cover something.
    Rect2 Inside(Rect2 place) => place with { Position = place.Position.Clamp(screen.Position, (screen.End - size).Max(screen.Position)) };
    var costs = _sides.Select((side, order) => {
      var (wanted, place) = (At(side), Inside(At(side)));
      return (((size.X * size.Y) - wanted.Intersection(place).Area) * 0.5f) + (taken.Sum(part => place.Intersection(part).Area) * 3f) + (order * 600f);
    }).ToList();
    if (_side is not { } now || costs[now] > costs.Min() + (size.X * size.Y * 0.3f)) _side = costs.IndexOf(costs.Min());
    return Inside(At(_sides[_side.Value])).Position;
  }
}
