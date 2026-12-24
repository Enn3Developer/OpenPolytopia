namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>What is said and thrown during a match, and how it goes away.</summary>
public class VoicesTest(Node testScene) : TestClass(testScene) {
  private static IEnumerable<T> All<T>(Node root) where T : Node => root.GetChildren().SelectMany(child => (child is T found ? [found] : Enumerable.Empty<T>()).Concat(All<T>(child)));
  private static GamePlayerData Player(uint id, bool bot = false) => new() { PlayerId = id, AccountId = id, Name = id == 1 ? "Clara" : "Old Stump", IsBot = bot, Tribe = id };

  [Test]
  public void TestOnlyTheLastVoicesStayAndBotsDoNotFillTheChat() {
    var hud = new GameHud();
    TestScene.AddChild(hud);
    try {
      hud.AddChatMessage("Old Stump", "Hmpf.", Colors.Red, Player(2, bot: true)); // cspell:ignore Hmpf
      All<Button>(hud).ShouldContain(button => button.Text == "Chat", "Nobody has to go and read that");
      hud.AddChatMessage("Clara", "Hello?", Colors.Blue, Player(1));
      All<Button>(hud).ShouldContain(button => button.Text == "Chat (1)");
      foreach (var reaction in System.Enum.GetValues<Reaction>()) hud.ShowReaction(Player(1), reaction);
      All<TossedToken>(hud).Count().ShouldBe(3);
      hud.ShowReaction(Player(1), (Reaction)99);
      All<TossedToken>(hud).Count().ShouldBe(3, "Whatever that is, it isn't a token");
    }
    finally { hud.QueueFree(); }
  }

  [Test]
  public void TestATokenEndsFlatOnItsCoaster() {
    var token = new TossedToken("tokens/face_wow", Colors.Red);
    TestScene.AddChild(token);
    try {
      var frames = 0;
      while (token.IsProcessing() && frames++ < 200) token.Advance(1f / 60f);
      frames.ShouldBeInRange(60, 120);
      var body = All<Node3D>(token).Last(node => node.GetParent() is SubViewport && node.GetChildCount() > 0 && node.GetChild(0) is MeshInstance3D);
      body.Transform.Basis.Z.Normalized().DistanceTo(Vector3.Up).ShouldBeLessThan(0.01f, "With its face up");
    }
    finally { token.QueueFree(); }
  }
}
