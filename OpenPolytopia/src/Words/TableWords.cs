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
  public const int TIMER_LIVE = 0, TIMER_DAILY = 1, TIMER_NONE = 2;
  public const byte DRAFT_FREE = 0, DRAFT_UNIQUE = 1, DRAFT_MIRROR = 2;

  public static readonly (string Label, uint Size)[] SIZES = [
    ("Tiny (11×11)", 11), ("Small (14×14)", 14), ("Normal (16×16)", 16), ("Large (18×18)", 18), ("Huge (20×20)", 20), ("Giant (24×24)", 24), ("Massive (30×30)", 30),
  ];
  public static readonly (string Label, MapType Type)[] MAPS = [
    ("Dryland", MapType.Dryland), ("Lakes", MapType.Lakes), ("Continents", MapType.Continents), ("Pangea", MapType.Pangea), ("Archipelago", MapType.Archipelago), ("Water World", MapType.WaterWorld),
  ];
  public static readonly (string Label, GameMode Mode, string Aim)[] MODES = [
    ("Might", GameMode.Might, "The last one standing wins"),
    ("Perfection", GameMode.Perfection, "The best score after 30 turns wins"),
    ("Glory", GameMode.Glory, "The first to 10,000 points wins"),
  ];
  public static readonly (string Label, int Id)[] TIMERS = [("Live", TIMER_LIVE), ("24 hours each", TIMER_DAILY), ("No clock", TIMER_NONE)];
  public static readonly (string Label, byte Count)[] TEAMS = [("None", 0), ("Two", 2), ("Three", 3), ("Four", 4)];
  public static readonly (string Label, byte Mode)[] DRAFTS = [("Any", DRAFT_FREE), ("All different", DRAFT_UNIQUE), ("Like the host", DRAFT_MIRROR)];
  public static readonly (string Label, byte Difficulty)[] LEVELS = [("Easy", 1), ("Normal", 2), ("Hard", 3), ("Crazy", 4)];

  public static string MapName(uint map) => MAPS.FirstOrDefault(known => known.Type == (MapType)map).Label ?? $"Map {map}";
  public static string ModeName(uint mode) => MODES.FirstOrDefault(known => known.Mode == (GameMode)mode).Label ?? $"Mode {mode}";
  public static string AimOf(uint mode) => MODES.FirstOrDefault(known => known.Mode == (GameMode)mode).Aim ?? "";
  public static string TimerName(uint timer) => TIMERS.FirstOrDefault(known => known.Id == timer).Label ?? "";
  public static string TeamsName(byte teams) => TEAMS.FirstOrDefault(known => known.Count == teams).Label ?? "";
  public static string DraftName(byte draft) => DRAFTS.FirstOrDefault(known => known.Mode == draft).Label ?? "";
  public static (string Name, Color Tone) LevelOf(byte difficulty) => (LEVELS.FirstOrDefault(known => known.Difficulty == difficulty).Label ?? "", difficulty switch {
    1 => UiTheme.Success, 2 => UiTheme.Sea, 3 => UiTheme.Brass, _ => UiTheme.Danger,
  });

  /// <summary>Pangea 14×14.</summary>
  public static string MapOf(uint map, uint size) => $"{MapName(map)} {size}×{size}";

  /// <summary>Mode and timer, then only what is different from a normal match.</summary>
  public static string RulesOf(LobbyData table) {
    var rules = new List<string> { ModeName(table.GameMode), TimerName(table.TimerMode).ToLowerInvariant() };
    if (table.Teams > 0) rules.Add($"{TeamsName(table.Teams).ToLowerInvariant()} teams");
    if (table.TribeDraftMode == DRAFT_UNIQUE) rules.Add("all different tribes");
    else if (table.TribeDraftMode == DRAFT_MIRROR) rules.Add("the same tribe for all");
    if (!table.FogEnabled) rules.Add("no fog");
    rules.AddRange(HouseCards.NamesOf(table.House).Select(name => name.ToLowerInvariant()));
    if (table.MapSeed != 0) rules.Add($"seed {table.MapSeed}");
    return string.Join(", ", rules);
  }

  /// <summary>Whoever decides about a table.</summary>
  public static string HostOf(LobbyData table) => table.Host?.Name ?? "Nobody";
  public static string NameOf(LobbyPlayerData player) => player.IsBot ? $"{LevelOf(player.BotDifficulty).Name} bot".TrimStart() : player.Name;
  public static Color ColorOf(LobbyData table, LobbyPlayerData player) => TechCatalog.ColorOf((uint)table.Players.IndexOf(player) + 1, player.Paint);
  public static string TribeOf(uint tribe) => TechCatalog.TribeName((TribeType)tribe);

  /// <summary>What everybody at the table knows about a bot.</summary>
  public static string TemperOf(string bot) => BotCast.TemperOf(bot) switch {
    Temper.Brawler => "Hits first, and asks later",
    Temper.Builder => "Would rather build than fight",
    Temper.Explorer => "Wants to see what is under every tile",
    Temper.Diplomat => "Always has a treaty at hand",
    Temper.Schemer => "Smiles until you turn around",
    Temper.Grump => "Wants to be left alone, and makes sure of it",
    _ => "Nobody knows much about this one",
  };

  /// <summary>Says what a table is waiting for, in one sentence, and whether the host can start.</summary>
  /// <param name="table">The table.</param>
  /// <param name="me">Whoever reads it.</param>
  /// <param name="decides">Whether they are the host.</param>
  public static (string Words, bool IsReady) Waiting(LobbyData table, LobbyPlayerData me, bool decides) {
    if (table.Starting) return ("The match is about to start", true);
    if (table.PlayersCount < LobbyRules.MIN_PLAYERS) return ("Add a bot, or wait for somebody to sit down", false);
    if (table.IsOneTeam) return ("Everybody is in the same team: somebody has to change", false);
    var missing = table.Players.Where(player => !player.Ready && player != table.Host).ToList();
    if (missing.Contains(me)) return ("Press the button when you are ready", false);
    if (missing.Count > 0) {
      var away = missing.Find(player => !player.Online);
      return decides && away != null ? ($"{away.Name} is away: wait, or free the seat", false) : ($"Waiting for {Phrases.List([.. missing.Select(player => player.Name)])}", false);
    }
    if (!decides) return ($"Waiting for {HostOf(table)} to start", false);
    return (table.PlayersCount < table.MaxPlayers ? "Everybody is ready. The free seats stay empty" : "Everybody is ready", true);
  }

  /// <summary>Why something couldn't be done at a table.</summary>
  public static string Refusal(LobbyActionResult result) => result switch {
    LobbyActionResult.LobbyNotFound => "That table is not there any more",
    LobbyActionResult.LobbyAlreadyStarted => "That match has already started",
    LobbyActionResult.LobbyFull => "Somebody took the last seat",
    LobbyActionResult.TribeTaken => "Somebody already plays that tribe here: choose another one",
    LobbyActionResult.TooManyLobbies => "You are already sitting at too many tables",
    LobbyActionResult.NoRoom => "There are too many people here for that map",
    LobbyActionResult.NotEnoughPlayers => "A match needs at least two players",
    LobbyActionResult.NotEverybodyReady => "Somebody is not ready yet",
    LobbyActionResult.OneTeam => "Everybody is in the same team: somebody has to change",
    LobbyActionResult.NotHost => "Only the host can do that",
    LobbyActionResult.PaintTaken => "Somebody has just taken that paint",
    _ => $"The server answered: {TechCatalog.Spaced(result.ToString()).ToLowerInvariant()}",
  };
}
