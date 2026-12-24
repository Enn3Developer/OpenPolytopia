namespace OpenPolytopia;

using System.Collections.Generic;
using Common;

/// <summary>The chapters of the rulebook, in the order they are bound.</summary>
internal enum Chapter { Rules, Units, Buildings, Land, Tech, Tribes }

/// <summary>Everything about the land that is neither built nor walks around.</summary>
internal enum Land {
  Field, Forest, Mountain, Water, Ocean, Fruit, Crop, Animal, Ore, Fish, Starfish, Kelp, Village, City, Ruin, Lighthouse, Fog, Ice, Flooded, Spores,
}

/// <summary>A number in an entry: the miniature that stands for it, its name, how much it is.</summary>
internal readonly record struct Measure(string Token, string Name, string Value);

/// <summary>Another entry to go to, with a few words about why, and the tribe whose version of it the picture shows.</summary>
internal readonly record struct Link(string Id, string Note = "", TribeType? Of = null);

/// <summary>One thing said in a section.</summary>
internal abstract record Passage;

/// <summary>Plain words.</summary>
internal sealed record Words(string Text) : Passage;

/// <summary>A name with its meaning, as the skills of a unit.</summary>
internal sealed record Fact(string Name, string Meaning) : Passage;

/// <summary>Other entries, as cards to click. The small ones are only a picture and a name.</summary>
internal sealed record Cards(IReadOnlyList<Link> To, bool Small = false) : Passage;

/// <summary>Who to look for and who to keep away from.</summary>
internal sealed record Versus(IReadOnlyList<Link> Good, IReadOnlyList<Link> Bad) : Passage {
  /// <summary>As many as there is room for on a line.</summary>
  public const int MOST = 4;
}

/// <summary>A picture with a name and a few words: nothing to click.</summary>
/// <param name="Picture">Its name, see <see cref="PlateMaker.Figure"/>.</param>
/// <param name="Name">What it is.</param>
/// <param name="Note">What it does.</param>
internal readonly record struct Figure(string Picture, string Name, string Note);

/// <summary>Pictures in a row.</summary>
internal sealed record Figures(IReadOnlyList<Figure> Of) : Passage;

/// <summary>Keys worth knowing, with what they do.</summary>
internal sealed record Keys(params (string Key, string Meaning)[] Of) : Passage;

internal sealed record Section(string Title, params Passage[] Passages) {
  /// <summary>Good to know, but not needed: it goes at the bottom of the first page.</summary>
  public bool Aside { get; init; }
}

/// <summary>Something to look up in the rulebook. What it says comes from the data of the game, and only the wit is written by hand.</summary>
/// <param name="Id">Where it is, as <c>unit/warrior</c>.</param>
/// <param name="Chapter">The chapter it belongs to.</param>
/// <param name="Name">What it is called everywhere else in the game.</param>
/// <param name="Kind">What kind of thing it is, in a couple of words.</param>
/// <param name="Story">A sentence or two to get to know it.</param>
internal sealed record RuleEntry(string Id, Chapter Chapter, string Name, string Kind, string Story) {
  /// <summary>What is written below the big picture, where it is made of several ones in a row.</summary>
  public IReadOnlyList<string> Captions { get; init; } = [];
  public IReadOnlyList<Measure> Measures { get; init; } = [];
  public IReadOnlyList<Section> Sections { get; init; } = [];
  /// <summary>Other words that somebody could look for.</summary>
  public string Keywords { get; init; } = "";

  /// <summary>Every other entry that this one leads to.</summary>
  public IEnumerable<string> Leads {
    get {
      foreach (var section in Sections) {
        foreach (var passage in section.Passages) {
          IEnumerable<Link> links = passage switch {
            Cards cards => cards.To,
            Versus versus => [.. versus.Good, .. versus.Bad],
            _ => [],
          };
          foreach (var link in links) yield return link.Id;
        }
      }
    }
  }
}
