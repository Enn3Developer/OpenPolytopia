namespace OpenPolytopia;

using System;
using Common.Network;
using Godot;

/// <summary>Login screen; authenticates the player and transitions to the lobby scene.</summary>
public partial class Game : Control {
  [Export] public PackedScene? LobbyScene;

  private static readonly Color BG_DARK = new(15f / 255f, 23f / 255f, 42f / 255f); // #0F172A
  private static readonly Color CARD_BG = new(17f / 255f, 24f / 255f, 39f / 255f, 0.96f); // #111827
  private static readonly Color INPUT_BG = new(11f / 255f, 18f / 255f, 32f / 255f); // #0B1220
  private static readonly Color BORDER_SLATE = new(51f / 255f, 65f / 255f, 85f / 255f); // #334155
  private static readonly Color SKY_ACCENT = new(56f / 255f, 189f / 255f, 248f / 255f); // #38BDF8
  private static readonly Color EMERALD_ACCENT = new(52f / 255f, 211f / 255f, 153f / 255f); // #34D399
  private static readonly Color AMBER_STATUS = new(251f / 255f, 191f / 255f, 36f / 255f); // #FBBF24
  private static readonly Color ERROR_STATUS = new(248f / 255f, 113f / 255f, 113f / 255f); // #F87171
  private static readonly Color TEXT_LIGHT = new(241f / 255f, 245f / 255f, 249f / 255f);
  private static readonly Color TEXT_SLATE = new(203f / 255f, 213f / 255f, 225f / 255f);
  private static readonly Color TEXT_MUTED = new(100f / 255f, 116f / 255f, 139f / 255f);

  private NetworkNode _network = null!;
  private LineEdit _serverEdit = null!, _usernameEdit = null!, _passwordEdit = null!;
  private Label _statusLabel = null!;
  private bool _switching;

  public override void _Ready() {
    const string root = "CenterContainer/VBoxContainer";
    var titleLabel = GetNode<Label>("Label");
    var centerContainer = GetNode<CenterContainer>("CenterContainer");
    var vbox = GetNode<VBoxContainer>(root);
    _serverEdit = GetNode<LineEdit>($"{root}/ServerContainer/ServerEdit");
    _usernameEdit = GetNode<LineEdit>($"{root}/UsernameEdit");
    _passwordEdit = GetNode<LineEdit>($"{root}/PasswordEdit");
    _statusLabel = GetNode<Label>($"{root}/StatusLabel");
    var connectButton = GetNode<Button>($"{root}/ServerContainer/ConnectButton");
    var loginButton = GetNode<Button>($"{root}/ButtonsContainer/LoginButton");
    var registerButton = GetNode<Button>($"{root}/ButtonsContainer/RegisterButton");

    connectButton.Pressed += ConnectToEnteredServer;
    _serverEdit.TextSubmitted += _ => ConnectToEnteredServer();
    _usernameEdit.TextSubmitted += _ => _passwordEdit.GrabFocus();
    _passwordEdit.TextSubmitted += _ => Submit("Logging in...", _network.Login);
    loginButton.Pressed += () => Submit("Logging in...", _network.Login);
    registerButton.Pressed += () => Submit("Registering...", _network.Register);

    ApplyTheme(titleLabel, centerContainer, vbox, connectButton, loginButton, registerButton);

    _network = NetworkNode.Instance!;
    var display = FormatCurrentAddress();
    _serverEdit.PlaceholderText = "poly.enn3.ovh";
    _serverEdit.Text = display;
    SetStatus(
      _network.Connected ? $"Connected to {display}" : $"Connecting to {display}...",
      _network.Connected ? EMERALD_ACCENT : AMBER_STATUS);

    _network.OnAuthenticated += OnAuthenticated;
    _network.OnConnected += OnNetworkConnected;
    _network.OnDisconnected += OnNetworkDisconnected;
    if (_network.Authenticated) OnAuthenticated(true);
  }

  public override void _ExitTree() {
    base._ExitTree();
    _network.OnAuthenticated -= OnAuthenticated;
    _network.OnConnected -= OnNetworkConnected;
    _network.OnDisconnected -= OnNetworkDisconnected;
  }

  private void ConnectToEnteredServer() {
    if (!TryParseServerAddress(_serverEdit.Text, NetworkConstants.DEFAULT_PORT, out var host, out var port, out var hasExplicitPort)) {
      SetStatus("Invalid server address (use host or host:port)", ERROR_STATUS);
      return;
    }
    if (hasExplicitPort) {
      _serverEdit.Text = FormatAddress(host, port);
      SetStatus($"Connecting to {host}:{port}...", AMBER_STATUS);
      _network.ConnectTo(host, port);
    }
    else {
      _serverEdit.Text = host;
      SetStatus($"Connecting to {host}...", AMBER_STATUS);
      _network.ConnectToHost(host);
    }
  }

  private void Submit(string status, Action<string, string> action) {
    var username = _usernameEdit.Text.Trim();
    var password = _passwordEdit.Text;
    if (!NetworkNode.IsValidUsername(username)) {
      SetStatus($"The username must be {NetworkNode.MIN_USERNAME_LENGTH} to {NetworkNode.MAX_USERNAME_LENGTH} letters, digits and underscores", ERROR_STATUS);
      return;
    }
    if (!NetworkNode.IsValidPassword(password)) {
      SetStatus($"The password must be {NetworkNode.MIN_PASSWORD_LENGTH} to {NetworkNode.MAX_PASSWORD_LENGTH} characters", ERROR_STATUS);
      return;
    }
    if (!TryParseServerAddress(_serverEdit.Text, NetworkConstants.DEFAULT_PORT, out var host, out var port, out var hasExplicitPort)) {
      SetStatus("Invalid server address (use host or host:port)", ERROR_STATUS);
      return;
    }
    var current = _network.CurrentServerAddress;
    var addressChanged = !string.Equals(host, current.Host, StringComparison.OrdinalIgnoreCase) ||
                         hasExplicitPort != _network.HasExplicitPort ||
                         (hasExplicitPort && port != current.Port);
    if (addressChanged) {
      if (hasExplicitPort) {
        _serverEdit.Text = FormatAddress(host, port);
        _network.ConnectTo(host, port);
      }
      else {
        _serverEdit.Text = host;
        _network.ConnectToHost(host);
      }
    }
    var label = hasExplicitPort ? FormatAddress(host, port) : host;
    SetStatus(_network.Connected ? status : $"{status} (connecting to {label})", AMBER_STATUS);
    action(username, password);
  }

  private string FormatCurrentAddress() {
    var (host, port) = _network.CurrentServerAddress;
    return _network.HasExplicitPort ? FormatAddress(host, port) : host;
  }

  private static string FormatAddress(string host, int port) =>
    host.Contains(':') && !host.StartsWith('[') ? $"[{host}]:{port}" : $"{host}:{port}";

  private static bool TryParseServerAddress(
    string input,
    int defaultPort,
    out string host,
    out int port,
    out bool hasExplicitPort) {
    host = "";
    port = defaultPort;
    hasExplicitPort = false;
    var trimmed = input.Trim();
    if (trimmed.Length == 0) return false;

    if (trimmed.StartsWith('[')) {
      var close = trimmed.IndexOf(']');
      if (close <= 1) return false;
      host = trimmed[1..close];
      var rest = trimmed[(close + 1)..];
      if (rest.Length == 0) return true;
      if (!rest.StartsWith(':')) return false;
      if (!int.TryParse(rest[1..], out port) || port is <= 0 or > ushort.MaxValue) return false;
      hasExplicitPort = true;
      return true;
    }

    var colon = trimmed.LastIndexOf(':');
    if (colon < 0) {
      host = trimmed;
      return true;
    }
    if (trimmed.IndexOf(':') != colon) return false;
    host = trimmed[..colon].Trim();
    if (host.Length == 0) return false;
    if (!int.TryParse(trimmed[(colon + 1)..], out port) || port is <= 0 or > ushort.MaxValue) return false;
    hasExplicitPort = true;
    return true;
  }

  private void OnNetworkConnected() {
    SetStatus($"Connected to {FormatCurrentAddress()}", EMERALD_ACCENT);
  }
  private void OnNetworkDisconnected() {
    SetStatus($"Disconnected from {FormatCurrentAddress()}", ERROR_STATUS);
  }

  private void OnAuthenticated(bool ok) {
    if (!ok) {
      if (_network.AuthenticationRetryable)
        SetStatus("Server busy. Please try again shortly.", AMBER_STATUS);
      else
        SetStatus("The server refused these credentials", ERROR_STATUS);
      return;
    }
    _passwordEdit.Text = "";
    if (LobbyScene == null || _switching) return;
    _switching = true;
    GetTree().ChangeSceneToPacked(LobbyScene);
  }

  private void SetStatus(string text, Color? color = null) {
    _statusLabel.Text = text;
    _statusLabel.AddThemeColorOverride("font_color", color ?? TEXT_SLATE);
  }

  private void ApplyTheme(
    Label titleLabel,
    CenterContainer centerContainer,
    VBoxContainer vbox,
    Button connectButton,
    Button loginButton,
    Button registerButton) {
    // Full-screen dark-slate backdrop behind everything.
    var bg = new ColorRect {
      Color = BG_DARK,
      MouseFilter = MouseFilterEnum.Ignore,
    };
    AddChild(bg);
    MoveChild(bg, 0);
    bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    // Crisp bright title with subtle dark drop shadow.
    titleLabel.AddThemeColorOverride("font_color", TEXT_LIGHT);
    titleLabel.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.65f));
    titleLabel.AddThemeConstantOverride("shadow_offset_x", 0);
    titleLabel.AddThemeConstantOverride("shadow_offset_y", 4);
    titleLabel.OffsetTop = 52;
    titleLabel.OffsetBottom = 140;

    // Wrap the form inside a sleek dark-slate card.
    var card = new PanelContainer();
    var cardStyle = MakeBox(CARD_BG, BORDER_SLATE, cornerRadius: 16, borderWidth: 1, padX: 32, padY: 26);
    cardStyle.ShadowColor = new Color(0f, 0f, 0f, 0.50f);
    cardStyle.ShadowSize = 24;
    card.AddThemeStyleboxOverride("panel", cardStyle);

    centerContainer.RemoveChild(vbox);
    vbox.AddThemeConstantOverride("separation", 14);
    card.AddChild(vbox);
    centerContainer.AddChild(card);

    var subtitle = new Label {
      Text = "Online Turn-Based Strategy",
      HorizontalAlignment = HorizontalAlignment.Center,
    };
    subtitle.AddThemeFontSizeOverride("font_size", 15);
    subtitle.AddThemeColorOverride("font_color", new Color(148f / 255f, 163f / 255f, 184f / 255f));
    vbox.AddChild(subtitle);
    vbox.MoveChild(subtitle, 0);

    var divider = new ColorRect {
      Color = new Color(51f / 255f, 65f / 255f, 85f / 255f, 0.75f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = MouseFilterEnum.Ignore,
    };
    vbox.AddChild(divider);
    vbox.MoveChild(divider, 1);

    StyleLineEdit(_serverEdit);
    StyleLineEdit(_usernameEdit);
    StyleLineEdit(_passwordEdit);

    StyleButton(connectButton,
      bg: new Color(30f / 255f, 41f / 255f, 59f / 255f),
      border: new Color(71f / 255f, 85f / 255f, 105f / 255f),
      textColor: TEXT_LIGHT,
      cornerRadius: 8,
      padX: 16,
      padY: 8);
    StyleButton(loginButton,
      bg: new Color(2f / 255f, 132f / 255f, 199f / 255f),
      border: SKY_ACCENT,
      textColor: Colors.White,
      cornerRadius: 10,
      padX: 20,
      padY: 10);
    StyleButton(registerButton,
      bg: new Color(5f / 255f, 150f / 255f, 105f / 255f),
      border: EMERALD_ACCENT,
      textColor: Colors.White,
      cornerRadius: 10,
      padX: 20,
      padY: 10);

    _statusLabel.AddThemeFontSizeOverride("font_size", 14);
    _statusLabel.AddThemeColorOverride("font_color", TEXT_SLATE);
  }

  private static void StyleLineEdit(LineEdit edit) {
    edit.AddThemeStyleboxOverride("normal", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 8, borderWidth: 1, padX: 12, padY: 8));
    edit.AddThemeStyleboxOverride("focus", MakeBox(INPUT_BG, SKY_ACCENT, cornerRadius: 8, borderWidth: 2, padX: 12, padY: 8));
    edit.AddThemeStyleboxOverride("read_only", MakeBox(INPUT_BG.Darkened(0.15f), BORDER_SLATE.Darkened(0.25f), cornerRadius: 8, borderWidth: 1, padX: 12, padY: 8));
    edit.AddThemeColorOverride("font_color", TEXT_LIGHT);
    edit.AddThemeColorOverride("font_placeholder_color", TEXT_MUTED);
    edit.AddThemeColorOverride("caret_color", SKY_ACCENT);
    edit.AddThemeColorOverride("selection_color", new Color(56f / 255f, 189f / 255f, 248f / 255f, 0.35f));
  }

  private static void StyleButton(Button btn, Color bg, Color border, Color textColor, int cornerRadius, float padX, float padY) {
    btn.FocusMode = FocusModeEnum.None;
    btn.MouseDefaultCursorShape = CursorShape.PointingHand;
    btn.AddThemeColorOverride("font_color", textColor);
    btn.AddThemeColorOverride("font_hover_color", Colors.White);
    btn.AddThemeColorOverride("font_pressed_color", Colors.White);
    btn.AddThemeColorOverride("font_disabled_color", TEXT_MUTED);
    btn.AddThemeStyleboxOverride("normal", MakeBox(bg, border, cornerRadius, 1, padX, padY));
    btn.AddThemeStyleboxOverride("hover", MakeBox(bg.Lightened(0.14f), border.Lightened(0.18f), cornerRadius, 1, padX, padY));
    btn.AddThemeStyleboxOverride("pressed", MakeBox(bg.Darkened(0.14f), border, cornerRadius, 1, padX, padY));
    btn.AddThemeStyleboxOverride("disabled", MakeBox(bg.Darkened(0.35f), BORDER_SLATE.Darkened(0.25f), cornerRadius, 1, padX, padY));
    btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
  }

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
