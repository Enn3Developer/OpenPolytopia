namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>The pots of paint that go around at a table: whoever wants another one takes it, for this table only.</summary>
internal sealed partial class PaintWindow : Dialog {
  private const float POT = 70f;
  private const int IN_A_ROW = 5;

  private readonly Label _title = Ui.Text("");
  private readonly GridContainer _shelf = Ui.Grid(IN_A_ROW, 8, 8);

  /// <summary>Raised when somebody at the table has taken another pot.</summary>
  public event Action<LobbyPlayerData, byte>? Taken;

  public PaintWindow() => Furnish(_title, 18, _shelf);

  /// <summary>The pots that others have, or that look like theirs, are not on the shelf any more.</summary>
  public void Open(LobbyData table, LobbyPlayerData player, bool isMe) {
    _title.Text = isMe ? "Your paint for this table" : $"Paint for {player.Name}";
    Ui.Clear(_shelf);
    for (var paint = (byte)1; paint <= Paints.COUNT; paint++) _shelf.AddChild(Pot(table, player, paint));
    Appear();
  }

  private Button Pot(LobbyData table, LobbyPlayerData player, byte paint) {
    // Bots look for something else when a person wants what they have.
    var owner = table.Players.FirstOrDefault(other => other.PlayerId != player.PlayerId && (!other.IsBot || player.IsBot) && Paints.AreAlike(other.Paint, paint));
    var pot = Ui.Button("", player.Paint == paint ? "CardPrimaryButton" : "CardButton", () => {
      Close();
      if (player.Paint != paint) Taken?.Invoke(player, paint);
    }, tooltip: owner == null ? Paints.All[paint].Name : owner.Paint == paint ? $"Taken by {owner.Name}" : $"Too close to {owner.Name}'s paint");
    (pot.CustomMinimumSize, pot.Disabled) = (new Vector2(POT + 26f, POT + 14f), owner != null);
    var picture = Ui.Picture(PortraitStudio.Model("table/paint_pot", Palette.OfPaint(paint), 45f, -34f), POT, POT);
    if (owner != null) picture.Modulate = new Color(1f, 1f, 1f, 0.28f);
    pot.AddChild(picture);
    picture.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
    (picture.OffsetLeft, picture.OffsetRight, picture.OffsetTop, picture.OffsetBottom) = (-POT * 0.5f, POT * 0.5f, -POT * 0.5f, POT * 0.5f);
    return pot;
  }
}
