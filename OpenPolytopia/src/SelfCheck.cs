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
/// with its database.
/// </summary>
public partial class SelfCheck : Node {
  private const string OPTION = "--self-check";
  private const double PATIENCE = 40.0;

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
    GetTree().ChangeSceneToFile("res://src/PolyGame.tscn");
    await Until("It's on the board", () => GetTree().CurrentScene is PolyGame && !PortraitStudio.Busy);

    // Every scene has a node of its own for the same connection.
    _network = NetworkNode.Instance!;
    var turn = 1u;
    _network.OnTurnStarted += news => turn = Math.Max(turn, news.Turn);
    _network.EndTurn(table, 1);
    await Until("The bot has played its turn", () => turn == 2);
    _network.Leave();
    await Until("Everything closes", () => !_network.Authenticated);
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
