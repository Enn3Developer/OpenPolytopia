namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A sheet that is being turned: a page on each side, and the tabs glued to it. The two pages are taken in a picture, and
/// a real sheet of paper bends with them on it.
/// </summary>
internal sealed class Leaf {
  private static readonly StringName _front = "front", _back = "back", _turn = "turn", _forward = "forward", _piece = "piece";
  /// <summary>How much is left out of every edge: the last pixel of the paper is half air.</summary>
  private const float TRIM = 0.8f;
  /// <summary>The same numbers as in <c>page.gdshader</c>.</summary>
  private const float LAG = 0.62f, GRIP = 0.20f;
  private const int STEPS = 20;
  /// <summary>A picture is ready this many frames after it has been asked for; without a screen there is nothing to wait for.</summary>
  internal static int Exposure { get; set; } = DisplayServer.GetName() == "headless" ? 0 : 2;

  private readonly SubViewport _frontRoom, _backRoom;
  /// <summary>The paper of the page, and of every tab.</summary>
  private readonly List<ShaderMaterial> _papers = [];
  private float _from, _to, _time, _duration;
  private Func<float, float> _pace = t => t;
  private int _waited;

  /// <summary>The spread that has the front of this sheet on the right, and the one that has its back on the left.</summary>
  public int Before { get; }
  public int After { get; }
  /// <summary>Where it is: 0 lies on the right, 1 on the left.</summary>
  public float Progress { get; private set; }
  /// <summary>Which side it has left from: a corner that is only lifted never gets to the other one.</summary>
  public bool IsFromRight { get; }
  /// <summary>Which side it is going to.</summary>
  public bool IsGoingLeft => _to > 0.5f;
  public bool IsLanded => _time >= _duration && _to is 0f or 1f;
  public bool IsResting => _time >= _duration;
  /// <summary>Whether its pictures are ready: before that, nobody has to know that it is there.</summary>
  public bool IsPrinted => _waited >= Exposure;
  public Node3D Sheet { get; } = new();

  /// <param name="models">Where the sheet of paper is.</param>
  /// <param name="before">See <see cref="Before"/>.</param>
  /// <param name="after">See <see cref="After"/>.</param>
  /// <param name="fromRight">Which side it leaves from.</param>
  /// <param name="front">What is on the side that shows while it lies on the right.</param>
  /// <param name="back">What is on the other one.</param>
  /// <param name="size">How large it is, tabs included.</param>
  /// <param name="pieces">What it's made of: the page and its tabs, seen from the side that lies on the right.</param>
  /// <param name="sharp">Pixels of the screen for each of ours.</param>
  public Leaf(ModelLibrary models, int before, int after, bool fromRight, Control front, Control back, Vector2 size, IEnumerable<Rect2> pieces, float sharp) {
    (Before, After, IsFromRight, Progress) = (before, after, fromRight, fromRight ? 0f : 1f);
    (_frontRoom, _backRoom) = (Room(front, size, sharp), Room(back, size, sharp));
    foreach (var piece in pieces) {
      var paper = (ShaderMaterial)GD.Load<ShaderMaterial>("res://assets/materials/page.tres").Duplicate();
      paper.SetShaderParameter(_front, _frontRoom.GetTexture());
      paper.SetShaderParameter(_back, _backRoom.GetTexture());
      paper.SetShaderParameter(_forward, fromRight ? 1f : 0f);
      // Next to the spine, or to the page, nothing has to be trimmed.
      paper.SetShaderParameter(_piece, new Vector4(piece.Position.X / size.X, (piece.Position.Y + TRIM) / size.Y, (piece.Size.X - TRIM) / size.X, (piece.Size.Y - (TRIM * 2f)) / size.Y));
      _papers.Add(paper);
      Sheet.AddChild(models["table/page"].Place(Colors.White, material: paper, castShadow: false));
    }
    Sheet.Scale = new Vector3(size.X, size.X, size.Y) * OpenBook.UNIT;
  }

  private static SubViewport Room(Control page, Vector2 size, float sharp) {
    var room = new SubViewport {
      Size = (Vector2I)(size * sharp).Ceil(), Size2DOverride = (Vector2I)size, Size2DOverrideStretch = true, TransparentBg = true, Disable3D = true, GuiDisableInput = true,
      RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
    };
    room.AddChild(page);
    return room;
  }

  /// <summary>Puts it on stage: the pages in a corner where nobody looks, the paper in the room where it is filmed.</summary>
  public void Enter(Node backstage, Node stage) {
    backstage.AddChild(_frontRoom);
    backstage.AddChild(_backRoom);
    stage.AddChild(Sheet);
  }

  public void Leave() {
    foreach (var node in (Node[])[_frontRoom, _backRoom, Sheet]) {
      node.GetParent()?.RemoveChild(node);
      node.QueueFree();
    }
  }

  /// <summary>Sends it to a side, or a little above the one where it lies.</summary>
  /// <param name="to">Where, see <see cref="Progress"/>.</param>
  /// <param name="duration">How long it takes from there.</param>
  /// <param name="pace">How it gets there, from 0 to 1.</param>
  /// <param name="delay">How long it waits first.</param>
  public void Go(float to, float duration, Func<float, float> pace, float delay = 0f) {
    (_from, _to, _time, _duration, _pace) = (Progress, to, -delay, duration, pace);
    Film(SubViewport.UpdateMode.Always);
  }

  /// <summary>It stays where it is: its pictures don't have to be taken again and again.</summary>
  public void Hold() => Film(SubViewport.UpdateMode.Disabled);

  private void Film(SubViewport.UpdateMode mode) => (_frontRoom.RenderTargetUpdateMode, _backRoom.RenderTargetUpdateMode) = (mode, mode);

  /// <summary>One more frame has been drawn.</summary>
  public void Expose() => _waited++;

  public void Advance(float delta) {
    _time = Mathf.Min(_time + delta, _duration);
    Progress = _time <= 0f ? _from : _time >= _duration ? _to : Mathf.Lerp(_from, _to, _pace(_time / _duration));
  }

  /// <param name="lift">How far above the pages it is: sheets that lie on each other never share the same place.</param>
  public void Show(float lift) {
    foreach (var paper in _papers) paper.SetShaderParameter(_turn, Progress);
    Sheet.Position = new Vector3(0f, lift, 0f);
  }

  /// <summary>Where a point of the paper is, across the book and above it, with the width of the sheet as a unit.</summary>
  /// <param name="along">How far from the spine it is on the paper.</param>
  /// <param name="down">How far from the top: the corner next to the reader goes first.</param>
  public Vector2 At(float along, float down) {
    var place = Vector2.Zero;
    var piece = along / STEPS;
    var turn = Progress + (GRIP * (down - 0.5f) * 4f * Progress * (1f - Progress) * (IsFromRight ? 1f : -1f));
    for (var i = 0; i < STEPS; i++) {
      var late = IsFromRight ? 1f - ((i + 0.5f) * piece) : (i + 0.5f) * piece;
      var here = Mathf.Clamp((turn * (1f + LAG)) - (LAG * late), 0f, 1f);
      var lean = Mathf.Pi * here * here * (3f - (2f * here));
      place += new Vector2(Mathf.Cos(lean), Mathf.Sin(lean)) * piece;
    }
    return place;
  }
}
