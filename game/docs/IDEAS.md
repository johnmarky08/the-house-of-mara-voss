## Mara Voss — remaining work and progression plan

This is a **planning list**, not a code change. The recent chest and flashlight work is already merged; it still needs an in-game test pass.

### 1. Make the game’s goals clear

- **Main story goal:** recover and assemble Mara’s six memory fragments, uncover what happened at the bridge, and decide whether she will wake and move forward or keep the house and its memories.
- **Maze goal:** explore the connected hedge paths, confront the emotions embodied there, secure fragments, and find a way back out.
- Make the current short-term objective clear in the Journal and HUD without giving away puzzle solutions.
- Explain the distinction between a fragment being **carried**, **lost**, **recovered**, and **safely outside the maze**.

### 2. Add Mara’s emotional maze progression

- Keep the maze peaceful, natural, and subtly mysterious at night; use landmarks and winding, connected routes to guide exploration rather than heavy fog or horror.
- Introduce four entities representing **guilt, regret, sadness, and anger**. Each should have its own encounter and a way to face that emotion—more like a personal confrontation or choice than a conventional boss fight.
- Make losing non-lethal: Mara does not die, but an entity can take one or more fragments from her.
- Winning an encounter should let her reclaim or earn additional fragments.
- Track each fragment’s state through the maze and the ending. Decide whether these encounters affect the existing six fragments or add a separate set of maze fragments.

### 3. Add the child who represents Mara’s lost happiness

- Introduce a whimsical, playful child who feels distinct from the emotion entities—not another enemy.
- Use games, exploration, and lighthearted exchanges to suggest the happiness Mara lost and her difficulty forgiving herself.
- Let the child’s scenes deepen as Mara progresses, without turning the child into an exposition device.
- Connect the child to Mara’s self-forgiveness arc and the ending choice.

### 4. Define the maze endings from fragment recovery

Assuming the existing six fragments are the ending threshold:

| Fragments not safely recovered | Ending result |
|---|---|
| None—all six are carried safely out | Good ending is available; Mara forgives herself and moves on. |
| 1–3 | The good ending still plays, but Mara cannot forgive herself yet. Treat this as a more unresolved, bittersweet version. |
| 4 or more | Bad ending. |

The rules should be made explicit in the game’s state tracking and tested at the exact boundaries. Also decide how the maze’s fragment outcome combines with the existing final choice. The current documentation and final-room code should be reconciled on how many endings there are and what each one means.

### 5. Make the dialogue more natural and human

- Do a dialogue pass across the game, especially in the new maze: favor subtext, grounded reactions, short pauses, and imperfect speech over explanations of what an emotion “means.”
- Give guilt, regret, sadness, anger, and the child distinct voices and responses.
- Add contextual lines for winning, losing fragments, returning to an encounter, and reaching the maze exit.
- Reduce repeated lines and ensure Mara’s dialogue changes when she is tired, carrying fewer fragments, or has already faced an entity.
- Keep the child’s voice playful and warm while letting the emotional meaning emerge gradually.

### 6. Existing fixes and testing still needed

The repository’s README calls out these remaining items:

- Fix visual examine layers that can reappear after Continue, even though the tracker still blocks them.
- Decide how the Clarity-collapse countdown should behave if the player quits and resumes mid-countdown.
- Save Mara’s maze position and facing during Continue; currently, Continue can return her to an entrance.
- Add the planned puzzles and entity encounters to the maze, which is currently described as puzzle-free.
- Replace placeholder procedural sound effects with recorded or finished audio.
- Run a full Godot/.NET build and playthrough to check input, dialogue, puzzle flow, assets, and ending transitions.

### 7. Runtime-test the recently merged work

- Verify the transparent, overgrown chest sprites and the new close-up looking into the opened chest.
- Confirm the chest lock presents only one layer and that normal picks break while Dev Tools’ infinite-lockpicks option prevents it.
- Check the flashlight charge bars across full, low, empty, spare-cell, and infinite states.

No files were changed for this list.