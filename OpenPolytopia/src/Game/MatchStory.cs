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
  private sealed record Before(GamePlayerData? Me, List<TileSnapshot> Tiles, uint[] Changed, IReadOnlyList<(uint Player, TradeRoute Route)> Routes);

  /// <summary>Something worth a line, in its color; it is loud when everybody should hear it right away.</summary>
  public event Action<string, Color, bool>? OnNews;
  /// <summary>A blow that makes the table tremble: how much, and for how long.</summary>
  public event Action<float, float>? OnShake;
  /// <summary>One of the player's cities has grown, and has something to give.</summary>
  public event Action<Vector2I>? OnGifts;

  /// <summary>Whether it goes by too fast to be listened to.</summary>
  public bool Silent { get; set; }
  private SoundManager? Sounds => Silent ? null : SoundManager.Instance;
  /// <summary>Water closes over some land, or lets go of it.</summary>
  public void Splash() => Sounds?.PlaySplash();
  /// <summary>Frost gets to some more tiles.</summary>
  public void Crackle() => Sounds?.PlayGlass(0.32f, 1.35f);

  public string PlayerName(uint playerId) =>
    state.GetPlayer(playerId) is { } p && !string.IsNullOrWhiteSpace(p.Name) ? p.Name : $"Player {playerId}";

  private string Who(uint playerId) => playerId == state.MyPlayerId && playerId != 0 ? "You" : PlayerName(playerId);

  // What happened --------------------------------------------------------------------------------------------------

  /// <summary>Tells any news of a match. Returns false for what doesn't change the board.</summary>
  public bool Tell(IPacket news) {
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
    board.AnimateTroopMove(way.Count > 0 ? [packet.From, .. way] : [packet.From, packet.To], body);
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
    Apply(packet.Update, packet.From, packet.Target, packet.AttackerPosition);
    if (wasDry && state.GetOverlay(packet.Target) == TileOverlay.Flooded) board.HoldWater(packet.Target);
    // Whoever only aims at the ground isn't told that somebody hides there: who can see them knows better how they are.
    var still = state.Troops[packet.Target];
    var defenderLeft = packet.DefenderKilled || !still.IsValid() ? packet.DefenderHp : still.Hp;
    board.AnimateCombat(packet.From, packet.Target, defenderHp > defenderLeft ? defenderHp - defenderLeft : 0u,
      attackerHp > packet.AttackerHp ? attackerHp - packet.AttackerHp : 0u, packet.DefenderKilled);
    if (packet.DefenderKilled || packet.AttackerKilled) OnShake?.Invoke(0.09f, 0.18f);

    if (!packet.DefenderKilled && defender.IsValid() && state.Troops[packet.Target] is var now && now.IsValid() && now.Player != defender.Player) {
      var unit = TechCatalog.TroopDisplayName(now.Type);
      board.SpawnFloatingText(packet.Target, "Converted!", UiTheme.Magic);
      OnNews?.Invoke($"{PlayerName(now.Player)} converted {PlayerName(defender.Player)}'s {unit}!", UiTheme.Magic, true);
    }
    if (packet.DefenderKilled && defender.IsValid()) Defeat(packet.PlayerId, defender, defenderName);
    if (packet.AttackerKilled && attacker.IsValid() && defender.IsValid()) Defeat(defender.Player, attacker, attackerName);

    if (packet.PlayerId == state.MyPlayerId && !packet.AttackerKilled && state.IsInside(packet.AttackerPosition) &&
        TileActions.Check(state, (int)state.MyPlayerId, packet.AttackerPosition, TileActionKind.Promote) == GameActionResult.Ok)
      OnNews?.Invoke("Three victories: this unit can become a veteran", _gold, true);
  }

  /// <summary>Everybody hears about the end of somebody with a name.</summary>
  private void Defeat(uint winner, TroopData loser, string? name) {
    var unit = $"{PlayerName(loser.Player)}'s {TechCatalog.TroopDisplayName(loser.Type)}";
    OnNews?.Invoke($"{PlayerName(winner)} defeated {(name == null ? unit : $"{name}, {unit}")}", TechCatalog.PlayerColor(winner), name != null);
  }

  public void Tell(TroopTrainedPacket packet) {
    Apply(packet.Update);
    board.SpawnFloatingText(packet.Position, $"+{TechCatalog.TroopDisplayName((TroopType)packet.TroopType)}", TechCatalog.PlayerColor(packet.PlayerId));
  }

  /// <summary>Nobody knows why, but there it is.</summary>
  public void Tell(LandChangedPacket packet) => Apply(packet.Update);

  public void Tell(TechResearchedPacket packet) {
    Apply(packet.Update);
    OnNews?.Invoke($"{Who(packet.PlayerId)} researched {TechCatalog.TechDisplayName(packet.TechId)}", TechCatalog.PlayerColor(packet.PlayerId), true);
  }

  public void Tell(BuildingBuiltPacket packet) {
    Apply(packet.Update);
    var building = (BuildingType)packet.Building;
    var name = TechCatalog.BuildingDisplayName(building);
    board.SpawnFloatingText(packet.Position, name, _gold);
    if (state.Buildings[building] is not { Wonder: not Wonder.None }) return;
    board.SpawnBurst(packet.Position, _gold, 16);
    OnNews?.Invoke($"{Who(packet.PlayerId)} built the {name}!", _gold, true);
  }

  public void Tell(CityCapturedPacket packet) {
    var wasVillage = state.GetCityAt(packet.Position) is { Owner: 0 };
    TakeAway(packet.EliminatedPlayer, packet.Update, packet.Position);
    var color = TechCatalog.PlayerColor(packet.PlayerId);
    board.SpawnFloatingText(packet.Position, wasVillage ? "Founded!" : "Captured!", color);
    board.SpawnBurst(packet.Position, color, 12);
    OnShake?.Invoke(0.11f, 0.22f);
    var name = state.IsInside(packet.Position) && state.IsTileExplored(packet.Position) ? state.CityNameAt(packet.Position) : "a city";
    var news = $"{Who(packet.PlayerId)} {(wasVillage ? "founded" : "captured")} {name}!";
    if (packet.EliminatedPlayer != 0) news += $" {PlayerName(packet.EliminatedPlayer)} eliminated!";
    OnNews?.Invoke(news, color, true);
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
    board.SpawnFloatingText(packet.Position, $"★ {label}", _gold);
    board.SpawnBurst(packet.Position, _gold, 10);
    OnNews?.Invoke($"{Who(packet.PlayerId)} chose Lv.{packet.Level} {label} ({detail})", _gold, false);
  }

  public void Tell(TileActionAppliedPacket packet) {
    var action = (TileActionKind)packet.Action;
    var knownBefore = state.MyPlayer?.ResearchedTechs ?? [];
    Apply(packet.Update);

    var (text, accent) = action switch {
      TileActionKind.Disband => ("Disbanded", UiTheme.Cream),
      TileActionKind.GrowForest => ("Forest Grown", UiTheme.Cream),
      TileActionKind.BurnForest => ("Forest Burned", UiTheme.Cream),
      TileActionKind.ClearForest => ("+1✪", _gold),
      TileActionKind.DestroyBuilding => ("Destroyed", UiTheme.Cream),
      TileActionKind.BreakIce => ("Ice Broken", UiTheme.Cream),
      TileActionKind.Explode => ("BOOM!", UiTheme.Toxic),
      TileActionKind.HarvestStarfish => ($"+{TileActions.STARFISH_STARS}✪", _gold),
      TileActionKind.Swarm => ("Boosted!", _gold),
      TileActionKind.EnchantAnimal => ("Enchanted!", UiTheme.Magic),
      TileActionKind.FreezeArea => ("Frozen!", UiTheme.Sea),
      TileActionKind.Flood => ("Flooded!", UiTheme.Sea),
      TileActionKind.Drain => ("Dry again", UiTheme.Cream),
      TileActionKind.Fertilize => ("Fertilized", UiTheme.Cream),
      TileActionKind.Decompose => ("Decomposing", UiTheme.Toxic),
      TileActionKind.Disembark => ("Ashore", UiTheme.Cream),
      TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
        (TechCatalog.TroopDisplayName(TileActions.UpgradeOf(action)), UiTheme.Cream),
      // Health, stars of a promotion and the treasures of ruins speak for themselves.
      _ => ("", UiTheme.Cream),
    };
    PlayAction(action);
    if (action is TileActionKind.HarvestStarfish or TileActionKind.Fertilize) board.SpawnSplash(packet.Position);
    if (text.Length > 0) board.SpawnFloatingText(packet.Position, text, accent);
    if (action == TileActionKind.Explode) {
      OnShake?.Invoke(0.08f, 0.16f);
      board.SpawnBurst(packet.Position, UiTheme.Toxic, 12);
    }
    if (action == TileActionKind.ExamineRuin) TellAboutRuin(packet, knownBefore);
  }

  /// <summary>Water splashes, ice breaks, plants rustle, and everything else is done with a hammer.</summary>
  private void PlayAction(TileActionKind action) {
    switch (action) {
      case TileActionKind.Disembark or TileActionKind.HarvestStarfish: Sounds?.PlaySplash(); break;
      // The water makes its own noise, when it gets there.
      case TileActionKind.Flood or TileActionKind.Drain: Sounds?.PlayMove(); break;
      case TileActionKind.BreakIce or TileActionKind.FreezeArea: Sounds?.PlayGlass(0.8f, 0.8f); break;
      case TileActionKind.GrowForest or TileActionKind.Fertilize or TileActionKind.Decompose: Sounds?.PlayRustle(1f); break;
      default: Sounds?.PlayBuild(); break;
    }
  }

  private void TellAboutRuin(TileActionAppliedPacket packet, List<string> knownBefore) {
    var reward = (RuinReward)packet.Detail;
    var found = TechCatalog.RuinRewardText(reward);
    if (packet.PlayerId != state.MyPlayerId || packet.PlayerId == 0) {
      OnNews?.Invoke(state.IsSpectator ? $"{PlayerName(packet.PlayerId)} examined a ruin: {found}" : $"{PlayerName(packet.PlayerId)} examined a ruin", _gold, false);
      return;
    }
    if (reward == RuinReward.Tech && state.MyPlayer?.ResearchedTechs.Except(knownBefore).FirstOrDefault() is { } tech)
      found = $"the secrets of {TechCatalog.TechDisplayName(tech)}";
    board.SpawnFloatingText(packet.Position, reward == RuinReward.Stars ? $"+{TileActions.RUIN_STARS}✪" : "✦", _gold);
    OnNews?.Invoke($"In the ruin: {found}!", _gold, true);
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
      _ => ($"{actor} updated diplomacy with {target}", TechCatalog.PlayerColor(packet.PlayerId)),
    };
    OnNews?.Invoke(news, accent, true);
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
    return new Before(state.MyPlayer, snapshots, changed, state.TradeRoutes);
  }

  private void ShowChanges(Before before, GameUpdate update, params ReadOnlySpan<Vector2I> told) {
    if (update.ExplorerTrail.Length > 0) SendExplorer(update.ExplorerTrail);
    board.RefreshTiles(state, before.Changed);
    board.SpreadFrost([.. before.Tiles.Where(FreezesNow).Select(snap => (snap.Pos, snap.OldTile.Biome, snap.OldCover))]);
    foreach (var snap in before.Tiles) {
      ShowGroundChange(snap);
      if (!told.Contains(snap.Pos)) ShowTroopChange(snap, before.Tiles);
    }
    foreach (var (player, route) in state.TradeRoutes) {
      if (!before.Routes.Any(old => old.Player == player && old.Route.Way == route.Way && old.Route.Joins(route.Start, route.End)))
        board.AnimateTrade(route, TechCatalog.PlayerColor(player));
    }
    if (before.Me != null && state.MyPlayer is { } me) ShowAchievements(before.Me, me);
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

    if (snap.OldCity is { Level: > 0 } oldCity && city is { } grown && grown.Level > oldCity.Level) {
      Sounds?.PlayLevelUp();
      board.SpawnFloatingText(snap.Pos, $"★ Level {grown.Level}!", _gold);
      board.SpawnBurst(snap.Pos, _gold, 12);
      var who = IsMine(grown) ? "Your city" : $"{PlayerName((uint)grown.Owner)}'s city";
      OnNews?.Invoke($"{who} reached Level {grown.Level}!", _gold, true);
    }

    // Whoever takes one over reads its books for the first time: that doesn't make it any bigger.
    if (Construction.IsIceBank(snap.OldTile) && Construction.IsIceBank(tile) && snap.OldTile.Owner == tile.Owner &&
        BankLevelOf(tile) is var level && level > BankLevelOf(snap.OldTile)) {
      Sounds?.PlayLevelUp();
      board.SpawnFloatingText(snap.Pos, $"★ Level {level}!", _gold);
      board.SpawnBurst(snap.Pos, _gold, 12);
      var whose = tile.Owner == (int)state.MyPlayerId ? "Your" : $"{PlayerName((uint)tile.Owner)}'s";
      OnNews?.Invoke($"{whose} ice bank reached level {level}: +{Economy.IceBankStars(state)} coins every turn", _gold, true);
    }

    if (snap.OldCity is { Capital: false } linked && city is { Capital: false } now && now.Owner == linked.Owner && now.Connected != linked.Connected)
      ShowConnection(snap.Pos, now);

    if (state.IsMyTurn && city is { PendingRewardLevel: >= 2 } generous && IsMine(generous) &&
        (snap.OldCity is not { } prevCity || prevCity.PendingRewardLevel != generous.PendingRewardLevel))
      OnGifts?.Invoke(snap.Pos);
  }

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
      OnNews?.Invoke($"{PlayerName(now.Player)}'s {TechCatalog.TroopDisplayName(now.Type)} {(name == null ? "became a veteran!" : $"has earned a name: {name}")}", _gold, now.Player == state.MyPlayerId);
    }
    else if (now.Type != old.Type) {
      if (state.Troops[old.Type].GrowsInto != now.Type) return;
      var name = TechCatalog.TroopDisplayName(now.Type);
      Sounds?.PlayLevelUp();
      board.SpawnFloatingText(snap.Pos, $"{name}!", _gold);
      board.SpawnBurst(snap.Pos, _gold, 10);
      if (now.Player == state.MyPlayerId) OnNews?.Invoke($"Your {TechCatalog.TroopDisplayName(old.Type)} grew into a {name}!", _gold, true);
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
