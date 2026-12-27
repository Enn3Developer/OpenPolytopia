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
      "Picked two baskets off the nearest hill and called it an empire"),
    [TribeType.Bardur] = new("Bardur", "#9BB08F", "#B9B6AE", "#3F6B52",
      "Cold ground gives them berries, and good aim gives them the rest"),
    [TribeType.Oumaji] = new("Oumaji", "#E6C47C", "#EFDCAE", "#8A9A48",
      "Walking across this much sand was clearly a job for someone else"),
    [TribeType.Kickoo] = new("Kickoo", "#5DBE79", "#EFDCAE", "#2F9160",
      "Three palm trees count as a forest if the fishing is good"),
    [TribeType.Vengir] = new("Vengir", "#7A6C7E", "#5E5460", "#4A3F50",
      "Bare rock makes terrible soup, so they hammered out a sword"),
    [TribeType.Elyrion] = new("Elyrion", "#8CC7A8", "#E2D0DE", "#A877C2",
      "Would never harm a leaf, yet keep a dragon egg warm by the fire"),
    [TribeType.XinXi] = new("Xin-Xi", "#A3C267", "#EFDCAE", "#E59AB4",
      "Miners brush pink petals off their pickaxes on the way up the slope"),
    [TribeType.Zebasi] = new("Zebasi", "#DDB154", "#EFDCAE", "#9A9440",
      "Farmers so good their neighbors keep dropping by at harvest time"),
    [TribeType.Hoodrick] = new("Hoodrick", "#A9A04E", "#EFDCAE", "#C7702F",
      "Not everything falling in these woods is a leaf"),
    [TribeType.AiMo] = new("Ai-Mo", "#86C4AE", "#CFCBBE", "#3F8C86",
      "Up in the quiet hills, a short pause for thought can last all week"),
    [TribeType.Quetzali] = new("Quetzali", "#57A85E", "#EFDCAE", "#2C7A48",
      "Sweet fruit hangs everywhere here, and none of it is yours"),
    [TribeType.Yadakk] = new("Yadakk", "#C9B469", "#EFDCAE", "#8A8A46",
      "Will build a road straight to your front door"),
    [TribeType.Polaris] = new("Polaris", "#DCE9EE", "#F1F6F7", "#8FC3DA",
      "Wherever they settle, summer packs its bags and the harbor turns into a skating rink"),
    [TribeType.Aquarion] = new("Aquarion", "#D9CB9A", "#F2E4BE", "#D9796B",
      "Looked at dry land, shook their heads, and built their houses on the sea floor"),
    [TribeType.Cymanti] = new("Cymanti", "#8E9A3F", "#A39569", "#6E4B72",
      "An army with far too many legs and not a single helmet in sight"),
    [TribeType.Luxidoor] = new("Luxidoor", "#D29D92", "#EFDCAE", "#3E7D4F",
      "Everyone else brings a useful skill while they bring forty spare bedrooms"),
  };

  /// <summary>Land that nobody has ever heard of looks like the one of Imperius.</summary>
  public static TribeSheet Of(TribeType tribe) => _sheets.TryGetValue(tribe, out var sheet) ? sheet : _sheets[TribeType.Imperius] with { Name = tribe.ToString(), Story = "" };

  public static string NameOf(TribeType tribe) => Of(tribe).Name;
  public static string StoryOf(TribeType tribe) => Of(tribe).Story;
}
