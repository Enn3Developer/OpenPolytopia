namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The interface of a match. Only what is needed every turn stays on the screen: the coins, whose turn it is and the token that ends it.
/// Everything else shows up when a tile is selected or when it is asked for, one thing at a time.
/// <para>Every part looks after itself. This puts them in their places, tells them how the match is, and passes on what the player wants.</para>
/// </summary>
public partial class GameHud : CanvasLayer, IReader {
  private const int ABOVE_THE_BOARD = 10;
  private const float SIDE_TOP = 94f, BANNER_TOP = 170f, BANNER_HEIGHT = 150f, TOASTS_TOP = 98f, TOASTS_HEIGHT = 50f;

  private readonly StepNotes _notes;
  private readonly SidePanels _side;
  private readonly ReactionBox _reactions = new();
  private readonly Scoreboard _players = new();
  private readonly MonumentsPanel _monuments = new();
  private readonly ChatPanel _chat = new();
  private readonly TurnBanner _banner = new();
  private readonly Voices _voices = new();
  private readonly TechTreeOverlay _techTree = new();
  private readonly GiftWindow _gifts = new();
  private readonly SettingsWindow _settings = new();
  private readonly Question _question = new();
  private WorkbenchWindow? _workbench;

  private readonly HashSet<uint> _knownOffers = [];
  private ClientGameState? _state;
  private Vector2I? _selected;

  internal TopRow Top { get; } = new();
  internal TurnToken Turn { get; } = new();
  internal TileDesk Desk { get; } = new();
  internal MatchMenu Menu { get; }
  internal MapPanel Map { get; } = new();
  internal Diary Diary { get; } = new();
  internal Toasts Toasts { get; } = new();
  internal EndingWindow Ending { get; } = new();
  internal HoverTag Hover { get; } = new();

  /// <summary>Whether it's the match of the day.</summary>
  public bool IsToday {
    get => Ending.IsToday;
    set => Ending.IsToday = value;
  }

  /// <summary>Whether several people are playing at this computer.</summary>
  public bool IsShared {
    get => Ending.IsShared;
    set => Ending.IsShared = Turn.IsShared = value;
  }

  public bool IsModalOpen =>
    _techTree.Visible || Ending.Visible || _gifts.Visible || _settings.Shown || _workbench is { Shown: true } || _question.Asking;

  /// <summary>The city whose gifts are on the table, if any.</summary>
  public Vector2I? OfferingCity => _gifts.City;

  /// <summary>Whether the cards of the selected tile let clicks through to the board, see <see cref="TileDesk.Dozes"/>.</summary>
  public bool Dozes {
    get => Desk.Dozes;
    set => Desk.Dozes = value;
  }

  // What the player wants ----------------------------------------------------------------------------------------------

  /// <summary>The turn is over, as far as the player is concerned; and whether they are sure of it, although somebody could still do something.</summary>
  public event Action<bool>? OnEndTurnPressed;
  /// <summary>The player doesn't want to see everything that they have missed.</summary>
  public event Action? OnSkipNewsPressed;
  /// <summary>The bots can play faster, as far as the player is concerned.</summary>
  public event Action? OnHurryPressed;
  public event Action? OnNextUnitPressed;
  public event Action? OnBackToLobbyPressed, OnRematchPressed, OnWatchReplayPressed, OnLeaveSpectatePressed;
  /// <summary>Raised when somebody wants to show around how the match of the day went.</summary>
  public event Action? OnShareResultPressed;
  public event Action? OnResignConfirmed, OnSkipOverduePressed, OnKickOverdueConfirmed;
  public event Action<Vector2I>? OnCapturePressed;
  /// <summary>Asks for the other thing on the selected tile: the unit, or the ground below it.</summary>
  public event Action? OnLayerToggled;
  /// <summary>Asks for something on another tile: the unit there, or the ground.</summary>
  public event Action<Vector2I, bool>? OnTilePicked;
  public event Action<Vector2I, BuildingType>? OnBuildPressed;
  public event Action<Vector2I, TroopType>? OnTrainPressed;
  public event Action<Vector2I, TileActionKind>? OnTileActionPressed;
  /// <summary>A city gets another name, or its first one back if there is none.</summary>
  public event Action<Vector2I, string>? OnCityNamed;
  public event Action<Vector2I, uint>? OnCityRewardChosen;
  public event Action<string>? OnChatSubmitted, OnResearchPressed;
  public event Action<Reaction>? OnReactionThrown;
  public event Action? OnAdviceAsked, OnFocusCapitalPressed, OnPicturePressed;
  public event Action<Vector2I>? OnMinimapJump;
  public event Action<uint, DiplomacyAction>? OnDiplomacyActionPressed;
  /// <summary>What happened so far can be read, or can't any more.</summary>
  public event Action<bool>? OnActivityShown;

  public GameHud() {
    Layer = ABOVE_THE_BOARD;
    Menu = new MatchMenu(_players, _monuments, _chat, Map, Diary);
    _side = new SidePanels(Menu, _reactions, Map, _players, _monuments, Diary, _chat);
    _notes = new StepNotes(this) { Name = "StepNotes" };

    this.Cover(Top);
    this.Pin(Turn, Control.LayoutPreset.BottomRight);
    this.Pin(Desk, Control.LayoutPreset.BottomLeft);
    // They lie on what is always on the screen, and below whatever opens over it.
    this.Cover(_notes);
    this.Pin(_side, Control.LayoutPreset.TopRight, SIDE_TOP);
    this.Hang(_banner, BANNER_TOP, BANNER_HEIGHT);
    this.Hang(Toasts, TOASTS_TOP, TOASTS_HEIGHT);
    Top.Pin(_voices, Control.LayoutPreset.TopLeft, Voices.TOP);
    foreach (var window in (Control[])[_techTree, _gifts, Ending, _settings, _question]) this.Cover(window);
    AddChild(Hover);
    WireTheTable();
    WireThePanels();
    WireTheWindows();
  }

  private void WireTheTable() {
    Top.SkipPressed += () => OnSkipOverduePressed?.Invoke();
    Top.KickPressed += () => _question.Ask("Kick player", "Remove the player who ran out of time from this match?", "Kick", () => OnKickOverdueConfirmed?.Invoke());
    Top.TechnologiesPressed += () => { if (_state != null) ToggleTechTree(_state); };
    Top.MenuPressed += () => _side.Toggle(Menu);
    Top.ReactionsPressed += ToggleReactions;

    Turn.Ended += isSure => OnEndTurnPressed?.Invoke(isSure);
    Turn.NewsSkipped += () => OnSkipNewsPressed?.Invoke();
    Turn.BotsHurried += () => OnHurryPressed?.Invoke();
    Turn.NextUnitAsked += () => OnNextUnitPressed?.Invoke();
    Turn.Left += () => OnLeaveSpectatePressed?.Invoke();

    Desk.Card.LayerToggled += () => OnLayerToggled?.Invoke();
    Desk.Card.TilePicked += (pos, ground) => OnTilePicked?.Invoke(pos, ground);
    Desk.Card.RenamePressed += AskCityName;
    Desk.CapturePressed += pos => OnCapturePressed?.Invoke(pos);
    Desk.BuildPressed += (pos, building) => OnBuildPressed?.Invoke(pos, building);
    Desk.TrainPressed += (pos, troop) => OnTrainPressed?.Invoke(pos, troop);
    Desk.ActionPressed += Act;
    Desk.GiftsPressed += ShowCityRewardModal;
  }

  private void WireThePanels() {
    _side.Changed += Menu.Mark;
    _players.Said += (player, action) => {
      if (action == DiplomacyAction.BreakPeace) AskBreakPeace(player);
      else OnDiplomacyActionPressed?.Invoke(player, action);
    };
    Map.TilePicked += tile => OnMinimapJump?.Invoke(tile);
    Diary.VisibilityChanged += () => OnActivityShown?.Invoke(Diary.Visible);
    _chat.Submitted += words => OnChatSubmitted?.Invoke(words);
    _chat.UnreadChanged += count => {
      Menu.CountUnread(_chat, count);
      Top.CountUnread(count);
    };
    _voices.Pressed += () => _side.Open(_chat);
    _reactions.Thrown += reaction => OnReactionThrown?.Invoke(reaction);
    _reactions.AdviceAsked += () => OnAdviceAsked?.Invoke();
    Menu.CapitalPressed += () => OnFocusCapitalPressed?.Invoke();
    Menu.PicturePressed += () => OnPicturePressed?.Invoke();
    Menu.RulebookPressed += () => Rulebook.Instance?.Open();
    Menu.WorkbenchPressed += OpenWorkbench;
    Menu.SettingsPressed += _settings.Open;
    Menu.LobbyPressed += () => OnBackToLobbyPressed?.Invoke();
    Menu.ResignPressed += () => _question.Ask("Resign", "You will be eliminated from this match right away.", "Resign", () => OnResignConfirmed?.Invoke());
  }

  private void WireTheWindows() {
    _techTree.OnResearchRequested += techId => OnResearchPressed?.Invoke(techId);
    _techTree.VisibilityChanged += () => Top.Visible = !_techTree.Visible;
    _gifts.Chosen += (city, choice) => OnCityRewardChosen?.Invoke(city, choice);
    Ending.RematchPressed += () => OnRematchPressed?.Invoke();
    Ending.SharePressed += () => OnShareResultPressed?.Invoke();
    Ending.ReplayPressed += () => OnWatchReplayPressed?.Invoke();
    Ending.LobbyPressed += () => OnBackToLobbyPressed?.Invoke();
  }

  public override void _Ready() => Rulebook.Instance?.Welcome(this);

  public override void _Process(double delta) => Hover.IsCovered = IsModalOpen;

  // How the match is ------------------------------------------------------------------------------------------------------

  public void RefreshState(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile = null,
    AttackTargetInfo? hoveredAttack = null,
    HashSet<Vector2I>? reachableTiles = null,
    bool ground = false) {
    ArgumentNullException.ThrowIfNull(state);
    // The first time the cards of the technologies are filled in too, so that their pictures are ready when needed.
    if (_techTree.Visible || _state == null) _techTree.Refresh(state);
    (_state, _selected) = (state, selectedTile);

    AnnouncePeaceOffers(state);
    Top.Refresh(state);
    Menu.IsForPlayers = !state.IsSpectator;
    Desk.Refresh(state, selectedTile, ground);
    Hover.Point(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);
    Turn.Refresh(state);
    _side.Refresh(state, selectedTile);
    _notes.Look(state, selectedTile, ground);
  }

  public void RefreshHover(ClientGameState state, Vector2I? selectedTile, Vector2I? hoveredTile, AttackTargetInfo? hoveredAttack, HashSet<Vector2I>? reachableTiles = null) {
    ArgumentNullException.ThrowIfNull(state);
    _state = state;
    Hover.Point(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);
  }

  public void UpdateClock(uint timerMode, long remainingMs, bool hasClock, bool canResolveOverdue) => Top.ShowClock(timerMode, remainingMs, hasClock, canResolveOverdue);

  private void AnnouncePeaceOffers(ClientGameState state) {
    if (state.IsSpectator || state.MyPlayer is not { } me) {
      _knownOffers.Clear();
      return;
    }
    _knownOffers.RemoveWhere(id => !me.PendingPeaceFrom.Contains(id));
    foreach (var id in me.PendingPeaceFrom) {
      if (!_knownOffers.Add(id)) continue;
      var message = $"{People.NameOf(state.GetPlayer(id))} offered you Peace! Open Players to respond.";
      ShowToast(message, UiTheme.Success);
      AddActivity(message, UiTheme.Success);
    }
  }

  // Messages --------------------------------------------------------------------------------------------------------------

  public void ShowToast(string message, Color? accent = null) => Toasts.Say(message, accent ?? UiTheme.Sea);
  public void ShowTurnBanner(string title, string subtitle, Color accent) => _banner.Announce(title, subtitle, accent);
  public void AddActivity(string message, Color? accent = null) => Diary.Add(message, accent ?? UiTheme.Sea);

  /// <param name="sender">The name of who has written it.</param>
  /// <param name="text">What it says.</param>
  /// <param name="color">The color of the name.</param>
  /// <param name="player">Whose head goes next to it, if they are playing.</param>
  public void AddChatMessage(string sender, string text, Color color, GamePlayerData? player = null) {
    _chat.Add(sender, text, color, isNews: player is not { IsBot: true });
    if (_chat.Visible) return;
    if (player != null) _voices.Say(player, text);
    else ShowToast($"{sender}: {text}", color);
  }

  /// <summary>What a bot has to say to who has asked: it speaks even when bots have to be quiet.</summary>
  public void ShowAdvice(GamePlayerData adviser, string words) => _voices.Say(adviser, words);

  /// <summary>Somebody has thrown a token on their coaster.</summary>
  public void ShowReaction(GamePlayerData player, Reaction reaction) {
    if (ReactionBox.TokenOf(reaction) is { } token) _voices.Throw(player, token);
  }

  /// <summary>
  /// Whether some bot could help without being unfair to somebody: it has to be the player's turn, with no other people in the
  /// match, or only the ones around this computer. The match of the day is for one's own head.
  /// </summary>
  public bool CanAskAdvice =>
    _state is { IsMyTurn: true } state && !IsToday && state.Players.Any(p => p is { IsBot: true, Alive: true }) &&
    (IsShared || state.Players.All(p => p.IsBot || !p.Alive || p.PlayerId == state.MyPlayerId));

  // What opens and closes ---------------------------------------------------------------------------------------------------

  /// <summary>Closes the open side panel, if there is one.</summary>
  public bool CloseSidePanel() => _side.Close();
  public void ToggleMinimap() => ToggleWithSound(Map);
  public void ToggleMenu() => ToggleWithSound(Menu);
  /// <summary>What happened so far, for whoever opens the notebook on the table.</summary>
  public void ToggleActivity() => _side.Toggle(Diary);
  public void ToggleReactions() {
    _reactions.GivesAdvice = CanAskAdvice;
    if (_state is { IsSpectator: false }) _side.Toggle(_reactions);
  }

  private void ToggleWithSound(SidePanel panel) {
    SoundManager.Instance?.PlayClick();
    _side.Toggle(panel);
  }

  /// <summary>Somebody has touched the gramophone.</summary>
  public void OpenRecords() {
    _side.Open(null);
    _settings.OpenRecords();
  }

  /// <summary>Goes to where pieces are painted, and tables are laid. Not everybody does that in the middle of a match, so it isn't there before.</summary>
  private void OpenWorkbench() {
    _workbench ??= this.Cover(new WorkbenchWindow { IsLate = true });
    _workbench.Open(_state?.MyPlayer is { } me ? (TribeType)me.Tribe : Settings.Instance?.Tribe ?? default);
  }

  public void ToggleTechTree(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    _state = state;
    if (_techTree.Visible) _techTree.Close();
    else _techTree.Open(state);
  }

  public void ShowCityRewardModal(Vector2I cityPos, string cityName, int level) {
    if (!Ending.Visible) _gifts.Offer(_state, cityPos, cityName, level);
  }
  public void CloseCityRewardModal() => _gifts.Hide();

  /// <summary>Closes everything that covers the board, and forgets the news that nobody has had the time to read, except for the last.</summary>
  public void ClearTheView() {
    Toasts.Skip();
    _techTree.Close();
    _side.Open(null);
    _gifts.Hide();
  }

  public void ShowGameOver(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    ClearTheView();
    _state = state;
    Ending.Show(state);
  }

  /// <summary>What else there is to say about a match that is over, see <see cref="EndingWindow.Tell(EndingPacket, ulong)"/>.</summary>
  public void ShowEnding(EndingPacket ending) {
    ArgumentNullException.ThrowIfNull(ending);
    Ending.Tell(ending, _state?.GameId ?? 0);
  }

  // Questions -----------------------------------------------------------------------------------------------------------------

  /// <summary>Goes on with something, or asks first: what these two take away never comes back.</summary>
  internal void Act(Vector2I pos, TileActionOption option, string unit) {
    void Go() => OnTileActionPressed?.Invoke(pos, option.Action);
    var refund = option.StarsGained;
    switch (option.Action) {
      case TileActionKind.Disband:
        _question.Ask(option.Name, $"Your {unit} goes home for good.{(refund > 0 ? $"\nYou get {refund} coin{(refund == 1 ? "" : "s")} back." : "")}", "Disband", Go);
        break;
      case TileActionKind.DestroyBuilding:
        _question.Ask(option.Name, $"{option.Description}.", "Destroy", Go);
        break;
      default:
        Go();
        break;
    }
  }

  private void AskBreakPeace(uint playerId) =>
    _question.Ask("Break peace", "Your troops leave their territory and you cannot attack them for one turn.", "Break Peace",
      () => OnDiplomacyActionPressed?.Invoke(playerId, DiplomacyAction.BreakPeace));

  /// <summary>
  /// The mayor may call the city whatever they want. Whoever has no idea can take one of the names that people there like, or go back to the
  /// first one.
  /// </summary>
  private void AskCityName() {
    if (_state is not { } state || _selected is not { } pos || state.GetCityAt(pos) is not { Level: > 0 }) return;
    var (now, first, tile) = (state.CityNameAt(pos), state.FirstNameAt(pos), state.Grid[pos]);
    var ideas = Enumerable.Range(1, 3).Select(i => CityNames.NameFor(tile.Biome, (uint)tile.City + ((uint)i * 17u), state.GameId + (ulong)i));
    List<string> known = [.. (now == first ? ideas : ideas.Prepend(first)).Where(name => name != now && name.Length <= CityNames.LONGEST).Distinct().Take(3)];
    _question.AskName("A name for the city", "It will be on the sign, for everybody who gets there.", known, "Paint the sign",
      name => name.Length > CityNames.LONGEST ? "There isn't that much room on the sign" : null, name => {
        if (name != now) OnCityNamed?.Invoke(pos, name == first ? "" : name);
      }, now, CityNames.LONGEST);
  }

  // For those who don't know yet, or have forgotten -----------------------------------------------------------------------------

  /// <summary>What the rulebook opens at from here.</summary>
  string? IReader.Subject => true switch {
    _ when Ending.Visible => Lessons.WINNING,
    _ when _gifts.Visible => Lessons.GIFTS,
    _ when _techTree.Visible => Lessons.LEARNING,
    _ when _monuments.Visible => Lessons.MONUMENTS,
    _ when _players.Visible => Lessons.PEACE,
    _ => Desk.Card.Subject,
  };

  (TribeType Tribe, Color Color) IReader.Pieces => _state is { MyPlayerId: > 0 } state
    ? (state.TribeOf(state.MyPlayerId), state.ColorOf(state.MyPlayerId))
    : (Settings.Instance?.Tribe ?? TribeType.Imperius, MySet.Color);

  /// <summary>The place on the screen of what a note is about; null while it can't be seen.</summary>
  internal Rect2? PlaceOf(Spot spot) => PlaceOf(spot switch {
    Spot.Technologies => Top.Technologies,
    Spot.EndTurn => Turn.Token,
    Spot.Rulebook => Desk.Card.Rules,
    Spot.Card => Desk.Cards.Cards.FirstOrDefault(card => card.IsAvailable),
    _ => null,
  });

  private static Rect2? PlaceOf(Control? part) => part is { } there && there.IsVisibleInTree() && there.Size.X > 0f ? there.GetGlobalRect() : null;

  /// <summary>What has opened because something was selected.</summary>
  internal IEnumerable<Rect2> Opened() => ((Control[])[Desk.Card, Desk.Cards]).Select(PlaceOf).OfType<Rect2>();

  /// <summary>What is always better not to cover.</summary>
  internal IEnumerable<Rect2> Taken() =>
    ((Control[])[.. Top.Parts, Desk.Card, Desk.Cards, Turn.Next, Turn.Token, _side]).Select(PlaceOf).OfType<Rect2>();
}
