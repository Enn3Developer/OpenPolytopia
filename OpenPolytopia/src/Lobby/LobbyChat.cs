namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>What people say: to everybody in the lobby, or only to who sits at the same table.</summary>
internal sealed partial class LobbyChat : PanelContainer {
  private const int MOST = 30, LONGEST = 200;

  private readonly Session _session = Session.Current;
  private readonly MyTable _mine;
  /// <summary>What is said to everybody, and what is said at the table on show.</summary>
  private readonly VBoxContainer _everybody = Ui.Column(8), _talk = Ui.Column(8);
  private readonly ScrollContainer _scroll;
  private readonly Label _title = Ui.Text("");
  private readonly LineEdit _input = new() { MaxLength = LONGEST };
  /// <summary>The last line about something that changes over and over again.</summary>
  private readonly Dictionary<TableTopic, Label> _last = [];
  private int _unread, _unreadTalk;

  /// <summary>Raised when there is something to read, or not any more.</summary>
  public event Action<int>? UnreadChanged;

  public LobbyChat(MyTable mine) {
    _mine = mine;
    _scroll = Ui.Scroll(Ui.InOnePlace(_everybody, _talk)).Tall();
    _input.TextSubmitted += text => {
      _session.SendChatMessage(0, text, _mine.Now?.Id ?? 0);
      _input.Clear();
    };
    AddChild(Ui.Column(8, Ui.NamePlate(_title, 38f, room: 6f), Ui.Column(12, _scroll, _input).Tall()));
    (CustomMinimumSize, Visible) = (new Vector2(LobbyParts.SIDE_WIDTH, 0f), false);
  }

  public void Open(bool isOpen) {
    Visible = isOpen;
    Refresh();
    if (!isOpen) return;
    _input.GrabFocus();
    ScrollToEnd();
  }

  /// <summary>At another table people talk about something else.</summary>
  public void LeaveTable() {
    _unreadTalk = 0;
    _last.Clear();
    Ui.Clear(_talk);
  }

  /// <summary>At a table the chat is only for those who sit there.</summary>
  public void Refresh() {
    var isTable = _mine.Now != null;
    if (Visible && isTable) _unreadTalk = 0;
    else if (Visible) _unread = 0;
    (_everybody.Visible, _talk.Visible) = (!isTable, isTable);
    (_title.Text, _input.PlaceholderText) = isTable ? ("Table chat", "Write to this table") : ("Lobby chat", "Write to everybody in the lobby");
    UnreadChanged?.Invoke(isTable ? _unreadTalk : _unread);
  }

  public void Hear(ChatMessagePacket message) {
    var isTalk = message.LobbyId != 0;
    if (message.GameId != 0 || (isTalk && message.LobbyId != _mine.Id)) return;
    var list = isTalk ? _talk : _everybody;
    list.AddChild(Message(message));
    list.Forget(MOST);
    if (message.SenderId != _mine.Me && !(Visible && list.Visible)) {
      if (isTalk) _unreadTalk++;
      else _unread++;
      if (isTalk) SoundManager.Instance?.PlaySelect();
    }
    Refresh();
    ScrollToEnd();
  }

  /// <summary>Tells something that has happened at the table. If it's about the same thing as the last line, it takes its place.</summary>
  public void Tell(string news, TableTopic topic = TableTopic.People) {
    if (topic != TableTopic.People && _last.TryGetValue(topic, out var last) && _talk.GetChildCount() > 0 && _talk.GetChild(-1) == last) {
      last.Text = news;
      return;
    }
    var words = Ui.Paragraph(news, "Caption");
    _last[topic] = words;
    _talk.AddChild(words);
    _talk.Forget(MOST);
    ScrollToEnd();
  }

  private VBoxContainer Message(ChatMessagePacket message) {
    var sender = string.IsNullOrWhiteSpace(message.SenderName) ? $"Player {message.SenderId}" : message.SenderName;
    var color = _mine.Now is { } table && table[message.SenderId] is { } seat ? TableWords.ColorOf(table, seat)
      : message.SenderId == _mine.Me ? MySet.Color : TechCatalog.SeatColor((message.SenderId % 15) + 2);
    return Ui.Column(-2, Ui.Text(sender, "Strong", UiTheme.OnPaper(color)), Ui.Paragraph(message.Text));
  }

  private void ScrollToEnd() => Callable.From(() => {
    if (IsInstanceValid(_scroll) && _scroll.GetVScrollBar() is { } bar) _scroll.ScrollVertical = (int)bar.MaxValue;
  }).CallDeferred();
}
