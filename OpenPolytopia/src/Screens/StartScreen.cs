namespace OpenPolytopia;

using Godot;

/// <summary>
/// First screen: the profiles of this computer, or a form for a new one. As soon as the server recognizes the player it leaves for the lobby.
/// </summary>
public partial class StartScreen : Control {
  private const string ELSEWHERE = "You have sat down somewhere else. Press your name to come back here";

  [Export] public PackedScene? LobbyScene;

  private readonly Session _session = Session.Current;
  private readonly Question _question = new();
  private readonly HomeForm _home = new();
  private ProfileList _list = null!;
  private AccountForm _form = null!;
  private ParcelOnTheTable _parcel = null!;
  private Control _profiles = null!, _status = null!;
  private Button _backButton = null!, _newButton = null!;
  private Label _title = null!, _statusLabel = null!;
  private TextureRect _statusDot = null!;
  /// <summary>Whether the server has said anything since it was chosen, and whether the lobby is already on its way.</summary>
  private bool _answered, _switching;

  private static string Version => ProjectSettings.GetSetting("application/config/version").AsString();
  internal static string IncompatibleMessage => $"This server plays another version of the game (this is {Version}): whichever is older has to be updated";

  public override void _Ready() {
    MusicPlayer.Instance?.Play(Mood.Menu);
    (_title, _profiles, _status) = (GetNode<Label>("%Title"), GetNode<Control>("%ProfilesView"), GetNode<Control>("%Status"));
    (_statusDot, _statusLabel) = (GetNode<TextureRect>("%StatusDot"), GetNode<Label>("%StatusLabel"));
    (_backButton, _newButton) = (GetNode<Button>("%BackButton"), GetNode<Button>("%NewProfileButton"));
    GetNode<TextureRect>("%Wordmark").Texture = PortraitStudio.Wordmark();
    GetNode<Label>("%VersionLabel").Text = $"Version {Version}";

    var parcelWindow = new ParcelWindow();
    var settings = new SettingsWindow(parcelWindow);
    foreach (var layer in (Control[])[settings, _question, parcelWindow]) this.Cover(layer);
    // It's below everything else that is on the screen.
    GetNode("Shade").AddSibling(_parcel = new ParcelOnTheTable(GetNodeOrNull<MenuBackdrop>("Backdrop"), parcelWindow, (words, isBad) => Say(words, isBad ? UiTheme.Danger : UiTheme.Brass)));
    var settingsButton = GetNode<Button>("%SettingsButton");
    settingsButton.Dress(PortraitStudio.Token("gear"), 36);
    settingsButton.Pressed += settings.Open;
    settingsButton.LeaveRulebook("Rulebook");

    _newButton.Dress(PortraitStudio.Token("stool"), 38);
    _newButton.Pressed += () => ShowForm(null);
    _backButton.Pressed += GoBack;
    foreach (var button in (Button[])[_newButton, _backButton, settingsButton]) button.Pressed += () => SoundManager.Instance?.PlayClick();
    ConnectTheViews();

    _session.OnAuthenticated += OnAuthenticated;
    _session.OnConnected += OnConnected;
    _session.OnDisconnected += OnDisconnected;
    if (_session.Profile is { NeedsPassword: false } profile) {
      ShowProfiles();
      Say(Joining(profile), UiTheme.Brass);
    }
    // Who has started the game for a server in particular knows where to go.
    else if (_session.Profile == null && (_session.Away ? Profiles.All.Count > 0 : ServerAddress.Asked == null)) ShowProfiles();
    else ShowForm(_session.Profile);
    if (_session.IsElsewhere) Say(ELSEWHERE, UiTheme.Brass);
    if (_session.Authenticated) OnAuthenticated(true);
  }

  private void ConnectTheViews() {
    _list = new ProfileList(GetNode<VBoxContainer>("%ProfileRows"), GetNode<ScrollContainer>("%ProfileScroll"));
    _list.Picked += Open;
    _list.ForgetAsked += AskToForget;
    _list.HomeChosen += ShowHome;
    _list.ServerChosen += () => ShowForm(null);
    _form = new AccountForm(this);
    _form.Said += Say;
    _form.ServerChanged += () => _answered = false;
    _form.View.AddSibling(_home);
    _home.Sat += Open;
    _home.Complained += words => Say(words, UiTheme.Danger);
  }

  public override void _ExitTree() {
    base._ExitTree();
    _session.OnAuthenticated -= OnAuthenticated;
    _session.OnConnected -= OnConnected;
    _session.OnDisconnected -= OnDisconnected;
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (!_backButton.Visible || @event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    GoBack();
    GetViewport().SetInputAsHandled();
  }

  // What is on the sheet ----------------------------------------------------------------------------------------------------------------

  /// <summary>Shows one of the views, and the others are gone.</summary>
  private void Turn(Control view, string title) {
    foreach (var other in (Control[])[_profiles, _form.View, _home]) other.Visible = other == view;
    (_backButton.Visible, _title.Text) = (view != _profiles, title);
    Say("", UiTheme.Brass);
  }

  private void ShowProfiles() {
    Turn(_profiles, "Take a seat");
    _newButton.Visible = _list.Refresh() > 0;
  }

  private void ShowForm(Profile? profile) {
    Turn(_form.View, profile == null && Profiles.All.Count > 0 ? "New profile" : "Take a seat");
    _form.Open(profile);
  }

  private void ShowHome() {
    Turn(_home, "On this computer");
    _home.Ask();
  }

  internal void GoBack() {
    _session.Leave();
    ShowProfiles();
  }

  private void Say(string text, Color color) => (_status.Visible, _statusLabel.Text, _statusDot.Modulate) = (text.Length > 0, text, color);

  // Profiles ----------------------------------------------------------------------------------------------------------------------------

  private void Open(Profile profile) {
    if (profile.NeedsPassword && !profile.Server.IsHere) {
      ShowForm(profile);
      return;
    }
    (_form.Refusal, _answered) = (null, false);
    Say(Joining(profile), UiTheme.Brass);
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

  // What the server says ----------------------------------------------------------------------------------------------------------------

  private void OnConnected() {
    _answered = true;
    _form.Greet();
  }

  private void OnDisconnected() {
    if (_session.IsElsewhere) {
      ShowProfiles();
      Say(ELSEWHERE, UiTheme.Brass);
      return;
    }
    // Until somebody has chosen where to play, a server that doesn't answer is nobody's business.
    if (!_form.View.Visible && _session.Profile == null) return;
    if (_session.Incompatible) {
      Say(IncompatibleMessage, UiTheme.Danger);
      _parcel.TurnedAway(_session.Server);
    }
    else if (_session.AtHome) Say("Something is wrong with the matches of this computer. Trying again...", UiTheme.Danger);
    // Servers hang up on whoever stays at the door for too long: it is not something to worry about.
    else if (_answered) Say($"Connecting to {_session.Server}...", UiTheme.Brass);
    else Say($"{_session.Server} doesn't answer. Trying again...", UiTheme.Danger);
    _answered = false;
  }

  private void OnAuthenticated(bool ok) {
    if (ok) {
      _form.ForgetPassword();
      if (LobbyScene == null || _switching) return;
      _switching = true;
      GetTree().ChangeSceneToPacked(LobbyScene);
    }
    else if (_session.AuthenticationRetryable) Say("Server busy. Please try again shortly.", UiTheme.Brass);
    else if (_form.Refusal is { } refusal) Say(refusal, UiTheme.Danger);
    else {
      // Nobody has asked anything: it is the token that has expired.
      ShowForm(_session.Profile);
      Say("It has been a while: this profile needs its password again", UiTheme.Brass);
    }
  }
}
