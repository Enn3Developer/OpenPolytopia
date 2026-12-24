namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// The mat of the technologies: five painted tracks, each with a card on top that opens the two columns below.
/// A card shows what it gives; only the ones that can be researched now have a price.
/// </summary>
public partial class TechTreeOverlay : Control {
  private const float CARD_WIDTH = 112f;
  private const float CARD_HEIGHT = 146f;
  private const float GAP = 5f;
  private const float LINK = 18f;
  private const float PAD = 3.5f;
  private const float TRACK_WIDTH = (CARD_WIDTH * 2f) + GAP + (PAD * 2f);
  private const float TRACK_HEIGHT = (CARD_HEIGHT * 3f) + (LINK * 2f) + (PAD * 2f);
  private const float ABOUT_HEIGHT = 62f;

  private static readonly (BranchType Branch, Color Paint)[] _paints = [
    (BranchType.Climbing, Color.FromHtml("#68747E")),
    (BranchType.Fishing, Color.FromHtml("#2F6F93")),
    (BranchType.Hunting, Color.FromHtml("#4E7A3B")),
    (BranchType.Riding, Color.FromHtml("#B0742A")),
    (BranchType.Organization, Color.FromHtml("#92443B")),
  ];

  private readonly Dictionary<BranchType, Track> _tracks = [];
  private bool _built;
  private ClientGameState? _state;
  private Label _starsLabel = null!;
  private Label _aboutName = null!;
  private HBoxContainer _aboutGifts = null!;
  private Label _aboutText = null!;
  private Label _aboutState = null!;
  private TechCard? _described;

  public event Action<string>? OnResearchRequested;

  public override void _Ready() {
    EnsureBuilt();
    Visible = false;
  }

  public override void _Input(InputEvent @event) {
    if (!Visible) return;
    if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) {
      Close();
      GetViewport().SetInputAsHandled();
    }
  }

  public void Open(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    Refresh(state);
    ShowHint();
    Visible = true;
  }

  public void Close() => Visible = false;

  public void Refresh(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _state = state;
    _starsLabel.Text = $"{state.MyPlayer?.Stars ?? 0}";

    var tribe = (TribeType)(state.MyPlayer?.Tribe ?? (uint)TribeType.Imperius);
    var color = TechCatalog.PlayerColor(state.MyPlayerId);
    foreach (var info in state.GetTechTreeForMe()) {
      if (!_tracks.TryGetValue(info.Branch, out var track) || info.SlotIndex is < 0 or >= SubTreeTech.MAX_NODES) continue;
      track.Cards[info.SlotIndex].Show(info, Portraits.Tech(info.Id, state, tribe, color), state is { IsMyTurn: true, Over: false });
    }
    foreach (var track in _tracks.Values) track.QueueRedraw();
    if (_described != null) Describe(_described);
  }

  // Layout -------------------------------------------------------------------------------------------------------

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    MouseFilter = MouseFilterEnum.Stop;

    var mat = Ui.Row(8);
    foreach (var (branch, paint) in _paints) {
      var track = new Track(paint);
      foreach (var card in track.Cards) {
        card.MouseEntered += () => Describe(card);
        card.MouseExited += ShowHint;
        card.Explains(() => Almanac.IdOfTech(card.Info.Id));
        card.WakesUpSlowly();
        card.Pressed += () => {
          if (!card.Disabled) OnResearchRequested?.Invoke(card.Info.Id);
        };
      }
      _tracks[branch] = track;
      mat.AddChild(track);
    }

    _aboutName = Ui.Text("", "OnWood");
    _aboutGifts = Ui.Row(22);
    _aboutText = Ui.Paragraph("", "OnWoodCaption");
    _aboutState = Ui.Text("", "OnWoodStrong", UiTheme.BrassLight);
    var about = Ui.Row(20, _aboutName, _aboutGifts, _aboutText, _aboutState);
    about.CustomMinimumSize = new Vector2(0f, ABOUT_HEIGHT);
    var window = Ui.Panel("Tray", Ui.Column(8, mat, Ui.Margin(10, 0, 10, 0, about)));
    var stage = Ui.Stage(window, Close, 62f);
    // All of it is above whatever moves on the interface, and not only the curtain: what is on the edge of the screen comes after it.
    (ZIndex, stage.ZIndex, stage.Visible) = (Ui.ABOVE_THINGS, 0, true);
    AddChild(stage);
    stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    // The stars stay where they always are, and the way out is where the menu was.
    _starsLabel = Ui.Text("0", "OnWoodNumber");
    var purse = Ui.Plaque("coin", _starsLabel);
    AddChild(purse);
    purse.Position = new Vector2(24f, 16f);
    var title = Ui.Plaque("book", Ui.Text("Technologies", "OnWood"));
    AddChild(title);
    title.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
    title.GrowHorizontal = GrowDirection.Both;
    (title.OffsetTop, title.OffsetBottom) = (16f, 16f);
    var close = Ui.Button("Close", "FloatButton", Close, "close", "Back to the board (Esc)");
    close.CustomMinimumSize = new Vector2(0f, 56f);
    AddChild(close);
    close.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
    close.GrowHorizontal = GrowDirection.Begin;
    (close.OffsetLeft, close.OffsetRight, close.OffsetTop, close.OffsetBottom) = (-16f, -16f, 16f, 16f);
  }

  // Words below the cards -------------------------------------------------------------------------------------------

  private void ShowHint() {
    _described = null;
    _aboutName.Text = "";
    Ui.Clear(_aboutGifts);
    _aboutGifts.Visible = false;
    _aboutText.Text = _state?.TechTreeOf(_state.MyPlayerId) is { HasLiteracy: true } tree
      ? $"{TechCatalog.TechDisplayName(tree.Definition.Resolve(TechIds.PHILOSOPHY))} takes a third off every price. Every city you own adds to it."
      : "Every city you own makes technologies cost more.";
    _aboutState.Text = "";
  }

  /// <summary>Whatever a technology unlocks shows its own price, to know what comes after paying for the technology.</summary>
  private void Describe(TechCard card) {
    if (_state == null || string.IsNullOrEmpty(card.Info.Id)) return;
    _described = card;
    var info = card.Info;
    var tribe = _state.TribeOf(_state.MyPlayerId);
    var color = TechCatalog.PlayerColor(_state.MyPlayerId);
    var gifts = TechCatalog.GiftsOf(info.Id, tribe, _state.TechTreeOf(_state.MyPlayerId).Definition, _state.Buildings, _state.Troops);
    _aboutName.Text = info.Name;
    Ui.Clear(_aboutGifts);
    foreach (var (type, stats, cost) in gifts.Units) _aboutGifts.AddChild(UnitGift(type, stats, cost, tribe, color));
    foreach (var (type, building) in gifts.Works) _aboutGifts.AddChild(WorkGift(type, building, tribe, color));
    _aboutGifts.Visible = _aboutGifts.GetChildCount() > 0;
    _aboutText.Text = gifts.Words.Count > 0 ? string.Join(" · ", gifts.Words) : _aboutGifts.Visible ? "" : "Opens the way to what comes next";

    var missing = info.Cost - (long)(_state.MyPlayer?.Stars ?? 0);
    _aboutState.Text = info switch {
      { Researched: true } => "Researched",
      { CanResearch: false } => $"{info.Cost}✪ after {ParentName(info)}",
      _ when missing > 0 => $"{missing}✪ missing",
      _ when !_state.IsMyTurn => "Wait for your turn",
      _ => $"Research for {info.Cost}✪",
    };
  }

  private static HBoxContainer UnitGift(TroopType type, Troop stats, uint cost, TribeType tribe, Color color) {
    var numbers = Ui.Row(9, Number("coin", $"{cost}", 25f), Number("heart", $"{stats.MaxHp}"), Number("sword", TechCatalog.Number(stats.Attack)), Number("shield", TechCatalog.Number(stats.Defense)), Number("boot", $"{stats.Movement}"));
    if (stats.Range > 1) numbers.AddChild(Number("bow", $"{stats.Range}"));
    return Gift(PortraitStudio.Unit(type, tribe, color), TechCatalog.TroopDisplayName(type), numbers);
  }

  private static HBoxContainer WorkGift(BuildingType type, Building building, TribeType tribe, Color color) {
    var numbers = Ui.Row(9, Number("coin", $"{building.Cost}", 25f));
    if (building.Population > 0) numbers.AddChild(Number("meeple", $"+{building.Population}"));
    return Gift(Portraits.Building(type, tribe, color), TechCatalog.BuildingDisplayName(type), numbers);
  }

  private static HBoxContainer Gift(Texture2D picture, string name, HBoxContainer numbers) {
    var words = Ui.Column(-2, Ui.Text(name, "OnWoodStrong"), numbers);
    words.Alignment = BoxContainer.AlignmentMode.Center;
    return Ui.Row(8, Ui.Picture(picture, ABOUT_HEIGHT - 4f, ABOUT_HEIGHT - 4f), words);
  }

  private static HBoxContainer Number(string token, string value, float size = 20f) => Ui.Row(3, Ui.Token(token, size), Ui.Text(value, "OnWoodStrong"));

  private string ParentName(in TechNodeInfo info) {
    var parent = SubTreeTech.ParentOf(info.SlotIndex);
    return parent < 0 ? "" : _tracks[info.Branch].Cards[parent].Info.Name;
  }

  // Pieces ------------------------------------------------------------------------------------------------------------

  /// <summary>One branch: its groove in the wood and the inlays that join a card to the ones it opens.</summary>
  private sealed partial class Track : Control {
    private readonly CarvedBox _groove;
    private readonly Color _shut;

    public TechCard[] Cards { get; } = new TechCard[SubTreeTech.MAX_NODES];

    public Track() : this(Colors.Gray) { }

    public Track(Color paint) {
      _groove = new CarvedBox { Face = paint, Light = paint.Darkened(0.45f), Side = paint.Lightened(0.22f), Cut = 16f, Bevel = 2f, Depth = 2f };
      _shut = paint.Darkened(0.42f);
      CustomMinimumSize = new Vector2(TRACK_WIDTH, TRACK_HEIGHT);
      MouseFilter = MouseFilterEnum.Ignore;
      for (var i = 0; i < Cards.Length; i++) {
        Cards[i] = new TechCard(paint, Spot(i));
        AddChild(Cards[i]);
      }
    }

    private static Vector2 Spot(int slot) {
      var x = slot == 0 ? (TRACK_WIDTH - CARD_WIDTH) * 0.5f : slot is 1 or 3 ? PAD : PAD + CARD_WIDTH + GAP;
      var row = slot == 0 ? 0 : slot < 3 ? 1 : 2;
      return new Vector2(x, PAD + (row * (CARD_HEIGHT + LINK)));
    }

    public override void _Draw() {
      DrawStyleBox(_groove, new Rect2(Vector2.Zero, Size));
      for (var slot = 1; slot < Cards.Length; slot++) {
        var parent = SubTreeTech.ParentOf(slot);
        var from = Spot(parent) + new Vector2(CARD_WIDTH * 0.5f, CARD_HEIGHT - 6f);
        var to = Spot(slot) + new Vector2(CARD_WIDTH * 0.5f, 6f);
        var middle = Spot(slot).Y - (LINK * 0.5f);
        Vector2[] path = [from, new(from.X, middle), new(to.X, middle), to];
        DrawPolyline(path, Cards[parent].Info.Researched ? UiTheme.BrassLight : _shut, 5f, antialiased: true);
      }
    }
  }

  /// <summary>Dark while it is out of reach, golden when it can be taken, plain with a tick once it is known.</summary>
  private sealed partial class TechCard : Button {
    private const float ART = 88f;
    private const float COIN = 40f;
    private const float RAISE = 5f;

    private readonly TextureRect _picture = Ui.Picture(UiTheme.Icon("star"), ART, ART);
    private readonly Label _name = Ui.Paragraph("", "CardName", HorizontalAlignment.Center).Sized(15);
    private readonly TextureRect _coin = Ui.Token("coin_blank", COIN);
    private readonly Label _price = Ui.Text("", "Number", align: HorizontalAlignment.Center);
    private readonly TextureRect _known = Ui.Icon("check", 22f, UiTheme.Success);
    private readonly CarvedBox _dark;
    private readonly Vector2 _spot;
    private Tween? _raise;

    public TechNodeInfo Info { get; private set; }

    public TechCard() : this(Colors.Gray, Vector2.Zero) { }

    public TechCard(Color paint, Vector2 spot) {
      _spot = spot;
      _dark = new CarvedBox { Face = paint.Darkened(0.38f), Light = paint.Darkened(0.12f), Side = paint.Darkened(0.66f), Cut = 12f, Bevel = 1.5f, Depth = 4f };
      FocusMode = FocusModeEnum.None;
      Position = spot;
      Size = CustomMinimumSize = new Vector2(CARD_WIDTH, CARD_HEIGHT);
      Put(_picture, new Vector2((CARD_WIDTH - ART) * 0.5f, 7f), new Vector2(ART, ART));
      _name.AutowrapMode = TextServer.AutowrapMode.Word;
      Put(_name, new Vector2(1f, ART + 8f), new Vector2(CARD_WIDTH - 2f, CARD_HEIGHT - ART - 16f));
      Put(_coin, new Vector2(-5f, -6f), new Vector2(COIN, COIN));
      Put(_price, new Vector2(-5f, -7f), new Vector2(COIN, COIN));
      // Where the price was: it has been paid.
      Put(_known, new Vector2(9f, 9f), new Vector2(22f, 22f));
      MouseEntered += () => Raise(true);
      MouseExited += () => Raise(false);
    }

    private void Put(Control part, Vector2 at, Vector2 size) {
      AddChild(part);
      part.CustomMinimumSize = size;
      (part.Position, part.Size) = (at, size);
    }

    public void Show(in TechNodeInfo info, Texture2D picture, bool playing) {
      Info = info;
      _picture.Texture = picture;
      _name.Fit(info.Name, CARD_WIDTH - 22f, 15);
      var open = info is { CanResearch: true, Researched: false };
      var ready = open && info.CanAfford && playing;
      var shut = !open && !info.Researched;

      Disabled = !ready;
      MouseDefaultCursorShape = ready ? CursorShape.PointingHand : CursorShape.Arrow;
      ThemeTypeVariation = ready ? "CardPrimaryButton" : "CardButton";
      AddThemeStyleboxOverride("disabled", shut ? _dark : GetThemeStylebox("normal", "CardButton"));
      _name.Paint(shut ? new Color(UiTheme.Cream, 0.80f) : UiTheme.Ink);
      _picture.Modulate = shut ? new Color(0.72f, 0.72f, 0.72f, 0.55f) : Colors.White;
      _known.Visible = info.Researched;
      _coin.Visible = _price.Visible = open;
      _price.Text = $"{info.Cost}";
      _price.Paint(info.CanAfford ? UiTheme.InkDeep : UiTheme.Danger);
      if (!ready) Raise(false);
    }

    private void Raise(bool up) {
      if (up && Disabled) return;
      _raise?.Kill();
      if (!IsInsideTree()) return;
      _raise = CreateTween();
      _raise.TweenProperty(this, "position", up ? _spot - new Vector2(0f, RAISE) : _spot, 0.10f);
    }
  }
}
