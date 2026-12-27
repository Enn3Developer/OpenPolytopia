namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>The form for a new profile, or for one that needs its password again: which server, and who.</summary>
internal sealed class AccountForm {
  private readonly Session _session = Session.Current;
  private readonly List<ServerAddress> _servers = [];
  private readonly OptionButton _serverButton;
  private readonly Control _serverRow;
  private readonly LineEdit _server, _username, _password;

  public Control View { get; }
  /// <summary>What it means if the server says no to what the player has just asked; nothing if they haven't asked for anything.</summary>
  public string? Refusal { get; set; }

  /// <summary>Something to say about how it goes, and in which color.</summary>
  public event Action<string, Color>? Said;
  /// <summary>Another server than before has been chosen.</summary>
  public event Action? ServerChanged;

  /// <param name="page">The screen with all of it.</param>
  public AccountForm(Node page) {
    T Find<T>(string name) where T : Node => page.GetNode<T>($"%{name}");
    (View, _serverButton, _serverRow) = (Find<Control>("FormView"), Find<OptionButton>("ServerButton"), Find<Control>("ServerRow"));
    (_server, _username, _password) = (Find<LineEdit>("ServerEdit"), Find<LineEdit>("UsernameEdit"), Find<LineEdit>("PasswordEdit"));
    Find<TextureRect>("ServerToken").Texture = PortraitStudio.Token("signpost");
    _serverButton.ItemSelected += OnServerSelected;
    _server.TextSubmitted += _ => ConnectToWrittenServer();
    _username.TextSubmitted += _ => _password.GrabFocus();
    _password.TextSubmitted += _ => LogIn();
    void Wire(string name, Action pressed) => Find<Button>(name).Pressed += () => {
      SoundManager.Instance?.PlayClick();
      pressed();
    };
    Wire("ConnectButton", () => ConnectToWrittenServer());
    Wire("LoginButton", LogIn);
    Wire("RegisterButton", () => Submit("Registering...", "Someone already has that name", _session.Register));
  }

  /// <param name="profile">Whose password is needed; nobody's if it's a new one.</param>
  public void Open(Profile? profile) {
    _serverRow.Visible = false;
    (_username.Text, _password.Text) = (profile?.Name ?? "", "");
    Choose(profile?.Server ?? (_session.AtHome ? ServerAddress.Official : _session.Server));
    (_username.Text.Length > 0 ? _password : _username).GrabFocus();
  }

  public void ForgetPassword() => _password.Text = "";

  // Servers -------------------------------------------------------------------------------------------------------------------------------

  /// <summary>The server that the game comes with, the ones of the profiles, and the way to any other.</summary>
  private void ListServers() {
    _servers.Clear();
    _servers.AddRange(Profiles.All.Select(profile => profile.Server).Where(server => !server.IsHere).Prepend(ServerAddress.Official).Distinct());
    if (!_serverRow.Visible && !_servers.Contains(_session.Server)) _servers.Add(_session.Server);
    _serverButton.Clear();
    foreach (var server in _servers) _serverButton.AddItem(server == ServerAddress.Official ? $"{server} (official)" : server.ToString());
    _serverButton.AddSeparator();
    _serverButton.AddItem("+ Add Server");
    // This one is something to do, not one of the choices.
    _serverButton.GetPopup().SetItemAsCheckable(_serverButton.ItemCount - 1, false);
    _serverButton.Select(_serverRow.Visible ? _serverButton.ItemCount - 1 : _servers.IndexOf(_session.Server));
  }

  private void OnServerSelected(long index) {
    SoundManager.Instance?.PlayClick();
    _serverRow.Visible = index >= _servers.Count;
    if (_serverRow.Visible) {
      _server.Clear();
      _server.GrabFocus();
    }
    else Choose(_servers[(int)index]);
  }

  private bool ConnectToWrittenServer() {
    if (!ServerAddress.TryParse(_server.Text, out var server)) {
      Said?.Invoke("That's not a server address. Try something like play.example.com", UiTheme.Danger);
      _server.GrabFocus();
      return false;
    }
    _server.Text = server.ToString();
    Choose(server);
    if (_session.Connected) CloseServerRow();
    return true;
  }

  private void Choose(ServerAddress server) {
    if (server != _session.Server || _session.Away) {
      ServerChanged?.Invoke();
      _session.ConnectTo(server);
    }
    if (_session.Connected) Said?.Invoke($"Connected to {server}", UiTheme.Success);
    else Said?.Invoke($"Connecting to {server}...", UiTheme.Brass);
    ListServers();
  }

  /// <summary>The server has answered: from now on it's in the list like the others.</summary>
  public void Greet() {
    if (_serverRow.Visible && ServerAddress.TryParse(_server.Text, out var written) && written == _session.Server) CloseServerRow();
    if (View.Visible) Said?.Invoke($"Connected to {_session.Server}", UiTheme.Success);
  }

  private void CloseServerRow() {
    _serverRow.Visible = false;
    ListServers();
    if (_username.Text.Length == 0) _username.GrabFocus();
  }

  // Accounts ------------------------------------------------------------------------------------------------------------------------------

  private void LogIn() => Submit("Logging in...", "Wrong username or password", _session.Login);

  private void Submit(string status, string refusal, Action<string, string> action) {
    var (username, password) = (_username.Text.Trim(), _password.Text);
    if (!AccountRules.IsUsername(username)) {
      Said?.Invoke($"Use {AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, numbers, or underscores for your username", UiTheme.Danger);
      return;
    }
    if (!AccountRules.IsPassword(password)) {
      Said?.Invoke($"Use {AccountRules.MIN_PASSWORD_LENGTH} to {AccountRules.MAX_PASSWORD_LENGTH} characters for your password", UiTheme.Danger);
      return;
    }
    // Whoever has written a server wants that one, even without pressing the button next to it.
    if (_serverRow.Visible && _server.Text.Trim().Length > 0 && !ConnectToWrittenServer()) return;
    Refusal = refusal;
    // Between one attempt and the next there is nobody to tell.
    if (!_session.Reaching) _session.ConnectTo(_session.Server);
    Said?.Invoke(_session.Connected ? status : $"{status} (connecting to {_session.Server})", UiTheme.Brass);
    action(username, password);
  }
}
