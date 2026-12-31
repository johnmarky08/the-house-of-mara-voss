# The House of Mara Voss

A psychological point-and-click narrative in Godot 4.8 (.NET/C#). You are
not Mara Voss — you are the part of her that still knows something is wrong.
Examine the rooms of a house that misremembers itself, spend **Clarity** to see
objects as they truly are, learn four late-game **Memory Verbs**, and recover
six fragments while watching the memory **corrupt** the deeper you insist on
looking. The route runs through seven rooms, a landing flashback, Mara's
present-day apartment, the night hedge maze beyond the bridge, and an optional
way under the house. Practical things carried between rooms — hairpins, keys,
lockpicks, and a flashlight — open the way to the final memory and its endings.
Dialogue does not tell you how to play; the house is meant to be figured out.

## Installation and setup

### Required software

- **Godot Engine 4.8 .NET build** (also called the .NET or C# edition). The
  project uses `Godot.NET.Sdk/4.8.0`; the standard GDScript-only Godot build
  cannot compile or run its C# scripts. Download the matching .NET edition from
  [godotengine.org/download](https://godotengine.org/download/).
- **.NET 10 SDK** for the project's desktop target (`net10.0`). Install it from
  [dotnet.microsoft.com/download/dotnet/10.0](https://dotnet.microsoft.com/download/dotnet/10.0).
  The Godot SDK package is restored through NuGet the first time the solution
  is built, so an internet connection is needed for initial restore.
- **Git** if you are cloning the repository.
- A **keyboard and mouse**. Several locks and interactions use precise mouse
  positioning and timed clicks; a controller is not the expected input device.

A separate C# editor is optional: Godot's built-in script editor is enough for
small edits. For an external editor, use Visual Studio, Visual Studio Code with
a C# extension, or JetBrains Rider. This repository includes a VS Code build
and launch-task scaffold; if you use its launch configuration, set the
`GODOT4` environment variable to the path of your Godot **.NET** executable.

The project has no additional NuGet package references or Git submodules.
The checked-in assets are included in the repository; no separate asset pack is
needed. Use a desktop platform supported by the installed Godot .NET build and
its rendering drivers.

### Get the source

```sh
git clone https://github.com/J0SH-ua/the-house-of-mara-voss.git
cd the-house-of-mara-voss/game
```

The Godot project lives in the `game` folder, the one containing
`project.godot` and `The House of Mara Voss.sln`. This guide calls it the
project root, and every command and file path below is relative to it.

### Import and build

1. Launch the **Godot .NET** editor, not the standard Godot build.
2. In Project Manager, choose **Import**, select
   `game/project.godot`, then open the imported project. Godot imports textures,
   audio, and other resources on the first editor launch; wait for importing to
   finish.
3. Build the C# project using the editor's **Build** button. You can also build
   it from a terminal opened at the project root:

   ```sh
   dotnet --version
   dotnet restore "The House of Mara Voss.sln"
   dotnet build "The House of Mara Voss.sln" --configuration Debug
   ```

   The installed SDK should report .NET 10.x. If you prefer to build the project
   file directly, quote its name because it contains spaces:

   ```sh
   dotnet build "The House of Mara Voss.csproj" --configuration Debug
   ```

4. Return to Godot after a successful build. If scripts or resources still
   appear unresolved, use **Build** again and let the editor finish importing.

The same project can be opened from a terminal if the Godot .NET executable is
on your `PATH`:

```sh
godot --editor --path .
```

If the executable is not on `PATH`, substitute its full path. Do not launch the
standard/non-.NET executable for this C# project.

### Optional content-generation tools

These tools are only needed if you are regenerating source content; they are
not prerequisites for playing the game:

- `tools/build_hedge_art.py` requires Python 3 and Pillow:
  `python -m pip install Pillow`, then run `python tools/build_hedge_art.py`
  from the project root.
- `tools/generate_foley.py` makes the physical sounds (footsteps, doors, locks,
  water, weather, the maze) and needs numpy. `tools/build_menu_buttons.py`
  draws the main menu's words and needs Pillow.
- `tools/generate_sfx.py` makes the musical and interface sounds with Python's
  standard library and can be run with `python tools/<script>.py` from the
  project root.

Generated Godot imports/build output are local development artifacts. Do not
commit `.godot/`, `.mono/`, or other generated output folders.

## Run guide

### Start the game

- **From the editor:** select the project and press **F5** (Run Project). The
  project starts at its configured main scene, the main menu. **F6** runs only
  the currently selected scene and is primarily useful while developing.
- **From a terminal:** after building, run
  `godot --path .` with the Godot .NET executable. If it is not on `PATH`, run
  that executable by its full path and pass `--path .`.

On first launch, choose **New Game** to see the introduction and start a fresh
run. The introduction advances one still at a time with a click, Space, or
Enter. **Continue** appears after a save exists and resumes saved progress.
Use the main menu's **Settings** for audio, display, and accessibility options.

### Basic play loop

- Examine rooms and objects with the **left mouse button**; advance dialogue
  with Space/Enter or another click. The first click completes the current
  line; the next advances it.
- Check **Tab** for the current objective, **H** for progressive hints,
  **B/I** for the Bag, and **J/M** for the Journal. **Q/Backspace** steps back
  from a puzzle or returns to the previous room.
- **C** arms/releases Clarity when available. Learned Memory Verbs use **E**
  (Echo), **G** (Anchor), **T** (Trace), and **R** (Release); right-click
  cancels an armed verb or releases Clarity.
- At a lock, move the mouse to seat the pick and hold **A** or **D** to turn.
  Let go when it binds. Forcing a bound pick damages it; ordinary picks can
  break. The Dev Tools infinite-lockpicks option is for testing and prevents
  breakage while enabled.
- In the hedge maze, use **W/S** to walk, **A/D** to strafe, and the arrow
  keys to turn. The mouse aims the flashlight; **Shift** runs, **C** crouches,
  **Space** jumps, **L** toggles the flashlight, and **F** or a click uses an
  in-reach prop. **V** opens/closes the Memory tab while the maze cursor is
  hidden. See the full [Controls](#controls) table below for puzzle-specific
  inputs and the remaining shortcuts.

For a guided, room-by-room verification pass, see
[Verifying in the editor](#verifying-in-the-editor-suggested-pass). Known
limitations and items still needing runtime verification are listed in
[Known limitations](#known-limitations).

### Make a Windows version

Install the 4.8 .NET export templates (**Editor → Manage Export Templates**),
then use **Project → Export → Windows Desktop → Export Project**. Share the
`.exe` together with the `data_…` folder beside it: the game needs both. The
result is about 240 MB.

### Troubleshooting

- **Godot reports that C# support is unavailable or scripts won't load:**
  install and launch the Godot **.NET** build. The standard build cannot run
  this project. Confirm the editor is version 4.8 and that its .NET SDK
  support is available.
- **Restore/build fails or NuGet packages cannot be resolved:** verify that
  .NET 10 SDK is installed (`dotnet --list-sdks`) and that the machine can
  access NuGet. From the project root, retry
  `dotnet restore "The House of Mara Voss.sln"`, then build again.
- **The project opens with missing resources or unresolved C# scripts:** make
  sure you imported the `game` folder (the one containing `project.godot`),
  allow the initial resource import to finish, then use the editor's **Build**
  button. If needed, close the editor, run the restore/build commands above,
  and reopen the project.
- **The game does not start from the terminal:** confirm the executable on
  `PATH` is the Godot .NET build, run the command from the project root, and
  build successfully once before starting it. When Godot is not on `PATH`, use
  its full executable path with `--path .`.
- **A Python content-generation script reports a missing module:** Pillow is
  only needed for `build_hedge_art.py`; install it with
  `python -m pip install Pillow`. The other listed generation scripts use
  Python's standard library.

## Controls

| Input | Action |
| --- | --- |
| Left click | Examine / interact · advance dialogue (1st click completes the line, 2nd advances). In an active room, clicking empty air strains MEMORY (**2.0×** the old repeat-look unit; another loose click in nearly the same place is **2.3×**), and deliberately re-facing an already-faced examinable is **3.0×** |
| Right click | Release armed Clarity or cancel an armed Memory Verb (free) |
| Space / Enter | Advance dialogue. In the hedge walls, when no dialogue is showing, **Space** is Mara's jump |
| End | Skip the current dialogue sequence |
| C | Arm / release Clarity (or click the eye beside the bag, in the three rooms where it can show something). Inside the hedge walls, C belongs to her body instead: tap it to crouch, tap it again to stand |
| E / G / T / R | **Echo / Anchor / Trace / Release** when learned — hear order, hold one truth still, connect causes, or decide a completed memory. The bottom **MEMORY** tab expands/collapses the verbs and Journal in the hedge maze; press **V** to open/close it when the maze cursor is hidden; **G** is Anchor so A/D remain free for strafing |
| Mouse + hold A (at a lock) | Lockpicking, the Dying Light way her father taught her: the pick is **locked to the mouse** and follows it exactly around the top of the lock — no sliding, no mouse button. **Hold A** (or D) to turn the cylinder. How far it turns before the pick starts to shake is the whole secret; let go and the unset layer springs back. A layer turned home clicks set with the unlocked sound of a little lock and stays set; deeper layers sit narrower. The roll holds **seven picks and no gauge**: forcing a bind does hidden, lasting damage until one snaps (costing the pick, never MEMORY), and snapping all seven brings the panic choice — spend every saved Clarity on the rewind, or let MEMORY go |
| Drag with the mouse (Room 4's brass door) | The hallway keys are worked by hand: drag a carried key from the ledge at the left into a keyhole and let go. **Any hole takes any key** — a true key turns its full, easy turn, a borrowed bed only partway; the door judges only when all three stand in it, and refuses a mixed-up set until Mara works out who is in the wrong bed. Click a placed key to lift it back out |
| Click in time (Room 3's last jar) | Mum's hairpin comes out of the bag on screen and the pin itself travels the seal's rim while the one red stretch where the rubber gives keeps moving. Click the instant the hairpin crosses the red: **seven true taps**, faster each time, direction reversing after every hit — and one mistimed tap starts the seal again |
| W (in the vent) | Hold to crawl forward; release to stop exactly where Mara is |
| W/S, A/D + mouse (in the hedge walls) | **W/S** (or ↑/↓) walk forward/back at the same unhurried pace as the house's walked journeys — footfalls 0.92 s apart, as on the empty road. **A/D** strafe left/right without turning; **←/→** turn at one steady rate that stops the instant the key is released. The mouse aims Father's flashlight; **Page Up/Page Down** pitch the camera with perspective-correct walls and props. The pointer is hidden while exploring; in mouse-camera dev mode it is captured and relative motion keeps turning past the screen edges. The beam dot stays at screen centre; maze props can only be used within arm's reach (1.8 world units). **Shift** runs, **C** crouches (a tap: one press to go down and stand, one to come back up), **Space** jumps, **L** switches the torch off and on again, and **F** (or a click) uses a visible maze prop only when Mara is within arm's reach (1.8 world units) — and now the **camera goes with her body**: a crouch drops her eye, so the hedge tops lean in and the path comes up to meet her; a jump lifts her, so the whole maze falls away and settles back when she lands. **Hold Caps Lock** to look behind her — a hold, not a tap: the view turns all the way round at one calm rate and lets go and turns back; it is only her view that turns, so her body keeps its heading and she walks on the way she was going. The torch is a sprite of its own now, both hands round the cloth-bound head of it, held low in the bottom-left corner with her sleeve running off the edge, sliding left and right along the bottom as the circle of light moves - it never turns in her hands. The south opening returns to the bridge and the far north-west opening leads on |
| Page Up / Page Down (hedge maze) | Look up / down with a pitched, perspective-correct camera; Mara keeps walking along her heading |
| V (hedge maze) | Open / close the bottom MEMORY tab while the maze pointer is hidden |
| Mouse (with the torch in the Bag) | Aim Dad's flashlight in blackout rooms, the vent, the basement, the night hedge walls, and over anything Mara is holding |
| Tab | Briefly show only the current main objective in the house; in the maze also show the movement reminder. The top-right MEMORY/Clarity chip, bottom Bag, and collapsible bottom Memory tab stay visible. Tab does not reveal every hidden hotspot |
| H | Hint (progressive: nudge → names the object → rings it) |
| J / M | Memory Journal — fragments, echoes, auto-noted clues (incl. puzzle arrangements), and a free notes page kept in your save |
| B / I or the satchel icon (bottom-right) | Mara's Bag / inventory — every fragment is a visible keepsake (key, photograph, jar, frame, letter, apple), and every practical thing gets its own illustrated, selectable card below them (Mum's hairpin, the three hallway keys, Father's lockpicks and fine wrench, the flashlight, the iron cellar key, the negatives). Fragments and practical pickups alike first rise in Mara's palm, are lifted to the light with a line of hers, and only then fly visibly into the Bag; Inserted hallway keys remain pictured with their keyhole status. One keepsake can be held to the light: select the sitting-room **photograph** and choose **Look at the photograph** — mouse wheel leans closer, drag moves over the print. And **anything selected can be taken back into her hand** (**Take it in hand**): the same palm → lift-to-the-light moment, a fresh line of hers for it now (the lockpick set even counts its sound picks by touch), and a click puts it away. For the trunk's unprinted **negatives** that in-hand look *is* their use — held to the light once in any place they steady her (MEMORY eased, Clarity +1, landing as she puts them away), and the first light through them *develops* a cellar frame only the negatives kept (their father hanging the hammer inside the tool-cabinet door), without which the bridge's mending tools simply can't be found: the unprinted past is a map. In a place whose light has spoken they can still be held and looked at — looking never cost anything. Available in every room |
| Q / Backspace | Step back — leave a puzzle for its room, or return to the previous room (also the on-screen Step Back button, bottom-left). Finished rooms you step back into are **sealed** (their examinables no longer answer — exits always do, and a practical thing she walked past can always still be fetched). A fragment alone is enough to leave any room by: if the room is still keeping something practical, Mara is asked once out loud whether she would rather *look around a little more* — leaving anyway is always allowed, and anything skipped can be gone back for. There is no "return to the new room" button anymore: the bottom-right button is **Leave** only — one room onward, the room your current fragment has opened — and trips between the neighbouring rooms, forward or back, in light or in the blackout dark, are **walked** through the hallway journeys (hold **W**, click the door) — the opened three-key brass door is the one direct threshold, clicked straight through. Going back for something means walking back for it, room by room, in silence: Mara only speaks on a first forward crossing |
| Click / Space / Enter (introduction after Start) | Advance one still at a time — each post-Start introduction caption stays readable until you continue; after the still and caption have settled, the bare words **Click to continue** (no box or background) slowly fade in beneath them; Esc, End, or Skip skips it (New Game only; Continue skips it) |
| Esc / P | Pause menu (Esc first releases Clarity or a Memory Verb if armed) |
| Settings ×5 (within 10 seconds) | **Dev Mode** — press any Settings button, or the Settings panel's title button, five times consecutively. The location picker opens; every jump gives Mara all six fragments, the photograph, every practical Bag item and the negatives, all Memory Verbs/clues, full Clarity and seven lockpicks. Dev progress is throwaway and is not saved; **Exit Dev Mode — Restore Save** puts the preserved memory back exactly as it was. The same panel carries the **DEV TOOLS**: one master switch, then **Coordinates** (her position, cell, heading, the camera's, eye height and fps), **Free roam** (walk straight through the hedges), **Free camera** (the view leaves her body and flies about the maze on its own), **Flashlight always on** (the torch will not go out), **Map overlay** (a plan of the maze in the corner), **Camera follows the mouse**, **Light circle follows the mouse**, a **Light circle size** slider, a separate **Flashlight hand size** slider and a dev-only **Mouse sensitivity** slider |

## Systems (what lives where)

| System | File | Notes |
| --- | --- | --- |
| Input actions | `scripts/managers/InputSetup.cs` + `project.godot [input]` | Declared in the project file; any missing action is re-created at runtime. |
| Settings | `scripts/managers/Settings.cs` | `user://settings.cfg` — volumes, text speed, auto-advance, fullscreen, reduce-motion, corruption intensity, and first-time HUD-tour progress. Fullscreen uses the current display mode while the game canvas remains fixed at 1152×648 and uniformly scales to fit while preserving the 16:9 canvas; it does not change the monitor resolution. |
| Developer mode | `scripts/ui/GameUI.cs`, `scripts/managers/GameState.cs`, `scripts/managers/SceneManager.cs` | Press Settings five times within ten seconds (the main-menu/pause button or the open Settings panel's title). Entering snapshots the preserved save in memory and suppresses every later `SaveGame`; finished rooms also stop sealing. The picker can open every standalone world location/close-up, walked journey and the lockpick rewind directly — bypassing neighbouring-room journey substitution — and each jump rebuilds a throwaway full loadout: all fragments, photograph, practical items and negatives, verbs/clues, full Clarity and seven picks, without marking the destination's own puzzle solved. **Exit Dev Mode — Restore Save** rewrites and reloads the snapshot; endings shown while testing are not recorded. The panel's **DEV TOOLS** section holds the developer switches themselves: a master switch and, behind it, **Coordinates** (a live readout of her position, cell, heading, the camera's own position, eye height and fps), **Free roam** (noclip — she walks straight through the hedges), **Free camera** (the view detaches from her body and flies: W/S forward and back, A/D to strafe, ←/→ to turn, mouse wheel to rise above the hedge tops), **Flashlight always on** (the torch will not go out), **Map overlay** (a plan of the maze with her on it and the camera beside her), **Camera follows the mouse** (moving the mouse horizontally turns the view, and vertically looks up/down instead of Page Up/Page Down), **Light circle follows the mouse** (switch it off and the circle of light stays where it is instead of riding the cursor), a **Light circle size** slider (0.5×–3×: changes only the light circle in the maze, dark rooms, basement, vent and held-item view), a separate **Flashlight hand size** slider (0.55×–2.2×), and **Dev mouse sensitivity** (0.25×–3×, with 1× matching the current default mouse-turn response). Sensitivity is a temporary dev-tool multiplier for testing; it does not add or change a setting in the main game. These values live on the `GameState` autoload, are never saved, and the tools are switched off when Dev Mode is left. |
| Audio | `scripts/managers/AudioManager.cs` | Autoload. Creates Music/SFX/Ambience buses at runtime if no bus layout exists; crossfading music, polyphonic SFX pool, looping room tone, corruption heartbeat + music detune/muffle. Rooms 1–6 each have a distinct seamless generated loop (`assets/audio/music/room_1.wav` … `room_6.wav`); Room 7 keeps the finale track. The score is mixed **beneath the place itself**: room/place ambience sits in front, ordinary room music is well under it, and puzzle/under-house music is quieter still. Journeys remain music- and ambience-free, but dialogue blips/advances are audible again alongside the footsteps. |
| SFX pack | `assets/audio/sfx/*.wav`, `tools/generate_sfx.py`, `tools/generate_foley.py` | Synthesised WAV assets. The physical ones (footsteps, wood, metal, paper, glass, water, weather, the maze) are modelled in `generate_foley.py`; the musical and interface ones are in `generate_sfx.py`, tuned to the score: spectral analysis puts the menu track in **F minor** (~359 Hz centroid, ~65 BPM), so the pack is voiced as felt piano / worn music box in F minor, corruption as warped tape. The under-house batch adds close dry lockpick ticks/snaps, a heavy flashlight switch, duct-crawl metal/cloth, and a dripping basement loop. Regenerate with `python3 tools/generate_sfx.py`; drop-in replace any file to art-direct it. |
| Hedge art pack | `assets/images/hedge/*.png`, `assets/images/hands/flashlight.png`, `tools/build_hedge_art.py` | The hedge maze's painted world: night sky, grass, box-hedge wall, hedge base and stone tiles, plus the separate **hands holding a torch** sprite (both hands round the cloth-bound head of it), all cut from the same source paintings as the rest of the house's art. It also draws the **things in the maze** — a garden lamp on a post, a wheelbarrow, a watering can and a spare battery (`assets/images/hedge/props/`) — in the house's own chunky pixel grammar (same block size, small fixed palette, black outline, the way the fragments in `assets/images/fragments/` are drawn), since there is no painted reference for them; the battery is also laid out on the 512×512 card the Bag shows its things on (`assets/images/items/spare_battery.png`). The tool chroma-keys the magenta ground, chunks everything to the same pixel block, quantises the palette, and lays the tiles out mirrored 2×2 so they repeat forever without a seam; it also measures and prints the sprite's grip and ember so the maze can hold the torch in her hands and aim the light from it. Regenerate with `python3 tools/build_hedge_art.py` (needs Pillow); the originals stay in `assets/images/hedge/source/`. |
| Run state & saves | `scripts/managers/GameState.cs` | `user://mara_voss_save.json` (save v2) — carried/exactly placed fragments, examine progress, corruption (including the fractional remainder from 2.3× loose clicks), clarity, learned verbs and use counts, story flags/practical items, journal echoes/clues/notes, completed rooms and stats. Autosaves on scene change / fragment / room completion. `Globals.cs` remains the raw field store older scenes read directly. Endings already found persist across runs in settings. Older saves silently backfill only contradictions away (a key already turned in its lock implies Mara holds its story), never un-earned items — a skipped key is simply still lying where she left it, and the room it locks will remind her. A save that already walked past Room 5 before the house learned to go dark wakes to find the backup power already on, so the blackout never strands a returning Mara behind her own garden. |
| Clarity: Recollection | `GameState.CanRecollect/PerformRecollection`, `Hotspots.RefreshPersistent` | With ≥3 charges and a nearly-known room (≥60% examined, max 5), **Remember it all** is offered — as a gold HUD button below the top-right status chip, and again (retried until a free moment) when Clarity is armed: spend **all** charges in a custom in-game panel to reveal every remaining examinable in its true Clarify form, one by one, and ring it in clarity-blue until faced (the same ring animation as authored hint pulses). The next room starts with (revealed + 1) Clarity. Spending down to zero is spending the last charge: in an unfinished room the 15-second collapse begins the moment the revealing ends (the count holds while input is blocked, dialogue shows, or a panel is open) — finishing the lock in time is the price of remembering everything at once, and the panel now warns of it. Rings and the carry persist in the save. Rooms 5–6 deliberately exclude Recollection because their authored Memory Verb puzzles should not be bypassed. |
| Corruption | `GameState` tiers + `assets/shaders/corruption.gdshader` | Looking carelessly adds corruption: a loose click on non-interactable room air costs **2.0×**, another loose click in nearly the same place within 1.4 s costs **2.3×** (carried fractionally until a whole MEMORY point falls), and a deliberate repeat look at an already-faced examinable costs **3.0×**. Examining past an object's first layer also corrodes. Tiers (Intact/Strained/Fractured/Shattered) drive the screen shader, dialogue text glitches, heartbeat and music decay. Clarity reveals also relieve corruption (−2). If corruption empties the MEMORY meter, the memory **shatters**: the room tears apart on screen, glass cracks spread across the screen in sync with crack/shatter sounds, and the bad ending (The Hollow Ending) plays, with a choice to gather the pieces (resume at 13 corruption) or let it go (menu). |
| Clarity | `scripts/ui/ClaritySystem.cs` | Arm free, spend on reveal, cancel free, +1 charge per completed room (max 5). Spending the **last** charge in an unfinished TileMap room triggers the collapse (below). |
| Clarity collapse | `GameState.TickCollapse`, `GameUI` collapse overlay, `assets/audio/music/collapse.wav` | At 0 Clarity the house takes the room back: a visible **15-second** blood-red count with warning text, drowning red tint, spreading screen cracks, the corruption shader closing to full, tick/crack/whisper SFX and a tense generated F-minor bed (15 s seamless loop). Corruption seeps +1 every 3 s; solving the room's lock / recovering its fragment / regaining a charge rescues it; expiry forces the shatter (Hollow Ending). The count only drains while the player can act — never while paused, reading dialogue, or behind a panel. Fleeing the room ends it at +2 corruption. |
| Dialogue | `scripts/ui/Dialogue.cs` | Click-to-advance typewriter with blips; `ShowText` API unchanged for existing call sites; calls serialise; every line is logged to the journal. |
| HUD / menus | `scripts/ui/GameUI.cs` | Autoload `CanvasLayer`, everything built in code: objective, clarity pips, integrity meter, fragment counter, icon-only Bag toggle, the **Remember it all** button, Memory Verb bar, toasts, pause, settings, journal, corruption + collapse overlays, Hollow shatter sequence, and the authored Waking / Kept House ending presentation. **How to Play is visual**: each page leads with the game's own art/UI — the kitchen, the cracking MEMORY meter, the Clarity eye + pips + red 0:15 count, verb key chips, the bag, and the six fragment keepsakes — with two or three caption lines underneath. Floating HUD chips are translucent so the room stays visible under them; modal panels stay solid. The MEMORY meter stops being polite near the end: below ~30% it glows and pulses red and warns once per approach that the memory is about to shatter. All authored cursor art is capped to cursor size (48 px) in `CursorHelper`, loaded from file so VRAM-compressed imports can't silently keep their native 300 px. All confirmations (New Game over a save, the first-run “would you like to be shown how remembering works?” tutorial question) use the game's own styled card — never the engine default dialog. The tutorial is **asked about**, once, when Room 1 is reached; either answer is remembered. The main-menu window now has animated rain, Mara coffee steams, and each menu button's hover/click area is tightened to its resting label rather than the whole menu column. The main menu's **Full Story** and **About** are bound as an old journal — worn leather cover, parchment pages with the corresponding scene/room picture pasted in, flipped a page at a time (Earlier/Later buttons or the arrow keys) instead of scrolled; Full Story's pages are rewritten room-for-room to match the finished game, About keeps its document, paginated. |
| Memory Verbs | `scripts/ui/MemoryVerbSystem.cs`, `GameState` | Four earned interaction modes with hotkeys and a collapsible bottom-bar tab: **Echo** (sound/order), **Anchor** (stabilise one truth), **Trace** (connect caused moments), and **Release** (resolve the assembled memory). Arming one disarms Clarity and vice versa; right-click/Esc cancels free. The **MEMORY** title is the bar's own collapse/expand handle; it starts collapsed and folds away whenever a verb is armed, leaving only a slim tab (which still names the held verb) so floor-level things — the Room 5 photographs above all — stay clickable. |
| Final act | `scripts/world/final_act/MemoryRoomBase.cs`, `room4/Room4Puzzle.cs`, `room5/Room5Final.cs`, `room5/ApartmentNow.cs`, `room6/Room6Final.cs`, `room6/BridgeRepair.cs`, `room6/HedgeMaze.cs`, `room7/Room7Final.cs` | Room 4's hallway sentence and its brass door — opened by three physical keys carried from the first three fragment rooms, each **dragged by hand** from Mara's ledge into a keyhole — any hole takes any key (a true key turns fully, a borrowed bed only partway and stands crooked), the door judges only when all three stand in it, and a mixed-up set just refuses until she lifts keys back out and re-reads the plates — Room 5's anchored lamp/apology, Room 6's traced last afternoon, and Room 7's six-fragment lived-order finale. Two more locations deepen the road: the **Apartment, Now** (through Room 5's rain window once it holds still — unopened mail, a silent phone, the chair in the corner) the **bridge on the empty road** — broken in this memory the way it broke her in life, uncrossable until mended with her father's hammer and nails in a timed-strike repair over October water (glanced blows put her within the water's reach — the third fall stops being a catch and becomes the plunge itself: tip, splash, screen-break, and the shatter that follows) — and what waits beyond that bridge: on her first crossing, the sky visibly drains to night while her exhausted mind starts to tilt; she sits down for one second and wakes through the familiar fought-open eyelids inside towering **box-hedge walls**, her father's Bagged flashlight her only useful light. This first version is the explorable place itself — a dark, chunky first-person maze of green corridors, stone pillars, a dry fountain and topiary silhouettes, and now a **painted** one: the night sky, the grass underfoot, the box-hedge walls and the stonework are all projected from tiles made out of the same pixel art as the rest of the house (`assets/images/hedge/`, built by `tools/build_hedge_art.py`), so the maze looks like the garden it is pretending to be. The torchlight on those tiles falls in flat bands of light and shade, the way the rest of the house is painted, so the whole thing reads as a flat painted game and not a smooth rendered one. She walks with **W/S**, strafes with **A/D**, and turns with **←/→** at a steady no-drift rate, and lights it with the same mouse-aimed flashlight circle as the vent and basement — carried in a sprite of its own now, both hands round the cloth-bound head of the torch (`assets/images/hands/flashlight.png`), held low in the bottom-left corner with her sleeve running off the edge, sliding left and right along the bottom as she points but never turning in her hands, with only a faint white ray between the ember and the circle of light. **Shift** runs, **C** crouches (a tap, not a hold), **Space** jumps, **L** puts the torch out and brings it back, **F** uses the things in the maze (a garden lamp she can switch on and off — and a lit lamp is a light of its own, throwing a warm pool on the wet leaves and keeping the torch's dark out of its patch of garden — a wheelbarrow and a watering can to look at, and a spare battery she can pick up and put in her bag; the hedges hide whatever stands behind them, so a lamp round a corner shows only the shoulder of itself), and the **camera goes with her body** — a crouch drops her eye so the hedges lean in and the path comes up to meet her, a jump lifts her so the maze falls away and settles back on landing. **Caps Lock is a hold, not a tap**: keep it down and the view turns all the way round at one calm rate, let it go and it comes back. The southern break returns to the bridge; the northern one stays grown over until she has met everyone inside (see **The hedge maze** below). Room 5's wardrobe is entered, not cut away from: after its lines, Mara crosses the floor with audible soft steps while the whole room zooms into the garden showing between the coats. Room 7's frames are **not numbered or graded** — the house answers only once, when all six stand together. A true Release then fades to white into a first-person **truth replay** of that day — Mara arrives in the garden ("Where... am I?" … "Wai—"), cannot be heard, and watches it whole: the morning Ida left home, the promise at four, the waiting on the swing, her own ordinary lateness, the walk home, the bridge over the Harren canal where the rotten railing gave, and 4:47. A quiet room-2 piano now carries the telling itself, threaded under garden air, room tone and gathering rain; Ida's shoes cross the stone bridge, the old railing breaks, the water takes the fall — and at the death shot the music itself turns, opening into the finale's heavier theme as Mara is left alone with 4:47. It then offers the choice — and before any talking, the memory's price lands: a migraine collects all at once and Mara passes out. Choosing to wake, she comes to through the same fought-open eyelids that first lifted on her childhood ceiling, under open sky where a ceiling used to answer (*…sky. Not a ceiling.*), looks around the goldening garden with only her eyes, finds Ida leaning over her — upside down, the way faces are to someone on the ground (*Ida? Is— is that you?*) — and standing up at last turns her sister the right way round. Choosing the house, those eyelids open instead on a dark sky full of rain (`endings/kept_rain_sky.png`); she looks left to more rain, branches and nobody, then right to where Ida is standing in it — she hauls herself up and calls her to stay exactly there (the rain stays under everything she says next). Only then the first-person conversation with Ida (three expression stills per branch, crossfaded as she listens/speaks): letting go fades through light into the Waking ending, which stays on the dawn itself — no final portrait (`ending_release.wav`, minor but relieved); keeping the house cuts to black into the Kept House ending and Mara curled in her corner (`ending_kept.wav`). The Hollow ending is unchanged. |
| Cross-room practical chain | `prologue/BedroomPrologue.cs` (nightstand), `room1/Puzzle/Room1Puzzle.cs` + `BrassKey1.cs`, `room2/Puzzle/Photo1Reward.cs` + `DifferenceInvestigation.cs` + `SittingRoomDetails.cs`, `room2/table/TableExamine1.cs`, `room3/jars/JarsExamine1.cs` + `JarCloseup.cs`, `room4/Room4.cs` + `Room4Puzzle.cs`; leaving policy in `GameState.TryGetLeavePrompt` + `SceneManager` + `GameUI.BeginLeavePrompt` | Ordinary things carried between places — but none of them is a hard gate on leaving. **A fragment alone opens every door onward** — and collecting one never carries her anywhere by itself: the top-right button becomes **Leave for …**, and leaving is a click she makes. If a room still keeps something practical, that click is where Mara asks *herself* — once per room, in her own voice ("Am I sure I'm ready to leave?") — and answers out loud either way ("Okay. Let's do this. I can go back anyway… I hope." / "Okay. Let me get ready first."), and may always leave anyway. Anything skipped stays fetchable (sealed rooms make one exception for it), and the later puzzle that wanted it, tried barehanded, *plays the attempt* instead of refusing: the last jar strains, a crack runs the glass, and Mara stops herself cold remembering her mother opening these "with just a hairpin". Each key has its own small keeping-place: Mum's bent **hairpin** sleeps in the **bedroom nightstand's little drawer** in the very first room — clicking the nightstand now opens a close-up of the drawer itself: click the knob, answer her own question out loud (*Open it. / Not yet.*), and take the pin from inside by its own click (decline and it simply keeps sleeping; taken, it is *gone* from the drawer — and every other keeping-place likewise empties when its thing enters the Bag), fetchable later — the kitchen's Step Back now returns to the bedroom for exactly that); the **copper bridge key** lies beside the brass fragment key in the kitchen drawer; the **little door key** is taped behind the sitting-room **photograph** — which she turns over in her hands, the flip itself visible (faces first, a held breath, edge-on with a paper sound to the room kept on the back), to find it carries a second photograph (the sitting room as it was, zoomable, thereafter kept in the Bag to study) under her father's pencil, *for when you remember it right*: she carries it back into the real sitting room, where the wind takes the fire in front of her — unnamed, the way it happens in life — whooshes a second time and takes the rest of the light straight to black, and the relit room is the room from the photo with something off (clock at 4:47, red book moved, letter vanished, cup tipped) — remembered hard enough to bring the migraine on, and **crumbling for 35 seconds while she names what's wrong** — the migraine felt, not reported (a cry, strobing light gone **red and flickering at the edges of her vision**, then breathing it down while the camera breathes with her), and the *screen's own glass* cracking segment by segment as the shaking runs, light stuttering and walls glitching sideways — every wrong guess makes the breaking itself run *faster*, and run out of time and the memory breaks outright; hold it right and the steadied room sets the key down **on the little table beside the globe, where the letter used to live**, to be picked up by hand; the **circle key** sleeps under Ida's name tape inside the last jar, whose close-up shows one cold edge of it glinting under the folded paper (Mara points it out herself before ever trying the seal) and begins with her taking Mum's hairpin visibly *out of her bag* — the bag itself on screen at her hip, flap opening, the pin rising clear of it and is worked by tapping true as the hairpin itself — lying along the seal *as its needle*, no separate line — crosses the red give in the seal (seven taps, reversing, faster, one miss restarts); and Father's proper lockpick roll waits under the blank keys in Room 4's hall drawer. Room 5's desk is a fallback source for the set or, when Mara already carries it, the finer tension wrench. Each pickup uses the same visible palm → lift-to-light → into-the-Bag beat as a fragment and becomes an illustrated Bag card. |
| The blackout & under the house | `room5/Room5Final.cs` (the blackout beats), `BlackoutOverlay.cs`, `room1/KitchenCabinet.cs`, `room5/LockpickPuzzle.cs`, `transitions/LockpickRewindJourney.cs`, `VentCrawl.cs`, `Basement.cs`, `room5/BreakerBox.cs`; `scenes/world/kitchen_cabinet.tscn`, `lockpick_puzzle.tscn`, `lockpick_rewind.tscn`, `vent_crawl.tscn`, `basement.tscn`, `breaker_box.tscn` | The moment the apology letters are Mara's *and* her father's tools are back in her hands, the still lamp visibly stutters and dies — only once every letter and tool is properly in the bag, so the flicker is watched with both eyes (Mara startles — "WAH—!" — then talks herself calm), Room 5 itself goes cold-tinted with its lampshade painted dead, the garden stops showing through the coats, and Rooms 1–5 stand dark under a code-drawn blackout (HUD and dialogue stay lit). What follows is childhood procedure: scaring-each-other games in the pitch dark remembered whole, then the walk back through the black rooms to a **kitchen cabinet the house never showed her on the way in**, where his big torch waits (her own apartment torch is years dead — his batteries, in this house, never were). Torch in hand she goes looking for the basement door and finds she cannot picture it — the migraine is the memory refusing — until the light falls on the low vent: the house's other mouth. The reusable lockpick close-up is played the Dying Light way (mouse seats the pick, hold A to turn, travel-before-shake tells closeness, every set layer clicks unlocked) through the vent's three layers or the trunk's five — and the picks **break** the Dying Light way: seven in the roll and **no durability gauge anywhere** — forcing a binding pick does hidden, permanent damage (worse the farther it binds from the sweet spot), told only by the worsening tremble, the thinning sound and Mara own warnings, until the steel snaps (each snap with its own line and sound of steel going; only once **three picks or fewer remain** does panic join the mechanical strain — the dialogue bubble shaking harder from there, a red flinch and view-shake across the lock, tearing strips in her vision, and one more hairline crack that *stays* in the glass under a quickening red pulse; the pick is lost, but **MEMORY does not move**), and breaking all seven starts the full panic — shaking view, closing red edges and spreading cracks — with **ten seconds to choose first**: spend *every saved Clarity charge* on a rewind she *watches happen* — the room draining to black-and-white, tape-tear strobing, cracks un-walking the glass, the cylinder unturning, the roll mending pick by pick, her own recent lines reversing past her too fast to hold — and then the house itself runs backwards around her, place by place, still in black-and-white: from the trunk, back across the basement and up the duct as the far grille settles square in its frame; from the vent latch, straight into Room 5; then the hallway and the walked legs themselves reversed, through the kept room and the sitting room, all the way to the kitchen and the flashlight cabinet, with no memory of the attempt (*"Huh. Feels like I've done this before? — Nevermind. I need to open the vent."*). The places keep the rewind, too: the duct is shut and un-entered again (the latch, the silent crawl and all three kicks must be faced again — the one exception to its usual straight-through mercy), the basement's investigated things stand un-investigated, and a breaker she had already thrown is un-thrown, the blackout back around the house until she sets and throws it again. Let go, or let the seconds run out, and MEMORY empties all at once as she falls to be gathered; gathering the pieces wakes her in the lock's own room — Room 5 for the vent latch, the basement for the trunk — never inside the spent close-up, and either mercy returns the roll whole, which is what saving Clarity is for. The whole trek is walked, both ways, in the dark: the hallway journeys themselves lose their light (94% silhouettes on the way to the kitchen, the torch's mouse-following beam on the way back, the "Hold W to walk" prompt staying lit like the rest of the HUD), and no button carries her farther than one room. The duct crawl (darker now, two falloff passes; no wind down there — water finding its way drop by drop close to her ears, and below, the same dripping over the basement's hush) advances only while **W** is held, in silence the whole way down — she does not speak in the duct at all, only when she reaches the far grille — the beam following the mouse with no button at all, the far grille an **unlit** steel square seated exactly in the painting's duct mouth (the art's far end and its floor-glow darkened cold to match: no light waits down there), riding the same zoom from thumbnail to boot-sized. Latched from the other side, it is **kicked** off its frame: three timed kicks as a breathing ring meets a gold ring that sits narrower every kick (one bad kick and the frame springs back square — the sequence restarts from the first), each landing with its own boot-on-sheet-metal clang. Outside a Clarity rewind, a grille already kicked off once never asks the performance again — and once she has been down there, the vent is simply a way: an ordinary repeat entry takes her straight to the basement, no crawl at all. Below, the basement keeps its old optional treasures (the trunk's straight-on negatives, the garden-wall iron key to his little cabinet — which keeps his **hammer and bridge nails**, the very tools the empty road will want — hanging inside the cabinet's door, a fact only the developed negatives know) and one new errand: the **breaker box**, set by the pencil card inside its door — *three thumps, for the rooms that get up in the morning* — before the big handle gives October back to the wardrobe. Practical pickups are visibly held before they fly into illustrated Bag cards. In the blackout — and below the house, where the basement, duct and breaker box remain flashlight-dark even after backup power returns above — Mara other hand gets no free light: the torch must actually be in the Bag first, and then the player moves the mouse to aim the scene's actual circular beam over her palm and the thing in it — no separate hand-light effect; point the circle away and they fall back to cold silhouettes; clues/objectives/hints walk the whole chain without handing over its answers. |
| Flashback: the Landing | `scripts/world/room4/FlashbackLanding.cs`, `scenes/world/flashback_landing.tscn` | A story location inside Room 4's mirror (look twice). The evening Ida didn't come home, in held-breath blue: the last photograph, the wall light their mother left burning, and the carpet runner where Mara still counts the remembered eleven seconds of Ida sliding past in her socks. No puzzle — the gradual-reveal keystone between the hallway sentence and Rooms 5–7, whose monologues continue it. Writes “The landing, that evening” to Notes & Clues. Room 4 also gained its missing examinables: mirror, the locksmith's drawer of blank keys, and the two turned frames (Pic 11/12). |
| Room journeys | `scripts/world/transitions/RoomJourney.cs`, `scenes/world/journey_to_*.tscn` | The walks hang on *departure*, never on collection itself — and they are Mara's own feet now: every journey moves only while **W is held** (footsteps, camera and all; let go and she stops mid-hall, mid-thought), and *neighbouring rooms are walked every time, in both directions* — the way back for a forgotten thing is a real reverse walk down the same hall, not a blink. Whatever she leaves by (the Leave button, Step Back, a door, an arrow), `SceneManager` substitutes the journey for that leg; the seen flags reserve spoken lines for first forward crossings and shorten later roads. First completion of Rooms 1–3 travels three visibly different first-person routes: **straight** to Room 2, **left at the bent runner** to Room 3, and **right at the photographs** to Room 4, each ending on its painted door for the player to click open. The first walks run slower — 7.8 s straight, 8.7 s left, 8.7 s right, and 12.0 s on the empty road — so the thresholds feel farther away; repeat walks are capped at 4.2 s. Only when Mara first walks forward through a door does she talk to herself — casual, confused, piecing the last room together and wondering at the next — sometimes at fuller length with one extra route-specific thought, sometimes with only a threshold sentence. Every repeat walk and every walk back toward an older room is silent. The journeys have **no background music or ambience**: the previous room's score and loop fade away, leaving Mara footsteps on the surface actually painted under her and the ordinary dialogue sounds when she speaks — soft carpet-runner thuds with a trace of board in the three hallways, and looser dirt, grit and dry leaves on the empty road. Before every first-arrival door (or the road's far bank), Mara **always** stops, takes the just-recovered fragment in her palm, and wonders what carrying it can possibly be for. Only the migraine is random: when it strikes, the room it came from flickers through — colour split, closing red edge and camera jolts — until she shakes it off; when it does not, she gives the fragment one calm, steadying thought and lowers her hand. Room 6 keeps its distinct, longer empty-road walk — which ends at the bridge until it is mended and Mara has survived her first crossing into the night hedge walls; after that waking, the same road can carry her across and back into them. Repeat and return journeys stay shortened, silent, and never get the migraine. The bedroom door still opens impossibly into the kitchen; Room 4's three-key brass door is a direct threshold once unlocked (no hallway walk in either direction, and the hallway click keeps working even after Room 4 has sealed); and Room 5 keeps its wardrobe/garden passage. |
| Room arrivals | `scripts/ui/GameUI.cs`, `assets/shaders/corruption.gdshader` | Mara now has one short first-person threshold monologue the first time she enters each later room and side place (the sitting room, Ida's room, the hall/landing, the split bedroom, her apartment, the garden, and the last room), before that room's own authored lesson. The hedge walls keep their own waking lines inside the movement scene rather than borrowing this threshold system. Once per run, in one **randomly chosen main room other than the kitchen**, the room flickers black-and-white for a blink — seven hard changes in 0.445 s — and every still-unfaced exploration point rings itself; colour is back before Mara asks what that was, turning the flashback into a found clue rather than an instruction. The chosen room is saved with the run, and Reduce Motion softens the flicker to a 0.35 s held monochrome fade. |
| Hotspots | `scripts/ui/Hotspots.cs` | Pulsing rings drawn with `_Draw`; authored hint moments, level-3 hint pulse, Recollection, and examine click ripple. Tab only shows the current objective. |

## Design rules implemented

- **Looking has a cost, and clicking carelessly costs more.** A first look
  is free. In an active room, a loose click on empty air costs 2.0× the old
  repeat-look unit; another loose click in nearly the same place costs
  2.3×; deliberately facing an already-faced examinable again costs 3.0×.
  Deeper layers also corrode the memory until text glitches, the score
  sours and you hear a heartbeat. Dialogue, panels, HUD furniture, sealed
  rooms, journeys/cutscenes and puzzle thresholds do not punish clicks.
- **Clarity is an economy.** Spend it to see truly *and* to steady the
  memory; earn it back by finishing rooms. Spend the last of it too early
  and the house gives you fifteen seconds to finish the room anyway.
- **Clues never spell the answer.** Journal cards, objectives and all
  three hint tiers point at where the truth is kept and how to read it;
  combinations and words are only ever *read off the things themselves*
  (a stopped clock, a letter's last line). Padlock **Unlock** buttons are
  always visible and always pressable — a wrong code rattles, says so,
  and sends you to the Journal (J) instead of hiding the way forward.
- **The story is told in order, slowly.** A plain-spoken intro cutscene;
  the house's kindnesses noticed one by one; Room 4's mirror opening onto
  the landing flashback; Mara monologues at Rooms 5–7's thresholds;
  suspicion aimed where it belongs — at a memory that edits, lovingly.
- **Nothing fails silently.** Locked drawers explain themselves with
  progress (`3/7`), wrong padlock words rattle and clear, empty Clarity
  tells you how to recover it.
- **Everything read can be re-read** in the Memory Journal (J), including
  lines from examine layers that free themselves.
- **Inventory is global.** The old inventory icons were duplicated inside
  Rooms 1–3 only; Mara's Bag (B/I) is part of the persistent HUD and works
  in every room, distinguishing fragments still carried from ones returned
  and picturing practical things — tools, keys and lights — whose uses may
  be rooms away from where they were found.
- **Collection is idempotent.** Shards go through
  `GameState.CollectShard` (this fixed a double-fired brass-key handler
  and an arrow that granted the shard for free).
- **Later rooms change the verb, not just the lock.** Echo teaches order,
  Anchor teaches stillness, Trace teaches causality, and Release asks what
  a whole memory is for.
- **Dialogue does not teach.** Story lines name what wakes (Echo, Anchor,
  Trace, Release) and how it felt — never which key to press or what to
  click next. How things work lives in the visual How to Play, the Journal's
  “way of remembering” cards, and the H hints: places the player chooses
  to consult. Puzzle feedback stays in the fiction (a rising note, a line
  that breaks, a key turning in the hole it traveled rooms to find).
- **Finished rooms rest.** Step back into a room whose work is done and
  nothing in it is interactable anymore — but the way back to where you
  were is the way you came: walked, one hallway journey at a time.
- **Five endings remember the player.** Memory shatter gives the Hollow
  Ending. Room 7 depends on how many fragments were lost in the hedge maze:
  none offers **Waking** or **The Kept House**; one to three offers **The
  Unfinished Morning** or **The Kept House**; four or more gives **The House
  Keeps Her**, with no choice. Found endings persist between New Games.

## Verifying in the editor (suggested pass)

1. Open the project (Godot 4.8 .NET). First import will process the new
   WAVs, generated room/ending art and the shader — watch for import errors.
2. Build the C# solution; fix anything the compiler flags (this pass was
   written and syntax-checked outside Godot).
3. Play: launch intro (click to skip) → menu music + Settings button → Start. On the menu, check that rain moves inside both window panes, steam rises from the coffee, and buttons only hover/click when the pointer is directly over the visible resting label.
4. Pressing Start/New Game plays the original memory introduction first: each still and caption should remain on screen until you click (Space/Enter also work); the image and caption appear first, then the plain words **Click to continue** — no border or background — slowly fade in centered beneath the caption; only Esc/End/Skip should bypass the rest. Only after that introduction does Mara wake in her childhood bedroom — first-person, blinking up at a ceiling crack she knows by heart. This is the live tutorial: try the door early (it refuses and names what still waits), examine all five things (bed, window, nightstand — where Mum's bent hairpin should rise in Mara's palm and then be clicked into the Bag — her own childhood drawing, wardrobe), then take the door and land straight in the kitchen with no hallway in between. She reacts to that wrongness before Room 1 asks the usual tutorial question. Room 1: after the longer How to Play cards, click through the three HUD callouts in order: Tab points to the current objective, a gold rectangle/line points to the collapsible bottom MEMORY tab (V also opens/closes it in the maze), then a final callout points to the bottom-right Bag and its B shortcut. Each click advances; the final click dismisses the tour. The same three callouts play the first time the hedge maze is entered. Confirm Tab reveals only the current objective (not every hidden clue); press H three times; arm Clarity (C), right-click to release, then clarify the toast; press B and confirm the hairpin has its own illustrated card under “Things Mara's hands carry”; over-examine to hear corruption rise.
5. Padlock: dials tick; Esc backs out; **Unlock** is visible from the start — press it with a wrong code first (rattle + “check your Journal”), then dial `71483` → Unlock → drawer opens, with **two** things visibly lying in it, each with its own click and palm/showcase/Bag beat: the **brass key** (fragment) and the smaller **copper bridge key** beside it (the hairpin is back in the bedroom nightstand drawer where it belongs — if you skipped it in the tutorial, Step Back from the kitchen now returns to the bedroom, and the sealed room still answers at the nightstand). Try the naughty route once: take only the brass key — taking it should **not** move you; instead the top-right button becomes **Leave for the sitting room →**. Click Leave and Mara should ask *herself* out loud whether she is ready (eyebrow: MARA, TO HERSELF — only this once for this room); choose **I'm ready — go** and she answers herself ("Okay. Let's do this. I can go back anyway… I hope.") before walking **straight** down the hallway regardless (the copper key must still be fetchable later by stepping back, the sealed-room exception); try **Not yet** once too ("Okay. Let me get ready first."), and confirm she never asks a second time on later exits. With both keys bagged, Leave should likewise walk her **straight** down the hallway, a little more slowly than before (tapping the brass key again now only re-reads its line — fragments open doors; they don't walk through them). Open the satchel and confirm separate cards for the fragment and bridge key. The kitchen music and room tone should fade out on the journey, leaving alternating soft steps on the carpet runner (listen for the faint boards underneath) and the ordinary dialogue blips if she speaks; the later empty-road journey swaps those steps for dirt/grit-and-leaf steps. The first walk should feel slow — about eight seconds before the fragment pause. Mara may add one extra thought while walking, and she should **always** stop before the door with the key in her palm and wonder what it is for; only sometimes, by a saved random roll, does that inspection flicker back through the kitchen as a migraine she shakes off — on calm runs she steadies the key with one quiet line instead. Entering Room 2 should give her a short sitting-room monologue. In exactly one randomly chosen non-kitchen main room in the run, that first entry first flickers black-and-white for well under a second with every unfaced exploration point ringed; colour should already be back while she asks what that was. (Physics picking is switched on in GameManager — SubViewports default it off, which kills `_InputEvent` targets like the key/arrows.) Stepping back to the kitchen afterwards shows the cabinet still open.
6. Type a wrong 4-letter word and press **Unlock** (typing alone is never judged): rattle + Journal pointer; `HOME` opens. Clicking the face-down photograph grants fragment 1 — then turns over **in her hands, the flip itself visible** (faces first, a held breath, edge-on with a paper sound to the room on its back): the back is a second photograph (the sitting room as it was) that she holds to the light (**zoom with the wheel, drag to look**; afterwards it lives in the Bag under **Look at the photograph**). Putting it away sends her back into the real sitting room — curtains stir, the text itself says **WHOOSH**, then you *hear* it: pale streaks tear across the room, the speech bubble shivers in the gust, the animated flames are the first thing to go (nobody narrates it — the fire is simply out), a held breath, a **second whoosh**, and straight to black — then the fire relights on the *wrong* room, the migraine arrives with the realization (red, flickering at the edges of the screen), and the room starts crumbling (hard shake, dust, cracks, light stuttering and glitching sideways, red timer bar, 35 seconds, the screen's glass cracking as it runs). Name the clock run to 4:47, the red book in the other chair, the vanished letter and the tipped cup before the room goes; bag/photo checks pause the crumbling, and every wrong guess makes the breaking itself run faster (feel the countdown lean), and letting the timer empty should break the memory into the ordinary shatter (gather the pieces and she wakes in the sitting room itself; retry by looking at the photograph from her Bag (B) right there — and the drawer, checked again, should stand empty where the print lay: taken is taken). Solving it dies and relights the fire and lands her back in the real sitting room with the **little door key waiting on the little table beside the globe** (where the letter used to live) — click the key itself — ("Wait a minute. This was not here earlier.") — for its palm/showcase/Bag beat — and the **Leave** button (top right) should now stand open — clicking it at last plays the slower **left-turn** hallway journey, even though the fragment was collected long before. (There is no drawer photograph to click again, either — it is in her Bag, and the drawer keeps nothing where it lay. That is the point.) To see the collapse: in Room 1 or 2, spend Clarity down to 0 before finishing — warning card + red 15-count + tension music; open the lock in time to be rescued, or let it expire into the shatter. Check the count holds while dialogue/journal are open. The rooms breathe a little, too — steam off both cups on the kitchen table (only while each cup's first layer shows — turn one over, empty it, or clarify it and the steam is gone, as the tile art itself insists), the sitting-room fire lit, rain crossing two windows, moths worrying at Room 5's lamp, leaves coming down and a branch swaying in the garden, dust in the light — small three-frame motions everywhere they belong, all on a canvas layer under the speech bubble (held still by Reduce Motion), with sound to match (procedural rain in Room 5 and the Apartment, fire crackle in Room 2, garden wind, bridge and hedge-wall crickets), crossfaded per scene and mixed in front of a deliberately quieter background score. And every recovered fragment **and practical pickup** is now picked up in first person — resting in Mara's palm as her hand rises into frame, then lifted large with one line of hers — and the house waits for it: a doorway asked for too soon is quietly held (deferred, not blocked on) until a click sends that fragment or thing flying into the bag, and only then does the next room load. Mara talks to herself in short asides after examines throughout the game (her examine lines in Rooms 4–6, the Apartment and the landing are in her own first-person voice now, worded a little plainer). With ≥3 charges in a mostly-examined room, the gold **Remember it all** button should appear below the status chip. Leave → slower **left-turn** hallway journey (Mara always pauses to inspect the photograph; whether it turns migraine is random, as are any extra walking thoughts) → click the door into Room 3 → the last jar explicitly uses Mum's hairpin under its seal and gives
   the third fragment plus the **circle key** (again, two bagging beats), followed by the slower **right-turn** journey — again, the jar is always checked, but the migraine may or may not strike — before Room 4, as **Echo** wakes (named once, in-story; its card is in
   Journal → Notes & Clues, and How to Play shows the verb chips). Room 4:
   ordinary photo hover only shows labels; arm **Echo (E)** and drift
   Pic 1→10 to hear the sentence and recover the hallway fragment.
   In Room 4, also: open the hall drawer — under the blank keys, Father's lockpick roll should be visibly bagged — click the two dead-end
   frames Pic 11/12 (turned frames), and click the mirror twice — the second
   look steps into the **landing flashback**; face its three looks, then leave
   by the far end of the hall (or Q).
7. The Room 4 door close-up: ordinary clicks examine the plates. Click each
   keyhole to put its carried physical key in by hand — copper bridge key
   left, little door key centre, circle key right, in any order — and
   confirm each key remains visibly standing in its hole. All three keys
   alone still should not open it before the hallway sentence is whole;
   with both conditions met, click the door itself to go through.
   Room 5: the Memory tab should arrive **collapsed** to a slim handle left of the photograph scatter (click **MEMORY +** to expand Echo/Anchor, **MEMORY −** to fold it away again; arming a verb folds it for you); use the collapsible Memory tab and confirm the authored memory rings sit on **each painted photograph** in the scatter in front of the desk — not on the empty floor to the right — and that each photograph is directly clickable, then inspect things and watch them: everything examined starts
   **shifting** between its childhood and adult selves (each individual floor photograph shifts in place), except the lamp, which never changes — and which will not be touched (examined or Anchored) until every shifting thing has been faced: reach for it early and Mara stops her own hand, out loud. Once all of them are faced, touch it and Mara notices herself that it's the only thing in the room that isn't weird (she never says what to do about it). **Anchor (G)** the lamp (the
   shifting stops), open the desk drawer for the apology; click the rain
   window again to step into the **Apartment, Now**, face its three looks,
   and leave by the entry door. With the letters in hand, the wardrobe's
   inside — past the coats and the raincoat — has become the garden; click
   it and, after Mara lines, she should cross toward it with soft steps
   while the room zooms into the wardrobe before Room 6 loads. Room 6: face each stop, then **Trace (T)** basket →
   swing → gate → road; leave through the gate and walk the empty road until the distant house resolves, pause while Mara always inspects the apple — sometimes through the garden's migraine flicker, sometimes with only a calm line — then click the far bank — and be stopped, first time, at the **bridge on the empty road**: broken planks over dark water, and bare hands refused (she names her father's tool cabinet herself). Fetch the iron cellar key (loose garden-wall stone), go under the house for his **hammer & nails**, come back and drive six nails (two true strikes each, only as the glint crosses the gold; glanced blows put her within the water's reach, +MEMORY strain each — and the **third fall** should stop being a catch: plank tips, world plunges, splash, screen-break into the full shatter, gathering her back at the near bank with nailed planks persisting). Cross the mended bridge. The first crossing should not cut straight onward: the sky should visibly drain to night over several seconds, Mara should get dizzy because her mind is exhausted, sit down meaning only to rest for a second, and pass out. She should wake through the same fought-open eyelids as the first room — at night, inside towering square-cut **box-hedge walls**, with no idea where the road went — then click on Father's flashlight and start exploring. Test the new body properly: **W/S** should walk slowly — about the pace of the hallway/road journeys, footfalls roughly 0.92 s apart — without passing through any hedge, pillar, fountain or topiary; **A/D** should strafe left/right and **←/→** should turn at one steady rate, stopping the moment the key is released; moving the mouse should never turn the view, only aim the flashlight circle (the same circle and chunky dark as the vent/basement). Mara's hands should hold the torch bottom-left — the torch-in-hands sprite, sitting on the bottom edge with her sleeve running off the corner, swaying with her steps and sliding left and right as she points, but never turning in her hands; the light between the ember and the circle should be only a faint, transparent white ray. **Shift** runs; **C** (tapped) should drop her into a slower crouch **and take the camera with it**, and tapped again should stand her back up (the hedge tops lean in, less ground shows, and Clarity must not toggle); **Space** should lift and land her, and the camera with her (the maze falls away and settles back, and never during dialogue); **Caps Lock held down** should turn her view behind her at one calm rate and let it come back when the key is released. **L** should switch the torch off and on again (the circle of light goes, the torch stays in her hands, and the maze falls back to moonlight), and the circle of light should hold nothing but its own clean ring and chunky dark inside it — no warm rings drawn in the middle of it. **F** (or a click) should use whatever she is looking at, in the maze and in the house alike: the garden lamp should switch on and light the wet leaves, the wheelbarrow and the watering can should each give a line of hers, and the spare battery should go into her bag like any other practical thing (and make the torch's circle reach further). **F** is the house's hand everywhere, not just in the maze: the things she examines, the little door key on its table, the drawer and the table and the jars, the photograph, the padlock, the kitchen cabinet, the jar's lid and the tape and the little key, the differences in the two photographs, the breaker box's switches, the mirror and the drawer and the turned frames and the brass door in the hallway, Room 7's fragments on the floor, and the bridge's ways out (the hammering still wants the mouse, since it is a matter of where the hammer falls). One key, one reach, everywhere. **A/D** must strafe, ←/→ turn, and **G** must arm Anchor so A stays free for movement; E/G/T/R should arm the Memory Verbs even in the maze. the bottom MEMORY tab should expand to show learned verbs and Journal; V should open/close it when the maze pointer is hidden; Tab should briefly reveal only the main objective and movement reminder. Far-away props should not highlight or respond; trying one should ask Mara to move closer. The opening immediately south of the waking place should take her physically back to the bridge, and crossing again should enter the walls without replaying the pass-out. Explore the dark corridors by torchlight, using pillars/fountain/topiary shapes as landmarks; the far north-western opening should continue to Room 7, whose Step Back should place her just inside that same northern break. Step back into any
   finished room en route: it should be sealed quiet — and getting back
   means walking: Step Back and Leave each move exactly one room, each
   ordinary neighbouring leg a silent hallway walk. The already-opened
   three-key brass door is the exception: click it in the hall and go
   straight through, with no walk replayed.

   **The blackout (after Room 5's letters, before the garden):** the
   moment the desk drawer gives up both the letters (fragment 4) and the
   tissue-wrapped **fine tension wrench** (or the full lockpick set as a
   fallback for a Mara who missed the hall drawer) — and only once those
   held moments have finished and everything is actually in the bag —
   the lamp should flicker and die in plain view, the wardrobe should go back to coats (clicking it,
   the lamp, or the vent in the dark should produce blackout beats, not
   the garden), and Rooms 1–5 should stand under a drawn blackout with
   hushed room tone. Step back through the dark houses to the kitchen:
   its drawer area should now offer a **cabinet under the counter** that
   was never there on the way in — open it by feel and take **Father's
   flashlight** (the Apartment's own cupboard torch should prove years
   dead). While the torch is still in Mara's hand, her palm and the
   torch should remain cold silhouettes — no beam should light her
   hand until the second click has put it in the Bag. Once it is in
   the Bag, taking it — or the negatives or hammer below — back into
   her hand in the dark should put the beam under the mouse: aim it
   away and her hand should fall back to a silhouette; sweep it back
   over the held thing, then lift to the showcase, and it should stay
   where the mouse leaves it. Try that again down in the basement
   after the breaker has been thrown: the rooms above may be powered,
   but her hand and the held thing should still sit in basement dark,
   lit only where the mouse puts the Bagged torch's beam. Back in Room 5
   the torchlight beat should end on the **Low
   Vent** under the desk. Pick its latch Dying-Light style: the pick
   should sit exactly where the mouse points (never slippery), **hold
   A** should turn the cylinder until it shakes at a distance that tells
   you how close you are, releasing should spring the unset layer back,
   every set layer should click unlocked, and forcing a bind should do hidden, lasting damage — **no gauge**, only a worsening tremble and a thinning sound — until a pick snaps (its own line and sound of steel going; the red flinch and view-shake, shaking dialogue bubble, tearing strips and standing hairline cracks should stay away while 4–7 picks remain, then arrive at **3 or fewer picks left** and worsen from there — and the MEMORY meter should **not move**); break all seven and the full ten-second panic should start with MEMORY still untouched, leaving the choice first — spending her Clarity should play the rewind backwards in plain sight — grey strobing, cracks un-walking, the roll mending pick by pick, her own words reversing overhead — and then the house itself should run backwards place by place in black-and-white (from this latch: Room 5, the hallway, the walked legs reversed through the kept room and sitting room, the kitchen) before the déjà-vu landing at the cabinet. On another run through the seven, choose **Let MEMORY go** or let the seconds expire: only then should the meter empty in one instant step into the shatter. Gather the pieces and she should wake back in Room 5 with all seven picks restored, able to choose the latch again — never stranded in the spent lockpicking close-up. Getting *back* should be walked in silence, one dark room at a
   time; in Room 4's sealed hallway the already-opened brass door
   should still answer its click and take her straight into Room 5.
   Hold **W** to crawl (releasing stops her dead), beam following the
   mouse through a darker duct with water dripping somewhere close (no whooshing air), the far grille dark steel seated square in the duct's painted mouth the whole way down, and at
   the far grille — latched from the other side — land **three timed
   kicks** (Space/click as the breathing ring meets a gold ring that
   sits narrower each kick; misses only glance, and each landed kick
   should sound like a boot on sheet metal) to break into the
   **Basement**, where water drips somewhere in the dark. Sweep the beam over furnace, preserves and toy crate;
   pick the trunk's harder five-layer lock for the negatives (MEMORY
   eased, Clarity +1) if you like — then the wall **breaker box**: set
   his pencilled pattern (three thumps; rooms that get up in the
   morning — kettle/radio/toast, the way through, Mum's chair and the
   fire) and throw. Asking for four-plus rooms should pop a fuse and
   reset the switches; a wrong three should sag with a muttered,
   escalating reminder. When it takes, Room 5's lamp and garden should
   be back and greeting her. The trunk-side rewind is worth one
   separate pass: keep at least one Clarity saved, examine all three
   basement things, throw the breaker, then — with the trunk still
   unpicked — deliberately snap all seven picks at it and spend the
   Clarity. The backwards run should begin under the house (the
   breaker lamps cooling, the investigate rings closing), reverse
   up the duct as the far grille settles square, then cross Room 5,
   Room 4 and the walked legs/rooms in reverse to the kitchen
   cabinet. Walking back, the blackout should be restored, the
   Room 5 latch should need picking again, the duct should demand
   the full first silent crawl and all three kicks rather than the
   straight-through repeat route, the basement should read 0/3 and
   replay its first investigations, and the breaker should stand
   un-thrown, needing his pattern set and thrown again. Later, Room 6's loose garden-wall stone
   still hides the iron cellar key — the basement cabinet now gives his
   **hammer & nails** (its own palm beat and Bag card) instead of any
   battery. The skip-routes deserve one pass each: try the last jar
   without the hairpin (strain, crack, "just a hairpin" — and she now
   names the nightstand drawer), fetch the hairpin and work the seal by
   **tapping true seven times** as the line crosses the red (one miss
   restarts it), leave Room 2's key on the table and go on without it
   (the hallway door should later remind her), and drag the hallway
   keys into *wrong* beds on purpose: they should all go in and turn
   partway, the finished door should refuse with her "maybe I mixed
   them up", and clicking a placed key should lift it back out. Also: in the Bag, **Take it in hand** should lift anything selected back into Mara's palm with a fresh line of hers (try the lockpicks after breaking one — she counts what's left by touch); take the trunk's negatives in hand that way to **hold them to the light** — as she puts them away MEMORY should ease and Clarity tick up, once per place (the button then reads as that light having spoken, and she can still hold and look);
   damage MEMORY down near empty somewhere safe and watch the meter
   glow red and warn once; and hover anything anywhere — the hand
   cursor should be hand-sized now, not head-sized.
8. Room 7: choose exact fragments from the bottom tray and place/reclaim
   freely — no numerals, no per-piece grading; the house answers only when
   all six stand together. The tray (like the Bag and the Journal list)
   shows the fragments **jumbled** — a per-run shuffle saved with the run,
   never the lived order — so the order has to come from remembering. In lived order, arm **Release (R)** and click
   the assembled memory: the screen fades to white into the first-person replay of that day — Mara recognizes the garden, calls to a sister who can't hear her, and watches the whole of it, morning to bridge. A quiet piano should carry the telling itself, under garden air, rooms and gathering rain; listen for Ida's wet steps on the stone bridge, then the wooden railing snapping and water closing over the fall — the music itself should **turn** on the death shot, opening into the finale's heavier theme — then the choice.
   **Let Mara wake** → the price lands as a migraine and she passes
   out; the first room's fought-open eyelids then lift on open sky,
   she looks around the garden, finds Ida leaning over her, and
   stands into the warm first-person conversation
   (listening/speaking/smiling), before a fade through light to the
   Waking ending, which stays on the dawn itself — no final portrait.
   **Keep the house** → the same migraine, pass-out and eyelids, but
   they open on a dark rainy sky; she looks left to nobody, then
   right to Ida, stands and calls her to stay there, and only then
   the same conversation gone gloomy (Ida turns away), a cut to
   black, the Kept House ending, and Mara curled in her corner last. The title card records the ending and clears only that run's save.
   With one to three fragments lost, leave their frames empty and put the
   rest around the gaps; "Let Mara wake" is then **The Unfinished Morning**.
   With four or more lost, the room plays **The House Keeps Her** by itself.
9. Esc → pause: save, journal, settings sliders (volumes should respond
   live), quit to menu → **Continue** appears and resumes the room.
10. Dev Mode: from the main menu or pause menu, press **Settings** five
	times within ten seconds (the open panel's Settings title counts).
    The location picker should open. Jump straight to **Hedge Maze —
    Movement**: Mara should start exploring immediately with the
    flashlight, all practical items/fragments/verbs, full Clarity and
    seven picks. Esc → **Dev Locations**, then jump to a few other
    floors/close-ups; each should load directly rather than being
    replaced by a neighbouring-room walk. Make some progress, then use
    **Exit Dev Mode — Restore Save**: the game should return to the
    exact preserved scene/state from before Dev Mode, with none of
    the dev jumps or pickups written into Continue. The **DEV TOOLS**
    section above the location list should switch them on and off:
    with **Dev tools** on, **Coordinates** shows her position, cell
	and heading (and the camera's own), **Free roam** lets her walk
	through the hedges, **Free camera** detaches the view and flies
	it (W/S, A/D, ←/→, mouse wheel), **Flashlight always on** keeps
	the torch lit, and **Map overlay** draws a plan of the maze.
	Leaving Dev Mode should switch the tools off again.

## The hedge maze

The approved script is `docs/MAZE_SCRIPT.md`. **It spoils the story.**

Four versions of Mara are stuck in the maze. Each is faced with one way of
remembering, and answers are picked by mouse or with the number keys:

| Who | Where | Way | What wins |
|---|---|---|---|
| Guilt | Dead end, east | Echo (E) | Pick what Ida really said. All three lines are heard earlier: at the kitchen clock, in the last jar, at the garden gate |
| Regret | Walking a loop, west | Trace (T) | Pick what really happened, not the kinder version. A wrong stone starts the walk again |
| Sadness | The clearing in the middle | Anchor (G) | Pick nothing for 40 seconds. The first time Mara gives up, Sadness only moves |
| Anger | On the way north | Release (R) | Say the uncomfortable truth |

- Two wrong answers and she takes a fragment. Each can take two at most.
- Lost fragments come back by facing her again and winning, or by looking where
  the child hid them: the lamp, the wheelbarrow or the watering can. The child
  is met at the lamp and gives the clue.
- After all four, win or lose, the child waits in the north and asks one last
  question. Then the way out opens. Anything still lost is lost for good once
  Mara enters the last room, and the game asks before she goes.
- With nothing lost, the child gives Mara a tiny paper crown.

| File | What it does |
|---|---|
| `scripts/world/maze/MazeStory.cs` | The people, the words, losing and finding |
| `scripts/world/maze/MazeMap.cs`, `MazeMarker.cs` | The plan and where everyone stands, shown in the editor |
| `scripts/ui/ChoicePanel.cs` | The question-and-answers panel |
| `scripts/world/room6/HedgeMaze.cs` | Walking, light and drawing |

## Editing rooms in Godot

Open any scene in `scenes/world` and you will see the room itself. (Build the
C# project once first, so the area outlines can draw.)

- **`Background`** is the room's picture. Give it a different texture and the
  game uses that one. The room's script paints it with its own lighting, so
  the node hides itself when the game runs.
- **`Areas`** holds one labelled box per clickable or drawn thing
  (`RoomArea`). Move it, change its **Size**, or give it a **Display Name**,
  and the game follows. Do not change an **Area Id**: scripts find areas by it.
  If one is deleted, the room falls back to its built-in position.
- Rooms 1 to 4 use ordinary tile layers and nodes. In the hallway walks and the
  lockpick rewind, the background is a preview only.
- `hedge_maze.tscn` shows the maze from above. Drag a marker to move a person or
  a thing (keep it on a path square), or edit **Plan** on the `Map` node to
  change the walls. The letters are explained in `MazeMap.cs`.
- In `vent_crawl.tscn`, the hand with the flashlight is a preview. The game
  draws the real one.

The code for this is in `scripts/world/shared`.

## Who the characters are

Keep these the same in every new picture:

| Character | Looks |
|---|---|
| **Mara, 34** | Shoulder-length dark brown hair, plum cable-knit jumper, blue jeans, brown boots |
| **Mara, 22** | The same hair, camel coat, plum scarf, a book |
| **Mara, 8** | Dark brown hair, plum knitted dress, red wellington boots, yellow paper crown |
| **Ida, 14** | Long honey-blonde hair, yellow hooded raincoat, navy and cream striped top |

Where the pictures are, under `assets/images`:

| Folder | What is in it |
|---|---|
| `rooms` | The full picture of every place |
| `objects` | The things in rooms 1 to 4, drawn as tiles |
| `closeups` | Jars, locks, drawers, switches, the bridge's parts |
| `characters` | Cut-outs of Mara and the others in the maze |
| `journeys`, `truth`, `endings` | The walks, the last day, the five endings |
| `items`, `fragments`, `hands` | What Mara carries and holds |
| `ambient` | Rain, steam, flames, leaves and other small loops |
| `hedge` | The maze's walls, sky, ground and props |
| `ui` | Cursors, bag, speech bubble, menu words |

Music is in `assets/audio/music`, sounds in `assets/audio/sfx`.

Pictures are 1152×648, made of 3-pixel blocks. Rooms 1 to 4 follow the same rule;
only small writing (notes, jar names) and the hallway portraits are finer.

## Known limitations

- The collapse countdown is runtime-only (not saved): quitting mid-count
  and continuing resumes at 0 Clarity without the timer. Reloading is mercy.
- This final-act/under-house pass was written and statically/syntax
  checked outside Godot. A local Godot .NET build and full playthrough
  remain necessary; in particular, confirm the generated Room 5/6 and
  basement/vent/lockpick art aligns with the coded hotspot rectangles at
  1152×648, and that the mouse-seated / hold-A lockpick, the dragged hallway
  keys (any hole takes any key now; the door judges the set), the
  seven-tap hairpin jar, the crumbling-room timer, the W-held vent
  crawl and its three-kick grille, the bridge's timed nails and the
  hedge walls' walk/turn/run/crouch/jump/look-behind movement and
  mouse-aimed torch all feel fair on a real mouse and keyboard — the
  crouch and jump now take the camera with them, crouch is a tap
  rather than a hold, L puts the torch out and brings it back, F uses
  the things in the maze, Caps
  Lock is a hold rather than a tap, and the painted
  hedge/sky/grass/stone tiles line up with the walls they are
  projected onto.
- Dev Mode location jumps deliberately rebuild a fresh throwaway
  run state each time (with the full Bag), so local examine/puzzle
  progress from an earlier dev jump is not carried into the next
  one. That reset is what makes each floor independently testable;
  the preserved normal save remains untouched underneath it.
- All sounds are synthesised. A real recording can replace any file: keep its
  name and roughly its loudness.
