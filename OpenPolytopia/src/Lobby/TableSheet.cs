namespace OpenPolytopia;

using System;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// A table where a match is being prepared: its name, its chairs, and what it's waiting for. Whoever decides changes everything where it is, while the
/// others are already sitting down.
/// </summary>
internal sealed partial class TableSheet : PanelContainer {
  private const float SIGN_RISE = 38f;

  private readonly Session _session = Session.Current;
  private readonly MyTable _mine;
  private readonly Label _title = Ui.Text(""), _status = Ui.Text("", "Strong").Sized(19).Grow();
  private readonly RollingDie _die;
  private readonly Control _sign;
  private readonly Button _addSeat, _addFriend, _start, _ready;
  private readonly CheckBox _alone;
  private Tween? _jolt;

  public Seats Seats { get; }

  /// <summary>What the server has just refused to do. It goes away as soon as something else happens.</summary>
  public string Complaint { get; private set; } = "";

  public event Action? BackPressed, SeatAdded, FriendPressed;

  public TableSheet(MyTable mine) {
    (_mine, Seats) = (mine, new Seats(mine));
    _die = new RollingDie(() => { if (_mine.Now is { } table) _mine.Ask(() => _session.RollName(table.Id)); }, "Roll another name");
    _die.Landed += KnockTheSign;
    _sign = Ui.NamePlate(_title, SIGN_RISE, room: 2f, before: _die);
    _status.ClipText = true;
    _addSeat = Ui.Button("+ Add Seat", "SmallButton", () => SeatAdded?.Invoke());
    _addFriend = Ui.Button("+ Add Friend", "SmallButton", () => FriendPressed?.Invoke());

    var back = Ui.Button("Back to the lobby", "QuietButton", () => BackPressed?.Invoke(), "back", "Your seat stays yours");
    var leave = Ui.Button("Leave the table", "QuietButton", () => { if (_mine.Now is { } table) _session.LeaveLobby(table.Id); }, "close");
    _alone = Ui.Check("Start without me", SayReady, "Once everybody is ready");
    _ready = Ui.Toggle("I'm ready", "PrimaryButton", SayReady, "check");
    _start = Ui.TokenButton("Start match", "PrimaryButton", "map", 30, () => {
      _start!.Disabled = true;
      _mine.Start();
    });
    foreach (var button in (Button[])[_ready, _start]) button.CustomMinimumSize = new Vector2(196f, 52f);
    AddChild(Ui.Column(12, _sign, Ui.Row(8, _status, _addFriend, _addSeat), Ui.Scroll(Seats).Tall(), Ui.Row(10, back, leave, new Control().Grow(), _alone, _ready, _start)));
    this.Tall().Visible = false;
  }

  public void Show(LobbyData table) {
    ShowName();
    _die.Visible = _mine.Decides(table) && !table.Starting;
    Seats.Show(table);
    ShowWaiting(table);
  }

  /// <summary>The die knocks the new name out of the sign.</summary>
  private void KnockTheSign() {
    ShowName();
    var plate = _sign.GetChild<Control>(0);
    _jolt?.Kill();
    _jolt = plate.CreateTween();
    _jolt.TweenProperty(plate, "position:y", -SIGN_RISE, 0.28).From(-SIGN_RISE + 4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  /// <summary>A name that comes while the die is in the air waits for it.</summary>
  private void ShowName() {
    if (!_die.IsInTheAir && _mine.Now is { } table) _title.Text = table.Name;
  }

  /// <summary>Says what is wrong instead of what the table is waiting for, or stops doing it.</summary>
  public void Complain(string words) {
    if (Complaint == words) return;
    Complaint = words;
    if (_mine.Now is { } table) ShowWaiting(table);
  }

  /// <summary>Says what the table is waiting for, and gives everybody the button that they need.</summary>
  private void ShowWaiting(LobbyData table) {
    var (me, decides, isOpen) = (table[_mine.Me]!, _mine.Decides(table), !table.Starting);
    var (words, isReady) = TableWords.Waiting(table, me, decides);
    var isWrong = Complaint.Length > 0;
    _status.Text = isWrong ? Complaint : words;
    _status.Paint(isWrong ? UiTheme.Danger : isReady ? UiTheme.Success : UiTheme.Ink);
    (_start.Visible, _ready.Visible) = (decides, !decides);
    _start.Disabled = !decides || !isReady || _mine.IsStarting;
    _ready.Disabled = table.Starting;
    // Whoever changes their mind is faster than the server, and what it says then is about a moment ago.
    if (_mine.KnowsWhoIsReady) ShowReady(me.Ready);
    // Only who plays a turn a day has a reason to go away before the match starts.
    _alone.Visible = decides && isOpen && table.TimerMode != TableWords.TIMER_LIVE && !_session.AtHome;
    _addSeat.Visible = decides && isOpen && table.MaxPlayers < LobbyRules.MaxPlayersFor(table.WorldSize);
    // A free chair asks for itself who wants it.
    _addFriend.Visible = decides && isOpen && _session.AtHome && table.PlayersCount >= table.MaxPlayers && table.Players.Any(player => player.IsBot);
  }

  private void SayReady(bool isReady) {
    ShowReady(isReady);
    _mine.SayReady(isReady);
  }

  private void ShowReady(bool isReady) {
    _ready.SetPressedNoSignal(isReady);
    _alone.SetPressedNoSignal(isReady);
    (_ready.Text, _ready.ThemeTypeVariation) = isReady ? ("Ready!", "SuccessButton") : ("I'm ready", "PrimaryButton");
  }
}
