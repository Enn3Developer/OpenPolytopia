namespace OpenPolytopia;

using System.Text;
using Server;
using Shouldly;

public class PressTest {
  [Theory]
  [InlineData(0), InlineData(1), InlineData(5000), InlineData(300_000)]
  public void TestEverythingComesBack(int length) {
    var bytes = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, length).Select(i => $"{i % 13},")));
    var folded = Press.Fold(bytes);
    Press.Unfold(folded).ShouldBe(bytes);
    if (length > 1000) folded.Length.ShouldBeLessThan(bytes.Length / 4);
  }

  /// <summary>Whatever has happened to a row, nobody gets half a match out of it.</summary>
  [Fact]
  public void TestWhatIsDamagedDoesNotOpen() {
    var folded = Press.Fold(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 500).Select(i => $"tile {i} "))));
    Should.Throw<InvalidDataException>(() => Press.Unfold([]));
    Should.Throw<InvalidDataException>(() => Press.Unfold("""{"Id":1}"""u8));
    Should.Throw<InvalidDataException>(() => Press.Unfold(folded.AsSpan(0, folded.Length / 2)));
    byte[] tooLong = [folded[0], 0xFF, 0xFF, 0xFF, 0x7F, .. folded[5..]];
    Should.Throw<InvalidDataException>(() => Press.Unfold(tooLong)).Message.ShouldContain("long");
    byte[] tooShort = [folded[0], 3, 0, 0, 0, .. folded[5..]];
    Should.Throw<InvalidDataException>(() => Press.Unfold(tooShort));
  }
}

public class MatchIndexTest {
  /// <summary>People sit down and get up at many tables at once, and in the end everything has to be right.</summary>
  [Fact]
  public void TestManyCanWriteAtTheSameTime() {
    var index = new MatchIndex();
    Parallel.For(1, 65, match => {
      for (var round = 0; round < 200; round++) {
        for (var who = 1u; who <= 4; who++) index.Add(who, (ulong)match);
        for (var who = 1u; who <= 4; who++) {
          if (match % 2 == 0 || round < 199) index.Remove(who, (ulong)match);
        }
      }
    });
    for (var who = 1u; who <= 4; who++) index[who].ShouldBe(Enumerable.Range(1, 64).Where(match => match % 2 != 0).Select(match => (ulong)match), ignoreOrder: true);

    index.Add(5, 1);
    index.Add(5, 1);
    (index.Has(5), index[5].Length).ShouldBe((true, 1));
    index.Remove(5, 2);
    index.Has(5).ShouldBeTrue("That was another match");
    index.Remove(5, 1);
    (index.Has(5), index[5].IsEmpty).ShouldBe((false, true));
    index.Remove(5, 1);
  }
}
