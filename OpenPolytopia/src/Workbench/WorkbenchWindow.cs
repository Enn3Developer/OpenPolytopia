namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>
/// Where players paint their set: some pieces on a turntable, and next to it the drawers with the paints, the crests, the woods and the dances. In
/// another one there is everything for their table, and in the last one the boxes that they have to earn. There is nothing to confirm: whatever is
/// taken out of a drawer is where it belongs right away, and everybody else sees the pieces, too.
/// </summary>
internal sealed partial class WorkbenchWindow : Dialog {
  public const string INVITATION = "Paint your set";
  private const float TABLE_WIDTH = 430f, TABLE_HEIGHT = 424f, DRAWER_WIDTH = 520f, DRAWER_HEIGHT = 392f, NAME_HEIGHT = 22f;
  private const int TAB_FONT = 18;

  private readonly Ears _ears = new(Session.Current.News);
  private readonly Label _title = Ui.Text("");
  private readonly Label _name = Ui.Text("", "Caption", align: HorizontalAlignment.Center);
  private readonly Control _news = Ui.NewsDot();
  private readonly MarginContainer _table = Place(TABLE_WIDTH, TABLE_HEIGHT), _inside = Place(DRAWER_WIDTH, DRAWER_HEIGHT);
  private readonly Drawer[] _drawers;
  private readonly Button[] _tabs;
  private Drawer _open;
  private TribeType _tribe;

  /// <summary>What is on the door: a pot of the paint that they have at the moment.</summary>
  public static Texture2D Sign => PortraitStudio.Model("table/paint_pot", MySet.Color, 45f, -34f);
  /// <summary>Whether somebody has a key that they haven't tried yet.</summary>
  public static bool HasNews(MedalsPacket? shelf) => BoxDrawer.HasNews(shelf);

  /// <summary>Whether there is a match going on: its pieces have been painted already.</summary>
  public bool IsLate { get; init; }
  /// <summary>What the player has earned, keys and all. The server knows.</summary>
  internal Func<MedalsPacket?> Keys { get; init; } = () => Session.Current.Chronicle.Medals;
  internal BoxDrawer Boxes { get; }
  /// <summary>What is on the table, and in the open drawer.</summary>
  internal Control? OnTheTable => _table.GetChildren().OfType<Control>().LastOrDefault(thing => !thing.IsQueuedForDeletion());
  internal Control Inside => _inside;

  private static MarginContainer Place(float width, float height) => new() { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(width, height) };

  public WorkbenchWindow() {
    TribeType Tribe() => _tribe;
    Boxes = new BoxDrawer(() => Keys());
    _drawers = [new PaintDrawer(Tribe, () => IsLate), new CrestDrawer(Tribe), new SymbolDrawer(Tribe), new StandDrawer(Tribe), new PartyDrawer(Tribe), new TableDrawer(), Boxes];
    _open = _drawers[0];
    foreach (var drawer in _drawers) drawer.Said += words => _name.Text = words;
    _tabs = [.. _drawers.Select(drawer => Ui.Toggle(drawer.Name, "TabButton", _ => Open(drawer)).Sized(TAB_FONT).Grow())];
    _tabs[^1].AddChild(_news);
    _name.CustomMinimumSize = new Vector2(0f, NAME_HEIGHT);
    var die = new RollingDie(() => { }, "Roll for me");
    die.Landed += Roll;
    Furnish(_title, 16,
      Ui.Row(22,
        Ui.Column(6, _table, Ui.Row(10, die, Ui.Text("Or let the die decide", "Caption")).Centered()),
        Ui.Column(10, Ui.Row(2, _tabs), Ui.Panel("Inset", Ui.Column(6, _inside, _name)))),
      Done(46f).Centered());

    Boxes.Opened += tribe => {
      Session.Current.Chronicle.OpenBox(tribe);
      OpenedHere?.Invoke(tribe);
    };
    Boxes.Marked += () => _news.Visible = HasNews(Keys());
    _ears.On<MedalsPacket>(OnKeys);
    Closed += () => {
      Ui.Clear(_table);
      Boxes.Leave();
    };
  }

  public override void _ExitTree() {
    base._ExitTree();
    _ears.Dispose();
  }

  /// <param name="tribe">Whose pieces are on the table.</param>
  public void Open(TribeType tribe) {
    _tribe = tribe;
    Appear();
    _news.Visible = HasNews(Keys());
    Boxes.PickFirst(tribe);
    // Something is knocking, or there may be something that this computer hasn't heard about yet.
    Session.Current.Chronicle.RequestMedals();
    Open(_news.Visible ? Boxes : _open);
  }

  private void Open(Drawer drawer) {
    // Nobody walks away from a box in the middle of it.
    if (!_open.IsBusy) {
      _open = drawer;
      _title.Text = drawer.Title;
      var before = OnTheTable;
      var now = drawer.Lay(before);
      if (now != before) {
        Ui.Clear(_table);
        _table.AddChild(now);
      }
      Ui.Clear(_inside);
      _inside.AddChild(drawer.Open());
    }
    for (var i = 0; i < _tabs.Length; i++) _tabs[i].SetPressedNoSignal(_drawers[i] == _open);
  }

  /// <summary>The die has come to rest. Whoever has closed the window while it was still rolling has thought better of it.</summary>
  internal void Roll() {
    if (Shown) _open.Roll();
  }

  private void OnKeys(MedalsPacket shelf) {
    _news.Visible = HasNews(shelf);
    if (Shown && _open == Boxes) Boxes.Refresh();
  }

  /// <summary>Raised when a box has been opened, for whoever keeps the keys if it isn't the server.</summary>
  internal event Action<TribeType>? OpenedHere;
}
