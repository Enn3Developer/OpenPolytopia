# How the game updates itself

There is no second program for it, and nothing to press. In a few words:

1. **The first word.** The game asks for one small file at a fixed address of the last release, `OpenPolytopia-Update.json`. It says
   which version it is, what it speaks with the servers, a few headlines, and what there is for each system. It's signed, and the
   game only believes the [keys](Keys/README.md) that it knows. Nothing about who plays is sent, only the version of the game.
2. **The pieces.** A release has an *index* for each system, with every file and the pieces that it's made of, and one file with all the
   pieces. Files are cut where their content says so: the game cuts its own files in the same way, keeps what is the same, and
   asks for the rest with HTTP ranges. It doesn't matter which version it comes from, and an interrupted download goes on by itself.
3. **Next to the game.** The new version is put together in a hidden folder next to the old one, checked file by file, and started once
   without a window: it has to say a word.
4. **The handover.** The next time that somebody opens the game, the old version starts the new one from there and leaves as soon as
   it has said hello. The new one swaps the files, starts the game from its place, and waits for its first screen. Every step is in
   a journal, and whoever finds one goes on from there, also after a power cut. If the first screen never comes, everything goes
   back, and the old version opens instead.

It would be quicker to do the last part when the game is closed. But then there would be nobody to see how it goes: a version whose
engine falls over before the first line of the game, because of a graphics card or an antivirus, would do so at every start, with
the old one in a hidden folder right next to it. Like this it costs a few seconds, once for every version.

| File | What it does |
| --- | --- |
| `Cutter`, `Packer`, `PackageIndex`, `PackageCard` | Cut a package into pieces, describe it, and say what belongs to it |
| `ReleaseNews`, `Keyring`, `Feed` | The first word: who has signed it, and which addresses may be asked |
| `Courier`, `Assembler` | Bring what is missing, and put it together with what is here |
| `Installation`, `Workshop`, `Installer` | Where the game is, what is next to it, and how the files change places |
| `Handover`, `Errand` | How one version starts the next one, and what it was started for |
| `Updater` | All of it behind the back of who plays |

In the game itself there is only `src/Post`: the postman, the parcel, and its window.

## The workshop

It's a hidden folder next to the game, `.<name of the game>.update`, and it goes away when there is nothing left to do.

| In it | What it is |
| --- | --- |
| `next`, `runner`, `before` | The new version, a copy of it that does the work, and the old version until the new one has shown that it works |
| `journal.json` | How far it is. It's written before the things that it talks about happen |
| `refused.json`, `agreed` | A version that has come back, and one that the player has said yes to |
| `key` | Whoever holds it puts something together or in place |
| `turn` | Whoever holds it is the only one who goes on from what is in the journal: the old version until it's gone, whoever moves the files, and the new version until its first screen. Everybody else was a second click, and leaves |
| `work` | Whoever holds it moves the files, or waits for the first screen, and starts the game in the end. Everybody else counts on them |
| `seen` | Whoever holds it has seen the first screen. This works on a full disk too |
| `here-*` | Whoever was sent has said hello |

The last five are locks or signs of life, and not files that one could read. A lock is gone together with the process that has it, however
that ends, so there is nothing to clean up after a crash.

## What it doesn't touch

Only the files that are on the note inside the package (`package.json`, next to the libraries). Whatever else is in the folder stays where
it is. A copy without that note, for example one that somebody has built, never replaces itself.

## What can still go wrong

- Windows can't let two folders change places at once. For about a millisecond the one with the libraries has no name, and a
  computer that loses its power exactly then needs the download again. macOS and Linux don't have this moment.
- macOS can forbid it, because an application may not change another one and to macOS these are two of them. Then nothing happens to
  the old version, and the parcel shows the new one to whoever wants to put it in its place by hand.

## Try it

A package of the game can rehearse its own update, from a small server on the same computer: at once, the next time that somebody
plays, and to a version that doesn't work. The CI does it with the exported game on all three systems. `card` writes the note, but only
for a package whose code .NET may optimize: whoever forgets that would send out a game that takes four times as long to think.

```sh
dotnet run --project tools/UpdateForge -- card out --version 1.0.0 --platform linux-x64 --program OpenPolytopia.x86_64
dotnet run --project tools/UpdateForge -- rehearse out --headless
```

What happens is written down in `updates.log`, in the folder where the game keeps its settings.
