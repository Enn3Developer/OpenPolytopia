namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>What the server says about a match, and about the rest of the world in the meantime.</summary>
public partial class MatchScreen {
  /// <summary>What happens on the board is told in turn, one thing after the other: this is what each of them does.</summary>
  private readonly Dictionary<Type, Action<IPacket>> _told = [];

  /// <summary>Something that is told in turn with everything else that happens in this match.</summary>
  private void Hear<T>(Func<T, ulong> match, Action<T> happens) where T : IPacket {
    _told[typeof(T)] = packet => happens((T)packet);
    _ears.On<T>(packet => { if (IsAboutThis(match(packet))) Past.Hear(packet); });
  }

  /// <summary>Something that everybody hears right away, but only if it's about this match.</summary>
  private void HearNow<T>(Func<T, ulong> match, Action<T> happens) where T : IPacket => _ears.On<T>(packet => { if (IsAboutThis(match(packet))) happens(packet); });

  private bool IsAboutThis(ulong match) => match != 0 && match == State.GameId;

  private void Listen() {
    Hear<TroopMovedPacket>(news => news.GameId, Happen);
    Hear<CombatPacket>(news => news.GameId, Happen);
    Hear<TroopTrainedPacket>(news => news.GameId, Happen);
    Hear<LandChangedPacket>(news => news.GameId, Happen);
    Hear<TechResearchedPacket>(news => news.GameId, Happen);
    Hear<BuildingBuiltPacket>(news => news.GameId, Happen);
    Hear<CityCapturedPacket>(news => news.GameId, Happen);
    Hear<CityRewardChosenPacket>(news => news.GameId, Happen);
    Hear<TileActionAppliedPacket>(news => news.GameId, Happen);
    Hear<DiplomacyActionSuccessPacket>(news => news.GameId, Happen);
    Hear<PlayerEliminatedPacket>(news => news.GameId, Happen);
    Hear<TurnStartedPacket>(news => news.GameId, OnTurnStarted);
    Hear<GameStatePacket>(news => news.Result == GameActionResult.Ok ? news.GameId : State.GameId, OnState);
    Hear<GameOverPacket>(news => news.GameId, OnGameOver);
    Hear<ChatMessagePacket>(news => news.GameId, OnChat);
    Hear<ReactionPacket>(news => news.GameId, OnReaction);

    HearNow<GameClockPacket>(clock => clock.GameId, _clock.Set);
    HearNow<MapPingPacket>(ping => ping.GameId, OnPing);
    HearNow<CityRenamedPacket>(city => city.GameId, OnCityRenamed);
    HearNow<AdvicePacket>(advice => advice.GameId, OnAdvice);
    HearNow<PulseResponsePacket>(pulse => pulse.GameId, pulse => { if (!IsPassing) Commander.Hear(pulse); });
    HearNow<SatDownPacket>(seat => seat.GameId, _ => IsPassing = true);
    HearNow<MatchReplayPacket>(replay => replay.GameId, replay => {
      if (replay.Result == GameActionResult.Ok) _replay.Open(replay);
      else Hud.ShowToast($"Replay unavailable: {TechCatalog.ActionResultMessage(replay.Result)}", UiTheme.Danger);
    });
    HearNow<MembershipResultPacket>(answer => answer.GameId, answer => { if (answer.Result != GameActionResult.Ok) Hud.ShowToast(TechCatalog.ActionResultMessage(answer.Result), UiTheme.Danger); });
    _ears.On<EndingPacket>(Hud.ShowEnding);
    _ears.On<DailyPacket>(today => { if (_isTodaysEnd) Hud.Ending.Tell(today, _session.AtHome); });
    _ears.On<YourTurnPacket>(OnCalled);
    _ears.On<GameStartedPacket>(OnAnotherMatchStarted);
    _ears.To(() => MySet.Changed += OnPainted, () => MySet.Changed -= OnPainted);
    _ears.To(() => _session.OnAnswer += Commander.Hear, () => _session.OnAnswer -= Commander.Hear);
    _ears.To(() => _session.OnDisconnected += OnDisconnected, () => _session.OnDisconnected -= OnDisconnected);
    _ears.To(() => _session.OnAuthenticated += OnAuthenticated, () => _session.OnAuthenticated -= OnAuthenticated);
  }

  private void Tell(IPacket news, bool isQuiet) {
    if (!_told.TryGetValue(news.GetType(), out var happens)) return;
    if (!isQuiet) SoundManager.Instance?.Hear(news);
    Commander.Around(news, () => happens(news));
  }

  // On the board -----------------------------------------------------------------------------------------------------------------------

  /// <summary>Something happens on the board: it's told there, and the camera goes along.</summary>
  private void Happen(IPacket news) {
    HearFight(news);
    _story.Tell(news);
    switch (news) {
      case TroopMovedPacket move:
        LookAt(move.PlayerId, move.To);
        Selection.Follow(move.From, move.To);
        break;
      case CombatPacket blow:
        LookAt(blow.PlayerId, blow.Target);
        Selection.Follow(blow.From, blow.AttackerKilled ? null : blow.AttackerPosition);
        break;
      case TroopTrainedPacket recruit: LookAt(recruit.PlayerId, recruit.Position); break;
      case BuildingBuiltPacket building: LookAt(building.PlayerId, building.Position); break;
      case CityCapturedPacket city: LookAt(city.PlayerId, city.Position); break;
      case TileActionAppliedPacket action: LookAt(action.PlayerId, action.Position); break;
    }
    Refresh();
    if (news is CityRewardChosenPacket gift && gift.PlayerId == Me) OfferGifts(gift.Position);
  }

  /// <summary>Follows what the others do, unless the player is looking at something else.</summary>
  private void LookAt(uint who, Vector2I tile) {
    if (Settings.Instance is { Follow: false } || State.IsMyTurn || who == Me || !State.IsTileExplored(tile)) return;
    if (_lookedAroundAt == 0 || Time.GetTicksMsec() - _lookedAroundAt >= LOOKING_AROUND_MS) Camera.FocusOnTile(tile, instant: false);
  }

  /// <summary>Fights that the player is in decide when the music changes.</summary>
  private void HearFight(IPacket news) {
    var weight = news switch {
      CombatPacket blow when blow.PlayerId == Me || (State.IsInside(blow.Target) && State.Troops[blow.Target].Player == Me) => 1,
      CityCapturedPacket city when State.GetCityAt(city.Position) is { Owner: not 0 and var loser } && (loser == (int)Me || city.PlayerId == Me) => 3,
      _ => 0,
    };
    if (weight == 0) return;
    _drums.Fight(weight);
    if (_drums.War) MusicPlayer.Instance?.Play(Mood.War);
  }

  /// <summary>
  /// Lets the player choose between the gifts of a city that has grown, once what made it grow has been seen. When that
  /// one has nothing left to give, it is the turn of another.
  /// </summary>
  private void OfferGifts(Vector2I first) => GetTree().CreateTimer(GIFT_DELAY).Timeout += () => {
    if (!IsInstanceValid(this) || !IsInsideTree() || !State.IsMyTurn || Hud.IsModalOpen) return;
    // The order that is on its way may be the choice of this very gift.
    if (Commander.IsBusy) OfferGifts(first);
    else if (State.FindGifts(first) is { } city) Hud.ShowCityRewardModal(city, State.CityNameAt(city), State.GetCityAt(city)!.Value.PendingRewardLevel);
  };

  private void OnTurnStarted(TurnStartedPacket turn) {
    _story.Tell(turn);
    // Whoever has run out of time can't do anything more.
    if (!State.IsMyTurn) Commander.Forget();
    Selection.Pick(null);
    Hud.CloseCityRewardModal();
    Refresh();
    var isMine = turn.PlayerId == Me;
    Rulebook.Tell(isMine ? "It's your turn" : "");
    if (!isMine) {
      Hud.AddActivity($"Turn {turn.Turn}: {People.NameOf(State, turn.PlayerId)}'s turn", State.ColorOf(turn.PlayerId));
      if (!Past.IsGoingOn) Couch.PassOn();
      return;
    }
    _drums.NewTurn();
    if (!_drums.War) MusicPlayer.Instance?.Play(Mood.Match);
    Hud.ShowTurnBanner("Your turn", State.MaxTurns > 0 ? $"Turn {turn.Turn} of {State.MaxTurns}" : $"Turn {turn.Turn}", UiTheme.Success);
    DisplayServer.WindowRequestAttention();
    Hud.AddActivity($"Turn {turn.Turn}: your turn", UiTheme.Success);
    // Gifts put off until later, or won while the others were playing.
    OfferGifts(State.FindMyCapital() ?? Vector2I.Zero);
  }

  /// <summary>How everything is, because somebody has asked, or because the line was gone.</summary>
  private void OnState(GameStatePacket now) {
    if (now.Result != GameActionResult.Ok) {
      Hud.ShowToast(TechCatalog.ActionResultMessage(now.Result), UiTheme.Danger);
      return;
    }
    // Everything about the match starts over, in the eyes of who is there now. The lid stays until it's ready.
    if (IsPassing) {
      _session.JustSatDown = true;
      this.GoTo(Scenes.MATCH);
    }
    else if (State.GameId != 0 && _session.Match.TakeMissed(now) is { } missed && !now.Over) CatchUp(missed, now);
    else {
      Show(now);
      Commander.EndTheTurnAfterAll();
    }
  }

  /// <summary>Opens a match where the player left it, and goes on from there.</summary>
  private void CatchUp(MissedNews missed, GameStatePacket now) {
    Show(missed.Then!);
    Past.Begin([.. missed.News, now], isLive: _session.Match.Clock is { TimerMode: 0 });
    Refresh();
  }

  private void BackToThePresent() {
    Refresh();
    Commander.EndTheTurnAfterAll();
    if (State.IsMyTurn && State.FindMyCapital() is { } home) OfferGifts(home);
    Couch.PassOn();
  }

  /// <summary>The player has been at the workbench: nobody likes to wait for their own crest. The paint of a match stays the one it began with.</summary>
  private void OnPainted() {
    if (State.MyPlayer is not { } me || me.AccountId != _session.PlayerId || me.Kit == MySet.Kit) return;
    me.Kit = MySet.Kit;
    Board.RenderFull(State);
    Refresh();
  }

  /// <summary>Somebody has painted the sign of a city again.</summary>
  internal void OnCityRenamed(CityRenamedPacket city) {
    if (!State.IsInside(city.Position)) return;
    if (city.Result != GameActionResult.Ok) {
      Hud.ShowToast(TechCatalog.ActionResultMessage(city.Result), UiTheme.Danger);
      return;
    }
    var before = State.CityNameAt(city.Position);
    State.NameCity(city.Position, city.Name);
    Board.RefreshTiles(State, [State.Grid.GridPositionToIndex(city.Position)]);
    var who = city.PlayerId == Me ? "You call" : $"{People.NameOf(State, city.PlayerId)} calls";
    Hud.AddActivity($"{who} {before} {State.CityNameAt(city.Position)} now", State.ColorOf(city.PlayerId));
    Refresh();
  }

  // The end ----------------------------------------------------------------------------------------------------------------------------

  internal void OnGameOver(GameOverPacket end) {
    State.ApplyGameOver(end);
    Rulebook.Tell("The match is over");
    // The answer is there before the results are.
    _session.RequestEnding(end.GameId);
    var hasWon = end.Winner != 0 && (end.Winner == Me || State.AreTeammates(Me, end.Winner));
    MusicPlayer.Instance?.Play(hasWon ? Mood.Victory : Mood.Defeat);
    // Who plays without music still hears how it ended.
    if (Settings.Instance is { Music: <= 0f }) {
      if (hasWon) SoundManager.Instance?.PlayVictory();
      else SoundManager.Instance?.PlayDefeat();
    }
    _clock.Stop();
    ShowClock();
    Select(null);
    // Whoever has lost falls, whoever has won hops: everybody can look at the board before the results cover it.
    var seconds = Board.Celebrate(State, end.Winner);
    if (seconds <= 0f) {
      ShowResults();
      return;
    }
    Hud.ClearTheView();
    Camera.StepBack(0.12f, 0.05f, BoardRenderer.HomeOf(State, end.Winner) ?? State.FindMyCapital() ?? Vector2I.Zero);
    Finale.Begin(seconds);
  }

  private void ShowResults() {
    Hud.ShowGameOver(State);
    if (_isTodaysEnd || _session.Chronicle.Daily is not { } today || today.GameId != State.GameId) return;
    _isTodaysEnd = true;
    Hud.Ending.Tell(today, _session.AtHome);
    _session.RequestDaily();
  }

  // The others -------------------------------------------------------------------------------------------------------------------------

  private void OnChat(ChatMessagePacket message) {
    var player = State.Players.FirstOrDefault(one => one.AccountId == message.SenderId) ?? State.GetPlayer(message.SenderId);
    if (player is { IsBot: true } && Settings.Instance is { BotsTalk: false }) return;
    var name = player != null ? People.NameOf(player) : message.SenderName is { Length: > 0 } known ? known : "Player";
    Hud.AddChatMessage(name, message.Text, player != null ? State.ColorOf(player.PlayerId) : UiTheme.Sea, player);
  }

  private void OnReaction(ReactionPacket thrown) {
    if (State.GetPlayer(thrown.PlayerId) is not { } player || (player.IsBot && Settings.Instance is { BotsTalk: false })) return;
    Hud.ShowReaction(player, thrown.Reaction);
  }

  /// <summary>Somebody at the table has an idea: the piece it's about comes up, and the place where it should go is marked.</summary>
  private void OnAdvice(AdvicePacket idea) {
    if (!State.IsMyTurn || State.GetPlayer(idea.Adviser) is not { } adviser) return;
    Hud.ShowAdvice(adviser, WordsOfAdvice.For(State, idea));
    if (idea.Advice is Advice.EndTurn or Advice.Research or Advice.Diplomacy || !State.IsInside(idea.From) || !State.IsInside(idea.To)) return;
    var isAboutUnit = State.Troops[idea.From].IsValid() && idea.Advice is not (Advice.Train or Advice.Build or Advice.Reward);
    if (Selection.Tile != idea.From || Selection.IsGround == isAboutUnit) Select(idea.From, isGround: !isAboutUnit);
    _pointer.HoldOrders(Pointer.AFTER_ADVICE_MS);
    Camera.FocusOnTile(idea.To, instant: false);
    Board.SpawnMapPing(idea.To, State.ColorOf(adviser.PlayerId), 0);
  }

  private void OnPing(MapPingPacket ping) {
    if (!State.IsInside(ping.Tile)) return;
    var player = State.GetPlayer(ping.SenderId) ?? State.Players.FirstOrDefault(one => one.AccountId == ping.SenderId);
    var color = State.ColorOf(player?.PlayerId ?? ping.SenderId);
    Board.SpawnMapPing(ping.Tile, color, ping.PingKind);
    SoundManager.Instance?.PlaySelect();
    Hud.AddActivity($"{People.NameOf(player?.Name, player?.PlayerId ?? ping.SenderId)} pinged ({ping.Tile.X}, {ping.Tile.Y})", color);
  }

  /// <summary>There are other matches in the world.</summary>
  internal void OnCalled(YourTurnPacket call) {
    SoundManager.Instance?.PlayYourTurn();
    if (!DisplayServer.WindowIsFocused()) DisplayServer.WindowRequestAttention();
    var words = Calls.Of(call, _session.AccountName);
    Rulebook.Tell(words);
    Hud.ShowToast(words, UiTheme.Success);
    Hud.AddActivity(words, UiTheme.Success);
  }

  /// <summary>Somebody else has begun a match that the player was waiting for. This one goes on.</summary>
  private void OnAnotherMatchStarted(GameStartedPacket started) {
    if (started.LobbyId == State.GameId || _session.Lobbies.FirstOrDefault(table => table.Id == started.LobbyId) is not { } table) return;
    SoundManager.Instance?.PlaySelect();
    Hud.ShowToast($"{table.Name} has started", UiTheme.Sea);
    Hud.AddActivity($"{table.Name} has started", UiTheme.Sea);
  }

  // The line ---------------------------------------------------------------------------------------------------------------------------

  private void OnDisconnected() {
    // Nobody is trying again: whoever comes to the door hears why.
    if (_session.IsElsewhere || _session.Incompatible) {
      this.GoTo(Scenes.START);
      return;
    }
    Commander.LoseTheLine();
    _clock.Stop();
    ShowClock();
    Hud.ShowToast("The connection is gone. Trying again...", UiTheme.Danger);
  }

  private void OnAuthenticated(bool isIn) {
    // Without a password nobody gets in any more, and here nobody asks for it.
    if (!isIn && !_session.AuthenticationRetryable) this.GoTo(Scenes.START);
    if (!isIn || State.GameId == 0) return;
    Hud.ShowToast("Back at the table", UiTheme.Sea);
    // The server has seen the owner of the computer come in, but it may be a friend who was sitting there.
    if (State.IsSpectator) _session.SpectateGame(State.GameId);
    else if (Couch.IsShared && !State.Over && Me != 0) _session.SitDown(State.GameId, Me);
    else _session.OpenGame(State.GameId);
  }
}
