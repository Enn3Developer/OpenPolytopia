namespace OpenPolytopia;

using System;
using Godot;

/// <summary>Cross-section ring specification for lofted procedural low-poly meshes.</summary>
public readonly record struct ProfileRing(
  Vector3 Center,
  float RadiusX,
  float RadiusZ,
  int Sides = 0,
  float AngleOffsetRad = 0f,
  float SkewZ = 0f);

/// <summary>Reusable pure-C# procedural low-poly mesh sculptor with baked vertex-color ambient occlusion.</summary>
public static class MeshSculptor {
  private const float DEG_TO_RAD = Mathf.Pi / 180f;
  private const float DEGENERATE_EPS_SQ = 1e-10f;
  private const float MIN_BEVEL_THRESHOLD = 0.0005f;
  private const float MAX_BEVEL_RATIO = 0.42f;
  private const float MIN_AO_HEIGHT_SCALE = 0.05f;

  private const float DEFAULT_AO_MIN = 0.78f;
  private const float DEFAULT_AO_MAX = 1.02f;
  private const float DEFAULT_TOP_HIGHLIGHT = 0.04f;
  private const float DEFAULT_JITTER_SCALE = 0.025f;

  private const float TILE_AO_MIN = 0.90f;
  private const float TILE_AO_MAX = 0.98f;
  private const float TILE_TOP_HIGHLIGHT = 0.02f;

  /// <summary>Emits a flat-shaded triangle oriented along outward with optional baked vertical AO and facet warmth jitter.</summary>
  public static void AddFlatTri(
    SurfaceTool st,
    Vector3 a,
    Vector3 b,
    Vector3 c,
    Vector3 outward,
    Color baseColor,
    float aoHeightScale = 0.70f,
    bool applyAo = true) =>
    AddFlatTriCore(
      st,
      a,
      b,
      c,
      outward,
      baseColor,
      aoMinY: 0f,
      aoHeightScale,
      applyAo,
      DEFAULT_AO_MIN,
      DEFAULT_AO_MAX,
      DEFAULT_TOP_HIGHLIGHT,
      DEFAULT_JITTER_SCALE);

  /// <summary>Emits a flat-shaded quad split into two triangles (a, b, c) and (a, c, d).</summary>
  public static void AddFlatQuad(
    SurfaceTool st,
    Vector3 a,
    Vector3 b,
    Vector3 c,
    Vector3 d,
    Vector3 outward,
    Color baseColor,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    AddFlatTri(st, a, b, c, outward, baseColor, aoHeightScale, applyAo);
    AddFlatTri(st, a, c, d, outward, baseColor, aoHeightScale, applyAo);
  }

  /// <summary>Emits a closed 6-face flat-shaded box centered at center with optional Euler rotation in degrees.</summary>
  public static void AddBox(
    SurfaceTool st,
    Vector3 center,
    Vector3 size,
    Color color,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    var basis = ToBasis(eulerDeg);
    var hx = size.X * 0.5f;
    var hy = size.Y * 0.5f;
    var hz = size.Z * 0.5f;

    var p000 = TransformPoint(new Vector3(-hx, -hy, -hz), center, basis);
    var p100 = TransformPoint(new Vector3(hx, -hy, -hz), center, basis);
    var p101 = TransformPoint(new Vector3(hx, -hy, hz), center, basis);
    var p001 = TransformPoint(new Vector3(-hx, -hy, hz), center, basis);
    var p010 = TransformPoint(new Vector3(-hx, hy, -hz), center, basis);
    var p110 = TransformPoint(new Vector3(hx, hy, -hz), center, basis);
    var p111 = TransformPoint(new Vector3(hx, hy, hz), center, basis);
    var p011 = TransformPoint(new Vector3(-hx, hy, hz), center, basis);

    AddFlatQuad(st, p010, p110, p111, p011, basis * Vector3.Up, color, aoHeightScale, applyAo);
    AddFlatQuad(st, p001, p101, p100, p000, basis * Vector3.Down, color, aoHeightScale, applyAo);
    AddFlatQuad(st, p011, p111, p101, p001, basis * Vector3.Back, color, aoHeightScale, applyAo);
    AddFlatQuad(st, p110, p010, p000, p100, basis * Vector3.Forward, color, aoHeightScale, applyAo);
    AddFlatQuad(st, p111, p110, p100, p101, basis * Vector3.Right, color, aoHeightScale, applyAo);
    AddFlatQuad(st, p010, p011, p001, p000, basis * Vector3.Left, color, aoHeightScale, applyAo);
  }

  /// <summary>Emits a closed chamfered box with octagonal vertical sides so all 12 edges and 8 corners catch crisp light.</summary>
  public static void AddBeveledBox(
    SurfaceTool st,
    Vector3 center,
    Vector3 size,
    float bevel,
    Color color,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) =>
    AddBeveledBoxCore(
      st,
      center,
      size,
      bevel,
      color,
      eulerDeg,
      aoMinY: 0f,
      aoHeightScale,
      applyAo,
      DEFAULT_AO_MIN,
      DEFAULT_AO_MAX,
      DEFAULT_TOP_HIGHLIGHT,
      DEFAULT_JITTER_SCALE);

  /// <summary>Lofts consecutive cross-section rings around sides radial segments with optional end caps.</summary>
  public static void AddLoftedProfile(
    SurfaceTool st,
    ReadOnlySpan<ProfileRing> rings,
    int sides,
    Color color,
    bool closedCaps = true,
    Vector3? offset = null,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) =>
    AddLoftedProfileCore(
      st,
      rings,
      color,
      ReadOnlySpan<Color>.Empty,
      useRingColors: false,
      sides,
      closedCaps,
      offset ?? Vector3.Zero,
      eulerDeg,
      aoHeightScale,
      applyAo);

  /// <summary>Lofts consecutive cross-section rings blending ringColors between adjacent bands.</summary>
  public static void AddLoftedProfileColored(
    SurfaceTool st,
    ReadOnlySpan<ProfileRing> rings,
    ReadOnlySpan<Color> ringColors,
    int sides,
    bool closedCaps = true,
    Vector3? offset = null,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    if (ringColors.Length == 0) return;
    AddLoftedProfileCore(
      st,
      rings,
      ringColors[0],
      ringColors,
      useRingColors: true,
      sides,
      closedCaps,
      offset ?? Vector3.Zero,
      eulerDeg,
      aoHeightScale,
      applyAo);
  }

  /// <summary>Extrudes a simple convex or star-shaped 2D polygon along local Z from -depth/2 to +depth/2.</summary>
  public static void AddExtrudedPolygon(
    SurfaceTool st,
    ReadOnlySpan<Vector2> poly2D,
    float depth,
    Vector3 center,
    Vector3 eulerDeg,
    Color color,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    var count = poly2D.Length;
    if (count < 3) return;

    var basis = Basis.FromEuler(eulerDeg * DEG_TO_RAD);
    var halfDepth = depth * 0.5f;

    var centroid2 = Vector2.Zero;
    var signedArea2 = 0f;
    for (var i = 0; i < count; i++) {
      var p = poly2D[i];
      var q = poly2D[(i + 1) % count];
      centroid2 += p;
      signedArea2 += (p.X * q.Y) - (q.X * p.Y);
    }
    centroid2 /= count;

    var isCcw = signedArea2 >= 0f;
    var frontCenter = TransformPoint(new Vector3(centroid2.X, centroid2.Y, halfDepth), center, basis);
    var backCenter = TransformPoint(new Vector3(centroid2.X, centroid2.Y, -halfDepth), center, basis);
    var frontOut = basis * Vector3.Back;
    var backOut = basis * Vector3.Forward;

    Span<Vector3> frontVerts = count <= 64 ? stackalloc Vector3[count] : new Vector3[count];
    Span<Vector3> backVerts = count <= 64 ? stackalloc Vector3[count] : new Vector3[count];
    for (var i = 0; i < count; i++) {
      var p = poly2D[i];
      frontVerts[i] = TransformPoint(new Vector3(p.X, p.Y, halfDepth), center, basis);
      backVerts[i] = TransformPoint(new Vector3(p.X, p.Y, -halfDepth), center, basis);
    }

    for (var i = 0; i < count; i++) {
      var next = (i + 1) % count;
      AddFlatTri(st, frontCenter, frontVerts[i], frontVerts[next], frontOut, color, aoHeightScale, applyAo);
      AddFlatTri(st, backCenter, backVerts[next], backVerts[i], backOut, color, aoHeightScale, applyAo);

      var edge = poly2D[next] - poly2D[i];
      var outward2 = isCcw
        ? new Vector2(edge.Y, -edge.X)
        : new Vector2(-edge.Y, edge.X);
      if (outward2.LengthSquared() < DEGENERATE_EPS_SQ) continue;

      var wallOut = basis * new Vector3(outward2.X, outward2.Y, 0f);
      AddFlatQuad(st, frontVerts[i], frontVerts[next], backVerts[next], backVerts[i], wallOut, color, aoHeightScale, applyAo);
    }
  }

  /// <summary>Emits a closed faceted frustum or cylinder centered at center with optional Euler rotation in degrees.</summary>
  public static void AddFrustum(
    SurfaceTool st,
    Vector3 center,
    int sides,
    float topRadius,
    float bottomRadius,
    float height,
    Color color,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    if (sides < 3) return;
    var halfHeight = height * 0.5f;
    ReadOnlySpan<ProfileRing> rings = [
      new(new Vector3(0f, -halfHeight, 0f), bottomRadius, bottomRadius),
      new(new Vector3(0f, halfHeight, 0f), topRadius, topRadius),
    ];
    AddLoftedProfile(st, rings, sides, color, closedCaps: true, center, eulerDeg, aoHeightScale, applyAo);
  }

  /// <summary>Emits a closed faceted pyramid centered vertically around center with optional Euler rotation in degrees.</summary>
  public static void AddPyramid(
    SurfaceTool st,
    Vector3 center,
    int sides,
    float bottomRadius,
    float height,
    Color color,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    if (sides < 3) return;
    var basis = ToBasis(eulerDeg);
    var halfHeight = height * 0.5f;
    var apex = TransformPoint(new Vector3(0f, halfHeight, 0f), center, basis);
    var baseCenter = TransformPoint(new Vector3(0f, -halfHeight, 0f), center, basis);
    var downOut = basis * Vector3.Down;

    Span<Vector3> baseVerts = sides <= 64 ? stackalloc Vector3[sides] : new Vector3[sides];
    for (var i = 0; i < sides; i++) {
      var angle = Mathf.Tau * i / sides;
      var local = new Vector3(Mathf.Cos(angle) * bottomRadius, -halfHeight, Mathf.Sin(angle) * bottomRadius);
      baseVerts[i] = TransformPoint(local, center, basis);
    }

    for (var i = 0; i < sides; i++) {
      var next = (i + 1) % sides;
      var p0 = baseVerts[i];
      var p1 = baseVerts[next];
      var triMid = (p0 + p1 + apex) * (1f / 3f);
      AddFlatTri(st, p0, p1, apex, triMid - center, color, aoHeightScale, applyAo);
      AddFlatTri(st, baseCenter, p1, p0, downOut, color, aoHeightScale, applyAo);
    }
  }

  /// <summary>Emits a closed solid faceted ellipsoid with guarded poles so both caps seal cleanly.</summary>
  public static void AddFacetedEllipsoid(
    SurfaceTool st,
    Vector3 center,
    Vector3 radii,
    int segments,
    int rings,
    Color color,
    Vector3? eulerDeg = null,
    float aoHeightScale = 0.70f,
    bool applyAo = true) {
    if (segments < 3 || rings < 2) return;
    var basis = ToBasis(eulerDeg);

    for (var r = 0; r < rings; r++) {
      var phi0 = Mathf.Pi * r / rings;
      var phi1 = Mathf.Pi * (r + 1) / rings;

      for (var s = 0; s < segments; s++) {
        var theta0 = Mathf.Tau * s / segments;
        var theta1 = Mathf.Tau * (s + 1) / segments;

        var p00 = EllipsoidPoint(phi0, theta0, radii, center, basis);
        var p01 = EllipsoidPoint(phi0, theta1, radii, center, basis);
        var p10 = EllipsoidPoint(phi1, theta0, radii, center, basis);
        var p11 = EllipsoidPoint(phi1, theta1, radii, center, basis);

        if (r < rings - 1) {
          var out0 = ((p00 + p10 + p11) * (1f / 3f)) - center;
          AddFlatTri(st, p00, p10, p11, out0, color, aoHeightScale, applyAo);
        }

        if (r > 0) {
          var out1 = ((p00 + p11 + p01) * (1f / 3f)) - center;
          AddFlatTri(st, p00, p11, p01, out1, color, aoHeightScale, applyAo);
        }
      }
    }
  }

  /// <summary>Sculpts an asymmetric multi-band low-poly mountain peak with jagged rock strata and an undulating snow cap.</summary>
  public static void AddCraggyPeak(
    SurfaceTool st,
    Vector3 baseCenter,
    float radius,
    float height,
    uint seed,
    Color rockColor,
    Color darkRockColor,
    Color snowColor,
    float snowLine = 0.62f,
    float aoHeightScale = 0.75f) {
    const int SIDES = 7;
    const int BAND_COUNT = 4;

    var state = seed == 0u ? 0x9E3779B9u : seed;
    var apexAngle = NextFloat01(ref state) * Mathf.Tau;
    var apexDrift = radius * Mathf.Lerp(0.10f, 0.24f, NextFloat01(ref state));
    var apexOffset = new Vector3(Mathf.Cos(apexAngle) * apexDrift, height, Mathf.Sin(apexAngle) * apexDrift);
    var ridgeAngle = NextFloat01(ref state) * Mathf.Tau;

    ReadOnlySpan<float> bandHeightMin = [0.00f, 0.25f, 0.52f, 0.77f];
    ReadOnlySpan<float> bandHeightMax = [0.00f, 0.34f, 0.63f, 0.86f];
    ReadOnlySpan<float> bandRadiusMin = [0.90f, 0.70f, 0.44f, 0.20f];
    ReadOnlySpan<float> bandRadiusMax = [1.10f, 0.90f, 0.64f, 0.35f];
    ReadOnlySpan<float> bandDrift = [0.00f, 0.14f, 0.42f, 0.74f];

    Span<Vector3> verts = stackalloc Vector3[BAND_COUNT * SIDES];
    Span<Vector3> bandCenters = stackalloc Vector3[BAND_COUNT];
    Span<float> snowThreshold = stackalloc float[SIDES];
    Span<float> angleOffsets = stackalloc float[SIDES];

    for (var s = 0; s < SIDES; s++) {
      snowThreshold[s] = Mathf.Clamp(snowLine + (NextSigned(ref state) * 0.11f), 0.35f, 0.88f);
      angleOffsets[s] = NextSigned(ref state) * 0.14f;
    }

    for (var b = 0; b < BAND_COUNT; b++) {
      var drift = bandDrift[b];
      var centerXZ = new Vector3(apexOffset.X * drift, 0f, apexOffset.Z * drift);
      var nominalH = b == 0 ? 0f : height * ((bandHeightMin[b] + bandHeightMax[b]) * 0.5f);
      bandCenters[b] = baseCenter + centerXZ + new Vector3(0f, nominalH, 0f);

      for (var s = 0; s < SIDES; s++) {
        var twist = (b * 0.18f) + angleOffsets[s] + (NextSigned(ref state) * 0.10f);
        var angle = (Mathf.Tau * s / SIDES) + twist;
        var ridgeFactor = 1f + (0.14f * Mathf.Cos((angle - ridgeAngle) * 2f));
        var rad = radius * Mathf.Lerp(bandRadiusMin[b], bandRadiusMax[b], NextFloat01(ref state)) * ridgeFactor;
        var y = b == 0
          ? 0f
          : height * Mathf.Lerp(bandHeightMin[b], bandHeightMax[b], NextFloat01(ref state));

        verts[(b * SIDES) + s] = baseCenter + centerXZ + new Vector3(Mathf.Cos(angle) * rad, y, Mathf.Sin(angle) * rad);
      }
    }

    var apex = baseCenter + apexOffset;
    var invHeight = 1f / Mathf.Max(height, 0.01f);

    // Close mountain underside at baseCenter.
    for (var s = 0; s < SIDES; s++) {
      var next = (s + 1) % SIDES;
      AddFlatTri(st, baseCenter, verts[next], verts[s], Vector3.Down, darkRockColor, aoHeightScale);
    }

    // Rock strata side bands.
    for (var b = 0; b < BAND_COUNT - 1; b++) {
      var spineMid = (bandCenters[b] + bandCenters[b + 1]) * 0.5f;
      for (var s = 0; s < SIDES; s++) {
        var next = (s + 1) % SIDES;
        var p00 = verts[(b * SIDES) + s];
        var p01 = verts[(b * SIDES) + next];
        var p10 = verts[((b + 1) * SIDES) + s];
        var p11 = verts[((b + 1) * SIDES) + next];
        var thresh = (snowThreshold[s] + snowThreshold[next]) * 0.5f;

        if (((b + s) & 1) == 0) {
          AddPeakTri(st, p00, p01, p11, spineMid, baseCenter.Y, invHeight, thresh, rockColor, darkRockColor, snowColor, aoHeightScale, s);
          AddPeakTri(st, p00, p11, p10, spineMid, baseCenter.Y, invHeight, thresh, rockColor, darkRockColor, snowColor, aoHeightScale, s + 1);
        } else {
          AddPeakTri(st, p00, p01, p10, spineMid, baseCenter.Y, invHeight, thresh, rockColor, darkRockColor, snowColor, aoHeightScale, s);
          AddPeakTri(st, p01, p11, p10, spineMid, baseCenter.Y, invHeight, thresh, rockColor, darkRockColor, snowColor, aoHeightScale, s + 1);
        }
      }
    }

    // Off-center rocky apex facets.
    var upperSpine = (bandCenters[BAND_COUNT - 1] + apex) * 0.5f;
    for (var s = 0; s < SIDES; s++) {
      var next = (s + 1) % SIDES;
      var p0 = verts[((BAND_COUNT - 1) * SIDES) + s];
      var p1 = verts[((BAND_COUNT - 1) * SIDES) + next];
      var thresh = (snowThreshold[s] + snowThreshold[next]) * 0.5f;
      AddPeakTri(st, p0, p1, apex, upperSpine, baseCenter.Y, invHeight, thresh, rockColor, darkRockColor, snowColor, aoHeightScale, s);
    }
  }

  /// <summary>Creates a standalone beveled box ArrayMesh centered at the origin with subtle tile-friendly vertex AO.</summary>
  public static ArrayMesh CreateBeveledBoxMesh(Vector3 size, float bevel, bool whiteVertexColors = true) {
    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);
    AddBeveledBoxCore(
      st,
      Vector3.Zero,
      size,
      bevel,
      Colors.White,
      eulerDeg: null,
      aoMinY: -size.Y * 0.5f,
      aoHeightScale: size.Y,
      applyAo: whiteVertexColors,
      TILE_AO_MIN,
      TILE_AO_MAX,
      TILE_TOP_HIGHLIGHT,
      jitterScale: 0f);
    return st.Commit();
  }

  /// <summary>Creates a standalone closed faceted sphere ArrayMesh with flat white vertex colors.</summary>
  public static ArrayMesh CreateFacetedSphereMesh(float radius, int segments, int rings) {
    var st = new SurfaceTool();
    st.Begin(Mesh.PrimitiveType.Triangles);
    AddFacetedEllipsoid(
      st,
      Vector3.Zero,
      new Vector3(radius, radius, radius),
      segments,
      rings,
      Colors.White,
      eulerDeg: null,
      aoHeightScale: radius * 2f,
      applyAo: false);
    return st.Commit();
  }

  private static void AddFlatTriCore(
    SurfaceTool st,
    Vector3 a,
    Vector3 b,
    Vector3 c,
    Vector3 outward,
    Color baseColor,
    float aoMinY,
    float aoHeightScale,
    bool applyAo,
    float aoMin,
    float aoMax,
    float topHighlight,
    float jitterScale) {
    var n = (c - a).Cross(b - a);
    if (n.LengthSquared() < DEGENERATE_EPS_SQ) return;
    if (n.Dot(outward) < 0f) {
      (b, c) = (c, b);
      n = -n;
    }
    n = n.Normalized();

    if (!applyAo) {
      st.SetNormal(n);
      st.SetColor(baseColor);
      st.AddVertex(a);
      st.SetNormal(n);
      st.SetColor(baseColor);
      st.AddVertex(b);
      st.SetNormal(n);
      st.SetColor(baseColor);
      st.AddVertex(c);
      return;
    }

    var invScale = 1f / Mathf.Max(aoHeightScale, MIN_AO_HEIGHT_SCALE);
    var bevelBoost = topHighlight * Mathf.Max(0f, n.Y);
    var jitter = jitterScale > 0f ? HashSigned((a + b + c) * 0.333f) * jitterScale : 0f;

    EmitVertexWithAo(st, a, n, baseColor, aoMinY, invScale, aoMin, aoMax, bevelBoost, jitter);
    EmitVertexWithAo(st, b, n, baseColor, aoMinY, invScale, aoMin, aoMax, bevelBoost, jitter);
    EmitVertexWithAo(st, c, n, baseColor, aoMinY, invScale, aoMin, aoMax, bevelBoost, jitter);
  }

  private static void EmitVertexWithAo(
    SurfaceTool st,
    Vector3 v,
    Vector3 n,
    Color baseColor,
    float aoMinY,
    float invScale,
    float aoMin,
    float aoMax,
    float bevelBoost,
    float jitter) {
    var t = Mathf.Clamp((v.Y - aoMinY) * invScale, 0f, 1f);
    var ao = Mathf.Lerp(aoMin, aoMax, Mathf.Sqrt(t)) + bevelBoost;
    var r = Mathf.Clamp(baseColor.R * (ao + jitter), 0f, 1f);
    var g = Mathf.Clamp(baseColor.G * (ao + (jitter * 0.85f)), 0f, 1f);
    var b = Mathf.Clamp(baseColor.B * (ao + (jitter * 0.55f)), 0f, 1f);

    st.SetNormal(n);
    st.SetColor(new Color(r, g, b, baseColor.A));
    st.AddVertex(v);
  }

  private static void AddBeveledBoxCore(
    SurfaceTool st,
    Vector3 center,
    Vector3 size,
    float bevel,
    Color color,
    Vector3? eulerDeg,
    float aoMinY,
    float aoHeightScale,
    bool applyAo,
    float aoMin,
    float aoMax,
    float topHighlight,
    float jitterScale) {
    var maxBevel = Mathf.Min(size.X, Mathf.Min(size.Y, size.Z)) * MAX_BEVEL_RATIO;
    bevel = Mathf.Clamp(bevel, 0f, maxBevel);
    if (bevel <= MIN_BEVEL_THRESHOLD) {
      AddBoxCore(st, center, size, color, eulerDeg, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
      return;
    }

    var basis = ToBasis(eulerDeg);
    var hx = size.X * 0.5f;
    var hy = size.Y * 0.5f;
    var hz = size.Z * 0.5f;
    var ix = hx - bevel;
    var iy = hy - bevel;
    var iz = hz - bevel;

    // Inner top and bottom cap corners.
    var t0 = TransformPoint(new Vector3(ix, hy, iz), center, basis);
    var t1 = TransformPoint(new Vector3(ix, hy, -iz), center, basis);
    var t2 = TransformPoint(new Vector3(-ix, hy, -iz), center, basis);
    var t3 = TransformPoint(new Vector3(-ix, hy, iz), center, basis);

    var b0 = TransformPoint(new Vector3(ix, -hy, iz), center, basis);
    var b1 = TransformPoint(new Vector3(ix, -hy, -iz), center, basis);
    var b2 = TransformPoint(new Vector3(-ix, -hy, -iz), center, basis);
    var b3 = TransformPoint(new Vector3(-ix, -hy, iz), center, basis);

    // Octagonal perimeter ring at upper (+iy) and lower (-iy) bevel levels.
    Span<Vector2> ringXZ = [
      new(ix, hz),
      new(hx, iz),
      new(hx, -iz),
      new(ix, -hz),
      new(-ix, -hz),
      new(-hx, -iz),
      new(-hx, iz),
      new(-ix, hz),
    ];

    Span<Vector3> upper = stackalloc Vector3[8];
    Span<Vector3> lower = stackalloc Vector3[8];
    for (var i = 0; i < 8; i++) {
      var p = ringXZ[i];
      upper[i] = TransformPoint(new Vector3(p.X, iy, p.Y), center, basis);
      lower[i] = TransformPoint(new Vector3(p.X, -iy, p.Y), center, basis);
    }

    // Top and bottom flat faces.
    AddQuadCore(st, t0, t1, t2, t3, basis * Vector3.Up, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, b3, b2, b1, b0, basis * Vector3.Down, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);

    // 4 cardinal sides + 4 corner vertical chamfers.
    ReadOnlySpan<Vector3> sideNormals = [
      new(1f, 0f, 1f),
      new(1f, 0f, 0f),
      new(1f, 0f, -1f),
      new(0f, 0f, -1f),
      new(-1f, 0f, -1f),
      new(-1f, 0f, 0f),
      new(-1f, 0f, 1f),
      new(0f, 0f, 1f),
    ];
    for (var i = 0; i < 8; i++) {
      var next = (i + 1) % 8;
      AddQuadCore(st, upper[i], upper[next], lower[next], lower[i], basis * sideNormals[i], color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    }

    // 4 upper edge chamfers.
    AddQuadCore(st, t3, t0, upper[0], upper[7], basis * new Vector3(0f, 1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, t0, t1, upper[2], upper[1], basis * new Vector3(1f, 1f, 0f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, t1, t2, upper[4], upper[3], basis * new Vector3(0f, 1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, t2, t3, upper[6], upper[5], basis * new Vector3(-1f, 1f, 0f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);

    // 4 lower edge chamfers.
    AddQuadCore(st, lower[7], lower[0], b0, b3, basis * new Vector3(0f, -1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, lower[1], lower[2], b1, b0, basis * new Vector3(1f, -1f, 0f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, lower[3], lower[4], b2, b1, basis * new Vector3(0f, -1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, lower[5], lower[6], b3, b2, basis * new Vector3(-1f, -1f, 0f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);

    // 4 upper corner bevel triangles.
    AddFlatTriCore(st, t0, upper[0], upper[1], basis * new Vector3(1f, 1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, t1, upper[2], upper[3], basis * new Vector3(1f, 1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, t2, upper[4], upper[5], basis * new Vector3(-1f, 1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, t3, upper[6], upper[7], basis * new Vector3(-1f, 1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);

    // 4 lower corner bevel triangles.
    AddFlatTriCore(st, b0, lower[1], lower[0], basis * new Vector3(1f, -1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, b1, lower[3], lower[2], basis * new Vector3(1f, -1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, b2, lower[5], lower[4], basis * new Vector3(-1f, -1f, -1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, b3, lower[7], lower[6], basis * new Vector3(-1f, -1f, 1f), color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
  }

  private static void AddBoxCore(
    SurfaceTool st,
    Vector3 center,
    Vector3 size,
    Color color,
    Vector3? eulerDeg,
    float aoMinY,
    float aoHeightScale,
    bool applyAo,
    float aoMin,
    float aoMax,
    float topHighlight,
    float jitterScale) {
    var basis = ToBasis(eulerDeg);
    var hx = size.X * 0.5f;
    var hy = size.Y * 0.5f;
    var hz = size.Z * 0.5f;

    var p000 = TransformPoint(new Vector3(-hx, -hy, -hz), center, basis);
    var p100 = TransformPoint(new Vector3(hx, -hy, -hz), center, basis);
    var p101 = TransformPoint(new Vector3(hx, -hy, hz), center, basis);
    var p001 = TransformPoint(new Vector3(-hx, -hy, hz), center, basis);
    var p010 = TransformPoint(new Vector3(-hx, hy, -hz), center, basis);
    var p110 = TransformPoint(new Vector3(hx, hy, -hz), center, basis);
    var p111 = TransformPoint(new Vector3(hx, hy, hz), center, basis);
    var p011 = TransformPoint(new Vector3(-hx, hy, hz), center, basis);

    AddQuadCore(st, p010, p110, p111, p011, basis * Vector3.Up, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, p001, p101, p100, p000, basis * Vector3.Down, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, p011, p111, p101, p001, basis * Vector3.Back, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, p110, p010, p000, p100, basis * Vector3.Forward, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, p111, p110, p100, p101, basis * Vector3.Right, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddQuadCore(st, p010, p011, p001, p000, basis * Vector3.Left, color, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
  }

  private static void AddQuadCore(
    SurfaceTool st,
    Vector3 a,
    Vector3 b,
    Vector3 c,
    Vector3 d,
    Vector3 outward,
    Color baseColor,
    float aoMinY,
    float aoHeightScale,
    bool applyAo,
    float aoMin,
    float aoMax,
    float topHighlight,
    float jitterScale) {
    AddFlatTriCore(st, a, b, c, outward, baseColor, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
    AddFlatTriCore(st, a, c, d, outward, baseColor, aoMinY, aoHeightScale, applyAo, aoMin, aoMax, topHighlight, jitterScale);
  }

  private static void AddLoftedProfileCore(
    SurfaceTool st,
    ReadOnlySpan<ProfileRing> rings,
    Color singleColor,
    ReadOnlySpan<Color> ringColors,
    bool useRingColors,
    int sides,
    bool closedCaps,
    Vector3 offset,
    Vector3? eulerDeg,
    float aoHeightScale,
    bool applyAo) {
    var ringCount = rings.Length;
    if (ringCount < 2 || sides < 3) return;

    var basis = ToBasis(eulerDeg);
    var totalVerts = ringCount * sides;
    Span<Vector3> verts = totalVerts <= 256 ? stackalloc Vector3[totalVerts] : new Vector3[totalVerts];

    for (var r = 0; r < ringCount; r++) {
      var ring = rings[r];
      var row = r * sides;
      for (var i = 0; i < sides; i++) {
        var angle = (Mathf.Tau * i / sides) + ring.AngleOffsetRad;
        var local = ring.Center + new Vector3(
          Mathf.Cos(angle) * ring.RadiusX,
          0f,
          (Mathf.Sin(angle) * ring.RadiusZ) + ring.SkewZ);
        verts[row + i] = TransformPoint(local, offset, basis);
      }
    }

    var ascending = rings[ringCount - 1].Center.Y >= rings[0].Center.Y;

    for (var r = 0; r < ringCount - 1; r++) {
      var bandColor = useRingColors
        ? GetRingColor(ringColors, r).Lerp(GetRingColor(ringColors, r + 1), 0.5f)
        : singleColor;
      var row0 = r * sides;
      var row1 = (r + 1) * sides;

      for (var i = 0; i < sides; i++) {
        var next = (i + 1) % sides;
        var p00 = verts[row0 + i];
        var p01 = verts[row0 + next];
        var p10 = verts[row1 + i];
        var p11 = verts[row1 + next];

        if (ascending) {
          var outward = (p11 - p00).Cross(p01 - p00);
          if (outward.LengthSquared() < DEGENERATE_EPS_SQ) {
            outward = (p10 - p00).Cross(p11 - p00);
          }
          AddFlatQuad(st, p00, p01, p11, p10, outward, bandColor, aoHeightScale, applyAo);
        } else {
          var outward = (p01 - p00).Cross(p11 - p00);
          if (outward.LengthSquared() < DEGENERATE_EPS_SQ) {
            outward = (p11 - p00).Cross(p10 - p00);
          }
          AddFlatQuad(st, p00, p10, p11, p01, outward, bandColor, aoHeightScale, applyAo);
        }
      }
    }

    if (!closedCaps) return;

    var firstRing = rings[0];
    if (Mathf.Max(Mathf.Abs(firstRing.RadiusX), Mathf.Abs(firstRing.RadiusZ)) > 1e-5f) {
      var bottomColor = useRingColors ? GetRingColor(ringColors, 0) : singleColor;
      var bottomCenter = TransformPoint(firstRing.Center + new Vector3(0f, 0f, firstRing.SkewZ), offset, basis);
      var bottomOut = basis * (ascending ? Vector3.Down : Vector3.Up);
      for (var i = 0; i < sides; i++) {
        var next = (i + 1) % sides;
        AddFlatTri(st, bottomCenter, verts[next], verts[i], bottomOut, bottomColor, aoHeightScale, applyAo);
      }
    }

    var lastIndex = ringCount - 1;
    var lastRing = rings[lastIndex];
    if (Mathf.Max(Mathf.Abs(lastRing.RadiusX), Mathf.Abs(lastRing.RadiusZ)) > 1e-5f) {
      var topColor = useRingColors ? GetRingColor(ringColors, lastIndex) : singleColor;
      var topCenter = TransformPoint(lastRing.Center + new Vector3(0f, 0f, lastRing.SkewZ), offset, basis);
      var topOut = basis * (ascending ? Vector3.Up : Vector3.Down);
      var topRow = lastIndex * sides;
      for (var i = 0; i < sides; i++) {
        var next = (i + 1) % sides;
        AddFlatTri(st, topCenter, verts[topRow + i], verts[topRow + next], topOut, topColor, aoHeightScale, applyAo);
      }
    }
  }

  private static void AddPeakTri(
    SurfaceTool st,
    Vector3 a,
    Vector3 b,
    Vector3 c,
    Vector3 spineCenter,
    float baseY,
    float invHeight,
    float snowThreshold,
    Color rockColor,
    Color darkRockColor,
    Color snowColor,
    float aoHeightScale,
    int facetIndex) {
    var mid = (a + b + c) * (1f / 3f);
    var heightFrac = (mid.Y - baseY) * invHeight;

    Color facetColor;
    if (heightFrac >= snowThreshold) {
      facetColor = snowColor;
    } else if (heightFrac < 0.30f) {
      facetColor = darkRockColor.Lerp(rockColor, Mathf.Clamp(heightFrac / 0.30f, 0f, 1f) * 0.45f);
    } else {
      facetColor = (facetIndex & 1) == 0
        ? rockColor
        : rockColor.Lerp(darkRockColor, 0.22f);
    }

    AddFlatTri(st, a, b, c, mid - spineCenter, facetColor, aoHeightScale);
  }

  private static Vector3 EllipsoidPoint(float phi, float theta, Vector3 radii, Vector3 center, Basis basis) {
    var sinPhi = Mathf.Sin(phi);
    var local = new Vector3(
      sinPhi * Mathf.Cos(theta) * radii.X,
      Mathf.Cos(phi) * radii.Y,
      sinPhi * Mathf.Sin(theta) * radii.Z);
    return TransformPoint(local, center, basis);
  }

  private static Color GetRingColor(ReadOnlySpan<Color> ringColors, int index) =>
    ringColors[Mathf.Min(index, ringColors.Length - 1)];

  private static Basis ToBasis(Vector3? eulerDeg) =>
    eulerDeg.HasValue ? Basis.FromEuler(eulerDeg.Value * DEG_TO_RAD) : Basis.Identity;

  private static Vector3 TransformPoint(Vector3 local, Vector3 center, Basis basis) =>
    center + (basis * local);

  private static float HashSigned(Vector3 centroid) {
    unchecked {
      var x = (uint)Mathf.RoundToInt(centroid.X * 1000f);
      var y = (uint)Mathf.RoundToInt(centroid.Y * 1000f);
      var z = (uint)Mathf.RoundToInt(centroid.Z * 1000f);
      var h = (x * 374761393u) ^ (y * 668265263u) ^ (z * 2147483647u);
      h = (h ^ (h >> 13)) * 1274126177u;
      h ^= h >> 16;
      return ((h & 0xFFFFu) / 32767.5f) - 1f;
    }
  }

  private static float NextFloat01(ref uint state) {
    unchecked {
      state ^= state << 13;
      state ^= state >> 17;
      state ^= state << 5;
      return (state & 0xFFFFFFu) / 16777215f;
    }
  }

  private static float NextSigned(ref uint state) => (NextFloat01(ref state) * 2f) - 1f;
}
