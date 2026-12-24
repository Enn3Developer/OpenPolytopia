namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>What remains of the matches that are over: the shelf with the medals, and what one knows about the others at a table.</summary>
public partial class Lobby {
  private MedalShelf _shelf = null!;
  private Label _medalsLabel = null!;
  private Control _newMedals = null!;

  /// <summary>The shelf goes above the matches that its medals come from.</summary>
  private Control UnderTheShelf(Control matches) => Ui.Column(36, _shelf = new MedalShelf(), matches.Tall()).Grow();

  private void ListenAboutMedals() {
    Sub(() => _network.OnMedals += OnMedals, () => _network.OnMedals -= OnMedals);
    Sub(() => _network.OnVersusChanged += OnVersusChanged, () => _network.OnVersusChanged -= OnVersusChanged);
    _network.RequestMedals();
  }

  private void OnMedals(MedalsPacket shelf) {
    _medalsLabel.Text = $"{shelf.Medals.Count} / {MedalCatalog.All.Count}";
    var isLooking = _activeTab == TAB_HISTORY;
    _newMedals.Visible = !isLooking && shelf.Medals.Exists(medal => medal.IsNew);
    // New ones wait for somebody to look at them.
    _shelf.Show(isLooking ? shelf : new MedalsPacket { Matches = shelf.Matches, Streak = shelf.Streak, Tribes = shelf.Tribes, Medals = [.. shelf.Medals.Where(medal => !medal.IsNew)] });
  }

  /// <summary>Under the matches, as long as there is something to say: they need all the room there is.</summary>
  private void SayOfHistory(string words) => (_historyStatusLabel.Text, _historyStatusLabel.Visible) = (words, words.Length > 0);

  /// <summary>On the corner of a button, while there is something behind it that has not been seen.</summary>
  private static TextureRect NewsDot() {
    var dot = Ui.Icon("dot", 17f, UiTheme.Danger);
    dot.Visible = false;
    dot.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
    (dot.OffsetLeft, dot.OffsetRight, dot.OffsetTop, dot.OffsetBottom) = (-15f, 2f, -3f, 14f);
    return dot;
  }

  private void OnVersusChanged() {
    _seatsOnShow = "";
    if (Table() is { } table) ShowSeats(table, Decides(table));
  }

  /// <summary>How the matches with somebody have gone so far, for whoever is about to play another one.</summary>
  private string Past(LobbyPlayerData player) =>
    !player.IsBot && _network.Against(player.PlayerId) is { } versus ? $"\nSo far you've won {versus.Won}, and {player.Name} {versus.Lost}" : "";

  /// <summary>How many times the player has won with a tribe. When somebody else is choosing, it's nobody's business.</summary>
  private uint WinsWith(TribeType tribe) => _dressing != 0 ? 0 : _network.Medals?.Tribes.Find(won => won.Tribe == (uint)tribe)?.Wins ?? 0;
}
