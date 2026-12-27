namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// A match: what the server says goes to the board and to whatever is written around it, and what the player does goes back. Everything that takes more
/// than passing it on is a part of its own, see <c>src/Match</c>.
/// </summary>
public partial class MatchScreen : Node3D {
  private const int REPLAY_LAYER = 20;
  /// <summary>Whoever has just moved the camera wants to look at something else than the others do.</summary>
  private const ulong LOOKING_AROUND_MS = 2500;
  /// <summary>Seconds in which everybody can see what made a city grow.</summary>
  private const double GIFT_DELAY = 0.7;

  private readonly Session _session = Session.Current;
  private readonly Ears _ears = new(Session.Current.News);
  private readonly WarDrums _drums = new();
  private readonly MatchClock _clock = new();
  private readonly MatchStory _story;
  private readonly Pointer _pointer;
  private readonly Photographer _photographer = new();
  private readonly ReplayOverlay _replay = new() { Name = "ReplayOverlay" };

  private bool _hasLookedAround;
  private ulong _lookedAroundAt;
  /// <summary>Whether the match of the day has just ended here.</summary>
  private bool _isTodaysEnd;

  /// <summary>Whether somebody else at this computer is sitting down: what comes next is for them.</summary>
  internal bool IsPassing { get; set; }
  internal ClientGameState State { get; } = new();
  internal BoardRenderer Board { get; } = new() { Name = "BoardRenderer" };
  internal IsometricCamera Camera { get; } = new() { Name = "IsometricCamera" };
  internal GameHud Hud { get; } = new() { Name = "GameHud" };
  internal Selection Selection { get; }
  internal Retelling Past { get; }
  internal Commander Commander { get; }
  internal Couch Couch { get; }
  internal Finale Finale { get; } = new() { Name = "Finale" };

  private uint Me => State.MyPlayerId;

  public MatchScreen() {
    Camera.Board = Board;
    _story = new MatchStory(State, Board);
    _pointer = new Pointer(Camera, Hud);
    Selection = new Selection(State);
    Past = new Retelling(_session.Match, Tell);
    Commander = new Commander(State, Past);
    Couch = new Couch(State);
  }

  public override void _Ready() {
    var overlay = new CanvasLayer { Name = "ReplayLayer", Layer = REPLAY_LAYER };
    overlay.Cover(_replay);
    foreach (var part in (Node[])[Board, Camera, Hud, overlay, Finale]) AddChild(part);
    ConnectTheBoard();
    ConnectTheHud();
    Listen();
    SoundManager.Instance?.Listen(_session);
    MusicPlayer.Instance?.Welcome((_session.Match.State?.Players ?? []).OrderByDescending(player => player.AccountId == _session.PlayerId).Select(player => (TribeType)player.Tribe));
    MusicPlayer.Instance?.Play(Mood.Match);
    foreach (var layer in (Node[])[Couch, _photographer]) AddChild(layer);

    if (_session.Match.State is not { Result: GameActionResult.Ok } match) {
      this.GoTo(Scenes.LOBBY);
      return;
    }
    // It starts from where the player left it, if something has happened since.
    if (_session.Match.TakeMissed(match) is { } missed && !match.Over) CatchUp(missed, match);
    else Show(match);
    Couch.Uncover(match);
    if (_session.Match.Clock is { } clock && clock.GameId == match.GameId) _clock.Set(clock);
    ShowClock();
  }

  public override void _ExitTree() {
    base._ExitTree();
    _ears.Dispose();
    SoundManager.Instance?.StopListening();
  }

  public override void _Process(double delta) {
    // Nobody is looking yet.
    if (!Couch.IsCovered) Past.Tick(delta);
    _pointer.Uncover(Selection.Tile);
    Hud.Turn.Line = Commander.Watch();
    ShowClock();
  }

  private void ShowClock() {
    if (_clock.Look(State) is { } now) Hud.UpdateClock(now.Mode, now.Left, now.IsRunning, now.IsOverdue);
  }

  // Everything that belongs to the match ---------------------------------------------------------------------------------------------

  private void ConnectTheBoard() {
    _story.OnShake += Camera.Shake;
    _story.Listen();
    _story.OnGifts += OfferGifts;
    _story.OnNews += (news, accent, isLoud) => {
      if (isLoud) Hud.ShowToast(news, accent);
      Hud.AddActivity(news, accent);
    };
    Camera.OnTileClicked += HandleTileClicked;
    Camera.OnTileHovered += HandleTileHovered;
    Camera.Grip.Lost += _pointer.StopWaiting;
    // The notebook and the old map on the table are the ones of the interface.
    Board.Things.NotebookTouched += Hud.ToggleActivity;
    Board.Things.MapTouched += Hud.ToggleMinimap;
    Board.Things.MusicTouched += Hud.OpenRecords;
    Hud.OnActivityShown += Board.Things.ShowNotebook;
    _replay.OnToggled += isOpen => {
      Board.Visible = Hud.Visible = !isOpen;
      Board.ShowLabels(!isOpen);
      Camera.ProcessMode = isOpen ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
    };
  }

  private void ConnectTheHud() {
    Commander.Changed += Refresh;
    Commander.HasDoubts += Hud.Turn.Ask;
    Commander.Refused += reason => Hud.ShowToast(ActionWords.WhyNot(reason), UiTheme.Danger);
    Commander.Done += () => {
      // A click that had to wait for this counts now.
      if (Commander.TakeNextClick(Selection.Tile) is { } tile && !Hud.IsModalOpen) Click(tile, isAimed: true);
    };
    Past.Ended += BackToThePresent;
    Couch.Left += ReturnToLobby;
    Finale.Ended += ShowResults;

    Hud.OnEndTurnPressed += Commander.EndTurn;
    Hud.OnCapturePressed += Commander.Capture;
    Hud.OnBuildPressed += Commander.Build;
    Hud.OnTrainPressed += Commander.Train;
    Hud.OnCityRewardChosen += Commander.ChooseGift;
    Hud.OnTileActionPressed += Commander.Act;
    Hud.OnResearchPressed += Commander.Research;
    Hud.OnDiplomacyActionPressed += Commander.Negotiate;

    Hud.OnSkipNewsPressed += Past.Skip;
    Hud.OnHurryPressed += () => _session.Hurry(State.GameId);
    Hud.OnSkipOverduePressed += () => _session.ResolveOverdueTurn(State.GameId, State.Turn, State.CurrentPlayerId, false);
    Hud.OnKickOverdueConfirmed += () => _session.ResolveOverdueTurn(State.GameId, State.Turn, State.CurrentPlayerId, true);
    Hud.OnResignConfirmed += () => _session.ResignGame(State.GameId);
    Hud.OnWatchReplayPressed += () => _session.RequestMatchReplay(State.GameId);
    Hud.OnCityNamed += (city, name) => _session.RenameCity(State.GameId, city, name);
    Hud.OnReactionThrown += reaction => _session.Throw(State.GameId, reaction);
    Hud.OnChatSubmitted += text => _session.SendChatMessage(State.GameId, text);
    Hud.OnAdviceAsked += AskAdvice;

    Hud.OnBackToLobbyPressed += ReturnToLobby;
    Hud.OnLeaveSpectatePressed += ReturnToLobby;
    Hud.OnRematchPressed += () => {
      _session.RememberTable(State);
      _session.WantsRematch = true;
      ReturnToLobby();
    };
    Hud.OnShareResultPressed += ShareResult;
    Hud.OnPicturePressed += TakePicture;

    Hud.OnLayerToggled += () => {
      Selection.TurnOver();
      Refresh();
    };
    Hud.OnTilePicked += (tile, isGround) => {
      Select(tile, isGround);
      Camera.FocusOnTile(tile, instant: false);
    };
    Hud.OnMinimapJump += tile => Camera.FocusOnTile(tile, instant: false);
    Hud.OnFocusCapitalPressed += FocusCapital;
    Hud.OnNextUnitPressed += SelectNextUnit;
  }

  /// <summary>Shows the match as it is now, all of it at once.</summary>
  internal void Show(GameStatePacket packet) {
    if (State.Reload(packet, _session.PlayerId) is { } changed) {
      if (changed.Count > 0) Board.RefreshTiles(State, changed);
    }
    else {
      Camera.ConfigureBounds(State.WorldSize);
      Board.RenderFull(State);
    }
    if (!_hasLookedAround) LookAtTheTable();
    Hud.IsShared = Couch.IsShared;
    Hud.IsToday = _session.Chronicle.Daily is { } daily && daily.GameId == State.GameId;
    Refresh();
    if (!State.Over) return;
    _clock.Stop();
    ShowClock();
    _session.RequestEnding(State.GameId);
    if (!Finale.IsGoingOn) ShowResults();
  }

  /// <summary>A match begins with a look at the whole table.</summary>
  private void LookAtTheTable() {
    _hasLookedAround = true;
    var home = State.FindMyCapital() ?? new Vector2I((int)(State.WorldSize / 2), (int)(State.WorldSize / 2));
    if (State.Turn > 1 || State.Over) {
      Camera.FocusOnTile(home, instant: true);
      return;
    }
    Camera.LeanIn(home);
    if (State.House != HouseRules.None) Hud.ShowToast($"House rules: {string.Join(", ", HouseCards.NamesOf(State.House))}", UiTheme.Brass);
  }

  /// <summary>Shows everything that depends on what is selected, and on what can be done.</summary>
  private void Refresh() {
    Selection.Refresh(State.IsMyTurn && !Commander.IsUnderWay(Selection.Tile) && !Commander.IsEnding);
    if (Hud.OfferingCity is { } generous && !State.HasGifts(generous)) Hud.CloseCityRewardModal();
    Board.Markers.Show(State, Selection.Tile, Selection.Reach, Selection.Targets, Selection.City, Selection.Threat);
    Board.Markers.ShowOrders(State, [.. Commander.Marches]);
    var attack = Selection.Attack;
    Board.Markers.Preview(State, attack);
    (Hud.Turn.UnitsUnderWay, Hud.Turn.IsEnding, Hud.Turn.IsCatchingUp) = (Commander.UnitsUnderWay, Commander.IsEnding, Past.IsGoingOn);
    Hud.RefreshState(State, Selection.Tile, Selection.Hovered, attack, Selection.Reach, Selection.IsGround);
  }

  // The player -------------------------------------------------------------------------------------------------------------------------

  private bool IsBoardCovered => Hud.IsModalOpen || _replay.Visible || State.GameId == 0;

  public override void _Input(InputEvent @event) {
    // Whoever has seen enough goes on to the results.
    if (Finale.IsGoingOn) {
      if (@event is not (InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventKey { Pressed: true, Echo: false })) return;
      Finale.Skip();
      GetViewport().SetInputAsHandled();
    }
    else if (!Hud.IsModalOpen && !_replay.Visible && LooksAround(@event)) _lookedAroundAt = Time.GetTicksMsec();
  }

  private bool LooksAround(InputEvent @event) => @event is InputEventMouseMotion { ButtonMask: not 0 } or InputEventPanGesture
    || (@event is InputEventKey { Pressed: true, Keycode: Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right } && !IsWriting);

  private bool IsWriting => GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit;

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is InputEventKey { Pressed: true, Echo: false } key && !IsWriting && Press(key)) GetViewport().SetInputAsHandled();
  }

  /// <returns>Whether that key was for the match.</returns>
  private bool Press(InputEventKey key) {
    var (isEscape, meant) = (key.Keycode == Key.Escape, Shortcuts.Meant(key));
    if (Past.IsGoingOn && (isEscape || key.Keycode is Key.Space or Key.Enter or Key.KpEnter || meant is Shortcut.NextUnit or Shortcut.EndTurn)) Past.Skip();
    else if (_replay.Visible) {
      if (!isEscape) return false;
      _replay.Close();
    }
    else if (Hud.IsModalOpen) {
      if (!isEscape) return false;
      Hud.CloseCityRewardModal();
    }
    else if (Act(meant)) return true;
    // Many are used to these from other games. Whoever has given them something else to do means that.
    else if (key.Keycode is Key.Tab or Key.N && meant == null) SelectNextUnit();
    else if (isEscape) GoBack();
    else return false;
    return true;
  }

  /// <summary>Closes what was opened last, and at the end opens the menu.</summary>
  private void GoBack() {
    if (Hud.CloseSidePanel()) return;
    if (Selection.Tile != null) Select(null);
    else Hud.ToggleMenu();
  }

  /// <summary>Does what a key is for. Returns whether it's something for the match.</summary>
  private bool Act(Shortcut? shortcut) {
    switch (shortcut) {
      case Shortcut.Technologies: Hud.ToggleTechTree(State); break;
      case Shortcut.Capital: FocusCapital(); break;
      case Shortcut.Map: Hud.ToggleMinimap(); break;
      case Shortcut.Picture: TakePicture(); break;
      case Shortcut.Advice: if (Hud.CanAskAdvice) AskAdvice(); break;
      case Shortcut.Token: Hud.ToggleReactions(); break;
      case Shortcut.NextUnit: SelectNextUnit(); break;
      case Shortcut.EndTurn: Hud.Turn.Press(); break;
      default: return false;
    }
    return true;
  }

  internal void HandleTileClicked(Vector2I tile) {
    if (IsBoardCovered || !State.IsInside(tile)) return;
    if (!State.IsSpectator && Input.IsKeyPressed(Key.Alt)) {
      if (State.IsTileExplored(tile)) _session.SendMapPing(State.GameId, tile);
      return;
    }

    // A finger that comes down twice has given one order.
    if (Camera.Grip.IsSameClick) return;
    if (Selection.Tile is { } busy && Commander.IsUnderWay(busy) && !IsMine(tile)) {
      // That is about what the unit does next, from wherever it will be then.
      if (_pointer.CanAim) Commander.KeepNextClick(busy, tile);
      return;
    }
    Click(tile, _pointer.CanAim);
  }

  private bool IsMine(Vector2I tile) => (State.Troops[tile] is var unit && unit.IsValid() && unit.Player == Me && !Commander.IsUnderWay(tile)) || State.GetCityAt(tile)?.Owner == (int)Me;

  /// <param name="tile">What has been clicked.</param>
  /// <param name="isAimed">Whether somebody could see what is there: only then it can be an order.</param>
  private void Click(Vector2I tile, bool isAimed) {
    if (Selection.Tile is { } from && State.IsMyTurn) {
      var isStep = Selection.Reach.Contains(tile);
      if (isStep || Selection.CanHit(tile)) {
        if (!isAimed) return;
        Camera.Grip.CountClick();
        if (isStep) Commander.Move(from, tile);
        else Commander.Attack(from, tile);
        return;
      }
    }

    // The first click is for the unit, the second for what is below it, the third puts everything back.
    if (Selection.Tile != tile) Select(tile);
    else if (!Selection.IsGround && State.IsTileExplored(tile) && State.Troops[tile].IsValid()) Select(tile, isGround: true);
    else Select(null);
    if (Selection.Tile is { } picked) _pointer.WaitForAnotherClick(picked);
  }

  private void HandleTileHovered(Vector2I? tile) {
    var isCovered = IsBoardCovered;
    if (isCovered) Board.Markers.Preview(State, null);
    var hovered = !isCovered && tile is { } at && State.IsInside(at) ? tile : null;
    if (!Selection.Point(hovered)) return;
    Board.Markers.Hover(hovered);
    if (isCovered) return;
    var attack = Selection.Attack;
    Board.Markers.Preview(State, attack);
    Hud.RefreshHover(State, Selection.Tile, hovered, attack, Selection.Reach);
  }

  internal void Select(Vector2I? tile, bool isGround = false) {
    if (tile != null && (tile != Selection.Tile || isGround != Selection.IsGround)) SoundManager.Instance?.PlaySelect();
    if (tile != Selection.Tile) Camera.Grip.LetGo();
    Selection.Pick(tile, isGround);
    Refresh();
  }

  private void SelectNextUnit() {
    if (!State.IsMyTurn) return;
    if (State.FindNextUnactedUnit(Selection.Tile, unit => !Commander.IsUnderWay(unit)) is not { } next) {
      Hud.ShowToast("All units have acted this turn!", UiTheme.Success);
      return;
    }
    Select(next);
    _pointer.HoldOrders(Pointer.AFTER_KEY_MS);
    Camera.FocusOnTile(next, instant: false);
  }

  private void FocusCapital() {
    if (State.FindMyCapital() is { } capital) Camera.FocusOnTile(capital, instant: false);
  }

  private void AskAdvice() {
    if (State.IsMyTurn && !Past.IsGoingOn) _session.AskAdvice(State.GameId);
  }

  private void ReturnToLobby() {
    if (State.GameId != 0) {
      if (State.IsSpectator) _session.StopSpectate(State.GameId);
      else _session.CloseGame(State.GameId);
    }
    _session.Match.Clear();
    _session.SitBack();
    this.GoTo(Scenes.LOBBY);
  }

  private async void ShareResult() {
    if (_photographer.IsBusy || Hud.Ending.Result is not { } result) return;
    var shared = await _photographer.ShareAsync(result);
    if (shared == Shared.Nothing || !IsInstanceValid(this) || !IsInsideTree()) return;
    Hud.ShowToast(shared switch {
      Shared.Picture => "Now paste it wherever you like",
      Shared.WordsAndFile => "Only the words can be pasted here: the picture is with the others of this computer",
      _ => "Only the words can be pasted here",
    }, UiTheme.BrassLight);
  }

  private async void TakePicture() {
    // What somebody else can't see must not end up in a picture either.
    if (_photographer.IsBusy || Couch.IsCovered || State.GameId == 0) return;
    var name = _session.MyGames.FirstOrDefault(game => game.GameId == State.GameId)?.Name is { Length: > 0 } known ? known : "OpenPolytopia";
    var isKept = await _photographer.TakeAsync(Hud, name, $"Turn {State.Turn}, {TableClock.Now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}");
    if (isKept == null || !IsInstanceValid(this) || !IsInsideTree()) return;
    if (isKept == true) Hud.AddActivity("The picture is with the others of this computer", UiTheme.Sea);
    else Hud.ShowToast("There is no place for this picture", UiTheme.Danger);
  }
}
