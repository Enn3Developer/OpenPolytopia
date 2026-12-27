namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// The turn of a bot: what it sees, what comes to its mind, and what it can do. It plays by the same rules as everybody, and only knows what
/// it can see.
/// </summary>
internal sealed class BotTurn(GameSession session, PlayerState bot, BotTurnContext context) {
  /// <summary>What it wants to have left after it has paid for something that can wait.</summary>
  private const uint SAVINGS = 6;
  /// <summary>Below this share of its health a unit stays put and lets its wounds close.</summary>
  private const double WOUNDED = 0.5;

  public Game Game => session.Game;
  public PlayerState Bot => bot;
  public int Id => bot.Id;

  // Who it is ----------------------------------------------------------------------------------------------------------------

  public Temper Temper { get; } = BotCast.TemperOf(session.SeatOf(bot.Id).Name);
  public Nature Nature => Nature.Of(Temper);

  /// <summary>Whether it has only just learned the game.</summary>
  public bool IsBeginner => bot.BotDifficulty <= 1;
  /// <summary>Whether it looks before it leaps.</summary>
  public bool IsCareful => bot.BotDifficulty >= 3;
  /// <summary>How often it doesn't think of something that it could do.</summary>
  public double Slip => bot.BotDifficulty switch { 1 => 0.35, 2 => 0.2, _ => 0.0 };

  // What it sees -------------------------------------------------------------------------------------------------------------

  /// <summary>The tiles that it knows.</summary>
  public HashSet<uint> Visible { get; } = session.Game.GetVisibleTiles(bot.Id);

  /// <summary>Who could get into its cities, as far as it can tell.</summary>
  public Lookout Lookout => _lookout ??= new Lookout(this);
  private Lookout? _lookout;

  /// <summary>Everything worth walking to.</summary>
  public Sights Sights => _sights ??= new Sights(this);
  private Sights? _sights;

  public IEnumerable<(Vector2I At, TroopData Unit)> Units => Game.Troops.Troops()
    .Where(entry => entry.Troop.Player == (uint)Id).Select(entry => (Game.Grid.IndexToGridPosition(entry.Index), entry.Troop));

  public IEnumerable<(uint Id, Vector2I At)> Cities =>
    Game.CityIdsOf(Id).Select(city => (city, Game.Grid.IndexToGridPosition(Game.Cities.GetIndex(city))));

  public bool Sees(Vector2I at) => Visible.Contains(Game.Grid.GridPositionToIndex(at));

  public bool IsEnemy(int player) => !Game.AreFriends(Id, player) && !Game.IsAttackLocked(Id, player);

  /// <summary>Whether there is an enemy on a tile that the bot can see.</summary>
  public bool HoldsEnemy(Vector2I at) {
    var unit = Game.Troops[at];
    return unit.IsValid() && unit.Player != (uint)Id && IsEnemy((int)unit.Player) && Sees(at) && !Game.IsTroopHiddenFrom(Id, at);
  }

  /// <summary>Whether a tile holds a village or a city that the bot could take.</summary>
  public bool IsPrize(Vector2I at) => Game.CityAt(at) is { } city && city.Owner != Id && (city.Owner == 0 || IsEnemy(city.Owner));

  public int EnemiesNear(Vector2I center, int radius) {
    var count = 0;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var at = center + new Vector2I(dx, dy);
        if (Game.IsInside(at) && HoldsEnemy(at)) count++;
      }
    }
    return count;
  }

  public bool IsWounded(Vector2I at) => Game.Troops[at].Hp <= Game.MaxHpAt(at) * WOUNDED;

  /// <summary>Whether it can pay for something that can wait, and still have something left.</summary>
  public bool CanSpare(uint cost) => bot.Stars >= cost + SAVINGS;

  // What comes to its mind ---------------------------------------------------------------------------------------------------

  /// <summary>Whether it's in the mood for something.</summary>
  public bool Feels(double chance) => context.Rng.NextDouble() < chance;

  /// <summary>Whether something comes to its mind this turn. What it has forgotten once it doesn't remember until the next one.</summary>
  public bool ThinksOf(string idea, double chance) {
    if (!context.Thoughts.TryGetValue(idea, out var comes)) context.Thoughts[idea] = comes = Feels(chance);
    return comes;
  }

  /// <summary>Whether whoever isn't that good forgets about something altogether.</summary>
  public bool Forgets(string idea) => Slip > 0.0 && ThinksOf($"no {idea}", Slip);

  // What it does -------------------------------------------------------------------------------------------------------------

  /// <summary>Whether the rules have said no to something. It isn't tried again before the next turn.</summary>
  public bool HasFailed(Attempt attempt) => context.Refused.Count > 0 && context.Refused.Contains(attempt);

  /// <summary>Does something. Returns nothing if the rules don't let it.</summary>
  public Outcome? Do(Attempt attempt) {
    if (HasFailed(attempt)) return null;
    var outcome = attempt.By(session, Id);
    if (outcome.Result == GameActionResult.Ok) return outcome;
    context.Refused.Add(attempt);
    return null;
  }

  /// <summary>The same for what is enough once a turn, whatever comes of it.</summary>
  public Outcome? DoOnce(Attempt attempt) {
    var outcome = Do(attempt);
    context.Refused.Add(attempt);
    return outcome;
  }

  /// <summary>Has a unit do something where it is, if the rules allow it.</summary>
  public Outcome? Act(Vector2I at, TileActionKind action) =>
    TileActions.Check(Game, Id, at, action) == GameActionResult.Ok ? Do(Attempt.Act(at, action)) : null;
}
