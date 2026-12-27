namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>One step of a bot, and everything that has changed because of it.</summary>
internal readonly record struct BotMove(int Player, GameUpdate Update, BotStepResult Step) {
  /// <summary>What somebody reads who sees all of the board; null if the bot has only been thinking.</summary>
  public IPacket? Story => Step.BuildBroadcastPacket?.Invoke(0, Update);
}

/// <summary>A match between bots. With the same table and the same seed it goes the same way every time, on every computer.</summary>
internal sealed class BotMatch {
  private readonly int _seed;

  public GameSession Session { get; }
  public Game Game => Session.Game;

  /// <param name="session">A match that has been laid out already.</param>
  /// <param name="seed">For the dice of everybody.</param>
  public BotMatch(GameSession session, int seed) {
    (Session, _seed) = (session, seed);
    Game.Random = new Random(seed);
  }

  /// <summary>Lays out the match of a table.</summary>
  /// <param name="table">Who plays, and by which rules.</param>
  /// <param name="seed">For the map and for the dice of everybody.</param>
  /// <param name="turns">How many turns it lasts at most, for matches that have to come to an end.</param>
  public static async Task<BotMatch> OfAsync(LobbyData table, int seed, uint? turns = null) =>
    new(await new GameManager().CreateGameAsync(table, Field.Data, seed, turns: turns), seed);

  /// <summary>A table where only bots sit, one for each of the tribes.</summary>
  public static LobbyData Table(MapType map, uint size, params ReadOnlySpan<TribeType> tribes) {
    var table = new LobbyData { Id = 1, Name = "Bots", MaxPlayers = (uint)tribes.Length, WorldSize = size, MapType = (uint)map };
    foreach (var tribe in tribes) {
      table.Players.Add(new LobbyPlayerData {
        PlayerId = (uint)table.Players.Count + 1, Name = BotCast.Names.ElementAt(table.Players.Count), Tribe = (uint)tribe, Ready = true,
        IsBot = true, BotDifficulty = 3
      });
    }
    return table;
  }

  /// <summary>
  /// Any table that somebody could think of: how large it is, who sits there and by which rules they play only depends on the seed.
  /// </summary>
  public static LobbyData AnyTable(int seed) {
    var dice = new Random(seed);
    var size = (uint)dice.Next(11, 21);
    var players = dice.Next(2, Math.Min(7, (int)LobbyRules.MaxPlayersFor(size)) + 1);
    var teams = dice.Next(4) == 0 && players >= 4 ? 2 : 0;
    var table = new LobbyData {
      Id = (ulong)seed, Name = $"Seed {seed}", MaxPlayers = (uint)players, WorldSize = size, MapType = (uint)dice.Next(6),
      GameMode = (uint)dice.Next(3), House = (HouseRules)(dice.Next(2) == 0 ? 0 : dice.Next(64)), Teams = (byte)teams,
      FogEnabled = dice.Next(5) != 0
    };
    for (var i = 0; i < players; i++) {
      table.Players.Add(new LobbyPlayerData {
        PlayerId = (uint)i + 1, Name = BotCast.Names.ElementAt((seed + i) % BotCast.Names.Count), Tribe = (uint)dice.Next(16),
        Ready = true, IsBot = true, BotDifficulty = (byte)dice.Next(1, 5), TeamId = (byte)(teams > 0 ? (i % teams) + 1 : 0)
      });
    }
    return table;
  }

  /// <summary>Plays until this turn begins, or until somebody has won.</summary>
  public IEnumerable<BotMove> Until(uint turn) {
    while (!Game.Over && Game.Turn < turn)
      foreach (var move in OneTurn()) yield return move;
  }

  /// <summary>The same, and writes all of it down like a server does. Somebody has to win some day.</summary>
  public IEnumerable<BotMove> Record(uint until = uint.MaxValue) {
    foreach (var move in Until(until)) {
      Session.Record(move.Story, move.Update);
      yield return move;
    }
    if (Game.Over) Session.RecordEnd(Session.TakeUpdate());
  }

  /// <summary>What has been written down so far, for somebody who watches the match again.</summary>
  public static Replay ReplayOf(GameSession session) => Replay.Read(new MatchReplayPacket {
    GridSize = session.Game.Grid.Size, CompressedFrames = session.Recording,
    Players = [.. session.Game.Players.Select(player => new ReplayPlayerMeta { PlayerId = (uint)player.Id, Tribe = (uint)player.Tribe })]
  }).ShouldNotBeNull();

  /// <summary>Everything that whoever is next does with their turn.</summary>
  /// <param name="dice">What decides when they don't know better, if it isn't the seed of the match.</param>
  public IEnumerable<BotMove> OneTurn(int? dice = null) {
    var (player, context) = (Game.CurrentPlayer, new BotTurnContext(dice ?? (_seed * 1000) + (int)Game.Turn));
    while (!Game.Over && Game.CurrentPlayer == player) {
      var step = BotBrain.ExecuteNextStep(Session, player, context);
      yield return new BotMove(player, Session.TakeUpdate(), step);
    }
  }

  /// <summary>What a player gets to hear about a step: only once for each of them, because the match remembers what they know.</summary>
  public IPacket? NewsFor(int viewer, BotMove move) {
    var seen = Session.FilterUpdateFor(viewer, move.Update);
    return move.Step.BuildBroadcastPacket?.Invoke(viewer, seen) ?? Session.TracesFor(viewer, seen);
  }
}
