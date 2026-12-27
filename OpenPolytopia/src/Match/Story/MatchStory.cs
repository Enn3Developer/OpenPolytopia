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
/// Tells what happens in a match, whether it is being played or watched again: brings the state up to date, plays it out on the board and has
/// it written down. What has changed because of it is up to the <see cref="Aftermath"/>, and the noises are up to the <see cref="Foley"/>.
/// </summary>
public sealed class MatchStory {
  private static readonly Color _gold = UiTheme.BrassLight;

  private readonly ClientGameState _state;
  private readonly BoardRenderer _board;
  private readonly Headlines _headlines;
  private readonly Aftermath _aftermath;
  private readonly Foley _foley = new();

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
  public bool Silent {
    get => _foley.IsSilent;
    set => _foley.IsSilent = value;
  }

  public MatchStory(ClientGameState state, BoardRenderer board) {
    (_state, _board, _headlines) = (state, board, new Headlines(state));
    _aftermath = new Aftermath(state, board, _foley, _headlines);
    _aftermath.OnNews += Say;
    _aftermath.OnGifts += city => OnGifts?.Invoke(city);
    _foley.OnShake += (strength, time) => OnShake?.Invoke(strength, time);
  }

  /// <summary>Lets everybody hear what happens on the board.</summary>
  public void Listen() => _board.Heard += _foley.Hear;

  private void Say(string news, Color accent, bool isLoud = false) => OnNews?.Invoke(news, accent, isLoud);

  /// <summary>Whether something happened to the player, or to a team mate.</summary>
  private bool IsOurs(uint player) => player != 0 && (player == _state.MyPlayerId || _state.AreTeammates(player, _state.MyPlayerId));
  private TroopData TroopAt(Vector2I at) => _state.IsInside(at) ? _state.Troops[at] : default;
  private bool IsFlooded(Vector2I at) => _state.GetOverlay(at) == TileOverlay.Flooded;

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

  /// <summary>Applies an update and shows what changed.</summary>
  private void Apply(GameUpdate update, Cause cause = default) {
    var before = new Before(_state, update);
    _state.ApplyUpdate(update);
    _aftermath.Show(before, update, cause);
  }

  // Units --------------------------------------------------------------------------------------------------------------------------------

  private void Tell(TroopMovedPacket packet) {
    var mover = TroopAt(packet.From);
    // The way is worked out now: once the unit has arrived nobody can tell how it did.
    var way = mover.IsValid() ? _state.FindPath(packet.From, packet.To) : [];
    List<Vector2I> body = mover.IsValid() ? _state.BodyFrom(packet.From) : [packet.From];
    var wasDry = !IsFlooded(packet.To);
    Apply(packet.Update, new Cause(Told: [packet.To, .. body]));
    // Whoever brings the water along has to get there first.
    if (mover.IsValid() && wasDry && IsFlooded(packet.To)) _board.Tides.Hold(packet.To);
    Walk = _board.Moves.March(way.Count > 0 ? [packet.From, .. way] : [packet.From, packet.To], body);
    var now = TroopAt(packet.To);
    _foley.March(swims: (mover.IsValid() && mover.Type.Floats()) || (now.IsValid() && now.Type.Floats()));

    // What they have gone through on arrival, tentacles for example.
    if (!mover.IsValid() || !_state.IsTileExplored(packet.To)) return;
    if (!now.IsValid()) _board.Effects.Write(packet.To, $"-{mover.Hp}!", Effects.DAMAGE);
    else if (now.Player == mover.Player && now.Hp < mover.Hp) _board.Effects.Write(packet.To, $"-{mover.Hp - now.Hp}", Effects.DAMAGE);
  }

  private void Tell(TroopTrainedPacket packet) {
    Apply(packet.Update);
    _foley.Train();
  }

  private void Tell(CombatPacket packet) {
    var (attacker, defender) = (TroopAt(packet.From), TroopAt(packet.Target));
    // Once they are gone nobody remembers what they were called.
    var (attackerName, defenderName) = (_state.VeteranNameAt(packet.From), _state.VeteranNameAt(packet.Target));
    var wasDry = !IsFlooded(packet.Target);
    Apply(packet.Update, new Cause(Roll: packet.Roll, Told: [packet.From, packet.Target, packet.AttackerPosition]));
    if (wasDry && IsFlooded(packet.Target)) _board.Tides.Hold(packet.Target);

    static uint Lost(TroopData before, uint left) => before.IsValid() && before.Hp > left ? before.Hp - left : 0u;
    // Whoever only aims at the ground isn't told that somebody hides there: who can see them knows better how they are.
    var still = _state.Troops[packet.Target];
    _board.Fights.Strike(packet.From, packet.Target, Lost(defender, packet.DefenderKilled || !still.IsValid() ? packet.DefenderHp : still.Hp),
      Lost(attacker, packet.AttackerHp), packet.DefenderKilled, packet.Roll);

    var isConverted = !packet.DefenderKilled && defender.IsValid() && still.IsValid() && still.Player != defender.Player;
    if (packet.DefenderKilled || packet.AttackerKilled) _foley.Fall();
    else if (isConverted) _foley.Convert();
    else if (!still.IsValid() && _state.IsTileExplored(packet.Target)) _foley.Drench();
    else _foley.Hit();

    if (isConverted) {
      _board.Effects.Write(packet.Target, Headlines.CONVERTED, UiTheme.Magic);
      Say(_headlines.Converted(still.Player, defender.Player, still.Type), UiTheme.Magic, IsOurs(defender.Player));
    }
    if (packet.DefenderKilled && defender.IsValid()) Defeat(packet.PlayerId, defender, defenderName);
    if (packet.AttackerKilled && attacker.IsValid() && defender.IsValid()) Defeat(defender.Player, attacker, attackerName);
  }

  /// <summary>Everybody hears about the end of somebody with a name.</summary>
  private void Defeat(uint winner, TroopData loser, string? name) =>
    Say(_headlines.Defeated(winner, loser, name), _state.ColorOf(winner), isLoud: name != null && loser.Player == _state.MyPlayerId);

  // Land and cities ----------------------------------------------------------------------------------------------------------------------

  private void Tell(BuildingBuiltPacket packet) {
    var building = (BuildingType)packet.Building;
    Apply(packet.Update, new Cause(packet.Position, building));
    if (_state.Buildings[building] is { Wonder: not Wonder.None }) Say(_headlines.Built(packet.PlayerId, building), _gold);
  }

  private void Tell(CityCapturedPacket packet) {
    var (at, color) = (packet.Position, _state.ColorOf(packet.PlayerId));
    var wasVillage = _state.GetCityAt(at) is { Owner: 0 };
    TakeAway(packet.EliminatedPlayer, packet.Update, at);
    _board.Effects.Write(at, wasVillage ? Headlines.FOUNDED : Headlines.CAPTURED, color);
    _board.Effects.Burst(at, color, 12);
    _foley.Conquer();
    var name = _state.IsInside(at) && _state.IsTileExplored(at) ? _state.CityNameAt(at) : null;
    Say(_headlines.Captured(packet.PlayerId, name, wasVillage, packet.EliminatedPlayer), color, isLoud: packet.EliminatedPlayer != 0 || IsOurs(packet.PreviousOwner));
  }

  private void Tell(CityRewardChosenPacket packet) {
    Apply(packet.Update);
    _foley.Rise();
    // Walls, parks and giants can be seen. Coins can't.
    if (packet is { Level: 3, Choice: 1 }) _board.Effects.Write(packet.Position, $"+{CityGifts.COINS}✪", _gold);
    _board.Effects.Burst(packet.Position, _gold, 10);
    Say(_headlines.Chose(packet), _gold);
  }

  private void Tell(TileActionAppliedPacket packet) {
    var (action, at, effects) = ((TileActionKind)packet.Action, packet.Position, _board.Effects);
    var knownBefore = _state.MyPlayer?.ResearchedTechs ?? [];
    var isParcel = Construction.IsParcel(_state, at);
    var ice = SheetsBrokenBy(packet.Update);
    Apply(packet.Update, new Cause(at));
    _foley.Do(action);
    // Only what can't be seen is written over the board: coins, mostly. And explosions deserve it.
    switch (action) {
      case TileActionKind.HarvestStarfish:
        effects.Drench(at);
        effects.Write(at, $"+{TileActions.STARFISH_STARS}✪", _gold);
        break;
      case TileActionKind.ClearForest:
        effects.TearDown(at);
        effects.Write(at, "+1✪", _gold);
        break;
      case TileActionKind.Explode:
        effects.Write(at, Headlines.EXPLODED, UiTheme.Toxic);
        effects.Burst(at, UiTheme.Toxic, 12);
        break;
      case TileActionKind.BreakIce: _board.Ice.Break(ice, _state.Troops[at].IsValid() ? at : null); break;
      case TileActionKind.GrowForest or TileActionKind.BurnForest or TileActionKind.Fertilize: _board.Works.Sprout(at); break;
      case TileActionKind.DestroyBuilding or TileActionKind.Disband: effects.TearDown(at); break;
      case TileActionKind.EnchantAnimal: effects.Burst(at, UiTheme.Magic, 10); break;
      case TileActionKind.Swarm: effects.Burst(at, _gold, 8); break;
      case TileActionKind.ExamineRuin: Open(packet, _state.MyPlayer?.ResearchedTechs.Except(knownBefore).FirstOrDefault(), isParcel); break;
    }
  }

  private void Open(TileActionAppliedPacket packet, string? tech, bool isParcel) {
    var (reward, isMine) = ((RuinReward)packet.Detail, packet.PlayerId != 0 && packet.PlayerId == _state.MyPlayerId);
    if (isMine) _board.Effects.Write(packet.Position, reward == RuinReward.Stars ? $"+{TileActions.RUIN_STARS}✪" : "✦", _gold);
    Say(_headlines.Opened(packet.PlayerId, isParcel, reward, tech), _gold, isLoud: isMine);
  }

  /// <summary>Nobody knows why, but there it is.</summary>
  private void Tell(LandChangedPacket packet) {
    // Whoever has broken it may be out of sight, but ice doesn't just disappear.
    var ice = SheetsBrokenBy(packet.Update);
    Apply(packet.Update);
    _board.Ice.Break(ice);
  }

  /// <summary>The ice that isn't there any more after an update. In the replays of old matches it's a single tile, and nobody stands on it.</summary>
  private List<Sheet> SheetsBrokenBy(GameUpdate update) => [.. update.Tiles.Where(tile => tile.Index < _state.Grid.Size * _state.Grid.Size && (TileOverlay)tile.Overlay != TileOverlay.Ice)
    .Select(tile => _state.Grid.IndexToGridPosition(tile.Index)).Where(at => _state.GetOverlay(at) == TileOverlay.Ice).Select(at => _board.Ice.SheetAt(_state, at))];

  // Players ------------------------------------------------------------------------------------------------------------------------------

  private void Tell(TechResearchedPacket packet) {
    Apply(packet.Update);
    _foley.Learn();
    Say(_headlines.Researched(packet.PlayerId, packet.TechId), _state.ColorOf(packet.PlayerId));
  }

  private void Tell(DiplomacyActionSuccessPacket packet) {
    Apply(packet.Update);
    var (action, me) = ((DiplomacyAction)packet.Action, _state.MyPlayerId);
    _foley.Agree(action);
    var accent = action switch {
      DiplomacyAction.EstablishEmbassy => _gold,
      DiplomacyAction.OfferPeace => UiTheme.Sea,
      DiplomacyAction.AcceptPeace => UiTheme.Success,
      DiplomacyAction.DeclinePeace => UiTheme.Brass,
      DiplomacyAction.BreakPeace => UiTheme.Danger,
      _ => _state.ColorOf(packet.PlayerId),
    };
    // What two others agree on can be read in the list of the players.
    Say(_headlines.Agreed(action, packet.PlayerId, packet.TargetPlayerId), accent, isLoud: packet.PlayerId != me && (packet.TargetPlayerId == me || _state.IsSpectator));
  }

  private void Tell(TurnStartedPacket packet) {
    var before = new Before(_state, packet.Update);
    _state.ApplyTurnStarted(packet);
    if (packet.PlayerId != 0 && packet.PlayerId == _state.MyPlayerId) _foley.Call();
    _aftermath.Show(before, packet.Update, default);
  }

  private void Tell(PlayerEliminatedPacket packet) {
    TakeAway(packet.PlayerId, packet.Update, _state.CapitalOf(packet.PlayerId));
    Say(_headlines.Eliminated(packet.PlayerId), UiTheme.Danger, isLoud: true);
  }

  /// <summary>Applies an update that takes somebody out of the match: their pieces don't get hurt, they fall over one by one.</summary>
  /// <param name="player">Who goes, 0 if nobody does.</param>
  /// <param name="update">What changed.</param>
  /// <param name="from">Where it happened; if nobody knows, wherever one of their pieces was.</param>
  private void TakeAway(uint player, GameUpdate update, Vector2I? from) {
    List<Vector2I> theirs = player == 0 ? [] : [.. _state.Troops.Troops().Where(unit => unit.Troop.Player == player).Select(unit => _state.Grid.IndexToGridPosition(unit.Index))];
    Apply(update, new Cause(Told: theirs));
    if (theirs.Count > 0) _board.Endings.SayGoodbye(player, from ?? theirs[0]);
  }
}
