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
internal sealed record HouseRuleCard(HouseRules Rule, string Name, string Meaning, Func<Color, Texture2D> Picture);

/// <summary>The house rules of a table: a hand of cards, and whichever is turned over counts.</summary>
public partial class Lobby {
  internal static readonly IReadOnlyList<HouseRuleCard> HOUSE_RULES = [
    new(HouseRules.RollForIt, "Roll to Hit", "Every attack rolls a die: 1 misses (still hit back), 6 deals double.", _ => PortraitStudio.Model("table/die", Colors.White, 28f, -30f)),
    new(HouseRules.Fireworks, "Short Fuse", $"Slain units explode: neighbors lose {House.BANG} health, friends too. Blasts chain.", _ => PortraitStudio.Token("bomb")),
    new(HouseRules.FindersKeepers, "Finders Keepers", "Defeated enemies don't die. They join you on the spot at half health.", color => PortraitStudio.Model("table/meeples", color, 0f, -34f)),
    new(HouseRules.SpecialDelivery, "Special Delivery", $"A parcel drops every {House.POST} turns; all see where. Reach it, open it, keep it.", color => PortraitStudio.Model("table/delivery", color, 30f, -30f)),
    new(HouseRules.BigBrother, "Heavy Company", "Every side starts with its biggest unit already waiting by the capital.", color => PortraitStudio.Unit(TroopType.Giant, TribeType.Imperius, color)),
    new(HouseRules.Checkmate, "Checkmate", "Lose your capital and you're out, however many other cities you hold.", _ => PortraitStudio.Token("crown")),
  ];
  internal const string BY_THE_BOOK = "By the book", HOUSE_NOTE = "House-rule matches are just for fun: no medals or rankings";
  private const float RULE_WIDTH = 206f, RULE_HEIGHT = 196f;

  private readonly Dictionary<HouseRules, Button> _ruleCards = [];
  private Control _house = null!;
  private Button _houseButton = null!;
  private HouseRules _houseRules;

  /// <summary>The names of the rules that count, in the order in which they are dealt.</summary>
  internal static IEnumerable<string> NamesOf(HouseRules rules) => HOUSE_RULES.Where(card => rules.Has(card.Rule)).Select(card => card.Name);

  private Control BuildHouse() {
    var cards = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) cards.AddThemeConstantOverride(side, 12);
    foreach (var card in HOUSE_RULES) cards.AddChild(_ruleCards[card.Rule] = RuleCard(card));
    var done = Ui.Button("Done", "PrimaryButton", () => _house.Visible = false);
    done.CustomMinimumSize = new Vector2(150f, 48f);
    _house = Ui.Stage(Ui.Panel("Modal", Ui.Column(16, Ui.NamePlate(Ui.Text("House rules"), 56f, centered: true, room: 6f), cards,
      Ui.Text(HOUSE_NOTE, "Caption", align: HorizontalAlignment.Center), done.Centered())), () => _house.Visible = false);
    return _house;
  }

  private Button RuleCard(HouseRuleCard card) {
    var button = Ui.Button("", "CardButton", () => {
      _houseRules ^= card.Rule;
      ShowHouse();
      SendRules();
    });
    button.CustomMinimumSize = new Vector2(RULE_WIDTH, RULE_HEIGHT);
    var meaning = Ui.Paragraph(card.Meaning, "Caption", HorizontalAlignment.Center);
    var words = Ui.Column(4, Ui.Picture(card.Picture(MyColor), 74f, 74f).Centered(), Ui.Text(card.Name, "Strong", align: HorizontalAlignment.Center).Sized(18), meaning);
    words.Alignment = BoxContainer.AlignmentMode.Center;
    button.AddChild(words);
    words.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    (words.OffsetLeft, words.OffsetRight, words.OffsetTop, words.OffsetBottom) = (14f, -14f, 10f, -10f);
    return button;
  }

  /// <summary>Turns over the cards of the rules that count, and says how many there are on the button that leads to them.</summary>
  private void ShowHouse() {
    foreach (var (rule, card) in _ruleCards) card.ThemeTypeVariation = _houseRules.Has(rule) ? "CardPrimaryButton" : "CardButton";
    var names = NamesOf(_houseRules).ToList();
    _houseButton.Text = names.Count switch { 0 => BY_THE_BOOK, 1 => names[0], _ => $"{names.Count} house rules" };
  }
}
