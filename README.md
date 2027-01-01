<p align="center"><img src="game/assets/images/ui/logo.png" alt="The House of Mara Voss" width="360"></p>

# The House of Mara Voss

A story mystery game made in Godot 4.8 with C#. Every night Mara Voss dreams of
the house she grew up in. Look closely at its rooms, open its locks, find six
pieces of one day, and put them in order. There are five endings, no monsters
and no jump scares. It is about grief, guilt and losing someone in the family.

**Want to play?** [Player Guide.pdf](Player%20Guide.pdf) is a full walkthrough:
every answer, a map of the maze, and all five endings. It warns you before the
spoilers.

## Run it

You need:

- **Godot 4.8, .NET edition** ([download](https://godotengine.org/download/)).
  The standard edition cannot run C#.
- **.NET 10 SDK** ([download](https://dotnet.microsoft.com/download/dotnet/10.0))
- A keyboard and a mouse

```sh
git clone https://github.com/johnmarky08/the-house-of-mara-voss.git
```

1. In Godot, choose **Import** and pick `game/project.godot`. Let it finish
   importing.
2. Press **Build**, then **F5**.

From a terminal in the `game` folder: `dotnet build`, then `godot --path .`

If scripts do not load, check that Godot is the .NET edition and press
**Build** again.

### Make a Windows version

Install the 4.8 .NET export templates (**Editor → Manage Export Templates**).
Then choose **Project → Export → Windows Desktop → Export Project**, and set
the icon to `assets/images/ui/icon.png`. Share the `.exe` together with the
`data_…` folder beside it: the game needs both.

## Controls

| Key | What it does |
|---|---|
| Left click, or F | Look at, use or take a thing. Look again to see more |
| Space / Enter | Next line. Hold **Ctrl** to skip |
| Hold Tab | Show the goal |
| H | Hint. Press again for a clearer one |
| B / J | Bag / Journal |
| E, G, T, R | Mara's four powers: Echo, Anchor, Trace, Release |
| Right click | Cancel a power |
| Q | Go back |
| L | Flashlight on or off |
| Hold W | Walk down a hallway, crawl in the vent |
| Mouse + hold A | Pick a lock |
| Esc | Pause, save and load |

**In the maze:** W/S walk, A/D step sideways, ←/→ turn, ↑/↓ look up and down,
Shift runs, C crouches, Space jumps, and holding Caps Lock looks back. The
mouse aims the flashlight. The game shows these keys when you get there; hold
Tab to see them again.

## Good to know

- **Saving.** There are six slots. The autosave uses Slot 1, and can be switched
  off in Settings. Saves are in `user://saves`.
- **Memory.** Clicking on nothing in a room, or on something Mara has already seen
  all of, wears her memory down. Finishing a room gives some back.
- **Retrying.** When the memory runs out you get the Hollow Ending and can retry.
  Every retry goes back further. `GameState.Rewind.cs` decides how far.
- **Light.** In dark places Mara can only use things while there is light. The
  flashlight recharges by itself when it is off or empty.
- **Talking.** `Dialogue.ShowText` draws the wooden frame around the words. Pass
  `speaker:` to show a name on the brass plate. No name means Mara.
- **Dev Mode.** Press **Settings** five times within ten seconds to visit any
  place with a full bag. Nothing is saved there.

## Where things are

The website is in `website`; [SETUP.md](website/SETUP.md) says how to put it
online. Everything else is in `game`:

| Folder | What is in it |
|---|---|
| `scenes/world` | One scene for every room and close-up |
| `scripts/world` | What happens in each of them |
| `scripts/managers` | The run's state, saves, scenes, sound and settings |
| `scripts/ui` | Menus, bag, journal, dialogue and everything else on screen |
| `assets` | Pictures, music, sounds, fonts and shaders |
| `tools` | Python scripts that made the sounds and some pictures. The game does not use them |
| `docs` | The maze script and the first ideas (**spoilers**), and art references |

Good places to start: `GameState.cs` holds the run, its goals and its hints.
`GameUI.cs` draws the screen. `RoomExamineTracker.cs` knows what has been looked
at. `HedgeMaze.cs` and `MazeStory.cs` are the maze.

### Change a room

Open a scene in `scenes/world` (build the project once first):

- **`Background`** is the room's picture. Change its texture to change the room.
- **`Areas`** has a labelled box for each thing you can click. Move it, resize
  it or rename it. Do not change its **Area Id**, because scripts look for it.
- `hedge_maze.tscn` shows the maze from above. Drag the markers to move people
  and things, or edit **Plan** on the `Map` node to change the walls.

### Add a picture

Pictures are 1152×648 and made of 3-pixel blocks. Keep the characters the same
in all of them:

| Character | Looks |
|---|---|
| **Mara, 34** | Shoulder-length dark brown hair, plum cable-knit jumper, blue jeans, brown boots |
| **Mara, 22** | The same hair, short camel coat, plum scarf, blue jeans, a book |
| **Mara, 8** | Dark brown hair, plum knitted dress, red boots, yellow paper crown |
| **Ida, 14** | Long honey-blonde hair, yellow raincoat, navy and cream striped top |

## Made by

- John Marky Natividad ([johnmarky08](https://github.com/johnmarky08))
- Joshua Bartolome ([J0SH-ua](https://github.com/J0SH-ua))
- Nico Gabriel Domingo ([dnekooo](https://github.com/dnekooo))
- Carlos James Alanano ([cjalanano-dev](https://github.com/cjalanano-dev))

The door sound is from Kenney's *RPG sounds* (CC0).

## License

The code is under the [MIT License](LICENSE). The story, art and sound are under
[CC BY-NC 4.0](LICENSE-ASSETS.md): share and change them, credit us, and don't
sell them.
