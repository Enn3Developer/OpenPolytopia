namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>Full-screen modal displaying the 5-branch Polytopia technology tree.</summary>
public partial class TechTreeOverlay : Control {
  private static readonly BranchType[] BRANCH_ORDER = [
    BranchType.Climbing,
    BranchType.Fishing,
    BranchType.Hunting,
    BranchType.Riding,
    BranchType.Organization,
  ];

  private static readonly Dictionary<BranchType, Color> BRANCH_ACCENTS = new() {
    [BranchType.Climbing] = new(0.68f, 0.72f, 0.80f),
    [BranchType.Fishing] = new(0.24f, 0.72f, 0.94f),
    [BranchType.Hunting] = new(0.42f, 0.80f, 0.44f),
    [BranchType.Riding] = new(0.94f, 0.70f, 0.28f),
    [BranchType.Organization] = new(0.76f, 0.56f, 0.96f),
  };

  private const int NODE_WIDTH = 192;
  private const int NODE_HEIGHT = 38;
  private const int PAIR_GAP = 4;
  private const int ROW_GAP = 8;
  private const int BADGE_WIDTH = 124;

  private static readonly StyleBoxEmpty EMPTY_FOCUS = new();

  private readonly record struct ButtonStyleSet(
    StyleBoxFlat Normal,
    StyleBoxFlat Hover,
    StyleBoxFlat Pressed,
    StyleBoxFlat Disabled);

  private readonly Dictionary<BranchType, Button[]> _nodeButtons = new();
  private readonly Dictionary<BranchType, Label[]> _nodeTitleLabels = new();
  private readonly Dictionary<BranchType, Label[]> _nodeStatusLabels = new();
  private readonly Dictionary<BranchType, Label[]> _arrowLabels = new();
  private readonly Dictionary<BranchType, PanelContainer> _branchBadgePanels = new();
  private readonly Dictionary<BranchType, Label> _branchBadgeLabels = new();
  private readonly Dictionary<BranchType, StyleBoxFlat> _branchBadgeStyles = new();
  private readonly Dictionary<(BranchType Branch, int Slot), string> _slotTechIds = new();
  private readonly Dictionary<string, TechNodeInfo> _nodeInfoById = new(StringComparer.Ordinal);

  private ButtonStyleSet _styleStdResearched;
  private ButtonStyleSet _styleStdAvailable;
  private ButtonStyleSet _styleStdUnaffordable;
  private ButtonStyleSet _styleStdLocked;
  private ButtonStyleSet _styleOverrideResearched;
  private ButtonStyleSet _styleOverrideAvailable;
  private ButtonStyleSet _styleOverrideUnaffordable;
  private ButtonStyleSet _styleOverrideLocked;
  private StyleBoxFlat _overrideBranchBadgeStyle = null!;

  private bool _built;
  private ClientGameState? _state;
  private Label _starsLabel = null!;
  private Label _citiesLabel = null!;
  private Label _turnHintLabel = null!;
  private Label _descriptionLabel = null!;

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
    Visible = true;
  }

  public void Close() {
    Visible = false;
  }

  public void Refresh(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _state = state;

    var stars = state.MyPlayer?.Stars ?? 0;
    var cities = state.OwnedCities(state.MyPlayerId);
    _starsLabel.Text = $"★ {stars}";
    _citiesLabel.Text = cities == 1 ? "1 City" : $"{cities} Cities";

    if (state.Over) {
      _turnHintLabel.Text = "Game Over";
      _turnHintLabel.AddThemeColorOverride("font_color", new Color(0.70f, 0.74f, 0.82f));
    } else if (state.IsMyTurn) {
      _turnHintLabel.Text = "Select an available tech to research";
      _turnHintLabel.AddThemeColorOverride("font_color", new Color(0.45f, 0.90f, 0.62f));
    } else {
      _turnHintLabel.Text = "Waiting for your turn";
      _turnHintLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.74f, 0.34f));
    }

    var nodes = state.GetTechTreeForMe();
    _nodeInfoById.Clear();
    var byBranch = new Dictionary<BranchType, TechNodeInfo[]>(BRANCH_ORDER.Length);
    foreach (var branch in BRANCH_ORDER)
      byBranch[branch] = new TechNodeInfo[SubTreeTech.MAX_NODES];

    foreach (var info in nodes) {
      _nodeInfoById[info.Id] = info;
      if (byBranch.TryGetValue(info.Branch, out var arr) && info.SlotIndex >= 0 && info.SlotIndex < SubTreeTech.MAX_NODES)
        arr[info.SlotIndex] = info;
    }

    foreach (var branch in BRANCH_ORDER) {
      var slots = byBranch[branch];
      var buttons = _nodeButtons[branch];
      var titles = _nodeTitleLabels[branch];
      var statuses = _nodeStatusLabels[branch];
      var arrows = _arrowLabels[branch];
      var rootSlot = slots[0];
      var isOverrideBranch = !string.IsNullOrEmpty(rootSlot.Id) && IsTribeOverrideTech(rootSlot.Id);

      // Show the actual Tier-0 node name on the branch badge (e.g., "Forest Magic" for Elyrion).
      var badgeLabel = _branchBadgeLabels[branch];
      var badgePanel = _branchBadgePanels[branch];
      badgeLabel.Text = !string.IsNullOrWhiteSpace(rootSlot.Name) ? rootSlot.Name : branch.ToString();
      ApplyBranchBadgeStyle(branch, badgePanel, badgeLabel, isOverrideBranch);

      // Update arrow colors to reflect unlocked prerequisites:
      // arrow[0]: slot 0 -> tier 1, arrow[1]: slot 1 -> slot 3, arrow[2]: slot 2 -> slot 4
      SetArrowColor(arrows[0], slots[0].Researched);
      SetArrowColor(arrows[1], slots[1].Researched);
      SetArrowColor(arrows[2], slots[2].Researched);

      for (var i = 0; i < SubTreeTech.MAX_NODES; i++) {
        var info = slots[i];
        var btn = buttons[i];
        var title = titles[i];
        var status = statuses[i];
        var isOverride = !string.IsNullOrEmpty(info.Id) && IsTribeOverrideTech(info.Id);
        var specialSuffix = isOverride ? " (Tribe Special)" : "";
        _slotTechIds[(branch, i)] = info.Id;

        title.Text = isOverride ? $"✦ {info.Name}" : info.Name;
        var parentIdx = SubTreeTech.ParentOf(i);
        var parentName = parentIdx >= 0 ? slots[parentIdx].Name : null;

        if (info.Researched) {
          status.Text = "✓ Researched";
          status.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.95f, 0.84f, 0.56f) : new Color(0.45f, 0.92f, 0.60f));
          title.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.96f, 0.94f, 1.0f) : new Color(0.92f, 0.98f, 0.94f));
          ApplyButtonStyleSet(btn, isOverride ? _styleOverrideResearched : _styleStdResearched);
          btn.Disabled = true;
          btn.MouseDefaultCursorShape = CursorShape.Arrow;
          btn.TooltipText = $"{info.Name} (Researched){specialSuffix}\n{info.Description}";
        } else if (info.CanResearch && info.CanAfford && state.IsMyTurn) {
          status.Text = $"★ {info.Cost}";
          status.AddThemeColorOverride("font_color", new Color(0.99f, 0.82f, 0.30f));
          title.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.98f, 0.92f, 1.0f) : new Color(0.96f, 0.98f, 1.0f));
          ApplyButtonStyleSet(btn, isOverride ? _styleOverrideAvailable : _styleStdAvailable);
          btn.Disabled = false;
          btn.MouseDefaultCursorShape = CursorShape.PointingHand;
          btn.TooltipText = $"{info.Name}{specialSuffix} — ★ {info.Cost}\n{info.Description}\nClick to research.";
        } else if (info.CanResearch) {
          var reason = !state.IsMyTurn ? "Not your turn" : $"Need {info.Cost - stars} more stars";
          status.Text = $"★ {info.Cost}";
          status.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.80f, 0.68f, 0.96f) : new Color(0.56f, 0.70f, 0.86f));
          title.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.88f, 0.80f, 0.96f) : new Color(0.76f, 0.82f, 0.90f));
          ApplyButtonStyleSet(btn, isOverride ? _styleOverrideUnaffordable : _styleStdUnaffordable);
          btn.Disabled = true;
          btn.MouseDefaultCursorShape = CursorShape.Arrow;
          btn.TooltipText = $"{info.Name}{specialSuffix} — ★ {info.Cost} ({reason})\n{info.Description}";
        } else {
          status.Text = $"🔒 ★ {info.Cost}";
          status.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.62f, 0.52f, 0.74f) : new Color(0.46f, 0.50f, 0.58f));
          title.AddThemeColorOverride("font_color",
            isOverride ? new Color(0.70f, 0.60f, 0.82f) : new Color(0.52f, 0.56f, 0.64f));
          ApplyButtonStyleSet(btn, isOverride ? _styleOverrideLocked : _styleStdLocked);
          btn.Disabled = true;
          btn.MouseDefaultCursorShape = CursorShape.Arrow;
          btn.TooltipText = $"{info.Name}{specialSuffix} — ★ {info.Cost} (Requires {parentName})\n{info.Description}";
        }
      }
    }
  }

  private void InitStyleCache() {
    _styleStdResearched = MakeNodeStyleSet(
      bg: new Color(0.10f, 0.24f, 0.18f, 0.95f),
      hoverBg: new Color(0.12f, 0.28f, 0.20f, 0.95f),
      pressedBg: new Color(0.10f, 0.24f, 0.18f, 0.95f),
      disabledBg: new Color(0.10f, 0.24f, 0.18f, 0.95f),
      border: new Color(0.28f, 0.72f, 0.44f, 0.85f),
      disabledBorder: new Color(0.28f, 0.72f, 0.44f, 0.85f),
      borderWidth: 1);
    _styleStdAvailable = MakeNodeStyleSet(
      bg: new Color(0.14f, 0.30f, 0.48f, 0.98f),
      hoverBg: new Color(0.20f, 0.40f, 0.62f, 1.0f),
      pressedBg: new Color(0.12f, 0.25f, 0.42f, 1.0f),
      disabledBg: new Color(0.14f, 0.30f, 0.48f, 0.98f),
      border: new Color(0.38f, 0.74f, 0.98f, 0.95f),
      disabledBorder: new Color(0.38f, 0.74f, 0.98f, 0.95f),
      borderWidth: 1);
    _styleStdUnaffordable = MakeNodeStyleSet(
      bg: new Color(0.13f, 0.19f, 0.28f, 0.92f),
      hoverBg: new Color(0.15f, 0.22f, 0.32f, 0.92f),
      pressedBg: new Color(0.13f, 0.19f, 0.28f, 0.92f),
      disabledBg: new Color(0.12f, 0.17f, 0.26f, 0.92f),
      border: new Color(0.28f, 0.44f, 0.64f, 0.70f),
      disabledBorder: new Color(0.26f, 0.38f, 0.56f, 0.60f),
      borderWidth: 1);
    _styleStdLocked = MakeNodeStyleSet(
      bg: new Color(0.09f, 0.11f, 0.16f, 0.88f),
      hoverBg: new Color(0.09f, 0.11f, 0.16f, 0.88f),
      pressedBg: new Color(0.09f, 0.11f, 0.16f, 0.88f),
      disabledBg: new Color(0.09f, 0.11f, 0.16f, 0.88f),
      border: new Color(0.20f, 0.24f, 0.32f, 0.55f),
      disabledBorder: new Color(0.20f, 0.24f, 0.32f, 0.55f),
      borderWidth: 1);

    _styleOverrideResearched = MakeNodeStyleSet(
      bg: new Color(0.10f, 0.25f, 0.19f, 0.96f),
      hoverBg: new Color(0.12f, 0.28f, 0.20f, 0.95f),
      pressedBg: new Color(0.10f, 0.24f, 0.18f, 0.95f),
      disabledBg: new Color(0.10f, 0.25f, 0.19f, 0.96f),
      border: new Color(0.88f, 0.72f, 0.38f, 0.92f),
      disabledBorder: new Color(0.88f, 0.72f, 0.38f, 0.92f),
      borderWidth: 2);
    _styleOverrideAvailable = MakeNodeStyleSet(
      bg: new Color(0.22f, 0.14f, 0.40f, 0.98f),
      hoverBg: new Color(0.30f, 0.20f, 0.52f, 1.0f),
      pressedBg: new Color(0.18f, 0.11f, 0.34f, 1.0f),
      disabledBg: new Color(0.22f, 0.14f, 0.40f, 0.98f),
      border: new Color(0.90f, 0.72f, 0.38f, 0.98f),
      disabledBorder: new Color(0.90f, 0.72f, 0.38f, 0.98f),
      borderWidth: 2);
    _styleOverrideUnaffordable = MakeNodeStyleSet(
      bg: new Color(0.16f, 0.13f, 0.26f, 0.94f),
      hoverBg: new Color(0.18f, 0.15f, 0.30f, 0.94f),
      pressedBg: new Color(0.16f, 0.13f, 0.26f, 0.94f),
      disabledBg: new Color(0.16f, 0.13f, 0.26f, 0.94f),
      border: new Color(0.60f, 0.42f, 0.82f, 0.82f),
      disabledBorder: new Color(0.60f, 0.42f, 0.82f, 0.82f),
      borderWidth: 2);
    _styleOverrideLocked = MakeNodeStyleSet(
      bg: new Color(0.12f, 0.09f, 0.18f, 0.90f),
      hoverBg: new Color(0.12f, 0.09f, 0.18f, 0.90f),
      pressedBg: new Color(0.12f, 0.09f, 0.18f, 0.90f),
      disabledBg: new Color(0.12f, 0.09f, 0.18f, 0.90f),
      border: new Color(0.42f, 0.30f, 0.58f, 0.68f),
      disabledBorder: new Color(0.42f, 0.30f, 0.58f, 0.68f),
      borderWidth: 2);

    _overrideBranchBadgeStyle = MakeBox(
      new Color(0.20f, 0.10f, 0.32f, 0.95f),
      new Color(0.88f, 0.70f, 0.40f, 0.92f),
      cornerRadius: 8,
      borderWidth: 1,
      padX: 8,
      padY: 4);

    _branchBadgeStyles.Clear();
    foreach (var branch in BRANCH_ORDER) {
      var accent = BRANCH_ACCENTS.GetValueOrDefault(branch, new Color(0.6f, 0.7f, 0.9f));
      _branchBadgeStyles[branch] = MakeBox(
        new Color(accent.R * 0.18f, accent.G * 0.18f, accent.B * 0.18f, 0.90f),
        new Color(accent.R, accent.G, accent.B, 0.65f),
        cornerRadius: 8,
        borderWidth: 1,
        padX: 8,
        padY: 4);
    }
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;

    InitStyleCache();
    SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    MouseFilter = MouseFilterEnum.Stop;

    // Dimmed backdrop (click outside modal to close)
    var backdrop = new ColorRect {
      Color = new Color(10f / 255f, 14f / 255f, 24f / 255f, 0.78f),
      MouseFilter = MouseFilterEnum.Stop,
    };
    backdrop.GuiInput += @event => {
      if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) {
        SoundManager.Instance?.PlayClick();
        Close();
      }
    };
    AddChild(backdrop);
    backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    // Centered modal container
    var center = new CenterContainer {
      MouseFilter = MouseFilterEnum.Ignore,
    };
    AddChild(center);
    center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var panel = new PanelContainer {
      MouseFilter = MouseFilterEnum.Stop,
      CustomMinimumSize = new Vector2(856, 0),
    };
    var panelStyle = MakeBox(
      new Color(0.07f, 0.10f, 0.16f, 0.97f),
      new Color(0.26f, 0.36f, 0.52f, 0.85f),
      cornerRadius: 14,
      borderWidth: 1,
      padX: 20,
      padY: 12);
    panelStyle.ShadowColor = new Color(0f, 0f, 0f, 0.55f);
    panelStyle.ShadowSize = 20;
    panel.AddThemeStyleboxOverride("panel", panelStyle);
    center.AddChild(panel);

    var root = new VBoxContainer();
    root.AddThemeConstantOverride("separation", 8);
    panel.AddChild(root);

    // Header
    var header = new HBoxContainer();
    header.AddThemeConstantOverride("separation", 12);
    root.AddChild(header);

    var titleBox = new VBoxContainer();
    titleBox.AddThemeConstantOverride("separation", 1);
    header.AddChild(titleBox);

    var title = new Label { Text = "Technology Tree" };
    title.AddThemeFontSizeOverride("font_size", 20);
    title.AddThemeColorOverride("font_color", new Color(0.95f, 0.97f, 1.0f));
    titleBox.AddChild(title);

    _turnHintLabel = new Label { Text = "" };
    _turnHintLabel.AddThemeFontSizeOverride("font_size", 12);
    titleBox.AddChild(_turnHintLabel);

    var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    header.AddChild(spacer);

    // Stars pill
    var starsPill = MakePill(new Color(0.16f, 0.14f, 0.08f, 0.95f), new Color(0.86f, 0.66f, 0.18f, 0.80f));
    _starsLabel = new Label { Text = "★ 0" };
    _starsLabel.AddThemeFontSizeOverride("font_size", 15);
    _starsLabel.AddThemeColorOverride("font_color", new Color(0.99f, 0.82f, 0.28f));
    starsPill.AddChild(_starsLabel);
    header.AddChild(starsPill);

    // Cities pill
    var citiesPill = MakePill(new Color(0.10f, 0.15f, 0.24f, 0.95f), new Color(0.32f, 0.44f, 0.62f, 0.75f));
    citiesPill.TooltipText = "Tech cost = Owned Cities × (Tier + 1) + 4";
    _citiesLabel = new Label { Text = "0 Cities" };
    _citiesLabel.AddThemeFontSizeOverride("font_size", 13);
    _citiesLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.86f, 0.96f));
    citiesPill.AddChild(_citiesLabel);
    header.AddChild(citiesPill);

    // Close button
    var closeBtn = new Button {
      Text = "✕",
      CustomMinimumSize = new Vector2(36, 34),
      MouseDefaultCursorShape = CursorShape.PointingHand,
    };
    closeBtn.AddThemeFontSizeOverride("font_size", 16);
    closeBtn.AddThemeColorOverride("font_color", new Color(0.85f, 0.88f, 0.94f));
    ApplyNodeStyle(closeBtn,
      bg: new Color(0.14f, 0.18f, 0.26f, 0.95f),
      hoverBg: new Color(0.58f, 0.20f, 0.24f, 0.95f),
      pressedBg: new Color(0.46f, 0.14f, 0.18f, 0.95f),
      disabledBg: new Color(0.14f, 0.18f, 0.26f, 0.50f),
      border: new Color(0.30f, 0.38f, 0.52f, 0.70f),
      disabledBorder: new Color(0.24f, 0.28f, 0.36f, 0.40f));
    closeBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      Close();
    };
    header.AddChild(closeBtn);

    root.AddChild(MakeDivider());

    // Column headers
    var colHeader = new HBoxContainer();
    colHeader.AddThemeConstantOverride("separation", 8);
    root.AddChild(colHeader);
    colHeader.AddChild(MakeColumnLabel("BRANCH", BADGE_WIDTH));
    colHeader.AddChild(MakeColumnLabel("TIER 1", NODE_WIDTH));
    colHeader.AddChild(MakeColumnLabel("", 24));
    colHeader.AddChild(MakeColumnLabel("TIER 2", NODE_WIDTH));
    colHeader.AddChild(MakeColumnLabel("", 24));
    colHeader.AddChild(MakeColumnLabel("TIER 3", NODE_WIDTH));

    // 5-branch tree rows inside a ScrollContainer sized to fit cleanly inside 1280x720
    var rowsHeight = (BRANCH_ORDER.Length * ((NODE_HEIGHT * 2) + PAIR_GAP)) + ((BRANCH_ORDER.Length - 1) * ROW_GAP);
    var scroll = new ScrollContainer {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
      VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
      CustomMinimumSize = new Vector2(0, Math.Min(rowsHeight, 440)),
    };
    root.AddChild(scroll);

    var rowsBox = new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    };
    rowsBox.AddThemeConstantOverride("separation", ROW_GAP);
    scroll.AddChild(rowsBox);

    foreach (var branch in BRANCH_ORDER)
      rowsBox.AddChild(BuildBranchRow(branch));

    root.AddChild(MakeDivider());

    // Hover description bar
    var descBar = new PanelContainer();
    descBar.AddThemeStyleboxOverride("panel", MakeBox(
      new Color(0.05f, 0.07f, 0.12f, 0.90f),
      new Color(0.20f, 0.28f, 0.42f, 0.65f),
      cornerRadius: 8,
      borderWidth: 1,
      padX: 12,
      padY: 6));
    root.AddChild(descBar);

    _descriptionLabel = new Label {
      Text = "Hover over any technology to see what it unlocks.",
      AutowrapMode = TextServer.AutowrapMode.WordSmart,
      CustomMinimumSize = new Vector2(0, 18),
    };
    _descriptionLabel.AddThemeFontSizeOverride("font_size", 12);
    _descriptionLabel.AddThemeColorOverride("font_color", new Color(0.74f, 0.82f, 0.92f));
    descBar.AddChild(_descriptionLabel);
  }

  private HBoxContainer BuildBranchRow(BranchType branch) {
    var row = new HBoxContainer();
    row.AddThemeConstantOverride("separation", 8);

    // Branch badge
    var badge = new PanelContainer {
      CustomMinimumSize = new Vector2(BADGE_WIDTH, 32),
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    var badgeLabel = new Label {
      Text = branch.ToString(),
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
      ClipText = false,
    };
    badgeLabel.AddThemeFontSizeOverride("font_size", 12);
    ApplyBranchBadgeStyle(branch, badge, badgeLabel, isOverride: false);
    badge.AddChild(badgeLabel);
    row.AddChild(badge);
    _branchBadgePanels[branch] = badge;
    _branchBadgeLabels[branch] = badgeLabel;

    var buttons = new Button[SubTreeTech.MAX_NODES];
    var titles = new Label[SubTreeTech.MAX_NODES];
    var statuses = new Label[SubTreeTech.MAX_NODES];
    var arrows = new Label[3];

    // Tier 0 (slot 0)
    buttons[0] = CreateNodeButton(branch, 0, out titles[0], out statuses[0]);
    buttons[0].SizeFlagsVertical = SizeFlags.ShrinkCenter;
    row.AddChild(buttons[0]);

    // Arrow slot 0 -> Tier 1
    arrows[0] = MakeArrowLabel(NODE_HEIGHT);
    arrows[0].SizeFlagsVertical = SizeFlags.ShrinkCenter;
    row.AddChild(arrows[0]);

    // Tier 1 (slots 1 & 2 stacked)
    var tier1Box = new VBoxContainer();
    tier1Box.AddThemeConstantOverride("separation", PAIR_GAP);
    buttons[1] = CreateNodeButton(branch, 1, out titles[1], out statuses[1]);
    buttons[2] = CreateNodeButton(branch, 2, out titles[2], out statuses[2]);
    tier1Box.AddChild(buttons[1]);
    tier1Box.AddChild(buttons[2]);
    row.AddChild(tier1Box);

    // Stacked arrows aligned with slot 1 -> slot 3 and slot 2 -> slot 4
    var arrowBox = new VBoxContainer();
    arrowBox.AddThemeConstantOverride("separation", PAIR_GAP);
    arrows[1] = MakeArrowLabel(NODE_HEIGHT);
    arrows[2] = MakeArrowLabel(NODE_HEIGHT);
    arrowBox.AddChild(arrows[1]);
    arrowBox.AddChild(arrows[2]);
    row.AddChild(arrowBox);

    // Tier 2 (slots 3 & 4 stacked, aligned with parents)
    var tier2Box = new VBoxContainer();
    tier2Box.AddThemeConstantOverride("separation", PAIR_GAP);
    buttons[3] = CreateNodeButton(branch, 3, out titles[3], out statuses[3]);
    buttons[4] = CreateNodeButton(branch, 4, out titles[4], out statuses[4]);
    tier2Box.AddChild(buttons[3]);
    tier2Box.AddChild(buttons[4]);
    row.AddChild(tier2Box);

    _nodeButtons[branch] = buttons;
    _nodeTitleLabels[branch] = titles;
    _nodeStatusLabels[branch] = statuses;
    _arrowLabels[branch] = arrows;
    return row;
  }

  private Button CreateNodeButton(BranchType branch, int slotIndex, out Label titleLabel, out Label statusLabel) {
    var btn = new Button {
      CustomMinimumSize = new Vector2(NODE_WIDTH, NODE_HEIGHT),
      ClipText = false,
      FocusMode = FocusModeEnum.None,
    };

    var content = new VBoxContainer {
      MouseFilter = MouseFilterEnum.Ignore,
      Alignment = BoxContainer.AlignmentMode.Center,
    };
    content.AddThemeConstantOverride("separation", -1);
    btn.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    titleLabel = new Label {
      HorizontalAlignment = HorizontalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore,
      ClipText = true,
    };
    titleLabel.AddThemeFontSizeOverride("font_size", 12);
    content.AddChild(titleLabel);

    statusLabel = new Label {
      HorizontalAlignment = HorizontalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore,
      ClipText = true,
    };
    statusLabel.AddThemeFontSizeOverride("font_size", 10);
    content.AddChild(statusLabel);

    var key = (branch, slotIndex);
    btn.Pressed += () => {
      if (_state == null || !_state.IsMyTurn) return;
      if (_slotTechIds.TryGetValue(key, out var techId) && _nodeInfoById.TryGetValue(techId, out var info) &&
          info.CanResearch && info.CanAfford)
        OnResearchRequested?.Invoke(techId);
    };
    btn.MouseEntered += () => UpdateDescriptionForSlot(branch, slotIndex);
    return btn;
  }

  private void UpdateDescriptionForSlot(BranchType branch, int slotIndex) {
    if (!_slotTechIds.TryGetValue((branch, slotIndex), out var techId)) return;
    if (!_nodeInfoById.TryGetValue(techId, out var info)) return;

    var isOverride = !string.IsNullOrEmpty(info.Id) && IsTribeOverrideTech(info.Id);
    var prefix = isOverride ? "✦ " : "";
    var special = isOverride ? " • Tribe Special" : "";
    var suffix = info.Researched
      ? "Researched"
      : info.CanResearch
        ? $"★ {info.Cost}"
        : $"Locked • ★ {info.Cost}";
    _descriptionLabel.Text = $"{prefix}{info.Name} ({suffix}{special}) — {info.Description}";
  }

  private static bool IsTribeOverrideTech(string techId) =>
    techId is "forest_magic" or "sanctuary" or "dragon_taming";

  private void ApplyBranchBadgeStyle(BranchType branch, PanelContainer badge, Label badgeLabel, bool isOverride) {
    if (isOverride) {
      badge.AddThemeStyleboxOverride("panel", _overrideBranchBadgeStyle);
      badgeLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.86f, 0.98f));
      return;
    }

    var accent = BRANCH_ACCENTS.GetValueOrDefault(branch, new Color(0.6f, 0.7f, 0.9f));
    badge.AddThemeStyleboxOverride("panel", _branchBadgeStyles[branch]);
    badgeLabel.AddThemeColorOverride("font_color", accent.Lightened(0.18f));
  }

  private static Label MakeColumnLabel(string text, float width) {
    var label = new Label {
      Text = text,
      CustomMinimumSize = new Vector2(width, 0),
      HorizontalAlignment = HorizontalAlignment.Center,
    };
    label.AddThemeFontSizeOverride("font_size", 10);
    label.AddThemeColorOverride("font_color", new Color(0.54f, 0.64f, 0.78f));
    return label;
  }

  private static Label MakeArrowLabel(float height) {
    var label = new Label {
      Text = "→",
      CustomMinimumSize = new Vector2(24, height),
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
    };
    label.AddThemeFontSizeOverride("font_size", 18);
    label.AddThemeColorOverride("font_color", new Color(0.38f, 0.48f, 0.64f));
    return label;
  }

  private static void SetArrowColor(Label arrow, bool unlocked) {
    arrow.AddThemeColorOverride("font_color",
      unlocked ? new Color(0.42f, 0.86f, 0.58f) : new Color(0.30f, 0.36f, 0.48f));
  }

  private static PanelContainer MakePill(Color bg, Color border) {
    var pill = new PanelContainer {
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };
    pill.AddThemeStyleboxOverride("panel", MakeBox(bg, border, cornerRadius: 16, borderWidth: 1, padX: 12, padY: 4));
    return pill;
  }

  private static ColorRect MakeDivider() => new() {
    Color = new Color(0.24f, 0.32f, 0.46f, 0.55f),
    CustomMinimumSize = new Vector2(0, 1),
    MouseFilter = MouseFilterEnum.Ignore,
  };

  private static ButtonStyleSet MakeNodeStyleSet(
    Color bg,
    Color hoverBg,
    Color pressedBg,
    Color disabledBg,
    Color border,
    Color disabledBorder,
    int borderWidth = 1) => new(
    MakeBox(bg, border, 8, borderWidth, 6, 3),
    MakeBox(hoverBg, border.Lightened(0.18f), 8, 2, 6, 3),
    MakeBox(pressedBg, border, 8, 2, 6, 3),
    MakeBox(disabledBg, disabledBorder, 8, borderWidth, 6, 3));

  private static void ApplyButtonStyleSet(Button btn, in ButtonStyleSet styles) {
    btn.AddThemeStyleboxOverride("normal", styles.Normal);
    btn.AddThemeStyleboxOverride("hover", styles.Hover);
    btn.AddThemeStyleboxOverride("pressed", styles.Pressed);
    btn.AddThemeStyleboxOverride("disabled", styles.Disabled);
    btn.AddThemeStyleboxOverride("focus", EMPTY_FOCUS);
  }

  private static void ApplyNodeStyle(
    Button btn,
    Color bg,
    Color hoverBg,
    Color pressedBg,
    Color disabledBg,
    Color border,
    Color disabledBorder,
    int borderWidth = 1) =>
    ApplyButtonStyleSet(btn, MakeNodeStyleSet(bg, hoverBg, pressedBg, disabledBg, border, disabledBorder, borderWidth));

  private static StyleBoxFlat MakeBox(Color bg, Color border, int cornerRadius, int borderWidth, float padX, float padY) {
    var style = new StyleBoxFlat {
      BgColor = bg,
      BorderColor = border,
      ContentMarginLeft = padX,
      ContentMarginRight = padX,
      ContentMarginTop = padY,
      ContentMarginBottom = padY,
    };
    style.SetCornerRadiusAll(cornerRadius);
    style.SetBorderWidthAll(borderWidth);
    return style;
  }
}
