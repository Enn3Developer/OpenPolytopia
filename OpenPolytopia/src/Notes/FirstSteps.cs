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
    ((IMatch)state).CityIdsOf((int)state.MyPlayerId).Select(id => (Id: id, Place: ((IMatch)state).FindCityPosition(id), City: state.GetCityById(id)))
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

  private static string NameOf(ClientGameState state, Vector2I unit) => TechCatalog.TroopDisplayName(state.Troops[unit].Type);

  /// <summary>Somebody has waited long enough where nobody rules.</summary>
  private Hint? Take(ClientGameState state, Vector2I? selected) {
    if (!Needs(Steps.Take)) return null;
    var ready = UnitsOf(state).Where(state.CanCaptureAt).ToList();
    if (ready.Count == 0) return null;
    if (selected is { } at && ready.Contains(at)) return new Hint(Steps.Take, "This card makes it yours, with all the land around it.", Spot.Card);
    var place = ready[0];
    return new Hint(Steps.Take, $"Your {NameOf(state, place)} has spent the night here, and nobody complained. Click it.", Spot.Tile, place);
  }

  /// <summary>The first scratch: that's when one wonders what the band is.</summary>
  private Hint? Wound(ClientGameState state) {
    if (!Needs(Steps.Wound) || UnitsOf(state).Where(pos => state.Troops[pos].Hp < state.MaxHpAt(pos)).Take(1).ToList() is not [var place]) return null;
    return new Hint(Steps.Wound, $"Your {NameOf(state, place)} is hurt. The ivory band at its feet is the health that is left. Rest the pointer on it for the exact number.", Spot.Tile, place);
  }

  private Hint? Move(ClientGameState state, Vector2I? unit) {
    if (!Needs(Steps.Move)) return null;
    var villages = Cells(state).Where(pos => state.IsTileExplored(pos) && state.Grid[pos].Kind == TileKind.Village && state.GetCityAt(pos) is not { Owner: > 0 } && !state.Troops[pos].IsValid()).ToList();
    if (unit is { } from && state.GetReachableTiles(from) is { Count: > 0 } reach) {
      if (villages.Where(reach.Contains).Take(1).ToList() is [var home])
        return new Hint(Steps.Move, "A village that nobody rules, and it's close enough: click it to walk in.", Spot.Tile, home);
      if (villages.Count > 0)
        return new Hint(Steps.Move, "The light rings are where it can go. There is a village that nobody rules over there: get closer.", Spot.Tile,
          reach.MinBy(pos => (villages.Min(village => MatchExtensions.Distance(pos, village)), pos.Y, pos.X)));
      var way = reach.MaxBy(pos => (Hidden(state, pos, 1), Hidden(state, pos, 2), pos.Y, pos.X));
      return new Hint(Steps.Move, Hidden(state, way, 1) > 0 ? "The light rings are where it can go. Click this one, and the tiles next to it turn over."
        : Hidden(state, way, 2) > 0 ? "The light rings are where it can go. Nobody has ever seen what is on this side: click this one to get closer."
        : "The light rings are where it can go. Click one.", Spot.Tile, way);
    }

    var walkers = UnitsOf(state).Where(pos => state.GetReachableTiles(pos).Count > 0).ToList();
    if (walkers.Count == 0) return null;
    var first = walkers.MinBy(pos => villages.Count == 0 ? 0 : villages.Min(village => MatchExtensions.Distance(pos, village)));
    return new Hint(Steps.Move, $"Your {NameOf(state, first)} has been sitting there all morning. Click it to pick it up.", Spot.Tile, first);
  }

  private static IEnumerable<Vector2I> Cells(ClientGameState state) =>
    Enumerable.Range(0, (int)(state.WorldSize * state.WorldSize)).Select(index => state.Grid.IndexToGridPosition((uint)index));

  /// <summary>How many tiles are still face down around a place.</summary>
  private static int Hidden(ClientGameState state, Vector2I pos, int reach) => Cells(state).Count(cell => MatchExtensions.Distance(cell, pos) <= reach && !state.IsTileExplored(cell));

  private Hint? Harvest(ClientGameState state, Vector2I? land) {
    if (!Needs(Steps.Harvest)) return null;
    IEnumerable<BuildOption> Useful(Vector2I pos) => state.GetBuildOptions(pos).Where(option => option is { Available: true, PopulationGain: > 0 });
    if (land is { } here && Useful(here).FirstOrDefault() is { Name: not null } offer)
      return new Hint(Steps.Harvest, $"For {offer.Cost}✪ {(offer.PopulationGain == 1 ? "somebody moves" : $"{offer.PopulationGain} people move")} into your city. When there are enough of them, it grows.", Spot.Card);
    var best = CitiesOf(state).SelectMany(city => state.TerritoryOf(city.Id)).Where(pos => !state.Troops[pos].IsValid())
      .SelectMany(pos => Useful(pos).Select(option => (Place: pos, Option: option))).OrderBy(found => found.Option.Cost).Take(1).ToList();
    return best is not [var found] ? null : new Hint(Steps.Harvest, found.Option.Type switch {
      BuildingType.Fruit => "Fruit, right outside the door. Click it.",
      BuildingType.Hunting => "Something is moving in that forest, and it looks like dinner. Click it.",
      BuildingType.Fishing => "The water in front of your city is full of fish. Click it.",
      BuildingType.Farm => "These crops are waiting for somebody with a plow. Click them.",
      BuildingType.Mine => "There is ore in that mountain. Click it.",
      _ => "Something useful would fit here. Click it.",
    }, Spot.Tile, found.Place);
  }

  private Hint? Research(ClientGameState state) =>
    Needs(Steps.Research) && state.GetTechTreeForMe().Exists(tech => tech is { Researched: false, CanResearch: true, CanAfford: true })
      ? new Hint(Steps.Research, $"You have {state.MyPlayer!.Stars}✪ left, enough to learn something new. Look at what grows around your city, and choose.", Spot.Technologies)
      : null;

  private Hint? Train(ClientGameState state, Vector2I? land) {
    if (!Needs(Steps.Train)) return null;
    var ready = CitiesOf(state).Select(city => city.Place).Where(place => state.GetTrainOptions(place).Exists(option => option.Available)).ToList();
    if (ready.Count == 0) return null;
    if (land is { } here && ready.Contains(here)) return new Hint(Steps.Train, "These are the units it can train, each with its price on the coin.", Spot.Card);
    return new Hint(Steps.Train, $"{state.CityNameAt(ready[0])} has room for one more unit. Click the city.", Spot.Tile, ready[0]);
  }

  private Hint? EndTurn(ClientGameState state) {
    if (!Needs(Steps.EndTurn) || state.HasUnactedUnits()) return null;
    return new Hint(Steps.EndTurn, UnitsOf(state).Where(state.CanCaptureLater).Take(1).ToList() is [var guest]
      ? $"Your {NameOf(state, guest)} needs a night in the village before it can take it. Pass the turn on."
      : "Nobody has anything left to do. Pass the turn on: it comes back, and with more coins.", Spot.EndTurn);
  }

  private Hint? Read(Vector2I? selected) => Needs(Steps.Read) && !Needs(Steps.EndTurn) && selected != null
    ? new Hint(Steps.Read, $"Everything you pick has its page in the rulebook. This opens it, and so do {Shortcuts.NameOf(Shortcut.Rulebook)} and the question mark.", Spot.Rulebook)
    : null;
}
