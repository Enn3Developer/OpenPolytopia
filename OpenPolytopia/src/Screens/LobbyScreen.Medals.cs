namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>What remains of the matches that are over: the shelf with the medals, and what one knows about the others at a table.</summary>
public partial class LobbyScreen {
  private MedalShelf _shelf = null!;
  private Label _medalsLabel = null!;
  private Control _newMedals = null!, _keyNews = null!;

  /// <summary>The shelf goes above the matches that its medals come from.</summary>
  private Control UnderTheShelf(Control matches) => Ui.Column(36, _shelf = new MedalShelf(), matches.Tall()).Grow();

  private void ListenAboutMedals() {
    Sub(() => _network.OnMedals += OnMedals, () => _network.OnMedals -= OnMedals);
    Sub(() => _network.OnVersusChanged += OnVersusChanged, () => _network.OnVersusChanged -= OnVersusChanged);
    _network.RequestMedals();
  }

  private void OnMedals(MedalsPacket shelf) {
    // Keys don't hang here: they belong to the workbench.
    var medals = shelf.Medals.Where(medal => !Editions.IsKey(medal.Medal)).ToList();
    _keyNews.Visible = WorkbenchWindow.HasNews(shelf);
    _medalsLabel.Text = $"{medals.Count} / {MedalCatalog.All.Count}";
    var isLooking = _activeTab == TAB_HISTORY;
    _newMedals.Visible = !isLooking && medals.Exists(medal => medal.IsNew);
    // New ones wait for somebody to look at them.
    _shelf.Show(new MedalsPacket { Matches = shelf.Matches, Streak = shelf.Streak, Tribes = shelf.Tribes, Medals = [.. medals.Where(medal => isLooking || !medal.IsNew)] });
  }

  /// <summary>Under the matches, as long as there is something to say: they need all the room there is.</summary>
  private void SayOfHistory(string words) => (_historyStatusLabel.Text, _historyStatusLabel.Visible) = (words, words.Length > 0);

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
