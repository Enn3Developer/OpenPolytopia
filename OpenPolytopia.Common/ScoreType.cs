namespace OpenPolytopia.Common;

public enum ScoreTypeKind {
  DiscoveredTile,
  ClaimedTile,
  TroopSpawned,
  CityLevelUp,
  VillageConquered,
  TemplesBuilt,
  TempleGrown,
  NewTech,
  ParkBuilt,
  MonumentsBuilt,
  TempleLost,
  LoseTroop,
  ParkDestroyed,
  MonumentsDestroyed,
  LoseCity,
}

/// <summary>A single scoring event and the points it is worth.</summary>
public readonly record struct ScoreType {
  public ScoreTypeKind Kind { get; }
  private readonly uint _amount;
  private readonly uint _stars;

  private ScoreType(ScoreTypeKind kind, uint amount = 0, uint stars = 0) {
    Kind = kind;
    _amount = amount;
    _stars = stars;
  }

  public static readonly ScoreType DiscoveredTile = new(ScoreTypeKind.DiscoveredTile);
  public static readonly ScoreType ClaimedTile = new(ScoreTypeKind.ClaimedTile);
  public static readonly ScoreType VillageConquered = new(ScoreTypeKind.VillageConquered);
  public static readonly ScoreType TemplesBuilt = new(ScoreTypeKind.TemplesBuilt);
  public static readonly ScoreType TempleGrown = new(ScoreTypeKind.TempleGrown);
  public static readonly ScoreType ParkBuilt = new(ScoreTypeKind.ParkBuilt);
  public static readonly ScoreType MonumentsBuilt = new(ScoreTypeKind.MonumentsBuilt);
  public static readonly ScoreType ParkDestroyed = new(ScoreTypeKind.ParkDestroyed);
  public static readonly ScoreType MonumentsDestroyed = new(ScoreTypeKind.MonumentsDestroyed);

  public static ScoreType TroopSpawned(uint number, uint stars) => new(ScoreTypeKind.TroopSpawned, number, stars);
  public static ScoreType CityLevelUp(uint numberOfLevels) => new(ScoreTypeKind.CityLevelUp, numberOfLevels);
  public static ScoreType LoseTroop(uint stars) => new(ScoreTypeKind.LoseTroop, stars: stars);
  public static ScoreType LoseCity(uint cityLevel) => new(ScoreTypeKind.LoseCity, cityLevel);
  /// <summary>A technology, worth more the deeper it sits in its branch.</summary>
  public static ScoreType NewTech(uint tier) => new(ScoreTypeKind.NewTech, tier + 1);
  /// <summary>A temple of a given level, gone with everything it earned.</summary>
  public static ScoreType TempleLost(uint level) => new(ScoreTypeKind.TempleLost, level);

  public int ToInt() => Kind switch {
    ScoreTypeKind.DiscoveredTile => 5,
    ScoreTypeKind.ClaimedTile => 20,
    ScoreTypeKind.TroopSpawned => (int)(_amount * ((_stars * 5) + 5)),
    ScoreTypeKind.CityLevelUp or ScoreTypeKind.TempleGrown => (int)(50 * Math.Max(1, _amount)),
    ScoreTypeKind.VillageConquered or ScoreTypeKind.TemplesBuilt => 100,
    ScoreTypeKind.NewTech => (int)(100 * _amount),
    ScoreTypeKind.ParkBuilt => 250,
    ScoreTypeKind.MonumentsBuilt => 400,
    ScoreTypeKind.TempleLost => -(TemplesBuilt.ToInt() + (int)((Math.Max(1, _amount) - 1) * 50)),
    ScoreTypeKind.LoseTroop => -TroopSpawned(1, _stars).ToInt(),
    ScoreTypeKind.ParkDestroyed => -ParkBuilt.ToInt(),
    ScoreTypeKind.MonumentsDestroyed => -MonumentsBuilt.ToInt(),
    ScoreTypeKind.LoseCity => -(VillageConquered.ToInt() + (int)(50 * _amount)),
    _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown score type"),
  };
}
