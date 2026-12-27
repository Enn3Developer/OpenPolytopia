namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// The match of a day. It comes out of the date and of the box of the server, so it's the same for everybody there, and nobody
/// can rehearse it somewhere else. Like crosswords it gets harder during the week, and on Sundays it's larger.
/// </summary>
/// <param name="Day">Number of the day, see <see cref="DateOnly.DayNumber"/>.</param>
/// <param name="Seed">What the land grows from.</param>
/// <param name="Name">What it's called.</param>
/// <param name="Tribe">Who the player is today.</param>
/// <param name="Map">The kind of land.</param>
/// <param name="WorldSize">Tiles on each side.</param>
/// <param name="Turns">After these the best score wins.</param>
/// <param name="Difficulty">How good the bots are.</param>
/// <param name="Rivals">Who they are, with the tribes they play.</param>
public sealed record DailyMatch(int Day, int Seed, string Name, TribeType Tribe, MapType Map, uint WorldSize, uint Turns, byte Difficulty,
  IReadOnlyList<(string Name, TribeType Tribe)> Rivals) {
  /// <param name="day">Number of the day.</param>
  /// <param name="box">Something that only this server knows.</param>
  /// <param name="tribes">Everybody who can be played.</param>
  public static DailyMatch Of(int day, int box, IReadOnlyList<TribeType> tribes) {
    // Numbers that come from a seed are always the same, whatever the machine.
    var random = new Random(HashOf(day, box));
    var weekday = DateOnly.FromDayNumber(day).DayOfWeek;
    var (size, rivals, turns, difficulty) = weekday switch {
      DayOfWeek.Monday => (11u, 2, 20u, (byte)1),
      DayOfWeek.Tuesday or DayOfWeek.Wednesday => (14u, 3, 20u, (byte)2),
      DayOfWeek.Thursday or DayOfWeek.Friday => (14u, 3, 20u, (byte)3),
      DayOfWeek.Saturday => (14u, 2, 20u, (byte)4),
      _ => (16u, 4, 25u, (byte)3)
    };
    var hands = tribes.OrderBy(_ => random.Next()).Take(rivals + 1).ToList();
    var cast = BotCast.Names.Order(StringComparer.Ordinal).OrderBy(_ => random.Next()).Take(rivals).ToList();
    var (seed, map) = (random.Next(1, int.MaxValue), (MapType)random.Next(Enum.GetValues<MapType>().Length));
    // The name comes last: whoever thinks of new ones must not change the land of a day that has already begun.
    return new DailyMatch(day, seed, TableNames.Draw(random), hands[0], map, size, turns, difficulty, [.. cast.Select((name, i) => (name, hands[i + 1]))]);
  }

  /// <summary>Days that follow each other must not look like each other. <see cref="HashCode"/> changes every time it runs.</summary>
  private static int HashOf(int day, int box) {
    var mixed = ((ulong)(uint)day << 32 | (uint)box) * 0x9E3779B97F4A7C15UL;
    mixed = (mixed ^ (mixed >> 32)) * 0xD6E8FEB86659FD93UL;
    return (int)(mixed >> 33);
  }

  /// <summary>The table, with everybody already sitting at it. Nobody is in a hurry, and nobody else has to see how it goes.</summary>
  public LobbyData SetFor(uint account, string name, ulong id, Kit kit = default) => new() {
    Id = id, Name = Name,
    Rules = new TableRules {
      MaxPlayers = (uint)Rivals.Count + 1, WorldSize = WorldSize, Map = Map, Mode = GameMode.Perfection, Timer = TurnTimerMode.None,
      HasFog = true
    },
    Players = [
      new LobbyPlayerData { PlayerId = account, Name = name, Tribe = (uint)Tribe, Ready = true, Kit = kit },
      .. Rivals.Select((rival, i) => new LobbyPlayerData {
        PlayerId = LobbyManager.BOT_ID_BASE | (uint)(i + 1), Name = rival.Name, Tribe = (uint)rival.Tribe, Ready = true, IsBot = true,
        BotDifficulty = Difficulty, Kit = BotCast.KitOf(rival.Name)
      })
    ]
  };
}
