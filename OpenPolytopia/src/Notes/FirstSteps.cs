namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>What a newcomer does for the first time, in the order in which it usually happens.</summary>
[Flags]
internal enum Steps {
  None = 0,
  Move = 1,
  Take = 2,
  Harvest = 4,
  Research = 8,
  Train = 16,
  EndTurn = 32,
  Read = 64,
  Wound = 128,
  All = 255,
}

/// <summary>What a note hangs next to: a tile of the board, or a part of the interface.</summary>
internal enum Spot { Tile, Card, Technologies, EndTurn, Rulebook }

/// <summary>A few words for somebody who plays for the first time.</summary>
/// <param name="Step">What they are about.</param>
/// <param name="Words">What to say.</param>
/// <param name="Spot">What they are next to.</param>
/// <param name="Tile">The tile, if it's one.</param>
internal sealed record Hint(Steps Step, string Words, Spot Spot, Vector2I Tile = default);

/// <summary>
/// Decides what to tell somebody during their first match: the first thing in the list that hasn't been done yet and that
/// can be done right now. It only looks at the match, and finds out by itself what has been done since the last time.
/// </summary>
internal sealed class FirstSteps(Steps done = Steps.None) {
  /// <summary>What there was the last time, to see what has changed.</summary>
  private sealed record Sight(ulong Game, bool Mine, HashSet<Vector2I> Units, int Cities, int People, int Techs, int Stars);

  private Sight? _last;
  /// <summary>What has been on the screen, where somebody could read it.</summary>
  private Steps _shown;

  /// <summary>What needs no more words, because it has been done or because nobody wanted to hear about it.</summary>
  public Steps Done { get; private set; } = done;
  public bool IsOver => Done == Steps.All;

  private bool Needs(Steps step) => !Done.HasFlag(step);

  public void Finish(Steps step) => Done |= step;

  /// <summary>The note about something hangs there now.</summary>
  public void Show(Steps step) => _shown |= step;

  /// <summary>What to say now, or null when there is nothing to say.</summary>
  /// <param name="state">The match.</param>
  /// <param name="selected">The tile that has been picked.</param>
  /// <param name="ground">Whether it was picked for what is below the unit.</param>
  public Hint? Look(ClientGameState state, Vector2I? selected, bool ground = false) {
    ArgumentNullException.ThrowIfNull(state);
    Learn(state);
    if (IsOver || state.Over || state.IsSpectator || !state.IsMyTurn || state.MyPlayer is not { Alive: true }) return null;
    if (selected is { } far && !state.IsInside(far)) selected = null;
    var unit = selected is { } at && !ground && IsMine(state, at) ? selected : null;
    // Where there is a unit, what grows below it is out of reach until somebody looks at the ground.
    var land = selected is { } place && (ground || !state.Troops[place].IsValid()) ? selected : null;
    return Take(state, selected) ?? Wound(state) ?? Move(state, unit) ?? Harvest(state, land) ?? Research(state) ?? Train(state, land) ?? EndTurn(state) ?? Read(selected);
  }

  // What has been done -----------------------------------------------------------------------------------------------------

  private static bool IsMine(ClientGameState state, Vector2I pos) => state.IsInside(pos) && state.Troops[pos] is var troop && troop.IsValid() && troop.Player == state.MyPlayerId;

  private static IEnumerable<Vector2I> UnitsOf(ClientGameState state) =>
    state.Troops.Troops().Where(unit => unit.Troop.Player == state.MyPlayerId).Select(unit => state.Grid.IndexToGridPosition(unit.Index));

  private static List<(uint Id, Vector2I Place, CityData City)> CitiesOf(ClientGameState state) => [..
    ((IMatch)state).CityIdsOf((int)state.MyPlayerId).Select(id => (Id: id, Place: ((IMatch)state).FindCityPosition(id), City: ((IMatch)state).FindCity(id)))
      .Where(city => city is { Place: not null, City: not null }).Select(city => (city.Id, city.Place!.Value, city.City!.Value))];

  private void Learn(ClientGameState state) {
    if (state.MyPlayer is not { } me) return;
    var cities = CitiesOf(state);
    // Everybody who has ever moved in: what a level takes is one person more than the one before.
    var people = cities.Sum(city => (city.City.Level * (city.City.Level + 1) / 2) + city.City.Population);
    var now = new Sight(state.GameId, state.IsMyTurn, [.. UnitsOf(state)], cities.Count, people, state.GetTechTreeForMe().Count(tech => tech.Researched), me.Stars);
    if (_last is { } before && before.Game == now.Game) {
      var hasPaid = now.Stars < before.Stars;
      if (before.Mine && now.Units.Count <= before.Units.Count && now.Units.Except(before.Units).Any()) Finish(Steps.Move);
      if (now.Cities > before.Cities) Finish(Steps.Take);
      if (hasPaid && now.People > before.People) Finish(Steps.Harvest);
      if (hasPaid && now.Techs > before.Techs) Finish(Steps.Research);
      if (hasPaid && now.Units.Count > before.Units.Count) Finish(Steps.Train);
      if (before.Mine && !now.Mine) {
        Finish(Steps.EndTurn);
        // There is nothing to do about this one: whoever has had it in front of them for a turn knows it.
        if (_shown.HasFlag(Steps.Wound)) Finish(Steps.Wound);
      }
    }
    _last = now;
  }

  // What comes next ----------------------------------------------------------------------------------------------------------

  private static string NameOf(ClientGameState state, Vector2I unit) => UnitWords.NameOf(state.Troops[unit].Type);

  /// <summary>Somebody has waited long enough where nobody rules.</summary>
  private Hint? Take(ClientGameState state, Vector2I? selected) {
    if (!Needs(Steps.Take)) return null;
    var ready = UnitsOf(state).Where(state.CanCaptureAt).ToList();
    if (ready.Count == 0) return null;
    if (selected is { } at && ready.Contains(at)) return new Hint(Steps.Take, "Click this card to claim the village and the land around it.", Spot.Card);
    var place = ready[0];
    return new Hint(Steps.Take, $"Nobody chased your {NameOf(state, place)} off for a whole turn. Click it.", Spot.Tile, place);
  }

  /// <summary>The first scratch: that's when one wonders what the band is.</summary>
  private Hint? Wound(ClientGameState state) {
    if (!Needs(Steps.Wound) || UnitsOf(state).Where(pos => state.Troops[pos].Hp < state.MaxHpAt(pos)).Take(1).ToList() is not [var place]) return null;
    return new Hint(Steps.Wound, $"Your {NameOf(state, place)} took a hit. The ivory band at its base shows how much health is left. Hover over it for the exact number.", Spot.Tile, place);
  }

  private Hint? Move(ClientGameState state, Vector2I? unit) {
    if (!Needs(Steps.Move)) return null;
    var villages = Cells(state).Where(pos => state.IsTileExplored(pos) && state.Grid[pos].Kind == TileKind.Village && state.GetCityAt(pos) is not { Owner: > 0 } && !state.Troops[pos].IsValid()).ToList();
    if (unit is { } from && state.GetReachableTiles(from) is { Count: > 0 } reach) {
      if (villages.Where(reach.Contains).Take(1).ToList() is [var home])
        return new Hint(Steps.Move, "That village belongs to nobody yet. Click it to move in.", Spot.Tile, home);
      if (villages.Count > 0)
        return new Hint(Steps.Move, "Light rings show where you can reach. A free village sits farther out. Click closer to it.", Spot.Tile,
          reach.MinBy(pos => (villages.Min(village => MatchExtensions.Distance(pos, village)), pos.Y, pos.X)));
      var way = reach.MaxBy(pos => (Hidden(state, pos, 1), Hidden(state, pos, 2), pos.Y, pos.X));
      return new Hint(Steps.Move, Hidden(state, way, 1) > 0 ? "Click the lit tile to lift the fog beside it. Light rings mark every tile you can reach."
        : Hidden(state, way, 2) > 0 ? "More fog hides the board this way. Light rings show where you can reach. Click the lit tile to move closer."
        : "Any light ring is in reach. Click one!", Spot.Tile, way);
    }

    var walkers = UnitsOf(state).Where(pos => state.GetReachableTiles(pos).Count > 0).ToList();
    if (walkers.Count == 0) return null;
    var first = walkers.MinBy(pos => villages.Count == 0 ? 0 : villages.Min(village => MatchExtensions.Distance(pos, village)));
    return new Hint(Steps.Move, $"Your {NameOf(state, first)} is just standing there. Click to select it.", Spot.Tile, first);
  }

  private static IEnumerable<Vector2I> Cells(ClientGameState state) =>
    Enumerable.Range(0, (int)(state.WorldSize * state.WorldSize)).Select(index => state.Grid.IndexToGridPosition((uint)index));

  /// <summary>How many tiles are still face down around a place.</summary>
  private static int Hidden(ClientGameState state, Vector2I pos, int reach) => Cells(state).Count(cell => MatchExtensions.Distance(cell, pos) <= reach && !state.IsTileExplored(cell));

  private Hint? Harvest(ClientGameState state, Vector2I? land) {
    if (!Needs(Steps.Harvest)) return null;
    IEnumerable<BuildOption> Useful(Vector2I pos) => state.GetBuildOptions(pos).Where(option => option is { Available: true, PopulationGain: > 0 });
    if (land is { } here && Useful(here).FirstOrDefault() is { Name: not null } offer)
      return new Hint(Steps.Harvest, $"Spend {offer.Cost}✪ and {(offer.PopulationGain == 1 ? "one person moves" : $"{offer.PopulationGain} people move")} into your city. Enough people make it grow.", Spot.Card);
    var best = CitiesOf(state).SelectMany(city => state.TerritoryOf(city.Id)).Where(pos => !state.Troops[pos].IsValid())
      .SelectMany(pos => Useful(pos).Select(option => (Place: pos, Option: option))).OrderBy(found => found.Option.Cost).Take(1).ToList();
    return best is not [var found] ? null : new Hint(Steps.Harvest, found.Option.Type switch {
      BuildingType.Fruit => "Fresh fruit right by your city. Click it.",
      BuildingType.Hunting => "Animals are hiding in that forest. Click it to hunt.",
      BuildingType.Fishing => "Plenty of fish in the water by your city. Click it.",
      BuildingType.Farm => "Those crops won't farm themselves. Click them.",
      BuildingType.Mine => "Shiny ore in that mountain. Click it.",
      _ => "You can build something useful here. Click it.",
    }, Spot.Tile, found.Place);
  }

  private Hint? Research(ClientGameState state) =>
    Needs(Steps.Research) && state.GetTechTreeForMe().Exists(tech => tech is { Researched: false, CanResearch: true, CanAfford: true })
      ? new Hint(Steps.Research, $"With {state.MyPlayer!.Stars}✪ to spare, you can learn a new technology. Check the resources around your city and pick one.", Spot.Technologies)
      : null;

  private Hint? Train(ClientGameState state, Vector2I? land) {
    if (!Needs(Steps.Train)) return null;
    var ready = CitiesOf(state).Select(city => city.Place).Where(place => state.GetTrainOptions(place).Exists(option => option.Available)).ToList();
    if (ready.Count == 0) return null;
    if (land is { } here && ready.Contains(here)) return new Hint(Steps.Train, "Here are the units this city can train. Each coin shows the price.", Spot.Card);
    return new Hint(Steps.Train, $"{state.CityNameAt(ready[0])} has room for one more unit. Click the city.", Spot.Tile, ready[0]);
  }

  private Hint? EndTurn(ClientGameState state) {
    if (!Needs(Steps.EndTurn) || state.UnactedUnitCount > 0) return null;
    return new Hint(Steps.EndTurn, UnitsOf(state).Where(state.CanCaptureLater).Take(1).ToList() is [var guest]
      ? $"Your {NameOf(state, guest)} must wait a turn in the village to claim it. Click to end your turn."
      : "Everyone is done for now. Click to end your turn, and it comes back with more coins.", Spot.EndTurn);
  }

  private Hint? Read(Vector2I? selected) => Needs(Steps.Read) && !Needs(Steps.EndTurn) && selected != null
    ? new Hint(Steps.Read, $"Click here to open the rulebook. Everything you can select has a page. {Shortcuts.NameOf(Shortcut.Rulebook)} and the ? button work too.", Spot.Rulebook)
    : null;
}
