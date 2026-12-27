namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>
/// The note next to the pointer: what a click would do, and who is there. Whatever can be seen on the board, or read on the sign of a city, isn't
/// said again: over most tiles there is nothing to say.
/// </summary>
internal sealed partial class HoverTag : PanelContainer {
  private const ulong PATIENCE_MS = 350;

  private readonly Label _title = Ui.Text("", "OnWoodStrong"), _note = Ui.Text("", "OnWoodCaption");
  private Vector2I? _tile;
  private ulong _since;

  /// <summary>All that is written on it.</summary>
  internal string Words => $"{_title.Text}: {_note.Text}";

  /// <summary>Whether something covers the board, and nobody is looking at tiles.</summary>
  public bool IsCovered { get; set; }

  public HoverTag() {
    (ThemeTypeVariation, MouseFilter, Visible) = ("HoverTag", MouseFilterEnum.Ignore, false);
    AddChild(Ui.Column(-1, _title, _note));
  }

  public void Point(ClientGameState state, Vector2I? selected, Vector2I? tile, AttackTargetInfo? attack, HashSet<Vector2I>? reachable) {
    var (title, note) = tile is { } at && state.IsInside(at) && state.IsTileExplored(at) ? Describe(state, selected, at, attack, reachable) : ("", "");
    (_title.Text, _note.Text, _note.Visible) = (title, note, note.Length > 0);
    var hasNothing = title.Length == 0 || tile == selected;
    if (tile != _tile || hasNothing) Visible = false;
    if (tile != _tile) _since = Time.GetTicksMsec();
    _tile = hasNothing ? null : tile;
    ResetSize();
  }

  /// <summary>It waits for the pointer to rest on a tile, and stays out of the way of buttons and panels.</summary>
  public override void _Process(double delta) {
    if (_tile == null) return;
    var viewport = GetViewport();
    if (IsCovered || OS.HasFeature("mobile") || Input.IsMouseButtonPressed(MouseButton.Left) || viewport.GuiGetHoveredControl() != null) {
      (Visible, _since) = (false, Time.GetTicksMsec());
      return;
    }
    if (Time.GetTicksMsec() - _since < PATIENCE_MS) return;
    Visible = true;
    var screen = viewport.GetVisibleRect().Size;
    var place = viewport.GetMousePosition() + new Vector2(18f, 22f);
    Position = new Vector2(Mathf.Min(place.X, screen.X - Size.X - 8f), Mathf.Min(place.Y, screen.Y - Size.Y - 8f)).Round();
  }

  private static (string Title, string Note) Describe(ClientGameState state, Vector2I? selected, Vector2I at, AttackTargetInfo? attack, HashSet<Vector2I>? reachable) {
    var troop = state.Troops[at];
    var unit = troop.IsValid() ? $"{state.UnitNameAt(at)} {troop.Hp}/{state.MaxHpAt(at)}" : "";
    if (selected is { } spy && state.GetInfiltratePreview(spy, at) is { } infiltrate) return ("Infiltrate", $"{infiltrate.StealStars}✪, {infiltrate.RebelCount} {infiltrate.RebelKind}");
    switch (attack) {
      case { Imagined: true } when selected is { } fighter: return (unit, Imagine(state, fighter, attack.Value));
      case { Drenches: true }: return ("Flood it", "");
      case { Converts: true, ExpectedDamage: 0 }: return ("Convert", "");
      // The outcome is over their heads.
      case not null: return ("", "");
    }
    if (reachable?.Contains(at) == true) return (AtTheShore(state, selected, at) ?? "", "");
    if (troop.IsValid()) return (unit, "");
    var tile = state.Grid[at];
    return tile.Kind != TileKind.Village && (Construction.TypeAt(state, at) != null || tile.Ruin) ? (TileWords.NameOf(state, at), LevelAt(state, at)) : ("", "");
  }

  /// <summary>How far a building has got, if that is something it does.</summary>
  private static string LevelAt(ClientGameState state, Vector2I at) {
    var tile = state.Grid[at];
    if (Construction.IsIceBank(tile)) return state.KnowsUnitsOf((uint)tile.Owner) ? $"Level {Economy.IceBankLevel(Economy.FrozenTiles(state))}" : "";
    if (Construction.IsTemple(state, at)) return $"Level {Construction.TempleLevel(state, at)}";
    return Construction.LevelOf(state, at) is > 0 and var level ? $"Level {level}" : "";
  }

  /// <summary>A fight that isn't going to happen now, in words.</summary>
  private static string Imagine(ClientGameState state, Vector2I fighter, AttackTargetInfo duel) {
    var given = duel switch {
      { KillsTarget: true } => "kills it",
      { Converts: true, ExpectedDamage: 0 } => "converts it",
      _ => $"-{duel.ExpectedDamage}",
    };
    var taken = duel.KillsAttacker ? ", and dies" : duel.RetaliationDamage > 0 ? $", takes {duel.RetaliationDamage}" : "";
    return $"If the {TechCatalog.TroopDisplayName(state.Troops[fighter].Type)} attacked: {given}{taken}";
  }

  /// <summary>Between land and sea a unit becomes something else.</summary>
  private static string? AtTheShore(ClientGameState state, Vector2I? selected, Vector2I at) {
    if (selected is not { } from || !state.IsInside(from)) return null;
    var troop = state.Troops[from];
    if (!troop.IsValid() || troop.Player != state.MyPlayerId) return null;
    if (state.EmbarksAt((int)state.MyPlayerId, troop.Type, at)) return "All aboard";
    return state.Troops[troop.Type].Skills.HasSkill(Skill.Carry) && TroopMovement.IsLanding(state.Grid[at], state.GetOverlay(at)) ? "Go ashore" : null;
  }
}
