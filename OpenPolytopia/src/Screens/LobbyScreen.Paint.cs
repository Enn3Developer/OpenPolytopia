namespace OpenPolytopia;

using System.Linq;
using Common;
using Godot;

/// <summary>The pieces of the player: the way to the workbench where they are painted, and the pots of paint that go around at a table.</summary>
public partial class LobbyScreen {
  private const float POT = 70f, CREST_AT_HOME = 62f;
  private const int POTS_IN_A_ROW = 5;

  private readonly WorkbenchWindow _workbench = new();
  private TextureRect _myCrest = null!;
  private Button _paintButton = null!;
  private Control _pots = null!;
  private Label _potsTitle = null!;
  private GridContainer _potShelf = null!;

  private void ListenAboutPaint() => _ears.To(() => MySet.Changed += OnPainted, () => MySet.Changed -= OnPainted);

  private void OnPainted() {
    ShowMyTribe();
    RefreshLobbies();
  }

  private void OpenWorkbench() => _workbench.Open(MyTribe);

  /// <summary>
  /// Whoever waits for the others has time to paint. Nobody has to tell them on their own chair whether they are ready: they have just said so.
  /// </summary>
  private Button WayToTheWorkbench(SeatSize size) {
    var narrow = size.Levels < 100f;
    var way = Ui.Button(narrow ? "Paint" : WorkbenchWindow.INVITATION, "SmallButton", OpenWorkbench);
    way.Dress(WorkbenchWindow.Sign, narrow ? 16 : 19);
    if (narrow) way.AddThemeFontSizeOverride("font_size", 12);
    way.CustomMinimumSize = new Vector2(0f, LEVELS_HEIGHT);
    return way.Centered();
  }

  private Control BuildPots() {
    _potShelf = new GridContainer { Columns = POTS_IN_A_ROW, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) _potShelf.AddThemeConstantOverride(side, 8);
    _potsTitle = Ui.Text("");
    _pots = Ui.Stage(Ui.Panel("Modal", Ui.Column(18, Ui.NamePlate(_potsTitle, 56f, centered: true, room: 6f), _potShelf)), () => _pots.Visible = false);
    return _pots;
  }

  /// <summary>Lets somebody take another pot, for this table only. The ones that others have, or that look like theirs, are not on the shelf any more.</summary>
  private void ChoosePaint(LobbyData table, LobbyPlayerData player) {
    if (table.Starting) return;
    _potsTitle.Text = player.PlayerId == _session.PlayerId ? "Your paint at this table" : $"Paint for {player.Name}";
    Ui.Clear(_potShelf);
    for (var i = (byte)1; i <= Paints.COUNT; i++) {
      var paint = i;
      // Bots look for something else when a person wants what they have.
      var owner = table.Players.FirstOrDefault(other => other != player && (!other.IsBot || player.IsBot) && Paints.AreAlike(other.Paint, paint));
      var pot = Ui.Button("", player.Paint == paint ? "CardPrimaryButton" : "CardButton", () => {
        _pots.Visible = false;
        if (player.Paint != paint) AsHost(() => _session.SetPaint(table.Id, player.PlayerId, paint));
      });
      (pot.CustomMinimumSize, pot.Disabled) = (new Vector2(POT + 26f, POT + 14f), owner != null);
      pot.TooltipText = owner == null ? Paints.All[paint].Name : owner.Paint == paint ? $"{owner.Name} has it" : $"Too much like the one of {owner.Name}";
      var picture = Ui.Picture(PortraitStudio.Model("table/paint_pot", TechCatalog.PaintColor(paint), 45f, -34f), POT, POT);
      if (owner != null) picture.Modulate = new Color(1f, 1f, 1f, 0.28f);
      pot.AddChild(picture);
      picture.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
      (picture.OffsetLeft, picture.OffsetRight, picture.OffsetTop, picture.OffsetBottom) = (-POT * 0.5f, POT * 0.5f, -POT * 0.5f, POT * 0.5f);
      _potShelf.AddChild(pot);
    }
    _pots.Visible = true;
  }

  /// <summary>The paint of a seat, on the edge of the portrait. Whoever may take another one clicks on it.</summary>
  private PaintDot SeatPaint(LobbyData table, LobbyPlayerData player, bool canChange, float size) {
    var dot = new PaintDot(SeatColor(table, player), size) { SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkEnd };
    if (canChange) {
      dot.TooltipText = "Take another paint";
      dot.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        ChoosePaint(table, player);
      };
    }
    else dot.MouseFilter = MouseFilterEnum.Ignore;
    return dot;
  }
}
