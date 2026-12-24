namespace OpenPolytopia;

using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Godot;
using Shouldly;

/// <summary>
/// GoDotTest only waits for methods that say <c>async</c>. The others pass at once, whatever happens in them, and go on in the
/// background while the next ones are running.
/// </summary>
public class WaitingTest(Node testScene) : TestClass(testScene) {
  [Test]
  public void TestSomebodyWaitsForEveryTest() =>
    typeof(WaitingTest).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(TestClass))).SelectMany(type => type.GetMethods())
      .Where(method => method.IsDefined(typeof(TestAttribute)) && typeof(Task).IsAssignableFrom(method.ReturnType) && !method.IsDefined(typeof(AsyncStateMachineAttribute)))
      .Select(method => $"{method.DeclaringType!.Name}.{method.Name}").ShouldBeEmpty("Write \"public async Task Test() => await ...\" instead");
}
