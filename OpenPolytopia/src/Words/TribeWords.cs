namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Godot;

/// <summary>What there is to say about a tribe, and the colors of its land.</summary>
/// <param name="Name">What it's called.</param>
/// <param name="Ground">Color of the ground.</param>
/// <param name="Shore">Color of the beach where that ends in the sea.</param>
/// <param name="Forest">Color of the trees.</param>
/// <param name="Story">What makes it different from the others.</param>
internal sealed record TribeSheet(string Name, Color Ground, Color Shore, Color Forest, string Story) {
  public TribeSheet(string name, string ground, string shore, string forest, string story) : this(name, Color.FromHtml(ground), Color.FromHtml(shore), Color.FromHtml(forest), story) { }
}

/// <summary>All the tribes in words and colors: whoever adds one adds a line here.</summary>
internal static class TribeWords {
  private static readonly Dictionary<TribeType, TribeSheet> _sheets = new() {
    [TribeType.Imperius] = new("Imperius", "#86B956", "#EFDCAE", "#5C9440",
      "Fruit on every hill, and a city that grows from the first turn"),
    [TribeType.Bardur] = new("Bardur", "#9BB08F", "#B9B6AE", "#3F6B52",
      "In their snow nothing grows but berries: the hunt feeds the first cities"),
    [TribeType.Oumaji] = new("Oumaji", "#E6C47C", "#EFDCAE", "#8A9A48",
      "A desert with nothing in the way, and a rider to cross it"),
    [TribeType.Kickoo] = new("Kickoo", "#5DBE79", "#EFDCAE", "#2F9160",
      "Islands, palm trees and more fish than they can eat"),
    [TribeType.Vengir] = new("Vengir", "#7A6C7E", "#5E5460", "#4A3F50",
      "Barren rocks rich in ore, and a swordsman from the first turn"),
    [TribeType.Elyrion] = new("Elyrion", "#8CC7A8", "#E2D0DE", "#A877C2",
      "They never harm a forest: wild animals turn into Polytaurs, and eggs into dragons"),
    [TribeType.XinXi] = new("Xin-Xi", "#A3C267", "#EFDCAE", "#E59AB4",
      "Cherry trees at the feet of high mountains that hide a lot of ore"),
    [TribeType.Zebasi] = new("Zebasi", "#DDB154", "#EFDCAE", "#9A9440",
      "An open savanna, and farmers who know what to do with it"),
    [TribeType.Hoodrick] = new("Hoodrick", "#A9A04E", "#EFDCAE", "#C7702F",
      "Autumn woods, and an archer behind the trees"),
    [TribeType.AiMo] = new("Ai-Mo", "#86C4AE", "#CFCBBE", "#3F8C86",
      "Quiet highlands, and a mind bender who has thought about it for a long time"),
    [TribeType.Quetzali] = new("Quetzali", "#57A85E", "#EFDCAE", "#2C7A48",
      "A jungle rich in fruit, and a defender who guards it"),
    [TribeType.Yadakk] = new("Yadakk", "#C9B469", "#EFDCAE", "#8A8A46",
      "Open plains and long roads, good for trade"),
    [TribeType.Polaris] = new("Polaris", "#DCE9EE", "#F1F6F7", "#8FC3DA",
      "Whatever they take freezes, land and sea, and they slide over it while the others look for a boat"),
    [TribeType.Aquarion] = new("Aquarion", "#D9CB9A", "#F2E4BE", "#D9796B",
      "Their land is under water, and they like it that way: the whole army swims, and no ship is needed"),
    [TribeType.Cymanti] = new("Cymanti", "#8E9A3F", "#A39569", "#6E4B72",
      "Insects: poison, spores that grow like farms, and nothing that looks like a soldier"),
    [TribeType.Luxidoor] = new("Luxidoor", "#D29D92", "#EFDCAE", "#3E7D4F",
      "They have never had to learn a thing: their palace is bigger than anybody else's"),
  };

  /// <summary>Land that nobody has ever heard of looks like the one of Imperius.</summary>
  public static TribeSheet Of(TribeType tribe) => _sheets.TryGetValue(tribe, out var sheet) ? sheet : _sheets[TribeType.Imperius] with { Name = tribe.ToString(), Story = "" };

  public static string NameOf(TribeType tribe) => Of(tribe).Name;
  public static string StoryOf(TribeType tribe) => Of(tribe).Story;
}
