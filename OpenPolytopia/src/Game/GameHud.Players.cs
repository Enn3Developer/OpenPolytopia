namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Everything about the people at the table: whose turn it is, scores, diplomacy, monuments, final standings.</summary>
public partial class GameHud {
  /// <summary>Lists that are longer than this scroll: the token that ends the turn stays free.</summary>
  private const float SCOREBOARD_HEIGHT = 390f;
  private const float MONUMENT_SIZE = 62f;

  /// <summary>Player whose diplomacy buttons are showing.</summary>
  private uint _dealingWith;

  private void RefreshTopRow(ClientGameState state) {
    var me = state.IsSpectator ? null : state.MyPlayer;
    _purse.Visible = me != null;
    _spectatorPlaque.Visible = me == null;
    _spectatorNote.Text = state.SpectatorDelayed ? "two turns behind" : "";
    _leaveSpectateButton.Visible = state.IsSpectator;
    _lobbyButton.Visible = !state.IsSpectator;
    _resignButton.Visible = !state.IsSpectator;
    if (me != null) {
      var income = Economy.Breakdown(state, (int)me.PlayerId);
      _starsLabel.Text = $"{me.Stars}";
      _incomeLabel.Text = income.Total >= 0 ? $"+{income.Total}" : $"{income.Total}";
      _purse.TooltipText = DescribeIncome(income);
    }

    var current = state.CurrentPlayer;
    var color = state.ColorOf(state.CurrentPlayerId);
    var ground = state.Over ? UiTheme.Walnut : UiTheme.Ground(color);
    _turnPlaque.SelfModulate = ground;
    foreach (var label in (Label[])[_turnLabel, _roundLabel]) label.Paint(UiTheme.TextOn(ground));
    if (current != null) _turnHead.Portrait = PortraitStudio.Head((TribeType)current.Tribe, color);
    _roundLabel.Text = state.MaxTurns > 0 ? $"Turn {state.Turn} of {state.MaxTurns}" : $"Turn {state.Turn}";
    _onTurn = state.Over || state.IsMyTurn ? null : PlayerDisplayName(current);
    _turnLabel.Text = state.Over ? "Game over" : state.IsMyTurn ? "Your turn" : "";
    FitTurn();
  }

  /// <summary>Whose turn it is, if they need to be called by name.</summary>
  private string? _onTurn;

  /// <summary>
  /// Long names get smaller, and in the end shorter: there are buttons on the right of the plaque, and the clock must not end up
  /// below them.
  /// </summary>
  private void FitTurn() {
    if (_onTurn is not { } name) {
      _turnLabel.RemoveThemeFontSizeOverride("font_size");
      return;
    }
    const int SMALLEST = 15;
    const float BETWEEN = 12f;
    var buttons = (Control)_techButton.GetParent();
    var others = _turnPlaque.GetCombinedMinimumSize().X - _turnLabel.GetCombinedMinimumSize().X;
    var room = (2f * ((_top.GetViewportRect().Size.X * 0.5f) + buttons.OffsetRight - buttons.GetCombinedMinimumSize().X - BETWEEN)) - others;
    _turnLabel.Fit($"{name}'s turn", room);
    if (_turnLabel.GetThemeFontSize("font_size") >= SMALLEST) return;
    var font = _turnLabel.GetThemeFont("font");
    _turnLabel.Sized(SMALLEST);
    for (var letters = name.Length - 1; letters > 3 && font.GetStringSize(_turnLabel.Text, fontSize: SMALLEST).X > room; letters--)
      _turnLabel.Text = $"{name[..letters].TrimEnd()}…'s turn";
  }

  /// <summary>Where the stars of every turn come from, one line each.</summary>
  private static string DescribeIncome(IncomeBreakdown income) {
    var lines = new List<string> { "Coins every turn" };
    foreach (var (name, stars) in ((string, int)[])[
      ("Cities", income.Cities), ("Markets", income.Markets), ("Sanctuaries", income.Sanctuaries), ("Ice bank", income.IceBank),
      ("Embassies", income.Diplomacy), ("Difficulty", income.Bonus),
    ]) {
      if (stars != 0) lines.Add($"{name}: +{stars}");
    }
    if (income.LostToSieges > 0) lines.Add($"Kept by enemies in your cities: {income.LostToSieges}");
    return string.Join("\n", lines);
  }

  // Monuments ---------------------------------------------------------------------------------------------------

  /// <summary>The ones that can be built come first, then the closest; the ones already built close the list.</summary>
  private void RefreshMonuments(ClientGameState state) {
    Ui.Clear(_monumentsList);
    var id = state.MyPlayerId;
    if (state.IsSpectator || id == 0) {
      _monumentsList.AddChild(Ui.Paragraph("Only who plays has monuments to earn.", "Caption"));
      return;
    }
    var color = state.ColorOf(id);
    var biome = state.TribeOf(id);
    foreach (var task in Monuments.TasksOf(state, (int)id).OrderBy(t => t.Built).ThenByDescending(t => t.Ready).ThenByDescending(t => (float)t.Progress / t.Goal)) {
      var picture = Ui.Picture(Portraits.Building(Monuments.BuildingOf(task.Wonder), biome, color), MONUMENT_SIZE, MONUMENT_SIZE);
      if (!task.Ready) picture.Modulate = new Color(0.62f, 0.60f, 0.58f, 0.75f);
      var words = Ui.Column(2, Ui.Text(TechCatalog.WonderName(task.Wonder), "Strong")).Grow();
      if (task.Built) words.AddChild(Ui.Text("Built", "Caption", UiTheme.Success));
      else if (task.Ready) words.AddChild(Ui.Paragraph("Ready: choose an empty field of yours, or shallow water", "Caption"));
      else {
        words.AddChild(Ui.Paragraph(TechCatalog.WonderTask(task.Wonder), "Caption"));
        var bar = new ProgressBar { MaxValue = task.Goal, Value = task.Progress, ShowPercentage = false, CustomMinimumSize = new Vector2(0f, 9f), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        words.AddChild(Ui.Row(9, bar.Grow(), Ui.Text($"{task.Progress} / {task.Goal}", "Pill")));
        if (task.RequiredTech is { } tech && !state.Unlocks((int)id, tech)) {
          var needed = state.TechTreeOf(id).Definition.Resolve(tech);
          words.AddChild(Ui.Text($"It needs {TechCatalog.TechDisplayName(needed)}", "Caption", UiTheme.Danger));
        }
      }
      _monumentsList.AddChild(Ui.Panel(task is { Ready: true, Built: false } ? "InsetMine" : "Inset", Ui.Row(12, picture, words)));
    }
  }

  // Players and diplomacy ---------------------------------------------------------------------------------------

  private void RefreshScoreboard(ClientGameState state) {
    _scoreboardDirty = false;
    Ui.Clear(_scoreboardList);
    foreach (var player in SortedPlayers(state)) _scoreboardList.AddChild(BuildPlayerRow(state, player));
    Ui.Clear(_houseRow);
    foreach (var card in Lobby.HOUSE_RULES.Where(card => state.House.Has(card.Rule))) _houseRow.AddChild(Ui.Pill(card.Name, UiTheme.Brass, card.Meaning));
    _houseRow.Visible = _houseRow.GetChildCount() > 0;

    // The list scrolls instead of growing over the bottom of the screen.
    _scoreboardScroll.CustomMinimumSize = new Vector2(0f, Mathf.Min(_scoreboardList.GetCombinedMinimumSize().Y, SCOREBOARD_HEIGHT));
  }

  private PanelContainer BuildPlayerRow(ClientGameState state, GamePlayerData player) {
    var id = player.PlayerId;
    var mine = id == state.MyPlayerId;
    var color = state.ColorOf(id);
    var head = new Medallion(44f, player.Alive ? color : UiTheme.InkFaint, PortraitStudio.Head((TribeType)player.Tribe, color));
    var name = Ui.Text(PlayerDisplayName(player), "Strong", player.Alive ? UiTheme.Ink : UiTheme.InkFaint).Sized(18);
    name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    var title = Ui.Row(6, Ui.Picture(Crests.Picture(player.Kit, player.Alive ? color : UiTheme.InkFaint), 22f, 22f), name.Grow());
    AddTags(title, player);
    var words = Ui.Column(-1, title).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var row = Ui.Row(11, head, words, Ui.Text(player.Alive ? $"{player.Score}" : "Out", "Number", player.Alive ? UiTheme.Ink : UiTheme.InkFaint));
    var card = Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Column(9, row));
    card.TooltipText = TechCatalog.TribeName((TribeType)player.Tribe);

    var canTalk = !state.IsSpectator && state.MyPlayerId != 0 && !state.Over && player.Alive && !mine && !state.AreTeammates(state.MyPlayerId, id);
    if (!canTalk) return card;

    if (RelationWith(state, id) is { } relation) words.AddChild(Ui.Text(relation.Text, "Caption", UiTheme.OnPaper(relation.Tone)));
    var offers = BuildDiplomacyRow(state, id);
    if (offers.GetChildCount() == 0) {
      offers.Free();
      return card;
    }

    // Offers waiting for an answer are always open, the rest opens on click.
    offers.Visible = state.CanAcceptPeace(id) || _dealingWith == id;
    row.AddChild(Ui.Icon("chevron", 18f, UiTheme.InkSoft));
    card.GetChild(0).AddChild(offers);
    card.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    card.GuiInput += ev => {
      if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
      _dealingWith = _dealingWith == id ? 0u : id;
      SoundManager.Instance?.PlayClick();
      if (_lastState is { } current) Callable.From(() => RefreshScoreboard(current)).CallDeferred();
    };
    return card;
  }

  private static (string Text, Color Tone)? RelationWith(ClientGameState state, uint id) {
    var me = state.MyPlayerId;
    if (state.AreAllies(me, id)) return ("At peace", UiTheme.Success);
    if (state.HasPendingPeaceFrom(me, id) || state.HasPendingPeaceFrom(id, me)) return ("Peace offered", UiTheme.Brass);
    if (state.IsAttackLocked(me, id)) return ("Cannot attack yet", UiTheme.Danger);
    return null;
  }

  private HFlowContainer BuildDiplomacyRow(ClientGameState state, uint targetId) {
    var row = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    row.AddThemeConstantOverride("h_separation", 8);
    row.AddThemeConstantOverride("v_separation", 8);

    void Offer(string text, string variation, DiplomacyAction action) =>
      row.AddChild(Ui.Button(text, variation, () => OnDiplomacyActionPressed?.Invoke(targetId, action)));

    if (state.CanAcceptPeace(targetId)) {
      Offer("Accept Peace", "SmallSuccessButton", DiplomacyAction.AcceptPeace);
      Offer("Decline", "SmallButton", DiplomacyAction.DeclinePeace);
    } else if (state.CanOfferPeace(targetId)) {
      Offer("Offer Peace", "SmallButton", DiplomacyAction.OfferPeace);
    }
    if (state.CanEstablishEmbassy(targetId)) Offer($"Embassy ({state.EmbassyCost}✪)", "SmallButton", DiplomacyAction.EstablishEmbassy);
    if (state.CanBreakPeace(targetId)) row.AddChild(Ui.Button("Break Peace", "SmallDangerButton", () => AskBreakPeace(targetId)));
    return row;
  }

  private static void AddTags(HBoxContainer row, GamePlayerData player) {
    if (player.TeamId is >= 1 and <= 4) row.AddChild(Ui.Pill($"T{player.TeamId}", BoardRenderer.TeamColor(player.TeamId), $"Team {player.TeamId}"));
    if (!player.IsBot) return;
    var robot = Ui.Token("robot", 24f);
    if (!player.Alive) robot.Modulate = new Color(1f, 1f, 1f, 0.5f);
    row.AddChild(robot);
  }

  // Final standings -----------------------------------------------------------------------------------------------

  private static List<GamePlayerData> SortedPlayers(ClientGameState state) =>
    state.Players
      .OrderByDescending(p => p.PlayerId == state.Winner && state.Winner != 0)
      .ThenByDescending(p => p.Alive)
      .ThenByDescending(p => p.Score)
      .ThenBy(p => p.PlayerId)
      .ToList();

  private static string PlayerDisplayName(GamePlayerData? player) =>
    player == null ? "Unknown" : string.IsNullOrWhiteSpace(player.Name) ? $"Player {player.PlayerId}" : player.Name;
}
