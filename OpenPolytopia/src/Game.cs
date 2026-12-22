namespace OpenPolytopia;

using System;
using Common.Network;
using Godot;

/// <summary>Login screen; authenticates the player and transitions to the lobby scene.</summary>
public partial class Game : Control {
  [Export] public PackedScene? LobbyScene;

  private NetworkNode _network = null!;
  private LineEdit _serverEdit = null!, _usernameEdit = null!, _passwordEdit = null!;
  private Button _serverButton = null!;
  private TextureRect _statusDot = null!;
  private Label _statusLabel = null!;
  private bool _switching;

  private static string Version => ProjectSettings.GetSetting("application/config/version").AsString();

  internal static string IncompatibleMessage =>
    $"This server plays another version of the game (this is {Version}): whichever is older has to be updated";

  public override void _Ready() {
    MusicPlayer.Instance?.Play(Mood.Menu);
    _serverEdit = GetNode<LineEdit>("%ServerEdit");
    _usernameEdit = GetNode<LineEdit>("%UsernameEdit");
    _passwordEdit = GetNode<LineEdit>("%PasswordEdit");
    _serverButton = GetNode<Button>("%ServerButton");
    _statusDot = GetNode<TextureRect>("%StatusDot");
    _statusLabel = GetNode<Label>("%StatusLabel");
    var serverRow = GetNode<Control>("%ServerRow");
    var connectButton = GetNode<Button>("%ConnectButton");
    var loginButton = GetNode<Button>("%LoginButton");
    var registerButton = GetNode<Button>("%RegisterButton");
    GetNode<TextureRect>("%Wordmark").Texture = PortraitStudio.Wordmark();
    GetNode<Label>("%VersionLabel").Text = $"Version {Version}";

    var settings = new SettingsWindow();
    AddChild(settings);
    settings.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    var settingsButton = GetNode<Button>("%SettingsButton");
    settingsButton.Dress(PortraitStudio.Token("gear"), 36);
    settingsButton.Pressed += settings.Open;

    _serverButton.Toggled += open => {
      serverRow.Visible = open;
      if (open) _serverEdit.GrabFocus();
    };
    connectButton.Pressed += ConnectToEnteredServer;
    _serverEdit.TextSubmitted += _ => ConnectToEnteredServer();
    _usernameEdit.TextSubmitted += _ => _passwordEdit.GrabFocus();
    _passwordEdit.TextSubmitted += _ => Submit("Logging in...", _network.Login);
    loginButton.Pressed += () => Submit("Logging in...", _network.Login);
    registerButton.Pressed += () => Submit("Registering...", _network.Register);

    foreach (var button in (Button[])[_serverButton, connectButton, loginButton, registerButton, settingsButton]) button.Pressed += () => SoundManager.Instance?.PlayClick();

    _network = NetworkNode.Instance!;
    var display = FormatCurrentAddress();
    _serverEdit.PlaceholderText = "poly.enn3.ovh";
    _serverEdit.Text = display;
    SetStatus(
      _network.Connected ? $"Connected to {display}" : $"Connecting to {display}...",
      _network.Connected ? UiTheme.Success : UiTheme.Brass);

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
      SetStatus("Invalid server address (use host or host:port)", UiTheme.Danger);
      return;
    }
    if (hasExplicitPort) {
      _serverEdit.Text = FormatAddress(host, port);
      SetStatus($"Connecting to {host}:{port}...", UiTheme.Brass);
      _network.ConnectTo(host, port);
    }
    else {
      _serverEdit.Text = host;
      SetStatus($"Connecting to {host}...", UiTheme.Brass);
      _network.ConnectToHost(host);
    }
  }

  private void Submit(string status, Action<string, string> action) {
    var username = _usernameEdit.Text.Trim();
    var password = _passwordEdit.Text;
    if (!NetworkNode.IsValidUsername(username)) {
      SetStatus($"The username must be {NetworkNode.MIN_USERNAME_LENGTH} to {NetworkNode.MAX_USERNAME_LENGTH} letters, digits and underscores", UiTheme.Danger);
      return;
    }
    if (!NetworkNode.IsValidPassword(password)) {
      SetStatus($"The password must be {NetworkNode.MIN_PASSWORD_LENGTH} to {NetworkNode.MAX_PASSWORD_LENGTH} characters", UiTheme.Danger);
      return;
    }
    if (!TryParseServerAddress(_serverEdit.Text, NetworkConstants.DEFAULT_PORT, out var host, out var port, out var hasExplicitPort)) {
      SetStatus("Invalid server address (use host or host:port)", UiTheme.Danger);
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
    SetStatus(_network.Connected ? status : $"{status} (connecting to {label})", UiTheme.Brass);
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
    SetStatus($"Connected to {FormatCurrentAddress()}", UiTheme.Success);
  }
  private void OnNetworkDisconnected() {
    SetStatus(_network.Incompatible ? IncompatibleMessage : $"Disconnected from {FormatCurrentAddress()}", UiTheme.Danger);
  }

  private void OnAuthenticated(bool ok) {
    if (!ok) {
      if (_network.AuthenticationRetryable)
        SetStatus("Server busy. Please try again shortly.", UiTheme.Brass);
      else
        SetStatus("The server refused these credentials", UiTheme.Danger);
      return;
    }
    _passwordEdit.Text = "";
    if (LobbyScene == null || _switching) return;
    _switching = true;
    GetTree().ChangeSceneToPacked(LobbyScene);
  }

  private void SetStatus(string text, Color color) {
    _statusLabel.Text = text;
    _statusDot.Modulate = color;
    _serverButton.Text = $"Server: {FormatCurrentAddress()}";
  }
}
