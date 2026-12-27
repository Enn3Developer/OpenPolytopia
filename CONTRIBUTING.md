# Working on OpenPolytopia

How to build it is in the [README](README.md#build-it). This is about finding your way once it runs, and about what to touch when you want
to add something.

## What happens when somebody clicks

1. The click ends up at the `Commander` (`OpenPolytopia/src/Match`). It asks the rules whether that would work, and hands the order to
   `Orders`, which sends one after the other and waits for each answer. The player doesn't have to.
2. The server takes the order at the table of that match (`GameServer.AtTableAsync`), and one line in `GameServer.Matches.cs` hands it to the
   `Herald`, who carries it out with the rules in `OpenPolytopia.Common` and decides for every player whether they may hear about it. The bots
   go through the same door.
3. The packet comes back to everybody. `ClientGameState` is the client's copy of the match, `MatchStory` compares it with how it was
   before, moves the pieces and writes the news, `Foley` makes the noises.

A match against bots at home is the same thing: the game opens a server for itself and talks to it.

**On the server one thing at a time happens in the same place**, and there are four of them: a match (`AtTable`), the hall where people agree
on one (`InTheHall`), a corner for looking things up (`InTheCorner`), and for everything else the whole room, where everybody has to wait
(`WithStateAsync`). A handler says where it belongs when it's registered. Only take the whole room if it's about who is there, or about more than one
match. A match where nobody is and nothing can happen goes to sleep (`GameManager`), so don't expect to find all of them in the memory. Everything is
written down before anybody hears about it, and if that goes wrong it has never happened.

**The rules only exist once.** The server has a `Game`, the client a `ClientGameState`, and both are an `IMatch`. Whatever asks a question
about a match (can this be built, how much would that hurt, what does this city earn) takes an `IMatch` and lives in
`OpenPolytopia.Common/Gameplay`. Please don't answer such a question again in the client.

## What is where in the game

Everything here is below `OpenPolytopia/src`.

| Folder | What it does |
| --- | --- |
| `Net/` | `Session` is the connection to a server, and what that server has said so far. There is one for the whole game |
| `Start/`, `Lobby/`, `Screens/` | The first screen, the lobby and its tables, and the three screens that hold everything together |
| `Match/` | What the player does (`Commander`, `Selection`, `Pointer`), what is known (`State/`), and what gets told (`Story/`) |
| `Board/` | Everything on the board: `Land/`, `Pieces/`, the signs over the cities (`Signs/`), what happens to whole tiles (`Shows/`), `Camera/` and `Models/` |
| `Hud/` | What lies over the board: cards, panels, the turn token, the technologies, the end of a match |
| `Table/` | What stands around the board. Every thing has a file of its own in `Things/` |
| `Book/` | The rulebook. `Lessons` and `Almanac` write it, `Printer` sets it, `OpenBook` turns the pages |
| `Workbench/` | Where players paint their set, one class for every drawer |
| `Words/` | Every text about units, buildings, technologies, tribes and news |
| `Replay/`, `Post/`, `Notes/`, `Sound/`, `Ui/` | Watching a match again, updates, the notes for the first match, music and noises, and parts that all of the others use |

`UiTheme`, `Ui` and `assets/ui/theme.tres` are the whole look of the interface: use a style that is there before you make another one.

## Adding something

Some lists have to know about everything there is. You don't have to remember which: the tests go through all of them and name what is
missing.

**A unit.** A member of `TroopType` and a line in `OpenPolytopia/resources/troops.json`. If it does something that no other unit does, a
`Skill`, and the rule for it in `Common/Gameplay`. Its name and what is said about it go into `Words/UnitWords.cs`, the model into
`assets/models/units/`. How it walks is in `Board/Gait.cs`, and most units are fine without a line there. The rulebook, the portraits
and the workbench find it by themselves.

**A building.** A member of `BuildingType`, a line in `buildings.json`, and in `Construction` where it can stand and what it gives. Then
`Words/BuildingWords.cs`, and one model, or one for every size (`ModelFiles.BankSize` and the methods around it). The picture in the rulebook is a
little scene in `Book/PlateMaker.Scenes.cs`.

**Something to do on a tile** is a member of `TileActionKind`, and a line in the table of those who do it: `LandAction` when a player does it
to their land, `UnitAction` when a unit does it where it stands. What it does goes into `Game.PerformTileAction`, its words into
`Words/ActionWords.cs`.

**A technology** is a line in `tech_tree.json`, with its words in `Words/TechWords.cs`. **A tribe** needs all of the above, a line in
`tribes.json`, a head in `assets/models/heads/`, trees and ground of its own, and a tune. When it plays by other rules,
ask what is different about it in `TribeCustoms`, and never `if (tribe == ...)` in the middle of something else.

**Something that bots should do, too.** Several voices talk in the head of a bot, and each of them knows about one thing: they are in
`OpenPolytopia.Server/Bots/Voices`, and `BotBrain` has the order in which they are asked. A voice looks at a `BotTurn`, says how much every
idea is worth in a `WorthOf`, and does the best one. Bots only know what they can see, so ask the turn, and not the match, where the
others are.

**A packet** is a `partial` class with a `[Packet(number)]` on it. The generator writes the rest: what is public and can be set goes over the
wire, in the order in which it's written down. Two packets with the same number don't compile. If it's news about a match it's an
`IMatchNews`, if it's an order an `IOrder`. Old clients can't talk to a server with another protocol, so this is for a new version, and
`GoldenWireTest` will tell you that something has changed.

**A drawer of the workbench** is a `Drawer`, and a place in the list of `WorkbenchWindow`. **Something on the table** is a `TableThing`
in `Table/Things/`: it plans its whole movement when it's touched, and does nothing before and after.

**Models** are carved by code: `dotnet run --project tools/ModelForge`. It never overwrites a file without `--force`, because somebody may have
improved it in Blender. What a model needs to look like part of the set is in the [guide of the assets](OpenPolytopia/assets/README.md).
With `--check` it looks for holes, for faces that flicker through each other and for parts that hang in the air; CI does the same.

**Music and noises**: `dotnet run -c Release --project tools/TuneForge`. It says what it needs.

## Words

Players read what we write, so there is one name for one thing:

| We say | and not |
| --- | --- |
| coins, 5✪ | stars, gold |
| people, one person | population |
| unit | troop, soldier |
| victory | kill |
| match | game (that's the program) |
| learn | research |
| health | HP |
| fog, village, city, table, seat, host | |

As few words as possible, and none that repeat the number next to them. A joke is welcome, as long as whoever doesn't get it still knows what
to do. Most of our players speak English as a second language. If a text is about a rule, take the number from the rule and don't type it.

## Before you open a pull request

```sh
dotnet test OpenPolytopia.UnitTest
godot --path OpenPolytopia --run-tests --quit-on-finish
godot --path OpenPolytopia --run-tests=WordsTest --quit-on-finish   # only one class
```

- **Kits.** Nobody has to build a match tile by tile. For the client `HandLaid` lays out a small one, `FakeServer` says whatever a server would
  say, and `Nodes` finds things on the screen (`OpenPolytopia/test/kit`). For the rules there are `Field` and `GameTestFixture`, and `BotMatch`
  lets bots play a whole one (`OpenPolytopia.UnitTest/Kit`).
- **Golden files.** Whole matches, maps and packets are compared with how they were, to the last byte. When you change them on purpose, run
  the unit tests once with `ACCEPT_GOLDEN=1`, look at which lines are different, and say why in the commit.
- **Saved matches** have to survive an update. Whatever changes what is saved needs a step in `OldMatches` or `Migrations`, and `OldServerTest` tries
  it with a real old database.
- **Warnings** are errors in CI. So is a word that the spelling checker doesn't know; if it's a real one, it goes into `cspell.json`.
- **Spaces and line breaks** are the business of `.editorconfig`: `dotnet format whitespace . --folder` puts them where they belong.
- **Titles** of commits and pull requests begin with `feat:`, `fix:`, `perf:`, `refactor:`, `test:`, `ci:` or `chore:`, and then say what is
  different now, for somebody who hasn't seen the code.
- **A bug** gets a test that fails without the fix. If it's a rule, the [original](https://wiki.polytopia.com) decides who is right.
- Comments say why, in whole sentences. What a method does should be in its name.
