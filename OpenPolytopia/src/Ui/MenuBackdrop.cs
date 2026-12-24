namespace OpenPolytopia;

using System;
using System.Threading.Tasks;
using Godot;

/// <summary>The table behind the menus, with a match laid out on it. All the menus share the same one, so going from one to another does not change it.</summary>
public partial class MenuBackdrop : Node3D {
  private const float DISTANCE = 27f;
  private const float YAW = 45f, SWING = 13f;
  private const float SWING_SECONDS = 70f;
  /// <summary>Whoever has a parcel on the table looks that way, and around it a little. It takes some seconds to change one's mind.</summary>
  private const float PARCEL_VIEW = 49.5f, PARCEL_SWING = 3f, CHANGE_SECONDS = 7f;
  /// <summary>Where a parcel goes: on the cloth in front of the board, below what is written on the left.</summary>
  private static readonly Vector3 _parcelPlace = new(6.0f, -0.44f, 18.7f);
  private const float PARCEL_YAW = 27f;

  private static Task<ClientGameState>? _match;
  private static double _time;
  /// <summary>From 0 to 1, how much the parcel has to do with where one looks.</summary>
  private static float _curious;

  /// <summary>How far the board is moved from the middle of the screen, to leave room for what is in front.</summary>
  [Export] public Vector2 Offset { get; set; }
  [Export(PropertyHint.Range, "-80,-15,1")] public float Pitch { get; set; } = -34f;
  [Export(PropertyHint.Range, "15,60,1")] public float Fov { get; set; } = 30f;

  private Camera3D _camera = null!;
  private BoardRenderer? _board;
  private Parcel? _parcel;
  private Vector3 _middle;

  /// <summary>Where the parcel is on the screen. Nothing if there is none.</summary>
  internal Rect2? ParcelOnScreen => _parcel?.OnScreen(_camera);

  public override void _Ready() {
    _camera = new Camera3D { Fov = Fov, Near = 1f, Far = 90f, Current = true };
    AddChild(_camera);
    _ = ShowMatchAsync();
    _Process(0.0);
  }

  private async Task ShowMatchAsync() {
    _match ??= Task.Run(MenuBoard.LayAsync);
    ClientGameState match;
    try {
      match = await _match;
    }
    catch (Exception e) {
      _match = null;
      GD.PushWarning($"no match on the table of the menu: {e.Message}");
      return;
    }
    if (!IsInstanceValid(this) || !IsInsideTree()) return;

    var board = _board = new BoardRenderer();
    AddChild(board);
    board.RenderFull(match);
    board.ShowLabels(false);
    board.UpdateShadowFrustum(DISTANCE);
    _middle = new Vector3(match.WorldSize - 1f, 0f, match.WorldSize - 1f) * 0.5f * BoardRenderer.TILE_SIZE;
  }

  // A parcel ------------------------------------------------------------------------------------------------------------

  /// <summary>Puts a parcel on the table, or takes it away.</summary>
  /// <param name="version">What is on its tag; null if there is none.</param>
  /// <param name="lands">Whether somebody is there to see it arrive. Otherwise it has been there for a while.</param>
  internal void ShowParcel(string? version, bool lands) {
    if (version == null) {
      _parcel?.QueueFree();
      _parcel = null;
      return;
    }
    var isNew = _parcel == null;
    if (_parcel == null) {
      AddChild(_parcel = new Parcel(new ModelLibrary()) { Name = "Parcel", Position = _parcelPlace, RotationDegrees = new Vector3(0f, PARCEL_YAW, 0f) });
      _parcel.Landed += strength => _board?.Things.Shake(_parcelPlace, strength);
    }
    _parcel.Address(version);
    if (isNew && lands) _parcel.Arrive();
  }

  /// <summary>Somebody has touched it.</summary>
  internal void TouchParcel() => _parcel?.Poke();

  /// <summary>Slowly from one side to the other, as if somebody were thinking about their move.</summary>
  public override void _Process(double delta) {
    _time += delta;
    _curious = Mathf.MoveToward(_curious, _parcel == null ? 0f : 1f, (float)delta / CHANGE_SECONDS);
    var (view, swing) = (Mathf.Lerp(YAW, PARCEL_VIEW, _curious), Mathf.Lerp(SWING, PARCEL_SWING, _curious));
    var yaw = Mathf.DegToRad(view + (Mathf.Sin((float)(_time * Math.Tau / SWING_SECONDS)) * swing));
    var eyes = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.DegToRad(Pitch));
    _camera.Transform = new Transform3D(eyes, _middle + (eyes * new Vector3(-Offset.X, -Offset.Y, DISTANCE)));
  }
}
