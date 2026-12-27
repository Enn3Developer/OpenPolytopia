namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;

/// <summary>What the notebook has to say about a match: one line for everything that happens. And the few words that stand over the board for a moment.</summary>
internal sealed class Headlines(ClientGameState state) {
  public const string FOUNDED = "Founded!", CAPTURED = "Captured!", CONVERTED = "Converted!", CONNECTED = "Connected!", CUT_OFF = "Cut off!", EXPLODED = "BOOM!";
  public const string PARCEL = "A parcel has landed on the board";

  private bool IsMe(uint player) => player != 0 && player == state.MyPlayerId;
  private string Name(uint player) => People.NameOf(state, player);
  /// <summary>You, or Clara: at the beginning of a line.</summary>
  private string Who(uint player) => IsMe(player) ? "You" : Name(player);
  /// <summary>Your, or Clara's: at the beginning, and in the middle.</summary>
  private string Whose(uint player) => IsMe(player) ? "Your" : $"{Name(player)}'s";
  private string TheirsOrYour(uint player) => IsMe(player) ? "your" : $"{Name(player)}'s";

  // Units --------------------------------------------------------------------------------------------------------------------------------

  /// <param name="winner">Who is still there.</param>
  /// <param name="loser">Who isn't.</param>
  /// <param name="name">What everybody called them, if they had a name.</param>
  public string Defeated(uint winner, TroopData loser, string? name) {
    var unit = $"{TheirsOrYour(loser.Player)} {UnitWords.NameOf(loser.Type)}";
    return $"{Who(winner)} defeated {(name == null ? unit : $"{name}, {unit}")}";
  }

  public string Converted(uint by, uint from, TroopType type) => $"{Who(by)} converted {TheirsOrYour(from)} {UnitWords.NameOf(type)}!";

  public string Promoted(TroopData unit, string? name) =>
    $"{Whose(unit.Player)} {UnitWords.NameOf(unit.Type)} {(name == null ? "became a veteran!" : $"has earned a name: {name}")}";

  public string Grown(TroopType from, TroopType into) => $"Your {UnitWords.NameOf(from)} grew into a {UnitWords.NameOf(into)}!";

  // Cities -------------------------------------------------------------------------------------------------------------------------------

  /// <param name="player">Who has it now.</param>
  /// <param name="city">What it's called, if anybody can see that.</param>
  /// <param name="wasVillage">Whether it belonged to nobody.</param>
  /// <param name="eliminated">For whom it was the last one, 0 if for nobody.</param>
  public string Captured(uint player, string? city, bool wasVillage, uint eliminated) =>
    $"{Who(player)} {(wasVillage ? "founded" : "captured")} {city ?? "a city"}!{(eliminated == 0 ? "" : $" {Name(eliminated)} eliminated!")}";

  public string Grew(uint player, uint level) => $"{Whose(player)} city reached Level {level}!";

  public static string Traded(string city, bool isConnected) => isConnected ? $"{city} trades with your capital: +1 population in both" : $"{city} has lost its way to your capital";

  public string BankGrew(uint player, int level) => $"{Whose(player)} ice bank reached level {level}: +{Economy.IceBankStars(state)} coins every turn";

  /// <summary>What a city has given to its owner.</summary>
  public string Chose(CityRewardChosenPacket packet) {
    var (gift, detail) = (packet.Level, packet.Choice) switch {
      (2, 0) => ("Workshop", "+1 coin every turn"),
      (2, 1) => ("Explorer", "new land"),
      (3, 0) => ("City Wall", "4× defense"),
      (3, 1) => ("+5✪", "+5 coins"),
      (4, 0) => ("Border Growth", "5×5"),
      (4, 1) => ("+3 Pop", "+3 population"),
      (>= 5, 0) => ("Super Unit!", UnitWords.NameOf(state.Troops[packet.Position].Type)),
      (>= 5, 1) => ("Park", "+1 coin every turn, +250 points"),
      _ => ("Reward", "a gift"),
    };
    return $"{Who(packet.PlayerId)} chose Lv.{packet.Level} {gift} ({detail})";
  }

  // Players ------------------------------------------------------------------------------------------------------------------------------

  public string Researched(uint player, string tech) => $"{Who(player)} researched {TechWords.NameOf(tech)}";

  public string Built(uint player, BuildingType building) => $"{Who(player)} built the {BuildingWords.NameOf(building)}!";

  public static string Earned(Wonder wonder) => $"You earned the {BuildingWords.NameOf(wonder)}: build it for free on empty land of yours";

  /// <param name="finder">Who has seen its light first, you or somebody in your team.</param>
  /// <param name="found">How many you know by now.</param>
  public string FoundLighthouse(uint finder, int found) => $"{Who(finder)} found a lighthouse! People move to your capital ({found} of {Monuments.LIGHTHOUSES})";

  /// <summary>Somebody has opened a ruin or a parcel. Only the ones who have done it know what was in there, and those who can see everybody's cards.</summary>
  public string Opened(uint player, bool isParcel, RuinReward reward, string? tech) {
    var what = isParcel ? "parcel" : "ruin";
    var found = reward == RuinReward.Tech && tech != null ? $"the secrets of {TechWords.NameOf(tech)}" : ActionWords.RewardOf(reward);
    return IsMe(player) ? $"In the {what}: {found}!" : $"{Name(player)} opened a {what}{(state.IsSpectator ? $": {found}" : "")}";
  }

  public string Agreed(DiplomacyAction action, uint player, uint other) {
    var (actor, target) = (Name(player), Name(other));
    return action switch {
      DiplomacyAction.EstablishEmbassy => $"{actor} established an Embassy with {target}",
      DiplomacyAction.OfferPeace => $"{actor} offered Peace to {target}",
      DiplomacyAction.AcceptPeace => $"{actor} and {target} signed a Peace Treaty!",
      DiplomacyAction.DeclinePeace => $"{actor} declined Peace from {target}",
      DiplomacyAction.BreakPeace => $"{actor} broke Peace with {target}!",
      _ => $"{actor} updated diplomacy with {target}",
    };
  }

  public string Eliminated(uint player) => $"{Name(player)} has been eliminated!";
}
