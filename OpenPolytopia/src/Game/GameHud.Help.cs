namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>
/// For those who don't know yet, or have forgotten: what the rulebook opens at from here, and where the notes of the first
/// match can hang.
/// </summary>
public partial class GameHud : IReader {
  private string? _subject;
  private Button _techButton = null!, _rulesButton = null!;
  private StepNotes _notes = null!;

  /// <summary>They lie on what is always on the screen, and below whatever opens over it.</summary>
  private void BuildNotes() {
    _notes = new StepNotes(this) { Name = "StepNotes" };
    AddChild(_notes);
    _notes.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
  }

  // The rulebook ----------------------------------------------------------------------------------------------------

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
    ? (state.TribeOf(state.MyPlayerId), state.ColorOf(state.MyPlayerId))
    : (Settings.Instance?.Tribe ?? TribeType.Imperius, MySet.Color);

  private Button RulesButton() => _rulesButton = Ui.IconButton("book", () => Rulebook.Instance?.Open(_subject), "Read about it in the rulebook (F1)");

  /// <summary>The entry about a tile: the unit on it, or what is on the ground, with the same name that the panel shows.</summary>
  internal static string SubjectAt(ClientGameState state, Vector2I pos, bool ground) {
    if (!state.IsTileExplored(pos)) return Almanac.IdOf(Land.Fog);
    if (!ground && state.Troops[pos] is var troop && troop.IsValid()) return Almanac.IdOf(troop.Type);
    if (state.GetCityAt(pos) is { Owner: > 0 }) return Almanac.IdOf(Land.City);
    var tile = state.Grid[pos];
    if (tile.Kind == TileKind.Village) return Almanac.IdOf(Land.Village);
    if (Monuments.LighthouseAt(state, pos) != 0) return Almanac.IdOf(Land.Lighthouse);
    if (Construction.TypeAt(state, pos) is { } building) return Almanac.IdOf(building);
    if (TroopMovement.IsBridge(tile)) return Almanac.IdOf(BuildingType.Bridge);
    if (tile.Ruin) return Almanac.IdOf(Land.Ruin);
    if (Monuments.LighthouseAt(state, pos) != 0) return Almanac.IdOf(Land.Lighthouse);
    if (SeesSpores(state, pos)) return Almanac.IdOf(Land.Spores);
    return state.GetOverlay(pos) switch {
      TileOverlay.Ice => Almanac.IdOf(Land.Ice),
      TileOverlay.Flooded => Almanac.IdOf(Land.Flooded),
      TileOverlay.Algae => Almanac.IdOf(BuildingType.Algae),
      // Names of what grows on the ground, and of the ground itself, are the ones of the entries.
      _ => Almanac.IdOf(Enum.Parse<Land>(ResourceName(tile) ?? TileKindName(tile.Kind))),
    };
  }

  // Where things are ----------------------------------------------------------------------------------------------------

  /// <summary>The place on the screen of what a note is about; null while it can't be seen.</summary>
  internal Rect2? PlaceOf(Spot spot) => PlaceOf(spot switch {
    Spot.Technologies => _techButton,
    Spot.EndTurn => _endTurnButton,
    Spot.Rulebook => _rulesButton,
    Spot.Card => _cards.GetChildren().OfType<ActionCard>().FirstOrDefault(card => card.IsAvailable),
    _ => null,
  });

  private static Rect2? PlaceOf(Control? part) => part is { } there && there.IsVisibleInTree() && there.Size.X > 0f ? there.GetGlobalRect() : null;

  /// <summary>What has opened because something was selected.</summary>
  internal IEnumerable<Rect2> Opened() => ((Control[])[_selection, _cards]).Select(PlaceOf).OfType<Rect2>();

  /// <summary>What is always better not to cover.</summary>
  internal IEnumerable<Rect2> Taken() =>
    ((Control[])[_purse, _turnPlaque, (Control)_techButton.GetParent(), _selection, _cards, _nextUnitButton, _endTurnButton, _side]).Select(PlaceOf).OfType<Rect2>();
}
