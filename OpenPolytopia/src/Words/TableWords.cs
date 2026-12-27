namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;

/// <summary>How everything that can be decided about a match is called, and how a table is described to who hasn't sat down yet.</summary>
internal static class TableWords {
  public static readonly (string Label, uint Size)[] SIZES = [
    ("Tiny (11×11)", 11), ("Small (14×14)", 14), ("Normal (16×16)", 16), ("Large (18×18)", 18), ("Huge (20×20)", 20), ("Giant (24×24)", 24), ("Massive (30×30)", 30),
  ];
  public static readonly (string Label, MapType Type)[] MAPS = [
    ("Dryland", MapType.Dryland), ("Lakes", MapType.Lakes), ("Continents", MapType.Continents), ("Pangea", MapType.Pangea), ("Archipelago", MapType.Archipelago), ("Water World", MapType.WaterWorld),
  ];
  public static readonly (string Label, GameMode Mode, string Aim)[] MODES = [
    ("Might", GameMode.Might, "Last one standing wins"),
    ("Perfection", GameMode.Perfection, $"Most points after {GameSettings.DEFAULT_PERFECTION_TURNS} turns wins"),
    ("Glory", GameMode.Glory, $"First to {Phrases.Points(GameSettings.DEFAULT_GLORY_SCORE_TARGET)} points wins"),
  ];
  public static readonly (string Label, TurnTimerMode Timer)[] TIMERS = [("Live", TurnTimerMode.Live), ("24 hours a turn", TurnTimerMode.Daily), ("No clock", TurnTimerMode.None)];
  public static readonly (string Label, byte Count)[] TEAMS = [("None", 0), ("Two", 2), ("Three", 3), ("Four", 4)];
  public static readonly (string Label, TribeDraft Draft)[] DRAFTS = [("Any", TribeDraft.Free), ("All different", TribeDraft.Unique), ("Same as host", TribeDraft.Mirror)];
  public static readonly (string Label, byte Difficulty)[] LEVELS = [("Easy", 1), ("Normal", 2), ("Hard", 3), ("Crazy", 4)];

  public static string MapName(MapType map) => MAPS.FirstOrDefault(known => known.Type == map).Label ?? $"Map {map}";
  public static string ModeName(GameMode mode) => MODES.FirstOrDefault(known => known.Mode == mode).Label ?? $"Mode {mode}";
  public static string AimOf(GameMode mode) => MODES.FirstOrDefault(known => known.Mode == mode).Aim ?? "";
  public static string TimerName(TurnTimerMode timer) => TIMERS.FirstOrDefault(known => known.Timer == timer).Label ?? "";
  public static string TeamsName(byte teams) => TEAMS.FirstOrDefault(known => known.Count == teams).Label ?? "";
  public static string DraftName(TribeDraft draft) => DRAFTS.FirstOrDefault(known => known.Draft == draft).Label ?? "";
  public static (string Name, Color Tone) LevelOf(byte difficulty) => (LEVELS.FirstOrDefault(known => known.Difficulty == difficulty).Label ?? "", difficulty switch {
    1 => UiTheme.Success, 2 => UiTheme.Sea, 3 => UiTheme.Brass, _ => UiTheme.Danger,
  });

  /// <summary>Pangea 14×14.</summary>
  public static string MapOf(MapType map, uint size) => $"{MapName(map)} {size}×{size}";

  /// <summary>Mode and timer, then only what is different from a normal match.</summary>
  public static string RulesOf(TableRules rules) {
    // There isn't much room in a list, and the house rules at the end are what people have to know.
    var words = new List<string> { ModeName(rules.Mode), rules.Timer == TurnTimerMode.Daily ? "24 h" : TimerName(rules.Timer).ToLowerInvariant() };
    if (rules.Teams > 0) words.Add($"{TeamsName(rules.Teams).ToLowerInvariant()} teams");
    if (rules.Draft == TribeDraft.Unique) words.Add("no two tribes the same");
    else if (rules.Draft == TribeDraft.Mirror) words.Add("same tribe for everyone");
    if (!rules.HasFog) words.Add("no fog");
    words.AddRange(HouseCards.NamesOf(rules.House).Select(name => name.ToLowerInvariant()));
    if (rules.MapSeed != 0) words.Add($"seed {rules.MapSeed}");
    return string.Join(", ", words);
  }

  /// <summary>Whoever decides about a table.</summary>
  public static string HostOf(LobbyData table) => table.Host?.Name ?? "Nobody";
  public static string NameOf(LobbyPlayerData player) => player.IsBot ? $"{LevelOf(player.BotDifficulty).Name} bot".TrimStart() : player.Name;
  public static Color ColorOf(LobbyData table, LobbyPlayerData player) => Palette.Of((uint)table.Players.IndexOf(player) + 1, player.Paint);
  public static string TribeOf(uint tribe) => TribeWords.NameOf((TribeType)tribe);

  /// <summary>What everybody at the table knows about a bot.</summary>
  public static string TemperOf(string bot) => BotCast.TemperOf(bot) switch {
    Temper.Brawler => "Attacks first, asks later",
    Temper.Builder => "Would rather build than fight",
    Temper.Explorer => "Cannot leave a single tile in the fog",
    Temper.Diplomat => "Loves a good peace treaty",
    Temper.Schemer => "Friendly until you look away",
    Temper.Grump => "Just wants to be left alone, and means it",
    _ => "No telling how this one plays",
  };

  /// <summary>Says what a table is waiting for, in one sentence, and whether the host can start.</summary>
  /// <param name="table">The table.</param>
  /// <param name="me">Whoever reads it.</param>
  /// <param name="decides">Whether they are the host.</param>
  public static (string Words, bool IsReady) Waiting(LobbyData table, LobbyPlayerData me, bool decides) {
    if (table.Starting) return ("Match is about to start", true);
    if (table.PlayersCount < LobbyRules.MIN_PLAYERS) return ("Add a bot or wait for someone to take a seat", false);
    if (table.IsOneTeam) return ("Everyone is on the same team; someone has to switch", false);
    var missing = table.Players.Where(player => !player.Ready && player != table.Host).ToList();
    if (missing.Contains(me)) return ("Press the button when you're ready", false);
    if (missing.Count > 0) {
      var away = missing.Find(player => !player.Online);
      return decides && away != null ? ($"{away.Name} is away; wait or remove them", false) : ($"Waiting for {Phrases.List([.. missing.Select(player => player.Name)])}", false);
    }
    if (!decides) return ($"Waiting for {HostOf(table)} to start", false);
    return (table.PlayersCount < table.MaxPlayers ? "Everyone here is ready; open seats stay empty" : "Full table, all ready", true);
  }

  /// <summary>Why something couldn't be done at a table.</summary>
  public static string Refusal(LobbyActionResult result) => result switch {
    LobbyActionResult.LobbyNotFound => "That table is gone",
    LobbyActionResult.LobbyAlreadyStarted => "That match has already started",
    LobbyActionResult.LobbyFull => "Someone just took the last seat",
    LobbyActionResult.TribeTaken => "Already taken at this table; pick another tribe",
    LobbyActionResult.TooManyLobbies => "You're at too many tables already, or the server is full",
    LobbyActionResult.NoRoom => "Too many players for this map size",
    LobbyActionResult.NotEnoughPlayers => "You need at least 2 players to start",
    LobbyActionResult.NotEverybodyReady => "Not everyone is ready yet",
    LobbyActionResult.OneTeam => "Can't fight your own team; someone has to switch",
    LobbyActionResult.NotHost => "Only the host can do that",
    LobbyActionResult.PaintTaken => "Someone just grabbed that paint",
    _ => $"Server said: {Phrases.Spaced(result.ToString()).ToLowerInvariant()}",
  };
}
