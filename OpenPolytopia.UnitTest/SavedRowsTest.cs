namespace OpenPolytopia;

using Server;
using Shouldly;

public class SavedRowsTest {
  private sealed class Box(string content) { public string Content = content; }

  private readonly SavedRows<Box> _rows = new();
  private int _written;

  private string Write(Box box) { _written++; return box.Content; }
  private Dictionary<ulong, string?> Save() {
    var changes = _rows.Changes(Write);
    _rows.Commit(changes);
    return changes;
  }

  public SavedRowsTest() {
    foreach (var id in (ulong[])[1, 2, 3]) _rows.TryAdd(id, new Box($"box {id}"));
    Save().Count.ShouldBe(3);
    _written = 0;
  }

  [Fact]
  public void TestOnlyWhatWasTakenIsLookedAtAndOnlyWhatIsDifferentIsWritten() {
    _rows.Values.Count(box => box.Content.StartsWith("box", StringComparison.Ordinal)).ShouldBe(3);
    _rows.Contains(1).ShouldBeTrue();
    Save().ShouldBeEmpty();
    _written.ShouldBe(0, "Nobody has taken anything");

    _rows[1]!.Content.ShouldBe("box 1");
    _rows[2]!.Content = "changed";
    _rows.Remove(3);
    _rows.TryAdd(4, new Box("new"));
    _rows.TryAdd(4, new Box("another")).ShouldBeFalse();
    _rows[99].ShouldBeNull();
    Save().ShouldBe([new(2, "changed"), new(3, null), new(4, "new")], ignoreOrder: true);
    _written.ShouldBe(3, "1, 2 and 4");
    Save().ShouldBeEmpty();
    _written.ShouldBe(3);

    foreach (var box in _rows.Take(box => box.Content != "changed")) box.Content += "!";
    Save().ShouldBe([new(1, "box 1!"), new(4, "new!")], ignoreOrder: true);
  }

  [Fact]
  public void TestSomethingThatCameAndWentLeavesNoTrace() {
    _rows.TryAdd(5, new Box("a moment"));
    _rows.Remove(5);
    _rows.Remove(6);
    Save().ShouldBeEmpty();
  }

  [Fact]
  public void TestUndoOnlyTouchesWhatWasTaken() {
    var untouched = _rows.Values.First();
    _rows[2]!.Content = "changed";
    _rows.Remove(3);
    _rows.TryAdd(4, new Box("new"));

    _rows.Undo((_, row) => new Box(row));
    _rows.Values.Select(box => box.Content).ShouldBe(["box 1", "box 2", "box 3"], ignoreOrder: true);
    _rows[1].ShouldBeSameAs(untouched);
    Save().ShouldBeEmpty();
  }

  [Fact]
  public void TestLookingIsNotTaking() {
    var box = _rows.Look(2)!;
    _rows.Look(99).ShouldBeNull();
    Save();
    _written.ShouldBe(0);
    _rows.Undo((_, row) => new Box(row));
    _rows.Look(2).ShouldBeSameAs(box);
    _ = _rows[2];
    _rows.Undo((_, row) => new Box(row));
    _rows.Look(2).ShouldNotBeSameAs(box);
  }

  /// <summary>While many are busy, each with one of them, everybody only answers for their own.</summary>
  [Fact]
  public void TestOneCanBeSavedOrPutBackWithoutTheOthers() {
    _rows.RowOf(1).ShouldBe("box 1");
    _rows.RowOf(99).ShouldBeNull();
    _rows.Look(1)!.Content = "changed";
    _rows.Commit(1, "changed");
    _rows.RowOf(1).ShouldBe("changed");

    var untouched = _rows.Look(3);
    _rows.Look(2)!.Content = "a mistake";
    _rows.Undo(2, (_, row) => new Box(row))!.Content.ShouldBe("box 2");
    _rows.Look(2)!.Content.ShouldBe("box 2");
    _rows.Look(3).ShouldBeSameAs(untouched);
    _rows.Undo(99, (_, row) => new Box(row)).ShouldBeNull();

    _rows.Commit(3, null);
    (_rows.Look(3), _rows.RowOf(3), _rows.Contains(3)).ShouldBe((null, null, false), "It's over");
    Save().ShouldBeEmpty();
  }

  [Fact]
  public void TestWhatChangesBehindItsBackIsFound() {
    _rows.Forgotten(Write).ShouldBeEmpty();
    _rows.Values.Last().Content = "changed";
    _rows.Changes(Write).ShouldBeEmpty();
    _rows.Forgotten(Write).ShouldBe([3ul]);
    _ = _rows[3];
    _rows.Forgotten(Write).ShouldBeEmpty();
    Save().ShouldBe([new(3, "changed")]);
  }

  [Fact]
  public void TestRowsFromTheDatabaseAreOnlyWrittenAgainWhenTheyWouldSayItDifferently() {
    var rows = new SavedRows<Box>();
    foreach (var id in (ulong[])[1, 2]) rows.TryAdd(id, new Box($"box {id}"));
    rows.Load(new Dictionary<ulong, string> { [1] = "box 1", [2] = "BOX 2" });
    rows.Changes(Write).ShouldBe([new(2, "box 2")]);
  }
}
