namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Who is playing, how they are doing, and what one can say to them.</summary>
internal sealed partial class Scoreboard : SidePanel {
  /// <summary>Lists that are longer than this scroll: the token that ends the turn stays free.</summary>
  public const float LONGEST = 390f;

  private readonly VBoxContainer _list = Ui.Column(8);
  private readonly ScrollContainer _scroll;
  /// <summary>What this table has agreed on.</summary>
  private readonly HFlowContainer _house = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
  /// <summary>Player whose diplomacy buttons are showing.</summary>
  private uint _dealingWith;

  public event Action<uint, DiplomacyAction>? Said;

  public Scoreboard() {
    _scroll = Ui.Scroll(_list);
    foreach (var side in (string[])["h_separation", "v_separation"]) _house.AddThemeConstantOverride(side, 6);
    Lay("Players", Ui.Column(10, _scroll, _house));
  }

  public override void Refresh(ClientGameState state, Vector2I? selected) {
    Ui.Clear(_list);
    foreach (var player in People.Ranked(state)) _list.AddChild(Row(state, player));
    Ui.Clear(_house);
    foreach (var card in LobbyScreen.HOUSE_RULES.Where(card => state.House.Has(card.Rule))) _house.AddChild(Ui.Pill(card.Name, UiTheme.Brass, card.Meaning));
    _house.Visible = _house.GetChildCount() > 0;

    // The list scrolls instead of growing over the bottom of the screen.
    _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Min(_list.GetCombinedMinimumSize().Y, LONGEST));
  }

  private PanelContainer Row(ClientGameState state, GamePlayerData player) {
    var id = player.PlayerId;
    var isMine = id == state.MyPlayerId;
    var (paint, ink) = player.Alive ? (state.ColorOf(id), UiTheme.Ink) : (UiTheme.InkFaint, UiTheme.InkFaint);
    var head = new Medallion(44f, paint, PortraitStudio.Head(Edition.Of(player), state.ColorOf(id)));
    var name = Ui.Text(People.NameOf(player), "Strong", ink).Sized(18);
    name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    var title = Ui.Row(6, Ui.Picture(Crests.Picture(player.Kit, paint), 22f, 22f), name.Grow());
    AddTags(title, player);
    var words = Ui.Column(-1, title).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var row = Ui.Row(11, head, words, Ui.Text(player.Alive ? $"{player.Score}" : "Out", "Number", ink));
    var card = Ui.Panel(isMine ? "InsetMine" : "Inset", Ui.Column(9, row));
    card.TooltipText = TechCatalog.TribeName((TribeType)player.Tribe);

    var canTalk = !state.IsSpectator && state.MyPlayerId != 0 && !state.Over && player.Alive && !isMine && !state.AreTeammates(state.MyPlayerId, id);
    if (!canTalk) return card;

    if (RelationWith(state, id) is { } relation) words.AddChild(Ui.Text(relation.Text, "Caption", UiTheme.OnPaper(relation.Tone)));
    var offers = Offers(state, id);
    if (offers.GetChildCount() == 0) {
      offers.Free();
      return card;
    }

    // Offers waiting for an answer are always open, the rest opens on click.
    offers.Visible = state.CanAcceptPeace(id) || _dealingWith == id;
    row.AddChild(Ui.Icon("chevron", 18f, UiTheme.InkSoft));
    card.GetChild(0).AddChild(offers);
    card.MouseDefaultCursorShape = CursorShape.PointingHand;
    card.GuiInput += ev => {
      if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
      _dealingWith = _dealingWith == id ? 0u : id;
      SoundManager.Instance?.PlayClick();
      Callable.From(() => Refresh(state, null)).CallDeferred();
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

  private HFlowContainer Offers(ClientGameState state, uint id) {
    var row = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) row.AddThemeConstantOverride(side, 8);
    void Offer(string text, string variation, DiplomacyAction action) => row.AddChild(Ui.Button(text, variation, () => Said?.Invoke(id, action)));

    if (state.CanAcceptPeace(id)) {
      Offer("Accept Peace", "SmallSuccessButton", DiplomacyAction.AcceptPeace);
      Offer("Decline", "SmallButton", DiplomacyAction.DeclinePeace);
    }
    else if (state.CanOfferPeace(id)) Offer("Offer Peace", "SmallButton", DiplomacyAction.OfferPeace);
    if (state.CanEstablishEmbassy(id)) Offer($"Embassy ({state.EmbassyCost}✪)", "SmallButton", DiplomacyAction.EstablishEmbassy);
    if (state.CanBreakPeace(id)) Offer("Break Peace", "SmallDangerButton", DiplomacyAction.BreakPeace);
    return row;
  }

  private static void AddTags(HBoxContainer row, GamePlayerData player) {
    if (player.TeamId is >= 1 and <= 4) row.AddChild(Ui.Pill($"T{player.TeamId}", BoardRenderer.TeamColor(player.TeamId), $"Team {player.TeamId}"));
    if (!player.IsBot) return;
    var robot = Ui.Token("robot", 24f);
    if (!player.Alive) robot.Modulate = new Color(1f, 1f, 1f, 0.5f);
    row.AddChild(robot);
  }
}
