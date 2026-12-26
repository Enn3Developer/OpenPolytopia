namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>A house rule, as it's told to who plays with it.</summary>
internal sealed record HouseRuleCard(HouseRules Rule, string Name, string Meaning, string Token);

/// <summary>The house rules of a table: a hand of cards, and whichever is turned over counts.</summary>
public partial class Lobby {
  internal static readonly IReadOnlyList<HouseRuleCard> HOUSE_RULES = [
    new(HouseRules.FullPockets, "Full Pockets", $"Everybody starts with {House.POCKET_MONEY} more coins", "coin"),
    new(HouseRules.SlowMorning, "Slow Morning", $"Nobody can attack before turn {House.MORNING + 1}", "hourglass"),
    new(HouseRules.CheapLessons, "Cheap Lessons", "Technologies cost a third less", "rulebook"),
    new(HouseRules.TreasureHunt, "Treasure Hunt", "Twice as many ruins", "map"),
    new(HouseRules.OpenBooks, "Open Books", "Everybody sees what the others research", "book"),
    new(HouseRules.CrownJewels, "Crown Jewels", "Whoever loses the capital is out", "crown"),
  ];
  private const float RULE_WIDTH = 206f, RULE_HEIGHT = 196f;
  /// <summary>How long the table may take to say what has been asked for last.</summary>
  private const double ANSWER_TIME = 1.5;

  private readonly Dictionary<HouseRules, Button> _ruleCards = [];
  private Control _house = null!;
  private Button _houseButton = null!;
  private HouseRules _houseRules;
  /// <summary>Until when what the table says can still be from before the last card was turned over.</summary>
  private ulong _houseUntil;

  /// <summary>The names of the rules that count, in the order in which they are dealt.</summary>
  internal static IEnumerable<string> NamesOf(HouseRules rules) => HOUSE_RULES.Where(card => rules.Has(card.Rule)).Select(card => card.Name);

  private Control BuildHouse() {
    var cards = new GridContainer { Columns = 3, MouseFilter = MouseFilterEnum.Ignore };
    foreach (var side in (string[])["h_separation", "v_separation"]) cards.AddThemeConstantOverride(side, 12);
    foreach (var card in HOUSE_RULES) cards.AddChild(_ruleCards[card.Rule] = RuleCard(card));
    var done = Ui.Button("Done", "PrimaryButton", () => _house.Visible = false);
    done.CustomMinimumSize = new Vector2(150f, 48f);
    _house = Ui.Stage(Ui.Panel("Modal", Ui.Column(16, Ui.NamePlate(Ui.Text("House rules"), 56f, centered: true, room: 6f), cards,
      Ui.Text("Medals and rankings are only for matches by the book", "Caption", align: HorizontalAlignment.Center), done.Centered())), () => _house.Visible = false);
    return _house;
  }

  private Button RuleCard(HouseRuleCard card) {
    var button = Ui.Button("", "CardButton", () => {
      _houseRules ^= card.Rule;
      _houseUntil = Time.GetTicksMsec() + (ulong)(ANSWER_TIME * 1000.0);
      ShowHouse();
      SendRules();
      // If it never agrees, the table is right.
      GetTree().CreateTimer(ANSWER_TIME + 0.1).Timeout += () => {
        if (IsInstanceValid(this) && IsInsideTree() && _houseUntil != 0 && Table() is { } table) ReadHouse(table);
      };
    });
    button.CustomMinimumSize = new Vector2(RULE_WIDTH, RULE_HEIGHT);
    var meaning = Ui.Paragraph(card.Meaning, "Caption", HorizontalAlignment.Center);
    var words = Ui.Column(4, Ui.Token(card.Token, 74f).Centered(), Ui.Text(card.Name, "Strong", align: HorizontalAlignment.Center).Sized(18), meaning);
    words.Alignment = BoxContainer.AlignmentMode.Center;
    button.AddChild(words);
    words.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    (words.OffsetLeft, words.OffsetRight, words.OffsetTop, words.OffsetBottom) = (14f, -14f, 10f, -10f);
    return button;
  }

  /// <summary>
  /// Reads the rules of a table. Whoever turns over several cards in a row is faster than the answers: those that come in between don't turn
  /// any of them back.
  /// </summary>
  private void ReadHouse(LobbyData table) {
    if (table.House != _houseRules && Time.GetTicksMsec() < _houseUntil) return;
    (_houseRules, _houseUntil) = (table.House, 0);
    ShowHouse();
  }

  /// <summary>Turns over the cards of the rules that count, and says how many there are on the button that leads to them.</summary>
  private void ShowHouse() {
    foreach (var (rule, card) in _ruleCards) card.ThemeTypeVariation = _houseRules.Has(rule) ? "CardPrimaryButton" : "CardButton";
    var names = NamesOf(_houseRules).ToList();
    _houseButton.Text = names.Count switch { 0 => "By the book", 1 => names[0], _ => $"{names.Count} house rules" };
  }
}
