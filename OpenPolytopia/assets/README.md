# Graphics, music and sounds

Everything on the screen belongs to one set: wooden pieces, carved with a knife and painted by hand, on a
gaming table. Nothing is modelled in code: the game only loads the files in this folder and puts them in place.

| Folder | What is in it |
| --- | --- |
| `models/` | Every piece of the board, one `.glb` each, with `palette.png` (the paints) and `grain.png` (the brush) |
| `models/tokens/` | The little things used as icons in the interface: coin, heart, sword, book… |
| `models/table/` | The tray, and what somebody left around it: also the cat, the drinks and the gramophone |
| `models/crest/` | The coats of arms, in parts |
| `models/occasions/` | What comes on the table on some days of the year |
| `models/medals/` | What one gets for a match, the ribbons, and the shelf it all ends up on |
| `materials/`, `shaders/` | The look: paint, water, table, and the markers that move on the board |
| `stage/` | Lights and camera of the board (`stage.tscn`) and of the portraits (`portrait.tscn`), and the looks of the room during the day (`look_*.tres`) |
| `ui/theme.tres` | Every panel, button and text style of the interface |
| `ui/icons/`, `ui/controls/`, `ui/fonts/` | Flat symbols, parts of the controls, and the carved font |
| `music/` | The tunes, one file each, and who to thank for the instruments (`CREDITS.md`) |
| `sounds/` | What is heard when something happens, one short `.wav` for each take |

## Changing a model

Open the `.glb` in Blender (or anything that reads glTF), edit it and export it over the old file as
*glTF Binary*. Godot imports it again by itself. The name of the file is all the game knows about it, so
`units/rider.glb` is the Rider whatever is inside.

A few things to keep, so that a piece still looks like part of the set:

- One tile is one unit wide. The origin is on the ground, in the middle, and the front looks towards +Z.
- There is only one material, called `paint`: it is replaced by `materials/paint.tres` on import. What is laid out on the
  board by the hundred gets `paint_scenery.tres` or `paint_ground.tres` instead, which look the same and cost less.
- Colors come from `palette.png`: move the UVs of a face onto the swatch you want. The two rows above the
  last one glow. The **last row** is the color of the player (or of the biome, for the ground): its second
  swatch is exactly that color, the others are its shade and its lights.
- Vertex colors are optional. RGB darkens the corners, alpha is how firm a point is when the wind blows
  (1 = still). Without them the piece is simply flatter and does not move.
- Empty objects called `socket_something` are places where the game hangs other models. Bodies have a
  `socket_head`, which gets the head of the tribe from `models/heads/`. Units that are not people (dragons,
  insects, sea creatures, whoever wears a helmet) have a head of their own and no socket.
- Units that fly stand on a peg: how high they hover is part of the model.
- Trees, units on foot and what is built on fields have a second mesh called `foam`: the line around them when the land they are
  on is flooded. It lies 0.034 above the ground, because that is how deep they stand in the water then. ModelForge cuts it out
  of the model at that height. Without it a piece only looks as if the water had nothing to do with it.
- Pieces turn to look where they go, so they are seen from every side: the back deserves some paint too.
- A centipede is made of `units/centipede`, `units/segment`, `units/tail` and as many `units/link` as it takes to fill
  the gaps: they all run along Z at the same height.
- The bubbles of `fx/poisoned` are moved one by one by `shaders/bubbles.gdshader`: there are six, each in the middle of
  a sixth of the circle, 0.235 from the center and 0.07 from the ground.
- The wooden pieces of the profiles (`tokens/meeple`, `tokens/cat` and the other animals) are sawn out of a plank, look to
  the left and are painted with the last row of the palette, so that they can have any color. To add one, put its name in
  the list at the top of `src/Ui/Ui.cs`.
- What grows has a file for every size: `buildings/sawmill_1` to `_8`, `windmill`, `forge`, `market` and the others the same way, temples
  from `_1` to `_5`. The game takes the one for the level, or the largest there is. The sails of a mill hang from `socket_sails`, and
  `socket_sails_2` if it has a small one, too.
- While something is built, `fx/scaffold_pole`, `scaffold_plank`, `scaffold_ladder` and `fx/mallet` go up around it, whatever it is
  (`src/Board/BoardRenderer.Works.cs`): a new building needs nothing for it.
- A lighthouse is `buildings/lighthouse_foot`, a `lighthouse_floor` for everybody who has found it, in their color, and `lighthouse_top`: each
  stands on the `socket_next` of the one below. At night `fx/lighthouse_beam` turns around `socket_beam`.
- Roads are `terrain/way_*`: the middle of a tile, and an arm for every neighbor that has one, from the middle towards +Z. The ones called
  `_paved` are for where goods travel. Their edges have the color of the ground. They are up to 0.015 high and go through below whatever
  stands there, so no building has a ground lower than 0.024: it gets smaller when a piece stands next to it. `--check` lays all of them below
  every building, and says when one comes out of its floor.
- `terrain/ice_floe_1` to `_5` are the sheet of `terrain/ice`, broken: together, at the same place, they look exactly like it. `socket_heart`
  is where each of them tips over.
- What a unit stands on is painted with swatches 5 to 8 of the last row of the palette: walnut, unless the player has chosen something else.
  What stands on ice uses the four after them.
- Tiles are turned over when they are discovered, and are open below: their underside is never seen, because the game
  puts the covered one and the land back to back.
- `table/page` is the sheet that turns in the rulebook: flat, one unit wide and long, with the spine along Z.
  `shaders/page.gdshader` bends it and prints a page on each side, and a tab is a smaller piece of the same sheet. It can
  only bend where it is divided.
- The line of ink around the units comes from `shaders/outline.gdshader`, and the colored one around those that matter now from
  `materials/mark.tres`: a pass that nobody sees keeps the shape of the piece free, and the line goes around it.
- Sharp edges have a normal for each face, and both lines would break there, so the second UV map of `units/` and `heads/` holds
  the direction in between, folded into a square. It is optional: without it the line still works, only with small gaps at the corners.

- `markers/dial` is the band around the front of the stand of a wounded piece. It is flat and has no picture on it: how much of
  it is ivory, and where its notches are, is up to `shaders/dial.gdshader`. The game makes it as wide as each piece is where it
  touches the ground, so a new unit needs nothing for it. It is pulled towards the camera, so that trees and grass don't cover it.

To repaint the whole game at once, edit `palette.png`.

## Keeping it fast

A board of 30×30 has thousands of pieces on it. What keeps them cheap:

- **Generate LODs** has to be on in the import settings of every model, as it is for the ones that are here: from afar,
  Godot draws a simpler version by itself. There is nothing to model, and a test checks it.
- A lamp costs as much as all the paint, however weak it is. There is one, over the table. The faint light from the
  window is painted by the shaders: its color and direction are in `shaders/window.gdshaderinc`.
- Whatever lies flat and casts its shadow on nothing should not cast any: the table and the tiles don't.
- The sea and the land below it are one flat square with two shaders, `water.gdshader` and `flood.gdshader`: what they have in common is
  in `water.gdshaderinc`, and at the edge between them both have to paint the same color.
- `render_priority` decides what is drawn first: pieces, then the ground, then the table, so that nobody paints what ends
  up covered.
- `paint_scenery.gdshader` and `paint.gdshader` are the same paint. The second one also knows about tired, hurt and
  poisoned pieces: change them together.

## Things on the table

What lies around the board is put there by `src/Table/TableTop.cs`, always at the same distance from the tray, and the days
of the year are in `src/Table/Occasion.cs`: the winter holidays (8 December to 6 January, with one more present every four
days), New Year on top of them, Halloween (24 October to 2 November) and spring (20 March to 30 April). A test looks for
things that end up in the same place, in the tray, or between the player and the board, on boards of any size.

- What the player has chosen (`src/Table/TableLook.cs`: the drink, the plant and the cat) can change while everybody is watching: only that
  is put down again, from above. A new drink needs a model, with a `socket_steam` if it's hot, a line in `Drink` and one in
  `src/Table/OwnThings.cs`.
- The cat is in four parts, because it breathes, lifts its head (`table/cat_head_awake`) and moves its tail (`socket_head`, `socket_tail`). It is
  the only thing that never stops, and it only takes a transform or two. Its coat is all made of `Tint`.
- The gramophone turns its `table/record` as long as there is music, and whoever touches it gets to the shelf with all of them.
- Tall things go on the far sides, where there is nothing behind them but the table.
- Some of them are in pieces, because they move: the hands of `occasions/clock`, the lid of `occasions/gift`, the needle of
  `table/compass_case`, the cover of `table/notebook_pages`. The whole compass, coins, cards, meeples and notebook are still
  there for the pictures of the interface.
- What burns (`table/flame`, `occasions/pumpkin_light`) is painted by `materials/flame.tres`. Alpha is how firm a point is, as
  for the wind. The lights on the fir have the same paint in `materials/fairy_lights.tres`, where each twinkles on its own.
- None of them is a lamp: the light that falls on the cloth is painted by `table.gdshader`, one pool for the candle and one for
  the lantern or the fir.

In a match all of it can be touched, and does what one expects. A thing works out its whole movement when it's touched, one
step after the other, and costs nothing before and after it (`src/Table/TableThing.cs`). Whatever does nothing special is a
`Trinket`: it rocks, hops, rattles or spins. Tests touch everything on every kind of day: nothing can go through the table,
forget to stop, or take a click that was for the board.

The cloth is drawn by `shaders/table.gdshader`. Its colors are in `TableLook.CLOTHS`; what is woven into it is a function of the shader, in the
same order as `Weave`. All-over patterns lie straight for whoever sits at the table, not for the board, so that nobody takes them for tiles.

The cards say one of the lines in `src/Words/Sayings.cs`. Half of them are good advice, and `SayingsTest` wants a proof for each,
with the real rules.

## Crests

A coat of arms is laid out of three parts at the same place: a board (`crest/shield`, `round`, `banner`, `hexagon`, `square`), a pattern that fits
on it (`crest/shield_chevron`) and a symbol (`crest/symbol_fox`), which is the same for all the boards. Each of them has one color, the last row of the
palette: the player's paint, the second one and the ink. `src/Ui/Crests.cs` puts them together, for the pole over a capital (`cities/capital_pole`,
`socket_crest`), the portraits and the end of a match. To add one, put its name at the end of `CrestSymbol`, `CrestPattern` or `CrestShape`, and
carve the files: a test looks for all of them.

## Medals

Every medal hangs from its origin, where the ring of the ribbon goes through its own, and looks towards +Z. On the shelf there is
only its shape until somebody earns it, and that is the model itself, pressed flat and painted dark
(`materials/medal_mark.tres`): it has to be told from the others by its outline alone. They turn on their ribbon, so there is
something on the back too.

- `strap_a`, `strap_b` and `strap_c` are one unit of ribbon, from the origin down: the game makes them as long as it takes. `tip_*` is
  where a ribbon ends, around the ring, and `bar` what holds a short one on its `peg`. They are painted with the last row of the
  palette, and `src/Words/MedalCatalog.cs` says in which color.
- `shelf` is a slice of the board one unit wide, which gets as wide as there is room for. `shelf_end` is its right end: the left one is
  the same in a mirror.
- `pin` marks the tribes one has won with.
- Nobody has drawn how they swing: `src/Ui/Dangle.cs` works it out, on the shelf and at the end of a match.

To add one, put its name at the end of `Medal`, say when it's earned in `MedalJudge` (in the server), write its words in
`MedalCatalog`, and give it a model with the same name, like `nice_round_number`. Tests look for whatever is missing.

## Special editions

Every tribe has a second set, in a box of its own: a head (`heads/bardur_special`), a hall and a house (`cities/bardur_special_hall`), and a body
for every unit that it can have (`units/bardur_special/warrior`, and so on). The explorer counts, and so do the ring and the tail of a centipede.
A file that isn't there is no accident: somebody who has been talked into changing sides stays who they were, and only gets another head.

What is in a box is the oldest story that the tribe tells about itself, and it has to look as if it had been carved on the same bench:

- The same wood, the same paint, nothing modern. No piece is only the usual one in another costume: each has an idea of its own, and needs no words.
- One has to know at a glance what it is. Whoever has a bow in the usual set has one here, defenders hide behind something large, and a giant is one.
- One has to know whose it is, too. About half of what is painted with the last row of the palette in the usual set has to be here as well, seen
  from above, and nothing else that is large may have a strong color: it could be somebody else's. The last four swatches of that row are the color
  of the player again, but they glow. A lantern or two, not more.
- Whatever hovers stands on a peg.

A test measures all of that, how far they reach and how many triangles they have, and says which one is wrong.

They walk in ways of their own, from geese to clockwork: `src/Board/Gait.cs`. The names and the words on the leaflets are in
`src/Workbench/EditionCatalog.cs`, and `src/Workbench/BoxStage.cs` opens the box: `table/box_floor`, the front and three sides on their hinges, the
lid with the usual head on it, and a lock whose `shackle` jumps open when `medals/key` turns.

They were carved by `tools/ModelForge`, one file for each tribe in `Models/Special`. `--force --only bardur_special` writes all of them again.

## How a player goes

The pieces of who is out of the match fall over like the king of who gives up, and the ones of who has won hop for joy under a
handful of confetti (`src/Board/LastAct.cs`). A piece that falls only knows its stand and its head (`Silhouette`), which is
enough to lay it on its side: a test does it with every unit and the points of its real model, so a new one that would hang in
the air makes itself heard.

## Changing the light

The light on the table follows the hour of the computer. The game goes from one look of the room to the next, and each of
them is a file to open in the inspector: `stage/look_morning.tres`, `look_day.tres`, `look_evening.tres` and
`look_night.tres`. `look_moon.tres` is the night when somebody has put the candle out. They hold where the light comes from
and its color, how dark and soft the shadows are, the sky that fills them, how the cloth looks around the board, and the
veil that dims what is far from the candle.

The day is the reference: its numbers are the ones of `stage.tscn` and of `table.gdshader`, and a test tells when they aren't.
Whatever the hour, the colors of the players and of the biomes have to be as easy to tell apart as they are by day.

To see another hour, or another day of the year, start the game with a date: `godot --path OpenPolytopia -- --date=2026-10-31T21:00`.

## Changing the interface

Open `ui/theme.tres` in the theme editor. Styles are theme type variations (`PrimaryButton`, `Plaque`, `Modal`,
`CardName`…) and most boxes are a `CarvedBox`, a style box with uneven corners cut by a knife: its color, cut,
bevel and depth are in the inspector. The pictures of units, buildings and tokens are taken from the 3D models
while the game runs, so they follow every change by themselves.

## Changing the music

The tunes follow an evening around the table, from the box to the box:

| Tune | When it is played | What it is |
| --- | --- | --- |
| Opening the Box | Login and lobby | The main theme, a slow waltz |
| One More Turn | During a match | A marimba that keeps the wheel turning |
| Firewood | During a match | A guitar, a flute and a cello, late in the evening |
| The Painted Sea | During a match | Slow circles over long chords, never quite on the ground |
| Sleep on It | When it's dark, in the menus and during a match | A piano and a guitar around a candle, and a hand that hovers over the board until the last bar |
| Happily Snowed In | From 8 December to 6 January, in the menus and during a match | A round dance with sleigh bells, for a night when nobody can go home |
| Splinters | When the player gets into a real fight, until things calm down | The main theme in minor, over a drum like a heartbeat |
| Last Piece Standing | After a victory | The main theme out loud |
| Back in the Box | After a defeat | The same theme from the other side of the table |

And every tribe has a tune of its own, with the first notes of the main theme hidden somewhere in it:

| Tune | Tribe | What it is |
| --- | --- | --- |
| Tea Before Swords | Xin-xi | A long zither tells a story, a bow answers it, and halfway through there is a fight with very good manners |
| All Roads Lead Here | Imperius | A parade for a few winds and a lyre, who like their ending so much that they play it three times |
| Bear With Me | Bardur | A song for mugs and one fiddle, in boots; at the end somebody has to agree, and does |
| Sand in the Dice | Oumaji | A lute at dusk, a scale with a step missing, and dice before the last chord |
| High Tide, Low Stakes | Kickoo | A steel pan, a guitar with four strings, and a bass that always comes in half a beat late |
| Mushrooms for Dinner | Hoodrick | A jig for a recorder and a small lute, with a woodpecker that has its own idea of the beat |
| Purple Is Expensive | Luxidoor | A waltz for oboe and harp, lying down; the last big run on the harp stops halfway, because the money is finished |
| No Hard Feelings | Vengir | A bassoon and a tuba on tiptoe, a small organ that says sorry, and a bell that is never on time |
| Sunburn Season | Zebasi | Two thumb pianos fill each other's holes, wooden bars call out, and a flute has the song in the middle |
| Breathe In, End Turn | Ai-Mo | Singing bowls, a bamboo flute and long horns, with pauses written as carefully as the notes |
| Feathers on the Stairs | Quetzali | An ocarina goes up the temple stairs two at a time; the way down isn't planned |
| The Road Is the Point | Yădakk | A gallop from the first bar to the last with a slow fiddle over it; it doesn't arrive, it rides out of earshot |
| Mind the Water | Aquarion | Five beats in a bar, harp ripples, a cello that floats from note to note, and a bubble now and then |
| Antlers in the Way | Elyrion | Seven beats in a bar on small bells, until somebody's antlers meet the door frame |
| Ice Age, Your Move | Polaris | One step, always the same, comes closer every time around until everybody marches; then a foot stays in the air, and a glass lands in its place |
| Something Moved | Cymanti | Eleven beats in a bar for plucked strings, a bassoon and things that click |

A match begins with the tune of whoever is playing, and everybody else at the table brings theirs along. After that they take
turns, with some quiet in between: those of the night and of the holidays go first, the others come in no special order, and none is
heard again before all the others. Nobody stops in the middle of a tune because it's getting dark. It's dark when it is on the table,
so whoever stops the clock with *Light* in the settings has stopped it for the music too.

All of them stand on the shelf next to the gramophone: a click plays one right now, and the ones that aren't *in the mix* are never played
unless somebody asks for them.

To change one, put another file in its place, under the same name: `.ogg` or `.wav`, the first one wins. To add one, or to call it
something else, write it into `src/Sound/Records.cs`; when it's played is up to the list at the top of `src/Sound/MusicPlayer.cs`, or to the
one in `src/Sound/Playlist.cs` if it belongs to some hours or to some days. The title is also saved inside the file: it is the *title* tag,
which any audio editor can write, and `PlaylistTest` says when the two don't agree.

Opening the Box and Splinters go on until something else is played: they have a loop saved in the file, the way most
audio editors do, and Godot finds it by itself (*Loop Mode: Detect From WAV* in the import settings). When there is
something else to play, at night for example, they go round twice and leave room for it. The others have no loop, and
simply end. Tunes are about as loud as each other (-20 LUFS): the rest is up to the volume in the settings.
The ones of the tribes are `.ogg` because there are so many of them: as `.wav` they would be ten times as big.

They were written with `tools/TuneForge`, a small program that plays its own scores. Like the one for the models, it is
not needed by the game and leaves alone the files that exist, unless it gets `--force`. Most of its instruments come
from a soundfont that is too big to live here: without it, it says where to get one.

```bash
dotnet run -c Release --project tools/TuneForge -- --soundfont path/to/MuseScore_General.sf2 --force --only splinters
```

`--midi some/folder` also writes the scores, for any music program to open.

## Changing the sounds

Everything that is heard is something that could be on that table: wood on wood, paper, cards, water, a cup, an alarm clock, a
gramophone, a cat, and a few musicians in the corner for what happens in the match. To change a sound, put another `.wav` in its
place, under the same name: mono, as short as possible, and without silence at the beginning. `SoundManagerTest` says when something
isn't right.

- What is heard often was recorded more than once (`click_1`, `click_2`…): the game picks a take, never the same one twice in a row,
  and plays it a little higher or lower than it is. How many there are is written in `TakesOf`, in `src/Sound/SoundManager.cs`.
- Animations knock by themselves when something bounces, with `PlayKnock` and a strength. That's why a single knock hardly
  bounces: its echoes would never be on time.
- `move`, `attack`, `kill`, `train`, `card` and `page` follow what is seen: a hop lands after 0.14 seconds, a blow after 0.09, a page
  snaps down after 0.47, and a card after 0.6.
- The musicians only use D, E, G and A, which all the tunes have in common: whatever is playing, they aren't out of tune.
  Victory and defeat are free to do what they want, and lead into the tune that comes after them.

They are put together by `tools/TuneForge` too. The wood comes from the same soundfont, whose drums have a lot more in them than drums:
sticks on sticks, and mallets on hoops. What isn't wood was recorded for real, by people who gave it to everybody:
`tools/TuneForge/Recordings` says who. Computing a page or a splash is a waste of time, everybody has heard a real one. The cat is the
exception, because it wouldn't hold still: its throat is worked out in `Sounds/Cat.cs`. All of it goes through the same small room, and
whatever touches the table makes it answer.

```bash
dotnet run -c Release --project tools/TuneForge -- --sounds --soundfont path/to/MuseScore_General.sf2 --force --only knock,page
```

## The first version of the models

They were made with `tools/ModelForge`, a small program that writes standard `.glb` files. The game does not
need it, and it never touches a file that exists unless it is told to:

```bash
dotnet run --project tools/ModelForge                              # only what is missing
dotnet run --project tools/ModelForge -- --force --only units/rider  # writes the Rider again
```

`--force` also rewrites the palette, the grain and the font, and with no `--only` **every** model: whatever was
changed by hand would be lost.

### Is anything wrong with a model?

```bash
dotnet run --project tools/ModelForge -c Release -- --check                     # all of them, in a few seconds
dotnet run --project tools/ModelForge -c Release -- --check --only units/rider  # just the Rider
```

`--check` writes nothing. It reads the files as they are, also those that come out of Blender, turns every model around like somebody at
the table does, and tells what one can see from there: a hole, or a face that looks the wrong way; two paints in the same plane, which
flicker as soon as the camera moves; a part that touches nothing, or doesn't reach the ground; a spear that comes out below its stand. It
also finds what one would only see in the game: a color between two colors of the palette, a normal that makes a face black, a seam that the
wind opens, a gap in the line of ink around a piece. CI does the same, and doesn't let a broken model in.

What looks wrong and is meant to be like that is in `tools/ModelForge/Check/Pardon.cs`, one line for each, with its reason.
