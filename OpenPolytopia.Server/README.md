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
The PFX has to hold the certificates in between, too: everybody who comes in gets to see the whole chain, and the server never looks
for a missing one on the internet. A caller who doesn't say anything is sent away after ten seconds, and there are 16 of those at most
from the same address.

Every lobby and every match being played has a row of its own (tables `lobbies` and `games`). A request only writes the
rows it has changed, all in one transaction: after a crash the server goes on from the last answer it gave, and a match
that can't be saved doesn't get in the way of the others. In the code, a lobby or a match has to be taken by its id, or
with `SavedRows.Take`, before it's changed; `GameServer.OnForgotten` hears about whoever doesn't, and the integration tests
listen to it.

A match is one JSON document, folded with Brotli (`Press`): all of its tiles change together, nobody ever looks for a single one, and
whatever a later version adds is simply missing in the old ones. Its recording is in the table `recordings`, a page for every order;
from time to time the loose pages are bound to one. An order writes about 9 KB on a board of 16×16. To look into a match from outside,
use `StateRows.Unfold`.

A match where nobody is, and where nothing can happen before somebody comes back, goes to sleep after a minute (`GameManager.PutToBed`):
the database has it, and in the memory is only a note of a few KB with what somebody may ask about it, and with what everybody has missed.
Whoever sits down at its table wakes it up. Matches with a clock that ticks, with a bot that has to play, or with spectators who see
everything late, stay awake. After a start only those are.

Every match is a table of its own (`GameServer.AtTableAsync`): one thing at a time happens there, and the others go on in the
meantime. So do the lobbies, all of them together, in the hall (`InTheHallAsync`). Whatever is about everybody, like logging in or
somebody who leaves, waits until nobody is busy and happens alone (`WithStateAsync`). `Room` is the door between them, and whoever
waits to be alone is next. Where a packet belongs is said when its handler is registered: `AtTable`, `InTheHall`, `InTheCorner` for
those who only look something up, or none of them. At a table nobody may touch anything but that match, and in the hall no match at
all. Those who have something to save at the same time go to the disk together, and nobody hears about anything before it's there.
Reading has a connection of its own to the database, and waits for nobody.

`Slow: EndTurnPacket took 412 ms, and 390 of them were waiting for somebody else` in the log is about anything that takes more
than a quarter of a second. If most of it was waiting, look for another line at the same moment: that one is to blame.

The SQLite store uses WAL and transactional writes. Back up using SQLite's backup API, or stop the server
before copying the database; copying only the main file during live writes can miss the WAL.
Schema and game snapshot versions reject unsupported formats. Gameplay content must remain compatible
with existing snapshots; changes to packed tiles, troops or technology definitions need a migration.
Completed games remain available to their members.

### How many people

`OPENPOLYTOPIA_MAX_PLAYERS` says how many can be connected at the same time, 2000 if it doesn't. Everybody after them hears that the server
is busy, and gets in as soon as there is room. Measured with clients that play real matches, on a MacBook Air M5 with a disk that takes
5 ms to write something down:

| At the same time | An order is answered after | Processor | Memory | To the network |
| --- | ---: | ---: | ---: | ---: |
| 1000 people in 266 matches | 6 ms, 99 of 100 within 17 | half a core | 180 MB | 3 Mb/s |
| the same, and 5000 matches asleep | 5 ms | half a core | 180 MB | 3 Mb/s |
| 4000 people in 1061 matches | 8 ms, 99 of 100 within 31 | one core | 360 MB | 34 Mb/s |

Most of the last column are lobbies: everybody who is looking for a match hears about every change. Behind a password are 600,000 rounds of
PBKDF2, for half of the processors at most; whoever comes while they are busy stands in line for up to 15 seconds.

### Updating from 0.5

The first start upgrades the database to schema 9 by itself: matches are folded, and their recordings move to a table of their own. That
takes a few seconds for thousands of them. Matches in progress and open lobbies go on where they were. There is no way back: 0.5 refuses an
upgraded database, so keep a backup. The protocol stays the same.

### Updating from 0.4

The first start of 0.5 upgrades the database to schema 8 by itself: accounts get a place for the set that they paint, and the history
knows which matches had house rules. Matches in progress and open lobbies go on where they were; whoever has painted nothing keeps the color
of their seat. There is no way back: 0.4 refuses an upgraded database, so keep a backup. `OldServerTest` does all of this with the database of
a real 0.4.1.

The protocol is `0.6.0`: clients of version 0.4 are refused at the handshake and have to be updated together with the server.

### Updating from 0.3

The first start upgrades the database to schema 7 by itself: lobbies and matches get a row and a name each, the matches of the
day a board of scores, and everybody a shelf for their medals. Matches in progress and open lobbies go on where they were. There is no way back: 0.3 refuses an
upgraded database, so keep a backup.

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

Every connection has some `Patience`: an order costs a little, whatever everybody else has to wait for more, and what the others
get to hear most. It's enough for three hundred clicks at once, or fifteen lines of chat, and time gives it back. Whoever has none
left waits for it, and nobody waits with them; nobody is sent away. The next answer only comes when most of the last ones have
been read. What the others say waits in a `Backlog` of 256 frames or 4 MB, and whoever lets it get full is disconnected. Requests
are at most 64 KB long.

`AuthenticationPacket` supplies the stable account id and a session token. The handshake id is not an
account identity. The client keeps a token for each profile (a server and a username); it never stores the password.
`LogoutPacket` revokes that session. Logging in from another connection detaches the old connection.
`SetNamePacket` changes the authenticated account's display name; it cannot create or authenticate accounts.
The protocol version is changed so older clients fail the handshake cleanly.

Accounts have a set (`Kit`): a paint, a crest, what the units stand on and how they celebrate. `AuthenticationPacket` brings it along, with the
time when it was painted, and `SetKitPacket` changes it. Whoever has painted last wins, on whatever computer it was. A match keeps the paints that
it began with; everything else changes while it goes on.

Clients ask every other second whether anybody is there (`PulsePacket`), also before they log in. `PulseResponsePacket` brings
their stamp back, so that they know how long it takes, and says whose turn it is in the match on their screen: whoever sees
something else has missed something, and opens the match again. A client that has heard nothing for seven seconds hangs up
and comes back. Servers before 0.5.1 don't know the question and leave it alone; clients give them thirty seconds.

An account can belong to multiple lobbies and games. Lobby operations identify the target lobby explicitly.
Disconnecting preserves lobby membership and readiness, and everybody is told who is connected (`LobbyPlayerData.Online`).
News about a lobby go to its own people, wherever they are, and to everybody who has no match in front of them; whoever comes back from
one asks for all of them again. There is room for 1000 lobbies, then the one goes away where nobody has been for the longest time.
`GetLobbiesPacket` and `GetActiveGamesPacket` answer with 100 at most, the ones where somebody is first.
The host is the first person who sat down or, while they are away, the next one who is connected. Fully ready lobbies may
start while members are offline. A live lobby that all of its people have left goes away after five minutes, one with
24-hour turns after thirty days (`LobbyManager.PATIENCE_LIVE` and `PATIENCE_DAILY`). When the map of a match can't be laid out, the lobby is
open again and nobody is ready any more. Matches that have begun stay until somebody wins them.

Only the host can use these, and `HostActionResponsePacket` answers all of them:

| Packet | What it does |
| --- | --- |
| `ChangeLobbyPacket` | Changes the rules, all at once. Whoever was ready has to say it again, unless only the number of seats is different |
| `ChangeSeatPacket` | Changes the team of anybody, and the tribe and difficulty of a bot |
| `SeatFriendPacket` | Gives a seat to somebody at the same computer, see below |
| `EmptySeatPacket` | Sends away a person or a bot |
| `RollNamePacket` | Draws another name for the table |
| `StartLobbyPacket` | Starts with whoever is there, once the others are ready: the free seats go away |

The server gives a name to every table (`TableNames`). No other open table or match has the same one, and it stays with the
match, in the lists and in the history. `LobbyData.Name` is only words: everything goes by the id.

`ChangeLobbyPacket.House` and `CreateLobbyPacket.House` are the house rules of a table (`HouseRules`), 0 for a match by the book. Matches with
any of them give no medals and count for no ranking.

`SetPaintPacket` takes another paint for a seat: the host decides for the bots, everybody else for themselves. Nobody can have one that looks
like the one of somebody who has it already (`PaintTaken`, see `Paints.AreAlike`), except that bots make room for people.

`SetTeamPacket` and `SetTribePacket` change the seat of a member until the match starts. Where tribes are unique
the new one has to be free (`TribeTaken`); in a mirror match only the host can change, and does it for everybody.
How many teams there are is a rule, and only the host changes it. Whoever sits down goes to the smallest one, and a match with
everybody on the same side can't start.
`ChatMessagePacket` with a `LobbyId` only reaches the people in that lobby.

`GetMyGamesPacket` lists retained game ids, with the players, the turn and the deadline of the ones still being played. `JoinGamePacket` opens an existing seat, subscribes to its updates
and returns a full `GameStatePacket`. It never creates a seat in a game the account does not own.
`LeaveGamePacket` closes that view without resigning; disconnecting closes all views with the same effect.
Gameplay requests require an open view and remain subject to the engine's ownership and turn checks.
`ResignGamePacket` is the explicit permanent resignation operation and does not require an open view.

The server writes down what a player would have seen while their view is closed. When they open it again, a `MissedPacket` says
how many news there are; then come the match as they left it, the news one by one, and the match as it is now, so that a client can
play them out. This is only kept in memory, up to 400 news each: after a restart, or a longer absence, it begins again.

`RenameCityPacket` gives a city of one's own another name, up to 16 letters; an empty one gives it back the first. `CityRenamedPacket` tells it to
everybody who knows where the city is, and the others find it out when they get there (`GameUpdate.CityNames`).

`ReactionPacket` throws a token (`Reaction`) that everybody at the table sees, one every 1.2 seconds at most. `HurryPacket` tells
the bots to play as fast as they can until it's the turn of a person; it only counts when nobody else would miss something.
A match where only bots are left ends when nobody is watching.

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

## The match of the day

Every day at midnight UTC there is a new one, the same for everybody: `DailyMatch` works out land, tribe, rivals and difficulty
from the date and from a number that only this server knows (`Box` in the saved state), so that nobody can rehearse it
elsewhere. `GetDailyPacket` asks about it, `PlayDailyPacket` opens it or goes back to it. What counts is the score at the end of
the first and only try, in the table `daily_results`; resigning is an end too.

## Medals, and how a match went

When a match ends `MedalJudge` decides what each person has earned, in the same transaction that writes the history: from the
result, from what the `Game` still knows (`Feats`), from the recording (`MatchTale`) and from the matches before it (`Career`).
Everybody gets a medal once, with the match it comes from (table `medals`). It makes no difference whether the others were
people or bots; a match that ends before the fourth turn gives nothing, and neither does walking out. To add one, put it at the
end of `Medal`, say when in `MedalJudge`, and give it a model and some words in the client.

| Packet | What it asks |
| --- | --- |
| `GetMedalsPacket` | One's own shelf, with the tribes one has won with. With `Looking`, what is new now won't be new the next time |
| `GetEndingPacket` | A match that is over: its `MatchTale`, the medals it has given to whoever asks (at home, to everybody at the computer), and how they stand against the other people who were there |
| `GetHeadToHeadPacket` | How the matches with some other people have gone. Bots have no past |

## A server inside the game

Who plays "on this computer" uses this very server, started by the client on a free port of the loopback interface, with a
database of its own. `GameServer.HousePassword` tells it that everybody is in the same room. Only then `SeatFriendPacket` gives a
seat to somebody who has nothing but a name, and `SitDownPacket` turns the connection over to another person of the match. A
server that others can reach must never have one: `Program.cs` doesn't set it.

## Leaderboards

Every finished match belongs to one bracket: 1v1, free for all or teams. `GetLeaderboardPacket` answers with the
players who have finished at least one match of that bracket, and counts only those: victories, defeats and best
score of the other brackets don't appear, and neither do matches in which the only opponents were bots.
