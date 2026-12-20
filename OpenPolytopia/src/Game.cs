namespace OpenPolytopia;

using System;
using Common.Network;
using Godot;

/// <summary>Login screen; authenticates the player and transitions to the lobby scene.</summary>
public partial class Game : Control {
  [Export] public PackedScene? LobbyScene;

  private NetworkNode _network = null!;
  private LineEdit _serverEdit = null!, _usernameEdit = null!, _passwordEdit = null!;
  private Label _statusLabel = null!;
  private bool _switching;

  public override void _Ready() {
    const string root = "CenterContainer/VBoxContainer";
    _serverEdit = GetNode<LineEdit>($"{root}/ServerContainer/ServerEdit");
    _usernameEdit = GetNode<LineEdit>($"{root}/UsernameEdit");
    _passwordEdit = GetNode<LineEdit>($"{root}/PasswordEdit");
    _statusLabel = GetNode<Label>($"{root}/StatusLabel");
    GetNode<Button>($"{root}/ServerContainer/ConnectButton").Pressed += ConnectToEnteredServer;
    _serverEdit.TextSubmitted += _ => ConnectToEnteredServer();
    GetNode<Button>($"{root}/ButtonsContainer/LoginButton").Pressed += () => Submit("Logging in...", _network.Login);
    GetNode<Button>($"{root}/ButtonsContainer/RegisterButton").Pressed += () => Submit("Registering...", _network.Register);

    _network = NetworkNode.Instance!;
    var (host, port) = _network.CurrentServerAddress;
    _serverEdit.Text = FormatAddress(host, port);
    _statusLabel.Text = _network.Connected ? $"Connected to {host}:{port}" : $"Connecting to {host}:{port}...";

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
    if (!TryParseServerAddress(_serverEdit.Text, NetworkConstants.DEFAULT_PORT, out var host, out var port)) {
      _statusLabel.Text = "Invalid server address (use host or host:port)";
      return;
    }
    _serverEdit.Text = FormatAddress(host, port);
    _statusLabel.Text = $"Connecting to {host}:{port}...";
    _network.ConnectTo(host, port);
  }

  private void Submit(string status, Action<string, string> action) {
    var username = _usernameEdit.Text.Trim();
    var password = _passwordEdit.Text;
    if (!NetworkNode.IsValidUsername(username)) {
      _statusLabel.Text = $"The username must be {NetworkNode.MIN_USERNAME_LENGTH} to {NetworkNode.MAX_USERNAME_LENGTH} letters, digits and underscores";
      return;
    }
    if (!NetworkNode.IsValidPassword(password)) {
      _statusLabel.Text = $"The password must be {NetworkNode.MIN_PASSWORD_LENGTH} to {NetworkNode.MAX_PASSWORD_LENGTH} characters";
      return;
    }
    if (!TryParseServerAddress(_serverEdit.Text, NetworkConstants.DEFAULT_PORT, out var host, out var port)) {
      _statusLabel.Text = "Invalid server address (use host or host:port)";
      return;
    }
    var current = _network.CurrentServerAddress;
    if (!string.Equals(host, current.Host, StringComparison.OrdinalIgnoreCase) || port != current.Port) {
      _serverEdit.Text = FormatAddress(host, port);
      _network.ConnectTo(host, port);
    }
    _statusLabel.Text = _network.Connected ? status : $"{status} (connecting to {host}:{port})";
    action(username, password);
  }

  private static string FormatAddress(string host, int port) =>
    host.Contains(':') && !host.StartsWith('[') ? $"[{host}]:{port}" : $"{host}:{port}";

  private static bool TryParseServerAddress(string input, int defaultPort, out string host, out int port) {
    host = "";
    port = defaultPort;
    var trimmed = input.Trim();
    if (trimmed.Length == 0) return false;

    if (trimmed.StartsWith('[')) {
      var close = trimmed.IndexOf(']');
      if (close <= 1) return false;
      host = trimmed[1..close];
      var rest = trimmed[(close + 1)..];
      if (rest.Length == 0) return true;
      if (!rest.StartsWith(':')) return false;
      return int.TryParse(rest[1..], out port) && port is > 0 and <= ushort.MaxValue;
    }

    var colon = trimmed.LastIndexOf(':');
    if (colon < 0) {
      host = trimmed;
      return true;
    }
    if (trimmed.IndexOf(':') != colon) return false;
    host = trimmed[..colon].Trim();
    if (host.Length == 0) return false;
    return int.TryParse(trimmed[(colon + 1)..], out port) && port is > 0 and <= ushort.MaxValue;
  }

  private void OnNetworkConnected() {
    var (host, port) = _network.CurrentServerAddress;
    _statusLabel.Text = $"Connected to {host}:{port}";
  }
  private void OnNetworkDisconnected() {
    var (host, port) = _network.CurrentServerAddress;
    _statusLabel.Text = $"Disconnected from {host}:{port}";
  }

  private void OnAuthenticated(bool ok) {
    if (!ok) {
      _statusLabel.Text = _network.AuthenticationRetryable
        ? "Server busy. Please try again shortly."
        : "The server refused these credentials";
      return;
    }
    _passwordEdit.Text = "";
    if (LobbyScene == null || _switching) return;
    _switching = true;
    GetTree().ChangeSceneToPacked(LobbyScene);
  }
}
