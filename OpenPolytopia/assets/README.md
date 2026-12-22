# Graphics

Everything on the screen belongs to one set: wooden pieces, carved with a knife and painted by hand, on a
gaming table. Nothing is modelled in code: the game only loads the files in this folder and puts them in place.

| Folder | What is in it |
| --- | --- |
| `models/` | Every piece of the board, one `.glb` each, with `palette.png` (the paints) and `grain.png` (the brush) |
| `models/tokens/` | The little things used as icons in the interface: coin, heart, sword, book… |
| `materials/`, `shaders/` | The look: paint, water, table, and the markers that move on the board |
| `stage/` | Lights and camera of the board (`stage.tscn`) and of the portraits (`portrait.tscn`) |
| `ui/theme.tres` | Every panel, button and text style of the interface |
| `ui/icons/`, `ui/controls/`, `ui/fonts/` | Flat symbols, parts of the controls, and the carved font |

## Changing a model

Open the `.glb` in Blender (or anything that reads glTF), edit it and export it over the old file as
*glTF Binary*. Godot imports it again by itself. The name of the file is all the game knows about it, so
`units/rider.glb` is the Rider whatever is inside.

A few things to keep, so that a piece still looks like part of the set:

- One tile is one unit wide. The origin is on the ground, in the middle, and the front looks towards +Z.
- There is only one material, called `paint`: it is replaced by `materials/paint.tres` on import.
- Colors come from `palette.png`: move the UVs of a face onto the swatch you want. The two rows above the
  last one glow. The **last row** is the color of the player (or of the biome, for the ground): its second
  swatch is exactly that color, the others are its shade and its lights.
- Vertex colors are optional. RGB darkens the corners, alpha is how firm a point is when the wind blows
  (1 = still). Without them the piece is simply flatter and does not move.
- Empty objects called `socket_something` are places where the game hangs other models. Bodies have a
  `socket_head`, which gets the head of the tribe from `models/heads/`.

To repaint the whole game at once, edit `palette.png`.

## Changing the interface

Open `ui/theme.tres` in the theme editor. Styles are theme type variations (`PrimaryButton`, `Plaque`, `Modal`,
`CardName`…) and most boxes are a `CarvedBox`, a style box with uneven corners cut by a knife: its color, cut,
bevel and depth are in the inspector. The pictures of units, buildings and tokens are taken from the 3D models
while the game runs, so they follow every change by themselves.

## The first version of the models

They were made with `tools/ModelForge`, a small program that writes standard `.glb` files. The game does not
need it, and it never touches a file that exists unless it is told to:

```bash
dotnet run --project tools/ModelForge                              # only what is missing
dotnet run --project tools/ModelForge -- --force --only units/rider  # writes the Rider again
```

`--force` also rewrites the palette, the grain and the font, and with no `--only` **every** model: whatever was
changed by hand would be lost.
