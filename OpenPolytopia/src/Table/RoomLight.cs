namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the player wants the light on the table to be.</summary>
public enum TableLight { LikeOutside, Day, Evening, Night }

/// <summary>
/// The light in the room. It follows the hour of the computer, unless the player wants it to stay as it is. When it gets dark
/// there is a candle on the table; if somebody puts it out, there is still the moon.
/// </summary>
public partial class RoomLight : Node3D {
  private const string LOOKS = "res://assets/stage/look_";
  private const string MOON = "moon";
  /// <summary>Seconds between one look at the clock and the next.</summary>
  internal const double BETWEEN_GLANCES = 20.0;
  /// <summary>How long the light takes to change when somebody wants it to.</summary>
  private const float FADE = 1.1f, BREATH = 0.35f;
  /// <summary>How much of the night there has to be for somebody to light the candle.</summary>
  private const float DUSK = 0.45f;

  private static readonly StringName _pool = "lamp_color", _dark = "dark_color", _candlelight = "candlelight", _spread = "spread", _candlePlace = "candle", _lanternPlace = "lantern", _lanternLight = "lantern_light", _dusk = "dusk", _source = "source", _near = "near", _far = "far";

  /// <summary>Whether the candle is lit; null when nobody has touched it since dusk or dawn. It's the same table everywhere.</summary>
  private static bool? _candle;
  private static bool _wasDark;
  /// <summary>
  /// They are never let go: when the garbage collector throws one away while the next table takes it out of the cache of the
  /// engine, it's broken for good.
  /// </summary>
  private static readonly Dictionary<string, RoomLook> _looks = [];

  private DirectionalLight3D _lamp = null!;
  private Godot.Environment _environment = null!;
  private ProceduralSkyMaterial _sky = null!;
  private MeshInstance3D _veil = null!;
  private ShaderMaterial _veilPaint = null!;
  private Transform3D _lampByDay;
  private float _span = 14f;
  private Vector3 _lantern;
  private Color _tint = Colors.White;
  private (Daylight Outside, bool Lit)? _now;
  private (RoomLook Look, float Flame) _shown;
  private Tween? _change;

  /// <summary>The light comes from another side: whatever depends on where the shadows fall has to be worked out again.</summary>
  public event Action? Turned;
  /// <summary>Some time has gone by, and it may be another day.</summary>
  public event Action? Glanced;
  /// <summary>Somebody has lit the candle, or it has gone out.</summary>
  public event Action? CandleChanged;

  /// <summary>Which way the light goes.</summary>
  public Vector3 Direction => -_lamp.Basis.Z;
  public DirectionalLight3D Lamp => _lamp;
  /// <summary>The cloth on the table, which has the light painted on it.</summary>
  public ShaderMaterial? Cloth {
    get;
    set {
      field = value;
      Spread();
      if (_now != null) Apply(_shown.Look, _shown.Flame);
    }
  }

  /// <summary>Which cloth it is: the one that the player likes.</summary>
  private void Spread() {
    var look = Settings.Instance?.Look ?? TableLook.Usual;
    _tint = look.ClothOf.Hue;
    if (Cloth is { } table) look.ClothOf.Dress(table, look.Weave);
  }

  private static Daylight Outside => Settings.Instance?.Light switch {
    TableLight.Day => Daylight.Always(DayPart.Day),
    TableLight.Evening => Daylight.Always(DayPart.Evening),
    TableLight.Night => Daylight.Always(DayPart.Night),
    _ => Daylight.At(TableClock.Now, TimeZoneInfo.Local),
  };
  public static bool IsDark => Outside.Darkness > DUSK;
  public static bool IsCandleLit => _candle ?? IsDark;

  public override void _Ready() {
    _lamp = GetNode<DirectionalLight3D>("Lamp");
    _lampByDay = _lamp.Transform;
    _environment = GetNode<WorldEnvironment>("Room").Environment;
    _sky = (ProceduralSkyMaterial)_environment.Sky.SkyMaterial;
    _veil = GetNode<MeshInstance3D>("Dusk");
    _veil.MaterialOverride = _veilPaint = (ShaderMaterial)_veil.MaterialOverride.Duplicate();
    var glance = new Timer { WaitTime = BETWEEN_GLANCES, Autostart = true };
    glance.Timeout += Glance;
    AddChild(glance);
    if (Settings.Instance is { } settings) settings.Changed += FollowSettings;
    Follow(0f);
  }

  public override void _ExitTree() {
    if (Settings.Instance is { } settings) settings.Changed -= FollowSettings;
  }

  /// <summary>
  /// Tells where the light of something else than the candle falls on the cloth when it's dark, and what it's like compared
  /// with the one of the candle. There is only one.
  /// </summary>
  public void PutLantern(Vector3 place, Vector3 light) {
    _lantern = light;
    Cloth?.SetShaderParameter(_lanternPlace, new Vector2(place.X, place.Z));
    ApplyLantern(_shown.Look);
  }

  private void ApplyLantern(RoomLook? look) => Cloth?.SetShaderParameter(_lanternLight, look != null ? look.Candle * _lantern : Vector3.Zero);

  private void FollowSettings() {
    Spread();
    _environment.BackgroundColor = Tinted(_shown.Look.Room);
    Follow(FADE);
  }

  /// <summary>The dark behind the table has something of the cloth, too, or one would see where the table ends.</summary>
  private Color Tinted(Color dark) => new(dark.R * _tint.R, dark.G * _tint.G, dark.B * _tint.B);

  /// <summary>Looks at the clock.</summary>
  internal void Glance() {
    Follow(0f);
    Glanced?.Invoke();
  }

  /// <summary>Tells how large the board is, and where the candle.</summary>
  public void Arrange(float span, Vector3 candle) {
    _span = span;
    Cloth?.SetShaderParameter(_candlePlace, new Vector2(candle.X, candle.Z));
    if (_now != null) ApplyDusk(_shown.Look);
  }

  /// <summary>Lights the candle, or puts it out.</summary>
  public void TouchCandle() {
    _candle = !IsCandleLit;
    Follow(BREATH);
  }

  /// <summary>Makes the light what it has to be by now, in some seconds.</summary>
  internal void Follow(float seconds) {
    if (IsDark != _wasDark) (_wasDark, _candle) = (!_wasDark, null);
    var (before, now) = (_now, (Outside, Lit: IsCandleLit));
    if (before == now) return;
    _now = now;
    _change?.Kill();
    _change = null;
    var (look, flame) = (LookOf(now.Outside, now.Lit), now.Lit ? 1f : 0f);
    if (before == null || seconds <= 0f || !IsInsideTree()) {
      Apply(look, flame);
      Turned?.Invoke();
    }
    else {
      var start = _shown;
      _change = CreateTween();
      _change.TweenMethod(Callable.From<float>(t => Apply(start.Look.Towards(look, t), Mathf.Lerp(start.Flame, flame, t))), 0f, 1f, seconds)
        .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
      _change.TweenCallback(Callable.From(() => Turned?.Invoke()));
    }
    if (before?.Lit != now.Lit) CandleChanged?.Invoke();
  }

  /// <summary>Doesn't wait for a change to be over.</summary>
  internal void Hurry() => _change?.CustomStep(FADE * 2f);

  private static RoomLook LookOf(Daylight light, bool isLit) {
    RoomLook Of(DayPart part) => Load(part == DayPart.Night && !isLit ? MOON : part.ToString().ToLowerInvariant());
    return Of(light.From).Towards(Of(light.To), light.Share);
  }

  private static RoomLook Load(string name) {
    if (!_looks.TryGetValue(name, out var look)) _looks[name] = look = GD.Load<RoomLook>($"{LOOKS}{name}.tres");
    return look;
  }

  private void Apply(RoomLook look, float flame) {
    _shown = (look, flame);
    _lamp.Transform = look == Load("day") ? _lampByDay : new Transform3D(Basis.LookingAt(-look.From, Vector3.Up), Vector3.Zero);
    (_lamp.LightColor, _lamp.LightEnergy) = (look.Lamp, look.Energy);
    (_lamp.ShadowOpacity, _lamp.ShadowBlur) = (look.Shade, look.Blur);
    // Whenever the sky changes the engine works its light out again.
    if ((_sky.SkyTopColor, _sky.SkyHorizonColor, _sky.GroundHorizonColor, _sky.GroundBottomColor) != (look.Zenith, look.Horizon, look.FloorFar, look.Floor))
      (_sky.SkyTopColor, _sky.SkyHorizonColor, _sky.GroundHorizonColor, _sky.GroundBottomColor) = (look.Zenith, look.Horizon, look.FloorFar, look.Floor);
    (_environment.AmbientLightEnergy, _environment.BackgroundColor) = (look.Ambient, Tinted(look.Room));
    Cloth?.SetShaderParameter(_pool, look.Pool);
    Cloth?.SetShaderParameter(_dark, look.Dark);
    Cloth?.SetShaderParameter(_spread, look.Reach);
    Cloth?.SetShaderParameter(_candlelight, look.Candle * flame);
    ApplyLantern(look);
    ApplyDusk(look);
  }

  /// <summary>What is close to the light is as bright as ever; the farther, the darker.</summary>
  private void ApplyDusk(RoomLook look) {
    _veil.Visible = look.Dusk.A > 0f;
    if (!_veil.Visible) return;
    var (middle, side) = ((_span - BoardSpace.TILE_SIZE) * 0.5f, new Vector2(look.From.X, look.From.Z).Normalized());
    _veilPaint.SetShaderParameter(_dusk, look.Dusk);
    _veilPaint.SetShaderParameter(_source, new Vector2(middle, middle) + (side * look.Away * _span));
    _veilPaint.SetShaderParameter(_near, (look.Away - 0.3f) * _span);
    _veilPaint.SetShaderParameter(_far, (look.Away + 0.85f) * _span);
  }
}
