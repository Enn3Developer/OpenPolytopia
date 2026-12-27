namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>A city has grown, and chooses one of two gifts.</summary>
internal sealed partial class GiftWindow : Control {
  private readonly Label _title = Ui.Text("");
  private readonly Gift[] _gifts;
  private readonly Control _stage;
  private Vector2I _city;

  /// <summary>A city has taken the first gift, or the second one.</summary>
  public event Action<Vector2I, uint>? Chosen;

  /// <summary>The city whose gifts are on the table, if any.</summary>
  public Vector2I? City => Visible ? _city : null;

  public GiftWindow() {
    (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
    _gifts = [.. Enumerable.Range(0, 2).Select(which => new Gift(() => {
      Hide();
      Chosen?.Invoke(_city, (uint)which);
    }))];
    _stage = this.Cover(Ui.Stage(Ui.Panel("Modal", Ui.Column(16,
      Ui.NamePlate(_title, 56f, centered: true, room: 8f),
      Ui.Row(20, [.. _gifts.Select(gift => gift.Card)]),
      Ui.Button("Decide Later", "SmallButton", Hide).Centered()))));
    _stage.Visible = true;
  }

  public void Offer(ClientGameState? state, Vector2I city, string name, int level) {
    _city = city;
    _title.Text = $"{name} reached level {level}";
    var giant = state?.Troops.VariantFor(state.TribeOf(state.MyPlayerId), TroopType.Giant) ?? TroopType.Giant;
    var (first, second) = level switch {
      2 => (("Workshop", "+1 coin every turn"), ("Explorer", "Reveals the land around")),
      3 => (("City Wall", "4× defense in the city"), ("Resources", "+5 coins right now")),
      4 => (("Border Growth", "Borders grow to 5×5"), ("Population", "+3 population right now")),
      _ => (("Super Unit", $"A {TechCatalog.TroopDisplayName(giant)} joins you"), ("Park", "+1 coin every turn, +250 points")),
    };
    (Edition Edition, Color Color) mine = state == null ? (TribeType.Imperius, MySet.Color) : (state.EditionOf(state.MyPlayerId), state.ColorOf(state.MyPlayerId));
    _gifts[0].Show(first, Portraits.Reward(level, 0, mine.Edition, mine.Color, giant));
    _gifts[1].Show(second, Portraits.Reward(level, 1, mine.Edition, mine.Color));
    Show();
  }

  private sealed class Gift {
    private readonly TextureRect _picture = Ui.Picture(UiTheme.Icon("star"), 200f, 176f);
    private readonly Label _title = Ui.Text("", "Title", align: HorizontalAlignment.Center);
    private readonly Label _description = Ui.Paragraph("", align: HorizontalAlignment.Center);

    public Button Card { get; }

    public Gift(Action chosen) {
      Card = Ui.Button("", "CardButton", chosen).WakesUpSlowly();
      Card.CustomMinimumSize = new Vector2(270f, 292f);
      Card.Cover(Ui.Margin(18, 16, 18, 20, Ui.Column(4, _picture, _title, _description)));
    }

    public void Show((string Title, string Description) gift, Texture2D picture) =>
      (_title.Text, _description.Text, _picture.Texture) = (gift.Title, gift.Description, picture);
  }
}
