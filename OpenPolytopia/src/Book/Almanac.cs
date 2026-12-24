namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>
/// Everything the rulebook knows. Prices, numbers and who has what come from the same data that matches are played with,
/// and fights from the same rules: when those change, the book has already been printed again.
/// </summary>
internal sealed partial class Almanac {
  /// <summary>Words of a text that are too short to be looked for in the middle of a page.</summary>
  private const int LEAST_LETTERS = 3;
  /// <summary>What it's worth to have the words in the name, at least.</summary>
  private const int NAMED = 60;

  private static readonly TroopType[] _troopTypes = Enum.GetValues<TroopType>();
  private static readonly BuildingType[] _buildingTypes = Enum.GetValues<BuildingType>();
  private static readonly BranchType[] _branchTypes = Enum.GetValues<BranchType>();
  private static Almanac? _shared;

  private readonly Dictionary<string, RuleEntry> _entries = [];
  private readonly Dictionary<TribeType, TechTreeDefinition> _trees = [];
  private readonly TribeManager _tribes = new();
  /// <summary>In the order of the window where they are chosen.</summary>
  private readonly TribeType[] _tribeTypes;
  /// <summary>A match with nobody in it, for the rules that ask for one.</summary>
  private readonly ClientGameState _table = new();

  /// <summary>The one that everybody reads: it takes a moment to write.</summary>
  public static Almanac Shared => _shared ??= new Almanac();

  public TroopManager Troops => _table.Troops;
  public BuildingManager Buildings => _table.Buildings;
  /// <summary>In the order of the book.</summary>
  public IReadOnlyList<RuleEntry> Entries { get; }

  public RuleEntry? this[string id] => _entries.GetValueOrDefault(id);

  public Almanac() {
    if (EmbeddedResources.LoadTribes() is { } tribes) _tribes.RegisterTribes(tribes);
    _tribeTypes = [.. _tribes.Tribes.Keys];
    foreach (var tribe in _tribeTypes) _trees[tribe] = _table.TechTreeDefinition.ForTribe(_tribes[tribe]);
    Entries = [.. Lessons.All(this), .. WriteUnits(), .. WriteBuildings(), .. WriteLand(), .. WriteTechs(), .. WriteTribes()];
    foreach (var entry in Entries) _entries.Add(entry.Id, entry);
  }

  // Where things are ---------------------------------------------------------------------------------------------------

  public static string IdOf(TroopType type) => $"unit/{type}";
  public static string IdOf(BuildingType type) => $"building/{type}";
  public static string IdOf(TribeType type) => $"tribe/{type}";
  public static string IdOf(Land land) => $"land/{land}";
  public static string IdOfTech(string tech) => $"tech/{tech}";

  public IEnumerable<RuleEntry> In(Chapter chapter) => Entries.Where(entry => entry.Chapter == chapter);

  public Tribe? DataOf(TribeType tribe) => _tribes[tribe];
  public TechTreeDefinition TreeOf(TribeType? tribe) => tribe is { } own ? _trees[own] : _table.TechTreeDefinition;

  /// <summary>What a technology costs to whoever owns some cities.</summary>
  public uint PriceOf(string tech, TribeType? tribe, uint cities) => new TechTree(TreeOf(tribe)).ComputeCost(tech, cities) ?? 0;

  /// <summary>The way to a technology, as a tribe calls it, with what it costs at the beginning.</summary>
  private Link ToTech(string tech, TribeType? tribe) {
    var known = TreeOf(tribe).Resolve(tech);
    return new Link(IdOfTech(known), $"{PriceOf(known, tribe, 1)}★ with one city");
  }

  // Looking for something ------------------------------------------------------------------------------------------------

  /// <summary>
  /// What somebody may be looking for while they are still typing: names first, the shortest before the others, then other
  /// words for the same thing, then whatever talks about it.
  /// </summary>
  public List<RuleEntry> Search(string text, int most = 7) {
    var words = Simple(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (words.Length == 0) return [];
    return [.. Entries.Select((entry, place) => (entry, place, score: words.Min(word => ScoreOf(entry, word))))
      .Where(found => found.score > 0).OrderByDescending(found => found.score).ThenBy(found => found.score >= NAMED ? found.entry.Name.Length : 0).ThenBy(found => found.place).Take(most).Select(found => found.entry)];
  }

  private static int ScoreOf(RuleEntry entry, string word) {
    var name = Simple(entry.Name);
    if (name == word) return 100;
    if (name.StartsWith(word, StringComparison.Ordinal)) return 80;
    if (Begins(name, word)) return NAMED;
    if (Begins(Simple(entry.Keywords), word)) return 45;
    if (Begins(Simple(entry.Kind), word)) return 30;
    if (word.Length < LEAST_LETTERS) return 0;
    if (name.Contains(word, StringComparison.Ordinal)) return 25;
    if (Begins(Simple(entry.Story), word)) return 15;
    return entry.Sections.SelectMany(section => section.Passages).Any(passage => Begins(Simple(TextOf(passage)), word)) ? 10 : 0;
  }

  /// <summary>Whether one of the words of a text begins like this.</summary>
  private static bool Begins(string text, string word) => text.StartsWith(word, StringComparison.Ordinal) || text.Contains(' ' + word, StringComparison.Ordinal);

  private static string TextOf(Passage passage) => passage switch {
    Words words => words.Text,
    Fact fact => $"{fact.Name} {fact.Meaning}",
    _ => "",
  };

  /// <summary>Lower case and nothing but letters, digits and spaces: "Xin-Xi" is found by "xinxi" and by "xin xi".</summary>
  private static string Simple(string text) {
    var plain = new char[text.Length];
    var length = 0;
    foreach (var letter in text) {
      if (char.IsLetterOrDigit(letter)) plain[length++] = char.ToLowerInvariant(letter);
      else if (letter is not ('\'' or '-') && length > 0 && plain[length - 1] != ' ') plain[length++] = ' ';
    }
    return new string(plain, 0, length).TrimEnd();
  }

  // Words -------------------------------------------------------------------------------------------------------------------

  internal static string Count(uint many, string one, string? more = null) => $"{many} {(many == 1 ? one : more ?? one + "s")}";

  /// <summary>Ports, markets and roads.</summary>
  internal static string List(IReadOnlyList<string> names) => names.Count switch {
    0 => "",
    1 => names[0],
    _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
  };

  /// <summary>A Warrior, an Archer.</summary>
  internal static string A(string name) => name[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? $"an {name}" : $"a {name}";
}
