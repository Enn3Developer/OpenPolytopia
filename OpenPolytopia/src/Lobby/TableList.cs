namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>The tables where matches are being prepared: one's own first, then the ones where there is somebody to play with.</summary>
internal sealed partial class TableList : PanelContainer {
  private const int HEADS_SHOWN = 6;

  private readonly Session _session = Session.Current;
  private readonly VBoxContainer _rows = Ui.Column(8);
  private readonly Label _status = Ui.Text("", "Caption").Grow();
  private readonly Button _new;

  public event Action? NewPressed;
  /// <summary>Somebody wants to go back to a table where they have a seat, or to sit down at another one.</summary>
  public event Action<LobbyData>? BackPressed, JoinPressed;

  public TableList() {
    _status.ClipText = true;
    _new = Ui.TokenButton("New match", "PrimaryButton", "map", 30, () => NewPressed?.Invoke());
    this.Lay(_session.AtHome ? "Your tables" : "Open tables", Ui.Column(12, Ui.Row(14, _status, _new), Ui.Scroll(_rows).Tall())).Tall();
  }

  public void Say(string text, bool isError) {
    _status.Text = text;
    _status.Paint(isError ? UiTheme.Danger : UiTheme.InkSoft);
  }

  public void Refresh() {
    _new.Disabled = !_session.Authenticated;
    Ui.Clear(_rows);
    var tables = _session.Lobbies;
    foreach (var table in tables.OrderByDescending(IsMine).ThenByDescending(IsAnybodyThere).ThenBy(table => table.Id)) _rows.AddChild(Row(table, tables));
    if (tables.Count == 0) {
      _rows.AddChild(LobbyParts.Nothing("cards", _session.AtHome ? "The bots are ready when you are. Press New match, and they will sit down."
        : "Nobody has set a table. Press New match: you can play with friends, with bots, or with both."));
    }
  }

  private bool IsMine(LobbyData table) => table[_session.PlayerId] != null;
  private static bool IsAnybodyThere(LobbyData table) => table.Players.Any(player => !player.IsBot && player.Online);

  private PanelContainer Row(LobbyData table, IReadOnlyList<LobbyData> tables) {
    var isMine = IsMine(table);
    var title = Ui.Text(table.Name, "Strong").Sized(18);
    // Whose it is doesn't depend on who decides while they are away.
    var owner = table.Players.FirstOrDefault(player => !player.IsBot);
    var whose = owner == null || owner.PlayerId == _session.PlayerId ? "Your" : $"{owner.Name}'s";
    var note = Ui.Text($"{whose} table. {TableWords.MapOf(table.MapType, table.WorldSize)}, {TableWords.RulesOf(table)}{(IsAnybodyThere(table) ? "" : ". Nobody is there now")}", "Caption");
    LobbyParts.Clip(title, note);
    var isFull = table.PlayersCount >= table.MaxPlayers;
    var button = isMine
      ? Ui.Button("Go back", "SmallSuccessButton", () => BackPressed?.Invoke(table))
      : Ui.Button(table.Starting ? "Starting" : isFull ? "Full" : "Join", "SmallPrimaryButton", () => JoinPressed?.Invoke(table));
    (button.Disabled, button.CustomMinimumSize, button.SizeFlagsVertical) = (!isMine && (isFull || table.Starting), new Vector2(92f, 40f), SizeFlags.ShrinkCenter);
    var row = Ui.Panel(isMine ? "InsetMine" : "Inset", Ui.Row(16, Heads(table, tables), Ui.Column(-1, title, note).Grow(), Ui.Text($"{table.PlayersCount}/{table.MaxPlayers}", "Number"), button));
    row.TooltipText = $"{note.Text}\n" + string.Join("\n", table.Players.Select(player => $"{TableWords.NameOf(player)}, {TableWords.TribeOf(player.Tribe)}{(player.Online ? "" : ", away")}"));
    return row;
  }

  private static HBoxContainer Heads(LobbyData table, IReadOnlyList<LobbyData> tables) {
    var heads = Ui.Row(-9);
    foreach (var player in table.Players.Take(HEADS_SHOWN)) {
      var color = TableWords.ColorOf(table, player);
      var head = new Medallion(44f, color, PortraitStudio.Head(Edition.Of(player), color));
      if (!player.Online) head.Modulate = new Color(1f, 1f, 1f, 0.45f);
      heads.AddChild(head);
    }
    for (var i = table.Players.Count; i < Math.Min(table.MaxPlayers, HEADS_SHOWN); i++) {
      var free = Ui.Token("meeple", 40f, UiTheme.PaperEdge);
      free.Modulate = new Color(1f, 1f, 1f, 0.6f);
      heads.AddChild(free);
    }
    // The names begin at the same place in every row, as far to the left as the fullest table lets them.
    heads.CustomMinimumSize = new Vector2((Math.Min(HEADS_SHOWN, tables.Max(other => Math.Max(other.MaxPlayers, (uint)other.Players.Count))) * 35f) + 9f, 0f);
    return heads;
  }
}
