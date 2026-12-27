# OpenPolytopia

![A match by the light of day: carved figures on wooden tiles, in a tray on a table](.github/images/match.jpg)

A turn-based strategy game that lives on somebody's table. The land is made of wooden tiles that turn over when you discover
them, the armies are carved and painted by hand, and it gets dark in the room when it gets dark outside.

It's a fan-made game like [The Battle of Polytopia](https://polytopia.io): the rules follow the original as closely as we
can, the look is our own. **It is not official in any way**, and has nothing to do with the people who make the original.

## Play

Download the last version from the [releases](https://github.com/Enn3Developer/OpenPolytopia/releases), for Windows, macOS
or Linux, and start it. There are two ways in:

- **On this computer**: you and the bots, without an account and without internet. Friends can sit down too: at the end of
  every turn the lid of the box falls on the table, and the computer goes to the next one.
- **With other people**: on a server, all together with the clock running, or with a whole day for every turn.

macOS doesn't know who has made the game, and stops it the first time: allow it in *System Settings → Privacy & Security*, and
put it into *Applications* with the Finder.

You only have to do this once. New versions arrive on their own, as a parcel on the table: only what has changed is downloaded,
while you do something else, and it unpacks itself the next time you open the game. If one doesn't work on your computer the old one
comes back by itself. Whoever prefers to be asked, or to be left alone, says so in the settings.

| | |
| --- | --- |
| ![The lobby, with the match of the day and the open tables](.github/images/lobby.jpg) | ![A match on a winter evening, with a candle and a fir tree](.github/images/evening.jpg) |
| ![The workbench, where pieces get their paint and their crest](.github/images/workbench.jpg) | ![A board on a checked cloth, with a cat, a gramophone and a cup of tea around it](.github/images/table.jpg) |

## What is in the box

- Sixteen tribes, four of them quite unlike the others, and the whole tree of technologies, with roads, ports, monuments,
  ruins and giants.
- Six kinds of land, from one continent in the middle of the sea to a world that is almost only water, on maps from 11×11 to
  30×30 tiles, for up to sixteen players, alone or in teams.
- A set that is yours: twenty paints, a crest of your own over your capital, what your units stand on and how they celebrate. The table is
  yours as well, with the cloth, the drink, the plant and the cat.
- A tune for every tribe, and a gramophone to play them on.
- House rules, for tables that find the usual ones too usual, and names for your cities.
- Bots with a name, a temper and something to say, from easy to unkind. They will even give you advice.
- A match of the day: the same land and one try for everybody.
- Replays of every match, a rulebook that opens on what is in front of you, and a newspaper.

## Build it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Godot 4.7.2](https://godotengine.org/download) in its
.NET version, and [Git LFS](https://git-lfs.com) for the models, the music and the sounds.

```sh
git clone https://github.com/Enn3Developer/OpenPolytopia.git
cd OpenPolytopia
git lfs pull
dotnet build OpenPolytopia/OpenPolytopia.csproj
godot --headless --path OpenPolytopia --import
godot --path OpenPolytopia
```

The tests of the rules, of the server and of the updates, and the ones that run inside the game:

```sh
dotnet test OpenPolytopia.UnitTest
godot --path OpenPolytopia --run-tests --quit-on-finish
```

`godot --path OpenPolytopia -- --self-check` plays the beginning of a match by itself and says whether everything is there; it
also works with the exported game. With `--copy` too, it leaves a picture of the board on the clipboard.

## Run a server

```sh
dotnet run --project OpenPolytopia.Server -- 6969 127.0.0.1
```

Then start the game, choose *With other people* and write `127.0.0.1` where it asks for the server. How accounts, clocks and
backups work is in the [guide of the server](OpenPolytopia.Server/README.md); how to put it on a machine that others can reach,
in the [one about the deployment](deploy/README.md).

## What is where

| Folder | What is in it |
| --- | --- |
| `OpenPolytopia/` | The game: scenes, interface, sounds and [everything one can see](OpenPolytopia/assets/README.md) |
| `OpenPolytopia.Common/` | The rules, shared by the game and the server, and the packets that they exchange |
| `OpenPolytopia.Server/` | The server and the bots |
| `OpenPolytopia.Updates/` | How the game [replaces itself](OpenPolytopia.Updates/README.md) with a new version |
| `OpenPolytopia.UnitTest/` | The tests of the last three |
| `OpenPolytopia.PacketGenerator/` | Writes the code that packets need to go over the wire, while everything else compiles, with its tests next to it |
| `tools/ModelForge/` | The workshop: every model is carved by code, and comes out as a `.glb` that anybody can edit |
| `tools/TuneForge/` | The band: every tune is written as code, and played with real instruments |
| `tools/UpdateForge/` | The post office: it cuts a release into pieces, signs it, and rehearses the update |

How all of it plays together, and what to touch when you want to add a unit, a building or a drawer, is in
[Working on OpenPolytopia](CONTRIBUTING.md).

## Thanks

The instruments come from MuseScore_General by S. Christian Collins, made out of FluidR3 by Frank Wen and FluidR3Mono by
Michael Cowgill: [the whole story](OpenPolytopia/assets/music/CREDITS.md). Pages, water, dishes and coins were recorded by
Voltiment555, rubberduck and [Kenney](https://kenney.nl), who [gave them to everybody](tools/TuneForge/Recordings/README.md).
The project started from the
[Chickensoft](https://chickensoft.games) template for Godot games, and still uses its tools for the tests.

## License

[GPL-3.0](LICENSE), © 2024 Enn3DevPlayer, GamerPlayer888, Remoxx. *The Battle of Polytopia* belongs to Midjiwan AB.
