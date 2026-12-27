namespace OpenPolytopia;

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// How the match of the day went, on a card to show around: the points, turn after turn, and who was there. The land isn't on it,
/// because whoever gets it may still have to play.
/// </summary>
internal sealed partial class ResultCard : Control {
  private const float WIDTH = 800f, HEIGHT = 500f;
  /// <summary>How tall it is when there is nothing to draw.</summary>
  private const float SHORT = 332f;
  /// <summary>Pixels of the picture for each of ours: it's going to be seen on telephones, too.</summary>
  private const int FINE = 2;
  private const float EDGE = 14f, INSIDE = 30f, HEAD = 122f, ARMS = 56f, TOKEN = 34f;
  private const double PATIENCE = 2.5;
  /// <summary>Frames after which everything on it has been drawn.</summary>
  private const int EXPOSURE = 3;

  /// <summary>What there is to say about it.</summary>
  /// <param name="Today">The match, and the result of the player.</param>
  /// <param name="IsAlone">Whether there is nobody to compare them to.</param>
  /// <param name="Tale">How it went, if somebody has written it down.</param>
  public sealed record Result(DailyPacket Today, bool IsAlone, MatchTale? Tale);

  public ResultCard() { }

  public ResultCard(Result result) {
    var today = result.Today;
    var (date, tribe, color) = (DateOnly.FromDayNumber(today.Day), (TribeType)today.Tribe, MySet.Color);
    var hasChart = result.Tale is { Players.Count: > 0 };
    var size = new Vector2(WIDTH, hasChart ? HEIGHT : SHORT);
    (Size, CustomMinimumSize) = (size, size);
    // The cloth of the table, with the lamp over it.
    Lay(new TextureRect {
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      Texture = new GradientTexture2D { Width = 256, Height = 160, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.42f, 0.30f), FillTo = new Vector2(1.05f, 1.05f), Gradient = new Gradient { Colors = [Color.FromHtml("#5B9A86"), Color.FromHtml("#2B5349")], Offsets = [0f, 1f] } },
    }, Vector2.Zero, size);
    Lay(new Panel { ThemeTypeVariation = "Tray" }, new Vector2(EDGE, EDGE + 12f), size - new Vector2(EDGE * 2f, (EDGE * 2f) + 12f));
    var paper = new Rect2(EDGE + 13f, EDGE + 25f, size.X - ((EDGE + 13f) * 2f), size.Y - (EDGE * 2f) - 38f);
    var sheet = new Panel();
    sheet.AddThemeStyleboxOverride("panel", new CarvedBox { Face = UiTheme.Paper, Light = Colors.White, Side = UiTheme.PaperEdge, Line = UiTheme.PaperEdge, LineInset = 7f, Cut = 13f, Bevel = 1.5f, Depth = 3f });
    Lay(sheet, paper.Position, paper.Size);

    Lay(Ui.Picture(PortraitStudio.Wordmark(), 268f, 62f), new Vector2(26f, 5f), new Vector2(268f, 62f));
    Lay(Ui.Picture(DayCalendar.Picture(date.Day), 128f, 128f), new Vector2(size.X - 160f, 2f), new Vector2(128f, 128f));

    var title = Ui.Text("", "Title");
    Lay(title, new Vector2(INSIDE + 26f, 72f), new Vector2(560f, 48f));
    title.Ready += () => title.Fit(today.Name, 560f, 40);
    var land = $"{date.ToString("d MMMM", CultureInfo.InvariantCulture)}, {today.Turns} turns as the {TechCatalog.TribeName(tribe)}";
    Lay(Ui.Text(land, "Strong", UiTheme.InkSoft).Sized(20), new Vector2(INSIDE + 27f, 114f), new Vector2(560f, 28f));

    var left = new Vector2(INSIDE + 26f, 164f);
    Lay(new Medallion(HEAD, color, PortraitStudio.Head(new Edition(tribe, MySet.Kit), color)), left, new Vector2(HEAD, HEAD));
    Lay(Ui.Picture(Crests.Picture(MySet.Kit, color), ARMS, ARMS), left + new Vector2(-ARMS * 0.24f, HEAD - (ARMS * 0.98f)), new Vector2(ARMS, ARMS));
    var points = Ui.Text(today.MyScore.ToString("N0", CultureInfo.InvariantCulture), "Display");
    Lay(points, left + new Vector2(HEAD + 16f, 4f), new Vector2(180f, 72f));
    points.Ready += () => points.Fit(points.Text, 178f, 70);
    Lay(Ui.Text("points", "Title", UiTheme.InkSoft).Sized(24), left + new Vector2(HEAD + 18f, 70f), new Vector2(180f, 32f));

    var facts = Ui.Column(hasChart ? 7 : 20);
    var bots = $"{today.Rivals.Split(", ", StringSplitOptions.RemoveEmptyEntries).Length} {LobbyScreen.LevelOf(today.Difficulty).Name} bots";
    facts.AddChild(HasWon(result) ? Fact("crown", $"Beat {bots}") : Fact("robot", $"Against {bots}"));
    if (!result.IsAlone && today.MyPlace > 0) facts.AddChild(Fact("trophy", today.HowMany == 1 ? "First to finish today" : $"{LobbyScreen.Ordinal(today.MyPlace)} of {today.HowMany} today"));
    if (result.Tale?[1] is { OutAt: > 0 } gone) facts.AddChild(Fact("flag", $"Out on turn {gone.OutAt}"));
    if (today.Streak > 1) facts.AddChild(Fact("campfire", $"{today.Streak} days in a row"));
    // Without a chart there is room next to the head.
    Lay(facts, hasChart ? left + new Vector2(2f, HEAD + 24f) : new Vector2(424f, 196f), new Vector2(310f, 140f));

    if (!hasChart) return;
    var strip = new ScoreStrip { CustomMinimumSize = Vector2.Zero };
    Lay(strip, new Vector2(392f, 166f), new Vector2(size.X - 392f - INSIDE - 24f, 262f));
    strip.Ready += () => {
      var players = result.Tale!.Players.ConvertAll(player => new GamePlayerData { PlayerId = player.PlayerId, Tribe = player.Tribe });
      strip.Show(result.Tale, players, [1u], players.MaxBy(player => result.Tale[player.PlayerId]!.Scores.LastOrDefault())!.PlayerId);
      strip.Finish();
    };
  }

  private void Lay(Control thing, Vector2 at, Vector2 size) {
    AddChild(thing);
    (thing.Position, thing.Size) = (at, size);
  }

  private static HBoxContainer Fact(string token, string words) => Ui.Row(10, Ui.Token(token, TOKEN), Ui.Text(words, "Strong").Sized(21));

  private static bool HasWon(Result result) => result.Tale is { Players.Count: > 1 } tale && tale[1] is { OutAt: 0, Scores: [.., var mine] } && tale.Players.All(other => other.PlayerId == 1 || other.OutAt > 0 || other.Scores.LastOrDefault() < mine);

  /// <summary>Takes a picture of the card where nobody can see it. Null if whoever asked for it is gone in the meantime.</summary>
  /// <param name="host">Somebody on the screen.</param>
  /// <param name="result">What is on it.</param>
  public static async Task<Image?> PrintAsync(Node host, Result result) {
    ArgumentNullException.ThrowIfNull(host);
    var card = new ResultCard(result) { Theme = ThemeDB.GetProjectTheme() };
    var room = new SubViewport { Size = (Vector2I)(card.Size * FINE), Size2DOverride = (Vector2I)card.Size, Size2DOverrideStretch = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true, GuiDisableInput = true };
    room.AddChild(card);
    host.AddChild(room);
    // The heads and the calendar may still have to be photographed themselves. Nobody waits forever, whatever is missing.
    var (latest, since) = (Time.GetTicksMsec() + (ulong)(PATIENCE * 1000), Engine.GetFramesDrawn());
    while (Engine.GetFramesDrawn() < since + EXPOSURE && Time.GetTicksMsec() < latest) {
      await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
      if (!IsInstanceValid(room) || !room.IsInsideTree()) return null;
      if (PortraitStudio.Busy) since = Engine.GetFramesDrawn();
    }
    var picture = room.GetTexture().GetImage();
    room.QueueFree();
    return picture;
  }
}
