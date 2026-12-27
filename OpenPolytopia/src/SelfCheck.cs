namespace OpenPolytopia;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The game plays the first turns of a match by itself, on this computer, and says how it went. Started with
/// <c>-- --self-check</c> it tells whether an exported game has everything it needs: the engine, the pieces, and the server
/// with its database. With <c>--copy</c> too it wants a window, and leaves a picture of the board for other programs to paste.
/// </summary>
public partial class SelfCheck : Node {
  private const string OPTION = "--self-check", COPY = "--copy";
  private const double PATIENCE = 40.0;
  /// <summary>Seconds until the lamps are on and the camera has arrived. Some computers only draw a few frames in the meantime.</summary>
  private const double SETTLED = 1.5;
  private const int FRAMES = 3;
  private const int SAMPLE = 32;

  public static bool IsAsked => OS.GetCmdlineUserArgs().Contains(OPTION);

  private NetworkNode _network = null!;
  private string _step = "";
  private double _waited;

  public override void _Ready() => _ = RunAsync();

  public override void _Process(double delta) {
    _waited += delta;
    if (_waited > PATIENCE) End($"nothing happened for {PATIENCE} seconds");
  }

  private async Task RunAsync() {
    try {
      await PlayAsync();
      End(null);
    }
    catch (Exception e) { End(e.ToString()); }
  }

  private async Task PlayAsync() {
    // Whoever plays on this computer won't find anything of this.
    var folder = Directory.CreateTempSubdirectory("openpolytopia-check-").FullName;
    (Profiles.FilePath, HomeServer.FilePath) = (Path.Combine(folder, "profiles.cfg"), Path.Combine(folder, "home.db"));
    _network = new NetworkNode { AutoConnect = false };
    AddChild(_network);
    var table = 0ul;
    _network.OnLobbyCreated += (_, id) => table = id;

    _network.Open(new Profile(ServerAddress.Here, "Self_check"));
    await Until("The server opens inside the game", () => _network.Authenticated);
    _network.CreateLobby(new CreateLobbyPacket { MaxPlayers = 2, WorldSize = 11, TimerMode = 2 });
    await Until("A table is set", () => table != 0);
    _network.AddBot(table, 2);
    await Until("A bot sits down", () => _network.Lobbies.Any(lobby => lobby.Id == table && lobby.PlayersCount == 2));
    _network.StartLobby(table);
    await Until("A match starts", () => _network.ActiveGameId == table);
    GetTree().ChangeSceneToFile("res://src/Screens/MatchScreen.tscn");
    await Until("It's on the board", () => GetTree().CurrentScene is MatchScreen && !PortraitStudio.Busy);
    if (OS.GetCmdlineUserArgs().Contains(COPY)) await CopyAsync();

    // Every scene has a node of its own for the same connection.
    _network = NetworkNode.Instance!;
    var turn = 1u;
    _network.OnTurnStarted += news => turn = Math.Max(turn, news.Turn);
    _network.EndTurn(table, 1);
    await Until("The bot has played its turn", () => turn == 2);
    _network.Leave();
    await Until("Everything closes", () => !_network.Authenticated);
  }

  /// <summary>Only for computers that belong to nobody: whatever had been copied there is gone.</summary>
  private async Task CopyAsync() {
    var (frames, picture) = (0, new Image());
    await Until("The board can be seen", () => {
      if (++frames < FRAMES || _waited < SETTLED) return false;
      picture = GetViewport().GetTexture().GetImage();
      return HasColors(picture);
    });
    _step = "A picture of it is there for others";
    if (!PictureClipboard.TryCopy(picture)) throw new InvalidOperationException("it can't be copied here");
    GD.Print($"[ok] {_step}, {picture.GetWidth()}×{picture.GetHeight()}");
  }

  /// <summary>Whether there is more on it than the cloth of the table.</summary>
  private static bool HasColors(Image picture) {
    var small = (Image)picture.Duplicate();
    small.Resize(SAMPLE, SAMPLE);
    return Enumerable.Range(0, SAMPLE * SAMPLE).Select(i => small.GetPixel(i % SAMPLE, i / SAMPLE).ToRgba32()).Distinct().Count() > SAMPLE * SAMPLE / 4;
  }

  private async Task Until(string step, Func<bool> done) {
    (_step, _waited) = (step, 0.0);
    while (!done()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    GD.Print($"[ok] {step}");
  }

  private void End(string? problem) {
    SetProcess(false);
    if (problem == null) GD.Print("SELF CHECK PASSED");
    else GD.PrintErr($"SELF CHECK FAILED\n[no] {_step}: {problem}");
    GetTree().Quit(problem == null ? 0 : 1);
  }
}
