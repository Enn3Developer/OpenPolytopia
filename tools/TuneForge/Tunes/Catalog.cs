namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Score;

/// <summary>All the music of the game.</summary>
public static class Catalog {
  public static IEnumerable<Tune> All(Band band) => [
    Menu.Write(band), Meadow.Write(band), Campfire.Write(band), Lagoon.Write(band), Candle.Write(band), Snowfall.Write(band), War.Write(band),
    Endings.Victory(band), Endings.Defeat(band),
  ];
}
