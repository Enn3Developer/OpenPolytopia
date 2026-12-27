namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>A house rule, as it's told to who plays with it.</summary>
/// <param name="Rule">Which one.</param>
/// <param name="Name">What it's called.</param>
/// <param name="Meaning">What it does.</param>
/// <param name="Picture">What is on its card, in the paint of whoever looks at it.</param>
internal sealed record HouseCard(HouseRules Rule, string Name, string Meaning, Func<Color, Texture2D> Picture);

/// <summary>All the house rules, in the order in which they are dealt.</summary>
internal static class HouseCards {
  public const string BY_THE_BOOK = "By the book", NOTE = "House-rule matches are just for fun: no medals or rankings";

  public static IReadOnlyList<HouseCard> All { get; } = [
    new(HouseRules.RollForIt, "Roll to Hit", "Every attack rolls a die: 1 misses (still hit back), 6 deals double.", _ => PortraitStudio.Model("table/die", Colors.White, 28f, -30f)),
    new(HouseRules.Fireworks, "Short Fuse", $"Slain units explode: neighbors lose {House.BANG} health, friends too. Blasts chain.", _ => PortraitStudio.Token("bomb")),
    new(HouseRules.FindersKeepers, "Finders Keepers", "Defeated enemies don't die. They join you on the spot at half health.", color => PortraitStudio.Model("table/meeples", color, 0f, -34f)),
    new(HouseRules.SpecialDelivery, "Special Delivery", $"A parcel drops every {House.POST} turns; all see where. Reach it, open it, keep it.", color => PortraitStudio.Model("table/delivery", color, 30f, -30f)),
    new(HouseRules.BigBrother, "Heavy Company", "Every side starts with its biggest unit already waiting by the capital.", color => PortraitStudio.Unit(TroopType.Giant, TribeType.Imperius, color)),
    new(HouseRules.Checkmate, "Checkmate", "Lose your capital and you're out, other cities or not.", _ => PortraitStudio.Token("crown")),
  ];

  /// <summary>The ones that a table plays with.</summary>
  public static IEnumerable<HouseCard> Of(HouseRules rules) => All.Where(card => rules.Has(card.Rule));
  public static IEnumerable<string> NamesOf(HouseRules rules) => Of(rules).Select(card => card.Name);
}
