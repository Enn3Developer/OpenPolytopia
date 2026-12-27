namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>The board of a match as it was in the end, for the people who have played it.</summary>
public sealed record ArchivedGame(ulong Id, string State, IReadOnlyCollection<uint> Accounts);

/// <summary>The matches that are over: how the board was in the end, and the recordings to watch them again.</summary>
internal sealed class Archive(Database db) {
  public void Keep(ArchivedGame match) {
    var id = Database.TextOf(match.Id);
    db.Execute("INSERT INTO finished_games (id, state) VALUES ($g, $s) ON CONFLICT(id) DO UPDATE SET state = excluded.state;",
      ("$g", id), ("$s", StateRows.Fold(match.State)));
    foreach (var account in match.Accounts)
      db.Execute("INSERT OR IGNORE INTO finished_game_members (game_id, account_id) VALUES ($g, $a);", ("$g", id), ("$a", account));
  }

  /// <summary>A match that is over, for somebody who was there.</summary>
  public string? Load(ulong match, uint account) => db.Scalar(
    "SELECT state FROM finished_games JOIN finished_game_members ON id = game_id WHERE id = $g AND account_id = $a;",
    ("$g", Database.TextOf(match)), ("$a", account)) is byte[] folded ? StateRows.Unfold(folded) : null;

  public List<ulong> IdsOf(uint account) => db.Query("SELECT game_id FROM finished_game_members WHERE account_id = $a;",
    row => Database.MatchOf(row.GetString(0)), ("$a", account));

  public void KeepRecording(CompletedMatchRecord match) {
    if (!match.HasReplay) return;
    var players = match.Players.Select(player => new ReplayPlayerMeta {
      PlayerId = (uint)player.PlayerId, Name = player.Name, Tribe = player.Tribe, TeamId = player.TeamId, Paint = player.Paint,
      Kit = player.Kit
    });
    db.Execute("""
      INSERT OR IGNORE INTO match_replays (game_id, grid_size, static_terrain, players_json, compressed_frames)
      VALUES ($g, $size, $terrain, $players, $frames);
      """, ("$g", Database.TextOf(match.GameId)), ("$size", match.GridSize), ("$terrain", match.StaticTerrain),
      ("$players", Row.Write(players.ToList())), ("$frames", match.CompressedFrames));
  }

  public MatchReplayPacket? LoadRecording(ulong match) => db.Query(
    "SELECT grid_size, static_terrain, players_json, compressed_frames FROM match_replays WHERE game_id = $g;",
    row => new MatchReplayPacket {
      Result = GameActionResult.Ok, GameId = match, GridSize = (uint)row.GetInt64(0), StaticTerrain = row.GetFieldValue<byte[]>(1),
      Players = Row.Read<List<ReplayPlayerMeta>>(row.GetString(2)), CompressedFrames = row.GetFieldValue<byte[]>(3)
    }, ("$g", Database.TextOf(match))).FirstOrDefault();
}
