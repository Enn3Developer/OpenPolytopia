namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>
/// First screen: the profiles of this computer, or the form for a new one. As soon as the server recognizes the player it
/// leaves for the lobby.
/// </summary>
public partial class StartScreen : Control {
  private const float ROW_HEIGHT = 68f;
  /// <summary>With more profiles than this the list scrolls: half a row says that it goes on.</summary>
  private const float MOST_ROWS = 3.5f;

  [Export] public PackedScene? LobbyScene;

  private readonly List<ServerAddress> _servers = [];
  private readonly Question _question = new();
  private readonly Session _session = Session.Current;
  private Control _profilesView = null!, _formView = null!, _serverRow = null!, _status = null!;
  private ScrollContainer _profileScroll = null!;
  private VBoxContainer _profileRows = null!;
  private LineEdit _serverEdit = null!, _usernameEdit = null!, _passwordEdit = null!;
  private OptionButton _serverButton = null!;
  private Button _backButton = null!, _newButton = null!;
  private TextureRect _statusDot = null!;
  private Label _title = null!, _statusLabel = null!;
  /// <summary>What it means if the server says no to what the player has just asked.</summary>
  private string? _refusal;
  private bool _answered, _switching;

  private static string Version => ProjectSettings.GetSetting("application/config/version").AsString();

  private const string ELSEWHERE_MESSAGE = "You have sat down somewhere else. Press your name to come back here";

  internal static string IncompatibleMessage =>
    $"This server plays another version of the game (this is {Version}): whichever is older has to be updated";

  public override void _Ready() {
    MusicPlayer.Instance?.Play(Mood.Menu);
    _title = GetNode<Label>("%Title");
    _profilesView = GetNode<Control>("%ProfilesView");
    _profileScroll = GetNode<ScrollContainer>("%ProfileScroll");
    _profileRows = GetNode<VBoxContainer>("%ProfileRows");
    _formView = GetNode<Control>("%FormView");
    _serverButton = GetNode<OptionButton>("%ServerButton");
    _serverRow = GetNode<Control>("%ServerRow");
    _serverEdit = GetNode<LineEdit>("%ServerEdit");
    _usernameEdit = GetNode<LineEdit>("%UsernameEdit");
    _passwordEdit = GetNode<LineEdit>("%PasswordEdit");
    _status = GetNode<Control>("%Status");
    _statusDot = GetNode<TextureRect>("%StatusDot");
    _statusLabel = GetNode<Label>("%StatusLabel");
    _backButton = GetNode<Button>("%BackButton");
    var newButton = _newButton = GetNode<Button>("%NewProfileButton");
    var connectButton = GetNode<Button>("%ConnectButton");
    var loginButton = GetNode<Button>("%LoginButton");
    var registerButton = GetNode<Button>("%RegisterButton");
    GetNode<TextureRect>("%Wordmark").Texture = PortraitStudio.Wordmark();
    GetNode<Label>("%VersionLabel").Text = $"Version {Version}";

    var settings = new SettingsWindow(_parcelWindow);
    foreach (var layer in (Control[])[settings, _question, _parcelWindow]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    var settingsButton = GetNode<Button>("%SettingsButton");
    settingsButton.Dress(PortraitStudio.Token("gear"), 36);
    settingsButton.Pressed += settings.Open;
    settingsButton.LeaveRulebook("Rulebook");
    newButton.Dress(PortraitStudio.Token("stool"), 38);
    GetNode<TextureRect>("%ServerToken").Texture = PortraitStudio.Token("signpost");

    BuildHome();
    newButton.Pressed += () => ShowForm(null);
    _backButton.Pressed += GoBack;
    _serverButton.ItemSelected += OnServerSelected;
    connectButton.Pressed += () => ConnectToWrittenServer();
    _serverEdit.TextSubmitted += _ => ConnectToWrittenServer();
    _usernameEdit.TextSubmitted += _ => _passwordEdit.GrabFocus();
    _passwordEdit.TextSubmitted += _ => Login();
    loginButton.Pressed += Login;
    registerButton.Pressed += () => Submit("Registering...", "That username is already taken", _session.Register);
    foreach (var button in (Button[])[newButton, _backButton, connectButton, loginButton, registerButton, settingsButton]) button.Pressed += () => SoundManager.Instance?.PlayClick();

    _session.OnAuthenticated += OnAuthenticated;
    _session.OnConnected += OnNetworkConnected;
    _session.OnDisconnected += OnNetworkDisconnected;
    if (_session.Profile is { NeedsPassword: false } profile) {
      ShowProfiles();
      SetStatus(Joining(profile), UiTheme.Brass);
    }
    // Who has started the game for a server in particular knows where to go.
    else if (_session.Profile == null && (_session.Away ? Profiles.All.Count > 0 : ServerAddress.Asked == null)) ShowProfiles();
    else ShowForm(_session.Profile);
    if (_session.IsElsewhere) SetStatus(ELSEWHERE_MESSAGE, UiTheme.Brass);
    if (_session.Authenticated) OnAuthenticated(true);
    WaitForPost();
  }

  public override void _ExitTree() {
    base._ExitTree();
    if (Postman.Instance is { } postman) postman.Changed -= OnPost;
    _session.OnAuthenticated -= OnAuthenticated;
    _session.OnConnected -= OnNetworkConnected;
    _session.OnDisconnected -= OnNetworkDisconnected;
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (!_backButton.Visible || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    GoBack();
    GetViewport().SetInputAsHandled();
  }

  // Profiles --------------------------------------------------------------------------------------------------------

  /// <summary>Everybody who plays on this computer.</summary>
  private void ShowProfiles() {
    var profiles = Profiles.All;
    (_profilesView.Visible, _formView.Visible, _homeView.Visible, _backButton.Visible, _title.Text) = (true, false, false, false, "Take a seat");
    SetStatus("", UiTheme.Brass);
    Ui.Clear(_profileRows);
    foreach (var profile in profiles) _profileRows.AddChild(Row(profile));
    if (!profiles.Any(profile => profile.Server.IsHere)) _profileRows.AddChild(WayHome());
    // Once there is somebody in the list, one more is only a button away.
    if (profiles.Count == 0) _profileRows.AddChild(WayOut());
    _newButton.Visible = profiles.Count > 0;
    var rows = _profileRows.GetChildCount();
    var gap = _profileRows.GetThemeConstant("separation");
    _profileScroll.CustomMinimumSize = new Vector2(0f, (Mathf.Min(rows, MOST_ROWS) * (ROW_HEIGHT + gap)) - gap);
    // The edges of the cards stick out a little: there is no reason to cut them until something has to scroll.
    _profileScroll.ClipContents = rows > MOST_ROWS;
  }

  private HBoxContainer Row(Profile profile) {
    var name = Ui.Text(profile.Name.Length > 0 ? profile.Name : "Your account", "Strong").Sized(20);
    var server = Ui.Text(profile.Server.IsHere ? "On this computer" : profile.NeedsPassword ? $"{profile.Server}, with the password" : profile.Server.ToString(), "Caption");
    (name.ClipText, server.ClipText) = (true, true);
    var words = Ui.Column(-2, name, server).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var piece = Ui.Picture(Ui.PieceOf(profile.Name), 46f, 46f);
    piece.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    // The card is thick: its face ends a little before the bottom.
    var content = Ui.Margin(14, 0, 14, 6, Ui.Row(12, piece, words));
    var seat = Ui.Button("", "CardButton", () => Open(profile), tooltip: $"Play as {profile}").Grow();
    seat.CustomMinimumSize = new Vector2(0f, ROW_HEIGHT);
    seat.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    return Ui.Row(6, seat, Ui.IconButton("close", () => AskToForget(profile), "Forget this profile"));
  }

  private void Open(Profile profile) {
    if (profile.NeedsPassword && !profile.Server.IsHere) {
      ShowForm(profile);
      return;
    }
    (_refusal, _answered) = (null, false);
    SetStatus(Joining(profile), UiTheme.Brass);
    _session.Open(profile);
  }

  private static string Joining(Profile profile) => profile.Server.IsHere ? "Setting the table..." : $"Joining {profile.Server}...";

  private void AskToForget(Profile profile) =>
    _question.Ask("Forget profile", profile.Server.IsHere
      ? $"{profile.Name} goes away from this list. The matches stay on this computer: with the same name you will find them again."
      : $"{profile} goes away from this list, not from the server: to play with it again you will need the password.", "Forget", () => {
      if (_session.Profile?.IsSameAccount(profile) == true) _session.Leave();
      Profiles.Forget(profile);
      ShowProfiles();
    });

  private void GoBack() {
    _session.Leave();
    ShowProfiles();
  }

  // A new profile, or one that needs the password --------------------------------------------------------------------

  private void ShowForm(Profile? profile) {
    (_profilesView.Visible, _formView.Visible, _homeView.Visible, _backButton.Visible) = (false, true, false, true);
    _title.Text = profile == null && Profiles.All.Count > 0 ? "New profile" : "Take a seat";
    _serverRow.Visible = false;
    (_usernameEdit.Text, _passwordEdit.Text) = (profile?.Name ?? "", "");
    Choose(profile?.Server ?? (_session.AtHome ? ServerAddress.Official : _session.Server));
    (_usernameEdit.Text.Length > 0 ? _passwordEdit : _usernameEdit).GrabFocus();
  }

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
      _serverEdit.Clear();
      _serverEdit.GrabFocus();
    }
    else Choose(_servers[(int)index]);
  }

  private bool ConnectToWrittenServer() {
    if (!ServerAddress.TryParse(_serverEdit.Text, out var server)) {
      SetStatus("That is not an address. Try something like play.example.com", UiTheme.Danger);
      _serverEdit.GrabFocus();
      return false;
    }
    _serverEdit.Text = server.ToString();
    Choose(server);
    if (_session.Connected) CloseServerRow();
    return true;
  }

  private void Choose(ServerAddress server) {
    if (server != _session.Server || _session.Away) {
      _answered = false;
      _session.ConnectTo(server);
    }
    if (_session.Connected) SetStatus($"Connected to {server}", UiTheme.Success);
    else SetStatus($"Connecting to {server}...", UiTheme.Brass);
    ListServers();
  }

  /// <summary>Once the server has answered it is in the list like the others.</summary>
  private void CloseServerRow() {
    _serverRow.Visible = false;
    ListServers();
    if (_usernameEdit.Text.Length == 0) _usernameEdit.GrabFocus();
  }

  private void Login() => Submit("Logging in...", "Wrong username or password", _session.Login);

  private void Submit(string status, string refusal, Action<string, string> action) {
    var username = _usernameEdit.Text.Trim();
    var password = _passwordEdit.Text;
    if (!AccountRules.IsUsername(username)) {
      SetStatus($"The username must be {AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, digits and underscores", UiTheme.Danger);
      return;
    }
    if (!AccountRules.IsPassword(password)) {
      SetStatus($"The password must be {AccountRules.MIN_PASSWORD_LENGTH} to {AccountRules.MAX_PASSWORD_LENGTH} characters", UiTheme.Danger);
      return;
    }
    // Whoever has written a server wants that one, even without pressing the button next to it.
    if (_serverRow.Visible && _serverEdit.Text.Trim().Length > 0 && !ConnectToWrittenServer()) return;
    _refusal = refusal;
    // Between one attempt and the next there is nobody to tell.
    if (!_session.Reaching) _session.ConnectTo(_session.Server);
    SetStatus(_session.Connected ? status : $"{status} (connecting to {_session.Server})", UiTheme.Brass);
    action(username, password);
  }

  // What the server says -----------------------------------------------------------------------------------------------

  private void OnNetworkConnected() {
    _answered = true;
    if (_serverRow.Visible && ServerAddress.TryParse(_serverEdit.Text, out var written) && written == _session.Server) CloseServerRow();
    if (_formView.Visible) SetStatus($"Connected to {_session.Server}", UiTheme.Success);
  }

  private void OnNetworkDisconnected() {
    if (_session.IsElsewhere) {
      ShowProfiles();
      SetStatus(ELSEWHERE_MESSAGE, UiTheme.Brass);
      return;
    }
    // Until somebody has chosen where to play, a server that doesn't answer is nobody's business.
    if (!_formView.Visible && _session.Profile == null) return;
    if (_session.Incompatible) {
      SetStatus(IncompatibleMessage, UiTheme.Danger);
      _offer.TurnedAway(_session.Server);
    }
    else if (_session.AtHome) SetStatus("Something is wrong with the matches of this computer. Trying again...", UiTheme.Danger);
    // Servers hang up on whoever stays at the door for too long: it is not something to worry about.
    else if (_answered) SetStatus($"Connecting to {_session.Server}...", UiTheme.Brass);
    else SetStatus($"{_session.Server} doesn't answer. Trying again...", UiTheme.Danger);
    _answered = false;
  }

  private void OnAuthenticated(bool ok) {
    if (!ok) {
      if (_session.AuthenticationRetryable) SetStatus("Server busy. Please try again shortly.", UiTheme.Brass);
      else if (_refusal != null) SetStatus(_refusal, UiTheme.Danger);
      else {
        // Nobody has asked anything: it is the token that has expired.
        ShowForm(_session.Profile);
        SetStatus("It has been a while: this profile needs its password again", UiTheme.Brass);
      }
      return;
    }
    _passwordEdit.Text = "";
    if (LobbyScene == null || _switching) return;
    _switching = true;
    GetTree().ChangeSceneToPacked(LobbyScene);
  }

  private void SetStatus(string text, Color color) {
    _status.Visible = text.Length > 0;
    _statusLabel.Text = text;
    _statusDot.Modulate = color;
  }
}
