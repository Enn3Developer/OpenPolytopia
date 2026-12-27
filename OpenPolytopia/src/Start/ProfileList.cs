namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Godot;

/// <summary>Everybody who plays on this computer, a card each, and the ways into the game for whoever isn't in the list yet.</summary>
/// <param name="rows">Where the cards go.</param>
/// <param name="scroll">What holds them.</param>
internal sealed class ProfileList(VBoxContainer rows, ScrollContainer scroll) {
  private const float ROW_HEIGHT = 68f;
  /// <summary>With more profiles than this the list scrolls: half a row says that it goes on.</summary>
  private const float MOST_ROWS = 3.5f;

  /// <summary>Somebody sits down, or wants to be forgotten.</summary>
  public event Action<Profile>? Picked, ForgetAsked;
  /// <summary>Somebody new wants to play here, or on a server.</summary>
  public event Action? HomeChosen, ServerChosen;

  /// <summary>Writes the list again.</summary>
  /// <returns>How many are in it.</returns>
  public int Refresh() {
    var profiles = Profiles.All;
    Ui.Clear(rows);
    foreach (var profile in profiles) rows.AddChild(Row(profile));
    if (!profiles.Any(profile => profile.Server.IsHere)) rows.AddChild(Way("robot", "On this computer", "You and the bots, no internet", () => HomeChosen?.Invoke()));
    // Once there is somebody in the list, one more is only a button away.
    if (profiles.Count == 0) rows.AddChild(Way("stool", "With other people", "Needs an account on a server", () => ServerChosen?.Invoke()));
    var (count, gap) = (rows.GetChildCount(), rows.GetThemeConstant("separation"));
    scroll.CustomMinimumSize = new Vector2(0f, (Mathf.Min(count, MOST_ROWS) * (ROW_HEIGHT + gap)) - gap);
    // The edges of the cards stick out a little: there is no reason to cut them until something has to scroll.
    scroll.ClipContents = count > MOST_ROWS;
    return profiles.Count;
  }

  private HBoxContainer Row(Profile profile) {
    var server = profile.Server.IsHere ? "On this computer" : profile.Server.ToString();
    var seat = Card(Ui.Picture(Ui.PieceOf(profile.Name), 46f, 46f), profile.Name.Length > 0 ? profile.Name : "Your account", server, () => Picked?.Invoke(profile), isLocked: profile.NeedsPassword);
    seat.TooltipText = $"Play as {profile}{(profile.NeedsPassword ? "\nNeeds the password" : "")}";
    return Ui.Row(6, seat, Ui.IconButton("close", () => ForgetAsked?.Invoke(profile), "Forget this profile"));
  }

  /// <summary>A card for a way in: what it is, and what it takes.</summary>
  private static Button Way(string token, string title, string note, Action chosen) => Card(Ui.Token(token, 46f), title, note, chosen);

  private static Button Card(TextureRect picture, string title, string note, Action chosen, bool isLocked = false) {
    var words = Ui.Column(-2, Ui.Text(title, "Strong").Sized(20).CutShort(), Ui.Text(note, "Caption").CutShort()).Grow();
    words.Alignment = BoxContainer.AlignmentMode.Center;
    var content = Ui.Row(12, picture, words);
    if (isLocked) content.AddChild(Ui.Token("lock", 30f));
    foreach (var thing in content.GetChildren().OfType<TextureRect>()) thing.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    var card = Ui.Button("", "CardButton", chosen).Grow();
    card.CustomMinimumSize = new Vector2(0f, ROW_HEIGHT);
    // The card is thick: its face ends a little before the bottom.
    card.Cover(Ui.Margin(14, 0, 14, 6, content));
    return card;
  }
}
