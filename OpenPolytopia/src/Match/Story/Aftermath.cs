namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What an update comes from.</summary>
/// <param name="Place">Where it happened: whoever moves to a city because of it comes from there.</param>
/// <param name="Built">What has just been built there.</param>
/// <param name="Roll">What it says on the die for a blow.</param>
/// <param name="Told">Tiles whose units already have an animation of their own.</param>
internal readonly record struct Cause(Vector2I? Place = null, BuildingType? Built = null, int Roll = 0, IReadOnlyCollection<Vector2I>? Told = null);

/// <summary>Shows what has become different on the board, whatever the reason: cities that grow, wounds, ice, ships, things that somebody has achieved.</summary>
internal sealed class Aftermath(ClientGameState state, BoardRenderer board, Foley foley, Headlines headlines) {
  private static readonly Color _gold = UiTheme.BrassLight;

  /// <summary>See <see cref="MatchStory.OnNews"/> and <see cref="MatchStory.OnGifts"/>.</summary>
  public event Action<string, Color, bool>? OnNews;
  public event Action<Vector2I>? OnGifts;

  private void Say(string news, Color accent, bool isLoud = false) => OnNews?.Invoke(news, accent, isLoud);
  private bool IsMine(CityData city) => state.MyPlayerId != 0 && city.Owner == (int)state.MyPlayerId;
  private bool IsOnTheBoard(uint index) => index < state.WorldSize * state.WorldSize;

  public void Show(Before before, GameUpdate update, Cause cause) {
    // Explorers belong to whoever is on the move: the reward and the ruin that they come from are both theirs.
    if (update.ExplorerTrail.Length > 0) board.Explorers.Send(state, [.. update.ExplorerTrail.Where(IsOnTheBoard).Select(state.Grid.IndexToGridPosition)], state.CurrentPlayerId);
    board.RefreshTiles(state, update.Tiles.Select(tile => tile.Index));
    // The first one falls where everybody is looking anyway, and takes the others along.
    List<Vector2I> bangs = [.. update.Bangs.Where(IsOnTheBoard).Select(state.Grid.IndexToGridPosition)];
    if (bangs.Count > 0) board.Fights.GoOff(bangs, cause.Roll);
    board.Frost.Spread([.. before.Tiles.Where(FreezesNow).Select(old => (old.Pos, old.Tile.Biome, old.Cover))]);
    foreach (var parcel in Before.ParcelsOn(state).Except(before.Parcels)) {
      board.Effects.Burst(parcel, _gold, 14);
      foley.DropParcel();
      Say(Headlines.PARCEL, _gold, isLoud: true);
    }
    // Whoever sees something going up hears it, too.
    if (cause is { Built: { } what, Place: { } site } && !board.Works.PutUp(site, what)) foley.Build(what);
    var origin = cause.Place ?? ShowLighthouses(before);
    foreach (var old in before.Tiles) {
      ShowGround(old, origin);
      if (cause.Told?.Contains(old.Pos) != true && bangs.IndexOf(old.Pos) < 1) ShowUnit(old, before.Tiles);
    }
    foreach (var (pos, work) in before.Works) {
      if (Construction.TypeAt(state, pos) == work.Type && Buildings.LevelAt(state, pos) != work.Level) board.Works.Resize(pos, work.Level);
    }
    foreach (var (player, route) in state.TradeRoutes) {
      if (!before.Routes.Any(old => old.Player == player && old.Route.Way == route.Way && old.Route.Joins(route.Start, route.End))) board.Trade.Sail(route, state.ColorOf(player));
    }
    if (before.Me != null && state.MyPlayer is { } me) ShowAchievements(before.Me, me);
  }

  // Land and cities --------------------------------------------------------------------------------------------------------------------

  /// <summary>Whether a tile was warm until now. Cities stay out of it: they only change hands.</summary>
  private bool FreezesNow(TileBefore old) => old.Tile.Kind != TileKind.Village && Construction.IsFrozen(state, old.Pos) &&
    (TroopMovement.IsWater(old.Tile) ? old.Cover != TileOverlay.Ice : !old.Tile.Biome.BringsFrost());

  private void ShowGround(TileBefore old, Vector2I? origin) {
    var (tile, city) = (state.Grid[old.Pos], state.GetCityAt(old.Pos));
    if (old.Tile.Ruin && !tile.Ruin) {
      foley.Discover();
      board.Effects.Burst(old.Pos, _gold, 10);
    }
    if (city is { } now && old.City is { } before) {
      if (before.Level > 0) ShowGrowth(old.Pos, before, now, origin);
      if (!before.Capital && !now.Capital && now.Owner == before.Owner && now.Connected != before.Connected) ShowConnection(old.Pos, now);
    }
    // Whoever takes one over reads its books for the first time: that doesn't make it any bigger.
    if (Construction.IsIceBank(old.Tile) && Construction.IsIceBank(tile) && old.Tile.Owner == tile.Owner && BankLevelOf(tile) is var level && level > BankLevelOf(old.Tile)) {
      foley.Rise();
      board.Effects.Burst(old.Pos, _gold, 12);
      Say(headlines.BankGrew((uint)tile.Owner, level), _gold);
    }
  }

  /// <summary>How big an ice bank is, according to its books. Those of the others are closed.</summary>
  private static int BankLevelOf(Tile bank) => Economy.IceBankLevel((int)bank.GetCustomData<SiteData>().Frozen);

  /// <summary>People move in, and when the last place has been taken the city gets larger, and has something to give.</summary>
  private void ShowGrowth(Vector2I pos, CityData before, CityData now, Vector2I? origin) {
    var hasGrown = now.Level > before.Level;
    var gives = state.IsMyTurn && now.PendingRewardLevel >= 2 && IsMine(now) && before.PendingRewardLevel != now.PendingRewardLevel;
    void Grow() {
      if (hasGrown) {
        foley.Rise();
        board.Settlers.Cheer(pos);
        board.Effects.Burst(pos, _gold, 12);
      }
      if (gives) OnGifts?.Invoke(pos);
    }

    if (hasGrown) Say(headlines.Grew((uint)now.Owner, (uint)now.Level), _gold);
    // How many live in the cities of the others is nobody's business.
    if (before.Owner == now.Owner && state.KnowsUnitsOf((uint)now.Owner)) board.Settlers.Send(pos, origin, before, now, Grow);
    else Grow();
  }

  /// <summary>Roads, ports and roots matter only when they get to the capital: both cities grow then, and shrink when the way is cut.</summary>
  private void ShowConnection(Vector2I pos, CityData city) {
    if (!IsMine(city) && !state.IsSpectator && !state.AreTeammates((uint)city.Owner, state.MyPlayerId)) return;
    var accent = city.Connected ? _gold : UiTheme.Danger;
    board.Effects.Write(pos, city.Connected ? Headlines.CONNECTED : Headlines.CUT_OFF, accent);
    if (IsMine(city)) Say(Headlines.Traded(state.CityNameAt(pos), city.Connected), accent, isLoud: !city.Connected);
  }

  /// <summary>Everybody who has found a lighthouse gets a floor of their own. Returns where the people come from who have seen its light.</summary>
  private Vector2I? ShowLighthouses(Before before) {
    Vector2I? found = null;
    var last = (int)state.WorldSize - 1;
    foreach (var corner in (Vector2I[])[new(0, 0), new(last, 0), new(0, last), new(last, last)]) {
      if (last <= 0 || !state.IsTileExplored(corner) || Monuments.LighthouseAt(state, corner) is not (not 0 and var bit)) continue;
      var finders = state.Players.Where(player => (player.Lighthouses & bit) != 0 && before.Lighthouses.TryGetValue(player.PlayerId, out var old) && (old & bit) == 0).ToList();
      if (finders.Count == 0) continue;
      board.Works.AddFloor(corner);
      if (finders.Exists(player => player.PlayerId == state.MyPlayerId)) found = corner;
    }
    return found;
  }

  // Units ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Numbers over the units that something happened to: splashes, tentacles, rest, a promotion.</summary>
  private void ShowUnit(TileBefore tile, List<TileBefore> others) {
    var (at, old, now) = (tile.Pos, tile.Troop, state.Troops[tile.Pos]);
    if (!old.IsValid()) return;
    if (FindPushed(tile, others) is { } place) {
      board.Moves.Push(at, place);
    }
    else if (!now.IsValid()) {
      board.Fights.Lose(at);
      board.Effects.Write(at, $"-{old.Hp}!", Effects.DAMAGE);
    }
    else if (now.Player != old.Player) {
      // Whoever has been converted has been told about already.
    }
    else if (now.Type != old.Type) {
      if (state.Troops[old.Type].GrowsInto != now.Type) return;
      Praise(at, $"{UnitWords.NameOf(now.Type)}!");
      if (now.Player == state.MyPlayerId) Say(headlines.Grown(old.Type, now.Type), _gold);
    }
    else if (!old.Veteran && now.Veteran) {
      var name = state.VeteranNameAt(at);
      Praise(at, $"★ {name ?? "Veteran"}!");
      Say(headlines.Promoted(now, name), _gold);
    }
    else if (now.Hp > old.Hp) {
      board.Effects.Write(at, $"+{now.Hp - old.Hp}", UiTheme.Success);
    }
    else if (now.Hp < old.Hp) {
      board.Effects.Write(at, $"-{old.Hp - now.Hp}", Effects.DAMAGE);
      board.Dials.Show(at);
    }
  }

  private void Praise(Vector2I at, string words) {
    foley.Rise();
    board.Effects.Write(at, words, _gold);
    board.Effects.Burst(at, _gold, 10);
  }

  /// <summary>
  /// Where a unit has ended up when somebody took its tile, or sent it away: the same one, with the same health, has
  /// turned up right next to it.
  /// </summary>
  private Vector2I? FindPushed(TileBefore tile, List<TileBefore> others) {
    static bool IsSame(TroopData a, TroopData b) => a.IsValid() && b.IsValid() && a.Type == b.Type && a.Player == b.Player && a.Hp == b.Hp && a.Veteran == b.Veteran;
    if (state.Troops[tile.Pos].Raw == tile.Troop.Raw) return null;
    foreach (var other in others) {
      if (MatchExtensions.Distance(other.Pos, tile.Pos) == 1 && IsSame(tile.Troop, state.Troops[other.Pos]) && !IsSame(tile.Troop, other.Troop)) return other.Pos;
    }
    return null;
  }

  // Players ----------------------------------------------------------------------------------------------------------------------------

  private void ShowAchievements(GamePlayerData before, GamePlayerData me) {
    if ((me.Lighthouses & ~before.Lighthouses) != 0) {
      foley.Discover();
      var finder = state.AreTeammates(me.PlayerId, state.CurrentPlayerId) ? state.CurrentPlayerId : me.PlayerId;
      Say(headlines.FoundLighthouse(finder, BitOperations.PopCount(me.Lighthouses)), _gold, isLoud: true);
    }
    foreach (var wonder in Monuments.All.Where(wonder => (me.MonumentsReady & ~before.MonumentsReady & Monuments.Bit(wonder)) != 0)) {
      foley.Rise();
      Say(Headlines.Earned(wonder), _gold, isLoud: true);
    }
  }
}
