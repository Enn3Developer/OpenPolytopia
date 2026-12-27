namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Godot;

/// <summary>The way in for whoever plays on this computer: all it takes is a name.</summary>
internal sealed partial class HomeForm : VBoxContainer {
  private readonly LineEdit _name = new() { PlaceholderText = "Your name", MaxLength = AccountRules.MAX_USERNAME_LENGTH, CustomMinimumSize = new Vector2(0f, 46f) };

  /// <summary>Somebody has written a good name, or one that isn't.</summary>
  public event Action<Profile>? Sat;
  public event Action<string>? Complained;

  public HomeForm() {
    AddThemeConstantOverride("separation", 12);
    Visible = false;
    _name.TextSubmitted += _ => SitDown();
    var sit = Ui.Button("Sit down", "PrimaryButton", SitDown);
    sit.CustomMinimumSize = new Vector2(0f, 50f);
    var words = Ui.Paragraph("No account and no internet. The matches stay on this computer, and the bots are always free.", "Caption");
    foreach (var part in (Control[])[Ui.Row(14, Ui.Token("robot", 52f), words.Grow()), _name, sit]) AddChild(part);
  }

  /// <summary>Asks for the name, and has an idea already.</summary>
  public void Ask() {
    _name.Text = KnownName();
    _name.GrabFocus();
    _name.SelectAll();
  }

  /// <summary>How the player is called elsewhere: by the last server, or by the computer.</summary>
  private static string KnownName() {
    var name = Profiles.All.Select(profile => profile.Name).FirstOrDefault(known => known.Length > 0) ?? System.Environment.UserName;
    name = string.Concat(name.Select(c => c is ' ' or '-' or '.' ? '_' : c).Where(c => char.IsAsciiLetterOrDigit(c) || c == '_')).Trim('_');
    return AccountRules.IsUsername(name) ? name : "";
  }

  private void SitDown() {
    if (_name.Text.Trim() is var name && AccountRules.IsUsername(name)) {
      Sat?.Invoke(new Profile(ServerAddress.Here, name));
      return;
    }
    Complained?.Invoke($"The name must be {AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, digits and underscores");
    _name.GrabFocus();
  }
}
