namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Network.Packets;

/// <summary>Leads the player to a table: one that they set themselves, or somebody else's.</summary>
internal sealed class Usher(MyTable mine) {
  private static readonly CreateLobbyPacket _usual = new() { WorldSize = 14, MaxPlayers = 4, TimerMode = TableWords.TIMER_LIVE };
  private const byte USUAL_LEVEL = 2;

  private readonly Session _session = Session.Current;
  /// <summary>Bots, and people at this computer, that sit down as soon as the table is there.</summary>
  private List<LobbyPlayerData> _bots = [], _friends = [];

  /// <summary>Whether the server is still busy finding a table for the player: whoever presses twice doesn't want two of them.</summary>
  public bool IsBusy { get; private set; }

  /// <summary>Sets a table right away: everything about it can be changed while the others sit down.</summary>
  /// <param name="tribe">What the player plays.</param>
  /// <param name="like">Another table to do it like; otherwise, like the last one.</param>
  public void SetTable(TribeType tribe, LobbyData? like = null) {
    if (IsBusy) return;
    IsBusy = true;
    var rules = Settings.Instance?.Table ?? _usual;
    (_bots, _friends) = ([], []);
    if (like != null) {
      _bots = [.. like.Players.Where(player => player.IsBot)];
      if (_session.AtHome) _friends = [.. like.Players.Where(player => !player.IsBot && !mine.IsMe(player))];
      (rules.MapType, rules.WorldSize, rules.MaxPlayers, rules.GameMode, rules.TimerMode) = (like.MapType, like.WorldSize, like.MaxPlayers, like.GameMode, like.TimerMode);
      (rules.TribeDraftMode, rules.Teams, rules.FogEnabled, rules.AllowSpectators, rules.House) = (like.TribeDraftMode, like.Teams, like.FogEnabled, like.AllowSpectators, (uint)like.House);
      // The match of the day has no clock, but among people somebody has to keep the time.
      if (rules.TimerMode == TableWords.TIMER_NONE && !_session.AtHome) rules.TimerMode = TableWords.TIMER_LIVE;
    }
    // At home there is nobody else to wait for.
    else if (_session.AtHome) {
      var level = Settings.Instance?.BotDifficulty ?? USUAL_LEVEL;
      _bots = [.. Enumerable.Range(1, (int)rules.MaxPlayers - 1).Select(_ => new LobbyPlayerData { IsBot = true, BotDifficulty = level, Tribe = uint.MaxValue })];
    }
    rules.Tribe = (uint)tribe;
    _session.CreateLobby(rules);
  }

  public void Join(ulong table, TribeType tribe) {
    if (IsBusy) return;
    IsBusy = true;
    _session.JoinLobby(table, tribe);
  }

  /// <summary>The server has found a table, or it hasn't.</summary>
  public void Arrive() => IsBusy = false;

  /// <summary>Whoever was there the last time sits down again.</summary>
  public void SeatTheOthers(ulong table) {
    foreach (var friend in _friends) mine.Ask(() => _session.SeatFriend(table, friend.Name, friend.Tribe));
    foreach (var bot in _bots) _session.AddBot(table, bot.BotDifficulty, bot.Tribe, bot.TeamId);
    (_bots, _friends) = ([], []);
  }
}
