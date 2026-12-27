namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Godot;

/// <summary>The ways into the game for who is not in the list yet: on this computer, or with an account on a server.</summary>
public partial class StartScreen {
  private Control _homeView = null!;
  private LineEdit _homeName = null!;

  private void BuildHome() {
    _homeName = new LineEdit { PlaceholderText = "Your name", MaxLength = AccountRules.MAX_USERNAME_LENGTH, CustomMinimumSize = new Vector2(0f, 46f) };
    _homeName.TextSubmitted += _ => SitDown();
    var sit = Ui.Button("Sit down", "PrimaryButton", SitDown);
    sit.CustomMinimumSize = new Vector2(0f, 50f);
    var words = Ui.Paragraph("No account and no internet. The matches stay on this computer, and the bots are always free.", "Caption");
    _homeView = Ui.Column(12, Ui.Row(14, Ui.Token("robot", 52f), words.Grow()), _homeName, sit);
    _homeView.Visible = false;
    _formView.AddSibling(_homeView);
  }

  /// <summary>A card for a way in: what it is, and what it takes.</summary>
  private static Button Way(string token, string title, string note, Action chosen) {
    var words = Ui.Column(-2, Ui.Text(title, "Strong").Sized(20), Ui.Text(note, "Caption")).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var content = Ui.Margin(14, 0, 14, 6, Ui.Row(12, Ui.Token(token, 46f), words));
    var card = Ui.Button("", "CardButton", chosen).Grow();
    card.CustomMinimumSize = new Vector2(0f, ROW_HEIGHT);
    card.AddChild(content);
    content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    return card;
  }

  private Button WayHome() => Way("robot", "On this computer", "You and the bots, without internet", ShowHome);
  private Button WayOut() => Way("stool", "With other people", "On a server, with an account", () => ShowForm(null));

  /// <summary>All it takes is a name.</summary>
  private void ShowHome() {
    (_profilesView.Visible, _formView.Visible, _homeView.Visible, _backButton.Visible) = (false, false, true, true);
    _title.Text = "On this computer";
    SetStatus("", UiTheme.Brass);
    _homeName.Text = KnownName();
    _homeName.GrabFocus();
    _homeName.SelectAll();
  }

  /// <summary>How the player is called elsewhere: by the last server, or by the computer.</summary>
  private static string KnownName() {
    var name = Profiles.All.Select(profile => profile.Name).FirstOrDefault(known => known.Length > 0) ?? System.Environment.UserName;
    name = string.Concat(name.Replace(' ', '_').Replace('-', '_').Replace('.', '_').Where(c => char.IsAsciiLetterOrDigit(c) || c == '_')).Trim('_');
    return AccountRules.IsUsername(name) ? name : "";
  }

  private void SitDown() {
    var name = _homeName.Text.Trim();
    if (!AccountRules.IsUsername(name)) {
      SetStatus($"The name must be {AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, digits and underscores", UiTheme.Danger);
      _homeName.GrabFocus();
      return;
    }
    Open(new Profile(ServerAddress.Here, name));
  }
}
