# Dedicated server

Run locally with `dotnet run --project OpenPolytopia.Server -- 6969 127.0.0.1`.
The server saves accounts, sessions, lobbies and games to `openpolytopia.db` in the working directory.
Set `OPENPOLYTOPIA_DATABASE` to an absolute path on a persistent volume for deployment.
Run one server process per database. Preserve the database when updating or restarting the server.

Remote connections require TLS. Set `OPENPOLYTOPIA_TLS_CERTIFICATE` to a PFX certificate with its private key
and `OPENPOLYTOPIA_TLS_PASSWORD` to its password, then bind to the desired interface through
`OPENPOLYTOPIA_BIND_ADDRESS` (or the second command-line argument). The certificate must be trusted by
clients and match the hostname they use. Only loopback bindings permit plaintext development connections;
clients enable TLS automatically for other hosts and never fall back to plaintext after TLS failure.

Every lobby and every match being played has a row of its own (tables `lobbies` and `games`). A request only writes the
rows it has changed, all in one transaction: after a crash the server goes on from the last answer it gave, and a match
that can't be saved doesn't get in the way of the others. In the code, a lobby or a match has to be taken by its id, or
with `SavedRows.Take`, before it's changed; `GameServer.OnForgotten` hears about whoever doesn't, and the integration tests
listen to it.

The SQLite store uses WAL and transactional writes. Back up using SQLite's backup API, or stop the server
before copying the database; copying only the main file during live writes can miss the WAL.
Schema and game snapshot versions reject unsupported formats. Gameplay content must remain compatible
with existing snapshots; changes to packed tiles, troops or technology definitions need a migration.
Completed games remain available to their members.

### Updating from 0.3

The first start upgrades the database to schema 5, which gives lobbies and matches a row and a name each, by itself. Matches in
progress and open lobbies go on where they were. There is no way back: 0.3 refuses an upgraded database, so keep a backup.

The protocol is `0.5.0`: clients of version 0.3 are refused at the handshake and have to be updated together with the server.

### Updating from 0.1

The first start of 0.2 upgrades the database to schema 4 by itself. Games in progress go on where they were, with
the new rules from that moment. There is no way back: 0.1 refuses an upgraded database, so keep a backup
(`deploy/setup-openpolytopia.sh` makes one before every update).

The protocol changes too: clients of version 0.1 are refused at the handshake and have to be updated together with
the server.

## Accounts and connections

After the protocol handshake, send `RegisterAccountPacket`, `LoginPacket` or `ResumeSessionPacket`.
Usernames are unique without regard to case and accept 3–32 ASCII letters, digits or underscores.
Passwords accept 12–128 characters. Passwords are salted and derived with PBKDF2-HMAC-SHA256;
only hashes of opaque session tokens are stored. Sessions expire after 30 days.
The server bounds authentication attempts across connections to limit expensive password work.

`AuthenticationPacket` supplies the stable account id and a session token. The handshake id is not an
account identity. The client keeps a token for each profile (a server and a username); it never stores the password.
`LogoutPacket` revokes that session. Logging in from another connection detaches the old connection.
`SetNamePacket` changes the authenticated account's display name; it cannot create or authenticate accounts.
The protocol version is changed so older clients fail the handshake cleanly.

An account can belong to multiple lobbies and games. Lobby operations identify the target lobby explicitly.
Disconnecting preserves lobby membership and readiness, and everybody is told who is connected (`LobbyPlayerData.Online`).
The host is the first person who sat down or, while they are away, the next one who is connected. Fully ready lobbies may
start while members are offline. A live lobby that all of its people have left goes away after five minutes; one with
24-hour turns stays.

Only the host can use these, and `HostActionResponsePacket` answers all of them:

| Packet | What it does |
| --- | --- |
| `ChangeLobbyPacket` | Changes the rules, all at once. Whoever was ready has to say it again, unless only the number of seats is different |
| `ChangeSeatPacket` | Changes the team of anybody, and the tribe and difficulty of a bot |
| `EmptySeatPacket` | Sends away a person or a bot |
| `RollNamePacket` | Draws another name for the table |
| `StartLobbyPacket` | Starts with whoever is there, once the others are ready: the free seats go away |

The server gives a name to every table (`TableNames`). No other open table or match has the same one, and it stays with the
match, in the lists and in the history. `LobbyData.Name` is only words: everything goes by the id.

`SetTeamPacket` and `SetTribePacket` change the seat of a member until the match starts. Where tribes are unique
the new one has to be free (`TribeTaken`); in a mirror match only the host can change, and does it for everybody.
With teams, whoever sits down goes to the smallest one, and a match with everybody on the same side can't start.
`ChatMessagePacket` with a `LobbyId` only reaches the people in that lobby.

`GetMyGamesPacket` lists retained game ids, with the players, the turn and the deadline of the ones still being played. `JoinGamePacket` opens an existing seat, subscribes to its updates
and returns a full `GameStatePacket`. It never creates a seat in a game the account does not own.
`LeaveGamePacket` closes that view without resigning; disconnecting closes all views with the same effect.
Gameplay requests require an open view and remain subject to the engine's ownership and turn checks.
`ResignGamePacket` is the explicit permanent resignation operation and does not require an open view.

Successful state-changing responses are queued only after SQLite commits. Lobby ids, membership, full game
state and results survive a restart. Transports are deliberately absent from snapshots: reconnecting clients
must authenticate and open their games again.

## Turn timers

Lobby creation accepts `TimerMode = 0` for Live, `1` for 24-hour turns (the default) or `2` for no clock: nobody is ever late.
Live games start each player with a 60-second bank. Ending a turn adds 8 seconds plus 12 per owned city
and 1 per owned unit to the unused balance. Only the current player's clock runs. Expiry skips the turn;
three total live timeouts eliminate that player. Voluntary turns do not erase previous timeouts.
These values follow the developer's [published Live rules](https://steamcommunity.com/games/874390/announcements/detail/3487503395165170265).

Daily games grant 24 hours for each turn and keep accepting the current player's actions after expiry.
Another living participant can send `ResolveOverdueTurnPacket` to skip or kick the overdue player.
The request includes the expected turn and player to reject stale requests. Daily skips do not automatically
eliminate players; kicking is an explicit action. The client provides both controls, with confirmation for kicks.

`GameClockPacket` sends the absolute UTC deadline alongside the server's current UTC time. The client displays
a countdown using elapsed local monotonic time. Banks, timeout counts and deadlines are persisted with the game.
Leaving, disconnecting or restarting never resets a clock. On restart, overdue live turns are processed from
the original deadlines until play catches up or the match ends. The server checks expiry before processing
requests as well as once per second, so a late move or end-turn request cannot escape a timeout.

Gameplay action packets carry `ExpectedTurn`. Live games require the current round number; mismatches are
rejected so a delayed packet cannot act in a later round after several automatic skips. Daily games accept
zero for clients that do not send a turn guard; a nonzero value must match in either mode.

## Leaderboards

Every finished match belongs to one bracket: 1v1, free for all or teams. `GetLeaderboardPacket` answers with the
players who have finished at least one match of that bracket, and counts only those: victories, defeats and best
score of the other brackets don't appear, and neither do matches in which the only opponents were bots.
