namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>
/// What lies in front of the player when they have picked a tile: the card of the tile, and next to it a card for everything that can be done
/// there. What needs another technology isn't shown, what needs more coins comes last, and what only needs a turn of patience says so.
/// </summary>
internal sealed partial class TileDesk : HBoxContainer {
  private const int GAP = 22;
  /// <summary>How wide the card of a tile is at least, and the window when nobody knows yet.</summary>
  private const float NARROWEST_CARD = 330f, USUAL_WINDOW = 1280f;

  private ClientGameState? _state;
  private Hand? _lastHand;
  /// <summary>Whether the last thing that somebody did was to press a key. Whoever goes from unit to unit like that knows which cards come.</summary>
  private bool _hasPressedKey;

  public event Action<Vector2I>? CapturePressed;
  public event Action<Vector2I, BuildingType>? BuildPressed;
  public event Action<Vector2I, TroopType>? TrainPressed;
  /// <summary>A unit, or whoever looks after the land, could do something: with the name of the unit, if there is one.</summary>
  public event Action<Vector2I, TileActionOption, string>? ActionPressed;
  /// <summary>A city has grown, and somebody wants to see what it can choose from.</summary>
  public event Action<Vector2I, string, int>? GiftsPressed;

  internal TileCard Card { get; } = new();
  internal CardHand Cards { get; } = new() { Visible = false };

  /// <summary>
  /// Whether all of it lets clicks through to the board. It can open right below the pointer, and a second click is for the tile: not for the card
  /// that sends the unit home.
  /// </summary>
  public bool Dozes {
    get => MouseBehaviorRecursive == MouseBehaviorRecursiveEnum.Disabled;
    set => MouseBehaviorRecursive = value ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
  }

  public TileDesk() {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", GAP);
    AddChild(Card);
    AddChild(Cards);
  }

  public override void _EnterTree() => GetViewport().SizeChanged += DealAgain;
  public override void _ExitTree() => GetViewport().SizeChanged -= DealAgain;

  public override void _Input(InputEvent @event) {
    if (@event is InputEventKey { Pressed: true }) _hasPressedKey = true;
    else if (@event is InputEventMouseButton { Pressed: true }) _hasPressedKey = false;
  }

  public void Refresh(ClientGameState state, Vector2I? selected, bool ground) {
    _state = state;
    if (selected is not { } pos || !state.IsInside(pos)) {
      Card.Visible = false;
      ClearCards();
      return;
    }
    var showsGround = ground || !state.Troops[pos].IsValid();
    var hand = state.IsTileExplored(pos) && !state.IsSpectator ? Hand.At(state, pos, showsGround) : null;
    Card.Show(state, pos, ground, hand?.Remark);
    if (hand == null) ClearCards();
    else Deal(state, hand);
  }

  private void ClearCards() {
    if (_lastHand == null && Cards.Count == 0) return;
    _lastHand = null;
    Cards.Deal([], 0f, stays: false);
    Cards.Visible = false;
  }

  /// <summary>The same cards again, for a window that isn't as wide as before.</summary>
  private void DealAgain() {
    if (_lastHand is not { } hand || _state is not { } state) return;
    _lastHand = null;
    Deal(state, hand);
  }

  private void Deal(ClientGameState state, Hand hand) {
    if (hand.Equals(_lastHand)) return;
    var stays = _lastHand is { } last && (last.Position, last.Ground) == (hand.Position, hand.Ground);
    _lastHand = hand;
    // Cards get narrower when there are many, down to where their names can still be read. From the last one that fits on, they slide.
    var window = IsInsideTree() ? GetViewport().GetVisibleRect().Size.X : USUAL_WINDOW;
    var others = Mathf.Max(NARROWEST_CARD, Card.GetCombinedMinimumSize().X) + HudLayout.TURN_TOKEN + (HudLayout.MARGIN * 4f) + GAP;
    var room = Mathf.Max(ActionCard.MAX_WIDTH * 1.5f, window - others);
    var width = Mathf.Clamp((room / Math.Max(1, hand.Count)) - 9f, ActionCard.MIN_WIDTH, ActionCard.MAX_WIDTH);
    var cards = new Dealer(this, state, hand, width).Deal();
    foreach (var card in cards) card.WakesIn = _hasPressedKey ? Ui.EXPECTED : Ui.UNSEEN;
    Cards.Deal(cards, room, stays);
    Cards.Visible = cards.Count > 0;
  }

  /// <summary>Everything that decides which cards are on the table: they are dealt again only when it changes.</summary>
  private sealed record Hand(Vector2I Position, bool Ground, bool Playing, Edition People, int Stars, bool Captures, bool CapturesLater,
    int Reward, IReadOnlyList<BuildOption> Builds, IReadOnlyList<TrainOption> Trains, IReadOnlyList<TileActionOption> Actions) {
    /// <summary>Why nobody can be trained in a city that could do it otherwise.</summary>
    public string? Remark { get; private init; }

    public int Count => Builds.Count + Trains.Count + Actions.Count + (Reward >= 2 ? 1 : 0) + (Captures || CapturesLater ? 1 : 0);

    public static Hand At(ClientGameState state, Vector2I pos, bool ground) {
      var city = state.GetCityAt(pos);
      var trains = ground ? state.GetTrainOptions(pos) : [];
      List<TrainOption> possible = [.. trains.Where(option => option.Available || option.TooExpensive).OrderByDescending(option => option.Available)];
      return new Hand(pos, ground, state.IsMyTurn, state.EditionOf(state.MyPlayerId), state.MyPlayer?.Stars ?? 0,
        !ground && state.CanCaptureAt(pos), !ground && state.CanCaptureLater(pos),
        ground && state.IsMyTurn && city is { } mine && mine.Owner == (int)state.MyPlayerId ? mine.PendingRewardLevel : 0,
        ground ? [.. state.GetBuildOptions(pos).Where(option => option.Available || option.TooExpensive).OrderByDescending(option => option.Available)] : [],
        possible,
        [.. state.GetTileActionOptions(pos).Where(option => TileActions.IsForTroop(option.Action) != ground && (option.Available || option.Later || option.TooExpensive))]) {
        Remark = state.IsMyTurn && trains.Count > 0 && possible.Count == 0 && city is { } crowded ? WhyNobody(state, pos, crowded) : null,
      };
    }

    /// <summary>When a city is full it doesn't help to move whoever is in the way.</summary>
    private static string? WhyNobody(ClientGameState state, Vector2I pos, CityData city) {
      if (city.Troops >= Training.CapacityOf(city)) return "No room for more units";
      var guest = state.Troops[pos];
      if (!guest.IsValid()) return null;
      return guest.Player == state.MyPlayerId ? "Move your unit off the city first"
        : state.AreAllies(guest.Player, state.MyPlayerId) ? "An ally's unit is here; wait for them to move" : "Drive the enemy off this city first";
    }

    public bool Equals(Hand? other) => other != null &&
      (Position, Ground, Playing, People, Stars, Captures, CapturesLater, Reward) ==
      (other.Position, other.Ground, other.Playing, other.People, other.Stars, other.Captures, other.CapturesLater, other.Reward) &&
      Builds.SequenceEqual(other.Builds) && Trains.SequenceEqual(other.Trains) && Actions.SequenceEqual(other.Actions);

    public override int GetHashCode() => HashCode.Combine(Position, Ground, Stars, Builds.Count, Trains.Count, Actions.Count);
  }

  /// <summary>Turns the options of a tile into cards.</summary>
  private readonly struct Dealer(TileDesk desk, ClientGameState state, Hand hand, float width) {
    private static readonly Color _prizeGround = Color.FromHtml("#FFF6DC");

    private readonly TribeType _biome = state.Grid[hand.Position].Biome;
    private readonly Color _color = state.ColorOf(state.MyPlayerId);

    public List<ActionCard> Deal() {
      var (table, pos) = (desk, hand.Position);
      var cards = new List<ActionCard>(hand.Count);
      if (hand.Reward >= 2) {
        var (city, level) = (TileWords.PlaceAt(state, pos), hand.Reward);
        cards.Add(new ActionCard("Choose reward", PortraitStudio.Token("trophy"), width, _prizeGround, () => table.GiftsPressed?.Invoke(pos, city, level), special: true));
      }
      if (hand.Captures || hand.CapturesLater) {
        var name = state.GetCityAt(pos) is { Owner: 0 } ? "Capture Village" : "Capture City";
        cards.Add(hand.Captures
          ? new ActionCard(name, Portraits.Tile(state, pos), width, _prizeGround, () => table.CapturePressed?.Invoke(pos), special: true)
          : new ActionCard(name, Portraits.Tile(state, pos), width, _prizeGround, null, "Just arrived: it has to wait a turn").Says(ActionWords.NEXT_TURN));
      }
      foreach (var option in hand.Actions) cards.Add(Action(option));
      foreach (var option in hand.Builds) cards.Add(Build(option));
      foreach (var option in hand.Trains) cards.Add(Train(option));
      return cards;
    }

    private ActionCard Build(BuildOption option) {
      var (table, pos, type) = (desk, hand.Position, option.Type);
      var land = Palette.GroundOf(_biome).Lerp(UiTheme.Paper, 0.45f);
      var isMonument = state.Buildings[type]?.Wonder != Wonder.None;
      return new ActionCard(option.Name, Portraits.Building(type, _biome, _color, Math.Max(1, Construction.LevelIf(state, pos, type))), width, isMonument ? _prizeGround : land,
          option.Available ? () => table.BuildPressed?.Invoke(pos, type) : null, $"{BuildingWords.HintOf(type)}\n{option.DisabledReason}".Trim(), special: isMonument && option.Available)
        .Costs(option.Cost).Gives(option.PopulationGain, _color).Earns(option.StarsPerTurn).ReadsAbout(Almanac.IdOf(type));
    }

    private ActionCard Train(TrainOption option) {
      var (table, pos, type) = (desk, hand.Position, option.Type);
      var skills = string.Join(", ", UnitWords.SkillsOf(option.Stats).Select(skill => skill.Name));
      return new ActionCard(option.Name, PortraitStudio.Unit(type, hand.People, _color), width, _color.Lerp(UiTheme.Paper, 0.62f),
        option.Available ? () => table.TrainPressed?.Invoke(pos, type) : null, skills).Counts(NumbersOf(option.Stats)).Costs(option.Stats.Cost).ReadsAbout(Almanac.IdOf(type));
    }

    private static (string Token, string Value)[] NumbersOf(Troop unit) {
      List<(string, string)> numbers = [("heart", $"{unit.MaxHp}"), ("sword", Phrases.Number(unit.Attack)), ("shield", Phrases.Number(unit.Defense)), ("boot", $"{unit.Movement}")];
      if (unit.Range > 1) numbers.Add(("bow", $"{unit.Range}"));
      return [.. numbers];
    }

    private ActionCard Action(TileActionOption option) {
      var (table, pos, kind) = (desk, hand.Position, option.Action);
      var isPrize = kind is TileActionKind.ExamineRuin or TileActionKind.Promote or TileActionKind.HarvestStarfish;
      var tooltip = option.DisabledReason is { } reason && !option.Later ? $"{option.Description}\n{reason}" : option.Description;
      var unit = state.Troops[pos].IsValid() ? state.UnitNameAt(pos) : "";
      var card = new ActionCard(option.Name, Picture(kind), width, isPrize ? _prizeGround : UiTheme.PaperShade,
        option.Available ? () => table.ActionPressed?.Invoke(pos, option, unit) : null, tooltip, special: isPrize && option.Available);
      if (option.Later) card.Says(ActionWords.NEXT_TURN);
      return card.Costs(option.Cost).Earns(option.StarsGained);
    }

    private Texture2D Picture(TileActionKind kind) => kind switch {
      TileActionKind.EnchantAnimal => PortraitStudio.Unit(TroopType.Polytaur, hand.People, _color),
      TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber => PortraitStudio.Unit(TileActions.UpgradeOf(kind), hand.People, _color),
      // Whoever has been below deck all this time.
      TileActionKind.Disembark => PortraitStudio.Unit(state.GetTroopNote(hand.Position).Carried ?? TroopType.Warrior, hand.People, _color),
      _ => PortraitStudio.Token(kind switch {
        TileActionKind.Disband => "flag",
        TileActionKind.GrowForest => "sapling",
        TileActionKind.BurnForest => "torch",
        TileActionKind.ClearForest => "axe",
        TileActionKind.DestroyBuilding => "hammer",
        TileActionKind.BreakIce => "ice",
        TileActionKind.Explode => "bomb",
        TileActionKind.Recover => "campfire",
        TileActionKind.Promote => "medal",
        TileActionKind.HealOthers => "potion",
        TileActionKind.Swarm => "horn",
        TileActionKind.ExamineRuin => "magnifier",
        TileActionKind.HarvestStarfish => "starfish",
        TileActionKind.FreezeArea => "snowflake",
        TileActionKind.Flood => "bucket",
        TileActionKind.Drain => "sponge",
        TileActionKind.Fertilize => "watering_can",
        TileActionKind.Decompose => "leftovers",
        _ => "book",
      }),
    };
  }
}
