namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// People who move to a city: little wooden men who come out of whatever has called them, hop to the city and disappear in it, and with
/// each of them a place more is taken on its sign.
/// </summary>
public partial class BoardRenderer {
  /// <summary>How long a hop is, how long it takes, and how high it goes.</summary>
  private const float PEOPLE_STEP = 0.46f, PEOPLE_HOP = 0.165f, PEOPLE_HEIGHT = 0.17f;
  /// <summary>Between somebody and the next one, and how many it takes for them to come all at once.</summary>
  private const float NEXT_PERSON = 0.13f;
  private const int CROWD = 12;
  private const float PERSON_SIZE = 0.62f, PERSON_FOOT = 0.18f * PERSON_SIZE;
  /// <summary>How long the sign stays open once everybody is there.</summary>
  private const float LAST_LOOK = 1.25f;

  /// <summary>Somebody has moved in: how many did before, counting from this group.</summary>
  public event Action<int>? OnMovedIn;

  /// <summary>Shows some people who move to a city.</summary>
  /// <param name="city">Where they go.</param>
  /// <param name="from">Where they come from; without it they just drop in.</param>
  /// <param name="before">What the city was like before.</param>
  /// <param name="now">What it's like now.</param>
  /// <param name="onGrown">What happens when the city has got a level more, or as soon as somebody knows that it won't.</param>
  public void SendPeople(Vector2I city, Vector2I? from, CityData before, CityData now, Action onGrown) {
    ArgumentNullException.ThrowIfNull(onGrown);
    EnsureInitialized();
    var count = PeopleOf(now) - PeopleOf(before);
    if (_lastState is not { } state || count <= 0 || Pace >= BLUR || !IsShown(state, city)) {
      onGrown();
      return;
    }
    var index = state.Grid.GridPositionToIndex(city);
    var color = state.ColorOf((uint)now.Owner);
    // Nobody moves out of a house that isn't there yet.
    var wait = from is { } origin && state.IsInside(origin) ? TimeLeft(state.Grid.GridPositionToIndex(origin)) : 0f;

    var isOver = false;
    void Grow() {
      if (isOver) return;
      isOver = true;
      onGrown();
    }

    var (groups, longest) = (Mathf.Min(count, CROWD), 0f);
    for (var i = 0; i < groups; i++) {
      var (turn, moved) = (i, (i + 1) * count / groups);
      var person = new Node3D { Visible = false };
      person.AddChild(_models["tokens/meeple"].Place(color));
      _effectsRoot.AddChild(person);
      var stops = StopsOf(state, from, city, turn);
      var time = PEOPLE_HOP * (stops.Count - 1);
      var tween = Animate(person);
      tween.TweenInterval(0.02f + wait + (NEXT_PERSON * turn));
      longest = Mathf.Max(longest, wait + (NEXT_PERSON * turn) + time);
      tween.TweenMethod(Callable.From<float>(t => Hop(person, stops, t)), 0f, stops.Count - 1f, time);
      tween.TweenCallback(Callable.From(() => {
        person.QueueFree();
        // The sign says so, and a little dust comes out of the door.
        _badges?.Arrive(index, moved - (turn * count / groups));
        OnMovedIn?.Invoke(turn);
        Throw("fx/dust", DoorOf(city), 3, 0.42f, [Colors.White], 0.42f, gravity: 0.25f, lift: 0.35f);
        if (PeopleOf(before) + moved >= PeopleAt(now.Level) || turn == groups - 1) Grow();
      }));
    }
    _badges?.Expect(index, PeopleOf(now), count, (longest + LAST_LOOK) / Mathf.Max(0.01f, Pace));
  }

  /// <summary>The number on the sign of a city jumps: it has got a level more.</summary>
  public void CheerCity(Vector2I city) {
    if (Pace < BLUR && _lastState is { } state && state.IsInside(city)) _badges?.Cheer(state.Grid.GridPositionToIndex(city));
  }

  private static Vector3 DoorOf(Vector2I city) => TileOrigin(city) + new Vector3(-0.02f, LAND_TOP_Y + PLAZA_Y + 0.10f, -0.02f);

  /// <summary>All the people that a city has ever had, those who made it grow included.</summary>
  private static int PeopleOf(CityData city) => PeopleAt(Math.Max(1, city.Level)) + city.Population;
  /// <summary>How many it takes to get to a level: a place more for each of them.</summary>
  internal static int PeopleAt(int level) => (level - 1) * (level + 2) / 2;

  /// <summary>The places where somebody lands on the way to a city, both ends included.</summary>
  private List<Vector3> StopsOf(ClientGameState state, Vector2I? from, Vector2I city, int turn) {
    var door = DoorOf(city);
    if (from is not { } start || start == city || !state.IsInside(start) || !IsShown(state, start)) {
      // Out of nowhere: around the square, and in.
      var side = new Vector3(0.40f, 0f, 0f).Rotated(Vector3.Up, 0.6f + (turn * 1.9f));
      return [door + side + new Vector3(0f, 1.5f, 0f), door + side - new Vector3(0f, 0.10f, 0f), door];
    }
    var first = TileOrigin(start) + new Vector3(0f, TopY(state, start) + OverlayRise(state.GetOverlay(start)), 0f);
    // Not all in the same footsteps.
    var way = (door - first) with { Y = 0f };
    var aside = way.Normalized().Cross(Vector3.Up) * 0.11f * ((turn % 3) - 1);
    var hops = Math.Max(2, Mathf.RoundToInt(way.Length() / PEOPLE_STEP));
    var stops = new List<Vector3>(hops + 1) { first };
    for (var i = 1; i < hops; i++) {
      var place = first + (way * i / hops) + aside;
      stops.Add(place with { Y = HeightOf(place) });
    }
    stops.Add(door);
    return stops;
  }

  /// <summary>Puts somebody wherever they are on their way: <paramref name="t"/> counts the hops.</summary>
  private static void Hop(Node3D person, List<Vector3> stops, float t) {
    var hop = Math.Clamp((int)t, 0, stops.Count - 2);
    var part = t - hop;
    var (a, b) = (stops[hop], stops[hop + 1]);
    var isLast = hop == stops.Count - 2;
    var height = PEOPLE_HEIGHT * (isLast ? 1.9f : 1f) * 4f * part * (1f - part);
    // They stretch on the way up, and sit down a little when they land.
    var stretch = 1f + (0.16f * Mathf.Sin(part * Mathf.Pi)) - (0.20f * Mathf.Exp(-part * 12f));
    var size = PERSON_SIZE * Mathf.Min(1f, (t * 5f) + 0.15f) * (isLast ? 1f - (0.75f * Mathf.SmoothStep(0.55f, 1f, part)) : 1f);
    var lean = Mathf.Clamp((b - a).Dot(IsometricCamera.View.X), -1f, 1f) * -0.30f * Mathf.Sin(part * Mathf.Pi);
    person.Visible = true;
    person.Position = a.Lerp(b, part) + new Vector3(0f, height + (PERSON_FOOT * size / PERSON_SIZE * stretch), 0f);
    // Flat as they are, they always look at the player.
    person.Basis = new Basis(Vector3.Up, Mathf.Pi * 0.25f) * new Basis(Vector3.Back, lean) * Basis.FromScale(new Vector3(size / Mathf.Sqrt(stretch), size * stretch, size));
  }
}
