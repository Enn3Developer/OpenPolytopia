namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Everything that can be decided about a match: whoever is the host changes it right here, everybody else reads it.</summary>
internal sealed partial class RulesSheet : PanelContainer {
  private const float MAP_WIDTH = 250f;

  private readonly Session _session = Session.Current;
  private readonly MyTable _mine;
  private readonly HouseWindow _house;
  private readonly MapPreview _map = new MapPreview(MAP_WIDTH).Centered();
  private readonly Control _choices, _more;
  private readonly VBoxContainer _facts = Ui.Column(9);
  private readonly OptionButton _mapType, _size, _mode, _teams, _draft;
  private readonly Label _aim = Ui.Text("", "Caption");
  private readonly LineEdit _seed = new() { PlaceholderText = "Random", MaxLength = 11, TooltipText = "Same number, same map" };
  private readonly CheckBox _fog, _spectators;
  private readonly Button _houseButton;
  private (MapType Type, uint Size, uint Players, int Seed) _mapOnShow;
  /// <summary>Whether it's showing what the table is like: nobody has decided anything then.</summary>
  private bool _isReading;

  /// <summary>How much time everybody has.</summary>
  internal OptionButton Clock { get; }

  public RulesSheet(MyTable mine, HouseWindow house) {
    (_mine, _house) = (mine, house);
    OptionButton Choice<T>((string Label, T Value)[] options, Func<T, int> number) {
      var choice = Ui.Choice(options.Select(option => (option.Label, number(option.Value))), _ => Send());
      choice.FitToLongestItem = false;
      return choice;
    }
    _mapType = Choice(TableWords.MAPS, map => (int)map);
    _size = Choice(TableWords.SIZES, size => (int)size);
    _mode = Choice([.. TableWords.MODES.Select(mode => (mode.Label, mode.Mode))], mode => (int)mode);
    Clock = Choice(TableWords.TIMERS, timer => (int)timer);
    _teams = Choice(TableWords.TEAMS, teams => teams);
    _draft = Choice(TableWords.DRAFTS, draft => (int)draft);
    _seed.TextSubmitted += _ => _seed.ReleaseFocus();
    _seed.FocusExited += () => Send();
    _fog = Ui.Check("Fog", _ => Send(), "Keeps the map hidden until you explore it");
    _spectators = Ui.Check("Spectators", _ => Send(), "Lets others pull up a chair and watch");
    _houseButton = Ui.Button("", "SmallButton", house.Open);
    house.Changed += () => {
      _houseButton.Text = house.Summary;
      Send();
    };

    _more = Ui.Column(8, LobbyParts.Field("Tribes", _draft), LobbyParts.Field("Seed", _seed), Ui.Row(18, Ui.Spacer(LobbyParts.FIELD_LABEL - 6f), _fog, _spectators));
    _more.Visible = false;
    var more = Ui.Toggle("More options", "QuietButton", isOpen => _more.Visible = isOpen, "chevron");
    more.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    _choices = Ui.Column(8, LobbyParts.Field("Map", _mapType), LobbyParts.Field("Size", _size), LobbyParts.Field("Mode", _mode), Ui.Row(12, Ui.Spacer(LobbyParts.FIELD_LABEL), _aim),
      LobbyParts.Field("Turns", Clock), LobbyParts.Field("Teams", _teams), LobbyParts.Field("Rules", _houseButton), more, _more);
    this.Lay("The match", Ui.Scroll(Ui.Column(10, _map, _choices, _facts)).Tall()).Tall();
    (Visible, CustomMinimumSize) = (false, new Vector2(LobbyParts.SIDE_WIDTH, 0f));
  }

  public void Show(LobbyData table) {
    var map = ((MapType)table.MapType, table.WorldSize, table.MaxPlayers, table.MapSeed);
    if (map != _mapOnShow) {
      _mapOnShow = map;
      _map.Sketch(_mapOnShow.Type, _mapOnShow.Size, (int)_mapOnShow.Players, _mapOnShow.Seed);
    }
    var decides = _mine.Decides(table) && !table.Starting;
    (_choices.Visible, _facts.Visible) = (decides, !decides);
    if (!decides) ListFacts(table);
    // What is on the screen is ahead of the table then: whatever comes in between would turn it back.
    else if (_mine.IsSettled) Read(table);
  }

  private void Read(LobbyData table) {
    _isReading = true;
    _mapType.Choose((int)table.MapType);
    _size.Choose((int)table.WorldSize);
    _mode.Choose((int)table.GameMode);
    // Only at home nobody minds if somebody never comes back.
    var none = Clock.GetItemIndex((int)TurnTimerMode.None);
    if (none >= 0 && !_session.AtHome) Clock.RemoveItem(none);
    Clock.Choose((int)table.TimerMode);
    _teams.Choose(table.Teams);
    _draft.Choose(table.TribeDraftMode);
    if (!_seed.HasFocus()) _seed.Text = table.MapSeed == 0 ? "" : $"{table.MapSeed}";
    (_fog.ButtonPressed, _spectators.ButtonPressed) = (table.FogEnabled, table.AllowSpectators);
    _house.Rules = table.House;
    _houseButton.Text = _house.Summary;
    _aim.Text = TableWords.AimOf(table.Rules.Mode);
    // Sizes that would leave somebody standing.
    for (var i = 0; i < TableWords.SIZES.Length; i++) _size.SetItemDisabled(i, LobbyRules.MaxPlayersFor(TableWords.SIZES[i].Size) < table.PlayersCount);
    _isReading = false;
  }

  /// <summary>Tells the server what the table should be like.</summary>
  /// <param name="seats">How many seats to add, or to take away.</param>
  public void Send(int seats = 0) {
    if (_isReading || _mine.Now is not { Starting: false } table || !_mine.Decides(table)) return;
    var size = (uint)_size.GetSelectedId();
    var rules = new TableRules {
      MaxPlayers = _mine.Seats(table, seats, size),
      WorldSize = size,
      Map = (MapType)_mapType.GetSelectedId(),
      Mode = (GameMode)_mode.GetSelectedId(),
      Timer = (TurnTimerMode)Clock.GetSelectedId(),
      Teams = (byte)_teams.GetSelectedId(),
      Draft = (TribeDraft)_draft.GetSelectedId(),
      MapSeed = int.TryParse(_seed.Text.Trim(), out var seed) ? seed : 0,
      HasFog = _fog.ButtonPressed,
      AllowsSpectators = _spectators.ButtonPressed,
      House = _house.Rules,
    };
    Settings.Instance?.KeepTable(rules);
    _mine.Ask(() => _session.ChangeLobby(new ChangeLobbyPacket { LobbyId = table.Id, Rules = rules }));
  }

  /// <summary>The rules, for those who can only read them: what is as usual is left out.</summary>
  private void ListFacts(LobbyData table) {
    Ui.Clear(_facts);
    void Fact(string name, string value) {
      var label = Ui.Text(name, "Caption");
      (label.CustomMinimumSize, label.SizeFlagsVertical) = (new Vector2(LobbyParts.FIELD_LABEL, 0f), SizeFlags.ShrinkBegin);
      _facts.AddChild(Ui.Row(12, label, Ui.Paragraph(value, "Strong")));
    }
    var rules = table.Rules;
    Fact("Map", TableWords.MapOf(rules.Map, rules.WorldSize));
    Fact("Mode", $"{TableWords.ModeName(rules.Mode)}. {TableWords.AimOf(rules.Mode)}");
    Fact("Turns", TableWords.TimerName(rules.Timer));
    if (rules.House != HouseRules.None) Fact("House rules", string.Join(", ", HouseCards.NamesOf(rules.House)));
    if (rules.Teams > 0) Fact("Teams", TableWords.TeamsName(rules.Teams));
    if (rules.Draft != TribeDraft.Free) Fact("Tribes", TableWords.DraftName(rules.Draft));
    if (rules.MapSeed != 0) Fact("Seed", $"{rules.MapSeed}");
    if (!rules.HasFog) Fact("Fog", "None, you see the whole map");
    if (!rules.AllowsSpectators) Fact("Watching", "Players only");
  }
}
