namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Tells what happens in a match, whether it is being played or watched again: brings the state up to date, plays it out
/// on the board and puts it into words.
/// </summary>
public sealed class MatchStory(ClientGameState state, BoardRenderer board) {
  private static readonly Color _gold = UiTheme.BrassLight;

  private readonly record struct TileSnapshot(Vector2I Pos, Tile OldTile, TileOverlay OldCover, CityData? OldCity, TroopData OldTroop);

  /// <summary>What was known before an update.</summary>
  private sealed record Before(
    GamePlayerData? Me, List<TileSnapshot> Tiles, uint[] Changed, IReadOnlyList<(uint Player, TradeRoute Route)> Routes, Dictionary<Vector2I, (BuildingType Type, int Level)> Works,
    Dictionary<uint, uint> Lighthouses, HashSet<Vector2I> Parcels);

  /// <summary>Where the people come from who move to a city because of what is being told, and what has just been built there.</summary>
  private Vector2I? _origin;
  /// <summary>What it says on the die for the blow that is being told.</summary>
  private int _roll;
  private BuildingType? _built;

  /// <summary>
  /// Something worth a line, in its color. It is loud when somebody has to know right away and can't tell from the board: what they have just
  /// done themselves isn't, and neither is what others do to each other. The notebook has all of it.
  /// </summary>
  public event Action<string, Color, bool>? OnNews;
  /// <summary>A blow that makes the table tremble: how much, and for how long.</summary>
  public event Action<float, float>? OnShake;
  /// <summary>One of the player's cities has grown, and has something to give.</summary>
  public event Action<Vector2I>? OnGifts;

  /// <summary>How long whoever has set out with the last news needs to get there, in seconds at the usual pace; 0 if nobody has.</summary>
  public float Walk { get; private set; }

  /// <summary>Whether it goes by too fast to be listened to.</summary>
  public bool Silent { get; set; }
  private SoundManager? Sounds => Silent ? null : SoundManager.Instance;
  /// <summary>What the bellflowers over a ruin are tuned to.</summary>
  private static readonly float[] _notes = [0.75f, 0.84375f, 1f, 1.125f, 1.265625f, 1.5f, 1.6875f];

  /// <summary>Lets everybody hear what happens on the board: what moves there knows best when it gets where it goes.</summary>
  public void Listen() {
    board.OnSplash += () => Sounds?.PlaySplash();
    board.OnPlunge += () => Sounds?.PlaySplash();
    board.OnCrack += () => {
      Sounds?.PlayGlass(0.8f, 0.8f);
      OnShake?.Invoke(0.05f, 0.14f);
    };
    board.OnFrost += () => Sounds?.PlayGlass(0.32f, 1.35f);
    board.OnHammer += () => Sounds?.PlayBuild();
    board.OnKnock += strength => Sounds?.PlayKnock(strength);
    board.OnBang += () => {
      Sounds?.PlayKnock(1f, 0.55f);
      Sounds?.PlayTinkle(0.4f, 1.6f);
      OnShake?.Invoke(0.07f, 0.16f);
    };
    board.OnSprout += () => Sounds?.PlayRustle(1f);
    // The more of them there are, the happier it sounds.
    board.OnMovedIn += turn => Sounds?.PlayKnock(0.5f, 1.2f + (0.10f * Math.Min(turn, 8)));
    // Too far away to hear more than that.
    board.OnSmoke += () => Sounds?.PlayFarBattle();
    board.OnBell += bell => Sounds?.PlayTinkle(0.34f, _notes[bell % _notes.Length]);
  }

  public string PlayerName(uint playerId) =>
    state.GetPlayer(playerId) is { } p && !string.IsNullOrWhiteSpace(p.Name) ? p.Name : $"Player {playerId}";

  private string Who(uint playerId) => playerId == state.MyPlayerId && playerId != 0 ? "You" : PlayerName(playerId);

  // What happened --------------------------------------------------------------------------------------------------

  /// <summary>Tells any news of a match. Returns false for what doesn't change the board.</summary>
  public bool Tell(IPacket news) {
    Walk = 0f;
    switch (news) {
      case TroopMovedPacket packet: Tell(packet); break;
      case CombatPacket packet: Tell(packet); break;
      case TroopTrainedPacket packet: Tell(packet); break;
      case TechResearchedPacket packet: Tell(packet); break;
      case BuildingBuiltPacket packet: Tell(packet); break;
      case CityCapturedPacket packet: Tell(packet); break;
      case CityRewardChosenPacket packet: Tell(packet); break;
      case TileActionAppliedPacket packet: Tell(packet); break;
      case DiplomacyActionSuccessPacket packet: Tell(packet); break;
      case TurnStartedPacket packet: Tell(packet); break;
      case PlayerEliminatedPacket packet: Tell(packet); break;
      case LandChangedPacket packet: Tell(packet); break;
      default: return false;
    }
    return true;
  }

  public void Tell(TroopMovedPacket packet) {
    var mover = state.IsInside(packet.From) ? state.Troops[packet.From] : default;
    // The way is worked out now: once the unit has arrived nobody can tell how it did.
    var way = mover.IsValid() ? state.FindPath(packet.From, packet.To) : [];
    List<Vector2I> body = mover.IsValid() ? state.BodyFrom(packet.From) : [packet.From];
    var wasDry = state.GetOverlay(packet.To) != TileOverlay.Flooded;
    Apply(packet.Update, [packet.To, .. body]);
    // Whoever brings the water along has to get there first.
    if (mover.IsValid() && wasDry && state.GetOverlay(packet.To) == TileOverlay.Flooded) board.HoldWater(packet.To);
    Walk = board.AnimateTroopMove(way.Count > 0 ? [packet.From, .. way] : [packet.From, packet.To], body);
    ShowWelcome(mover, packet.To);
  }

  /// <summary>What a unit has gone through on arrival, tentacles for example.</summary>
  private void ShowWelcome(TroopData mover, Vector2I to) {
    if (!mover.IsValid() || !state.IsInside(to) || !state.IsTileExplored(to)) return;
    var now = state.Troops[to];
    if (!now.IsValid()) board.SpawnFloatingText(to, $"-{mover.Hp}!", BoardRenderer.DamageColor);
    else if (now.Player == mover.Player && now.Hp < mover.Hp) board.SpawnFloatingText(to, $"-{mover.Hp - now.Hp}", BoardRenderer.DamageColor);
  }

  public void Tell(CombatPacket packet) {
    var attacker = state.IsInside(packet.From) ? state.Troops[packet.From] : default;
    var defender = state.IsInside(packet.Target) ? state.Troops[packet.Target] : default;
    var (attackerHp, defenderHp) = (attacker.IsValid() ? attacker.Hp : 0u, defender.IsValid() ? defender.Hp : 0u);
    // Once they are gone nobody remembers what they were called.
    var (attackerName, defenderName) = (state.VeteranNameAt(packet.From), state.VeteranNameAt(packet.Target));
    var wasDry = state.GetOverlay(packet.Target) != TileOverlay.Flooded;
    _roll = packet.Roll;
    Apply(packet.Update, packet.From, packet.Target, packet.AttackerPosition);
    if (wasDry && state.GetOverlay(packet.Target) == TileOverlay.Flooded) board.HoldWater(packet.Target);
    // Whoever only aims at the ground isn't told that somebody hides there: who can see them knows better how they are.
    var still = state.Troops[packet.Target];
    var defenderLeft = packet.DefenderKilled || !still.IsValid() ? packet.DefenderHp : still.Hp;
    board.AnimateCombat(packet.From, packet.Target, defenderHp > defenderLeft ? defenderHp - defenderLeft : 0u,
      attackerHp > packet.AttackerHp ? attackerHp - packet.AttackerHp : 0u, packet.DefenderKilled, packet.Roll);
    _roll = 0;
    if (packet.DefenderKilled || packet.AttackerKilled) OnShake?.Invoke(0.09f, 0.18f);

    if (!packet.DefenderKilled && defender.IsValid() && state.Troops[packet.Target] is var now && now.IsValid() && now.Player != defender.Player) {
      var unit = TechCatalog.TroopDisplayName(now.Type);
      board.SpawnFloatingText(packet.Target, "Converted!", UiTheme.Magic);
      OnNews?.Invoke($"{PlayerName(now.Player)} converted {PlayerName(defender.Player)}'s {unit}!", UiTheme.Magic, IsOurs(defender.Player));
    }
    if (packet.DefenderKilled && defender.IsValid()) Defeat(packet.PlayerId, defender, defenderName);
    if (packet.AttackerKilled && attacker.IsValid() && defender.IsValid()) Defeat(defender.Player, attacker, attackerName);
  }

  /// <summary>Everybody hears about the end of somebody with a name.</summary>
  private void Defeat(uint winner, TroopData loser, string? name) {
    var unit = $"{PlayerName(loser.Player)}'s {TechCatalog.TroopDisplayName(loser.Type)}";
    OnNews?.Invoke($"{PlayerName(winner)} defeated {(name == null ? unit : $"{name}, {unit}")}", state.ColorOf(winner), name != null && loser.Player == state.MyPlayerId);
  }

  public void Tell(TroopTrainedPacket packet) => Apply(packet.Update);

  /// <summary>Nobody knows why, but there it is.</summary>
  public void Tell(LandChangedPacket packet) {
    // Whoever has broken it may be out of sight, but ice doesn't just disappear.
    var ice = SheetsBrokenBy(packet.Update);
    Apply(packet.Update);
    board.BreakIce(ice);
  }

  public void Tell(TechResearchedPacket packet) {
    Apply(packet.Update);
    OnNews?.Invoke($"{Who(packet.PlayerId)} researched {TechCatalog.TechDisplayName(packet.TechId)}", state.ColorOf(packet.PlayerId), false);
  }

  public void Tell(BuildingBuiltPacket packet) {
    var building = (BuildingType)packet.Building;
    ApplyAt(packet.Position, packet.Update, building);
    if (state.Buildings[building] is { Wonder: not Wonder.None }) OnNews?.Invoke($"{Who(packet.PlayerId)} built the {TechCatalog.BuildingDisplayName(building)}!", _gold, false);
  }

  public void Tell(CityCapturedPacket packet) {
    var wasVillage = state.GetCityAt(packet.Position) is { Owner: 0 };
    TakeAway(packet.EliminatedPlayer, packet.Update, packet.Position);
    var color = state.ColorOf(packet.PlayerId);
    board.SpawnFloatingText(packet.Position, wasVillage ? "Founded!" : "Captured!", color);
    board.SpawnBurst(packet.Position, color, 12);
    OnShake?.Invoke(0.11f, 0.22f);
    var name = state.IsInside(packet.Position) && state.IsTileExplored(packet.Position) ? state.CityNameAt(packet.Position) : "a city";
    var news = $"{Who(packet.PlayerId)} {(wasVillage ? "founded" : "captured")} {name}!";
    if (packet.EliminatedPlayer != 0) news += $" {PlayerName(packet.EliminatedPlayer)} eliminated!";
    OnNews?.Invoke(news, color, packet.EliminatedPlayer != 0 || IsOurs(packet.PreviousOwner));
  }

  public void Tell(CityRewardChosenPacket packet) {
    Apply(packet.Update);
    var (label, detail) = (packet.Level, packet.Choice) switch {
      (2, 0) => ("Workshop", "+1 coin every turn"),
      (2, 1) => ("Explorer", "new land"),
      (3, 0) => ("City Wall", "4× defense"),
      (3, 1) => ("+5✪", "+5 coins"),
      (4, 0) => ("Border Growth", "5×5"),
      (4, 1) => ("+3 Pop", "+3 population"),
      (>= 5, 0) => ("Super Unit!", TechCatalog.TroopDisplayName(state.Troops[packet.Position].Type)),
      (>= 5, 1) => ("Park", "+1 coin every turn, +250 points"),
      _ => ("Reward", "a gift"),
    };
    Sounds?.PlayLevelUp();
    // Walls, parks and giants can be seen. Coins can't.
    if (packet is { Level: 3, Choice: 1 }) board.SpawnFloatingText(packet.Position, label, _gold);
    board.SpawnBurst(packet.Position, _gold, 10);
    OnNews?.Invoke($"{Who(packet.PlayerId)} chose Lv.{packet.Level} {label} ({detail})", _gold, false);
  }

  public void Tell(TileActionAppliedPacket packet) {
    var action = (TileActionKind)packet.Action;
    var knownBefore = state.MyPlayer?.ResearchedTechs ?? [];
    var isParcel = Construction.IsParcel(state, packet.Position);
    var ice = SheetsBrokenBy(packet.Update);
    ApplyAt(packet.Position, packet.Update);

    // Only what can't be seen is written over the board: coins, mostly. And explosions deserve it.
    var (text, accent) = action switch {
      TileActionKind.ClearForest => ("+1✪", _gold),
      TileActionKind.Explode => ("BOOM!", UiTheme.Toxic),
      TileActionKind.HarvestStarfish => ($"+{TileActions.STARFISH_STARS}✪", _gold),
      _ => ("", UiTheme.Cream),
    };
    PlayAction(action);
    switch (action) {
      case TileActionKind.HarvestStarfish: board.SpawnSplash(packet.Position); break;
      case TileActionKind.BreakIce: board.BreakIce(ice, state.Troops[packet.Position].IsValid() ? packet.Position : null); break;
      case TileActionKind.GrowForest or TileActionKind.BurnForest or TileActionKind.Fertilize: board.Sprout(packet.Position); break;
      case TileActionKind.ClearForest or TileActionKind.DestroyBuilding or TileActionKind.Disband: board.TearDown(packet.Position); break;
      case TileActionKind.EnchantAnimal: board.SpawnBurst(packet.Position, UiTheme.Magic, 10); break;
      case TileActionKind.Swarm: board.SpawnBurst(packet.Position, _gold, 8); break;
    }
    if (text.Length > 0) board.SpawnFloatingText(packet.Position, text, accent);
    if (action == TileActionKind.Explode) {
      OnShake?.Invoke(0.08f, 0.16f);
      board.SpawnBurst(packet.Position, UiTheme.Toxic, 12);
    }
    if (action == TileActionKind.ExamineRuin) TellAboutRuin(packet, knownBefore, isParcel ? "parcel" : "ruin");
  }

  /// <summary>Water splashes, ice breaks, plants rustle, and everything else is done with a hammer.</summary>
  /// <summary>The ice that isn't there any more after an update. In the replays of old matches it's a single tile, and nobody stands on it.</summary>
  private List<BoardRenderer.Sheet> SheetsBrokenBy(GameUpdate update) => [.. update.Tiles.Where(tile => tile.Index < state.Grid.Size * state.Grid.Size && (TileOverlay)tile.Overlay != TileOverlay.Ice)
    .Select(tile => state.Grid.IndexToGridPosition(tile.Index)).Where(at => state.GetOverlay(at) == TileOverlay.Ice).Select(at => board.SheetAt(state, at))];

  private void PlayAction(TileActionKind action) {
    switch (action) {
      case TileActionKind.Disembark or TileActionKind.HarvestStarfish: Sounds?.PlaySplash(); break;
      // The water makes its own noise, when it gets there.
      case TileActionKind.Flood or TileActionKind.Drain: Sounds?.PlayMove(); break;
      // It cracks when somebody comes down on it, and not before.
      case TileActionKind.BreakIce: break;
      case TileActionKind.FreezeArea: Sounds?.PlayGlass(0.8f, 0.8f); break;
      case TileActionKind.GrowForest or TileActionKind.Fertilize or TileActionKind.Decompose: Sounds?.PlayRustle(1f); break;
      default: Sounds?.PlayBuild(); break;
    }
  }

  private void TellAboutRuin(TileActionAppliedPacket packet, List<string> knownBefore, string what) {
    var reward = (RuinReward)packet.Detail;
    var found = TechCatalog.RuinRewardText(reward);
    if (packet.PlayerId != state.MyPlayerId || packet.PlayerId == 0) {
      OnNews?.Invoke(state.IsSpectator ? $"{PlayerName(packet.PlayerId)} opened a {what}: {found}" : $"{PlayerName(packet.PlayerId)} opened a {what}", _gold, false);
      return;
    }
    if (reward == RuinReward.Tech && state.MyPlayer?.ResearchedTechs.Except(knownBefore).FirstOrDefault() is { } tech)
      found = $"the secrets of {TechCatalog.TechDisplayName(tech)}";
    board.SpawnFloatingText(packet.Position, reward == RuinReward.Stars ? $"+{TileActions.RUIN_STARS}✪" : "✦", _gold);
    OnNews?.Invoke($"In the {what}: {found}!", _gold, true);
  }

  public void Tell(DiplomacyActionSuccessPacket packet) {
    Apply(packet.Update);
    var action = (DiplomacyAction)packet.Action;
    switch (action) {
      case DiplomacyAction.EstablishEmbassy or DiplomacyAction.AcceptPeace: Sounds?.PlayTech(); break;
      case DiplomacyAction.BreakPeace: Sounds?.PlayError(); break;
      default: Sounds?.PlayClick(); break;
    }
    var (actor, target) = (PlayerName(packet.PlayerId), PlayerName(packet.TargetPlayerId));
    var (news, accent) = action switch {
      DiplomacyAction.EstablishEmbassy => ($"{actor} established an Embassy with {target}", _gold),
      DiplomacyAction.OfferPeace => ($"{actor} offered Peace to {target}", UiTheme.Sea),
      DiplomacyAction.AcceptPeace => ($"{actor} and {target} signed a Peace Treaty!", UiTheme.Success),
      DiplomacyAction.DeclinePeace => ($"{actor} declined Peace from {target}", UiTheme.Brass),
      DiplomacyAction.BreakPeace => ($"{actor} broke Peace with {target}!", UiTheme.Danger),
      _ => ($"{actor} updated diplomacy with {target}", state.ColorOf(packet.PlayerId)),
    };
    // What two others agree on can be read in the list of the players.
    OnNews?.Invoke(news, accent, packet.PlayerId != state.MyPlayerId && (packet.TargetPlayerId == state.MyPlayerId || state.IsSpectator));
  }

  public void Tell(TurnStartedPacket packet) {
    var before = Remember(packet.Update);
    state.ApplyTurnStarted(packet);
    ShowChanges(before, packet.Update);
  }

  public void Tell(PlayerEliminatedPacket packet) {
    TakeAway(packet.PlayerId, packet.Update, BoardRenderer.HomeOf(state, packet.PlayerId));
    OnNews?.Invoke($"{PlayerName(packet.PlayerId)} has been eliminated!", UiTheme.Danger, true);
  }

  /// <summary>Applies an update that takes somebody out of the match: their pieces don't get hurt, they fall over one by one.</summary>
  /// <param name="player">Who goes, 0 if nobody does.</param>
  /// <param name="update">What changed.</param>
  /// <param name="from">Where it happened; if nobody knows, wherever one of their pieces was.</param>
  private void TakeAway(uint player, GameUpdate update, Vector2I? from) {
    List<Vector2I> theirs = player == 0 ? [] : [.. state.Troops.Troops().Where(unit => unit.Troop.Player == player).Select(unit => state.Grid.IndexToGridPosition(unit.Index))];
    Apply(update, [.. theirs]);
    if (theirs.Count > 0) board.SayGoodbye(player, from ?? theirs[0]);
  }

  // What changed because of it --------------------------------------------------------------------------------------

  /// <summary>Applies an update and shows what changed: growing cities, wounds, losses, achievements.</summary>
  /// <param name="update">What changed.</param>
  /// <param name="told">Tiles whose units already have an animation of their own.</param>
  private void Apply(GameUpdate update, params ReadOnlySpan<Vector2I> told) {
    var before = Remember(update);
    state.ApplyUpdate(update);
    ShowChanges(before, update, told);
  }

  /// <summary>Applies the update of something that happened in one place: whoever moves to a city because of it comes from there.</summary>
  private void ApplyAt(Vector2I origin, GameUpdate update, BuildingType? built = null) {
    (_origin, _built) = (origin, built);
    Apply(update);
  }

  private Before Remember(GameUpdate update) {
    var cells = state.Grid.Size * state.Grid.Size;
    var snapshots = new List<TileSnapshot>(update.Tiles.Count);
    var seen = new HashSet<uint>(update.Tiles.Count);
    var changed = new uint[update.Tiles.Count];
    for (var i = 0; i < update.Tiles.Count; i++) {
      var index = update.Tiles[i].Index;
      changed[i] = index;
      if (index >= cells || !seen.Add(index)) continue;
      var pos = state.Grid.IndexToGridPosition(index);
      // What has just come out of the fog is new to the player, but it did not happen now.
      if (state.IsTileExplored(index)) snapshots.Add(new TileSnapshot(pos, state.Grid[index], state.GetOverlay(pos), state.GetCityAt(pos), state.Troops[pos]));
    }
    return new Before(state.MyPlayer, snapshots, changed, state.TradeRoutes, Works(), state.Players.ToDictionary(player => player.PlayerId, player => player.Lighthouses), Parcels());
  }

  private HashSet<Vector2I> Parcels() => !state.House.Has(HouseRules.SpecialDelivery) ? []
    : [.. Enumerable.Range(0, (int)(state.WorldSize * state.WorldSize)).Select(index => state.Grid.IndexToGridPosition((uint)index)).Where(at => Construction.IsParcel(state, at))];

  /// <summary>All the workshops that anybody can see, and how large they are: that depends on what is around them.</summary>
  private Dictionary<Vector2I, (BuildingType Type, int Level)> Works() {
    var works = new Dictionary<Vector2I, (BuildingType Type, int Level)>();
    for (var i = 0u; i < state.Grid.Size * state.Grid.Size; i++) {
      if (state.Grid[i] is not { Building: not 0, Kind: not TileKind.Village } || !state.IsTileExplored(i)) continue;
      var pos = state.Grid.IndexToGridPosition(i);
      if (Construction.TypeAt(state, pos) is { } type && BoardRenderer.LevelAt(state, pos) is > 0 and var level) works[pos] = (type, level);
    }
    return works;
  }

  private void ShowChanges(Before before, GameUpdate update, params ReadOnlySpan<Vector2I> told) {
    if (update.ExplorerTrail.Length > 0) SendExplorer(update.ExplorerTrail);
    board.RefreshTiles(state, before.Changed);
    // The first one falls where everybody is looking anyway, and takes the others along.
    List<Vector2I> bangs = [.. update.Bangs.Where(index => index < state.WorldSize * state.WorldSize).Select(state.Grid.IndexToGridPosition)];
    if (bangs.Count > 0) board.GoOff(bangs, _roll);
    board.SpreadFrost([.. before.Tiles.Where(FreezesNow).Select(snap => (snap.Pos, snap.OldTile.Biome, snap.OldCover))]);
    foreach (var parcel in Parcels().Except(before.Parcels)) {
      board.SpawnBurst(parcel, _gold, 14);
      Sounds?.PlayKnock(1f, 0.7f);
      OnNews?.Invoke("A parcel has landed on the board", _gold, true);
    }
    if (_built is { } what && _origin is { } site) PutUp(what, site);
    _origin ??= ShowLighthouses(before);
    foreach (var snap in before.Tiles) {
      ShowGroundChange(snap);
      if (!told.Contains(snap.Pos) && bangs.IndexOf(snap.Pos) < 1) ShowTroopChange(snap, before.Tiles);
    }
    foreach (var (pos, work) in before.Works) {
      if (Construction.TypeAt(state, pos) == work.Type && BoardRenderer.LevelAt(state, pos) != work.Level) board.Resize(pos, work.Level);
    }
    foreach (var (player, route) in state.TradeRoutes) {
      if (!before.Routes.Any(old => old.Player == player && old.Route.Way == route.Way && old.Route.Joins(route.Start, route.End)))
        board.AnimateTrade(route, state.ColorOf(player));
    }
    if (before.Me != null && state.MyPlayer is { } me) ShowAchievements(before.Me, me);
    (_origin, _built) = (null, null);
  }

  /// <summary>Whoever sees something going up hears it, too. What is picked, hunted or built out of sight only makes a noise.</summary>
  private void PutUp(BuildingType what, Vector2I site) {
    if (board.PutUp(site, what)) return;
    switch (what) {
      case BuildingType.Fruit or BuildingType.Hunting: Sounds?.PlayRustle(1f); break;
      case BuildingType.Fishing or BuildingType.Algae: Sounds?.PlaySplash(); break;
      default: Sounds?.PlayBuild(); break;
    }
  }

  /// <summary>Whether a tile was warm until now. Cities stay out of it: they only change hands.</summary>
  private bool FreezesNow(TileSnapshot snap) => snap.OldTile.Kind != TileKind.Village && Construction.IsFrozen(state, snap.Pos) &&
    (TroopMovement.IsWater(snap.OldTile) ? snap.OldCover != TileOverlay.Ice : snap.OldTile.Biome != TribeType.Polaris);

  /// <summary>Explorers belong to whoever is on the move: the reward and the ruin that they come from are both theirs.</summary>
  private void SendExplorer(uint[] trail) {
    var cells = state.WorldSize * state.WorldSize;
    board.SendExplorer(state, [.. trail.Where(index => index < cells).Select(state.Grid.IndexToGridPosition)], state.CurrentPlayerId);
  }

  private void ShowGroundChange(in TileSnapshot snap) {
    var (tile, city) = (state.Grid[snap.Pos], state.GetCityAt(snap.Pos));
    if (snap.OldTile.Ruin && !tile.Ruin) {
      Sounds?.PlayRuin();
      board.SpawnBurst(snap.Pos, _gold, 10);
    }

    if (snap.OldCity is { Level: > 0 } oldCity && city is { } grown) ShowGrowth(snap.Pos, oldCity, grown);

    // Whoever takes one over reads its books for the first time: that doesn't make it any bigger.
    if (Construction.IsIceBank(snap.OldTile) && Construction.IsIceBank(tile) && snap.OldTile.Owner == tile.Owner &&
        BankLevelOf(tile) is var level && level > BankLevelOf(snap.OldTile)) {
      Sounds?.PlayLevelUp();
      board.SpawnBurst(snap.Pos, _gold, 12);
      var whose = tile.Owner == (int)state.MyPlayerId ? "Your" : $"{PlayerName((uint)tile.Owner)}'s";
      OnNews?.Invoke($"{whose} ice bank reached level {level}: +{Economy.IceBankStars(state)} coins every turn", _gold, false);
    }

    if (snap.OldCity is { Capital: false } linked && city is { Capital: false } now && now.Owner == linked.Owner && now.Connected != linked.Connected)
      ShowConnection(snap.Pos, now);
  }

  /// <summary>People move in, and when the last place has been taken the city gets larger, and has something to give.</summary>
  private void ShowGrowth(Vector2I pos, CityData before, CityData now) {
    var gives = state.IsMyTurn && now.PendingRewardLevel >= 2 && IsMine(now) && before.PendingRewardLevel != now.PendingRewardLevel;
    void Grow() {
      if (now.Level > before.Level) {
        Sounds?.PlayLevelUp();
        board.CheerCity(pos);
        board.SpawnBurst(pos, _gold, 12);
      }
      if (gives) OnGifts?.Invoke(pos);
    }

    if (now.Level > before.Level) {
      var who = IsMine(now) ? "Your city" : $"{PlayerName((uint)now.Owner)}'s city";
      OnNews?.Invoke($"{who} reached Level {now.Level}!", _gold, false);
    }
    // How many live in the cities of the others is nobody's business.
    if (before.Owner == now.Owner && state.KnowsUnitsOf((uint)now.Owner)) board.SendPeople(pos, _origin, before, now, Grow);
    else Grow();
  }

  /// <summary>Everybody who has found a lighthouse gets a floor of their own. Returns where the people come from who have seen its light.</summary>
  private Vector2I? ShowLighthouses(Before before) {
    Vector2I? found = null;
    var last = (int)state.WorldSize - 1;
    foreach (var corner in (Vector2I[])[new(0, 0), new(last, 0), new(0, last), new(last, last)]) {
      if (last <= 0 || !state.IsTileExplored(corner) || Monuments.LighthouseAt(state, corner) is not (not 0 and var bit)) continue;
      var finders = state.Players.Where(player => (player.Lighthouses & bit) != 0 && before.Lighthouses.TryGetValue(player.PlayerId, out var old) && (old & bit) == 0).ToList();
      if (finders.Count == 0) continue;
      board.AddFloor(corner);
      if (finders.Exists(player => player.PlayerId == state.MyPlayerId)) found = corner;
    }
    return found;
  }

  /// <summary>Whether something happened to the player, or to a team mate.</summary>
  private bool IsOurs(uint player) => player != 0 && (player == state.MyPlayerId || state.AreTeammates(player, state.MyPlayerId));

  private bool IsMine(CityData city) => state.MyPlayerId != 0 && city.Owner == (int)state.MyPlayerId;

  /// <summary>How big an ice bank is, according to its books. Those of the others are closed.</summary>
  private static int BankLevelOf(Tile bank) => Economy.IceBankLevel((int)bank.GetCustomData<SiteData>().Frozen);

  /// <summary>Roads, ports and roots matter only when they get to the capital: both cities grow then, and shrink when the way is cut.</summary>
  private void ShowConnection(Vector2I pos, CityData city) {
    if (!IsMine(city) && !state.IsSpectator && !state.AreTeammates((uint)city.Owner, state.MyPlayerId)) return;
    var accent = city.Connected ? _gold : UiTheme.Danger;
    board.SpawnFloatingText(pos, city.Connected ? "Connected!" : "Cut off!", accent);
    if (!IsMine(city)) return;
    var name = state.CityNameAt(pos);
    OnNews?.Invoke(city.Connected ? $"{name} trades with your capital: +1 population in both" : $"{name} has lost its way to your capital", accent, !city.Connected);
  }

  /// <summary>Numbers over the units that something happened to: splashes, tentacles, rest, a promotion.</summary>
  private void ShowTroopChange(in TileSnapshot snap, List<TileSnapshot> snapshots) {
    var (old, now) = (snap.OldTroop, state.Troops[snap.Pos]);
    if (!old.IsValid()) return;
    if (FindPushed(snap, snapshots) is { } place) {
      board.AnimatePush(snap.Pos, place);
      return;
    }
    if (!now.IsValid()) {
      board.AnimateLoss(snap.Pos);
      board.SpawnFloatingText(snap.Pos, $"-{old.Hp}!", BoardRenderer.DamageColor);
      return;
    }
    if (now.Player != old.Player) return;

    if (!old.Veteran && now.Veteran && now.Type == old.Type) {
      Sounds?.PlayLevelUp();
      var name = state.VeteranNameAt(snap.Pos);
      board.SpawnFloatingText(snap.Pos, $"★ {name ?? "Veteran"}!", _gold);
      board.SpawnBurst(snap.Pos, _gold, 10);
      OnNews?.Invoke($"{PlayerName(now.Player)}'s {TechCatalog.TroopDisplayName(now.Type)} {(name == null ? "became a veteran!" : $"has earned a name: {name}")}", _gold, false);
    }
    else if (now.Type != old.Type) {
      if (state.Troops[old.Type].GrowsInto != now.Type) return;
      var name = TechCatalog.TroopDisplayName(now.Type);
      Sounds?.PlayLevelUp();
      board.SpawnFloatingText(snap.Pos, $"{name}!", _gold);
      board.SpawnBurst(snap.Pos, _gold, 10);
      if (now.Player == state.MyPlayerId) OnNews?.Invoke($"Your {TechCatalog.TroopDisplayName(old.Type)} grew into a {name}!", _gold, false);
    }
    else if (now.Hp > old.Hp) {
      board.SpawnFloatingText(snap.Pos, $"+{now.Hp - old.Hp}", UiTheme.Success);
    }
    else if (now.Hp < old.Hp) {
      board.SpawnFloatingText(snap.Pos, $"-{old.Hp - now.Hp}", BoardRenderer.DamageColor);
      board.ShowHealth(snap.Pos);
    }
  }

  /// <summary>
  /// Where a unit has ended up when somebody took its tile, or sent it away: the same one, with the same health, has
  /// turned up right next to it.
  /// </summary>
  private Vector2I? FindPushed(TileSnapshot snap, List<TileSnapshot> snapshots) {
    static bool IsSame(TroopData a, TroopData b) => a.IsValid() && b.IsValid() && a.Type == b.Type && a.Player == b.Player && a.Hp == b.Hp && a.Veteran == b.Veteran;
    if (state.Troops[snap.Pos].Raw == snap.OldTroop.Raw) return null;
    foreach (var other in snapshots) {
      if (MatchExtensions.Distance(other.Pos, snap.Pos) == 1 && IsSame(snap.OldTroop, state.Troops[other.Pos]) && !IsSame(snap.OldTroop, other.OldTroop)) return other.Pos;
    }
    return null;
  }

  private void ShowAchievements(GamePlayerData before, GamePlayerData me) {
    if ((me.Lighthouses & ~before.Lighthouses) != 0) {
      Sounds?.PlayRuin();
      var found = System.Numerics.BitOperations.PopCount(me.Lighthouses);
      var finder = state.AreTeammates(me.PlayerId, state.CurrentPlayerId) ? PlayerName(state.CurrentPlayerId) : "You";
      OnNews?.Invoke($"{finder} found a lighthouse! People move to your capital ({found} of {Monuments.LIGHTHOUSES})", _gold, true);
    }
    foreach (var wonder in Monuments.All) {
      if ((me.MonumentsReady & ~before.MonumentsReady & Monuments.Bit(wonder)) == 0) continue;
      Sounds?.PlayLevelUp();
      OnNews?.Invoke($"You earned the {TechCatalog.WonderName(wonder)}: build it for free on empty land of yours", _gold, true);
    }
  }
}
