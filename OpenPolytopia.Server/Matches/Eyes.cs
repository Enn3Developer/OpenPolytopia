namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// A match in the eyes of one of the players. They only know the land that they have explored, nobody tells them who is lurking there, and
/// some of what they see says less to them than to its owner. It remembers what they have been told, so that they hear about the rest when
/// they see it.
/// </summary>
internal sealed class Eyes(Game game, int player, BoardMemory memory) {
  /// <summary>The land that they have been told about; null until they look for the first time.</summary>
  private HashSet<uint>? _known;
  /// <summary>Where they have caught somebody who is hiding, now and before the last update.</summary>
  private HashSet<uint> _caught = [], _caughtBefore = [];
  /// <summary>The land that they have seen for the first time in the last update.</summary>
  private HashSet<uint> _firstSeen = [];
  /// <summary>The smoke in the fog that they know about, and whether some of it is new.</summary>
  private uint[] _smoke = [];
  private bool _hasNewSmoke;

  private bool IsOurs(int owner) => owner == player || game.AreTeammates(player, owner);
  private bool IsHidden(uint index) => game.IsTroopHiddenFrom(player, game.Grid.IndexToGridPosition(index));
  private bool Hides(TroopData troop) => game.Troops[troop.Type].Skills.HasSkill(Skill.Hide);
  /// <summary>Whether there is somebody of the others on a tile who would like to stay unseen.</summary>
  private bool IsLurking(uint index) => game.Troops[index] is var troop && troop.IsValid() && !IsOurs((int)troop.Player) && Hides(troop);

  /// <summary>Opponents have to find out on their own what somebody has learned, as long as the match goes on.</summary>
  public bool KnowsLessonsOf(int other) => game.Over || IsOurs(other);
  public List<GamePlayerData> See(IEnumerable<GamePlayerData> players) =>
    [.. players.Select(other => KnowsLessonsOf((int)other.PlayerId) ? other : other.WithoutSecrets())];

  /// <summary>
  /// A tile in their eyes. How many units a city feeds, and which city a unit comes from, is only for those who live there and their
  /// friends: it would tell about whoever is hiding. So are the books of an ice bank, that know about ice where nobody has been.
  /// </summary>
  private TileLook See(TileLook look) {
    var (tile, troop) = (new Tile { Raw = look.Tile }, new TroopData { Raw = look.Troop });
    if (tile.Kind == TileKind.Village && tile.GetCustomData<CityData>() is { Troops: > 0 } city && !IsOurs(city.Owner)) {
      city.Troops = 0;
      tile.SetCustomData(city);
    }
    else if (Construction.IsIceBank(tile) && tile.GetCustomData<SiteData>() is { Frozen: > 0 } site && !IsOurs(tile.Owner)) {
      site.Frozen = 0;
      tile.SetCustomData(site);
    }
    if (troop.IsValid() && troop.City != 0 && !IsOurs((int)troop.Player)) troop.City = 0;
    return look with { Tile = tile.Raw, Troop = troop.Raw };
  }

  /// <summary>A tile as it is now in their eyes.</summary>
  private TileLook See(uint index) => TileLook.At(game, index) is var look && IsHidden(index) ? See(look.WithoutTroop()) : See(look);

  // The whole board --------------------------------------------------------------------------------------------------

  /// <summary>Shows them the board, as far as they know it.</summary>
  public void Look(GameStatePacket state) {
    var explored = game.GetVisibleTiles(player);
    (_known, _caught) = ([.. explored], [.. explored.Where(index => IsLurking(index) && !IsHidden(index))]);
    TileLook.MakeRoom(state);
    state.FogMask = new byte[(state.Tiles.Length + 7) / 8];
    foreach (var index in explored) {
      state.FogMask[index >> 3] |= (byte)(1 << (int)(index & 7));
      See(index).PutInto(state, index);
    }
    state.Players = See(state.Players);
    (state.SensedRuins, state.Smoke) = ([.. game.SensedRuins(player)], _smoke = [.. game.SmokeInTheFog(player)]);
    (state.HeldTiles, state.UnseenUnits) = ([.. game.TilesHeldFromFog(player)], [.. game.UnseenUnits(player)]);
  }

  // What changes -----------------------------------------------------------------------------------------------------

  /// <summary>What they get to know of an update, and what they see for the first time because of it.</summary>
  /// <param name="update">Everything that has changed.</param>
  /// <param name="explorer">
  /// Who has sent out an explorer, if somebody has: only who sees through its eyes gets to know where it went.
  /// </param>
  public GameUpdate Filter(GameUpdate update, int explorer) {
    var explored = game.GetVisibleTiles(player);
    var seen = new GameUpdate {
      Players = See(update.Players), SensedRuins = [.. game.SensedRuins(player)], Smoke = [.. game.SmokeInTheFog(player)],
      HeldTiles = [.. game.TilesHeldFromFog(player)], UnseenUnits = [.. game.UnseenUnits(player)],
      Bangs = [.. update.Bangs.Where(explored.Contains)], ExplorerTrail = explorer != 0 && IsOurs(explorer) ? update.ExplorerTrail : []
    };
    (_hasNewSmoke, _smoke) = (!seen.Smoke.SequenceEqual(_smoke), seen.Smoke);

    HashSet<uint> told = [];
    foreach (var tile in update.Tiles) {
      if (!explored.Contains(tile.Index) || IsNoneOfTheirBusiness(tile)) continue;
      var look = TileLook.Of(tile);
      var mine = See(IsHidden(tile.Index) ? look.WithoutTroop() : look);
      told.Add(tile.Index);
      // Most of the time everybody sees the same.
      seen.Tiles.Add(mine == look ? tile : mine.ToUpdate(tile.Index));
    }
    void Show(uint index) {
      if (told.Add(index)) seen.Tiles.Add(See(index).ToUpdate(index));
    }

    _firstSeen = [];
    _known ??= [.. explored];
    if (_known.Count < explored.Count) _firstSeen = [.. explored.Where(_known.Add)];
    foreach (var index in _firstSeen) Show(index);

    // Somebody has come close enough to see who is hiding there, or has lost sight of them again.
    _caughtBefore = _caught;
    _caught = [.. game.Troops.Troops().Select(unit => unit.Index)
      .Where(index => explored.Contains(index) && IsLurking(index) && !IsHidden(index))];
    foreach (var index in _caught.Where(index => !_caughtBefore.Contains(index))) Show(index);
    foreach (var index in _caughtBefore.Where(index => !_caught.Contains(index) && explored.Contains(index) && IsHidden(index)))
      Show(index);
    return seen;
  }

  /// <summary>
  /// Whether something has changed on a tile that they can't tell. Then they don't hear about it either: that a bank has written something
  /// down, or that a city feeds somebody else, would already say too much.
  /// </summary>
  private bool IsNoneOfTheirBusiness(TileUpdate tile) {
    var isHidden = IsHidden(tile.Index);
    if (isHidden && !memory.HasLandChanged(tile.Index)) return true;
    if (memory.Before(tile.Index) is not { } before) return false;
    var (then, now) = (See(before), See(TileLook.Of(tile)));
    return isHidden ? before.Troop == 0 && then.HasSameLandAs(now) : then == now;
  }

  /// <summary>
  /// What is left in front of them of something that they weren't told about: land around a village in the fog that has a new owner, a unit
  /// that was hit by a stone from there, smoke that goes up far away. Null when there is nothing, or only somebody who wants to stay
  /// unseen.
  /// </summary>
  /// <param name="seen">What <see cref="Filter"/> has let through.</param>
  public GameUpdate? TracesOf(GameUpdate seen) {
    var tiles = seen.Tiles.FindAll(IsTrace);
    return tiles.Count == 0 && !_hasNewSmoke ? null : new GameUpdate {
      Players = seen.Players, SensedRuins = seen.SensedRuins, Smoke = seen.Smoke, HeldTiles = seen.HeldTiles,
      UnseenUnits = seen.UnseenUnits, Tiles = tiles
    };
  }

  private bool IsTrace(TileUpdate tile) {
    // Where nothing has changed, it's their eyes that have.
    if (tile.Troop != 0 || _firstSeen.Contains(tile.Index) || memory.Before(tile.Index) is not { } before) return true;
    if (!See(before).HasSameLandAs(TileLook.Of(tile))) return true;
    var gone = new TroopData { Raw = before.Troop };
    return gone.IsValid() && (IsOurs((int)gone.Player) || !Hides(gone) || _caughtBefore.Contains(tile.Index));
  }
}
