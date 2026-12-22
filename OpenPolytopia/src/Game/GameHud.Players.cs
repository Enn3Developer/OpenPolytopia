namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Everything about the people at the table: whose turn it is, scores, diplomacy, final standings.</summary>
public partial class GameHud {
  private const float SCOREBOARD_HEIGHT = 400f;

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
      var income = state.Income(me.PlayerId);
      _starsLabel.Text = $"{me.Stars}";
      _incomeLabel.Text = income >= 0 ? $"+{income}" : $"{income}";
    }

    var current = state.CurrentPlayer;
    var color = TechCatalog.PlayerColor(state.CurrentPlayerId);
    var ground = state.Over ? UiTheme.Walnut : UiTheme.Ground(color);
    _turnPlaque.SelfModulate = ground;
    foreach (var label in (Label[])[_turnLabel, _roundLabel]) label.Paint(UiTheme.TextOn(ground));
    if (current != null) _turnHead.Portrait = PortraitStudio.Head((TribeType)current.Tribe, color);
    _turnLabel.Text = state.Over ? "Game over" : state.IsMyTurn ? "Your turn" : $"{PlayerDisplayName(current)}'s turn";
    _roundLabel.Text = state.MaxTurns > 0 ? $"Turn {state.Turn} of {state.MaxTurns}" : $"Turn {state.Turn}";
  }

  // Players and diplomacy ---------------------------------------------------------------------------------------

  private void RefreshScoreboard(ClientGameState state) {
    _scoreboardDirty = false;
    Ui.Clear(_scoreboardList);
    foreach (var player in SortedPlayers(state)) _scoreboardList.AddChild(BuildPlayerRow(state, player));

    // The list scrolls instead of growing over the bottom of the screen.
    _scoreboardScroll.CustomMinimumSize = new Vector2(0f, Mathf.Min(_scoreboardList.GetCombinedMinimumSize().Y, SCOREBOARD_HEIGHT));
  }

  private PanelContainer BuildPlayerRow(ClientGameState state, GamePlayerData player) {
    var id = player.PlayerId;
    var mine = id == state.MyPlayerId;
    var color = TechCatalog.PlayerColor(id);
    var head = new Medallion(44f, player.Alive ? color : UiTheme.InkFaint, PortraitStudio.Head((TribeType)player.Tribe, color));
    var name = Ui.Text(PlayerDisplayName(player), "Strong", player.Alive ? UiTheme.Ink : UiTheme.InkFaint).Sized(18);
    name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    var title = Ui.Row(6, name.Grow());
    AddTags(title, player);
    var words = Ui.Column(-1, title).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var row = Ui.Row(11, head, words, Ui.Text(player.Alive ? $"{player.Score}" : "Out", "Number", player.Alive ? UiTheme.Ink : UiTheme.InkFaint));
    var card = Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Column(9, row));
    card.TooltipText = TribeDisplayName(player.Tribe);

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
    if (state.CanEstablishEmbassy(targetId)) Offer("Embassy (5★)", "SmallButton", DiplomacyAction.EstablishEmbassy);
    if (state.CanBreakPeace(targetId)) row.AddChild(Ui.Button("Break Peace", "SmallDangerButton", () => AskBreakPeace(targetId)));
    return row;
  }

  private static void AddTags(HBoxContainer row, GamePlayerData player) {
    if (player.TeamId is >= 1 and <= 4) row.AddChild(Ui.Pill($"[T{player.TeamId}]", BoardRenderer.TeamColor(player.TeamId), $"Team {player.TeamId}"));
    if (player.IsBot) row.AddChild(Ui.Text("[BOT]", "Caption", UiTheme.InkFaint));
  }

  // Final standings -----------------------------------------------------------------------------------------------

  private static PanelContainer BuildStanding(int rank, GamePlayerData player, bool mine) {
    var color = TechCatalog.PlayerColor(player.PlayerId);
    var place = Ui.Text($"{rank}", "Number", UiTheme.InkSoft, HorizontalAlignment.Center);
    place.CustomMinimumSize = new Vector2(26f, 0f);
    var name = Ui.Row(8, Ui.Text(PlayerDisplayName(player), "Strong", player.Alive ? UiTheme.Ink : UiTheme.InkFaint).Sized(18));
    AddTags(name, player);
    return Ui.Panel(mine ? "InsetMine" : "Inset", Ui.Row(12,
      place, new Medallion(38f, player.Alive ? color : UiTheme.InkFaint, PortraitStudio.Head((TribeType)player.Tribe, color)), name.Grow(), Ui.Text($"{player.Score}", "Number")));
  }

  private static List<GamePlayerData> SortedPlayers(ClientGameState state) =>
    state.Players
      .OrderByDescending(p => p.PlayerId == state.Winner && state.Winner != 0)
      .ThenByDescending(p => p.Alive)
      .ThenByDescending(p => p.Score)
      .ThenBy(p => p.PlayerId)
      .ToList();

  private static string PlayerDisplayName(GamePlayerData? player) =>
    player == null ? "Unknown" : string.IsNullOrWhiteSpace(player.Name) ? $"Player {player.PlayerId}" : player.Name;

  private static string TribeDisplayName(uint tribe) =>
    System.Enum.IsDefined((TribeType)tribe) ? ((TribeType)tribe).ToString() : $"Tribe {tribe}";
}
