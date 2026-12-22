namespace OpenPolytopia;

using System;
using System.Threading.Tasks;
using Godot;

/// <summary>The table behind the menus, with a match laid out on it. All the menus share the same one, so going from one to another does not change it.</summary>
public partial class MenuBackdrop : Node3D {
  private const float DISTANCE = 27f;
  private const float SWING = 13f;
  private const float SWING_SECONDS = 70f;

  private static Task<ClientGameState>? _match;
  private static double _time;

  /// <summary>How far the board is moved from the middle of the screen, to leave room for what is in front.</summary>
  [Export] public Vector2 Offset { get; set; }
  [Export(PropertyHint.Range, "-80,-15,1")] public float Pitch { get; set; } = -34f;
  [Export(PropertyHint.Range, "15,60,1")] public float Fov { get; set; } = 30f;

  private Camera3D _camera = null!;
  private Vector3 _middle;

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

    var board = new BoardRenderer();
    AddChild(board);
    board.RenderFull(match);
    board.ShowLabels(false);
    board.UpdateShadowFrustum(DISTANCE);
    _middle = new Vector3(match.WorldSize - 1f, 0f, match.WorldSize - 1f) * 0.5f * BoardRenderer.TILE_SIZE;
  }

  /// <summary>Slowly from one side to the other, as if somebody were thinking about their move.</summary>
  public override void _Process(double delta) {
    _time += delta;
    var yaw = Mathf.DegToRad(45f + (Mathf.Sin((float)(_time * Math.Tau / SWING_SECONDS)) * SWING));
    var view = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.DegToRad(Pitch));
    _camera.Transform = new Transform3D(view, _middle + (view * new Vector3(-Offset.X, -Offset.Y, DISTANCE)));
  }
}
