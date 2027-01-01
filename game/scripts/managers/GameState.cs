using System;
using System.Collections.Generic;
using Godot;
using Godot.Collections;

/// <summary>
/// Run state + persistence (autoload).
/// Globals remains the raw field store the original scenes read/write;
/// GameState is the *logic* layer over it: corruption tiers,
/// idempotent shard collection, the Memory Journal, objectives,
/// hints, stats and saves.
/// UI (GameUI) and audio react to this class's events — game code just calls
/// the service methods (AddCorruption, CollectShard, …).
/// </summary>
public partial class GameState : Node
{
    public static GameState Instance { get; private set; }

    // ------------------------------------------------------------------ events
    public event Action<int, CorruptionTier> CorruptionChanged;
    public event Action ShardsChanged;
    public event Action ObjectiveChanged;
    public event Action<string> ToastRequested;
    public event Action Saved;
    public event Action VerbsChanged;
    public event Action StoryFlagsChanged;
    public event Action DeveloperModeChanged;

    // ---------------------------------------------------------------- constants
    public const int MaxShards = 6;

    /// <summary>CORRUPTION_COUNT at which each tier begins (index = tier).</summary>
    private static readonly int[] TierThresholds = [0, 5, 11, 18];

    /// <summary>Corruption at which the MEMORY meter is empty (Corruption01 = 1).</summary>
    public static int ShatterThreshold => TierThresholds[^1] + 6;

    // Click discipline is now part of the memory economy. The old repeat-
    // examine cost was one corruption point; these are the requested
    // multipliers against that unit. The 2.3 cost is carried fractionally
    // so it really averages 2.3 instead of silently rounding every click.
    public const float NonInteractableClickPenalty = 2.0f;
    public const float RepeatedNonInteractableClickPenalty = 2.3f;
    public const float RepeatExaminePenalty = 3.0f;
    private float _clickCorruptionDebt;
    private string _lastLooseClickScene = string.Empty;
    private Vector2 _lastLooseClickPosition;
    private ulong _lastLooseClickMsec;

    /// <summary>Fired once when the memory shatters. GameUI plays the bad ending.</summary>
    public event Action MemoryShattered;
    private bool _shattered;


    private static readonly string[] TierNames = ["Intact", "Strained", "Fractured", "Shattered"];

    public static readonly string[] ShardTitles =
    [
        "The Brass Key",
        "The Photograph",
        "The Preserved Names",
        "The Hallway Sentence",
        "The Unsent Apology",
        "The Last Afternoon",
    ];

    /// <summary>Canonical journal text for every fragment. Collectors may
    /// pass richer in-scene wording; backfills for older Part 1 saves use
    /// these defaults so no recovered fragment is ever wordless.</summary>
    public static readonly string[] DefaultShardFragments =
    [
        "Every morning started here. Ida was always up first, always loud, always herself. You could set your clock by her. You only notice that kind of thing once it is gone.",
        "Ida loved falling asleep in that chair while someone else was in the room. Someone breathing. Someone turning a page.",
        "Ida kept spiders in jars and gave them names so she would not be scared of them. After she was gone, Mara kept the jars. It was easier than saying goodbye.",
        "\"She would have loved to see how far you've come.\" Mum said it in the hallway, years later, to a daughter who had never forgiven herself.",
        "Every October, Mara wrote a letter to say sorry. She never sent one. There was nobody left to read it.",
        "That afternoon, Ida waited by the apple trees. When nobody came, she started walking. The swing was still moving when Mara got there. The gate was open, and the road was empty.",
    ];

    /// <summary>Scene path (file name) → tracker room name.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> SceneToRoom = new()
    {
        ["bedroom_prologue.tscn"] = "Bedroom",
        ["journey_to_room_2.tscn"] = "Room1",
        ["journey_to_room_3.tscn"] = "Room2",
        ["journey_to_room_4.tscn"] = "Room3",
        ["journey_to_hedge_maze.tscn"] = "Room6",
        ["room_1.tscn"] = "Room1",
        ["room_1_puzzle.tscn"] = "Room1",
        ["kitchen_cabinet.tscn"] = "Room1",
        ["room_2.tscn"] = "Room2",
        ["room_2_puzzle.tscn"] = "Room2",
        ["difference_investigation.tscn"] = "Room2",
        ["room_3.tscn"] = "Room3",
        ["jar_closeup.tscn"] = "Room3",
        ["room_4.tscn"] = "Room4",
        ["flashback_landing.tscn"] = "Room4",
        ["Room_4_puzzle.tscn"] = "Room4",
        ["room_5.tscn"] = "Room5",
        ["apartment_now.tscn"] = "Room5",
        ["lockpick_puzzle.tscn"] = "Room5",
        ["vent_crawl.tscn"] = "Room5",
        ["basement.tscn"] = "Room5",
        ["breaker_box.tscn"] = "Room5",
        ["room_6.tscn"] = "Room6",
        ["bridge_repair.tscn"] = "Room6",
        ["hedge_maze.tscn"] = "Room6",
        ["room_7.tscn"] = "Room7",
    };

    /// <summary>Tracker object name → player-facing phrase for hints/journal.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> PrettyObjectNames = new()
    {
        ["BreakerBox"] = "the breaker box",
        ["Window"] = "the window",
        ["Cup2"] = "the right cup",
        ["Toast"] = "the toast",
        ["Note"] = "the note",
        ["Clock"] = "the clock",
        ["Calendar"] = "the calendar",
        ["Drawing"] = "the drawing",
        ["Bookshelf"] = "the bookshelf",
        ["Phone"] = "the phone",
        ["RightChair"] = "the brown chair",
        ["LeftChair"] = "the green chair",
        ["Painting"] = "the drawing",
        ["Globe"] = "the globe",
        ["Letter"] = "the letter",
        ["Bag"] = "the bag",
        ["Bed"] = "the bed",
        ["Mirror"] = "the mirror",
        ["HallDrawer"] = "the hall table",
        ["Photographs"] = "the photographs",
        ["RainWindow"] = "the rainy window",
        ["Lamp"] = "the bedside lamp",
        ["AlarmClock"] = "the alarm clock",
        ["Desk"] = "the writing desk",
        ["RotaryPhone"] = "the rotary phone",
        ["Wardrobe"] = "the wardrobe",
        ["FloorPhotographs"] = "the photographs on the floor",
        ["AppleBasket"] = "the apple basket",
        ["Swing"] = "the swing",
        ["BrokenGate"] = "the garden gate",
        ["EmptyRoad"] = "the empty road",
        ["Mirror"] = "the mirror",
        ["HallDrawer"] = "the hall table",
        ["TurnedFrames"] = "the two turned frames",
        ["LastPhotograph"] = "the last photograph",
        ["WallLight"] = "the wall light",
        ["CarpetRunner"] = "the carpet",
        ["UnopenedMail"] = "the unopened mail",
        ["SilentPhone"] = "the silent phone",
        ["CornerChair"] = "the chair in the corner",
        ["LitWindow"] = "the lit window",
        ["PorchSteps"] = "the porch steps",
        ["GardenPath"] = "the garden path",
        ["Furnace"] = "the cold furnace",
        ["PreserveShelves"] = "the shelves of jars",
        ["ToyCrate"] = "the toy crate",
        ["LockedTrunk"] = "the locked trunk",
        ["ToolCabinet"] = "the tool cabinet",
        ["VentDuct"] = "the vent",
    };

    // -------------------------------------------------------------------- state
    /// <summary>Journal fragment bodies, per shard index ("" = not remembered).</summary>
    public string[] ShardFragments { get; } = ["", "", "", "", "", ""];

    /// <summary>Shard index placed in each Room 7 slot, -1 = empty.</summary>
    public int[] PlacedShardBySlot { get; } = [-1, -1, -1, -1, -1, -1];

    /// <summary>Display position → shard index for the Bag, the Journal's
    /// fragment list and Room 7's tray. Mara carries the fragments jumbled:
    /// where a piece happens to sit in her bag says nothing about where it
    /// belongs in her life, so the last room cannot be solved by reading
    /// left to right. Shuffled once per run (never the lived order itself),
    /// saved with the run, and re-shuffled on New Game.</summary>
    private int[] _fragmentDisplayOrder;

    public int[] FragmentDisplayOrder => EnsureFragmentDisplayOrder();

    private int[] EnsureFragmentDisplayOrder()
    {
        if (!IsValidDisplayOrder(_fragmentDisplayOrder))
            _fragmentDisplayOrder = ShuffledDisplayOrder();
        return _fragmentDisplayOrder;
    }

    private static bool IsValidDisplayOrder(int[] order)
    {
        if (order == null || order.Length != MaxShards)
            return false;
        var seen = new bool[MaxShards];
        bool identity = true;
        for (int i = 0; i < MaxShards; i++)
        {
            int shard = order[i];
            if (shard < 0 || shard >= MaxShards || seen[shard])
                return false;
            seen[shard] = true;
            if (shard != i)
                identity = false;
        }
        return !identity;
    }

    private static int[] ShuffledDisplayOrder()
    {
        var order = new int[MaxShards];
        var rng = new Random();
        do
        {
            for (int i = 0; i < MaxShards; i++)
                order[i] = i;
            for (int i = MaxShards - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        } while (!IsValidDisplayOrder(order));
        return order;
    }

    /// <summary>Recent dialogue lines (the journal's "Echoes"). Oldest first.</summary>
    public List<string> EchoLog { get; } = new();

    private readonly HashSet<string> _roomsCompleted = new();
    private readonly HashSet<MemoryVerb> _unlockedVerbs = new();
    private readonly HashSet<string> _storyFlags = new();

    // How long a full charge burns, and how long an empty one takes to fill.
    private const float FlashlightHouseSeconds = 90f;
    private const float FlashlightMazeSeconds = 60f;
    private const float FlashlightFullRefillSeconds = 24f;
    private const float BetterBatteryFactor = 1.6f;
    private const float FlashlightReturnsAt = 0.5f;
    private const string FlashlightRechargingFlag = "flashlight_recharging";
    public const float FlashlightLowThreshold = 0.2f;
    private float _flashlightCharge = 1f;
    private float FlashlightRefillSeconds => HasFlag(HedgeMaze.LockboxBatteriesFlag)
        ? FlashlightFullRefillSeconds / BetterBatteryFactor : FlashlightFullRefillSeconds;
    private float _flashlightFlickerCountdown;
    private float _flashlightFlickerOffLeft;
    private bool _flashlightFlickerOff;
    private bool _flashlightLowWarningPlayed;
    private readonly RandomNumberGenerator _flashlightRng = new();

    public event Action FlashlightBatteryChanged;
    public float FlashlightBatteryFraction => _flashlightCharge;
    public bool FlashlightRecharging => HasFlag(FlashlightRechargingFlag);
    public bool FlashlightBatteryLow => !InfiniteFlashlightBattery &&
        FlashlightBatteryFraction <= FlashlightLowThreshold && _flashlightCharge > 0f;
    public bool FlashlightHasCharge => _flashlightCharge > 0f || InfiniteFlashlightBattery;
    public bool FlashlightLightVisible => FlashlightHasCharge && !_flashlightFlickerOff;
    private bool InfiniteFlashlightBattery => DevToolsEnabled && (DevInfiniteFlashlightBattery || DevFreeFlashlight);

    /// <summary>The verb currently armed by the player (runtime mode, not saved).</summary>
    public MemoryVerb ActiveVerb { get; private set; } = MemoryVerb.None;

    /// <summary>Ending id completed in this run ("waking", "kept_house", "unfinished", "house_keeps", "hollow"), or empty.</summary>
    public string CompletedEnding { get; private set; } = string.Empty;

    public int VerbUses { get; private set; }

    // Stats
    public double PlayTimeSeconds { get; private set; }
    public int ExaminesPerformed { get; private set; }
    public int CorruptionPeak { get; private set; }

    private string _pendingStartScene;

    // Developer test sessions are deliberately throwaway: the real
    // save file is snapshotted in memory when Dev Mode begins, all
    // SaveGame calls are suppressed while it is active, and leaving
    // Dev Mode puts that exact preserved memory back.
    public bool DeveloperModeActive { get; private set; }
    private string _developerSnapshotJson = string.Empty;
    private bool _restoringDeveloperSnapshot;

    private readonly System.Collections.Generic.Dictionary<string, int> _hintLevelByRoom = new();

    // ------------------------------------------------------------ clues & notes
    // The Memory Journal's working pages: clues the house has shown you are
    // auto-noted here as you examine their sources (digits, dates, the word),
    // and the arrangement clue assembles them once all four morning numbers
    // are found — puzzles should be solved by remembering, not guessing.

    private readonly List<string> _unlockedClues = new();
    public IReadOnlyList<string> UnlockedClues => _unlockedClues;
    public event Action CluesChanged;

    /// <summary>Free-form player notes (journal), persisted with the save.</summary>
    public string PlayerNotes { get; private set; } = string.Empty;

    /// <summary>Deepest main-path scene reached this run. Drives the
    /// "go back to the new room" forward button and sealed finished rooms.</summary>
    private string _furthestScenePath = string.Empty;
    private ulong _lastSealedNotifyMsec;

    /// <summary>The four numbers hidden in Room 1's morning, in padlock order.</summary>
    private static readonly string[] MorningClueIds = ["clock_hour", "calendar_day", "drawing_eight", "cup_number"];

    /// <summary>Where each morning number hides (for "still to find" hints).</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> MorningClueSources = new()
    {
        ["clock_hour"] = "the kitchen clock",
        ["calendar_day"] = "the calendar",
        ["drawing_eight"] = "the drawing on the fridge",
        ["cup_number"] = "the left cup, which has ink under it (it is not one of the seven things)",
    };

    private static readonly System.Collections.Generic.Dictionary<string, (string Title, string Text)> ClueDefinitions = new()
    {
        ["clock_hour"] = ("The Kitchen Clock",
            "It stopped at the time Mara left that morning. The lock wants the hour. The clock is still on the kitchen wall if you need to check it."),
        ["calendar_day"] = ("The Calendar",
            "One day in October is circled in red. The day has two digits, so it uses two dials on the lock."),
        ["drawing_eight"] = ("The Drawing",
            "Ida drew a big number next to a house. Look at the drawing on the fridge if you forget it."),
        ["cup_number"] = ("Ink Under the Cup",
            "There is a number written in ink under the left cup. Click the cup again to read it."),
        ["morning_order"] = ("The Kitchen Code",
            "The cabinet lock wants the numbers in the order the morning happened:\n\n" +
            "1. The hour on the clock\n2. The day on the calendar (two digits)\n3. The number in the drawing\n4. The number under the cup\n\n" +
            "That fills all five dials."),
        ["letter_home"] = ("The Letter From Mum and Dad",
            "The letter asks Mara to come back to one place. The desk drawer wants that word. It has four letters."),
        ["kept_names"] = ("The Preserved Names",
            "Ida gave names to the things that scared her. It made her brave. Mara kept the names because she could not say goodbye."),
        ["hallway_sentence"] = ("The Hallway Sentence",
            "\"She would have loved to see how far you've come.\"\n\n" +
            "Mum said this to Mara in the hallway, years after Ida died."),
        ["anchor_lamp"] = ("The Light That Stayed On",
            "One thing in Mara's room never moved: the lamp. It was always left on for whoever came home late.\n\n" +
            "Using Anchor on it made the room hold still."),
        ["unsent_letters"] = ("The Unsent Apology",
            "Mara wrote a letter every October. Each one begins, \"I should have been there at four.\" She never sent any of them."),
        ["last_afternoon_trace"] = ("The Way Ida Went",
            "There are four places in the garden, and each one is part of that afternoon. Ida waited with the apples. She played on the swing to pass the time. She went out through the gate. Then she walked down the road.\n\n" +
            "Use Trace and click them in that order."),
        ["fragment_order"] = ("The Right Order",
            "Put the six fragments in the order Mara lived them:\n\n1. The kitchen in the morning\n2. The quiet sitting room\n3. Ida's jars\n4. The sentence in the hallway\n5. The letters at the desk\n6. The last afternoon\n\n" +
            "The frames go from left to right, top row first."),
        ["blank_keys"] = ("The Blank Keys",
            "In the hall table there is a ring of keys that were never cut. One has a tag in Ida's writing: \"for when I'm taller.\" Dad cut keys for half the town of Eldfen. He never got to cut hers.\n\n" +
            "Mara has opened this drawer many times and always looked away."),
        ["landing_evening"] = ("The Landing, That Evening",
            "The mirror showed Mara one evening. Mum sat on the landing floor all night, watching a door that never opened. Nobody in the family ever talked about that night again.\n\n" +
            "In every photograph on the wall, Ida's face is turned away. She was not shy. Mara just can't remember her face clearly any more."),
        ["way_echo"] = ("How to Use Echo (E)",
            "Echo lets Mara hear a memory in the right order. She learned it from Ida, who said the names of her spiders out loud to be brave.\n\n" +
            "Press E, then move the mouse over the photographs in the hallway. Don't click. Start at the top left and go right, then do the bottom row. A higher note means you got the next word.\n\n" +
            "Right-click or press Esc to turn a power off."),
        ["way_anchor"] = ("How to Use Anchor (G)",
            "Anchor makes one thing hold still. She learned it from what Mum said in the hallway.\n\n" +
            "First look at everything in the room. Then press G and click the one thing that never changed. If you pick the wrong thing, nothing bad happens. Just try again."),
        ["way_trace"] = ("How to Use Trace (T)",
            "Trace joins things in the order they happened. She learned it from the letters.\n\n" +
            "First look at every place. Then press T and click the places in the order Ida went to them. A gold line follows you. If you click the wrong one, the line breaks and you start again."),
        ["way_release"] = ("How to Use Release (R)",
            "Release lets Mara decide what to do with a finished memory.\n\n" +
            "In the last room, click a fragment at the bottom, then click an empty frame. Click a full frame to take the fragment back. When all of them are in the right order, press R and click the finished picture. Then make your choice."),
        ["apartment_now"] = ("Mara's Real Life",
            "Mara really lives in an apartment. There is unopened mail behind the door and a phone nobody calls. She is thirty-four now. She stopped really living at twenty-two.\n\n" +
            "The house is not where she lives. It is where she goes to hide."),
        ["bedroom_hairpin"] = ("Mum's Hairpin",
            "One of Mum's old hairpins, bent from years of fixing things. It was in the little drawer beside Mara's childhood bed.\n\n" +
            "It is thin enough to open the last jar in Ida's room. Mum used to open jars this way. Click each time the pin crosses the red part of the seal."),
        ["hall_key_bridge"] = ("The Copper Bridge Key",
            "A small copper key from the kitchen cabinet. The top is shaped like a little bridge.\n\n" +
            "It fits the left keyhole of the brass door in the hallway, under the picture of a bridge."),
        ["hall_key_door"] = ("The Little Door Key",
            "A small iron key that was taped behind the sitting room photograph. The top is shaped like a tiny door.\n\n" +
            "It fits the middle keyhole of the brass door in the hallway, under the picture of a door."),
        ["hall_key_circle"] = ("The Circle Key",
            "A key from the bottom of the last jar, under Ida's name tape. The top is a plain circle.\n\n" +
            "It fits the right keyhole of the brass door in the hallway, under the empty circle."),
        ["difference_room"] = ("What Changed",
            "Mara remembered the sitting room the way it really was, and found four things that were wrong. The clock was late. The red book had moved. The letter was gone. The cup was tipped over.\n\n" +
            "Getting it right is what freed the little door key."),
        ["fine_tension_wrench"] = ("The Fine Wrench",
            "A thin strip of steel wrapped in tissue, under the letters in the desk. Dad wrote on the tissue: FOR MARA'S HANDS.\n\n" +
            "It works by itself while Mara has it. Every lock is a little easier to pick."),
        ["blackout_games"] = ("The Blackout Game",
            "When the power went out in Eldfen, the girls turned it into a game: a flashlight under the chin and a ghost voice. Dad always did the same things in the same order. Cabinet. Flashlight. Breaker box. Lights.\n\n" +
            "Now the house is dark, and the garden is gone from the wardrobe. To get the light back, Mara has to do what Dad did."),
        ["under_house_vent"] = ("Under the House",
            "There is a vent low in the wall of Mara's room, under the desk. It is held shut by a small lock. Cold air comes out of it.\n\n" +
            "Pick the lock with Dad's lockpicks. Take the flashlight. The breaker box is at the other end."),
        ["vent_route"] = ("The Way Down",
            "Mara can't remember where the basement door is. When she tries, her head hurts. The memory does not want her down there.\n\n" +
            "But the vent under the desk goes down to the basement too. Pick the lock, crawl through, and find the breaker box. Dad's card shows which switches to turn on: the three rooms that get up in the morning. Kitchen, hall, sitting room."),
        ["father_lockpicks"] = ("Dad's Lockpicks",
            "Seven thin lockpicks and a wrench, rolled in cloth. Dad was a locksmith. Mara used to hold the lamp for him.\n\n" +
            "How to pick a lock: move the mouse to move the pick. Hold A to turn the lock. If it shakes almost at once, the pick is far from the right spot. If it turns a long way first, you are close. Let go when it shakes, move the pick a little, and try again. When a layer turns all the way, it stays open. If you keep holding while it shakes, the pick breaks."),
        ["apartment_flashlight"] = ("Dad's Flashlight",
            "Dad's heavy old flashlight, from the top shelf of the kitchen cabinet. He could always find it in the dark.\n\n" +
            "Move the mouse to aim it. Press L to switch it on or off. When it runs empty it goes out, recharges by itself, and comes back on. In the vent, hold W to crawl."),
        ["iron_cellar_key"] = ("The Iron Key",
            "Dad hid a spare key under a loose stone in the garden wall, next to the gate.\n\n" +
            "It opens the tool cabinet in the basement. It does not fit the trunk."),
        ["basement_negatives"] = ("Straight-on",
            "A tin of photographs that Mum never had printed. In every one, Ida is looking straight at the camera.\n\n" +
            "Mara had forgotten what her face looked like from the front. Now she has seen it."),
        ["negatives_cellar_frame"] = ("Where the Hammer Is",
            "One of the pictures is not of Ida. It shows Dad in the basement, hanging his hammer on the inside of the tool cabinet's door.\n\n" +
            "That is what Mara needs to fix the bridge. Look behind the cabinet door."),
        ["porch_447"] = ("The Porch, at 4:47",
            "The porch light was on and the garden was empty. This is where Mara understood that she was not just late. She was too late.\n\n" +
            "She stood on the steps and called Ida's name until she had no voice left."),
    };

    // ---------------------------------------------------------------- lifecycle

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        _flashlightRng.Randomize();
        SaveSlots.Prepare();

        SceneManager.SceneChanged += OnSceneChanged;
        RoomExamineTracker.ExamineRecorded += OnExamineRecorded;
        Logger.Info("GameState ready.");
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused)
            return;

        if (SceneManager.Instance?.CurrentScene != null)
            PlayTimeSeconds += delta;

        TickFlashlightBattery((float)delta);
    }

    /// <summary>One charge, no spares. Burning it empties it; anything
    /// else (switched off, lit rooms, or simply run dry) lets it fill up
    /// again, and a torch that went out by itself comes back by itself.</summary>
    private void TickFlashlightBattery(float delta)
    {
        if (!HasFlag("item_flashlight"))
            return;
        if (InfiniteFlashlightBattery)
        {
            SetFlashlightFlicker(false);
            return;
        }

        if (SceneManager.IsChanging || Dialogue.IsShowing || Dialogue.IsInputBlocked ||
            (GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen()))
        {
            SetFlashlightFlicker(false);
            return;
        }

        float before = _flashlightCharge;
        if (!FlashlightIsBeingUsed())
        {
            SetFlashlightFlicker(false);
            _flashlightCharge = Mathf.Min(1f, _flashlightCharge + delta / FlashlightRefillSeconds);
            if (_flashlightCharge > FlashlightLowThreshold)
                _flashlightLowWarningPlayed = false;
            if (HasFlag(FlashlightRechargingFlag) && _flashlightCharge >= FlashlightReturnsAt)
            {
                ClearFlag(FlashlightRechargingFlag, save: false);
                ClearFlag("house_flashlight_off", save: false);
                AudioManager.Play(Sfx.FlashlightClick, -7f);
                Toast("The flashlight is back on.");
            }
            NotifyFlashlightCharge(before);
            return;
        }

        bool inMaze = (SceneManager.CurrentScenePath ?? string.Empty).EndsWith("hedge_maze.tscn");
        float seconds = inMaze ? FlashlightMazeSeconds : FlashlightHouseSeconds;
        if (HasFlag(HedgeMaze.LockboxBatteriesFlag))
            seconds *= BetterBatteryFactor;
        _flashlightCharge = Mathf.Max(0f, _flashlightCharge - delta / seconds);
        NotifyFlashlightCharge(before);

        if (_flashlightCharge <= 0f)
        {
            SetFlashlightFlicker(false);
            SetFlag("house_flashlight_off", save: false);
            SetFlag(FlashlightRechargingFlag, save: false);
            AudioManager.Play(Sfx.FlashlightClick, -8f, 0.68f);
            Toast("The flashlight is empty. Wait a moment: it recharges by itself.");
            SaveGame("flashlight battery empty");
            return;
        }

        if (!_flashlightLowWarningPlayed && FlashlightBatteryLow)
        {
            _flashlightLowWarningPlayed = true;
            Toast("The flashlight is running low. Press L to switch it off and let it recharge.");
        }

        if (FlashlightBatteryLow)
            TickFlashlightFlicker(delta);
        else
            SetFlashlightFlicker(false);
    }

    private void NotifyFlashlightCharge(float before)
    {
        if (Mathf.CeilToInt(before * 100f) != Mathf.CeilToInt(_flashlightCharge * 100f))
            FlashlightBatteryChanged?.Invoke();
    }

    private bool FlashlightIsBeingUsed()
    {
        if (!HasFlag("item_flashlight"))
            return false;

        string path = SceneManager.CurrentScenePath ?? string.Empty;
        int slash = path.LastIndexOf('/');
        string scene = slash >= 0 ? path.Substring(slash + 1) : path;
        bool devAlwaysOn = DevToolsEnabled && DevFreeFlashlight;

        if (scene == "hedge_maze.tscn")
        {
            bool switchedOn = SceneManager.Instance?.CurrentScene is HedgeMaze maze && maze.FlashlightSwitchOn;
            return switchedOn || devAlwaysOn;
        }

        bool on = devAlwaysOn || !HasFlag("house_flashlight_off");
        if (!on)
            return false;
        if (scene is "basement.tscn" or "vent_crawl.tscn")
            return true;
        bool blackoutRoom = scene is "room_1.tscn" or "room_2.tscn" or "room_3.tscn" or
            "room_4.tscn" or "room_5.tscn" or "journey_to_room_2.tscn" or
            "journey_to_room_3.tscn" or "journey_to_room_4.tscn";
        return blackoutRoom && HasFlag("blackout_active") && !HasFlag("backup_power_on") &&
            !HasFlag("blackout_flickering");
    }

    /// <summary>True in a dark place while no light is on. Mara can still
    /// walk and find doors, but she cannot look at, use or pick up a thing
    /// she cannot see.</summary>
    public bool TooDarkToSee
    {
        get
        {
            string file = FileNameOf(SceneManager.CurrentScenePath ?? string.Empty);
            bool darkRoom = HasFlag("blackout_active") && !HasFlag("backup_power_on") &&
                file is ("room_1.tscn" or "room_2.tscn" or "room_3.tscn" or "room_4.tscn" or "room_5.tscn");
            if (!HasFlag("item_flashlight"))
                return darkRoom;
            if (!darkRoom && file is not ("basement.tscn" or "vent_crawl.tscn" or "hedge_maze.tscn"))
                return false;
            if (DevToolsEnabled && DevFreeFlashlight)
                return false;
            return !FlashlightHasCharge || (file == "hedge_maze.tscn"
                ? SceneManager.Instance?.CurrentScene is not HedgeMaze { FlashlightSwitchOn: true }
                : HasFlag("house_flashlight_off"));
        }
    }

    /// <summary>Says why nothing happened when a click lands in the dark.
    /// Returns false when there is light, so the click goes on.</summary>
    public bool BlockedByDark()
    {
        if (!TooDarkToSee)
            return false;
        AudioManager.Play(Sfx.Denied, -12f, 0.8f);
        Toast(!HasFlag("item_flashlight") ? "It's too dark to see that. Mara needs Dad's flashlight."
            : _flashlightCharge < FlashlightStartsAt ? "It's too dark to see that. Wait a moment: the flashlight is recharging."
            : "It's too dark to see that. Press L to switch on the flashlight.");
        return true;
    }

    private const float FlashlightStartsAt = 0.12f;

    private void TickFlashlightFlicker(float delta)
    {
        if (_flashlightFlickerOff)
        {
            _flashlightFlickerOffLeft -= delta;
            if (_flashlightFlickerOffLeft <= 0f)
            {
                _flashlightFlickerOffLeft = 0f;
                SetFlashlightFlicker(false);
                _flashlightFlickerCountdown = _flashlightRng.RandfRange(
                    FlashlightBatteryFraction <= 0.08f ? 0.55f : 1.1f,
                    FlashlightBatteryFraction <= 0.08f ? 1.2f : 2.5f);
            }
            return;
        }

        _flashlightFlickerCountdown -= delta;
        if (_flashlightFlickerCountdown <= 0f)
        {
            _flashlightFlickerOffLeft = _flashlightRng.RandfRange(0.055f, 0.14f);
            SetFlashlightFlicker(true);
        }
    }

    private void SetFlashlightFlicker(bool off)
    {
        if (_flashlightFlickerOff == off)
            return;
        _flashlightFlickerOff = off;
        FlashlightBatteryChanged?.Invoke();
    }

    /// <summary>Whether the switch can turn it on right now.</summary>
    public bool TryPrepareFlashlight()
    {
        if (!InfiniteFlashlightBattery && _flashlightCharge < FlashlightStartsAt)
            return false;
        ClearFlag(FlashlightRechargingFlag, save: false);
        return true;
    }

    private void ResetFlashlightBatteryState()
    {
        _flashlightCharge = 1f;
        _flashlightFlickerCountdown = 0f;
        _flashlightFlickerOffLeft = 0f;
        _flashlightFlickerOff = false;
        _flashlightLowWarningPlayed = false;
        FlashlightBatteryChanged?.Invoke();
    }

    private void OnSceneChanged(string scenePath)
    {
        AudioManager.Instance?.PlayMusicForScene(scenePath);
        EnsureFinalActProgress();

        // Forward progress: remember the deepest main-path room reached, so
        // stepping back into finished rooms can offer the way forward again.
        if (IsMainPathScene(scenePath) &&
            SceneProgressIndex(scenePath) > SceneProgressIndex(_furthestScenePath))
        {
            _furthestScenePath = scenePath;
        }

        if (IsCurrentSceneSealed())
            Toast("This room has nothing more to show you.");

        ObjectiveChanged?.Invoke();
        SaveGame("scene change");
    }

    private void OnExamineRecorded(string roomName, string objectName)
    {
        ExaminesPerformed++;
        _hintLevelByRoom.Remove(roomName); // progress resets progressive hints
        ObjectiveChanged?.Invoke();

        // Examining a clue's source notes it in the journal automatically.
        switch ((roomName, objectName))
        {
            case ("Room1", "Clock"): UnlockClue("clock_hour"); break;
            case ("Room1", "Calendar"): UnlockClue("calendar_day"); break;
            case ("Room1", "Drawing"): UnlockClue("drawing_eight"); break;
            case ("Room1", "CupExclude"): UnlockClue("cup_number"); break;
            case ("Room2", "Letter"): UnlockClue("letter_home"); break;
            case ("Room4", "HallDrawer"): UnlockClue("blank_keys"); break;
            case ("Room3", "Jars"): UnlockClue("kept_names"); break;
            case ("Room5", "Lamp"): UnlockClue("anchor_lamp"); break;
            case ("Room5", "Desk"): UnlockClue("unsent_letters"); break;
        }

        // The garden's arrangement clue assembles only once every stop on
        // Ida's last afternoon has been faced.
        if (roomName == "Room6" && RoomExamineTracker.HasRoomBeenFullyExamined("Room6"))
            UnlockClue("last_afternoon_trace");

        // The landing flashback writes itself down once all of it is faced.
        if (roomName == "Room4Flashback" && RoomExamineTracker.HasRoomBeenFullyExamined("Room4Flashback"))
            UnlockClue("landing_evening");

        if (roomName == "ApartmentNow" && RoomExamineTracker.HasRoomBeenFullyExamined("ApartmentNow"))
            UnlockClue("apartment_now");

    }

    public bool HasClue(string clueId) => clueId != null && _unlockedClues.Contains(clueId);

    public bool TryGetClue(string clueId, out string title, out string text)
    {
        if (clueId != null && ClueDefinitions.TryGetValue(clueId, out var def))
        {
            title = def.Title;
            text = def.Text;
            return true;
        }
        title = string.Empty;
        text = string.Empty;
        return false;
    }

    /// <summary>Notes a clue in the journal (idempotent). When the fourth
    /// morning number lands, the arrangement clue assembles itself.</summary>
    public bool UnlockClue(string clueId)
    {
        if (string.IsNullOrEmpty(clueId) || !ClueDefinitions.ContainsKey(clueId) || _unlockedClues.Contains(clueId))
            return false;

        _unlockedClues.Add(clueId);
        CluesChanged?.Invoke();
        AudioManager.Play(Sfx.PageTurn, -11f, 1.15f);
        Toast(clueId == "morning_order"
            ? "The order is in your Journal (J)."
            : _unlockedClues.Count == 1 ? "Clue saved. Press J to open your Journal." : "Saved in your Journal.");
        SaveGame($"clue {clueId}");

        if (clueId != "morning_order")
        {
            bool allMorning = true;
            foreach (var id in MorningClueIds)
            {
                if (!_unlockedClues.Contains(id))
                {
                    allMorning = false;
                    break;
                }
            }
            if (allMorning)
                UnlockClue("morning_order");
        }

        return true;
    }

    /// <summary>Saves written before the clue journal existed: derive noted
    /// clues from examine progress so returning players aren't locked out of
    /// clues whose layers they already clicked. (Uses raw clicked-layer data:
    /// HasObjectBeenFullyExamined always says yes for *Exclude objects.)</summary>
    private void BackfillCluesFromProgress()
    {
        void AddIfExamined(string room, string obj, string clueId)
        {
            if (RoomExamineTracker.GetClickedLayers(room, obj) != null
                && ClueDefinitions.ContainsKey(clueId) && !_unlockedClues.Contains(clueId))
                _unlockedClues.Add(clueId);
        }

        AddIfExamined("Room1", "Clock", "clock_hour");
        AddIfExamined("Room1", "Calendar", "calendar_day");
        AddIfExamined("Room1", "Drawing", "drawing_eight");
        AddIfExamined("Room1", "CupExclude", "cup_number");
        AddIfExamined("Room2", "Letter", "letter_home");
        AddIfExamined("Room3", "Jars", "kept_names");
        AddIfExamined("Room5", "Lamp", "anchor_lamp");
        AddIfExamined("Room5", "Desk", "unsent_letters");
        if (RoomExamineTracker.HasRoomBeenFullyExamined("Room6") && !_unlockedClues.Contains("last_afternoon_trace"))
            _unlockedClues.Add("last_afternoon_trace");
        if (RoomExamineTracker.HasRoomBeenFullyExamined("ApartmentNow") && !_unlockedClues.Contains("apartment_now"))
            _unlockedClues.Add("apartment_now");
        if (HasFlag("room5_vent_found") && !_unlockedClues.Contains("under_house_vent"))
            _unlockedClues.Add("under_house_vent");
        if (HasFlag("item_hairpin") && !_unlockedClues.Contains("bedroom_hairpin"))
            _unlockedClues.Add("bedroom_hairpin");
        if (HasFlag("item_hall_key_bridge") && !_unlockedClues.Contains("hall_key_bridge"))
            _unlockedClues.Add("hall_key_bridge");
        if (HasFlag("item_hall_key_door") && !_unlockedClues.Contains("hall_key_door"))
            _unlockedClues.Add("hall_key_door");
        if (HasFlag("item_hall_key_circle") && !_unlockedClues.Contains("hall_key_circle"))
            _unlockedClues.Add("hall_key_circle");
        if (HasFlag("difference_room2_solved") && !_unlockedClues.Contains("difference_room"))
            _unlockedClues.Add("difference_room");
        if (HasFlag("item_lockpick_set") && !_unlockedClues.Contains("father_lockpicks"))
            _unlockedClues.Add("father_lockpicks");
        if (HasFlag("blackout_began") && !_unlockedClues.Contains("blackout_games"))
            _unlockedClues.Add("blackout_games");
        if (HasFlag("item_fine_tension_wrench") && !_unlockedClues.Contains("fine_tension_wrench"))
            _unlockedClues.Add("fine_tension_wrench");
        if (HasFlag("item_flashlight") && !_unlockedClues.Contains("apartment_flashlight"))
            _unlockedClues.Add("apartment_flashlight");
        if (HasFlag("item_iron_cellar_key") && !_unlockedClues.Contains("iron_cellar_key"))
            _unlockedClues.Add("iron_cellar_key");
        if (HasFlag("basement_negatives_taken") && !_unlockedClues.Contains("basement_negatives"))
            _unlockedClues.Add("basement_negatives");

        bool allMorning = true;
        foreach (var id in MorningClueIds)
        {
            if (!_unlockedClues.Contains(id))
            {
                allMorning = false;
                break;
            }
        }
        if (allMorning && !_unlockedClues.Contains("morning_order"))
            _unlockedClues.Add("morning_order");
    }

    public void SetPlayerNotes(string text) => PlayerNotes = text ?? string.Empty;

    private int NextHintLevel(string key)
    {
        int level = Mathf.Min(_hintLevelByRoom.GetValueOrDefault(key, 0) + 1, 3);
        _hintLevelByRoom[key] = level;
        return level;
    }

    /// <summary>Level-2 padlock hint: what the journal holds vs what is missing.</summary>
    private string MorningClueStatus()
    {
        var found = new List<string>();
        var missing = new List<string>();
        foreach (var id in MorningClueIds)
        {
            if (HasClue(id) && TryGetClue(id, out string title, out _))
                found.Add(title);
            else
                missing.Add(MorningClueSources[id]);
        }

        if (missing.Count == 0)
            return "You have all four numbers. They are in your Journal (J), under Notes. Which order did the morning happen in?";

        string foundText = found.Count > 0 ? $"You have: {string.Join(" · ", found)}. " : string.Empty;
        return $"{foundText}Still missing: {string.Join(", ", missing)}. Press Q to go back and look again.";
    }

    // -------------------------------------------------------------------- rooms

    private static string FileNameOf(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    private static Variant Get(Dictionary data, string key, Variant fallback = default)
    {
        return data != null && data.ContainsKey(key) ? data[key] : fallback;
    }

    public static string CurrentRoomName()
    {
        string path = SceneManager.CurrentScenePath;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        string file = FileNameOf(path);
        return SceneToRoom.TryGetValue(file, out var room) ? room : null;
    }

    /// <summary>The tracker room a scene belongs to (same fold as
    /// <see cref="CurrentRoomName"/>, for any path).</summary>
    public static string RoomNameForScene(string scenePath)
    {
        if (string.IsNullOrWhiteSpace(scenePath))
            return null;
        string file = FileNameOf(scenePath);
        return SceneToRoom.TryGetValue(file, out var room) ? room : null;
    }

    /// <summary>
    /// The practical things kept in each early room beside its fragment.
    /// A fragment alone is enough to leave by — Mara may walk out with
    /// the memory and without the metal — but what was left behind stays
    /// where it was kept, and the puzzles ahead will ask for it by name.
    /// This one table drives three honest systems: the "look around a
    /// little more?" prompt when leaving a finished room light, the
    /// sealed-room exception that lets her come back for what she
    /// missed, and nothing else. Items are never granted from it.
    /// </summary>
    private static readonly System.Collections.Generic.Dictionary<string, string[]> RoomPracticalItems = new()
    {
        ["Bedroom"] = ["item_hairpin"],
        ["Room1"] = ["item_hall_key_bridge"],
        ["Room2"] = ["item_hall_key_door"],
        ["Room3"] = ["item_hall_key_circle"],
        ["Room4"] = ["item_lockpick_set"],
    };

    /// <summary>Fragment index earned in each practical-item room.</summary>
    private static int ShardIndexForRoom(string room) => room switch
    {
        "Room1" => 0,
        "Room2" => 1,
        "Room3" => 2,
        "Room4" => 3,
        "Room5" => 4,
        "Room6" => 5,
        _ => -1,
    };

    /// <summary>True while a room still keeps a practical thing Mara has
    /// not picked up. Sealed rooms consult this before refusing her:
    /// a finished memory goes quiet, but an untaken key stays takeable.</summary>
    public bool RoomHasUnclaimedPracticalItem(string room)
    {
        if (room == null || !RoomPracticalItems.TryGetValue(room, out var flags))
            return false;
        foreach (var flag in flags)
        {
            if (!HasFlag(flag))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Asked by SceneManager before it honours forward travel: is Mara
    /// about to walk out of a room whose fragment she has, leaving a
    /// practical thing behind? She is always allowed to — this only
    /// gives her the chance to say "maybe I should look around a little
    /// more" first. Never fires stepping back, within a room's own
    /// close-ups, before the fragment, or during the blackout trek
    /// (when crossing the whole dark house is the point).
    /// </summary>
    /// <summary>Flag recording that Mara has already asked herself, out
    /// loud, whether she is ready to leave this room. She asks once per
    /// room, not every time she crosses it.</summary>
    public static string LeaveAskedFlag(string roomName) =>
        "leave_asked_" + (roomName ?? "room").ToLowerInvariant();

    public void MarkLeavePromptShown(string roomName)
    {
        if (!string.IsNullOrEmpty(roomName))
            SetFlag(LeaveAskedFlag(roomName));
    }

    public bool TryGetLeavePrompt(string fromScene, string toScene, out string roomName)
    {
        roomName = RoomNameForScene(fromScene);
        if (roomName == null || !RoomPracticalItems.ContainsKey(roomName))
            return false;
        if (HasFlag(LeaveAskedFlag(roomName)))
            return false;
        if (HasFlag("blackout_active"))
            return false;

        int shard = ShardIndexForRoom(roomName);
        if (shard < 0 || !IsShardRecovered(shard))
            return false;
        if (!RoomHasUnclaimedPracticalItem(roomName))
            return false;

        // Forward only, and not into one of this room's own close-ups.
        // Journey thresholds borrow the room behind them in SceneToRoom,
        // so they must count as leaving, not as staying.
        if (SceneProgressIndex(toScene) <= SceneProgressIndex(fromScene))
            return false;
        string toFile = FileNameOf(toScene ?? string.Empty);
        bool isJourney = toFile.StartsWith("journey_", System.StringComparison.Ordinal);
        if (!isJourney && RoomNameForScene(toScene) == roomName)
            return false;

        return true;
    }

    public static string PrettyObjectName(string objectName)
    {
        if (objectName != null && PrettyObjectNames.TryGetValue(objectName, out var pretty))
            return pretty;
        return "the " + (objectName ?? "room").ToLowerInvariant();
    }

    // ------------------------------------------------- progression & sealing
    // The main path, in order. Side places (the landing flashback, the
    // present-day apartment) borrow their parent room's place in line.
    private static readonly string[] MainPathSceneFiles =
    [
        "bedroom_prologue.tscn",
        "room_1.tscn", "room_1_puzzle.tscn", "journey_to_room_2.tscn",
        "room_2.tscn", "room_2_puzzle.tscn", "journey_to_room_3.tscn",
        "room_3.tscn", "journey_to_room_4.tscn",
        "room_4.tscn", "Room_4_puzzle.tscn",
        "room_5.tscn",
        "room_6.tscn", "journey_to_hedge_maze.tscn", "bridge_repair.tscn", "hedge_maze.tscn",
        "room_7.tscn",
    ];

    private static bool IsMainPathScene(string scenePath)
    {
        string file = FileNameOf(scenePath ?? string.Empty);
        return System.Array.IndexOf(MainPathSceneFiles, file) >= 0;
    }

    /// <summary>Position of a scene along the main path (-1 = not on it).
    /// Side places resolve to the room they branch from.</summary>
    public static int SceneProgressIndex(string scenePath)
    {
        string file = FileNameOf(scenePath ?? string.Empty);
        file = file switch
        {
            "difference_investigation.tscn" => "room_2_puzzle.tscn",
            "jar_closeup.tscn" => "room_3.tscn",
            "kitchen_cabinet.tscn" => "room_1.tscn",
            "flashback_landing.tscn" => "room_4.tscn",
            "apartment_now.tscn" => "room_5.tscn",
            "lockpick_puzzle.tscn" => "room_5.tscn",
            "vent_crawl.tscn" => "room_5.tscn",
            "basement.tscn" => "room_5.tscn",
            "breaker_box.tscn" => "room_5.tscn",
            _ => file,
        };
        return System.Array.IndexOf(MainPathSceneFiles, file);
    }

    /// <summary>The Leave button's target: once a room's fragment is
    /// Mara's, the next room is hers to walk to whenever she chooses —
    /// collecting a fragment never carries her anywhere by itself.
    /// Rooms whose exit is a thing in the world keep that exit
    /// instead: Room 4's brass door, Room 6's road and bridge, the
    /// bedroom's tutorial door. The first-departure walks and the
    /// once-per-room "am I ready to leave?" ride along inside
    /// SceneManager.ChangeScene.</summary>
    public bool TryGetLeaveScene(out string scenePath)
    {
        scenePath = string.Empty;
        string file = FileNameOf(SceneManager.CurrentScenePath ?? string.Empty);
        string next = file switch
        {
            "room_1.tscn" or "room_1_puzzle.tscn" => IsShardRecovered(0) ? "room_2.tscn" : null,
            "room_2.tscn" or "room_2_puzzle.tscn" => IsShardRecovered(1) ? "room_3.tscn" : null,
            "room_3.tscn" or "jar_closeup.tscn" => IsShardRecovered(2) ? "room_4.tscn" : null,
            // The garden is reached through the wardrobe: GameUI hands
            // this target back to Room5Final.LeaveForAfternoon. In the
            // blackout there is no garden in it yet, so no button either.
            "room_5.tscn" => IsShardRecovered(4) && (!HasFlag("blackout_active") || HasFlag("backup_power_on"))
                ? "room_6.tscn" : null,
            // No Leave shortcut from Room 6 into the hedge walls:
            // that road is authored — walked journey, the bridge
            // her father's tools must mend, and then her own feet
            // in the dark. A one-click Leave stepped over all of it.
            _ => null,
        };
        if (next == null)
            return false;
        scenePath = "res://scenes/world/" + next;
        return true;
    }

    /// <summary>Tracker room for a scene file, keeping side places distinct
    /// (CurrentRoomName folds them into their parent room on purpose).</summary>
    private static string SceneTrackerRoomName(string scenePath)
    {
        string file = FileNameOf(scenePath ?? string.Empty);
        return file switch
        {
            "flashback_landing.tscn" => "Room4Flashback",
            "apartment_now.tscn" => "ApartmentNow",
            "basement.tscn" => "Basement",
            // The lockpick close-up and the vent are
            // thresholds/puzzles, not rooms whose loose clicks should
            // use a tracker-room penalty.
            "lockpick_puzzle.tscn" => null,
            "vent_crawl.tscn" => null,
            // The investigation grades its own clicks; it is a memory
            // test, not a room of examinables to loose-click through.
            "difference_investigation.tscn" => null,
            // Item close-ups own their clicks the same way: a jar, a
            // cabinet and a breaker box are puzzles, not examinables.
            "jar_closeup.tscn" => null,
            "kitchen_cabinet.tscn" => null,
            "breaker_box.tscn" => null,
            // The bridge is a repair, not a room of examinables; its
            // mistimed strikes are graded by the crossing itself.
            "bridge_repair.tscn" => null,
            // The hedge walls are walked in first person and own
            // their keyboard movement; there are no examinables or
            // loose-click penalties in the dark corridors.
            "hedge_maze.tscn" => null,
            // Journeys borrow the completed room for progress, but
            // they are thresholds, not rooms that can rest/seal.
            "journey_to_room_2.tscn" => null,
            "journey_to_room_3.tscn" => null,
            "journey_to_room_4.tscn" => null,
            "journey_to_hedge_maze.tscn" => null,
            _ => SceneToRoom.TryGetValue(file, out var room) ? room : null,
        };
    }

    private bool RoomFullyDone(string trackerRoom) => trackerRoom switch
    {
        "Bedroom" => HasFlag("prologue_from_bedroom"),
        "Room1" => IsShardRecovered(0),
        "Room2" => IsShardRecovered(1),
        "Room3" => IsShardRecovered(2),
        "Room4" => IsShardRecovered(3) && HasFlag("room4_door_opened"),
        "Room4Flashback" => HasFlag("flashback_landing_seen"),
        "Room5" => IsShardRecovered(4),
        "ApartmentNow" => HasFlag("apartment_seen"),
        "Basement" => HasFlag("basement_seen"),
        "Room6" => IsShardRecovered(5),
        _ => false,
    };

    /// <summary>A finished room the player has moved beyond: it can be
    /// looked at, but nothing in it answers anymore. Navigation (Step Back /
    /// Leave) is never sealed, and neither is a room still being worked —
    /// stepping back mid-puzzle to re-read a clue stays possible.</summary>
    public bool IsRoomSealed(string trackerRoom)
    {
        if (DeveloperModeActive)
            return false;
        if (string.IsNullOrEmpty(trackerRoom) || !RoomFullyDone(trackerRoom))
            return false;
        int here = SceneProgressIndex(SceneManager.CurrentScenePath);
        int furthest = SceneProgressIndex(_furthestScenePath);
        return furthest > here;
    }

    public bool IsCurrentSceneSealed()
    {
        return IsRoomSealed(SceneTrackerRoomName(SceneManager.CurrentScenePath));
    }

    /// <summary>Throttled refusal for clicks inside a sealed room.</summary>
    public void NotifySealedInteraction()
    {
        ulong now = Time.GetTicksMsec();
        if (now - _lastSealedNotifyMsec < 1600)
            return;
        _lastSealedNotifyMsec = now;
        AudioManager.Play(Sfx.Denied, -11f, 0.9f);
        Toast("You are finished with this room.");
    }

    /// <summary>The power this room is waiting for right now, if any, and
    /// what to tell the player: which key, then what to do with it.</summary>
    public bool TryGetSkillPrompt(out MemoryVerb verb, out string text)
    {
        verb = MemoryVerb.None;
        text = string.Empty;
        if (HasFlag("blackout_active") && !HasFlag("backup_power_on"))
            return false;
        bool Looked(string room) => RoomExamineTracker.HasRoomBeenFullyExamined(room);
        (MemoryVerb Verb, string Before, string After) = FileNameOf(SceneManager.CurrentScenePath ?? string.Empty) switch
        {
            "room_4.tscn" when !HasFlag("room4_sentence_complete") && !IsShardRecovered(3) =>
                (MemoryVerb.Echo, "Press E to Use Echo on the Photographs",
                    "Echo Is On: Move the Mouse Over the Photographs, Top Row First, Left to Right"),
            "room_5.tscn" when Looked("Room5") && !HasFlag("room5_anchored_lamp") =>
                (MemoryVerb.Anchor, "Press G to Use Anchor and Stop the Room From Moving",
                    "Anchor Is On: Click the One Thing That Never Moved"),
            "room_6.tscn" when Looked("Room6") && !HasFlag("room6_traced") && !IsShardRecovered(5) =>
                (MemoryVerb.Trace, "Press T to Use Trace and Follow Ida's Path",
                    "Trace Is On: Click the Four Places in the Order Ida Went"),
            "room_7.tscn" when string.IsNullOrEmpty(CompletedEnding) && LostFragmentCount < MazeStory.TooManyLost &&
                CountPlaced() >= FragmentsInHand && FragmentsInHand > 0 && FragmentsInOrder() && !HasFlag("room7_choice_made") =>
                (MemoryVerb.Release, "Press R to Use Release",
                    "Release Is On: Click the Finished Picture"),
            _ => (MemoryVerb.None, string.Empty, string.Empty),
        };
        if (Verb == MemoryVerb.None || !HasVerb(Verb))
            return false;
        verb = Verb;
        text = ActiveVerb == Verb ? After : Before;
        return true;
    }

    public string GetCurrentObjective()
    {
        string path = SceneManager.CurrentScenePath;
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string file = FileNameOf(path);
        string room = CurrentRoomName();

        // While the house is out of power, every room has the same small
        // liturgy to finish: cabinet, flashlight, basement box, light.
        if (HasFlag("blackout_active") && !HasFlag("backup_power_on"))
        {
            if (file == "kitchen_cabinet.tscn")
                return HasFlag("item_flashlight")
                    ? "You have the flashlight. Go back to Mara's room and find a way down to the basement."
                    : "Take the flashlight from the top shelf.";
            if (file == "breaker_box.tscn")
                return "Read Dad's note. Turn on the right three switches, then pull the big handle.";
            if (!HasFlag("item_flashlight"))
                return file == "room_1.tscn"
                    ? "It's dark. Find Dad's flashlight. Click the kitchen cabinet with the lock."
                    : "It's dark. Dad kept a flashlight in the kitchen cabinet. Go back to the kitchen (Q).";
            if (!HasFlag("blackout_vent_noticed"))
                return "You have the flashlight. Go back to Mara's room and find a way down to the basement.";
            if (!HasFlag("room5_vent_open"))
                return "Click the vent under the desk and pick its lock.";
            return "Go down to the basement and find the breaker box to turn the lights back on.";
        }

        if (file == "room_2.tscn" && HasFlag("difference_room2_solved") && !HasFlag("item_hall_key_door"))
            return "A small key is lying on the desk, next to the globe. Click it.";
        if (file == "room_2.tscn" && IsShardRecovered(1) && !HasFlag("difference_room2_solved"))
            return "Open your bag (B) and look closely at the photograph. Something is taped behind it.";
        if (file == "bridge_repair.tscn")
            return HasFlag("item_hammer_nails")
                ? "Fix the bridge. Hit each nail when the marker is in the green. If you miss three times, Mara falls in."
                : "The bridge is broken. Mara needs Dad's hammer to fix it.";
        if (file == "hedge_maze.tscn")
            return MazeStory.Objective();

        switch (file)
        {
            case "room_1_puzzle.tscn":
                return Room1Puzzle.IsUnlocked
                    ? "The cabinet is open. Take what is inside."
                    : "Open the lock with five numbers.";
            case "room_2_puzzle.tscn":
                if (IsShardRecovered(1) && HasFlag("difference_room2_solved") && !HasFlag("item_hall_key_door"))
                    return "The drawer is empty now. A small key is waiting on the desk in the sitting room.";
                if (IsShardRecovered(1) && !HasFlag("difference_room2_solved"))
                    return "Go back to the sitting room (Q) and look closely at the photograph in your bag (B).";
                if (Room2Puzzle.IsUnlocked && !IsShardRecovered(1))
                    return "There is a photograph in the drawer. Click it.";
                return "Open the lock with a four-letter word.";
            case "difference_investigation.tscn":
                return "Click the four things that are wrong before time runs out. The photograph in your bag (B) shows how the room should look.";
            case "jar_closeup.tscn":
                if (HasFlag("jar_opened"))
                    return !IsShardRecovered(2) ? "The jar is open. Click the name tape on top."
                        : !HasFlag("item_hall_key_circle") ? "There is a key in the jar. Click it."
                        : "The jar is empty. Go to the hallway.";
                return HasFlag("item_hairpin")
                    ? "Click when the hairpin crosses the red part of the seal. Do it seven times. One miss and you start again."
                    : "The last jar is sealed tight. Find a way to open it.";
            case "breaker_box.tscn":
                return "Read Dad's note. Turn on the right three switches, then pull the big handle.";
            case "room_4.tscn":
                if (HasFlag("room4_door_opened"))
                    return "The brass door is open. Click it to go through.";
                if (IsShardRecovered(3) || HasFlag("room4_sentence_complete"))
                {
                    int inserted = (HasFlag("room4_key_bridge_inserted") ? 1 : 0) +
                        (HasFlag("room4_key_door_inserted") ? 1 : 0) +
                        (HasFlag("room4_key_circle_inserted") ? 1 : 0);
                    return $"The sentence is finished. Now put three keys in the brass door ({inserted}/3).";
                }
                RoomExamineTracker.GetRoomProgress("Room4", out int r4Done, out int r4Total, out var r4Left);
                if (r4Total > 0 && r4Left.Count > 0)
                    return $"Look at everything in the hallway ({r4Done}/{r4Total}).";
                return "Use Echo (E) and move the mouse over the photographs in order.";
            case "flashback_landing.tscn":
                return "This is a memory of one evening. Look around.";
            case "apartment_now.tscn":
                RoomExamineTracker.GetRoomProgress("ApartmentNow", out int apDone, out int apTotal, out var apLeft);
                return apLeft.Count > 0
                    ? $"This is Mara's real apartment. Look around ({apDone}/{apTotal})."
                    : "You have seen everything here. Click the door to go back.";
            case "basement.tscn":
                if (HasFlag("blackout_active") && !HasFlag("backup_power_on"))
                    return "Find the breaker box on the wall.";
                RoomExamineTracker.GetRoomProgress("Basement", out int baDone, out int baTotal, out var baLeft);
                if (baLeft.Count > 0)
                {
                    string left = string.Join(", ", baLeft.ConvertAll(PrettyObjectName));
                    return $"Look at: {left} ({baDone}/{baTotal})";
                }
                if (!HasFlag("basement_trunk_open"))
                    return "The trunk is locked. Pick the lock.";
                if (!HasFlag("basement_negatives_taken"))
                    return "The trunk is open. Look inside.";
                if (!HasFlag("item_hammer_nails"))
                    return HasFlag("item_iron_cellar_key")
                        ? "Use the iron key on the tool cabinet. Dad's hammer is inside."
                        : "The tool cabinet is locked. Find its key.";
                return "You are finished down here. Go back up.";
            case "lockpick_puzzle.tscn":
                return "Move the mouse to move the pick. Hold A to turn the lock. Let go when it shakes.";
            case "vent_crawl.tscn":
                return "Hold W to crawl. Move the mouse to aim the flashlight.";
            case "bedroom_prologue.tscn":
                if (HasFlag("prologue_from_bedroom") && !HasFlag("item_hairpin"))
                    return "Go back to the drawer beside the bed. There is something thin inside.";
                RoomExamineTracker.GetRoomProgress("Bedroom", out int bDone, out int bTotal, out var bLeft);
                return bLeft.Count > 0
                    ? $"Mara just woke up in her childhood bedroom. Look around ({bDone}/{bTotal})."
                    : "Click the door to leave.";
            case "journey_to_room_2.tscn":
                return "Hold W to walk to the door, then click it.";
            case "journey_to_room_3.tscn":
                return "Hold W to walk to the door, then click it.";
            case "journey_to_room_4.tscn":
                return "Hold W to walk to the door, then click it.";
            case "journey_to_hedge_maze.tscn":
                return HasFlag("bridge_fixed") && HasFlag(HedgeMaze.AwakenedFlag)
                    ? "Hold W to walk down the road and cross the bridge."
                    : "Hold W to walk down the road to the bridge.";
            case "Room_4_puzzle.tscn":
                if (HasFlag("room4_door_opened"))
                    return "The door is open. Click it.";
                int keysIn = (HasFlag("room4_key_bridge_inserted") ? 1 : 0) +
                    (HasFlag("room4_key_door_inserted") ? 1 : 0) +
                    (HasFlag("room4_key_circle_inserted") ? 1 : 0);
                int keysHeld = (HasFlag("item_hall_key_bridge") ? 1 : 0) +
                    (HasFlag("item_hall_key_door") ? 1 : 0) +
                    (HasFlag("item_hall_key_circle") ? 1 : 0);
                if (keysIn >= 3 && !(HasFlag("room4_sentence_complete") || IsShardRecovered(3)))
                    return "All three keys are in. First finish the sentence in the hallway.";
                return keysHeld >= 3
                    ? $"Drag each key into the keyhole under the matching picture ({keysIn}/3)."
                    : $"This door needs three keys. You have {keysHeld}/3.";
            case "room_7.tscn":
                if (!string.IsNullOrEmpty(CompletedEnding))
                    return "You have already made your choice.";
                if (CountRecovered() < MaxShards)
                    return $"You need all six fragments ({CountRecovered()}/{MaxShards}). Go back and find the rest.";
                if (LostFragmentCount >= MazeStory.TooManyLost)
                    return "Too many fragments are lost.";
                if (CountPlaced() < FragmentsInHand)
                    return $"Put the fragments in the empty frames ({CountPlaced()}/{FragmentsInHand}).";
                return FragmentsInOrder()
                    ? "The fragments are in the right order. Use Release (R)."
                    : "The order is not right yet. Click a frame to take a fragment back.";
        }

        if (room != null && RoomExamineTracker.RoomHasRequirements(room))
        {
            RoomExamineTracker.GetRoomProgress(room, out int done, out int total, out var remaining);
            if (remaining.Count > 0)
            {
                string lead = room switch
                {
                    "Room1" => "Look at everything in the kitchen",
                    "Room2" => "Look at everything in the sitting room",
                    "Room3" => "Look at everything in Ida's room",
                    "Room5" => "Look at everything in Mara's room",
                    "Room6" => "Look at the four places in the garden",
                    _ => "Look at everything here",
                };
                return $"{lead} ({done}/{total})";
            }

            return room switch
            {
                "Room1" when !ShardCollected(0) => "You have seen everything. Click the locked cabinet.",
                "Room2" when !ShardCollected(1) => "You have seen everything. Click the desk drawer.",
                "Room3" => "You have seen everything. Click the jars in the window.",
                "Room1" => "You found a fragment. Go to the sitting room.",
                "Room2" => "You found a fragment. Go to Ida's room.",
                "Room5" when !IsShardRecovered(4) && !HasFlag("room5_anchored_lamp") => "The room won't stop moving. Use Anchor (G) to hold it still.",
                "Room5" when !IsShardRecovered(4) => "The room is still. Look in the desk drawer.",
                "Room5" when HasFlag("blackout_active") => "You found a fragment, but the lights went out.",
                "Room5" => "You found a fragment. The wardrobe now leads to the garden.",
                "Room6" when !IsShardRecovered(5) => "Use Trace (T) to follow Ida through the garden.",
                "Room6" => "You found a fragment. Follow the road past the gate.",
                _ => string.Empty,
            };
        }

        return string.Empty;
    }

    /// <summary>
    /// Next progressive hint for the current room:
    /// 1 = flavour nudge, 2 = names the object, 3 = also pulse it (caller does the pulse
    /// when the returned object name is non-null).
    /// </summary>
    public (string text, string objectToPulse) RequestHint()
    {
        string room = CurrentRoomName();
        string file = FileNameOf(SceneManager.CurrentScenePath ?? string.Empty);

        // The blackout has one answer in every room: her father's order.
        if (HasFlag("blackout_active") && !HasFlag("backup_power_on") &&
            file is not ("lockpick_puzzle.tscn" or "vent_crawl.tscn" or "breaker_box.tscn"))
        {
            if (!HasFlag("item_flashlight"))
                return ("Dad kept a flashlight on the top shelf of the kitchen cabinet. Press Q to go back through the rooms to the kitchen, then click the cabinet with the lock.", null);
            if (!HasFlag("blackout_vent_noticed"))
                return ("Go back to Mara's room. There is a vent low in the wall, under the desk. Cold air comes out of it.", null);
            if (!HasFlag("room5_vent_open"))
                return ("Click the vent under the desk. Move the mouse to move the pick, and hold A to turn the lock.", "LowVent");
            return ("The breaker box is the grey box on the basement wall, above the shelves. Read Dad's note, turn on three switches, then pull the big handle.", file == "basement.tscn" ? "BreakerBox" : null);
        }

        if (file == "jar_closeup.tscn")
        {
            return NextHintLevel("JarCloseup") switch
            {
                1 => ("Fingernails won't open this. You need something thin, like a hairpin.", null),
                2 => ("Mum opened jars with a hairpin. There is one in the drawer beside Mara's childhood bed, in the first room. Press Q to go back there.", null),
                _ => ("The hairpin moves around the seal. Click when it crosses the red part. Do it seven times. It gets faster, and one miss starts you over. Under the name tape there is also a key.", null),
            };
        }
        if (file == "breaker_box.tscn")
            return ("Turn on only Kitchen, Hall and Sitting Room. Turn the other three off. Then pull the big handle.", null);
        if (file == "kitchen_cabinet.tscn")
            return (HasFlag("item_flashlight")
                ? "You already have the flashlight. Go back to the kitchen, then walk to Mara's room."
                : "Click the flashlight on the top shelf.", null);

        if (file == "room_1_puzzle.tscn")
        {
            if (Room1Puzzle.IsUnlocked)
                return ("There is a small copper key next to the brass key. Take it. You need it for a door later.", null);
            return NextHintLevel("Room1") switch
            {
                1 => ("The numbers are hidden in things in the kitchen: a clock, a calendar, a drawing and a cup. Your Journal (J) saves the ones you find.", null),
                2 => (MorningClueStatus(), null),
                _ => ("Put them in this order: the hour on the clock, the day circled on the calendar (two digits), the number in the drawing, and the number under the left cup. Press Q to go back and look at them.", null),
            };
        }
        if (file == "room_2_puzzle.tscn")
        {
            if (IsShardRecovered(1) && !HasFlag("difference_room2_solved"))
                return ("The drawer is empty. Press Q to go back to the sitting room, open your bag (B), and look closely at the photograph. Dad taped a key behind it. You have to remember the room correctly to get it.", null);
            if (HasFlag("difference_room2_solved") && !IsShardRecovered(1))
                return ("Click the photograph. It is a fragment. The little key is waiting on the desk in the sitting room.", null);
            return NextHintLevel("Room2") switch
            {
                1 => ("It is another word for the house where your family lives.", null),
                2 => ("Read the letter from Mum and Dad again. Where do they want Mara to come back to? It is also in your Journal (J), under Notes.", null),
                _ => ("The letter says \"Come home.\" The word is HOME.", null),
            };
        }
        if (file == "difference_investigation.tscn")
        {
            return NextHintLevel("DifferenceRoom2") switch
            {
                1 => ("Look at the shelf above the fire, the little table, and the rug.", null),
                2 => ("Think about the time, a book, a letter and a drink.", null),
                _ => ("Click these four: the clock (it is too late), the red book (it moved to the right side of the rug), the table on the left (the letter is gone), and the cup (it tipped over).", null),
            };
        }
        if (file == "room_4.tscn")
        {
            return NextHintLevel("Room4") switch
            {
                1 => ("The ten photographs make one sentence. Each one has a word.", null),
                2 => ("Press E to use Echo. Then move the mouse over the photographs, top row first, left to right. A higher note means you got the next word.", null),
                _ => ("The sentence is: \"She would have loved to see how far you've come.\" Turn on Echo (E) and start at the top left photograph.", null),
            };
        }
        if (file == "Room_4_puzzle.tscn")
        {
            if (HasFlag("room4_door_opened"))
                return ("The door is open. Click it to go through.", null);
            bool holeL = HasFlag("room4_hole_left_bridge") || HasFlag("room4_hole_left_door") || HasFlag("room4_hole_left_circle");
            bool holeC = HasFlag("room4_hole_center_bridge") || HasFlag("room4_hole_center_door") || HasFlag("room4_hole_center_circle");
            bool holeR = HasFlag("room4_hole_right_bridge") || HasFlag("room4_hole_right_door") || HasFlag("room4_hole_right_circle");
            bool placedRight = HasFlag("room4_hole_left_bridge") && HasFlag("room4_hole_center_door") && HasFlag("room4_hole_right_circle");
            if (holeL && holeC && holeR && !placedRight)
                return ("All three keys are in, but at least one is in the wrong hole. Click a key to take it out, then match it to the picture above the hole.", null);
            string firstOpenKeyhole = !holeL ? "LeftKeyhole"
                : !holeC ? "CenterKeyhole"
                : !holeR ? "RightKeyhole"
                : null;
            int r4HintLevel = NextHintLevel("Room4Puzzle");
            return r4HintLevel switch
            {
                1 => ("Each brass picture shows which key goes in the hole under it.", null),
                2 => ("The copper key is from the kitchen cabinet. The door key is from the sitting room. The circle key is from the last jar in Ida's room. Your bag (B) shows which ones you have.", null),
                _ => ("Bridge key on the left. Little door key in the middle. Circle key on the right. The hallway sentence must be finished too.", firstOpenKeyhole),
            };
        }
        if (file == "room_5.tscn" && RoomExamineTracker.HasRoomBeenFullyExamined("Room5"))
        {
            if (IsShardRecovered(4))
                return ("The wardrobe leads to the garden now. Click it.", null);
            return NextHintLevel("Room5") switch
            {
                1 => ("One thing in this room never moved when you looked at it. It is the only light in the room.", null),
                2 => ("Press G to use Anchor first. Then click the thing that never moved.", null),
                _ => ("Press G, then click the lamp beside the bed. After that, open the desk drawer.", null),
            };
        }
        if (file == "room_6.tscn" && RoomExamineTracker.HasRoomBeenFullyExamined("Room6"))
        {
            if (IsShardRecovered(5))
                return ("Follow the road past the gate. Click it.", null);
            return NextHintLevel("Room6") switch
            {
                1 => ("Trace joins things in the order they happened. Where was Ida first?", null),
                2 => ("She waited, she played to pass the time, she left, and then she was gone. Which places are those?", null),
                _ => ("Press T, then click: the apple basket, the swing, the gate, the road.", null),
            };
        }
        if (file == "room_7.tscn")
        {
            if (CountRecovered() < MaxShards)
                return ($"You have {CountRecovered()} of 6 fragments. Press Q to go back and find the rest.", null);
            return NextHintLevel("Room7") switch
            {
                1 => ("The order matters. You can click a frame to take a fragment back.", null),
                2 when LostFragmentCount > 0 => ("Click a fragment at the bottom, then click its frame. Leave the frame of a lost fragment empty.", null),
                2 => ("Click a fragment at the bottom, then click a frame. Click a full frame to take the fragment back. All six must be right.", null),
                _ => ("Left to right, top row first: Brass Key, Photograph, Preserved Names, Hallway Sentence, Unsent Apology, Last Afternoon.", null),
            };
        }

        if (file.StartsWith("journey_"))
        {
            string journeyHint = file switch
            {
                "journey_to_room_2.tscn" => "Hold W until Mara stops. When she is done talking, click the door.",
                "journey_to_room_3.tscn" => "Hold W until Mara stops. When she is done talking, click the door.",
                "journey_to_room_4.tscn" => "Hold W until Mara stops. When she is done talking, click the door.",
                "journey_to_hedge_maze.tscn" => "Hold W until Mara stops. When she is done talking, click the far side.",
                _ => "Hold W until Mara stops, then click the door.",
            };
            return (journeyHint, null);
        }

        if (file == "flashback_landing.tscn")
            return ("You can't change anything here. Look at the photographs, the light and the carpet. Then click the end of the hall to go back.", null);

        if (file == "apartment_now.tscn")
            return ("There is no puzzle here. Look at the mail, the phone and the chair. Then click the door to go back.", null);

        if (file == "lockpick_puzzle.tscn")
        {
            return NextHintLevel("Lockpick") switch
            {
                1 => ("Move the mouse to move the pick. Hold A to turn the lock. Let go as soon as it shakes, or the pick can break.", null),
                2 => ("If the pick shakes almost at once, you are far from the right spot. If the lock turns a long way first, you are close. Move the mouse a tiny bit and try again.", null),
                _ => ("Let go of A every time it shakes. Move the pick a little toward where the lock turned the furthest. When a layer turns all the way it clicks and stays open. The fine wrench from Mara's desk makes this easier.", null),
            };
        }

        if (file == "vent_crawl.tscn")
            return ("Hold W to crawl. At the end, kick the grate: click when the white ring meets the gold ring.", null);

        if (file == "basement.tscn")
        {
            RoomExamineTracker.GetRoomProgress("Basement", out _, out _, out var baRemaining);
            int baLevel = NextHintLevel("Basement");
            if (baRemaining.Count > 0)
                return (baLevel <= 1
                    ? "Move the mouse slowly and look around with the flashlight."
                    : $"You have not looked at {string.Join(", ", baRemaining.ConvertAll(PrettyObjectName))} yet.", baLevel >= 3 ? baRemaining[0] : null);
            if (!HasFlag("basement_trunk_open"))
                return ("The trunk is locked. Click it to pick the lock.", baLevel >= 3 ? "LockedTrunk" : null);
            if (!HasFlag("basement_negatives_taken"))
                return ("The trunk is open. Click it to see what is inside.", baLevel >= 3 ? "LockedTrunk" : null);
            if (!HasFlag("item_hammer_nails"))
                return (HasFlag("item_iron_cellar_key")
                    ? "Use the iron key on the tool cabinet on the wall. Dad's hammer is inside."
                    : "The tool cabinet needs an iron key. Dad hid one behind a loose stone in the garden wall, next to the gate.", baLevel >= 3 ? "ToolCabinet" : null);
            return ("You are finished down here. Click the vent to go back up.", null);
        }

        if (file == "bridge_repair.tscn")
        {
            if (!HasFlag("item_hammer_nails"))
                return ("Mara needs Dad's hammer. Get the iron key from behind the loose stone in the garden wall. Then go down through the vent and open the tool cabinet.", null);
            return NextHintLevel("Bridge") switch
            {
                1 => ("Watch the bar above the nail. The white marker moves left and right.", null),
                2 => ("Click when the marker is in the green part. One good hit drives the nail in. If you miss, Mara slips. Three slips and she falls.", null),
                _ => ("Take your time. Let the marker go past once or twice, then click just as it reaches the green. Nails you finished stay finished, even if you fall.", null),
            };
        }

        if (file == "hedge_maze.tscn")
        {
            return (MazeStory.Hint(NextHintLevel("HedgeMaze")), null);
        }

        if (room == null || !RoomExamineTracker.RoomHasRequirements(room))
            return ("Keep looking around.", null);

        RoomExamineTracker.GetRoomProgress(room, out _, out _, out var remaining);
        if (remaining.Count == 0)
            return ("You have seen everything here. You can open the lock now.", null);

        string next = remaining[0];
        string pretty = PrettyObjectName(next);
        int level = NextHintLevel(room);

        return level switch
        {
            1 => ("There is still something here you have not looked at.", null),
            2 => ($"Look at {pretty}.", null),
            _ => ($"Look at {pretty}. A ring shows you where it is.", next),
        };
    }

    /// <summary>Called once when a room's examine set is completed.</summary>
    public void MarkRoomCompleted(string roomName)
    {
        if (string.IsNullOrWhiteSpace(roomName) || !_roomsCompleted.Add(roomName))
            return;

        AudioManager.Play(Sfx.RoomComplete, -4f);
        bool better = (Globals.Instance?.CORRUPTION_COUNT ?? 0) > 0;
        AddCorruption(-RoomCompletedRelief);
        Toast(better ? "The room is calm. Mara's memory gets better." : "The room is calm.");

        ObjectiveChanged?.Invoke();
        SaveGame($"room completed: {roomName}");
    }

    private const int RoomCompletedRelief = 5;

    public bool IsRoomCompleted(string roomName) => roomName != null && _roomsCompleted.Contains(roomName);

    // --------------------------------------------------------------- corruption

    public static CorruptionTier TierFor(int corruption)
    {
        CorruptionTier tier = CorruptionTier.Calm;
        for (int i = 0; i < TierThresholds.Length; i++)
        {
            if (corruption >= TierThresholds[i])
                tier = (CorruptionTier)i;
        }
        return tier;
    }

    public static string TierDisplayName(CorruptionTier tier) => TierNames[(int)tier];

    public CorruptionTier CurrentTier => TierFor(Globals.Instance?.CORRUPTION_COUNT ?? 0);

    /// <summary>0 at Calm start → 1 deep in Shattered; drives overlay/audio.</summary>
    public float Corruption01
    {
        get
        {
            int c = Globals.Instance?.CORRUPTION_COUNT ?? 0;
            return Mathf.Clamp(c / (float)(TierThresholds[^1] + 6), 0f, 1f);
        }
    }

    /// <summary>Add fractional click corruption, applying whole points as
    /// soon as they accumulate. This is what lets a repeated empty click
    /// cost 2.3 memory units without changing the integer MEMORY meter.</summary>
    public void AddClickCorruption(float amount)
    {
        if (amount <= 0f || _shattered)
            return;

        _clickCorruptionDebt = Mathf.Clamp(_clickCorruptionDebt + amount, 0f, 24f);
        int whole = Mathf.FloorToInt(_clickCorruptionDebt + 0.0001f);
        if (whole <= 0)
            return;

        _clickCorruptionDebt -= whole;
        AddCorruption(whole);
    }

    /// <summary>An already-faced examinable, deliberately faced again.</summary>
    public void RegisterRepeatExaminePenalty() => AddClickCorruption(RepeatExaminePenalty);

    /// <summary>Register a left click that reached the room but claimed no
    /// interactable. The first loose click costs 2.0× the old repeat-look
    /// unit; another click in nearly the same place, soon after, costs
    /// 2.3×. Journeys, menus, cutscenes and sealed rooms are excluded by
    /// the caller/scene gates here. Returns the multiplier actually used,
    /// or 0 when the click was not punishable.</summary>
    public float RegisterNonInteractableClick(Vector2 position)
    {
        if (Globals.Instance == null || _shattered || !string.IsNullOrWhiteSpace(CompletedEnding))
            return 0f;

        string scenePath = SceneManager.CurrentScenePath ?? string.Empty;
        string trackerRoom = SceneTrackerRoomName(scenePath);
        if (string.IsNullOrEmpty(trackerRoom) || IsRoomSealed(trackerRoom) || TooDarkToSee)
            return 0f;
        // Puzzles and the last room are not searched, so a miss there is free.
        if (scenePath.Contains("puzzle", StringComparison.OrdinalIgnoreCase) || trackerRoom == "Room7")
            return 0f;
        // Clicks during the first-person waking/blinking beat are not
        // exploration clicks yet.
        if (trackerRoom == "Bedroom" && !HasFlag("prologue_awake"))
            return 0f;

        ulong now = Time.GetTicksMsec();
        bool repeated = scenePath == _lastLooseClickScene
            && now - _lastLooseClickMsec <= 1400
            && position.DistanceSquaredTo(_lastLooseClickPosition) <= 110f * 110f;
        float penalty = repeated
            ? RepeatedNonInteractableClickPenalty
            : NonInteractableClickPenalty;

        _lastLooseClickScene = scenePath;
        _lastLooseClickPosition = position;
        _lastLooseClickMsec = now;
        AddClickCorruption(penalty);
        return penalty;
    }

    public void AddCorruption(int amount)
    {
        if (Globals.Instance == null || amount == 0 || _shattered)
            return;

        var before = CurrentTier;
        Globals.Instance.CORRUPTION_COUNT = Mathf.Max(0, Globals.Instance.CORRUPTION_COUNT + amount);
        CorruptionPeak = Mathf.Max(CorruptionPeak, Globals.Instance.CORRUPTION_COUNT);
        var after = CurrentTier;

        AudioManager.Instance?.SetCorruption01(Corruption01);
        CorruptionChanged?.Invoke(Globals.Instance.CORRUPTION_COUNT, after);

        if (after > before)
        {
            AudioManager.Play(Sfx.CorruptionGlitch, -8f);
            Toast(after switch
            {
                CorruptionTier.Unease => "The memory shifts a little. Be careful.",
                CorruptionTier.Fractured => "The memory is getting weak. Be careful where you click.",
                CorruptionTier.Shattered => "The memory is about to break.",
                _ => string.Empty,
            });
        }

        if (amount > 0 && !_shattered && Globals.Instance.CORRUPTION_COUNT >= ShatterThreshold)
        {
            _shattered = true;
            MemoryShattered?.Invoke();
        }
    }

    /// <summary>Empty MEMORY in one step and shatter it.</summary>
    public void DrainMemoryToShatter()
    {
        if (Globals.Instance == null || _shattered)
            return;

        int need = ShatterThreshold - Globals.Instance.CORRUPTION_COUNT;
        if (need > 0)
        {
            AddCorruption(need);
            return;
        }

        _shattered = true;
        MemoryShattered?.Invoke();
    }

    // ------------------------------------------------------------ lockpicks
    // Her father's roll holds seven picks, and in this house his
    // steel remembers it can break. Broken picks are run-wide: they
    // only come back whole when a shattered memory is gathered and
    // takes the roll with it.

    public const int LockpickTotal = 7;

    public int BrokenPickCount
    {
        get
        {
            int count = 0;
            for (int i = 1; i <= LockpickTotal; i++)
            {
                if (HasFlag($"lockpick_broken_{i}"))
                    count++;
            }
            return count;
        }
    }

    public int PicksLeft => LockpickTotal - BrokenPickCount;

    public void RegisterPickBroken()
    {
        if (DevToolsEnabled && DevInfiniteLockpicks)
            return;

        int next = BrokenPickCount + 1;
        if (next <= LockpickTotal)
            SetFlag($"lockpick_broken_{next}", save: false);
    }

    public void RestoreAllPicks(string reason)
    {
        for (int i = 1; i <= LockpickTotal; i++)
            ClearFlag($"lockpick_broken_{i}", save: false);
        Logger.Info($"[GameState] Lockpicks restored: {reason}.");
    }

    // ------------------------------------------------------------- memory verbs

    public static string VerbDisplayName(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => "Echo",
        MemoryVerb.Anchor => "Anchor",
        MemoryVerb.Trace => "Trace",
        MemoryVerb.Release => "Release",
        _ => "Remember",
    };

    public bool HasVerb(MemoryVerb verb) => verb != MemoryVerb.None && _unlockedVerbs.Contains(verb);

    private static string ClueIdForVerb(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => "way_echo",
        MemoryVerb.Anchor => "way_anchor",
        MemoryVerb.Trace => "way_trace",
        MemoryVerb.Release => "way_release",
        _ => null,
    };

    /// <summary>Keep the story's own lesson for a verb in Notes &amp; Clues.
    /// The room still teaches it in dialogue; this is Mara writing it down so
    /// the player can return to it with J instead of relying on a toast.</summary>
    private void RememberVerbLesson(MemoryVerb verb, bool announce)
    {
        string clueId = ClueIdForVerb(verb);
        if (string.IsNullOrEmpty(clueId) || _unlockedClues.Contains(clueId))
            return;

        if (announce)
        {
            UnlockClue(clueId);
        }
        else
        {
            _unlockedClues.Add(clueId);
            CluesChanged?.Invoke();
        }
    }

    private void BackfillVerbLessons()
    {
        foreach (var verb in new[] { MemoryVerb.Echo, MemoryVerb.Anchor, MemoryVerb.Trace, MemoryVerb.Release })
        {
            if (HasVerb(verb))
                RememberVerbLesson(verb, announce: false);
        }
    }

    /// <summary>Unlock a way of remembering. Silent unlocks are used by save
    /// backfills; the surrounding scene-change/load save persists them.</summary>
    public bool UnlockVerb(MemoryVerb verb, bool announce = true)
    {
        if (verb == MemoryVerb.None || !_unlockedVerbs.Add(verb))
            return false;

        VerbsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        RememberVerbLesson(verb, announce);
        if (announce)
        {
            AudioManager.Play(Sfx.Reveal, -5f, verb == MemoryVerb.Release ? 1.15f : 1f);
            Toast(verb switch
            {
                MemoryVerb.Echo => "You learned Echo (E): hear a memory in the right order.",
                MemoryVerb.Anchor => "You learned Anchor (G): make one thing hold still.",
                MemoryVerb.Trace => "You learned Trace (T): join moments in the order they happened.",
                MemoryVerb.Release => "You learned Release (R): decide what to do with a finished memory.",
                _ => $"You learned {VerbDisplayName(verb)}.",
            });
            SaveGame($"verb unlocked: {verb}");
        }
        return true;
    }

    private void UnlockVerbForShard(int shardIndex, bool announce)
    {
        MemoryVerb verb = shardIndex switch
        {
            2 => MemoryVerb.Echo,
            3 => MemoryVerb.Anchor,
            4 => MemoryVerb.Trace,
            5 => MemoryVerb.Release,
            _ => MemoryVerb.None,
        };
        if (verb != MemoryVerb.None)
            UnlockVerb(verb, announce);
    }

    public void SetActiveVerb(MemoryVerb verb)
    {
        if (verb != MemoryVerb.None && !HasVerb(verb))
            verb = MemoryVerb.None;
        if (ActiveVerb == verb)
            return;
        ActiveVerb = verb;
        VerbsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
    }

    public void RegisterVerbUsed(MemoryVerb verb)
    {
        if (verb == MemoryVerb.None)
            return;
        VerbUses++;
        VerbsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
    }

    // --------------------------------------------------------------- story flags

    public bool HasFlag(string flag) => !string.IsNullOrWhiteSpace(flag) && _storyFlags.Contains(flag);

    /// <summary>Persistent one-way story/puzzle flags for the final act
    /// (anchored objects, sentence completion, ending choice availability).</summary>
    public bool SetFlag(string flag, bool save = true)
    {
        if (string.IsNullOrWhiteSpace(flag) || !_storyFlags.Add(flag))
            return false;
        StoryFlagsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        if (save)
            SaveGame($"flag: {flag}");
        return true;
    }

    public bool ClearFlag(string flag, bool save = true)
    {
        if (string.IsNullOrWhiteSpace(flag) || !_storyFlags.Remove(flag))
            return false;
        StoryFlagsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        if (save)
            SaveGame($"flag cleared: {flag}");
        return true;
    }

    private static int RoomOrder(string room) => room switch
    {
        "Room1" => 1,
        "Room2" => 2,
        "Room3" => 3,
        "Room4" => 4,
        "Room5" => 5,
        "Room6" => 6,
        "Room7" => 7,
        _ => 0,
    };

    /// <summary>
    /// Cross-room practical items are deliberately skippable now: a
    /// fragment is enough to leave a room by, and what Mara did not pick
    /// up stays where it was kept until she comes back for it. So this
    /// backfill no longer derives keys or tools from fragments or
    /// examines — saves from the version where items rode along with the
    /// fragments already carry their flags, and everyone else can step
    /// back and fetch what they missed (sealed rooms keep untaken things
    /// takeable). What remains is pure consistency: proofs that can only
    /// exist if the item was already in her hands.
    /// </summary>
    private void BackfillCrossRoomItemsFromProgress()
    {
        void AddItem(string flag, string clueId)
        {
            if (!HasFlag(flag))
                SetFlag(flag, save: false);
            if (clueId != null && ClueDefinitions.ContainsKey(clueId) && !_unlockedClues.Contains(clueId))
            {
                _unlockedClues.Add(clueId);
                CluesChanged?.Invoke();
            }
        }

        // Remembering the room right does NOT put the little door
        // key in Mara's bag — that inference used to live here,
        // and it meant the key simply arrived with the solved flag,
        // never seen, never touched. Solving only sets the key down
        // on the table beside the globe; her hand still has to close
        // on it. What solving proves is the clue, nothing more. The
        // key in her bag, on the other hand, could only have got
        // there through an honest memory — that direction is proof.
        if (HasFlag("difference_room2_solved") &&
            ClueDefinitions.ContainsKey("hall_key_door") && !_unlockedClues.Contains("hall_key_door"))
        {
            _unlockedClues.Add("hall_key_door");
            CluesChanged?.Invoke();
        }
        if (HasFlag("item_hall_key_door"))
            AddItem("difference_room2_solved", "difference_room");

        // The fine wrench only exists fitted to the set, and the vent
        // latch could only have been picked with it.
        if (HasFlag("item_fine_tension_wrench") || HasFlag("room5_vent_open") ||
            HasFlag("basement_trunk_open"))
            AddItem("item_lockpick_set", "father_lockpicks");

        if (HasFlag("room4_door_opened"))
        {
            AddItem("room4_key_bridge_inserted", null);
            AddItem("room4_key_door_inserted", null);
            AddItem("room4_key_circle_inserted", null);
        }

        // The blackout belongs to the moment Room 5's letters become
        // Mara's. A save already in the garden or beyond lived it before
        // it had flags: mark the power long restored so the wardrobe
        // never goes dark behind them retroactively.
        // But only if she really came through it. Without the flashlight,
        // the hammer or a crossed bridge the blackout is still ahead of
        // her, and calling it over would put all three out of reach.
        bool cameThroughBlackout = HasFlag("item_flashlight") ||
            HasFlag("item_hammer_nails") || HasFlag("basement_battery_taken") ||
            HasFlag("bridge_fixed") || HasFlag("porch_passed") ||
            HasFlag(HedgeMaze.AwakenedFlag) || HasFlag(HedgeMaze.FarSideReachedFlag) ||
            !string.IsNullOrEmpty(CompletedEnding);
        if (!cameThroughBlackout && HasFlag("backup_power_on"))
        {
            // The breaker cannot be reached in the dark without a light, so
            // this "power" was only ever inferred. Give the blackout back.
            ClearFlag("backup_power_on", save: false);
            ClearFlag("blackout_began", save: false);
            ClearFlag("room5_power_restored_seen", save: false);
        }
        if (cameThroughBlackout && (IsShardRecovered(5) || HasFlag("porch_passed") ||
            !string.IsNullOrEmpty(CompletedEnding)))
        {
            AddItem("blackout_began", null);
            AddItem("backup_power_on", null);
            if (HasFlag("blackout_active"))
                ClearFlag("blackout_active", save: false);
        }
        // Power restored is the one fact that ends the dark, however the
        // flags arrived.
        if (HasFlag("backup_power_on") && HasFlag("blackout_active"))
            ClearFlag("blackout_active", save: false);

        // A flicker is a moment, never a saved state — if one ever
        // outlives its second, let it go. And a blackout that "began"
        // without ever arriving (Mara stepped out mid-stutter, or the
        // game closed between the two) is owed a second chance to
        // happen when Room 5 is next entered.
        if (HasFlag("blackout_flickering"))
            ClearFlag("blackout_flickering", save: false);
        if (HasFlag("blackout_began") && !HasFlag("blackout_active") &&
            !HasFlag("backup_power_on"))
            ClearFlag("blackout_began", save: false);

        // The tool cabinet used to keep a stronger battery; it keeps
        // mending tools now. A save that already emptied it is not made
        // to loot it twice.
        if (HasFlag("basement_battery_taken"))
            AddItem("item_hammer_nails", null);

        // Hallway keys used to only ever fit their own holes. Old saves
        // record insertions, not placements; under the old law every
        // recorded insertion was the right bed, so say so.
        void PlaceLegacy(string insertedFlag, string holeFlag, string otherA, string otherB)
        {
            if (HasFlag(insertedFlag) && !HasFlag(otherA) && !HasFlag(otherB))
                AddItem(holeFlag, null);
        }
        PlaceLegacy("room4_key_bridge_inserted", "room4_hole_left_bridge",
            "room4_hole_center_bridge", "room4_hole_right_bridge");
        PlaceLegacy("room4_key_door_inserted", "room4_hole_center_door",
            "room4_hole_left_door", "room4_hole_right_door");
        PlaceLegacy("room4_key_circle_inserted", "room4_hole_right_circle",
            "room4_hole_left_circle", "room4_hole_center_circle");

        // The road journey was renamed when its destination changed.
        // Carry its seen/random decisions over so a returning Mara
        // does not replay a first walk she already made.
        void CopyJourneyFlag(string oldFlag, string newFlag)
        {
            if (HasFlag(oldFlag))
                AddItem(newFlag, null);
        }
        CopyJourneyFlag("journey_seen_Room6ToPorch", "journey_seen_Room6ToHedgeMaze");
        CopyJourneyFlag("journey_random_migraine_rolled_Room6ToPorch", "journey_random_migraine_rolled_Room6ToHedgeMaze");
        CopyJourneyFlag("journey_random_migraine_Room6ToPorch", "journey_random_migraine_Room6ToHedgeMaze");
        CopyJourneyFlag("journey_random_walk_monologue_rolled_Room6ToPorch", "journey_random_walk_monologue_rolled_Room6ToHedgeMaze");
        CopyJourneyFlag("journey_random_walk_monologue_Room6ToPorch", "journey_random_walk_monologue_Room6ToHedgeMaze");

        // A save from before the porch stop was removed may already
        // have passed it. That proof now means the bridge held and
        // Mara had reached the far side of the place beyond it.
        if (HasFlag("porch_passed"))
        {
            AddItem(HedgeMaze.AwakenedFlag, null);
            AddItem(HedgeMaze.FarSideReachedFlag, null);
        }
        if (HasFlag("porch_passed") || HasFlag(HedgeMaze.AwakenedFlag) ||
            HasFlag(HedgeMaze.FarSideReachedFlag) || !string.IsNullOrEmpty(CompletedEnding))
            AddItem("bridge_fixed", null);
    }

    /// <summary>
    /// Older saves may sit at the old "Part 1 End" with rooms completed but
    /// no late fragments/verbs (those collectors did not exist yet). Derive
    /// them from durable progress whenever a room opens or a save loads, so
    /// returning players continue into the finished game instead of a dead end.
    /// </summary>
    public void EnsureFinalActProgress(string roomNameOverride = null)
    {
        // Restoring a Dev Mode snapshot must load the preserved
        // state as-is. In particular, do not let the still-loaded
        // dev location's room order backfill fragments into it;
        // the restored scene's own SceneChanged pass will run the
        // ordinary legacy backfill in its proper room.
        if (_restoringDeveloperSnapshot)
            return;

        // NOTE: room *completion* (the examine set finished) is NOT
        // evidence a fragment was collected — in the current design
        // fragments sit behind puzzles beyond examining (Room 3's
        // jars cannot even be touched until the room is "complete",
        // yet its fragment still sleeps in the last jar). Deriving
        // shards from completion silently granted them and left
        // puzzles standing open. Only standing in a LATER room, or
        // already holding the shard, proves anything now.
        int order = RoomOrder(roomNameOverride ?? CurrentRoomName());

        if (order >= 4 || IsShardRecovered(2))
        {
            if (!IsShardRecovered(2))
                CollectShard(2, null, silent: true);
            UnlockVerb(MemoryVerb.Echo, announce: false);
        }
        if (order >= 5 || IsShardRecovered(3))
        {
            if (!IsShardRecovered(3))
                CollectShard(3, null, silent: true);
            UnlockVerb(MemoryVerb.Anchor, announce: false);
        }
        if (order >= 6 || IsShardRecovered(4))
        {
            if (!IsShardRecovered(4))
                CollectShard(4, null, silent: true);
            UnlockVerb(MemoryVerb.Trace, announce: false);
        }
        if (order >= 7 || IsShardRecovered(5))
        {
            if (!IsShardRecovered(5))
                CollectShard(5, null, silent: true);
            UnlockVerb(MemoryVerb.Release, announce: false);
        }

        BackfillVerbLessons();
        BackfillCrossRoomItemsFromProgress();

        if (CountRecovered() >= MaxShards && !_unlockedClues.Contains("fragment_order"))
        {
            _unlockedClues.Add("fragment_order");
            CluesChanged?.Invoke();
        }
    }

    /// <summary>Record an authored ending as cross-run meta-progress and let
    /// go of the run save, so Continue cannot resurrect a finished Mara.</summary>
    public void FinishRun(string endingId)
    {
        if (string.IsNullOrWhiteSpace(endingId))
            return;
        CompletedEnding = endingId;
        _storyFlags.Add($"ending:{endingId}");
        SetActiveVerb(MemoryVerb.None);
        if (!DeveloperModeActive)
        {
            Settings.Instance?.RecordEnding(endingId);
            // Games saved by hand stay; the autosave of a finished run goes.
            if (_autosaveIsThisRun)
                SaveSlots.Delete(SaveSlots.AutoSlot);
            _autosaveIsThisRun = false;
        }
        else
        {
            Logger.Info($"[GameState] Developer ending '{endingId}' shown without recording it or touching the preserved save.");
        }
        StoryFlagsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
    }

    // ------------------------------------------------------------------- shards

    public static bool ShardCollected(int index)
    {
        return index >= 0 && index < MaxShards && Globals.SHARDS_COLLECTED[index];
    }

    /// <summary>True whether a fragment is carried or already returned in Room 7.</summary>
    public bool IsShardRecovered(int index)
    {
        return index >= 0 && index < MaxShards &&
               (Globals.SHARDS_COLLECTED[index] || System.Array.IndexOf(PlacedShardBySlot, index) >= 0);
    }

    /// <summary>In her bag right now: found, not placed and not lost.</summary>
    public bool IsCarried(int index) =>
        index >= 0 && index < MaxShards && Globals.SHARDS_COLLECTED[index] && !IsFragmentLost(index);

    public int CountCarried()
    {
        int n = 0;
        for (int i = 0; i < MaxShards; i++)
            if (IsCarried(i))
                n++;
        return n;
    }

    public int CountPlaced()
    {
        int n = 0;
        if (Globals.Instance == null)
            return 0;
        for (int i = 0; i < MaxShards; i++)
            if (Globals.Instance.SHARDS_PLACED[i])
                n++;
        return n;
    }

    public int CountRecovered() => CountCarried() + CountPlaced() + LostFragmentCount;

    // ------------------------------------------------- lost in the hedges
    //
    // A lost fragment is still one Mara once found, so everything that asks
    // "has she been there?" keeps its answer. It is only out of her hands:
    // it cannot be placed in the last room, and it counts against the ending.

    private readonly HashSet<int> _lostFragments = new();

    public bool IsFragmentLost(int index) => _lostFragments.Contains(index);
    public int LostFragmentCount => _lostFragments.Count;
    public int FragmentsInHand => MaxShards - _lostFragments.Count;

    public List<int> LostFragments()
    {
        var lost = new List<int>(_lostFragments);
        lost.Sort();
        return lost;
    }

    public bool LoseFragment(int index)
    {
        if (index < 0 || index >= MaxShards || !Globals.SHARDS_COLLECTED[index] || !_lostFragments.Add(index))
            return false;
        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        return true;
    }

    public bool RegainFragment(int index)
    {
        if (!_lostFragments.Remove(index))
            return false;
        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Idempotent shard collection. Records the journal fragment text.
    /// Returns true only the first time (callers use it to gate dialogue/stings).
    /// </summary>
    public bool CollectShard(int index, string fragmentText = null, bool silent = false)
    {
        if (index < 0 || index >= MaxShards)
            return false;

        bool already = Globals.SHARDS_COLLECTED[index] ||
                       System.Array.IndexOf(PlacedShardBySlot, index) >= 0;
        if (string.IsNullOrWhiteSpace(ShardFragments[index]))
        {
            ShardFragments[index] = !string.IsNullOrWhiteSpace(fragmentText)
                ? fragmentText
                : DefaultShardFragments[index];
        }

        if (already)
            return false;

        Globals.SHARDS_COLLECTED[index] = true;
        if (!silent)
        {
            AudioManager.Play(Sfx.ShardCollect, -3f);
            Toast($"{ShardTitles[index]} found ({CountRecovered()}/{MaxShards})");
        }
        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        UnlockVerbForShard(index, announce: !silent);
        if (CountRecovered() >= MaxShards && !_unlockedClues.Contains("fragment_order"))
        {
            if (silent)
            {
                _unlockedClues.Add("fragment_order");
                CluesChanged?.Invoke();
            }
            else
            {
                UnlockClue("fragment_order");
            }
        }
        if (!silent)
            SaveGame($"shard {index} collected");
        return true;
    }

    /// <summary>
    /// Room 7 placement. Prefers the shard matching the slot; falls back to any
    /// carried shard (preserving the original any-order intent) while recording
    /// exactly what went where.
    /// </summary>
    public ShardPlaceResult TryPlaceShard(int slotIndex)
    {
        if (Globals.Instance == null || slotIndex < 0 || slotIndex >= MaxShards)
            return ShardPlaceResult.NoShardCarried;

        if (Globals.Instance.SHARDS_PLACED[slotIndex])
            return ShardPlaceResult.AlreadyPlaced;

        int shard = -1;
        if (Globals.SHARDS_COLLECTED[slotIndex] && !IsFragmentLost(slotIndex))
        {
            shard = slotIndex;
        }
        else
        {
            for (int i = 0; i < MaxShards; i++)
            {
                if (Globals.SHARDS_COLLECTED[i] && !IsFragmentLost(i))
                {
                    shard = i;
                    break;
                }
            }
        }

        if (shard == -1)
            return ShardPlaceResult.NoShardCarried;

        Globals.SHARDS_COLLECTED[shard] = false;
        Globals.Instance.SHARDS_PLACED[slotIndex] = true;
        PlacedShardBySlot[slotIndex] = shard;

        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        SaveGame($"shard {shard} placed in slot {slotIndex}");
        return CountPlaced() >= FragmentsInHand ? ShardPlaceResult.AllPlaced : ShardPlaceResult.Placed;
    }

    /// <summary>
    /// The finished Room 7 is an ordering puzzle, not an any-shard-any-slot
    /// drop: the player chooses an exact fragment for an exact hollow frame,
    /// and may take it back until Release is used.
    /// </summary>
    public ShardPlaceResult TryPlaceSpecificShard(int slotIndex, int shardIndex)
    {
        if (Globals.Instance == null || slotIndex < 0 || slotIndex >= MaxShards ||
            shardIndex < 0 || shardIndex >= MaxShards)
            return ShardPlaceResult.NoShardCarried;

        if (Globals.Instance.SHARDS_PLACED[slotIndex])
            return ShardPlaceResult.AlreadyPlaced;
        if (!Globals.SHARDS_COLLECTED[shardIndex] || IsFragmentLost(shardIndex))
            return ShardPlaceResult.NoShardCarried;

        Globals.SHARDS_COLLECTED[shardIndex] = false;
        Globals.Instance.SHARDS_PLACED[slotIndex] = true;
        PlacedShardBySlot[slotIndex] = shardIndex;

        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        SaveGame($"shard {shardIndex} placed in slot {slotIndex}");
        return CountPlaced() >= FragmentsInHand ? ShardPlaceResult.AllPlaced : ShardPlaceResult.Placed;
    }

    /// <summary>Take a placed fragment back into Mara's hands for rearrangement.</summary>
    public bool TryRemoveShardFromSlot(int slotIndex, out int shardIndex)
    {
        shardIndex = -1;
        if (Globals.Instance == null || slotIndex < 0 || slotIndex >= MaxShards ||
            !Globals.Instance.SHARDS_PLACED[slotIndex])
            return false;

        shardIndex = PlacedShardBySlot[slotIndex];
        if (shardIndex < 0 || shardIndex >= MaxShards)
            shardIndex = slotIndex; // tolerate very old saves with only placed booleans

        Globals.Instance.SHARDS_PLACED[slotIndex] = false;
        PlacedShardBySlot[slotIndex] = -1;
        Globals.SHARDS_COLLECTED[shardIndex] = true;

        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        SaveGame($"shard {shardIndex} removed from slot {slotIndex}");
        return true;
    }

    /// <summary>All six frames filled in the order Mara lived them.</summary>
    public bool FragmentsInOrder()
    {
        if (Globals.Instance == null || CountPlaced() < FragmentsInHand)
            return false;
        for (int i = 0; i < MaxShards; i++)
        {
            // A lost piece leaves its own frame hollow.
            if (PlacedShardBySlot[i] != (IsFragmentLost(i) ? -1 : i))
                return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ journal

    public void LogEcho(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        line = line.Trim();
        if (EchoLog.Count > 0 && EchoLog[^1] == line)
            return;

        EchoLog.Add(line);
        while (EchoLog.Count > 80)
            EchoLog.RemoveAt(0);
    }

    // --------------------------------------------------------------------- misc

    public void Toast(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            ToastRequested?.Invoke(text);
    }

    public string StatsSummary()
    {
        int total = (int)PlayTimeSeconds;
        return $"Time in the House: {total / 3600}:{total / 60 % 60:00}:{total % 60:00}   ·   Examined: {ExaminesPerformed}   ·   " +
               $"Retries: {Retries}   ·   Powers used: {VerbUses}   ·   Memory: {TierDisplayName(CurrentTier)}   ·   Clues found: {_unlockedClues.Count}";
    }

    // --------------------------------------------------------- developer tools

    // Developer tools are ordinary run state, never saved and never
    // part of the game's own manners. They start open for testing;
    // the master switch gates the rest: a coordinate readout, a free
    // camera that leaves Mara's body behind, a free flashlight,
    // walking straight through the hedges, and a plan of the place.
    private bool _devToolsEnabled = true;
    private bool _devShowCoordinates = true;
    private bool _devHideHud;
    private bool _devFreeCamera;
    private bool _devFreeFlashlight;
    private bool _devNoClip;
    private bool _devInfiniteLockpicks;
    private bool _devInfiniteFlashlightBattery;
    private bool _devShowMap = true;
    private bool _devMouseCamera = true;
    private bool _devMouseLight = false;
    private float _devFlashlightScale = 1f;
    private float _devFlashlightHandScale = 1f;
    private float _devMouseSensitivity = 0.25f;

    public event Action DeveloperToolsChanged;

    /// <summary>The toolset belongs to Dev Mode alone: an ordinary run never
    /// sees the map, the coordinates or the mouse-turned camera.</summary>
    public bool DevToolsEnabled => DeveloperModeActive && _devToolsEnabled;
    public bool DevShowCoordinates => _devShowCoordinates;
    public bool DevHideHud => _devHideHud;
    public bool DevFreeCamera => _devFreeCamera;
    public bool DevFreeFlashlight => _devFreeFlashlight;
    public bool DevNoClip => _devNoClip;
    public bool DevInfiniteLockpicks => _devInfiniteLockpicks;
    public bool DevInfiniteFlashlightBattery => _devInfiniteFlashlightBattery;
    public bool DevShowMap => _devShowMap;
    public bool DevMouseCamera => _devMouseCamera;
    public bool DevMouseLight => _devMouseLight;
    public float DevFlashlightScale => _devFlashlightScale;
    public float DevFlashlightHandScale => _devFlashlightHandScale;
    public float DevMouseSensitivity => _devMouseSensitivity;

    /// <summary>Turn the whole toolset on or off. Everything the
    /// maze reads is gated on this, so one switch puts everything
    /// back the way the game is meant to be played.</summary>
    public void SetDevToolsEnabled(bool value)
    {
        if (_devToolsEnabled == value)
            return;
        _devToolsEnabled = value;
        DeveloperToolsChanged?.Invoke();
    }

    public void SetDevShowCoordinates(bool value) => SetDevFlag(ref _devShowCoordinates, value);
    public void SetDevHideHud(bool value) => SetDevFlag(ref _devHideHud, value);
    public void SetDevFreeCamera(bool value) => SetDevFlag(ref _devFreeCamera, value);
    public void SetDevFreeFlashlight(bool value) => SetDevFlag(ref _devFreeFlashlight, value);
    public void SetDevNoClip(bool value) => SetDevFlag(ref _devNoClip, value);
    public void SetDevInfiniteLockpicks(bool value) => SetDevFlag(ref _devInfiniteLockpicks, value);
    public void SetDevInfiniteFlashlightBattery(bool value) => SetDevFlag(ref _devInfiniteFlashlightBattery, value);
    public void SetDevShowMap(bool value) => SetDevFlag(ref _devShowMap, value);
    public void SetDevMouseCamera(bool value) => SetDevFlag(ref _devMouseCamera, value);
    public void SetDevMouseLight(bool value) => SetDevFlag(ref _devMouseLight, value);

    /// <summary>How big the torch's circle of light is, for a
    /// developer who wants to see the whole hedge at once.</summary>
    public void SetDevFlashlightScale(float value)
    {
        float clamped = Mathf.Clamp(value, 0.5f, 3f);
        if (Mathf.IsEqualApprox(clamped, _devFlashlightScale))
            return;
        _devFlashlightScale = clamped;
        DeveloperToolsChanged?.Invoke();
    }

    /// <summary>Developer-only size multiplier for the separate hand
    /// sprite that holds the flashlight. The default game art is unchanged.</summary>
    public void SetDevFlashlightHandScale(float value)
    {
        float clamped = Mathf.Clamp(value, 0.55f, 2.2f);
        if (Mathf.IsEqualApprox(clamped, _devFlashlightHandScale))
            return;
        _devFlashlightHandScale = clamped;
        DeveloperToolsChanged?.Invoke();
    }

    /// <summary>Mouse-turn multiplier for testing only. At 1× the maze
    /// uses its current default turn response; this never changes the
    /// player's ordinary settings.</summary>
    public void SetDevMouseSensitivity(float value)
    {
        float clamped = Mathf.Clamp(value, 0.25f, 3f);
        if (Mathf.IsEqualApprox(clamped, _devMouseSensitivity))
            return;
        _devMouseSensitivity = clamped;
        DeveloperToolsChanged?.Invoke();
    }

    private void SetDevFlag(ref bool field, bool value)
    {
        if (field == value)
            return;
        field = value;
        DeveloperToolsChanged?.Invoke();
    }

    // --------------------------------------------------------- developer mode

    /// <summary>Begin a throwaway testing session. The current
    /// preserved-memory file (if any) is copied into memory first;
    /// while DeveloperModeActive is true, SaveGame is suppressed,
    /// finished rooms do not seal, and ending bookkeeping does
    /// not touch the real save/settings progress.</summary>
    public bool BeginDeveloperSession()
    {
        if (DeveloperModeActive)
            return true;
        if (Globals.Instance == null)
            return false;

        // The run being played, kept aside. From the main menu there is none.
        _developerSnapshotJson = SceneManager.Instance?.CurrentScene != null ? WriteRun(autosave: true) : string.Empty;
        DeveloperModeActive = true;
        _devToolsEnabled = true; // every session starts with the tools in hand
        DeveloperModeChanged?.Invoke();
        Logger.Info("[GameState] Developer mode began; this session will not be saved.");
        return true;
    }

    /// <summary>Leave Dev Mode and put the preserved memory back
    /// exactly as it was. Returns the restored save's scene, or
    /// null when there was no preserved save to return to.</summary>
    public string EndDeveloperSession()
    {
        if (!DeveloperModeActive)
            return null;

        string run = _developerSnapshotJson;
        _developerSnapshotJson = string.Empty;
        DeveloperModeActive = false;
        DeveloperModeChanged?.Invoke();

        if (!string.IsNullOrEmpty(run))
        {
            _restoringDeveloperSnapshot = true;
            try
            {
                return ReadRun(run);
            }
            finally
            {
                _restoringDeveloperSnapshot = false;
            }
        }

        NewGameStateOnly();
        CutscenePending = false;
        _pendingStartScene = null;
        AudioManager.Instance?.SetCorruption01(0f);
        CorruptionChanged?.Invoke(0, CurrentTier);
        ShardsChanged?.Invoke();
        VerbsChanged?.Invoke();
        StoryFlagsChanged?.Invoke();
        CluesChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        Logger.Info("[GameState] Developer mode ended; there was no preserved save to restore.");
        return null;
    }

    /// <summary>Reset this throwaway session and put every carried
    /// thing in Mara's Bag for one location: all six fragments,
    /// the photograph, every practical item and the negatives,
    /// all four Memory Verbs and clues, no MEMORY
    /// damage, and seven sound lockpicks. The destination's own
    /// puzzle-solved flags are not set, so its mechanic remains
    /// there to be tested.</summary>
    public bool PrepareDeveloperLocation(string scenePath)
    {
        if (string.IsNullOrWhiteSpace(scenePath) || Globals.Instance == null)
            return false;
        if (!DeveloperModeActive && !BeginDeveloperSession())
            return false;

        NewGameStateOnly();
        CutscenePending = false;
        _pendingStartScene = null;
        _fragmentDisplayOrder = ShuffledDisplayOrder();
        _furthestScenePath = scenePath;

        for (int i = 0; i < MaxShards; i++)
            CollectShard(i, silent: true);
        Globals.Instance.PHOTO1_COLLECTED = true;

        string[] carriedFlags =
        [
            "item_hairpin",
            "item_hall_key_bridge",
            "item_hall_key_door",
            "item_hall_key_circle",
            "item_lockpick_set",
            "item_fine_tension_wrench",
            "item_flashlight",
            "item_hammer_nails",
            "item_iron_cellar_key",
            "basement_negatives_taken",
        ];
        foreach (string flag in carriedFlags)
            SetFlag(flag, save: false);

        foreach (var verb in new[] { MemoryVerb.Echo, MemoryVerb.Anchor, MemoryVerb.Trace, MemoryVerb.Release })
            UnlockVerb(verb, announce: false);

        foreach (string clueId in ClueDefinitions.Keys)
        {
            if (!_unlockedClues.Contains(clueId))
                _unlockedClues.Add(clueId);
        }

        string file = FileNameOf(scenePath);
        if (file is "hedge_maze.tscn" or "journey_to_hedge_maze.tscn" or "room_7.tscn")
        {
            // A dev jump into the walls is for testing the body and
            // the place immediately, not replaying the pass-out.
            SetFlag("bridge_fixed", save: false);
            SetFlag(HedgeMaze.AwakenedFlag, save: false);
            ClearFlag(HedgeMaze.IntroPendingFlag, save: false);
            if (file == "room_7.tscn")
                SetFlag(HedgeMaze.FarSideReachedFlag, save: false);
        }

        RestoreAllPicks("developer location jump");
        Globals.Instance.CORRUPTION_COUNT = 0;
        AudioManager.Instance?.SetCorruption01(0f);
        CorruptionChanged?.Invoke(0, CurrentTier);
        ShardsChanged?.Invoke();
        VerbsChanged?.Invoke();
        StoryFlagsChanged?.Invoke();
        CluesChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        Logger.Info($"[GameState] Developer location prepared with a full Bag: {scenePath}");
        return true;
    }

    /// <summary>Main-menu Dev Mode entry: prepare the same full
    /// loadout and remember the chosen place for GameManager.</summary>
    public bool PrepareDeveloperStart(string scenePath)
    {
        if (!PrepareDeveloperLocation(scenePath))
            return false;
        _pendingStartScene = scenePath;
        return true;
    }

    // ------------------------------------------------------------- save / load

    /// <summary>Whether there is an autosave (or anything else) in slot 1.</summary>

    /// <summary>Set by NewGame only; GameUI plays the post-Play memory cutscene
    /// when Room 1 first opens, then consumes it. Never set by Continue/loads,
    /// and deliberately not part of the save file.</summary>
    public bool CutscenePending { get; private set; }

    public bool ConsumeCutscenePending()
    {
        bool pending = CutscenePending;
        CutscenePending = false;
        return pending;
    }

    public void NewGame()
    {
        if (DeveloperModeActive)
        {
            DeveloperModeActive = false;
            _developerSnapshotJson = string.Empty;
            DeveloperModeChanged?.Invoke();
        }
        Globals.Instance?.ResetRunState();
        RoomExamineTracker.ResetProgress();
        Room1Puzzle.ResetSavedState();
        Room2Puzzle.ResetSavedState();

        for (int i = 0; i < MaxShards; i++)
        {
            ShardFragments[i] = string.Empty;
            PlacedShardBySlot[i] = -1;
        }
        EchoLog.Clear();
        _unlockedClues.Clear();
        _unlockedVerbs.Clear();
        _storyFlags.Clear();
        ResetFlashlightBatteryState();
        ActiveVerb = MemoryVerb.None;
        CompletedEnding = string.Empty;
        VerbUses = 0;
        PlayerNotes = string.Empty;
        _lostFragments.Clear();
        HedgeMaze.ClearPendingReturn();
        ForgetMoments();
        _shattered = false;
        _roomsCompleted.Clear();
        _hintLevelByRoom.Clear();
        PlayTimeSeconds = 0;
        ExaminesPerformed = 0;
        CorruptionPeak = 0;
        _clickCorruptionDebt = 0f;
        _lastLooseClickScene = string.Empty;
        _lastLooseClickMsec = 0;
        _pendingStartScene = null;
        _furthestScenePath = string.Empty;
        _fragmentDisplayOrder = ShuffledDisplayOrder();

        AudioManager.Instance?.SetCorruption01(0f);
        CorruptionChanged?.Invoke(0, CorruptionTier.Calm);
        ShardsChanged?.Invoke();
        VerbsChanged?.Invoke();
        StoryFlagsChanged?.Invoke();
        _autosaveIsThisRun = false;
        SceneManager.BeginRunAt(string.Empty);
        CutscenePending = true;
        Logger.Info("GameState: new game.");
    }

    // True once slot 1 holds this very run, so that an ending never throws
    // away a game it has nothing to do with.
    private bool _autosaveIsThisRun;

    /// <summary>The autosave: called after everything worth keeping. Always
    /// slot 1, and nothing at all when the player has switched it off.</summary>
    public void SaveGame(string reason = "")
    {
        KeepMoment();
        if (Globals.Instance == null || !Settings.AutoSaveOrDefault())
            return;
        if (DeveloperModeActive)
        {
            Logger.Debug($"GameState: save suppressed in developer mode ({reason}).");
            return;
        }
        if (!SaveSlots.Write(SaveSlots.AutoSlot, WriteRun(autosave: true)))
            return;
        _autosaveIsThisRun = true;
        Saved?.Invoke();
        Logger.Debug($"GameState: saved ({reason}).");
    }

    /// <summary>A save the player asked for, in the slot they chose.</summary>
    public bool SaveToSlot(int slot)
    {
        if (Globals.Instance == null || DeveloperModeActive || !SaveSlots.Write(slot, WriteRun(autosave: false)))
            return false;
        if (slot == SaveSlots.AutoSlot)
            _autosaveIsThisRun = false; // this one is kept, even after an ending
        return true;
    }

    private string WriteRun(bool autosave, bool withMoments = true)
    {
        var data = new Dictionary
        {
            ["version"] = 3,
            ["autosave"] = autosave,
            ["flashlight_charge"] = _flashlightCharge,
            ["scene"] = SceneManager.CurrentScenePath ?? string.Empty,
            ["corruption"] = Globals.Instance.CORRUPTION_COUNT,
            ["photo1"] = Globals.Instance.PHOTO1_COLLECTED,
            ["playtime"] = PlayTimeSeconds,
            ["saved_at"] = Time.GetDatetimeStringFromSystem(),
            ["examines"] = ExaminesPerformed,
            ["corruption_peak"] = CorruptionPeak,
            ["click_corruption_debt"] = _clickCorruptionDebt,
            ["progress"] = RoomExamineTracker.ExportProgress(),
        };

        var shardsCollected = new Array<bool>();
        var shardsPlaced = new Array<bool>();
        var placedBySlot = new Array<int>();
        var fragments = new Array<string>();
        for (int i = 0; i < MaxShards; i++)
        {
            shardsCollected.Add(Globals.SHARDS_COLLECTED[i]);
            shardsPlaced.Add(Globals.Instance.SHARDS_PLACED[i]);
            placedBySlot.Add(PlacedShardBySlot[i]);
            fragments.Add(ShardFragments[i] ?? string.Empty);
        }
        data["shards_collected"] = shardsCollected;
        data["shards_placed"] = shardsPlaced;
        data["placed_by_slot"] = placedBySlot;
        data["fragments"] = fragments;

        var displayOrder = new Array<int>();
        foreach (int shardIndex in FragmentDisplayOrder)
            displayOrder.Add(shardIndex);
        data["fragment_display_order"] = displayOrder;

        var rooms = new Array<string>();
        foreach (var r in _roomsCompleted)
            rooms.Add(r);
        data["rooms_completed"] = rooms;

        var echoes = new Array<string>();
        foreach (var e in EchoLog)
            echoes.Add(e);
        data["echoes"] = echoes;

        var clues = new Array<string>();
        foreach (var c in _unlockedClues)
            clues.Add(c);
        data["clues"] = clues;
        data["player_notes"] = PlayerNotes;

        var lost = new Array<int>();
        foreach (int fragment in _lostFragments)
            lost.Add(fragment);
        data["lost_fragments"] = lost;

        // Where Mara stands inside the hedge walls (absent everywhere else).
        if (FileNameOf(SceneManager.CurrentScenePath ?? string.Empty) == "hedge_maze.tscn" &&
            HedgeMaze.TryGetSavePose(out Vector2 mazePosition, out float mazeYaw))
            data["maze_pose"] = new Array<float> { mazePosition.X, mazePosition.Y, mazeYaw };

        var verbs = new Array<string>();
        foreach (var verb in _unlockedVerbs)
            verbs.Add(verb.ToString());
        data["verbs"] = verbs;

        var flags = new Array<string>();
        foreach (var flag in _storyFlags)
            flags.Add(flag);
        data["story_flags"] = flags;
        data["verb_uses"] = VerbUses;
        data["completed_ending"] = CompletedEnding;
        data["furthest_scene"] = _furthestScenePath;

        if (withMoments)
            WriteMoments(data);
        return Json.Stringify(data);
    }

    /// <summary>Older saves can still name the removed porch stop.
    /// A Mara who had passed it belongs in the last room; one who
    /// was merely standing there belongs at the hedge-maze waking
    /// that replaced it. The old road journey gets its new shell.</summary>
    private string MigrateRemovedPorchScene(string scenePath)
    {
        if (string.IsNullOrWhiteSpace(scenePath))
            return scenePath;

        string file = FileNameOf(scenePath);
        if (file == "journey_to_porch.tscn")
            return "res://scenes/world/journey_to_hedge_maze.tscn";

        if (file == "porch_447.tscn")
        {
            _storyFlags.Add("bridge_fixed");
            if (HasFlag("porch_passed"))
            {
                _storyFlags.Add(HedgeMaze.AwakenedFlag);
                _storyFlags.Add(HedgeMaze.FarSideReachedFlag);
                _storyFlags.Remove(HedgeMaze.IntroPendingFlag);
                return "res://scenes/world/room_7.tscn";
            }
            if (!HasFlag(HedgeMaze.AwakenedFlag))
                _storyFlags.Add(HedgeMaze.IntroPendingFlag);
            return "res://scenes/world/hedge_maze.tscn";
        }

        if (file == "room_7.tscn")
        {
            _storyFlags.Add("bridge_fixed");
            _storyFlags.Add(HedgeMaze.AwakenedFlag);
            _storyFlags.Add(HedgeMaze.FarSideReachedFlag);
            _storyFlags.Remove(HedgeMaze.IntroPendingFlag);
        }
        return scenePath;
    }

    /// <summary>Loads one slot; returns the scene to open, or null.</summary>
    private string LoadGame(int slot)
    {
        if (DeveloperModeActive)
        {
            DeveloperModeActive = false;
            _developerSnapshotJson = string.Empty;
            DeveloperModeChanged?.Invoke();
        }
        string scene = SaveSlots.ReadText(slot) is { } text && Globals.Instance != null ? ReadRun(text) : null;
        _autosaveIsThisRun = scene != null && SaveSlots.Read(slot) is { Autosave: true };
        return scene;
    }

    /// <summary>Puts a saved run back into Globals and the trackers.</summary>
    private string ReadRun(string text)
    {
        var parsed = Json.ParseString(text);
        if (parsed.VariantType != Variant.Type.Dictionary ||
            parsed.AsGodotDictionary() is not Dictionary data)
        {
            Logger.Error("GameState: save file is unreadable; starting fresh is recommended.");
            return null;
        }

        NewGameStateOnly();

        Globals.Instance.CORRUPTION_COUNT = Get(data, "corruption", 0).AsInt32();
        if (Globals.Instance.CORRUPTION_COUNT >= ShatterThreshold)
            Globals.Instance.CORRUPTION_COUNT = 13; // never load straight into the ending
        _shattered = false;
        Globals.Instance.PHOTO1_COLLECTED = Get(data, "photo1", false).AsBool();
        ReadMoments(data);
        PlayTimeSeconds = Get(data, "playtime", 0).AsDouble();
        ExaminesPerformed = Get(data, "examines", 0).AsInt32();
        CorruptionPeak = Get(data, "corruption_peak", Globals.Instance.CORRUPTION_COUNT).AsInt32();
        _clickCorruptionDebt = Mathf.Clamp((float)Get(data, "click_corruption_debt", 0).AsDouble(), 0f, 0.999f);

        ApplyBoolArray(data, "shards_collected", Globals.SHARDS_COLLECTED);
        var placedCopy = new Array<bool>(Globals.Instance.SHARDS_PLACED);
        ApplyBoolArray(data, "shards_placed", placedCopy);
        Globals.Instance.SHARDS_PLACED = placedCopy;

        if (Get(data, "placed_by_slot").VariantType == Variant.Type.Array)
        {
            var arr = data["placed_by_slot"].AsGodotArray();
            for (int i = 0; i < MaxShards && i < arr.Count; i++)
                PlacedShardBySlot[i] = arr[i].AsInt32();
        }

        if (Get(data, "fragments").VariantType == Variant.Type.Array)
        {
            var arr = data["fragments"].AsGodotArray();
            for (int i = 0; i < MaxShards && i < arr.Count; i++)
                ShardFragments[i] = arr[i].AsString();
        }

        if (Get(data, "fragment_display_order").VariantType == Variant.Type.Array)
        {
            var arr = data["fragment_display_order"].AsGodotArray();
            var loaded = new int[MaxShards];
            for (int i = 0; i < MaxShards && i < arr.Count; i++)
                loaded[i] = arr[i].AsInt32();
            if (IsValidDisplayOrder(loaded))
                _fragmentDisplayOrder = loaded;
        }
        if (_fragmentDisplayOrder == null)
            _fragmentDisplayOrder = ShuffledDisplayOrder();

        if (Get(data, "rooms_completed").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["rooms_completed"].AsGodotArray())
                _roomsCompleted.Add(v.AsString());
        }

        if (Get(data, "echoes").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["echoes"].AsGodotArray())
                LogEcho(v.AsString());
        }

        if (Get(data, "clues").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["clues"].AsGodotArray())
            {
                string id = v.AsString();
                if (ClueDefinitions.ContainsKey(id) && !_unlockedClues.Contains(id))
                    _unlockedClues.Add(id);
            }
        }
        PlayerNotes = Get(data, "player_notes", string.Empty).AsString();

        if (Get(data, "lost_fragments").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["lost_fragments"].AsGodotArray())
            {
                int fragment = v.AsInt32();
                if (fragment >= 0 && fragment < MaxShards)
                    _lostFragments.Add(fragment);
            }
        }
        if (Get(data, "verbs").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["verbs"].AsGodotArray())
            {
                if (Enum.TryParse<MemoryVerb>(v.AsString(), out var verb) && verb != MemoryVerb.None)
                    _unlockedVerbs.Add(verb);
            }
        }
        ActiveVerb = MemoryVerb.None;

        if (Get(data, "story_flags").VariantType == Variant.Type.Array)
        {
            foreach (var v in data["story_flags"].AsGodotArray())
                _storyFlags.Add(v.AsString());
        }
        // Repair runs saved in the middle of the blackout speech, before the
        // cabinet was remembered together with the dark.
        if (HasFlag("blackout_active"))
            _storyFlags.Add("blackout_remembered_cabinet");
        // Older saves counted seconds in a cell and spare cells beside it.
        _flashlightCharge = Mathf.Clamp((float)Get(data, "flashlight_charge",
            Get(data, "flashlight_cell_seconds", 180f).AsDouble() / 180.0).AsDouble(), 0f, 1f);
        if (_flashlightCharge <= 0f && HasFlag("house_flashlight_off"))
            _storyFlags.Add(FlashlightRechargingFlag);
        _flashlightLowWarningPlayed = FlashlightBatteryLow;
        _flashlightFlickerCountdown = 0f;
        _flashlightFlickerOffLeft = 0f;
        _flashlightFlickerOff = false;
        VerbUses = Get(data, "verb_uses", 0).AsInt32();
        CompletedEnding = Get(data, "completed_ending", string.Empty).AsString();
        _furthestScenePath = Get(data, "furthest_scene", string.Empty).AsString();
        CluesChanged?.Invoke();
        VerbsChanged?.Invoke();
        StoryFlagsChanged?.Invoke();

        if (Get(data, "progress").VariantType == Variant.Type.Dictionary)
            RoomExamineTracker.ImportProgress(data["progress"].AsGodotDictionary());

        string scene = MigrateRemovedPorchScene(Get(data, "scene", string.Empty).AsString());
        SceneManager.BeginRunAt(scene);
        _furthestScenePath = MigrateRemovedPorchScene(_furthestScenePath);
        // Older saves never recorded progress depth: the room a save opens
        // in is, at minimum, as far as its Mara ever got.
        if (string.IsNullOrWhiteSpace(_furthestScenePath) && IsMainPathScene(scene))
            _furthestScenePath = scene;

        if (Get(data, "maze_pose").VariantType == Variant.Type.Array)
        {
            var pose = data["maze_pose"].AsGodotArray();
            if (pose.Count >= 3)
                HedgeMaze.ArmReturn(new Vector2((float)pose[0].AsDouble(), (float)pose[1].AsDouble()),
                    (float)pose[2].AsDouble());
        }

        BackfillCluesFromProgress();
        // Derive legacy final-act progress from the room this save
        // actually opens in, never from whatever scene happened to
        // be loaded before LoadGame was called (notably a Dev Mode
        // test location being restored away from).
        EnsureFinalActProgress(RoomNameForScene(scene));

        AudioManager.Instance?.SetCorruption01(Corruption01);
        CorruptionChanged?.Invoke(Globals.Instance.CORRUPTION_COUNT, CurrentTier);
        ShardsChanged?.Invoke();
        ObjectiveChanged?.Invoke();
        Logger.Info($"GameState: loaded save (scene: {scene}).");
        return string.IsNullOrWhiteSpace(scene) ? null : scene;
    }

    private static void ApplyBoolArray(Dictionary data, string key, Array<bool> target)
    {
        if (Get(data, key).VariantType != Variant.Type.Array)
            return;

        var arr = data[key].AsGodotArray();
        for (int i = 0; i < target.Count && i < arr.Count; i++)
            target[i] = arr[i].AsBool();
    }

    /// <summary>Reset like NewGame but keep the save file we are about to load.</summary>
    private void NewGameStateOnly()
    {
        Globals.Instance?.ResetRunState();
        RoomExamineTracker.ResetProgress();
        Room1Puzzle.ResetSavedState();
        Room2Puzzle.ResetSavedState();
        for (int i = 0; i < MaxShards; i++)
        {
            ShardFragments[i] = string.Empty;
            PlacedShardBySlot[i] = -1;
        }
        EchoLog.Clear();
        _unlockedClues.Clear();
        _unlockedVerbs.Clear();
        _storyFlags.Clear();
        ResetFlashlightBatteryState();
        ActiveVerb = MemoryVerb.None;
        CompletedEnding = string.Empty;
        VerbUses = 0;
        PlayerNotes = string.Empty;
        _lostFragments.Clear();
        HedgeMaze.ClearPendingReturn();
        ForgetMoments();
        _furthestScenePath = string.Empty;
        _fragmentDisplayOrder = null;
        _shattered = false;
        _roomsCompleted.Clear();
        _hintLevelByRoom.Clear();
        PlayTimeSeconds = 0;
        ExaminesPerformed = 0;
        CorruptionPeak = 0;
        _clickCorruptionDebt = 0f;
        _lastLooseClickScene = string.Empty;
        _lastLooseClickMsec = 0;
    }

    // ------------------------------------------------------------ continue flow

    /// <summary>Menu → Continue: load now, remember which room to open in GameManager.</summary>
    public bool PrepareContinue(int slot)
    {
        _pendingStartScene = LoadGame(slot);
        return _pendingStartScene != null;
    }

    public string ConsumeStartScene(string fallback)
    {
        string scene = _pendingStartScene;
        _pendingStartScene = null;
        return string.IsNullOrWhiteSpace(scene) ? fallback : scene;
    }
}
