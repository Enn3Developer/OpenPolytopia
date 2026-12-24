namespace OpenPolytopia;

using System;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What the rulebook opens at from here: whatever is selected, or the window that is open.</summary>
public partial class GameHud : IReader {
  private string? _subject;

  string? IReader.Subject => true switch {
    _ when !_built => null,
    _ when _gameOverOverlay.Visible => Lessons.WINNING,
    _ when _cityRewardOverlay.Visible => Lessons.GIFTS,
    _ when _techTree.Visible => Lessons.LEARNING,
    _ when _monumentsPanel.Visible => Lessons.MONUMENTS,
    _ when _scoreboardPanel.Visible => Lessons.PEACE,
    _ when _selection.Visible => _subject,
    _ => null,
  };

  (TribeType Tribe, Color Color) IReader.Pieces => _lastState is { MyPlayerId: > 0 } state
    ? (state.TribeOf(state.MyPlayerId), TechCatalog.PlayerColor(state.MyPlayerId))
    : (Settings.Instance?.Tribe ?? TribeType.Imperius, TechCatalog.PlayerColor(1));

  private Button RulesButton() => Ui.IconButton("book", () => Rulebook.Instance?.Open(_subject), "Read about it in the rulebook (F1)");

  /// <summary>The entry about a tile: the unit on it, or what is on the ground, with the same name that the panel shows.</summary>
  internal static string SubjectAt(ClientGameState state, Vector2I pos, bool ground) {
    if (!state.IsTileExplored(pos)) return Almanac.IdOf(Land.Fog);
    if (!ground && state.Troops[pos] is var troop && troop.IsValid()) return Almanac.IdOf(troop.Type);
    if (state.GetCityAt(pos) is { Owner: > 0 }) return Almanac.IdOf(Land.City);
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return Almanac.IdOf(Land.Village);
    if (Construction.TypeAt(state, pos) is { } building) return Almanac.IdOf(building);
    if (TroopMovement.IsBridge(tile)) return Almanac.IdOf(BuildingType.Bridge);
    if (tile.Ruin) return Almanac.IdOf(Land.Ruin);
    if (IsLighthouse(state, pos)) return Almanac.IdOf(Land.Lighthouse);
    if (SeesSpores(state, pos)) return Almanac.IdOf(Land.Spores);
    return state.GetOverlay(pos) switch {
      TileOverlay.Ice => Almanac.IdOf(Land.Ice),
      TileOverlay.Flooded => Almanac.IdOf(Land.Flooded),
      TileOverlay.Algae => Almanac.IdOf(BuildingType.Algae),
      // Names of what grows on the ground, and of the ground itself, are the ones of the entries.
      _ => Almanac.IdOf(Enum.Parse<Land>(ResourceName(tile) ?? TileKindName(tile.Kind))),
    };
  }
}
