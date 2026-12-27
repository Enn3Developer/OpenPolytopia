namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>The house rules of a table: a hand of cards, and whichever is turned over counts.</summary>
internal sealed partial class HouseWindow : Dialog {
  private const float WIDTH = 218f, HEIGHT = 224f, PICTURE = 74f;

  private readonly Dictionary<HouseRules, Button> _cards = [];
  private HouseRules _rules;

  /// <summary>Raised when somebody has turned over a card.</summary>
  public event Action? Changed;

  public HouseWindow() {
    foreach (var card in HouseCards.All) _cards[card.Rule] = CardOf(card);
    Furnish(Ui.Text("House rules"), 16, Ui.Grid(3, 12, 12, [.. _cards.Values]), Ui.Text(HouseCards.NOTE, "Caption", align: HorizontalAlignment.Center), Done(48f).Centered());
  }

  /// <summary>The rules that count.</summary>
  public HouseRules Rules {
    get => _rules;
    set {
      _rules = value;
      foreach (var (rule, card) in _cards) card.ThemeTypeVariation = value.Has(rule) ? "CardPrimaryButton" : "CardButton";
    }
  }

  /// <summary>What is on the button that leads here.</summary>
  public string Summary => HouseCards.NamesOf(_rules).ToList() switch { [] => HouseCards.BY_THE_BOOK, [var one] => one, var several => $"{several.Count} house rules" };

  public void Open() => Appear();

  private Button CardOf(HouseCard card) {
    var button = Ui.Button("", "CardButton", () => {
      Rules ^= card.Rule;
      Changed?.Invoke();
    });
    button.CustomMinimumSize = new Vector2(WIDTH, HEIGHT);
    var words = Ui.Column(4, Ui.Picture(card.Picture(MySet.Color), PICTURE, PICTURE).Centered(), Ui.Text(card.Name, "Strong", align: HorizontalAlignment.Center).Sized(18), Ui.Paragraph(card.Meaning, "Caption", HorizontalAlignment.Center));
    words.Alignment = BoxContainer.AlignmentMode.Center;
    button.Cover(words);
    (words.OffsetLeft, words.OffsetRight, words.OffsetTop, words.OffsetBottom) = (14f, -14f, 10f, -10f);
    return button;
  }
}
