namespace OpenPolytopia.Common;

using Godot;

/// <summary>Deterministic tribe-themed city name lookup without wire overhead.</summary>
public static class CityNames {
  // cspell:disable
  private static readonly string[] _imperius = [
    "Romaia", "Luma", "Tiberi", "Aurelia", "Solis", "Octavia", "Verona", "Caelia",
    "Maris", "Vesta", "Sabina", "Ostia", "Latia", "Valera", "Tivoli", "Capua",
  ];

  private static readonly string[] _bardur = [
    "Kjolgr", "Urka", "Fjordr", "Skadi", "Braka", "Thorn", "Haldor", "Varka",
    "Bjorne", "Draven", "Krag", "Svala", "Ulfir", "Nordi", "Grimr", "Boreas",
  ];

  private static readonly string[] _oumaji = [
    "Sakhara", "Zafira", "Qadim", "Oasis", "Tarek", "Kharim", "Samira", "Mirage",
    "Darja", "Fayed", "Nazir", "Rami", "Zahra", "Hadir", "Jamil", "Kasim",
  ];

  private static readonly string[] _kickoo = [
    "Tikiwa", "Moana", "Korali", "Wailu", "Lani", "Manaia", "Kailua", "Nalu",
    "Hilo", "Puna", "Makua", "Tanoa", "Aroa", "Kona", "Sama", "Loma",
  ];

  private static readonly string[] _vengir = [
    "Mordak", "Kraz", "Ashur", "Vexen", "Drak", "Sable", "Cinder", "Malor",
    "Skorn", "Thrax", "Obsid", "Vorak", "Riven", "Graven", "Dread", "Zarek",
  ];

  private static readonly string[] _elyrion = [
    "Sylfari", "Lirien", "Faelor", "Verdan", "Aelith", "Thalia", "Nymra", "Eloria",
    "Gaelin", "Seren", "Caelen", "Lorien", "Briar", "Feyra", "Alder", "Eira",
  ];

  private static readonly string[] _xinXi = [
    "Kuroda", "Sakura", "Minato", "Haruka", "Shizen", "Takeda", "Renji", "Akari",
    "Kenshi", "Yume", "Mori", "Fujin", "Sora", "Kaze", "Hotaru", "Takumi",
  ];

  private static readonly string[] _zebasi = [
    "Savani", "Kijani", "Zuri", "Amani", "Tambo", "Jua", "Nala", "Kora",
    "Makini", "Safi", "Simba", "Imani", "Baraka", "Kwame", "Lindi", "Mwanga",
  ];

  private static readonly string[] _hoodrick = [
    "Oaken", "Fletch", "Bramble", "Alden", "Rowan", "Mossy", "Thicket", "Fern",
    "Glade", "Yewen", "Larkin", "Hawthorn", "Willow", "Copse", "Rusk", "Barrow",
  ];

  private static readonly string[] _aiMo = [
    "Lhasa", "Tenzin", "Bodhi", "Darma", "Kailas", "Nima", "Pema", "Sanga",
    "Dorje", "Karma", "Zanskar", "Shambala", "Gyalpo", "Chomo", "Rigzin", "Tashi",
  ];

  private static readonly string[] _quetzali = [
    "Itzam", "Tlaloc", "Quetzal", "Palenq", "Copan", "Tikal", "Xochil", "Coatl",
    "Yaxha", "Cozum", "Chichen", "Tepec", "Balam", "Kinich", "Mayan", "Uxmal",
  ];

  private static readonly string[] _yadakk = [
    "Samark", "Bukhara", "Karavan", "Turan", "Mirza", "Zafar", "Sogdi", "Khiva",
    "Farhad", "Bazar", "Almaty", "Merv", "Tashk", "Sirdar", "Darvaz", "Osh",
  ];
  // cspell:enable

  private static readonly string[] _defaultNames = [
    "Haven", "Meadow", "Crest", "Hollow", "Vale", "Ridge", "Brook", "Harbor",
    "Field", "Spire", "Grove", "Reach", "Point", "Gate", "Stone", "Crown",
  ];

  /// <summary>Returns a deterministic city name for the given biome, city identifier, and tile coordinates.</summary>
  public static string NameFor(TribeType biome, uint cityId, Vector2I position) {
    var names = biome switch {
      TribeType.Imperius => _imperius,
      TribeType.Bardur => _bardur,
      TribeType.Oumaji => _oumaji,
      TribeType.Kickoo => _kickoo,
      TribeType.Vengir => _vengir,
      TribeType.Elyrion => _elyrion,
      TribeType.XinXi => _xinXi,
      TribeType.Zebasi => _zebasi,
      TribeType.Hoodrick => _hoodrick,
      TribeType.AiMo => _aiMo,
      TribeType.Quetzali => _quetzali,
      TribeType.Yadakk => _yadakk,
      _ => _defaultNames,
    };

    var x = unchecked((uint)position.X);
    var y = unchecked((uint)position.Y);
    var index = unchecked(cityId + (x * 7u) + (y * 13u)) % (uint)names.Length;
    return names[index];
  }
}
