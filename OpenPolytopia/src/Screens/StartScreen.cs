namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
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
  private NetworkNode _network = null!;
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
    registerButton.Pressed += () => Submit("Registering...", "That username is already taken", _network.Register);
    foreach (var button in (Button[])[newButton, _backButton, connectButton, loginButton, registerButton, settingsButton]) button.Pressed += () => SoundManager.Instance?.PlayClick();

    _network = NetworkNode.Instance!;
    _network.OnAuthenticated += OnAuthenticated;
    _network.OnConnected += OnNetworkConnected;
    _network.OnDisconnected += OnNetworkDisconnected;
    if (_network.Profile is { NeedsPassword: false } profile) {
      ShowProfiles();
      SetStatus(Joining(profile), UiTheme.Brass);
    }
    // Who has started the game for a server in particular knows where to go.
    else if (_network.Profile == null && (_network.Away ? Profiles.All.Count > 0 : !NetworkNode.HasServerOfItsOwn)) ShowProfiles();
    else ShowForm(_network.Profile);
    if (_network.IsElsewhere) SetStatus(ELSEWHERE_MESSAGE, UiTheme.Brass);
    if (_network.Authenticated) OnAuthenticated(true);
    WaitForPost();
  }

  public override void _ExitTree() {
    base._ExitTree();
    if (Postman.Instance is { } postman) postman.Changed -= OnPost;
    _network.OnAuthenticated -= OnAuthenticated;
    _network.OnConnected -= OnNetworkConnected;
    _network.OnDisconnected -= OnNetworkDisconnected;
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
    _network.Open(profile);
  }

  private static string Joining(Profile profile) => profile.Server.IsHere ? "Setting the table..." : $"Joining {profile.Server}...";

  private void AskToForget(Profile profile) =>
    _question.Ask("Forget profile", profile.Server.IsHere
      ? $"{profile.Name} goes away from this list. The matches stay on this computer: with the same name you will find them again."
      : $"{profile} goes away from this list, not from the server: to play with it again you will need the password.", "Forget", () => {
      if (_network.Profile?.IsSameAccount(profile) == true) _network.Leave();
      Profiles.Forget(profile);
      ShowProfiles();
    });

  private void GoBack() {
    _network.Leave();
    ShowProfiles();
  }

  // A new profile, or one that needs the password --------------------------------------------------------------------

  private void ShowForm(Profile? profile) {
    (_profilesView.Visible, _formView.Visible, _homeView.Visible, _backButton.Visible) = (false, true, false, true);
    _title.Text = profile == null && Profiles.All.Count > 0 ? "New profile" : "Take a seat";
    _serverRow.Visible = false;
    (_usernameEdit.Text, _passwordEdit.Text) = (profile?.Name ?? "", "");
    Choose(profile?.Server ?? (_network.AtHome ? ServerAddress.Official : _network.Server));
    (_usernameEdit.Text.Length > 0 ? _passwordEdit : _usernameEdit).GrabFocus();
  }

  /// <summary>The server that the game comes with, the ones of the profiles, and the way to any other.</summary>
  private void ListServers() {
    _servers.Clear();
    _servers.AddRange(Profiles.All.Select(profile => profile.Server).Where(server => !server.IsHere).Prepend(ServerAddress.Official).Distinct());
    if (!_serverRow.Visible && !_servers.Contains(_network.Server)) _servers.Add(_network.Server);
    _serverButton.Clear();
    foreach (var server in _servers) _serverButton.AddItem(server == ServerAddress.Official ? $"{server} (official)" : server.ToString());
    _serverButton.AddSeparator();
    _serverButton.AddItem("+ Add Server");
    // This one is something to do, not one of the choices.
    _serverButton.GetPopup().SetItemAsCheckable(_serverButton.ItemCount - 1, false);
    _serverButton.Select(_serverRow.Visible ? _serverButton.ItemCount - 1 : _servers.IndexOf(_network.Server));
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
    if (_network.Connected) CloseServerRow();
    return true;
  }

  private void Choose(ServerAddress server) {
    if (server != _network.Server || _network.Away) {
      _answered = false;
      _network.ConnectTo(server);
    }
    if (_network.Connected) SetStatus($"Connected to {server}", UiTheme.Success);
    else SetStatus($"Connecting to {server}...", UiTheme.Brass);
    ListServers();
  }

  /// <summary>Once the server has answered it is in the list like the others.</summary>
  private void CloseServerRow() {
    _serverRow.Visible = false;
    ListServers();
    if (_usernameEdit.Text.Length == 0) _usernameEdit.GrabFocus();
  }

  private void Login() => Submit("Logging in...", "Wrong username or password", _network.Login);

  private void Submit(string status, string refusal, Action<string, string> action) {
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
    // Whoever has written a server wants that one, even without pressing the button next to it.
    if (_serverRow.Visible && _serverEdit.Text.Trim().Length > 0 && !ConnectToWrittenServer()) return;
    _refusal = refusal;
    // Between one attempt and the next there is nobody to tell.
    if (!_network.Reaching) _network.ConnectTo(_network.Server);
    SetStatus(_network.Connected ? status : $"{status} (connecting to {_network.Server})", UiTheme.Brass);
    action(username, password);
  }

  // What the server says -----------------------------------------------------------------------------------------------

  private void OnNetworkConnected() {
    _answered = true;
    if (_serverRow.Visible && ServerAddress.TryParse(_serverEdit.Text, out var written) && written == _network.Server) CloseServerRow();
    if (_formView.Visible) SetStatus($"Connected to {_network.Server}", UiTheme.Success);
  }

  private void OnNetworkDisconnected() {
    if (_network.IsElsewhere) {
      ShowProfiles();
      SetStatus(ELSEWHERE_MESSAGE, UiTheme.Brass);
      return;
    }
    // Until somebody has chosen where to play, a server that doesn't answer is nobody's business.
    if (!_formView.Visible && _network.Profile == null) return;
    if (_network.Incompatible) {
      SetStatus(IncompatibleMessage, UiTheme.Danger);
      _offer.TurnedAway(_network.Server);
    }
    else if (_network.AtHome) SetStatus("Something is wrong with the matches of this computer. Trying again...", UiTheme.Danger);
    // Servers hang up on whoever stays at the door for too long: it is not something to worry about.
    else if (_answered) SetStatus($"Connecting to {_network.Server}...", UiTheme.Brass);
    else SetStatus($"{_network.Server} doesn't answer. Trying again...", UiTheme.Danger);
    _answered = false;
  }

  private void OnAuthenticated(bool ok) {
    if (!ok) {
      if (_network.AuthenticationRetryable) SetStatus("Server busy. Please try again shortly.", UiTheme.Brass);
      else if (_refusal != null) SetStatus(_refusal, UiTheme.Danger);
      else {
        // Nobody has asked anything: it is the token that has expired.
        ShowForm(_network.Profile);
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
