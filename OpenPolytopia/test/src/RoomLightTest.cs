namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>The light on the table: what it does during the day, and what the player and the candle have to say about it.</summary>
public class RoomLightTest(Node testScene) : TestClass(testScene) {
  private const string STAGE = "res://assets/stage/stage.tscn";
  private static readonly TimeZoneInfo _zone = TimeZoneInfo.CreateCustomTimeZone("Table", TimeSpan.FromHours(1), "Table", "Table");

  private static Daylight At(int month, int day, double hour) => Daylight.At(new DateTime(2026, month, day).AddHours(hour), _zone);

  /// <summary>A room of its own, on the day and at the hour of the test. Whatever the player had chosen comes back in the end.</summary>
  private void WithRoom(DateTime moment, Action<RoomLight> test) {
    var settings = Settings.Instance!;
    var (light, room) = (settings.Light, GD.Load<PackedScene>(STAGE).Instantiate<RoomLight>());
    settings.Light = TableLight.LikeOutside;
    TableClock.Set(moment);
    try {
      TestScene.AddChild(room);
      test(room);
    }
    finally {
      room.Free();
      settings.Light = light;
      TableClock.Set(null);
    }
  }

  private static RoomLook Look(string name) => GD.Load<RoomLook>($"res://assets/stage/look_{name}.tres");

  [Test]
  public void TestADayGoesFromLightToLight() {
    At(6, 21, 13).ShouldBe(Daylight.Always(DayPart.Day));
    At(6, 21, 0).ShouldBe(Daylight.Always(DayPart.Night));
    At(6, 21, 23.9).ShouldBe(Daylight.Always(DayPart.Night));
    // On Christmas Eve it gets dark before dinner, and in June it doesn't.
    At(12, 24, 18).ShouldBe(Daylight.Always(DayPart.Night));
    At(6, 21, 18).Darkness.ShouldBe(0f);
    At(12, 24, 12).ShouldBe(Daylight.Always(DayPart.Day));

    foreach (var month in (int[])[1, 4, 6, 9, 12]) {
      var last = At(month, 15, 0);
      var parts = new List<DayPart> { DayPart.Night };
      for (var minute = 1; minute < 24 * 60; minute++) {
        var now = At(month, 15, minute / 60.0);
        // Whoever looks at the table never sees it jump.
        if (now.From == last.From && now.To == last.To) Mathf.Abs(now.Share - last.Share).ShouldBeLessThan(0.05f, $"{month}, {minute}");
        else (last.Share is < 0.03f or > 0.97f && now.Share < 0.03f).ShouldBeTrue($"{last} goes straight to {now}");
        if (parts[^1] != now.From) parts.Add(now.From);
        last = now;
      }
      parts.ShouldBe([DayPart.Night, DayPart.Morning, DayPart.Day, DayPart.Evening, DayPart.Night], $"month {month}");
    }
  }

  [Test]
  public void TestTheSunIsWhereItIsInItaly() {
    var (rise, set) = Daylight.Sun(new DateTime(2026, 12, 24), _zone);
    rise.ShouldBeInRange(7.4f, 8.1f);
    set.ShouldBeInRange(16.4f, 17f);
    (rise, set) = Daylight.Sun(new DateTime(2026, 6, 21), _zone);
    rise.ShouldBeInRange(4.3f, 5f);
    set.ShouldBeInRange(19.4f, 20.1f);
  }

  /// <summary>By day the table looks as it has always done: nothing in the scene of the stage changes.</summary>
  [Test]
  public void TestTheDayIsTheStageAsItIs() {
    var raw = GD.Load<PackedScene>(STAGE).Instantiate();
    try {
      var (lamp, room, day) = (raw.GetNode<DirectionalLight3D>("Lamp"), raw.GetNode<WorldEnvironment>("Room").Environment, Look("day"));
      WithRoom(new DateTime(2026, 6, 21, 12, 0, 0), light => {
        light.Lamp.Transform.ShouldBe(lamp.Transform);
        (light.Lamp.LightColor, light.Lamp.LightEnergy, light.Lamp.ShadowOpacity, light.Lamp.ShadowBlur).ShouldBe((lamp.LightColor, lamp.LightEnergy, lamp.ShadowOpacity, lamp.ShadowBlur));
        light.GetNode<MeshInstance3D>("Dusk").Visible.ShouldBeFalse("The veil is only for the night");
      });
      day.From.DistanceTo(lamp.Transform.Basis.Z).ShouldBeLessThan(0.0001f);
      (day.Ambient, day.Room).ShouldBe((room.AmbientLightEnergy, room.BackgroundColor));
      var sky = (ProceduralSkyMaterial)room.Sky.SkyMaterial;
      (day.Zenith, day.Horizon, day.FloorFar, day.Floor).ShouldBe((sky.SkyTopColor, sky.SkyHorizonColor, sky.GroundHorizonColor, sky.GroundBottomColor));
      var cloth = GD.Load<ShaderMaterial>("res://assets/materials/table.tres").Shader.Code;
      string Numbers(params float[] values) => string.Join(", ", values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
      cloth.ShouldContain($"lamp_color = vec3({Numbers(day.Pool.X, day.Pool.Y, day.Pool.Z)});");
      cloth.ShouldContain($"dark_color : source_color = vec3({Numbers(day.Dark.R, day.Dark.G, day.Dark.B)});");
      cloth.ShouldContain($"spread = {Numbers(day.Reach)};");
    }
    finally {
      raw.Free();
    }
  }

  [Test]
  public void TestThePlayerCanStopTheClock() => WithRoom(new DateTime(2026, 6, 21, 12, 0, 0), light => {
    var (day, turns) = (light.Lamp.LightColor, 0);
    light.Turned += () => turns++;
    light.Follow(0f);
    turns.ShouldBe(0, "Nothing to do until something changes");

    foreach (var (choice, look, hour) in ((TableLight, string, int)[])[(TableLight.Evening, "evening", 23), (TableLight.Night, "night", 12), (TableLight.Day, "day", 2)]) {
      TableClock.Set(new DateTime(2026, 6, 21, hour, 0, 0));
      Settings.Instance!.Light = choice;
      light.Lamp.LightColor.ShouldNotBe(Look(look).Lamp, "It takes a moment to change");
      light.Hurry();
      light.Lamp.LightColor.ShouldBe(Look(look).Lamp, "Whatever the clock says");
      RoomLight.IsDark.ShouldBe(choice == TableLight.Night);
    }
    light.Lamp.LightColor.ShouldBe(day);
    turns.ShouldBe(3, "Shadows have to be worked out again only when the light has stopped");
  });

  /// <summary>The light in the room turns all the time while it gets dark, and at every touch of the candle. The lighthouses don't blink because of that.</summary>
  [Test]
  public void TestTheLighthousesAreLitOnce() => WithRoom(new DateTime(2026, 12, 24, 12, 0, 0), light => {
    const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Instance;
    var board = new BoardRenderer();
    TestScene.AddChild(board);
    try {
      var follow = typeof(BoardRenderer).GetMethod("LightTheLamps", any)!;
      int Fades() => TestScene.GetTree().GetProcessedTweens().Count;
      void Turn() => follow.Invoke(board, null);
      var before = Fades();
      Turn();
      Fades().ShouldBe(before, "Nobody lights them by day");
      foreach (var _ in (int[])[1, 2]) {
        TableClock.Set(new DateTime(2026, 12, 24, 22, 0, 0));
        before = Fades();
        for (var i = 0; i < 5; i++) Turn();
        Fades().ShouldBe(before + 1);
        TableClock.Set(new DateTime(2026, 12, 25, 12, 0, 0));
        Turn();
      }
    }
    finally { board.Free(); }
  });

  [Test]
  public void TestTheCandleBurnsWhenItGetsDark() => WithRoom(new DateTime(2026, 12, 24, 12, 0, 0), light => {
    var changes = 0;
    light.CandleChanged += () => changes++;
    RoomLight.IsCandleLit.ShouldBeFalse();
    TableClock.Set(new DateTime(2026, 12, 24, 19, 0, 0));
    light.Follow(0f);
    (RoomLight.IsCandleLit, changes).ShouldBe((true, 1));
    light.Lamp.LightColor.ShouldBe(Look("night").Lamp);

    // Without it there is still the moon.
    light.TouchCandle();
    light.Hurry();
    (RoomLight.IsCandleLit, changes).ShouldBe((false, 2));
    light.Lamp.LightColor.ShouldBe(Look("moon").Lamp);
    TableClock.Set(new DateTime(2026, 12, 24, 23, 0, 0));
    light.Follow(0f);
    RoomLight.IsCandleLit.ShouldBeFalse("Nobody lights it again behind the player's back");

    // The next evening is another one.
    TableClock.Set(new DateTime(2026, 12, 25, 12, 0, 0));
    light.Follow(0f);
    TableClock.Set(new DateTime(2026, 12, 25, 19, 0, 0));
    light.Follow(0f);
    RoomLight.IsCandleLit.ShouldBeTrue();
  });

  [Test]
  public void TestLooksMixWithoutLosingAnything() {
    var (day, night) = (Look("day"), Look("night"));
    day.Towards(night, 0f).ShouldBeSameAs(day);
    day.Towards(night, 1f).ShouldBeSameAs(night);
    var half = day.Towards(night, 0.5f);
    half.From.Length().ShouldBe(1f, 0.001f);
    foreach (var property in typeof(RoomLook).GetProperties().Where(p => p.DeclaringType == typeof(RoomLook))) {
      var (a, b, mixed) = (property.GetValue(day), property.GetValue(night), property.GetValue(half));
      if (!Equals(a, b)) (Equals(mixed, a) || Equals(mixed, b)).ShouldBeFalse($"{property.Name} is forgotten on the way");
    }
  }
}
