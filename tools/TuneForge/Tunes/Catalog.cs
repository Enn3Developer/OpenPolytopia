namespace TuneForge.Tunes;

using TuneForge.Instruments;
using TuneForge.Score;
using TuneForge.Tunes.Tribes;

/// <summary>All the music of the game.</summary>
public static class Catalog {
  public static IEnumerable<Tune> All(Band band) => [
    Menu.Write(band), Meadow.Write(band), Campfire.Write(band), Lagoon.Write(band), Candle.Write(band), Snowfall.Write(band), War.Write(band),
    Endings.Victory(band), Endings.Defeat(band),
    // One for every tribe, in the order in which they sit down at the table. Each of them says the first six notes of the
    // main theme once, with an accent of its own: somebody taught them all the same song.
    XinXi.Write(band), Imperius.Write(band), Bardur.Write(band), Oumaji.Write(band), Kickoo.Write(band), Hoodrick.Write(band),
    Luxidoor.Write(band), Vengir.Write(band), Zebasi.Write(band), AiMo.Write(band), Quetzali.Write(band),
    Yadakk.Write(band), Aquarion.Write(band), Elyrion.Write(band), Polaris.Write(band), Cymanti.Write(band),
  ];
}
