namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What people do in their matches, and who gets to know about it.</summary>
public sealed partial class GameServer {
  /// <summary>Nobody looks through a longer list than this to find a match to watch.</summary>
  private const int MOST_TO_WATCH = 100;
  /// <summary>Whoever has this many of them in front of them isn't looking at any.</summary>
  private const int MOST_IN_FRONT = 10;

  private void RegisterMatchHandlers() {
    _dispatcher.Register<GetMyGamesPacket>(ManageGetMyGames);
    AtTable<PulsePacket>(p => p.GameId, AnswerPulse);
    AtTable<JoinGamePacket>(p => p.GameId, (c, p) => PutInFrontOf(c, p.GameId));
    AtTable<LeaveGamePacket>(p => p.GameId, ManageLeaveGame);
    AtTable<GetGameStatePacket>(p => p.GameId, ManageGetGameState);
    AtTable<ResignGamePacket>(p => p.GameId, ManageResignGame);
    AtTable<RenameCityPacket>(p => p.GameId, ManageRenameCity);
    AtTable<ResolveOverdueTurnPacket>(p => p.GameId, ManageResolveOverdueTurn);

    OnOrder<MoveTroopPacket, MoveTroopResponsePacket>((match, player, p) => Herald.Move(match, player, p.From, p.To));
    OnOrder<AttackPacket, AttackResponsePacket>((match, player, p) => Herald.Attack(match, player, p.From, p.Target));
    OnOrder<TrainTroopPacket, TrainTroopResponsePacket>((match, player, p) => Herald.Train(match, player, p.City, (TroopType)p.TroopType));
    OnOrder<ResearchTechPacket, ResearchTechResponsePacket>((match, player, p) => Herald.Learn(match, player, p.TechId));
    OnOrder<BuildPacket, BuildResponsePacket>((match, player, p) => Herald.Build(match, player, p.Position, (BuildingType)p.Building));
    OnOrder<CapturePacket, CaptureResponsePacket>((match, player, p) => Herald.Capture(match, player, p.Position));
    OnOrder<ChooseCityRewardPacket, ChooseCityRewardResponsePacket>((match, player, p) =>
      Herald.ChooseGift(match, player, p.Position, p.Choice));
    OnOrder<TileActionPacket, TileActionResponsePacket>((match, player, p) =>
      Herald.Act(match, player, p.Position, (TileActionKind)p.Action));
    OnOrder<EndTurnPacket, EndTurnResponsePacket>((match, player, _) => Herald.EndTurn(match, player));
    AtTable<DiplomacyActionPacket>(p => p.GameId, ManageDiplomacyAction);

    _dispatcher.Register<GetActiveGamesPacket>(ManageGetActiveGames);
    AtTable<SpectateGamePacket>(p => p.GameId, ManageSpectateGame);
    AtTable<StopSpectatePacket>(p => p.GameId, ManageStopSpectate);
  }

  // Orders -----------------------------------------------------------------------------------------------------------

  /// <summary>
  /// Somebody wants to do something in their match. First of all they get an answer; if it's a yes, everybody else hears right after what
  /// has come of it.
  /// </summary>
  private void OnOrder<TOrder, TAnswer>(Func<GameSession, int, TOrder, Outcome> act) where TOrder : IOrder where TAnswer : IAnswer, new() =>
    AtTable<TOrder>(p => p.GameId, (c, p) => {
      var result = CheckOrder(c, p, out var match, out var player);
      var outcome = result == GameActionResult.Ok ? act(match!, player, p) : new Outcome(result);
      SendTo(c.Id, new TAnswer { Result = outcome.Result });
      if (outcome.Result == GameActionResult.Ok) Follow(match!, outcome);
    });

  /// <summary>For treaties a yes is what everybody hears.</summary>
  private void ManageDiplomacyAction(NetworkConnection c, DiplomacyActionPacket p) {
    var result = CheckOrder(c, p, out var match, out var player);
    if (result == GameActionResult.Ok && (p.TargetPlayerId is 0 or > int.MaxValue || !Enum.IsDefined((DiplomacyAction)p.Action)))
      result = GameActionResult.InvalidParameters;
    var outcome = result == GameActionResult.Ok
      ? Herald.Negotiate(match!, player, (int)p.TargetPlayerId, (DiplomacyAction)p.Action) : new Outcome(result);
    if (outcome.Result == GameActionResult.Ok) Follow(match!, outcome);
    else SendTo(c.Id, new DiplomacyActionFailurePacket { GameId = p.GameId, Result = outcome.Result });
  }

  /// <summary>Whether somebody has a match that they are talking about, and who they are in it.</summary>
  private GameActionResult ResolveMember(NetworkConnection c, ulong gameId, out GameSession? match, out int player) {
    match = FindSession(gameId, AccountOf(c));
    player = match?.PlayerIdOfAccount(AccountOf(c)) ?? 0;
    return match == null ? GameActionResult.GameNotFound : player == 0 ? GameActionResult.NotInGame : GameActionResult.Ok;
  }

  /// <summary>
  /// Whether somebody can give an order: they have the match in front of them, and it's still the turn that they have in mind.
  /// </summary>
  private GameActionResult CheckOrder(NetworkConnection c, IOrder order, out GameSession? match, out int player) {
    var result = ResolveMember(c, order.GameId, out match, out player);
    if (result != GameActionResult.Ok) return result;
    if (match!.Game.Over) return GameActionResult.GameOver;
    if (match.PlayerIdOf(c.Id) != player) return GameActionResult.NotInGame;
    // Where there are only seconds for a turn everybody has to say which one they mean.
    var isTheirTurn = order.ExpectedTurn == match.Game.Turn || (order.ExpectedTurn == 0 && match.Clock?.Mode != TurnTimerMode.Live);
    return isTheirTurn ? GameActionResult.Ok : GameActionResult.InvalidParameters;
  }

  // What comes of them -----------------------------------------------------------------------------------------------

  /// <summary>
  /// Something has come of an order: everybody hears about it, and the match goes on or is over. Returns whether anybody has seen it.
  /// </summary>
  internal bool Follow(GameSession match, Outcome outcome) {
    var isSeen = outcome.Tell != null && Tell(match, outcome.Tell);
    if (match.Game.Over) EndGame(match);
    else if (outcome.EndsTurn) {
      if (match.TakePicture() && match.IsSpectatorDelayed && match.SpectatorConnections.Count > 0)
        BroadcastTo(match.SpectatorConnections, match.BuildSpectatorState());
      _bots.Wake(match);
    }
    return isSeen;
  }

  /// <summary>Tells everybody what they are allowed to know about the last action. Returns whether anybody saw it.</summary>
  private bool Tell(GameSession match, Teller tell) {
    var update = match.TakeUpdate();
    var isSeen = false;
    // Whoever isn't told what has happened still sees what it has done to the land in front of them.
    IPacket? NewsFor(int player) {
      var seen = match.FilterUpdateFor(player, update);
      return tell(player, seen) ?? match.TracesFor(player, seen);
    }
    foreach (var (player, connection) in match.Connections) {
      if (NewsFor(player) is not { } news) continue;
      SendTo(connection, news);
      isSeen = true;
    }
    foreach (var player in match.Absent) {
      if (NewsFor(player) is { } missed) match.Miss(player, missed);
    }
    var story = tell(0, update);
    match.Record(story, update);
    if (story == null) return isSeen;
    Speak(match, match.Talk.Hear(match, story));
    if (story is TurnStartedPacket turn) CallBack(match, (int)turn.PlayerId);
    if (match.IsSpectatorDelayed || match.SpectatorConnections.Count == 0) return isSeen;
    BroadcastTo(match.SpectatorConnections, story);
    return true;
  }

  internal void EndGame(GameSession match) {
    var last = match.TakeUpdate();
    match.RecordEnd(last);
    if (match.SpectatorConnections.Count > 0 && match.Game.Settings.FogEnabled && match.Game.Settings.SpectatorDelay)
      BroadcastTo(match.SpectatorConnections, match.BuildSpectatorState());
    var audience = match.ConnectionIds.Concat(match.SpectatorConnections).ToList();
    Speak(match, match.Talk.SayGoodbye(match));
    BroadcastTo(audience, new GameOverPacket { GameId = match.Id, Winner = (uint)match.Game.Winner, Players = last.Players });
  }

  // Coming to a match, and going -------------------------------------------------------------------------------------

  private void ManageGetMyGames(NetworkConnection c, GetMyGamesPacket _) {
    var account = AccountOf(c);
    List<MyGameInfo> mine = [.. _gameManager.FindByAccount(account).Select(match => match.About)];
    SendTo(c.Id, new MyGamesPacket {
      GameIds = [.. mine.Select(match => match.GameId).Concat(_store.Archive.IdsOf(account)).Distinct()], Games = mine,
      ServerUnixMilliseconds = Now.ToUnixTimeMilliseconds()
    });
  }

  /// <summary>
  /// Whoever asks hears it after everything that has happened before, so they can tell whether they have missed something.
  /// </summary>
  private void AnswerPulse(NetworkConnection c, PulsePacket p) {
    var match = _gameManager.Look(p.GameId);
    var (plays, watches) = (match?.PlayerIdOf(c.Id) is > 0, match?.IsSpectator(c.Id) == true);
    SendTo(c.Id, new PulseResponsePacket {
      Stamp = p.Stamp, GameId = p.GameId, IsThere = plays || watches, Turn = plays ? match!.Game.Turn : 0,
      CurrentPlayer = plays ? (uint)match!.Game.CurrentPlayer : 0
    });
  }

  /// <summary>Puts somebody in front of a match of theirs, and tells them what they have missed.</summary>
  private void PutInFrontOf(NetworkConnection c, ulong gameId) {
    var result = ResolveMember(c, gameId, out var match, out var player);
    if (result != GameActionResult.Ok) {
      SendTo(c.Id, new GameStatePacket { GameId = gameId, Result = result });
      return;
    }
    if (match!.Join(player, c.Id) is { Count: > 0 } missed) {
      SendTo(c.Id, new MissedPacket { GameId = gameId, Count = (uint)missed.Count });
      SendFrame(c.Id, missed.Then);
      foreach (var parcel in missed.Parcels) SendFrame(c.Id, parcel);
    }
    SendTo(c.Id, match.BuildState(player));
    SendClock(match, [c.Id]);
  }

  private void ManageLeaveGame(NetworkConnection c, LeaveGamePacket p) {
    var result = ResolveMember(c, p.GameId, out var match, out _);
    if (result == GameActionResult.Ok) match!.RemoveConnection(c.Id);
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
  }

  private void ManageGetGameState(NetworkConnection c, GetGameStatePacket p) {
    var result = ResolveMember(c, p.GameId, out var match, out var player);
    var isInFront = result == GameActionResult.Ok && (match!.Game.Over || match.PlayerIdOf(c.Id) == player);
    if (isInFront) SendTo(c.Id, match!.BuildState(player));
    else if (_gameManager.Look(p.GameId) is { } watched && watched.IsSpectator(c.Id)) SendTo(c.Id, watched.BuildSpectatorState());
    else {
      if (result == GameActionResult.Ok) result = GameActionResult.NotInGame;
      SendTo(c.Id, new GameStatePacket { GameId = p.GameId, Result = result });
    }
  }

  private void ManageResignGame(NetworkConnection c, ResignGamePacket p) {
    var result = ResolveMember(c, p.GameId, out var match, out var player);
    var before = (match?.Game.Turn, match?.Game.CurrentPlayer);
    if (result == GameActionResult.Ok) result = match!.Game.Resign(player).Result;
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
    if (result != GameActionResult.Ok) return;
    Tell(match!, Herald.Farewell(match!, player));
    // Whoever leaves the bots alone wants to know how it went, and not to watch them.
    var isAlone = !match!.IsAnybodyLeft && match.SpectatorConnections.Count == 0 && match.Connections.Keys.All(viewer => viewer == player);
    if (isAlone && !match.Game.Over) match.Game.Finish();
    if (match.Game.Over) {
      EndGame(match);
      return;
    }
    foreach (var (viewer, connection) in match.Connections) SendTo(connection, match.BuildState(viewer));
    // Who is next has to hear about it, wherever they are.
    if (before != (match.Game.Turn, match.Game.CurrentPlayer)) Follow(match, Herald.NextTurn(match));
  }

  /// <summary>Whoever can see a city hears what it's called now; the others will, when they get there.</summary>
  private void ManageRenameCity(NetworkConnection c, RenameCityPacket p) {
    // Some spaces around a name are no reason to say no, but nobody reads a whole book to find that out.
    var name = p.Name.Length <= CityNames.LONGEST * 4 ? p.Name.Trim() : null;
    var result = ResolveMember(c, p.GameId, out var match, out var player);
    if (result == GameActionResult.Ok)
      result = name == null ? GameActionResult.InvalidParameters : match!.RenameCity(player, p.Position, name);
    var isOk = result == GameActionResult.Ok;
    // A name that was refused doesn't go back: it might not even fit in the answer.
    var news = new CityRenamedPacket {
      Result = result, GameId = p.GameId, PlayerId = (uint)player, Position = p.Position, Name = isOk ? name! : ""
    };
    if (!isOk) {
      SendTo(c.Id, news);
      return;
    }
    BroadcastTo(match!.ConnectionsOf(viewer => viewer == player || match.HasExplored(viewer, p.Position)), news);
    if (!match.IsSpectatorDelayed) BroadcastTo(match.SpectatorConnections, news);
  }

  // Whoever only watches ---------------------------------------------------------------------------------------------

  private void ManageGetActiveGames(NetworkConnection c, GetActiveGamesPacket _) =>
    SendTo(c.Id, new ActiveGamesPacket { Games = [.. _gameManager.FindForSpectators().Take(MOST_TO_WATCH)] });

  private void ManageSpectateGame(NetworkConnection c, SpectateGamePacket p) {
    var match = _gameManager.Look(p.GameId);
    var result = match == null ? GameActionResult.GameNotFound
      : !match.Game.Settings.AllowSpectators || (match.PlayerIdOfAccount(AccountOf(c)) != 0 && !match.Game.Over)
        || (!match.IsSpectator(c.Id) && _gameManager.CountInFrontOf(c.Id) >= MOST_IN_FRONT)
        ? GameActionResult.SpectatorsNotAllowed : GameActionResult.Ok;
    if (result != GameActionResult.Ok) {
      SendTo(c.Id, new GameStatePacket { GameId = p.GameId, Result = result });
      return;
    }
    match!.AddSpectator(c.Id);
    SendTo(c.Id, match.BuildSpectatorState());
    if (!match.IsSpectatorDelayed) SendClock(match, [c.Id]);
  }

  private void ManageStopSpectate(NetworkConnection c, StopSpectatePacket p) {
    var match = _gameManager.Look(p.GameId);
    var result = match == null ? GameActionResult.GameNotFound
      : match.RemoveSpectator(c.Id) ? GameActionResult.Ok : GameActionResult.NotInGame;
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
  }
}
