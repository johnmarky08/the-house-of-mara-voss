using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The whole overlay layer of the game (autoload, CanvasLayer 90, Always):
///  * HUD — current objective, clarity pips, memory-integrity meter, shards.
///  * Corruption screen overlay (shader) driven by GameState corruption.
///  * Pause menu, Settings panel, Memory Journal (fragments + echoes), toasts.
///  * Global input: pause/journal/hint/clarity keys, one room-specific Tab
///    marker, guided first-time HUD callouts, and dialogue advance forwarding
///    (Dialogue lives in a SubViewport whose
///    _Input is not guaranteed to receive root input, so we forward clicks).
/// Everything is built in code so no .tscn surgery was needed. Context-aware:
/// HUD only inside the GameManager scene, a lone Settings button on the main
/// menu, nothing over the intro cinematic.
/// </summary>
public partial class GameUI : CanvasLayer
{
    public static GameUI Instance { get; private set; }

    /// <summary>The original New Game screening runs over the bedroom before Mara wakes.</summary>
    public bool IsOpeningCutscenePlaying => _cutscenePlaying && _activeShots == null;

    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private const string CorruptionShaderPath = "res://assets/shaders/corruption.gdshader";
    private const string HeldInspectionLightShaderPath = "res://assets/shaders/held_inspection_light.gdshader";
    private const string MainMenuScenePath = "res://scenes/ui/main_menu.tscn";
    private const string GameManagerScenePath = "res://scenes/managers/game_manager.tscn";

    private Font _font;
    private readonly List<Control> _menuCenters = new();

    // HUD
    private Control _hud;
    private Control _topHud;
    private Control _objectivePanel;
    private Control _statusPanel;
    private TextureRect _gameplayTorchHand;
    private TextureRect _gameplayTorchLensIndicator;
    private float _torchHandWalkTime;
    private Vector2 _torchHandSway;
    private Label _controlsLabel;
    private Button _mazeJournalButton;
    private float _topHudHoldTimer;
    private float _topHudAlpha;
    private const float TopHudHoldSeconds = 2.4f;
    private const float GameplayHudScale = 0.70f;
    private const float MenuUiScale = 0.80f;
    private const float TopHudFadeInSeconds = 0.16f;
    private const float TopHudFadeOutSeconds = 0.22f;
    private Label _objectiveLabel;
    private Label _integrityLabel;
    private ProgressBar _integrityBar;
    private HBoxContainer _clarityPips;
    private Label _shardLabel;
    private Label _flashlightBatteryLabel;
    private HBoxContainer _flashlightBatteryBars;

    // Bag / inventory (global replacement for the old per-room inventory sprites)
    private Button _bagButton;
    private Button _clarityButton;
    private Label _clarityButtonCount;
    private Control _bagPanel;
    private GridContainer _bagGrid;
    private Label _bagSummary;
    private Label _bagDetailTitle;
    private Label _bagDetailStatus;
    private RichTextLabel _bagDetailBody;
    private GridContainer _bagItemGrid;
    private Label _bagItemsLabel;
    private Label _bagVerbsLabel;
    private int _bagSelectedIndex = -1;
    private string _bagSelectedItemId = string.Empty;
    private bool _openedBagFromPause;

    private static readonly string[] BagShortNames =
    [
        "Brass Key",
        "Photograph",
        "Preserved Names",
        "Hallway Sentence",
        "Unsent Apology",
        "Last Afternoon",
    ];
    private static readonly string[] BagIconPaths =
    [
        "res://assets/images/fragments/brass_key.png",
        "res://assets/images/fragments/photograph.png",
        "res://assets/images/fragments/preserved_names_jar.png",
        "res://assets/images/fragments/hallway_sentence_frame.png",
        "res://assets/images/fragments/unsent_apology_letter.png",
        "res://assets/images/fragments/last_afternoon_apple.png",
    ];

    /// <summary>One practical, non-fragment thing Mara is carrying (or
    /// has put into the lock it belongs to), ready to draw as its own
    /// illustrated Bag card and detail page.</summary>
    private sealed class PracticalItemView
    {
        public string Id { get; }
        public string Name { get; }
        public string IconPath { get; }
        public string CardStatus { get; }
        public string DetailStatus { get; }
        public string Body { get; }
        public bool InBag { get; }

        public PracticalItemView(
            string id,
            string name,
            string iconPath,
            string cardStatus,
            string detailStatus,
            string body,
            bool inBag = true)
        {
            Id = id;
            Name = name;
            IconPath = iconPath;
            CardStatus = cardStatus;
            DetailStatus = detailStatus;
            Body = body;
            InBag = inBag;
        }
    }

    private Label _toastLabel;
    private PanelContainer _toastPanel;
    private Control _controlsChip;
    private Tween _toastTween;
    private double _toastUntilMsec;

    // Back navigation (puzzle -> room, room -> previous room)
    private Button _backButton;

    // Forward navigation ("go back to the new room") + Recollection offer
    private Button _forwardButton;
    private string _forwardTargetPath = string.Empty;
    private string _forwardCacheKey = string.Empty;
    private Button _rememberButton;
    private bool _recollectionOfferedThisArming;

    // Memory Verb bar (Echo / Anchor / Trace / Release)
    private PanelContainer _verbPanel;
    private Tween _memoryBarTween;
    private float _memoryBarTargetWidth = -1f;
    private Button _verbToggleButton;
    private Label _memoryEmptyLabel;
    private bool _memoryVerbBarExpanded;

    // First-time, click-through HUD callouts for the prologue and the maze.
    private Control _hudTourLayer;
    private Control _hudTourShade;
    private Line2D _hudTourLeader;
    private Line2D _hudTourArrowUpper;
    private Line2D _hudTourArrowLower;
    private ColorRect[] _hudTourFrame = Array.Empty<ColorRect>();
    private PanelContainer _hudTourCallout;
    private Label _hudTourTitle;
    private Label _hudTourBody;
    private Label _hudTourContinue;
    private int _hudTourStep;
    private bool _hudTourShowing;
    private bool _hudTourIsMaze;
    private MemoryVerb _lastActiveMemoryVerb = MemoryVerb.None;
    private readonly System.Collections.Generic.Dictionary<MemoryVerb, Button> _verbButtons = new();

    // Authored endings (Waking / Kept House)
    private Control _endingRoot;
    private TextureRect _endingImage;
    private ColorRect _endingFade;
    private ColorRect _endingLidTop;
    private ColorRect _endingLidBottom;
    private Tween _endingLidTween;
    private float _endingEyelidOpen = 1f;
    private Label _endingTitle;
    private Label _endingCaption;
    private Label _endingStats;
    private Button _endingReturnButton;
    private Tween _endingTween;
    private bool _endingPlaying;
    private bool _endingAdvanceRequested;
    private bool _endingSkipRequested;
    private string _endingId = string.Empty;
    private string _backTargetPath = string.Empty;
    private string _navSceneCachePath = string.Empty;

    // Post-Play memory cutscene
    private Control _cutsceneRoot;
    private TextureRect _cutsceneImage;

    // Bad ending (memory shatter) overlay
    private Control _shatterRoot;
    private ColorRect _shatterBlack;
    private Label _shatterCaption;
    private Label _shatterTitle;
    private HBoxContainer _shatterChoices;
    private bool _shatterPlaying;
    private bool _shatterAdvanceRequested;
    private ShatterCrackOverlay _shatterCracks;

    // Recollection choice (custom panel in the game's own voice)
    private Control _recollectionPanel;
    private Label _recollectionBody;
    private Label _recollectionCost;
    private Label _recollectionHeldLabel;
    private Label _recollectionNextLabel;
    private HBoxContainer _recollectionBeforePips;
    private HBoxContainer _recollectionAfterPips;
    private Button _recollectionConfirmButton;
    private Button _recollectionCancelButton;
    private Action _recollectionConfirmAction;
    private bool _recollectionVisualPlaying;
    private Label _cutsceneCaption;
    private Label _cutsceneHint;
    private Label _cutsceneContinueLabel;
    private Button _cutsceneSkipButton;
    private Tween _cutsceneTween;
    private bool _cutscenePlaying;
    private bool _cutsceneAdvanceRequested;
    private bool _cutsceneSkipRequested;
    private bool _cutsceneClickOnly;
    private bool _cutsceneWaitingForContinue;
    private TaskCompletionSource<bool> _cutsceneContinueSource;
    private (string ImagePath, string Caption, float HoldSeconds)[] _activeShots;
    private bool _truthCutsceneActive;
    private Action _cutsceneOnComplete;
    private ColorRect _cutsceneBackdrop;
    private ColorRect _cutsceneBand;
    private ColorRect _cutsceneWash;
    private bool _cutsceneFadeFromWhite;

    // Mara's own voice in the HUD: brief asides she mutters to herself while
    // looking at things. Non-blocking by design — she talks while the
    // player plays.
    private Label _maraAsideLabel;
    private Tween _maraAsideTween;
    private int _lastExaminesPerformed = -1;
    private float _asideCooldown;
    private readonly List<string> _asideBag = new();
    private string _asideBagRoom = string.Empty;
    private readonly Random _asideRandom = new();
    private bool _roomArrivalPlaying;
    private bool _roomFlashPlaying;

    // One short first-person threshold line the first time Mara enters a
    // room. The kitchen keeps its bespoke bedroom-door reaction and the
    // bedroom keeps its waking sequence; puzzle close-ups for Rooms 1-2
    // are included because entering a lock is its own little held breath.
    private static readonly Dictionary<string, (string RoomKey, string[] Lines)> RoomEntryMonologuesByScene = new()
    {
        ["room_1_puzzle.tscn"] = ("Room1Puzzle",
        [
            "A lock. Of course. The house won't give me a morning until I say it back in numbers.",
        ]),
        ["room_2.tscn"] = ("Room2",
        [
            "The sitting room. Dad's paper-and-ash smell. Two chairs, both empty. I used to fall asleep here just because someone else was breathing in the room.",
        ]),
        ["room_2_puzzle.tscn"] = ("Room2Puzzle",
        [
            "Letters this time. Fine. The house has never liked saying a thing only once.",
        ]),
        ["room_3.tscn"] = ("Room3",
        [
            "Her room. Don't touch the doorframe. Don't fix anything. Just… go in properly this time.",
        ]),
        ["room_4.tscn"] = ("Room4",
        [
            "The hall. Every photo turned a little away, like they're listening to something behind me. Mum's voice used to carry down here.",
        ]),
        ["flashback_landing.tscn"] = ("Room4Flashback",
        [
            "This light. I know this light. This is the evening nobody in my family says out loud.",
        ]),
        ["room_5.tscn"] = ("Room5",
        [
            "My room. My rooms. One still has kid sheets and one has twelve years of letters. Great. That's normal.",
        ]),
        ["apartment_now.tscn"] = ("ApartmentNow",
        [
            "My door. My building. My actual life, waiting where I left it. It looks less forgiving in daylight.",
        ]),
        ["room_6.tscn"] = ("Room6",
        [
            "The garden. Right. I can stand here. I can stand here and not count.",
        ]),
        ["room_7.tscn"] = ("Room7",
        [
            "The last room. No more doors after this one. Whatever I decide here, I have to be the one who decides it.",
        ]),
    };

    // The kitchen is never eligible: exactly one of the later main rooms is
    // chosen per run for Mara black-and-white room flash.
    private static readonly string[] RandomRoomFlashRooms = ["Room2", "Room3", "Room4", "Room5", "Room6"];
    private const string RandomRoomFlashSeenFlag = "random_room_flash_seen";

    // ------------------------------------------------------- ambient life
    //
    // The rooms are paintings; these are the small motions that keep a
    // painting from being a photograph — steam curling, a fire breathing,
    // rain crossing two windows, leaves down and a branch swaying in the
    // garden, dust turning in the light. Three frames each (ping-ponged),
    // placed per scene where that room would actually have them, always
    // under the interface, and held perfectly still by Reduce Motion.

    private sealed class AmbientSpec
    {
        public string Effect;   // steam / flame / leaves / rain / dust / branch / glow
        public float Cx, Cy;    // centre, as fractions of the room
        public float W, H;      // px at 1152x648; 0 = follow the other by aspect
        public float Fps = 3f;
        public float Alpha = 0.85f;
        public float Phase;
        public Color Tint = Colors.White;
        public float SwayDegrees, SwaySpeed = 0.5f, PivotX = 0.5f;
        public float Pulse;     // glows breathe by this much alpha
        public float PulseSpeed = 1.35f;
        public float OrbitRx, OrbitRy;  // moths: flutter ellipse, px at 1152x648
        public string CupNodePath;      // steam only while this cup layer is the one showing
    }

    private static readonly Dictionary<string, AmbientSpec[]> AmbientByScene = new()
    {
        ["bedroom_prologue.tscn"] =
        [
            // morning light in the childhood window, and the dust in it
            new() { Effect = "glow", Cx = 0.395f, Cy = 0.36f, W = 240f, H = 300f, Alpha = 0.10f, Tint = new Color(1f, 0.85f, 0.55f), Pulse = 0.03f, PulseSpeed = 0.5f },
            new() { Effect = "dust", Cx = 0.42f, Cy = 0.42f, W = 380f, Fps = 2f, Alpha = 0.5f },
        ],
        ["room_1.tscn"] =
        [
            // steam off the two cups — only while each cup's first layer is
            // the one showing: turn it over, empty it, or clarify it, and
            // the steam is gone, exactly as the tile art itself insists
            new() { Effect = "steam", Cx = 0.534f, Cy = 0.636f, H = 86f, Fps = 5f, Alpha = 0.8f, CupNodePath = "Objects/CupExclude/Examine1" },
            new() { Effect = "steam", Cx = 0.777f, Cy = 0.636f, H = 86f, Fps = 5f, Alpha = 0.8f, Phase = 1.3f, CupNodePath = "Objects/Cup2/Examine1" },
        ],
        ["room_2.tscn"] =
        [
            // the sitting-room fire, lit and breathing
            new() { Effect = "glow", Cx = 0.148f, Cy = 0.67f, W = 260f, H = 260f, Alpha = 0.17f, Tint = new Color(1f, 0.69f, 0.36f), Pulse = 0.05f, PulseSpeed = 2.3f },
            new() { Effect = "flame", Cx = 0.148f, Cy = 0.71f, W = 58f, H = 140f, Fps = 7f, Alpha = 0.9f },
        ],
        ["difference_investigation.tscn"] =
        [
            // the same fire, relit by the wrong room — moving, like
            // the one in the real sitting room, until any wind has it
            new() { Effect = "glow", Cx = 0.148f, Cy = 0.67f, W = 260f, H = 260f, Alpha = 0.17f, Tint = new Color(1f, 0.69f, 0.36f), Pulse = 0.05f, PulseSpeed = 2.3f },
            new() { Effect = "flame", Cx = 0.148f, Cy = 0.71f, W = 58f, H = 140f, Fps = 7f, Alpha = 0.9f },
        ],
        ["room_3.tscn"] =
        [
            new() { Effect = "dust", Cx = 0.70f, Cy = 0.42f, W = 420f, Fps = 2f, Alpha = 0.6f },
        ],
        ["room_4.tscn"] =
        [
            new() { Effect = "dust", Cx = 0.5f, Cy = 0.45f, W = 480f, Fps = 2f, Alpha = 0.38f },
        ],
        ["flashback_landing.tscn"] =
        [
            new() { Effect = "dust", Cx = 0.5f, Cy = 0.45f, W = 480f, Fps = 2f, Alpha = 0.32f, Tint = new Color(0.78f, 0.84f, 1f) },
        ],
        ["room_5.tscn"] =
        [
            // rain crossing the window; the lamp's light, breathing
            new() { Effect = "rain", Cx = 0.145f, Cy = 0.33f, W = 250f, H = 380f, Fps = 6f, Alpha = 0.55f, Tint = new Color(0.75f, 0.83f, 0.93f) },
            new() { Effect = "glow", Cx = 0.485f, Cy = 0.47f, W = 300f, H = 300f, Alpha = 0.15f, Tint = new Color(1f, 0.77f, 0.43f), Pulse = 0.05f, PulseSpeed = 0.5f },
            // three small moths, worrying at the only still light
            new() { Effect = "moth", Cx = 0.485f, Cy = 0.465f, H = 17f, Fps = 10f, Alpha = 0.9f, Tint = new Color(1f, 0.95f, 0.84f), OrbitRx = 48f, OrbitRy = 34f },
            new() { Effect = "moth", Cx = 0.485f, Cy = 0.465f, H = 14f, Fps = 10f, Alpha = 0.8f, Tint = new Color(1f, 0.95f, 0.84f), Phase = 2.2f, OrbitRx = 60f, OrbitRy = 40f },
            new() { Effect = "moth", Cx = 0.485f, Cy = 0.465f, H = 12f, Fps = 10f, Alpha = 0.7f, Tint = new Color(1f, 0.95f, 0.84f), Phase = 4.1f, OrbitRx = 36f, OrbitRy = 26f },
        ],
        ["apartment_now.tscn"] =
        [
            new() { Effect = "rain", Cx = 0.145f, Cy = 0.30f, W = 260f, H = 330f, Fps = 6f, Alpha = 0.5f, Tint = new Color(0.75f, 0.83f, 0.93f) },
        ],
        ["room_6.tscn"] =
        [
            // leaves coming down past both trees; a near branch swaying
            new() { Effect = "leaves", Cx = 0.24f, Cy = 0.42f, W = 110f, Fps = 3f, Alpha = 0.95f, SwayDegrees = 0.7f, SwaySpeed = 0.6f },
            new() { Effect = "leaves", Cx = 0.50f, Cy = 0.36f, W = 90f, Fps = 3f, Alpha = 0.9f, Phase = 1.7f, SwayDegrees = 0.7f, SwaySpeed = 0.5f },
            new() { Effect = "branch", Cx = 0.835f, Cy = 0.155f, W = 400f, Alpha = 1f, SwayDegrees = 1.1f, SwaySpeed = 0.45f, PivotX = 0.85f },
        ],
        ["room_7.tscn"] =
        [
            new() { Effect = "dust", Cx = 0.42f, Cy = 0.40f, W = 420f, Fps = 2f, Alpha = 0.25f },
        ],
    };

    private const int AmbientPoolSize = 6;
    private CanvasLayer _ambientLayer;
    private CanvasLayer _blackoutLayer;
    private BlackoutOverlay _blackoutOverlay;
    private TextureRect[] _ambientRects;
    private AmbientSpec[] _ambientActive = System.Array.Empty<AmbientSpec>();
    private string _ambientSceneFile = string.Empty;
    private float _ambientTime;
    private readonly Dictionary<string, Texture2D[]> _ambientFrameCache = new();
    private static readonly int[] AmbientPingPong = [0, 1, 2, 1];

    // ------------------------------------------------- held fragment beat
    //
    // Every fragment, once it's hers, is held up in first person for a
    // breath — the thing itself, big; one line of Mara; then click, and
    // it flies to the bag. Getting a fragment should feel like getting it.

    private static readonly string[] HeldFragmentLines =
    [
        "Every morning started with her already talking. ... I'd give anything to be woken up like that one more time.",
        "She could sleep anywhere, as long as someone was in the room. I used to turn the pages quietly. I remember turning them quietly.",
        "She named the spiders so she wouldn't be afraid of them. Me, I kept the jars. That's what I did instead.",
        "\"She would have loved to see how far you've come.\" Mum said it in this hall, years too late. ... I finally heard her.",
        "Every October I write it. Every October I don't send it. It's still mine to carry. Just carried different, now.",
        "She waited by the trees until waiting became walking. The swing was still moving when I remembered. ... I know the rest now.",
    ];

    private Control _heldRoot;
    private Control _heldSceneRoot;
    private TextureRect _heldIcon;
    private Label _heldName;
    private Label _heldLine;
    private Label _heldHint;
    private Tween _heldTween;
    private readonly bool[] _heldSeen = new bool[6];
    private bool _heldBaselineSynced;
    private int _heldPending = -1;
    private bool _heldShowing;
    private float _heldAge;
    private TextureRect _heldHand;
    private ShaderMaterial _heldInspectionLightMaterial;
    private int _heldPhase;    // 0 = resting in her hand, 1 = held up to the light
    private bool _heldBusy;    // showing, or still flying to the bag

    /// <summary>Practical pickups share the fragment moment exactly:
    /// first the thing is in Mara's palm, then she lifts it to the
    /// light with one line of her own, then the next click visibly
    /// puts it into the Bag. They are detected from their item flags,
    /// with the same first-run baseline as fragments so old saves and
    /// silent progress backfills do not replay a pocketful of moments.</summary>
    private sealed class HeldPracticalDefinition
    {
        public string Flag { get; }
        public string Name { get; }
        public string IconPath { get; }
        public string Line { get; }

        public HeldPracticalDefinition(string flag, string name, string iconPath, string line)
        {
            Flag = flag;
            Name = name;
            IconPath = iconPath;
            Line = line;
        }
    }

    private static readonly HeldPracticalDefinition[] HeldPracticalDefinitions =
    [
        new("item_hairpin", "Mum's bent hairpin",
            "res://assets/images/items/hairpin.png",
            "Mum's. Bent from being useful. ... Come on, then. Be useful again."),
        new("item_hall_key_bridge", "Copper bridge key",
            "res://assets/images/items/bridge_key.png",
            "Copper. Green at the edges. A bridge small enough to carry in my hand."),
        new("item_hall_key_door", "Little door key",
            "res://assets/images/items/door_key.png",
            "A door on a key, for a door in a door. ... Fine. I stopped expecting subtlety a while ago."),
        new("item_hall_key_circle", "Circle key",
            "res://assets/images/items/circle_key.png",
            "No beginning. No end. Preserved under her name like it was waiting to be believed."),
        new("item_lockpick_set", "Father's lockpick set",
            "res://assets/images/items/lockpick_set.png",
            "Dad's handwriting. Dad's tools. I held the lamp for these hands half my childhood."),
        new("item_fine_tension_wrench", "Fine tension wrench",
            "res://assets/images/items/fine_wrench.png",
            "FOR MARA'S HANDS. ... He made a place for mine before I knew I'd need it."),
        new(MazeStory.CrownFlag, "Tiny paper crown",
            "res://assets/images/items/paper_crown.png",
            "It's so small. ... She slept through the whole coronation."),
        new("item_flashlight", "Flashlight",
            "res://assets/images/items/flashlight.png",
            "Dad's. Heavy as a hammer, and charged like he just set it down. Of course it is. Of course you are."),
        new("item_hammer_nails", "Father's hammer & nails",
            "res://assets/images/items/hammer_nails.png",
            "Hammer. Nails. Dad's answer to everything that ever came loose in that house — including, one October, a railing nobody mended in time."),
        new("item_iron_cellar_key", "Iron cellar key",
            "res://assets/images/items/iron_key.png",
            "Cold from the earth under the gate stone. Dad trusted hiding places more than hooks."),
        new("hedge_spare_battery", "Spare battery",
            "res://assets/images/items/spare_battery.png",
            "A cell, wrapped in a scrap of cloth. Dad never went anywhere without a second of himself in his pocket."),
        new(HedgeMaze.LockboxBatteriesFlag, "Three flashlight batteries",
            "res://assets/images/items/spare_battery.png",
            "Three fresh cells from the old lockbox, kept together for Father's flashlight."),
        new("basement_negatives_taken", "Photograph negatives",
            "res://assets/images/items/negatives.png",
            "Faces reversed. Grass burning white. Some things were kept unprinted because looking straight was too much that year."),
    ];

    private readonly HashSet<string> _heldItemSeen = new();
    private readonly List<HeldPracticalDefinition> _heldItemQueue = new();
    private HeldPracticalDefinition _heldCurrentItem;
    private bool _heldItemBaselineSynced;
    private bool _heldShowingItem;

    // What is in the hand right now, and whether this is its first
    // pickup or a later look from the Bag. The distinction is what
    // "in the Bag" means for the flashlight: its item flag is set
    // the moment she switches it on, but until this moment has
    // been clicked away it is still in her hand, not in the Bag —
    // and a torch not yet bagged does not light her other hand.
    private string _heldItemId = string.Empty;
    private bool _heldFirstPickup;
    private bool _heldTorchLit;

    // Where a fragment rests in the palm art, and the art's shape.
    private const float HeldPalmX = 0.51f;
    private const float HeldPalmY = 0.36f;
    private const float HeldHandAspect = 1.332f;

    private static readonly string[] GenericAsideLines =
    [
        "Okay. Just look at everything. Properly this time.",
        "I know this. I know I know this.",
        "Stop shaking. It's only a house.",
        "Don't think. Look. Looking's safe. Probably.",
        "Everything here's mine. That's the worst part.",
        "Breathe. In. Out. Again.",
    ];

    private static readonly string[] Room1AsideLines =
    [
        "Morning. It's always morning in here.",
        "Toast. Coffee. Like nothing happened. Like she just—",
        "That clock. I keep not looking at that clock.",
    ];

    private static readonly string[] Room2AsideLines =
    [
        "Dad's study. Still smells like paper.",
        "She read to me in here. I half-listened. I always half-listened.",
        "Don't touch the phone. ...Why did I say that out loud?",
    ];

    private static readonly string[] Room3AsideLines =
    [
        "Her room. Okay. Okay, I can do her room.",
        "The jars. God, the names. She named every single one.",
        "Don't straighten anything. Just look.",
    ];

    private static readonly string[] Room4AsideLines =
    [
        "Mum's voice is in this wall somewhere. In pieces.",
        "Eleven seconds. I can still hear socks on the boards.",
        "Later. She wrote 'later'. Imagine that.",
    ];

    private static readonly string[] Room5AsideLines =
    [
        "My room. Both my rooms.",
        "Twelve letters. Say it plain: twelve years of sorry, never sent.",
        "That's my writing. That's definitely my writing.",
    ];

    private static readonly string[] Room6AsideLines =
    [
        "The garden. Right. The garden.",
        "She waited right here. Right here, and I—",
        "Don't count. Whatever you do, don't count the swings.",
    ];

    private static readonly string[] Room7AsideLines =
    [
        "Six pieces. My whole life in six pieces.",
        "They lived in an order. I was there. I should know it.",
    ];

    // Overlay
    private ColorRect _corruptionRect;
    private ShaderMaterial _corruptionMaterial;

    // Panels
    private Control _pausePanel;
    private Control _settingsPanel;
    private Control _journalPanel;
    private Control _devPanel;
    private Label _devStatusLabel;
    private Button _devPauseButton;
    // The developer-tool switches, so they can be kept in step with
    // the state they drive.
    private readonly List<(CheckBox Box, Func<bool> Get, bool IsMaster)> _devToolToggles = new();
    private Button _pauseSaveButton;
    private int _settingsPressCount;
    private ulong _settingsPressSequenceStartedMsec;
    private bool _openedDevFromPause;

    // Every standalone world scene a developer jump can open
    // directly.
    private static readonly (string Label, string Path)[] DeveloperLocations =
    [
        ("Bedroom — Prologue", "res://scenes/world/bedroom_prologue.tscn"),
        ("Room 1 — Kitchen", "res://scenes/world/room_1.tscn"),
        ("Room 1 — Drawer Lock", "res://scenes/world/room_1_puzzle.tscn"),
        ("Kitchen Cabinet", "res://scenes/world/kitchen_cabinet.tscn"),
        ("Room 2 — Sitting Room", "res://scenes/world/room_2.tscn"),
        ("Room 2 — Table Drawer", "res://scenes/world/room_2_puzzle.tscn"),
        ("Difference Investigation", "res://scenes/world/difference_investigation.tscn"),
        ("Room 3 — Kept Room", "res://scenes/world/room_3.tscn"),
        ("Jar Close-up", "res://scenes/world/jar_closeup.tscn"),
        ("Room 4 — Hallway", "res://scenes/world/room_4.tscn"),
        ("Room 4 — Brass Door", "res://scenes/world/Room_4_puzzle.tscn"),
        ("Flashback Landing", "res://scenes/world/flashback_landing.tscn"),
        ("Room 5 — Sliding Room", "res://scenes/world/room_5.tscn"),
        ("Apartment, Now", "res://scenes/world/apartment_now.tscn"),
        ("Lockpick Puzzle", "res://scenes/world/lockpick_puzzle.tscn"),
        ("Vent Crawl", "res://scenes/world/vent_crawl.tscn"),
        ("Basement", "res://scenes/world/basement.tscn"),
        ("Breaker Box", "res://scenes/world/breaker_box.tscn"),
        ("Room 6 — Garden", "res://scenes/world/room_6.tscn"),
        ("Bridge Repair", "res://scenes/world/bridge_repair.tscn"),
        ("Hedge Maze — Movement", "res://scenes/world/hedge_maze.tscn"),
        ("Room 7 — Last Room", "res://scenes/world/room_7.tscn"),
        ("Journey → Room 2", "res://scenes/world/journey_to_room_2.tscn"),
        ("Journey → Room 3", "res://scenes/world/journey_to_room_3.tscn"),
        ("Journey → Room 4", "res://scenes/world/journey_to_room_4.tscn"),
        ("Journey → Hedge Maze", "res://scenes/world/journey_to_hedge_maze.tscn"),
        ("Lockpick Rewind", "res://scenes/world/lockpick_rewind.tscn"),
    ];
    private Control _confirmPanel;
    private Label _confirmEyebrow;
    private Label _confirmTextLabel;
    private Button _confirmOkButton;
    private Button _confirmCancelButton;
    private Action _confirmAction;
    private Action _confirmCancelAction;

    // Photograph viewer (the sitting-room photograph, close up) and the
    // MEMORY meter's near-shatter warning.
    private Control _photoPanel;
    private PhotoCanvas _photoCanvas;
    private Control _photoFlipCard;
    private TextureRect _photoFlipImage;
    private Texture2D _photoFrontTexture;
    private Tween _photoFlipTween;
    private int _photoFlipGen;
    private Action _photoClosedCallback;
    private Button _bagPhotoButton;
    private Button _bagInspectButton;
    private bool _memoryWarned;

    // Clarity-collapse countdown overlay (house taking the room back)
    private Control _collapseRoot;
    private ColorRect _collapseTint;
    private ShatterCrackOverlay _collapseCracks;
    private Label _collapseTimerLabel;
    private bool _collapseUiActive;

    // Journal widgets
    private VBoxContainer _journalList;
    private RichTextLabel _journalBody;
    private Label _journalStats;
    private int _journalTab; // 0 fragments · 1 echoes · 2 notes & clues
    private VBoxContainer _notesBox;
    private TextEdit _notesEdit;
    private bool _notesDirty;

    // Settings widgets (refreshed on open)
    private readonly List<(HSlider slider, Action<float> apply)> _settingsRefreshers = new();

    private bool _hotspotsHeld;
    private double _contextCheckTimer;
    private enum UiContext { Unknown, Intro, Menu, Game }
    private UiContext _context = UiContext.Unknown;

    // =============================================================== lifecycle

    public override void _Ready()
    {
        Instance = this;
        Layer = 90;
        ProcessMode = ProcessModeEnum.Always;
        CursorHelper.ApplyDefaultCursor();
        _font = GD.Load<FontFile>(FontPath);

        BuildAmbientLife();
        BuildBlackoutOverlay();
        BuildCorruptionOverlay();
        BuildCollapseOverlay();
        BuildHud();
        BuildBackButton();
        BuildForwardButton();
        BuildBagButton();
        BuildRememberButton();
        BuildMemoryVerbBar();
        BuildFragmentHeld();
        BuildPausePanel();
        BuildSettingsPanel();
        BuildDeveloperPanel();
        BuildJournalPanel();
        BuildBagPanel();
        BuildPhotoPanel();
        BuildTutorialPanel();
        BuildCutscene();
        BuildEndingOverlay();
        BuildRecollectionPanel();
        BuildShatterOverlay();
        BuildConfirmPanel();
        BuildMaraAside();
        BuildHudTourOverlay();

        if (GameState.Instance != null)
        {
            var gs = GameState.Instance;
            gs.CorruptionChanged += (_, _) => RefreshHud();
            gs.ClarityChanged += _ => RefreshHud();
            gs.ShardsChanged += RefreshHud;
            gs.ShardsChanged += () => { if (_bagPanel?.Visible ?? false) RefreshBag(); };
            gs.ObjectiveChanged += RefreshHud;
            gs.VerbsChanged += RefreshMemoryVerbBar;
            gs.VerbsChanged += () => { if (_bagPanel?.Visible ?? false) RefreshBag(); };
            gs.StoryFlagsChanged += RefreshHud;
            gs.FlashlightBatteryChanged += () =>
            {
                RefreshFlashlightBatteryHud();
                if (_bagPanel?.Visible ?? false)
                    RefreshBag();
            };
            gs.StoryFlagsChanged += () => { if (_bagPanel?.Visible ?? false) RefreshBag(); };
            gs.DeveloperModeChanged += RefreshDeveloperChrome;
            gs.DeveloperToolsChanged += RefreshGameplayHudVisibility;
            gs.DeveloperToolsChanged += RefreshFlashlightBatteryHud;
            gs.ToastRequested += ShowToast;
            gs.MemoryShattered += OnMemoryShattered;
            gs.CollapseStarted += OnCollapseStarted;
            gs.CollapseTicked += OnCollapseTicked;
            gs.CollapseEnded += OnCollapseEnded;
            gs.Saved += () => ShowToast("Memory preserved.", quiet: true);
        }
        RoomExamineTracker.ExamineRecorded += (_, _) =>
        {
            RefreshHud();
            Hotspots.RefreshPersistent(); // a faced recollection ring goes dark
        };
        SceneManager.SceneChanged += scenePath =>
        {
            MemoryVerbSystem.Cancel(silent: true);
            _lastActiveMemoryVerb = MemoryVerb.None;
            // Clarity belongs to the room it was raised in. Carried on, it
            // would swallow every click somewhere it can do nothing.
            ClaritySystem.Disarm(silent: true);
            CancelHudTour();
            if (scenePath != null && scenePath.EndsWith("bedroom_prologue.tscn"))
                _tutorialAutoShown = false;
            // Room 5's painted photographs live along the bottom edge;
            // arrive there with only the slim Memory tab showing.
            if (scenePath != null && scenePath.EndsWith("/room_5.tscn"))
                _memoryVerbBarExpanded = false;
            Hotspots.HideAll();
            _hotspotsHeld = false;
            if (_bagPanel != null)
                _bagPanel.Visible = false;
            _openedBagFromPause = false;
            RefreshHud();
            MaybePlayCutsceneThenTutorial(scenePath);
            CloseRecollectionPanel();
            Hotspots.ApplyRecollectionVisuals();
            Hotspots.RefreshPersistent();
            _ = PlayRoomArrivalAsync(scenePath);
        };
        if (Settings.Instance != null)
            Settings.Instance.Changed += RefreshCorruptionShader;

        RefreshHud();
        RefreshDeveloperChrome();
        RefreshCorruptionShader();
        UpdateContext(force: true);
        Logger.Info("GameUI ready.");
    }

    private void UpdateTopHud(float delta)
    {
        if (_topHud == null)
            return;

        bool canShow = _context == UiContext.Game &&
            (!GetTree().Paused || _hudTourShowing) &&
            !Dialogue.IsShowing && (!AnyPanelOpen() || _hudTourShowing) && !FocusIsTextEditing();
        // The narrative chip in the top-left is part of the room's voice,
        // not a temporary hint: keep it visible throughout active gameplay.
        bool keepObjectiveVisible = _context == UiContext.Game && !SceneManager.IsChanging;
        if (keepObjectiveVisible || (canShow && Input.IsActionPressed(InputSetup.RevealObjective)))
            _topHudHoldTimer = TopHudHoldSeconds;
        else if (!canShow)
            _topHudHoldTimer = 0f;

        _topHudHoldTimer = Mathf.Max(0f, _topHudHoldTimer - delta);
        if (_hudTourShowing || keepObjectiveVisible)
            _topHudHoldTimer = TopHudHoldSeconds;
        float target = _topHudHoldTimer > 0f ? 1f : 0f;
        float fadeSpeed = target > _topHudAlpha
            ? 1f / TopHudFadeInSeconds
            : 1f / TopHudFadeOutSeconds;
        _topHudAlpha = Mathf.MoveToward(_topHudAlpha, target, delta * fadeSpeed);
        _topHud.Modulate = new Color(1f, 1f, 1f, _topHudAlpha);

        bool inMaze = SceneManager.Instance?.CurrentScene is HedgeMaze;
        bool canShowControls = _context == UiContext.Game &&
            (!GetTree().Paused || _hudTourShowing) && !Dialogue.IsShowing &&
            (!AnyPanelOpen() || _hudTourShowing) && !FocusIsTextEditing();
        if (_controlsChip != null)
        {
            // The room-wide shortcut strip was redundant with contextual
            // prompts; only the enlarged maze control card remains.
            bool tabHeld = Input.IsActionPressed(InputSetup.RevealObjective);
            _controlsChip.Visible = inMaze && canShowControls &&
                (tabHeld || (_hudTourShowing && _hudTourIsMaze));
            _controlsChip.Modulate = inMaze
                ? new Color(1f, 1f, 1f, _topHudAlpha)
                : Colors.White;
            if (inMaze)
            {
                _controlsChip.AnchorLeft = 1f;
                _controlsChip.AnchorRight = 1f;
                _controlsChip.AnchorTop = 1f;
                _controlsChip.AnchorBottom = 1f;
                _controlsChip.OffsetLeft = -492f;
                _controlsChip.OffsetRight = -16f;
                _controlsChip.OffsetTop = -260f;
                _controlsChip.OffsetBottom = -176f;
                if (_controlsLabel != null)
                {
                    _controlsLabel.Text = "W/S move · A/D strafe · ←/→ turn · PgUp/PgDn look\nShift run · C crouch · Space jump · L torch · F use\nCaps hold-look back · V MEMORY · Tab hold for this card";
                    _controlsLabel.AddThemeFontSizeOverride("font_size", 16);
                }
            }
            else
            {
                _controlsChip.AnchorLeft = 0f;
                _controlsChip.AnchorRight = 0f;
                _controlsChip.AnchorTop = 1f;
                _controlsChip.AnchorBottom = 1f;
                _controlsChip.OffsetLeft = 12f;
                _controlsChip.OffsetRight = 1004f;
                _controlsChip.OffsetTop = -40f;
                _controlsChip.OffsetBottom = -8f;
                if (_controlsLabel != null)
                {
                    _controlsLabel.Text = "Tab — room target      C — clarity      E/G/T/R — memory verbs      F — use      H — hint      B — bag      J — journal      Q — back      Esc — pause";
                    _controlsLabel.AddThemeFontSizeOverride("font_size", 16);
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        _contextCheckTimer -= delta;
        if (_contextCheckTimer <= 0)
        {
            _contextCheckTimer = 0.3;
            UpdateContext();
        }

        UpdateTopHud((float)delta);
        UpdateGameplayFlashlightHand((float)delta);
        RefreshBackButton();
        RefreshForwardButton();
        RefreshRememberButton();
        RefreshMemoryVerbBar();
        ApplyGameplayHudScale();
        ApplyMenuUiScale();
        UpdateHudTourLayout();
        SyncMazeMouseMode();
        RefreshClarityButton();
        UpdateCollapsePulse();
        UpdateMemoryWarning();
        UpdateMaraAsides(delta);
        UpdateAmbientLife(delta);
        UpdateFragmentHeld(delta);
        UpdateCutsceneContinuePrompt(delta);

        // "Remember it all": offered once per Clarity arming — but retried
        // every frame until the moment is actually free (no dialogue, no
        // panel), so arming Clarity a breath too early can no longer lose
        // the offer for the whole room. The HUD button offers it any time.
        bool armedNow = ClaritySystem.IsArmed;
        if (!armedNow)
            _recollectionOfferedThisArming = false;
        else if (!_recollectionOfferedThisArming)
            MaybeOfferRecollection();

        // Corruption overlay follows the live value, easing toward it.
        if (_corruptionMaterial != null && _corruptionRect.Visible)
        {
            float current = (float)_corruptionMaterial.GetShaderParameter("intensity").AsDouble();
            float target = _shatterPlaying ? 1f
                : _collapseUiActive ? CollapseShaderTarget()
                : TargetCorruptionIntensity();
            float rate = _shatterPlaying ? 1.2f : _collapseUiActive ? 0.55f : 0.25f;
            float next = Mathf.MoveToward(current, target, (float)delta * rate);
            if (Mathf.Abs(next - current) > 0.0005f)
                _corruptionMaterial.SetShaderParameter("intensity", next);
        }

        // Tab's objective marker is a single authored target per room and
        // stays up only while the key is held. Recover cleanly if focus is lost.
        if (_hotspotsHeld && !Input.IsActionPressed(InputSetup.RevealObjective))
        {
            Hotspots.HideAll();
            _hotspotsHeld = false;
        }
        Hotspots.ValidateScene();

        if (_toastLabel.Visible && Time.GetTicksMsec() > (ulong)_toastUntilMsec)
            FadeToastOut();
    }


    /// <summary>Scale gameplay HUD controls to the requested 70% footprint
    /// without moving their anchored edges; menu panels are scaled separately.</summary>
    private void ApplyGameplayHudScale()
    {
        SetHudScale(_objectivePanel, new Vector2(0f, 0f), 0.86f);
        SetHudScale(_statusPanel, new Vector2(1f, 0f));
        SetHudScale(_rememberButton, new Vector2(1f, 0f));
        SetHudScale(_bagButton, new Vector2(1f, 1f), GameplayHudScale * 1.1f);
        SetHudScale(_clarityButton, new Vector2(1f, 1f), GameplayHudScale * 1.1f);
        SetHudScale(_verbPanel, new Vector2(0.5f, 1f));
        SetHudScale(_controlsChip, _controlsChip != null && _controlsChip.AnchorLeft > 0.5f
            ? new Vector2(1f, 1f) : new Vector2(0f, 1f),
            _controlsChip != null && _controlsChip.AnchorLeft > 0.5f ? 0.92f : GameplayHudScale);
        SetHudScale(_backButton, new Vector2(0f, 1f));
        SetHudScale(_forwardButton, new Vector2(1f, 1f));
        SetHudScale(_toastPanel, new Vector2(0.5f, 0f));
        SetHudScale(_toastLabel, new Vector2(0.5f, 0f));
        SetHudScale(_maraAsideLabel, new Vector2(0.5f, 1f));
    }

    private static void SetHudScale(Control control, Vector2 pivot, float scale = GameplayHudScale)
    {
        if (control == null)
            return;
        control.PivotOffset = new Vector2(control.Size.X * pivot.X, control.Size.Y * pivot.Y);
        control.Scale = Vector2.One * scale;
    }

    private void RegisterMenuCenter(Control center)
    {
        if (center != null && !_menuCenters.Contains(center))
            _menuCenters.Add(center);
    }

    /// <summary>Menu/dialog surfaces are intentionally 20% smaller than
    /// their authored layout while their dim backdrops remain full-screen.</summary>
    private void ApplyMenuUiScale()
    {
        for (int i = _menuCenters.Count - 1; i >= 0; i--)
        {
            Control center = _menuCenters[i];
            if (center == null || !GodotObject.IsInstanceValid(center))
            {
                _menuCenters.RemoveAt(i);
                continue;
            }
            if (center.Size.X <= 0f || center.Size.Y <= 0f)
                continue;
            center.PivotOffset = center.Size * 0.5f;
            center.Scale = Vector2.One * MenuUiScale;
        }

    }

    /// <summary>Use a first-person pointer mode only while Mara is actively
    /// exploring the hedge maze. Mouse-look captures relative motion, so the
    /// camera never stalls at a window edge; overlays restore a visible cursor.</summary>
    private void SyncMazeMouseMode()
    {
        bool inMaze = SceneManager.Instance?.CurrentScene is HedgeMaze;
        bool activeMazePlay = inMaze && _context == UiContext.Game &&
            !GetTree().Paused && !AnyPanelOpen() && !SceneManager.IsChanging && !ChoicePanel.IsOpen;

        if (!activeMazePlay)
        {
            if (Input.MouseMode != Input.MouseModeEnum.Visible)
            {
                Input.MouseMode = Input.MouseModeEnum.Visible;
                CursorHelper.ResetCursor();
            }
            return;
        }

        var gs = GameState.Instance;
        bool mouseLook = gs != null && gs.DevToolsEnabled && gs.DevMouseCamera;
        Input.MouseModeEnum wantedMode = mouseLook
            ? Input.MouseModeEnum.Captured
            : Input.MouseModeEnum.Hidden;
        if (Input.MouseMode != wantedMode)
            Input.MouseMode = wantedMode;
    }

    private void BuildHudTourOverlay()
    {
        _hudTourLayer = new Control
        {
            Name = "HudCalloutTour",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
            ZIndex = 110,
        };
        _hudTourLayer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_hudTourLayer);

        _hudTourShade = new ColorRect
        {
            Color = new Color(0.008f, 0.007f, 0.006f, 0.24f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _hudTourShade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hudTourLayer.AddChild(_hudTourShade);

        _hudTourLeader = new Line2D
        {
            Width = 2f,
            DefaultColor = new Color(1f, 0.79f, 0.42f, 0.98f),
            Antialiased = true,
            ZIndex = 2,
        };
        _hudTourLayer.AddChild(_hudTourLeader);
        _hudTourArrowUpper = new Line2D
        {
            Width = 2f,
            DefaultColor = new Color(1f, 0.79f, 0.42f, 0.98f),
            Antialiased = true,
            ZIndex = 2,
        };
        _hudTourLayer.AddChild(_hudTourArrowUpper);
        _hudTourArrowLower = new Line2D
        {
            Width = 2f,
            DefaultColor = new Color(1f, 0.79f, 0.42f, 0.98f),
            Antialiased = true,
            ZIndex = 2,
        };
        _hudTourLayer.AddChild(_hudTourArrowLower);

        _hudTourFrame = new ColorRect[4];
        for (int i = 0; i < _hudTourFrame.Length; i++)
        {
            _hudTourFrame[i] = new ColorRect
            {
                Color = new Color(1f, 0.79f, 0.42f, 0.98f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = 3,
            };
            _hudTourLayer.AddChild(_hudTourFrame[i]);
        }

        _hudTourCallout = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 4,
            CustomMinimumSize = new Vector2(420f, 142f),
        };
        var card = new StyleBoxFlat
        {
            BgColor = new Color(0.035f, 0.03f, 0.025f, 0.96f),
            BorderColor = new Color(1f, 0.79f, 0.42f, 0.92f),
        };
        card.SetBorderWidthAll(2);
        card.SetCornerRadiusAll(5);
        card.ContentMarginLeft = 15;
        card.ContentMarginRight = 15;
        card.ContentMarginTop = 10;
        card.ContentMarginBottom = 9;
        _hudTourCallout.AddThemeStyleboxOverride("panel", card);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 4);
        _hudTourCallout.AddChild(column);
        _hudTourTitle = MakeLabel(string.Empty, 19, new Color(1f, 0.86f, 0.61f));
        _hudTourBody = MakeLabel(string.Empty, 15);
        _hudTourBody.AutowrapMode = TextServer.AutowrapMode.Word;
        _hudTourBody.CustomMinimumSize = new Vector2(386f, 96f);
        _hudTourContinue = MakeLabel("Click anywhere to continue", 12,
            new Color(0.77f, 0.71f, 0.6f, 0.9f));
        _hudTourContinue.HorizontalAlignment = HorizontalAlignment.Right;
        column.AddChild(_hudTourTitle);
        column.AddChild(_hudTourBody);
        column.AddChild(_hudTourContinue);
        _hudTourLayer.AddChild(_hudTourCallout);
    }

    /// <summary>Starts the house HUD tour from the prologue's first-run teaching.</summary>
    private void TryStartHouseHudTour(bool force = false) => TryStartHudTour(isMaze: false, force: force);

    /// <summary>HedgeMaze calls this after its first-entry dialogue ends.</summary>
    public void TryStartMazeHudTour() => TryStartHudTour(isMaze: true);

    private async void TryStartHudTour(bool isMaze, bool force = false)
    {
        if (_hudTourShowing || _context != UiContext.Game || Settings.Instance == null ||
            GetTree().Paused || Dialogue.IsShowing || Dialogue.IsInputBlocked || AnyPanelOpen() ||
            SceneManager.IsChanging || _cutscenePlaying || _roomFlashPlaying)
            return;

        if (!force && (isMaze ? Settings.Instance.MazeHudTourSeen : Settings.Instance.HouseHudTourSeen))
            return;

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_hudTourShowing || _context != UiContext.Game || GetTree().Paused ||
            Dialogue.IsShowing || AnyPanelOpen() || SceneManager.IsChanging)
            return;

        ShowHudTour(isMaze);
    }

    private void ShowHudTour(bool isMaze)
    {
        _hudTourIsMaze = isMaze;
        _hudTourStep = 0;
        _hudTourShowing = true;
        _hudTourLayer.Visible = true;
        _topHudHoldTimer = TopHudHoldSeconds;
        GetTree().Paused = true;
        UpdateHudTourStep();
        AudioManager.Play(Sfx.PageTurn, -7f);
    }

    private async void StartHudTourFromPause()
    {
        bool isMaze = SceneManager.Instance?.CurrentScene is HedgeMaze;
        ResumeGame();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_context != UiContext.Game || SceneManager.IsChanging || Dialogue.IsShowing || AnyPanelOpen())
            return;
        ShowHudTour(isMaze);
    }

    private void UpdateHudTourStep()
    {
        if (!_hudTourShowing)
            return;

        string title;
        string body;
        switch (_hudTourStep)
        {
            case 0:
                title = _hudTourIsMaze ? "THE THREAD · MOVE" : "THE THREAD · TAB";
                body = _hudTourIsMaze
                    ? "This top-left line is Mara's running narrative, not a checklist. In the maze, W/S move, A/D strafe, and ←/→ turn; hold Shift to run, tap C to crouch, and press Space to jump."
                    : "This top-left line is Mara's running narrative and current thread. Hold Tab to circle this room's chosen target; it marks one thing, not every hotspot.";
                break;
            case 1:
                title = "INTEGRITY · CLARITY";
                body = _hudTourIsMaze
                    ? "The top-right panel tracks how intact the memory is and how much Clarity remains. Keep integrity from emptying; press C to use Clarity when a detail needs to be seen truly."
                    : "The top-right panel tracks memory integrity and your remaining Clarity. Integrity shows how strained the memory is; press C to look through Clarity when an object needs to be seen truly.";
                break;
            case 2:
                title = _hudTourIsMaze ? "MOVEMENT CARD · TAB" : "MEMORY · V / E G T R";
                body = _hudTourIsMaze
                    ? "The maze controls stay hidden until you hold Tab. This card is a quick reference; L toggles the torch, F uses a nearby object, and Caps Lock is held to look behind."
                    : "The MEMORY strip holds the verbs Mara has learned. Press V or click its tab to open it; E echoes, G anchors, T traces, and R releases a memory.";
                break;
            default:
                title = "THE BAG · B";
                body = _hudTourIsMaze
                    ? "The satchel keeps collected tools and clues. Press B to open it; J opens the journal, H asks for a hint, and Esc pauses or closes a panel."
                    : "The satchel keeps collected tools and clues. Press B to open it; J opens the journal, H asks for a hint, F interacts, and Esc pauses or closes a panel.";
                break;
        }

        _hudTourTitle.Text = $"{_hudTourStep + 1} / 4  ·  {title}";
        _hudTourBody.Text = body;
        _hudTourContinue.Text = _hudTourStep == 3
            ? "Click anywhere to begin"
            : "Click anywhere for the next tip";
        UpdateHudTourLayout();
    }

    private void CancelHudTour()
    {
        if (!_hudTourShowing)
            return;
        _hudTourShowing = false;
        if (_hudTourLayer != null)
            _hudTourLayer.Visible = false;
        if (GetTree().Paused)
            GetTree().Paused = false;
    }

    private void AdvanceHudTour()
    {
        if (!_hudTourShowing)
            return;
        _hudTourStep++;
        if (_hudTourStep >= 4)
        {
            if (Settings.Instance != null)
            {
                if (_hudTourIsMaze)
                    Settings.Instance.MazeHudTourSeen = true;
                else
                {
                    Settings.Instance.HouseHudTourSeen = true;
                    if ((SceneManager.CurrentScenePath ?? string.Empty).EndsWith("bedroom_prologue.tscn"))
                    {
                        Settings.Instance.PrologueTutorialSeen = true;
                        Settings.Instance.TutorialSeen = true;
                    }
                }
                Settings.Instance.Save();
            }
            _hudTourShowing = false;
            _hudTourLayer.Visible = false;
            GetTree().Paused = false;
            _topHudHoldTimer = TopHudHoldSeconds;
            AudioManager.Play(Sfx.UiBack, -6f);
            return;
        }

        AudioManager.Play(Sfx.PageTurn, -8f);
        UpdateHudTourStep();
    }

    private Control HudTourTarget()
    {
        return _hudTourStep switch
        {
            0 => _objectivePanel,
            1 => _statusPanel,
            2 => _hudTourIsMaze ? _controlsChip : _verbToggleButton,
            _ => _bagButton,
        };
    }

    private void UpdateHudTourLayout()
    {
        if (!_hudTourShowing || _hudTourLayer == null || _hudTourCallout == null)
            return;

        Control target = HudTourTarget();
        if (target == null || !target.IsInsideTree())
            return;

        Rect2 targetRect = GetControlCanvasRect(target).Grow(8f);
        float frame = 3f;
        _hudTourFrame[0].Position = targetRect.Position;
        _hudTourFrame[0].Size = new Vector2(targetRect.Size.X, frame);
        _hudTourFrame[1].Position = new Vector2(targetRect.Position.X, targetRect.End.Y - frame);
        _hudTourFrame[1].Size = new Vector2(targetRect.Size.X, frame);
        _hudTourFrame[2].Position = targetRect.Position;
        _hudTourFrame[2].Size = new Vector2(frame, targetRect.Size.Y);
        _hudTourFrame[3].Position = new Vector2(targetRect.End.X - frame, targetRect.Position.Y);
        _hudTourFrame[3].Size = new Vector2(frame, targetRect.Size.Y);

        Vector2 viewSize = GetViewport().GetVisibleRect().Size;
        float calloutWidth = Mathf.Min(420f, viewSize.X - 32f);
        float calloutHeight = 180f;
        bool targetNearTop = targetRect.GetCenter().Y < viewSize.Y * 0.5f;
        float calloutX = targetRect.GetCenter().X < viewSize.X * 0.5f
            ? viewSize.X - calloutWidth - 22f
            : 22f;
        float calloutY = targetNearTop ? viewSize.Y * 0.58f : viewSize.Y * 0.12f;
        calloutX = Mathf.Clamp(calloutX, 12f, Mathf.Max(12f, viewSize.X - calloutWidth - 12f));
        calloutY = Mathf.Clamp(calloutY, 12f, Mathf.Max(12f, viewSize.Y - calloutHeight - 12f));
        _hudTourCallout.Position = new Vector2(calloutX, calloutY);
        _hudTourCallout.Size = new Vector2(calloutWidth, calloutHeight);

        Vector2 targetPoint = targetRect.GetCenter();
        Vector2 calloutPoint = _hudTourCallout.Position + _hudTourCallout.Size *
            (targetNearTop ? new Vector2(0.08f, 0f) : new Vector2(0.92f, 1f));
        _hudTourLeader.Points = new[] { calloutPoint, targetPoint };
        Vector2 toTarget = (targetPoint - calloutPoint).Normalized();
        Vector2 arrowBase = targetPoint - toTarget * 12f;
        Vector2 arrowSide = new Vector2(-toTarget.Y, toTarget.X) * 6f;
        _hudTourArrowUpper.Points = new[] { targetPoint, arrowBase + arrowSide };
        _hudTourArrowLower.Points = new[] { targetPoint, arrowBase - arrowSide };
    }

    private static Rect2 GetControlCanvasRect(Control control)
    {
        Transform2D transform = control.GetGlobalTransform();
        Vector2[] corners =
        [
            transform * Vector2.Zero,
            transform * new Vector2(control.Size.X, 0f),
            transform * control.Size,
            transform * new Vector2(0f, control.Size.Y),
        ];
        float left = corners[0].X;
        float right = corners[0].X;
        float top = corners[0].Y;
        float bottom = corners[0].Y;
        foreach (Vector2 corner in corners)
        {
            left = Mathf.Min(left, corner.X);
            right = Mathf.Max(right, corner.X);
            top = Mathf.Min(top, corner.Y);
            bottom = Mathf.Max(bottom, corner.Y);
        }
        return new Rect2(left, top, right - left, bottom - top);
    }

    private float TargetCorruptionIntensity()
    {
        if (_context != UiContext.Game || GameState.Instance == null)
            return 0f;

        float v = GameState.Instance.Corruption01 * Settings.CorruptionIntensityOrDefault();
        if (Settings.ReduceMotionOrDefault())
            v *= 0.45f;
        return Mathf.Clamp(v, 0f, 1f);
    }

    /// <summary>During the collapse the shader itself is the takeover: it
    /// starts half-drowned and closes to full corruption as the count ends,
    /// whatever the underlying corruption value says.</summary>
    private float CollapseShaderTarget()
    {
        float left = GameState.Instance?.CollapseSecondsLeft ?? GameState.CollapseGraceSeconds;
        float progress = 1f - Mathf.Clamp(left / GameState.CollapseGraceSeconds, 0f, 1f);
        float v = 0.5f + progress * 0.5f;
        if (Settings.ReduceMotionOrDefault())
            v *= 0.6f;
        return Mathf.Clamp(v * Settings.CorruptionIntensityOrDefault(), 0f, 1f);
    }

    /// <summary>True while any modal surface owns the screen. GameState asks
    /// this so the collapse count never drains behind a menu.</summary>
    public bool IsBlockingOverlayOpen() => AnyPanelOpen();

    /// <summary>True while the shatter sequence owns the screen. Rooms
    /// that can force a shatter (a crumbling memory, a broken bridge)
    /// watch this to know when Mara has been given back to them.</summary>
    public bool IsShatterPlaying => _shatterPlaying;

    private void UpdateCollapsePulse()
    {
        if (!_collapseUiActive || GameState.Instance == null)
            return;

        float left = GameState.Instance.CollapseSecondsLeft;
        float progress = 1f - Mathf.Clamp(left / GameState.CollapseGraceSeconds, 0f, 1f);

        // Cracks spread with the count; the red drown pulses faster late.
        _collapseCracks?.SetFracture(0.08f + progress * 0.84f);
        double period = progress > 0.66f ? 130.0 : 230.0;
        float pulse = Settings.ReduceMotionOrDefault()
            ? 0.5f
            : 0.5f + 0.5f * (float)Math.Sin(Time.GetTicksMsec() / period);
        if (_collapseTint != null)
            _collapseTint.Color = new Color(0.38f, 0.02f, 0.05f, 0.10f + progress * 0.17f + pulse * 0.05f);
    }

    // =================================================================== input

    public override void _Input(InputEvent @event)
    {
        if (_hudTourShowing)
        {
            if (@event is InputEventMouseButton tourClick && tourClick.Pressed &&
                tourClick.ButtonIndex == MouseButton.Left)
                AdvanceHudTour();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Tab reveals the room's single authored landmark (not every
        // interactive); the ring follows the hold and clears on release.
        bool canRevealRoomTarget = _context == UiContext.Game && !GetTree().Paused &&
            !Dialogue.IsShowing && !AnyPanelOpen() && !FocusIsTextEditing() && !SceneManager.IsChanging;
        if (@event.IsActionPressed(InputSetup.RevealObjective) && canRevealRoomTarget)
        {
            _topHudHoldTimer = TopHudHoldSeconds;
            if (!_hotspotsHeld)
                RevealCurrentRoomTarget();
        }
        if (@event.IsActionReleased(InputSetup.RevealObjective) && _hotspotsHeld)
        {
            Hotspots.HideAll();
            _hotspotsHeld = false;
        }

        // The held-fragment moment takes the click for itself: admire,
        // then click, and it goes in the bag.
        if (_heldShowing && !GetTree().Paused)
        {
            bool advance = (@event is InputEventMouseButton heldClick
                    && heldClick.Pressed && heldClick.ButtonIndex == MouseButton.Left)
                || @event.IsActionPressed(InputSetup.AdvanceDialogue);
            if (advance)
            {
                if (_heldAge > 0.45f)
                {
                    if (_heldPhase == 0)
                        AdvanceHeldToShowcase();
                    else
                        DismissFragmentHeld();
                }
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        // Forward dialogue advance/skip (guaranteed path; see Dialogue docs).
        if (Dialogue.IsShowing)
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left
                && !AnyPanelOpen() && !GetTree().Paused)
                Dialogue.NotifyAdvancePressed();
            else if (@event.IsActionPressed(InputSetup.AdvanceDialogue) && !GetTree().Paused)
                Dialogue.NotifyAdvancePressed();
            else if (@event.IsActionPressed(InputSetup.SkipDialogue) && !GetTree().Paused)
                Dialogue.NotifySkipPressed();
        }

        // Right-click on the Recollection choice means "not all of it" — it
        // closes the choice while leaving Clarity armed for one object.
        if ((_recollectionPanel?.Visible ?? false)
            && @event is InputEventMouseButton recRight && recRight.Pressed
            && recRight.ButtonIndex == MouseButton.Right)
        {
            CloseRecollectionPanel();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_context == UiContext.Game && MemoryVerbSystem.Active != MemoryVerb.None
            && @event is InputEventMouseButton verbRight && verbRight.Pressed
            && verbRight.ButtonIndex == MouseButton.Right)
        {
            MemoryVerbSystem.Cancel();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Right-click releases Clarity from anywhere (ExamineHandler also does
        // this over tiles; this covers clicks over empty space/UI).
        if (_context == UiContext.Game && ClaritySystem.IsArmed
            && @event is InputEventMouseButton rmb && rmb.Pressed && rmb.ButtonIndex == MouseButton.Right)
        {
            ClaritySystem.Disarm();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_context != UiContext.Game)
        {
            // On the main menu, Esc closes whatever was opened from it.
            if (@event.IsActionPressed(InputSetup.PauseGame) && AnyPanelOpen())
            {
                HandleEscape();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_recollectionPanel?.Visible ?? false)
        {
            if (@event.IsActionPressed(InputSetup.PauseGame))
            {
                CloseRecollectionPanel();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_endingPlaying)
        {
            if (@event.IsActionPressed(InputSetup.AdvanceDialogue)
                || (@event is InputEventMouseButton emb && emb.Pressed && emb.ButtonIndex == MouseButton.Left))
            {
                _endingAdvanceRequested = true;
                GetViewport().SetInputAsHandled();
            }
            else if (@event.IsActionPressed(InputSetup.PauseGame) || @event.IsActionPressed(InputSetup.SkipDialogue))
            {
                _endingSkipRequested = true;
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_cutscenePlaying)
        {
            if (@event.IsActionPressed(InputSetup.AdvanceDialogue))
            {
                RequestCutsceneAdvance();
                GetViewport().SetInputAsHandled();
            }
            else if (@event.IsActionPressed(InputSetup.PauseGame) || @event.IsActionPressed(InputSetup.SkipDialogue))
            {
                RequestCutsceneSkip();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_shatterPlaying)
        {
            if (@event.IsActionPressed(InputSetup.AdvanceDialogue)
                || (@event is InputEventMouseButton smb && smb.Pressed && smb.ButtonIndex == MouseButton.Left))
            {
                _shatterAdvanceRequested = true;
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (@event.IsActionPressed(InputSetup.ToggleBag) && !FocusIsTextEditing())
        {
            ToggleBag();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed(InputSetup.PauseGame))
        {
            HandleEscape();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (GetTree().Paused)
            return;

        if (@event is InputEventKey flashlightKey && flashlightKey.Pressed &&
            !flashlightKey.Echo && flashlightKey.PhysicalKeycode == Key.L &&
            !FocusIsTextEditing() && !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
            !AnyPanelOpen() && !SceneManager.IsChanging && ToggleHouseFlashlight())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event.IsActionPressed(InputSetup.ToggleMemoryBar) &&
            SceneManager.Instance?.CurrentScene is HedgeMaze &&
            !FocusIsTextEditing() && !Dialogue.IsShowing && !Dialogue.IsInputBlocked && !AnyPanelOpen())
        {
            _memoryVerbBarExpanded = !_memoryVerbBarExpanded;
            RefreshMemoryVerbBar();
            AudioManager.Play(Sfx.UiClick, -8f);
            GetViewport().SetInputAsHandled();
            return;
        }

        // A click nothing claimed. Claimed clicks (examines, doors,
        // triggers) call SetInputAsHandled and never reach here. In an
        // active room, testing empty air now strains MEMORY: 2.0× the old
        // repeat-look unit, or 2.3× for another loose click in nearly the
        // same place. HUD-only areas are exempt; GameState also excludes
        // journeys, thresholds and sealed rooms.
        if (@event is InputEventMouseButton emptyClick && emptyClick.Pressed &&
            emptyClick.ButtonIndex == MouseButton.Left && !FocusIsTextEditing() && !AnyPanelOpen())
        {
            float penalty = 0f;
            var gs = GameState.Instance;
            if (gs != null && !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
                !_heldShowing && !SceneManager.IsChanging &&
                !IsHudOnlyClick(emptyClick.Position))
            {
                penalty = gs.RegisterNonInteractableClick(emptyClick.Position);
            }

            AudioManager.Play(Sfx.UiClick, -17f, 0.9f);
            if (penalty >= GameState.RepeatedNonInteractableClickPenalty)
                AudioManager.Play(Sfx.CorruptionGlitch, -18f, 0.75f);
            if (penalty > 0f && gs != null && gs.SetFlag("click_penalty_warned", save: false))
            {
                gs.SaveGame("click penalty learned");
                gs.Toast("Empty clicks strain the memory. Repeated looks strain it more.");
            }
            return;
        }

        // C remains reserved for crouching in the maze. Memory verbs
        // use E/G/T/R there too; the controls are revealed with Tab.

        if (@event.IsActionPressed(InputSetup.OpenJournal) && !FocusIsTextEditing())
        {
            OpenJournal();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.ToggleClarity) &&
                 SceneManager.Instance?.CurrentScene is not HedgeMaze && !FocusIsTextEditing())
        {
            if (!Dialogue.IsShowing)
                ClaritySystem.Toggle();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.MemoryEcho) && !FocusIsTextEditing())
        {
            if (!Dialogue.IsShowing)
                MemoryVerbSystem.Toggle(MemoryVerb.Echo);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.MemoryAnchor) && !FocusIsTextEditing())
        {
            if (!Dialogue.IsShowing)
                MemoryVerbSystem.Toggle(MemoryVerb.Anchor);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.MemoryTrace) && !FocusIsTextEditing())
        {
            if (!Dialogue.IsShowing)
                MemoryVerbSystem.Toggle(MemoryVerb.Trace);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.MemoryRelease) && !FocusIsTextEditing())
        {
            if (!Dialogue.IsShowing)
                MemoryVerbSystem.Toggle(MemoryVerb.Release);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.RequestHint) && !FocusIsTextEditing())
        {
            RequestHint();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(InputSetup.NavBack) && !FocusIsTextEditing())
        {
            GoBack();
            GetViewport().SetInputAsHandled();
        }
    }

    private bool ToggleHouseFlashlight()
    {
        var gs = GameState.Instance;
        if (gs == null || !gs.HasFlag("item_flashlight") ||
            !FlashlightInBagForHeldMoment(gs))
            return false;

        string sceneFile = SceneFileName(SceneManager.CurrentScenePath);
        bool blackoutRoom = gs.HasFlag("blackout_active") &&
            !gs.HasFlag("backup_power_on") &&
            (sceneFile is "room_1.tscn" or "room_2.tscn" or "room_3.tscn" or
                "room_4.tscn" or "room_5.tscn" or "journey_to_room_2.tscn" or
                "journey_to_room_3.tscn" or "journey_to_room_4.tscn");
        bool underHouse = sceneFile is "basement.tscn" or "vent_crawl.tscn";
        if (!blackoutRoom && !underHouse)
            return false;

        if (gs.DevToolsEnabled && gs.DevFreeFlashlight)
        {
            gs.ClearFlag("house_flashlight_off", save: false);
            ShowToast("Developer light is locked on.", 1.6f, true);
            return true;
        }

        bool wasOff = gs.HasFlag("house_flashlight_off");
        if (wasOff)
        {
            if (!gs.TryPrepareFlashlight())
            {
                ShowToast("The flashlight has no charge. Find a spare cell.", 2f, true);
                return true;
            }
            gs.ClearFlag("house_flashlight_off", save: false);
        }
        else
            gs.SetFlag("house_flashlight_off", save: false);

        bool isNowOn = wasOff;
        AudioManager.Play(Sfx.FlashlightClick, isNowOn ? -7f : -9f);
        ShowToast(isNowOn ? "Flashlight on — mouse aims the beam." :
            "Flashlight off — press L to turn it back on.", 1.8f, true);
        return true;
    }

    /// <summary>Screen furniture that is allowed to receive a harmless
    /// click even where its labels are mouse-transparent. Actual buttons
    /// are consumed by GUI input before _UnhandledInput in any case.</summary>
    private bool IsHudOnlyClick(Vector2 position)
    {
        if (position.Y >= 606f)
            return true;
        if (position.X < 520f && position.Y < 132f) // objective / room label
            return true;
        if (position.X > 780f && position.Y < 252f) // MEMORY, bag, Remember It All
            return true;
        if ((_backButton?.Visible ?? false) && _backButton.GetGlobalRect().Grow(6f).HasPoint(position))
            return true;
        if ((_forwardButton?.Visible ?? false) && _forwardButton.GetGlobalRect().Grow(6f).HasPoint(position))
            return true;
        if ((_verbPanel?.Visible ?? false) && _verbPanel.GetGlobalRect().Grow(6f).HasPoint(position))
            return true;
        return false;
    }

    /// <summary>
    /// Exact live hit-test for room scripts whose _Input runs in the room
    /// SubViewport before these root-HUD buttons can claim the same press.
    /// Only visible, enabled buttons protect their own rectangles. The
    /// mouse-transparent Memory Verb panel/row deliberately do not: its
    /// empty corners sit over real floor-level room hotspots (notably Room
    /// 5's scattered photographs), and those painted things must remain
    /// clickable whenever no actual button is covering them.
    /// </summary>
    public bool IsPointOverInteractiveHud(Vector2 position)
    {
        if (_context != UiContext.Game)
            return false;
        if (IsBlockingOverlayOpen())
            return true;

        bool Over(Control control)
        {
            if (control == null || !control.Visible || !control.IsVisibleInTree())
                return false;
            if (control is Button button && button.Disabled)
                return false;
            return control.GetGlobalRect().Grow(2f).HasPoint(position);
        }

        if (Over(_bagButton) || Over(_clarityButton) || Over(_backButton) || Over(_forwardButton) ||
            Over(_verbToggleButton))
            return true;
        if (_topHudAlpha > 0.02f && Over(_rememberButton))
            return true;

        foreach (var button in _verbButtons.Values)
        {
            if (Over(button))
                return true;
        }

        return false;
    }

    private void HandleEscape()
    {
        if (_confirmPanel != null && _confirmPanel.Visible)
        {
            var cancel = _confirmCancelAction;
            CloseConfirm();
            cancel?.Invoke();
            return;
        }
        if (_devPanel?.Visible ?? false)
        {
            CloseDeveloperPanel(backToPause: _context == UiContext.Game);
            return;
        }
        if (_tutorialPanel.Visible)
        {
            CloseTutorial();
            return;
        }
        if (_bagPanel.Visible)
        {
            CloseBag(backToPause: _openedBagFromPause);
            return;
        }
        if (_settingsPanel.Visible)
        {
            CloseSettings(backToPause: _openedSettingsFromPause);
            return;
        }
        if (_journalPanel.Visible)
        {
            CloseJournal(backToPause: false);
            if (_openedJournalFromPause)
            {
                _pausePanel.Visible = true;
                _openedJournalFromPause = false;
            }
            return;
        }
        if (MemoryVerbSystem.Active != MemoryVerb.None && !GetTree().Paused)
        {
            MemoryVerbSystem.Cancel();
            return;
        }
        if (ClaritySystem.IsArmed && !GetTree().Paused)
        {
            // First Esc releases Clarity; it takes a second Esc to pause.
            ClaritySystem.Disarm();
            return;
        }

        if (GetTree().Paused)
            ResumeGame();
        else
            PauseGame();
    }

    private bool _openedJournalFromPause;
    private bool _openedSettingsFromPause;

    private bool FocusIsTextEditing()
    {
        var focus = GetViewport().GuiGetFocusOwner();
        return focus is LineEdit or TextEdit or SpinBox;
    }

    private bool AnyPanelOpen()
    {
        return (_pausePanel?.Visible ?? false) || (_settingsPanel?.Visible ?? false)
               || (_devPanel?.Visible ?? false)
               || (_journalPanel?.Visible ?? false) || (_bagPanel?.Visible ?? false) || (_tutorialPanel?.Visible ?? false)
               || (_cutsceneRoot?.Visible ?? false) || (_endingRoot?.Visible ?? false)
               || (_shatterRoot?.Visible ?? false)
               || (_recollectionPanel?.Visible ?? false)
               || (_photoPanel?.Visible ?? false)
               || (_confirmPanel?.Visible ?? false)
               || _hudTourShowing;
    }

    private void RequestHint()
    {
        if (GameState.Instance == null || Dialogue.IsShowing)
            return;

        var (text, objectToPulse) = GameState.Instance.RequestHint();
        AudioManager.Play(Sfx.PageTurn, -9f);
        ShowToast(text, seconds: 5.5f);
        if (!string.IsNullOrEmpty(objectToPulse))
            Hotspots.RevealObject(objectToPulse);
    }

    // ========================================================== back navigation

    private void BuildBackButton()
    {
        _backButton = new Button { Text = "\u2190 Step Back", Visible = false };
        if (_font != null)
            _backButton.AddThemeFontOverride("font", _font);
        _backButton.AddThemeFontSizeOverride("font_size", 22);
        _backButton.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.82f));
        _backButton.AddThemeColorOverride("font_hover_color", new Color(1f, 0.96f, 0.85f));

        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.78f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.35f),
        };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(4);
        normal.SetContentMarginAll(8);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.16f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.5f),
        };
        hover.SetBorderWidthAll(1);
        hover.SetCornerRadiusAll(4);
        hover.SetContentMarginAll(8);
        _backButton.AddThemeStyleboxOverride("normal", normal);
        _backButton.AddThemeStyleboxOverride("hover", hover);
        _backButton.AddThemeStyleboxOverride("pressed", hover);
        _backButton.AddThemeStyleboxOverride("focus", hover);

        // Bottom-left, just above the controls reminder. Focus off so Space /
        // Enter (dialogue advance) can never re-press it after a click.
        _backButton.AnchorLeft = 0;
        _backButton.AnchorRight = 0;
        _backButton.AnchorTop = 1;
        _backButton.AnchorBottom = 1;
        _backButton.OffsetLeft = 16;
        _backButton.OffsetRight = 268;
        _backButton.OffsetTop = -88;
        _backButton.OffsetBottom = -44;
        _backButton.TooltipText = "Return to the previous view (Q)";
        _backButton.FocusMode = Control.FocusModeEnum.None;
        _backButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        _backButton.Pressed += GoBack;
        _hud.AddChild(_backButton);
    }

    private void BuildMemoryVerbBar()
    {
        _verbPanel = new PanelContainer
        {
            Visible = false,
            Name = "MemoryVerbBar",
            // Only the actual buttons should claim clicks; the panel's
            // empty corners must never cover a floor-level hotspot.
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.55f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.45f),
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = 10;
        style.ContentMarginRight = 10;
        style.ContentMarginTop = 5;
        style.ContentMarginBottom = 5;
        _verbPanel.AddThemeStyleboxOverride("panel", style);
        _verbPanel.AnchorLeft = 0.5f;
        _verbPanel.AnchorRight = 0.5f;
        _verbPanel.AnchorTop = 1f;
        _verbPanel.AnchorBottom = 1f;
        _verbPanel.OffsetLeft = -78;
        _verbPanel.OffsetRight = 78;
        _verbPanel.OffsetTop = -58;
        _verbPanel.OffsetBottom = -2;
        _verbPanel.ClipContents = true;

        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 6);
        _verbPanel.AddChild(row);

        // The title is the tab handle: collapse the four verbs away when
        // the thing Mara needs to touch is on the floor beneath them.
        _verbToggleButton = MakeButton("MEMORY  −", 16);
        _verbToggleButton.Name = "MemoryVerbToggleButton";
        _verbToggleButton.CustomMinimumSize = new Vector2(132, 36);
        _verbToggleButton.FocusMode = Control.FocusModeEnum.None;
        _verbToggleButton.TooltipText = "Collapse or expand the Memory Verb bar";
        _verbToggleButton.Pressed += () =>
        {
            _memoryVerbBarExpanded = !_memoryVerbBarExpanded;
            RefreshMemoryVerbBar();
        };
        row.AddChild(_verbToggleButton);

        MemoryVerb[] verbs = [MemoryVerb.Echo, MemoryVerb.Anchor, MemoryVerb.Trace, MemoryVerb.Release];
        foreach (var verb in verbs)
        {
            var captured = verb;
            var button = MakeButton(string.Empty, 19);
            button.Name = $"{verb}VerbButton";
            button.CustomMinimumSize = new Vector2(128, 36);
            button.FocusMode = Control.FocusModeEnum.None;
            button.Visible = false;
            button.Pressed += () => MemoryVerbSystem.Toggle(captured);
            _verbButtons[verb] = button;
            row.AddChild(button);
        }

        _memoryEmptyLabel = MakeLabel("New verbs appear here as she learns", 12,
            new Color(0.76f, 0.72f, 0.64f, 0.86f));
        _memoryEmptyLabel.CustomMinimumSize = new Vector2(205f, 36f);
        _memoryEmptyLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _memoryEmptyLabel.VerticalAlignment = VerticalAlignment.Center;
        _memoryEmptyLabel.Visible = false;
        row.AddChild(_memoryEmptyLabel);

        _mazeJournalButton = MakeButton("J — Journal", 16);
        _mazeJournalButton.Name = "MazeJournalButton";
        _mazeJournalButton.CustomMinimumSize = new Vector2(132, 36);
        _mazeJournalButton.FocusMode = Control.FocusModeEnum.None;
        _mazeJournalButton.Visible = false;
        _mazeJournalButton.Pressed += () => OpenJournal();
        row.AddChild(_mazeJournalButton);

        _hud.AddChild(_verbPanel);
    }

    private void RefreshMemoryVerbBar()
    {
        if (_verbPanel == null)
            return;

        var gs = GameState.Instance;
        MemoryVerb activeVerb = gs?.ActiveVerb ?? MemoryVerb.None;
        if (activeVerb != _lastActiveMemoryVerb)
        {
            // Once Mara is holding a verb, get the bar out from under her
            // hand: its target may be exactly where the bar was sitting.
            if (activeVerb != MemoryVerb.None)
                _memoryVerbBarExpanded = false;
            _lastActiveMemoryVerb = activeVerb;
        }

        bool inMaze = SceneManager.Instance?.CurrentScene is HedgeMaze;
        bool showExpanded = _memoryVerbBarExpanded;
        bool anyUnlocked = false;
        foreach (var (verb, button) in _verbButtons)
        {
            bool unlocked = gs != null && gs.HasVerb(verb);
            anyUnlocked |= unlocked;
            bool active = unlocked && gs.ActiveVerb == verb;
            button.Visible = unlocked && showExpanded;
            button.Disabled = false;
            button.Text = $"{(active ? "◆ " : string.Empty)}{MemoryVerbSystem.HotkeyLabel(verb)} — {MemoryVerbSystem.DisplayName(verb)}";
            button.TooltipText = MemoryVerbSystem.Description(verb) + " Right-click or Esc releases it.";
            button.AddThemeColorOverride("font_color", active
                ? new Color(1f, 0.9f, 0.62f)
                : new Color(0.93f, 0.89f, 0.82f));
        }

        bool keepTabVisible = _context == UiContext.Game;
        if (_verbToggleButton != null)
        {
            _verbToggleButton.Visible = anyUnlocked || keepTabVisible;
            string shortcutHint = inMaze ? "  V" : string.Empty;
            _verbToggleButton.Text = showExpanded
                ? $"MEMORY  −{shortcutHint}"
                : activeVerb != MemoryVerb.None
                    ? $"◆ {MemoryVerbSystem.DisplayName(activeVerb)}  +{shortcutHint}"
                    : $"MEMORY  +{shortcutHint}";
            _verbToggleButton.TooltipText = showExpanded
                ? $"Collapse the Memory Verb bar{(inMaze ? " (V)" : string.Empty)}"
                : activeVerb != MemoryVerb.None
                    ? $"{MemoryVerbSystem.DisplayName(activeVerb)} is held — expand the Memory Verb bar{(inMaze ? " (V)" : string.Empty)}"
                    : $"Expand the Memory Verb bar{(inMaze ? " (V)" : string.Empty)}";
            _verbToggleButton.AddThemeColorOverride("font_color", activeVerb != MemoryVerb.None
                ? new Color(1f, 0.9f, 0.62f)
                : new Color(0.88f, 0.78f, 0.60f));
        }

        // The Memory tab stays centered along the bottom in every gameplay
        // room; only its width changes as the verbs unfold or tuck away.
        bool ordinaryBarVisible = _context == UiContext.Game &&
            (!GetTree().Paused || _hudTourShowing) &&
            (!AnyPanelOpen() || _hudTourShowing) && !Dialogue.IsShowing && !SceneManager.IsChanging;
        _verbPanel.Visible = ordinaryBarVisible && (anyUnlocked || keepTabVisible);
        if (_memoryEmptyLabel != null)
            _memoryEmptyLabel.Visible = showExpanded && !anyUnlocked;
        if (_mazeJournalButton != null)
            _mazeJournalButton.Visible = inMaze && showExpanded;

        float targetWidth = 132f + 24f;
        int visibleChildren = 1;
        if (showExpanded)
        {
            foreach (var (_, button) in _verbButtons)
            {
                if (button.Visible)
                {
                    targetWidth += button.CustomMinimumSize.X;
                    visibleChildren++;
                }
            }
            if (_memoryEmptyLabel?.Visible == true)
            {
                targetWidth += _memoryEmptyLabel.CustomMinimumSize.X;
                visibleChildren++;
            }
            if (_mazeJournalButton?.Visible == true)
            {
                targetWidth += _mazeJournalButton.CustomMinimumSize.X;
                visibleChildren++;
            }
            targetWidth += Mathf.Max(0, visibleChildren - 1) * 6f;
        }
        AnimateMemoryBarWidth(targetWidth, showExpanded);
    }

    private void AnimateMemoryBarWidth(float width, bool expanded)
    {
        if (_verbPanel == null || Mathf.Abs(width - _memoryBarTargetWidth) < 0.5f)
            return;

        _memoryBarTargetWidth = width;
        if (_memoryBarTween?.IsRunning() == true)
            _memoryBarTween.Kill();

        float halfWidth = width * 0.5f;
        _verbPanel.OffsetTop = expanded ? -50f : -66f;
        _verbPanel.Modulate = new Color(1f, 1f, 1f, 0.62f);
        _memoryBarTween = CreateTween();
        _memoryBarTween.SetPauseMode(Tween.TweenPauseMode.Process);
        _memoryBarTween.SetTrans(Tween.TransitionType.Cubic);
        _memoryBarTween.SetEase(expanded ? Tween.EaseType.Out : Tween.EaseType.In);
        _memoryBarTween.TweenProperty(_verbPanel, "offset_left", -halfWidth, 0.2f);
        _memoryBarTween.Parallel().TweenProperty(_verbPanel, "offset_right", halfWidth, 0.2f);
        _memoryBarTween.Parallel().TweenProperty(_verbPanel, "offset_top", -58f, 0.2f);
        _memoryBarTween.Parallel().TweenProperty(_verbPanel, "modulate:a", 1f, 0.2f);
    }

    /// <summary>Keeps the Step Back button in sync with the live scene: shown
    /// in-game whenever the current view has somewhere to step back to
    /// (puzzle -&gt; its room, room -&gt; previous room), never over dialogue,
    /// panels or a scene change. Label/target refresh only on scene change.</summary>
    private void RefreshBackButton()
    {
        if (_backButton == null)
            return;

        string current = SceneManager.CurrentScenePath ?? string.Empty;
        if (current != _navSceneCachePath)
        {
            _navSceneCachePath = current;
            bool chestLock = current == "res://scenes/world/lockpick_puzzle.tscn" &&
                (GameState.Instance?.HasFlag(HedgeMaze.LockboxTargetFlag) ?? false);
            if (chestLock)
            {
                _backTargetPath = "res://scenes/world/hedge_maze.tscn";
                _backButton.Text = "Back to maze";
            }
            else if (SceneManager.TryGetBackTarget(current, out string target, out string label))
            {
                _backTargetPath = target;
                _backButton.Text = label;
            }
            else
            {
                _backTargetPath = string.Empty;
            }
        }

        _backButton.Visible = _context == UiContext.Game
                              && !string.IsNullOrEmpty(_backTargetPath)
                              && !HasOwnWayOut(current)
                              && !AnyPanelOpen()
                              && !Dialogue.IsShowing
                              && !SceneManager.IsChanging
                              && !GetTree().Paused;
    }

    private void GoBack()
    {
        if (string.IsNullOrEmpty(_backTargetPath) || SceneManager.IsChanging ||
            Dialogue.IsShowing || AnyPanelOpen() || GetTree().Paused)
            return;

        MemoryVerbSystem.Cancel(silent: true);
        if (ClaritySystem.IsArmed)
            ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();
        AudioManager.Play(Sfx.UiBack, -6f);
        var gs = GameState.Instance;
        if (gs != null && SceneManager.CurrentScenePath == "res://scenes/world/lockpick_puzzle.tscn" &&
            gs.HasFlag(HedgeMaze.LockboxTargetFlag))
        {
            gs.ClearFlag(HedgeMaze.LockboxTargetFlag, save: false);
        }
        SceneManager.ChangeScene(_backTargetPath);
    }

    /// <summary>Step Back's mirror, bottom-right — and only ever a
    /// one-room step: the Leave her current fragment has earned.
    /// There is deliberately no "return to the new room": every
    /// trip through this house is walked, both ways, every time,
    /// in the dark as much as in the light.</summary>
    private void BuildForwardButton()
    {
        _forwardButton = new Button { Text = "Leave \u2192", Visible = false };
        if (_font != null)
            _forwardButton.AddThemeFontOverride("font", _font);
        _forwardButton.AddThemeFontSizeOverride("font_size", 20);
        _forwardButton.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.82f));
        _forwardButton.AddThemeColorOverride("font_hover_color", new Color(1f, 0.96f, 0.85f));

        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.78f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.35f),
        };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(4);
        normal.SetContentMarginAll(8);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.16f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.5f),
        };
        hover.SetBorderWidthAll(1);
        hover.SetCornerRadiusAll(4);
        hover.SetContentMarginAll(8);
        _forwardButton.AddThemeStyleboxOverride("normal", normal);
        _forwardButton.AddThemeStyleboxOverride("hover", hover);
        _forwardButton.AddThemeStyleboxOverride("pressed", hover);
        _forwardButton.AddThemeStyleboxOverride("focus", hover);

        _forwardButton.AnchorLeft = 1;
        _forwardButton.AnchorRight = 1;
        _forwardButton.AnchorTop = 1;
        _forwardButton.AnchorBottom = 1;
        _forwardButton.OffsetLeft = -268;
        _forwardButton.OffsetRight = -16;
        _forwardButton.OffsetTop = -136;
        _forwardButton.OffsetBottom = -92;
        _forwardButton.TooltipText = "Leave this room — walked, like everywhere in this house";
        _forwardButton.FocusMode = Control.FocusModeEnum.None;
        _forwardButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        _forwardButton.Pressed += GoForward;
        _hud.AddChild(_forwardButton);
    }

    private void RefreshForwardButton()
    {
        if (_forwardButton == null)
            return;

        var gs = GameState.Instance;
        string cacheKey = $"{SceneManager.CurrentScenePath}|{LeaveSignature(gs)}";
        if (cacheKey != _forwardCacheKey)
        {
            _forwardCacheKey = cacheKey;
            // There is no "Return" anymore — no button carries Mara
            // to a room her feet aren't taken to. This button only
            // ever walks ONE room onward, the room her current
            // fragment has opened, and SceneManager turns the trip
            // into the walked journey like every other leaving.
            // The blackout changes nothing here: the dark house is
            // crossed the same way, one walked room at a time (and
            // the afternoon still refuses her in the dark, at the
            // wardrobe, in her own words).
            if (gs != null && gs.TryGetLeaveScene(out string leaveTarget))
            {
                _forwardTargetPath = leaveTarget;
                _forwardButton.Text = $"Leave for {ForwardSceneName(leaveTarget)} \u2192";
                _forwardButton.TooltipText = "Leave this room — what you carry is enough, and you can come back";
            }
            else
            {
                _forwardTargetPath = string.Empty;
            }
        }

        _forwardButton.Visible = _context == UiContext.Game
                                 && !string.IsNullOrEmpty(_forwardTargetPath)
                                 && !AnyPanelOpen()
                                 && !Dialogue.IsShowing
                                 && !SceneManager.IsChanging
                                 && !GetTree().Paused;
    }

    /// <summary>Everything the Leave button's existence depends on, as
    /// a short string for the nav cache key — so the moment a fragment
    /// lands in the bag (same scene, same furthest), the button can
    /// appear without waiting for a scene change to notice.</summary>
    private static string LeaveSignature(GameState gs)
    {
        if (gs == null)
            return "-";
        string sig = string.Empty;
        for (int i = 0; i < 6; i++)
            sig += gs.IsShardRecovered(i) ? "1" : "0";
        sig += gs.HasFlag("backup_power_on") ? "1" : "0";
        return sig;
    }

    private static string ForwardSceneName(string scenePath)
    {
        string file = scenePath ?? string.Empty;
        int slash = file.LastIndexOf('/');
        if (slash >= 0)
            file = file.Substring(slash + 1);
        return file switch
        {
            "bedroom_prologue.tscn" => "the bedroom",
            "journey_to_room_2.tscn" => "the way to the sitting room",
            "journey_to_room_3.tscn" => "the way to the kept room",
            "journey_to_room_4.tscn" => "the way to the hallway",
            "journey_to_hedge_maze.tscn" => "the empty road",
            "room_1.tscn" => "the kitchen",
            "room_1_puzzle.tscn" => "the kitchen drawer",
            "room_2.tscn" => "the sitting room",
            "room_2_puzzle.tscn" => "the table drawer",
            "room_3.tscn" => "the kept room",
            "room_4.tscn" => "the hallway",
            "Room_4_puzzle.tscn" => "the brass door",
            "room_5.tscn" => "the sliding room",
            "room_6.tscn" => "the last afternoon",
            "hedge_maze.tscn" => "the green walls",
            "room_7.tscn" => "the last room",
            _ => "the new room",
        };
    }

    private void GoForward()
    {
        if (string.IsNullOrEmpty(_forwardTargetPath) || SceneManager.IsChanging ||
            Dialogue.IsShowing || AnyPanelOpen() || GetTree().Paused)
            return;

        // The last afternoon is only ever reached through the
        // wardrobe. The button names the wish; Room 5 walks it —
        // or, in the blackout, refuses it in Mara's own words.
        if (_forwardTargetPath.EndsWith("room_6.tscn") &&
            (SceneManager.CurrentScenePath ?? string.Empty).EndsWith("room_5.tscn") &&
            SceneManager.Instance?.CurrentScene is Room5Final room5)
        {
            AudioManager.Play(Sfx.UiClick, -6f);
            room5.LeaveForAfternoon();
            return;
        }

        MemoryVerbSystem.Cancel(silent: true);
        if (ClaritySystem.IsArmed)
            ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();
        AudioManager.Play(Sfx.UiClick, -6f);
        SceneManager.ChangeScene(_forwardTargetPath);
    }

    /// <summary>"Remember it all" as a standing HUD affordance: while a
    /// Recollection is available it sits just below the persistent status chip,
    /// in gold, instead of depending on the player arming Clarity at the lucky moment.</summary>
    private void BuildRememberButton()
    {
        _rememberButton = new Button { Name = "RememberItAllButton", Text = "\u2726 Remember it all", Visible = false };
        if (_font != null)
            _rememberButton.AddThemeFontOverride("font", _font);
        _rememberButton.AddThemeFontSizeOverride("font_size", 20);
        _rememberButton.AddThemeColorOverride("font_color", new Color(1f, 0.88f, 0.58f));
        _rememberButton.AddThemeColorOverride("font_hover_color", new Color(1f, 0.95f, 0.75f));

        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.11f, 0.04f, 0.62f),
            BorderColor = new Color(1f, 0.82f, 0.45f, 0.55f),
        };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(4);
        normal.SetContentMarginAll(8);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.65f, 0.3f, 0.3f),
            BorderColor = new Color(1f, 0.9f, 0.6f, 0.85f),
        };
        hover.SetBorderWidthAll(1);
        hover.SetCornerRadiusAll(4);
        hover.SetContentMarginAll(8);
        _rememberButton.AddThemeStyleboxOverride("normal", normal);
        _rememberButton.AddThemeStyleboxOverride("hover", hover);
        _rememberButton.AddThemeStyleboxOverride("pressed", hover);
        _rememberButton.AddThemeStyleboxOverride("focus", hover);

        // Just below the persistent top-right status chip.
        _rememberButton.AnchorLeft = 1;
        _rememberButton.AnchorRight = 1;
        _rememberButton.AnchorTop = 0;
        _rememberButton.AnchorBottom = 0;
        _rememberButton.OffsetLeft = -316;
        _rememberButton.OffsetRight = -88;
        _rememberButton.OffsetTop = 140;
        _rememberButton.OffsetBottom = 184;
        _rememberButton.TooltipText = "Spend ALL Clarity: everything left in this room shows itself truly";
        _rememberButton.FocusMode = Control.FocusModeEnum.None;
        _rememberButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        _rememberButton.Pressed += () =>
        {
            _recollectionOfferedThisArming = true;
            MaybeOfferRecollection();
        };
        _hud.AddChild(_rememberButton);
    }

    private void RefreshRememberButton()
    {
        if (_rememberButton == null)
            return;

        var gs = GameState.Instance;
        _rememberButton.Visible = _context == UiContext.Game
                                  && gs != null
                                  && InTileRoom()
                                  && gs.CanRecollect(out _, out _)
                                  && !AnyPanelOpen()
                                  && !Dialogue.IsShowing
                                  && !SceneManager.IsChanging
                                  && !GetTree().Paused;
    }

    // ================================================================= context

    private void RefreshGameplayHudVisibility()
    {
        if (_hud == null)
            return;

        var gs = GameState.Instance;
        bool hideHud = gs != null && gs.DevToolsEnabled && gs.DevHideHud;
        _hud.Visible = _context == UiContext.Game && !hideHud;
    }

    private void UpdateContext(bool force = false)
    {
        string sceneFile = GetTree().CurrentScene?.SceneFilePath ?? string.Empty;
        UiContext next = sceneFile switch
        {
            "res://scenes/ui/main_menu.tscn" => UiContext.Menu,
            "res://scenes/managers/game_manager.tscn" => UiContext.Game,
            _ => UiContext.Intro,
        };

        if (!force && next == _context)
            return;
        _context = next;
        // Whatever is in the bag when a run is opened again is old news.
        if (next == UiContext.Menu)
            ForgetHeldMoments();

        RefreshGameplayHudVisibility();
        _corruptionRect.Visible = next == UiContext.Game;
        if (next == UiContext.Game && _tutorialPanel.Visible)
            GetTree().Paused = true;

        if (next != UiContext.Game)
        {
            Hotspots.HideAll();
            if (GetTree().Paused)
                ResumeGame();
            _pausePanel.Visible = false;
            if (_devPanel != null)
                _devPanel.Visible = false;
            _journalPanel.Visible = false;
            _bagPanel.Visible = false;
            _openedBagFromPause = false;
            if (_cutscenePlaying)
                RequestCutsceneSkip();
            if (next == UiContext.Intro)
                _tutorialPanel.Visible = false;
            if (next != UiContext.Menu)
                _settingsPanel.Visible = false;
        }

        RefreshHud();
    }

    // ================================================================ pause UI

    public void PauseGame()
    {
        if (_context != UiContext.Game)
            return;

        MemoryVerbSystem.Cancel(silent: true);
        GameState.Instance?.SaveGame("pause");
        RefreshDeveloperChrome();
        GetTree().Paused = true;
        _pausePanel.Visible = true;
        AudioManager.Play(Sfx.UiClick, -6f);
        AudioManager.Instance?.SetPausedDuck(true);
        (_pausePanel.GetNodeOrNull<BaseButton>("Center/Panel/VBox/ResumeButton"))?.GrabFocus();
    }

    public void ResumeGame()
    {
        GetTree().Paused = false;
        _pausePanel.Visible = false;
        if (_devPanel != null)
            _devPanel.Visible = false;
        _journalPanel.Visible = false;
        _bagPanel.Visible = false;
        _openedBagFromPause = false;
        _settingsPanel.Visible = false;
        AudioManager.Instance?.SetPausedDuck(false);
    }

    private void QuitToMenu()
    {
        GameState.Instance?.SaveGame("quit to menu");
        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);
        ResumeGame();
        AudioManager.Instance?.StopAmbience();
        GetTree().ChangeSceneToFile(MainMenuScenePath);
    }

    // ============================================================== settings UI

    /// <summary>Hidden developer shortcut: five Settings presses
    /// inside ten seconds. The pause/menu Settings buttons and
    /// the Settings panel's own title button all feed this same
    /// counter, so the five presses can be made consecutively
    /// without having to close and reopen the panel between them.</summary>
    public void OnSettingsButtonPressed()
    {
        if (GameState.Instance?.DeveloperModeActive == true)
        {
            OpenDeveloperPanel(fromPause: _context == UiContext.Game);
            return;
        }

        ulong now = Time.GetTicksMsec();
        if (_settingsPressSequenceStartedMsec == 0 ||
            now - _settingsPressSequenceStartedMsec > 10000)
        {
            _settingsPressCount = 0;
            _settingsPressSequenceStartedMsec = now;
        }
        _settingsPressCount++;

        if (_settingsPressCount >= 5)
        {
            _settingsPressCount = 0;
            _settingsPressSequenceStartedMsec = 0;
            EnterDeveloperMode();
            return;
        }

        if (_settingsPanel?.Visible ?? false)
        {
            AudioManager.Play(Sfx.UiClick, -8f, 0.95f + _settingsPressCount * 0.04f);
            return;
        }
        OpenSettings();
    }

    private void EnterDeveloperMode()
    {
        var gs = GameState.Instance;
        if (gs == null || !gs.BeginDeveloperSession())
            return;

        AudioManager.Play(Sfx.ClarifyReveal, -6f, 1.08f);
        OpenDeveloperPanel(fromPause: _context == UiContext.Game);
    }

    private void OpenDeveloperPanel(bool fromPause = false)
    {
        if (_devPanel == null || GameState.Instance?.DeveloperModeActive != true)
            return;

        _openedDevFromPause = fromPause || (_pausePanel?.Visible ?? false);
        if (_pausePanel != null)
            _pausePanel.Visible = false;
        if (_settingsPanel != null)
            _settingsPanel.Visible = false;
        if (_context == UiContext.Game)
            GetTree().Paused = true;

        _devPanel.Visible = true;
        RefreshDeveloperChrome();
        AudioManager.Play(Sfx.PageTurn, -8f, 0.9f);
    }

    private void CloseDeveloperPanel(bool backToPause)
    {
        if (_devPanel != null)
            _devPanel.Visible = false;
        AudioManager.Play(Sfx.UiBack, -6f);
        if (backToPause && _context == UiContext.Game)
        {
            _pausePanel.Visible = true;
            GetTree().Paused = true;
            RefreshDeveloperChrome();
        }
        _openedDevFromPause = false;
    }

    private void RefreshDeveloperChrome()
    {
        bool active = GameState.Instance?.DeveloperModeActive == true;
        RefreshDevToolToggles();
        if (_devPauseButton != null)
            _devPauseButton.Visible = active;
        if (_pauseSaveButton != null)
        {
            _pauseSaveButton.Text = active
                ? "Preserve Memory (off in Dev Mode)"
                : "Preserve Memory (Save)";
        }
        if (_devStatusLabel != null)
        {
            string current = _context == UiContext.Menu
                ? "main menu"
                : string.IsNullOrWhiteSpace(SceneManager.CurrentScenePath)
                    ? "no location loaded"
                    : SceneManager.CurrentScenePath;
            _devStatusLabel.Text = active
                ? $"ACTIVE — choose a location. Every jump refills Mara's Bag with all fragments, practical items, negatives, verbs, clues, Clarity and lockpicks. Progress in this session is not saved. Current: {current}"
                : "Dev Mode is not active.";
        }
    }

    private void CopyMazeCoordinatesToClipboard()
    {
        if (SceneManager.Instance?.CurrentScene is not HedgeMaze maze)
        {
            if (_devStatusLabel != null)
                _devStatusLabel.Text = "Coordinates can be copied while the hedge maze is loaded.";
            return;
        }

        string coordinates = maze.CopyCoordinatesToClipboard();
        if (_devStatusLabel != null)
            _devStatusLabel.Text = $"COPIED TO CLIPBOARD — {coordinates}";
    }

    private void TeleportToDeveloperLocation(string label, string scenePath)
    {
        var gs = GameState.Instance;
        if (gs == null || string.IsNullOrWhiteSpace(scenePath))
            return;

        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();
        RoomJourney.PendingJourneyId = null;
        RoomJourney.PendingDestination = null;

        bool fromMenu = _context == UiContext.Menu;
        bool prepared = fromMenu
            ? gs.PrepareDeveloperStart(scenePath)
            : gs.PrepareDeveloperLocation(scenePath);
        if (!prepared)
        {
            if (_devStatusLabel != null)
                _devStatusLabel.Text = "Developer jump could not be prepared. The preserved memory was not touched.";
            return;
        }

        if (scenePath.EndsWith("/lockpick_rewind.tscn"))
            LockpickRewindJourney.Arm(false, false, false, 0);

        if (_devPanel != null)
            _devPanel.Visible = false;
        if (_settingsPanel != null)
            _settingsPanel.Visible = false;
        _openedDevFromPause = false;
        GetTree().Paused = false;
        AudioManager.Instance?.SetPausedDuck(false);
        RefreshHud();
        RefreshDeveloperChrome();

        if (fromMenu)
        {
            SceneManager.ArmDirectSceneChange(scenePath);
            AudioManager.Instance?.StopMusic(0.4f);
            GetTree().ChangeSceneToFile(GameManagerScenePath);
        }
        else
        {
            ShowToast($"DEV MODE — {label}. Full Bag; this test session is not saved.", 4.5f);
            SceneManager.ChangeSceneDirect(scenePath);
        }
    }

    private void ExitDeveloperMode()
    {
        var gs = GameState.Instance;
        if (gs == null)
            return;

        string restoredScene = gs.EndDeveloperSession();
        gs.SetDevToolsEnabled(false);
        _settingsPressCount = 0;
        _settingsPressSequenceStartedMsec = 0;
        if (_devPanel != null)
            _devPanel.Visible = false;
        if (_settingsPanel != null)
            _settingsPanel.Visible = false;
        _openedDevFromPause = false;
        RefreshDeveloperChrome();
        RefreshHud();

        if (_context == UiContext.Menu)
            return;

        GetTree().Paused = false;
        AudioManager.Instance?.SetPausedDuck(false);
        if (!string.IsNullOrWhiteSpace(restoredScene))
        {
            SceneManager.ChangeSceneDirect(restoredScene);
        }
        else
        {
            AudioManager.Instance?.StopAmbience();
            GetTree().ChangeSceneToFile(MainMenuScenePath);
        }
    }

    public void OpenSettings()
    {
        _openedSettingsFromPause = _pausePanel.Visible;
        if (_pausePanel.Visible)
            _pausePanel.Visible = false;

        foreach (var (slider, _) in _settingsRefreshers)
            slider.SetValueNoSignal(slider.GetMeta("refresh").AsDouble());

        _settingsPanel.Visible = true;
        AudioManager.Play(Sfx.UiClick, -6f);
    }

    private void CloseSettings(bool backToPause)
    {
        _settingsPanel.Visible = false;
        Settings.Instance?.Save();
        AudioManager.Play(Sfx.UiBack, -6f);
        if (backToPause)
            _pausePanel.Visible = true;
        _openedSettingsFromPause = false;
    }

    // =============================================================== journal UI

    public void OpenJournal(bool fromPause = false)
    {
        MemoryVerbSystem.Cancel(silent: true);
        _openedJournalFromPause = fromPause;
        if (fromPause)
            _pausePanel.Visible = false;

        if (!fromPause && _context == UiContext.Game)
            GetTree().Paused = true;

        _journalPanel.Visible = true;
        AudioManager.Play(Sfx.PageTurn, -7f);
        RefreshJournal();
    }

    private void CloseJournal(bool backToPause)
    {
        if (_notesDirty && GameState.Instance != null && _notesEdit != null)
        {
            GameState.Instance.SetPlayerNotes(_notesEdit.Text);
            GameState.Instance.SaveGame("player notes");
            _notesDirty = false;
        }

        _journalPanel.Visible = false;
        AudioManager.Play(Sfx.UiBack, -6f);
        if (!backToPause && !_pausePanel.Visible && _context == UiContext.Game)
            GetTree().Paused = false;
    }

    private void RefreshJournal()
    {
        foreach (var child in _journalList.GetChildren())
            child.QueueFree();

        var gs = GameState.Instance;
        _journalStats.Text = gs?.StatsSummary() ?? string.Empty;

        if (_journalTab == 0)
        {
            var journalOrder = gs?.FragmentDisplayOrder;
            for (int i = 0; i < GameState.MaxShards; i++)
            {
                int index = journalOrder != null ? journalOrder[i] : i;
                bool recovered = gs != null && (Globals.SHARDS_COLLECTED[index]
                                                || System.Array.IndexOf(gs.PlacedShardBySlot, index) >= 0);
                string title = GameState.ShardTitles[index];
                var btn = MakeButton(recovered ? title : "· · ·");
                btn.Disabled = !recovered;
                btn.Pressed += () =>
                {
                    AudioManager.Play(Sfx.PageTurn, -10f);
                    string body = gs != null && !string.IsNullOrWhiteSpace(gs.ShardFragments[index])
                        ? gs.ShardFragments[index]
                        : "Recovered, but its words are still surfacing.";
                    string placed = gs != null && System.Array.IndexOf(gs.PlacedShardBySlot, index) >= 0
                        ? "\n\n[ Safe: returned to the house. ]"
                        : gs?.IsFragmentLost(index) == true
                            ? gs.HasFlag(MazeStory.SealedFlag)
                                ? "\n\n[ Lost in the hedge maze, for good. ]"
                                : "\n\n[ Lost in the hedge maze. ]"
                            : "\n\n[ Carried. ]";
                    _journalBody.Text = $"[b]{title}[/b]\n\n{body}{placed}";
                };
                _journalList.AddChild(btn);
            }
            _journalBody.Text = "[i]Choose a fragment. What was recovered can be re-read; " +
                                "what is still missing keeps its silence.[/i]";
        }
        else if (_journalTab == 1)
        {
            var btnAll = MakeButton("All echoes");
            btnAll.Pressed += () => ShowEchoes(gs, null);
            _journalList.AddChild(btnAll);
            ShowEchoes(gs, null);
        }
        else
        {
            RefreshNotesTab(gs);
        }

        _notesBox.Visible = _journalTab == 2;
    }

    private void RefreshNotesTab(GameState gs)
    {
        if (gs == null || gs.UnlockedClues.Count == 0)
        {
            var none = MakeLabel("No clues noted yet.\nExamine things closely —\nwhat matters will be kept here.", 19,
                new Color(0.85f, 0.8f, 0.72f, 0.75f));
            none.AutowrapMode = TextServer.AutowrapMode.Word;
            _journalList.AddChild(none);
        }
        else
        {
            foreach (var clueId in gs.UnlockedClues)
            {
                if (!gs.TryGetClue(clueId, out string title, out string text))
                    continue;
                var btn = MakeButton(title, 20);
                btn.Pressed += () =>
                {
                    AudioManager.Play(Sfx.PageTurn, -10f);
                    _journalBody.Text = $"[b]{title}[/b]\n\n{text}";
                };
                _journalList.AddChild(btn);
            }
        }

        _journalBody.Text = "[i]What the house has shown you, kept in one place. " +
                            "Choose a clue — and use the page below for your own reckoning.[/i]";

        // Sync the free-notes page; clear dirty AFTER setting Text in case
        // the assignment itself raises TextChanged synchronously.
        _notesEdit.Text = gs?.PlayerNotes ?? string.Empty;
        _notesDirty = false;
    }

    private void ShowEchoes(GameState gs, int? _)
    {
        if (gs == null || gs.EchoLog.Count == 0)
        {
            _journalBody.Text = "[i]Nothing has been said in this house yet.[/i]";
            return;
        }

        var lines = new List<string>();
        for (int i = gs.EchoLog.Count - 1; i >= 0; i--)
            lines.Add("— " + gs.EchoLog[i]);
        _journalBody.Text = string.Join("\n\n", lines);
        _journalBody.ScrollToLine(0);
    }

    // ================================================================== toasts

    public void ShowToast(string text) => ShowToast(text, 3.4f, false);

    public void ShowToast(string text, float seconds = 3.4f, bool quiet = false)
    {
        if (_toastLabel == null || string.IsNullOrWhiteSpace(text) || _context != UiContext.Game)
            return;
        // An autosave note keeps to its corner: never over a room's own labels,
        // never in place of something she needed to read.
        if (quiet)
        {
            ShowSavedNote(text);
            return;
        }

        _toastLabel.Text = text;

        // The toast chip grows down to hold the whole message instead of
        // letting the second line spill off it.
        float toastH = Mathf.Max(MeasureHudTextHeight(text, 804f, 23), 28f);
        _toastLabel.OffsetBottom = _toastLabel.OffsetTop + toastH;
        if (_toastPanel != null)
        {
            _toastPanel.OffsetBottom = _toastPanel.OffsetTop + toastH + 20f;
            // Only as wide as its words, so it covers as little as it can.
            float words = _font?.GetStringSize(text, HorizontalAlignment.Left, -1, 23).X ?? 804f;
            float half = Mathf.Min(words, 804f) / 2f + 28f;
            _toastPanel.OffsetLeft = -half;
            _toastPanel.OffsetRight = half;
        }

        _toastLabel.Visible = true;
        var m = _toastLabel.Modulate;
        m.A = 1f;
        _toastLabel.Modulate = m;
        if (_toastPanel != null)
        {
            _toastPanel.Visible = true;
            _toastPanel.Modulate = new Color(1f, 1f, 1f, 0.96f);
        }
        _toastUntilMsec = Time.GetTicksMsec() + (double)(seconds * 1000);
        _toastTween?.Kill();
    }

    private PanelContainer _savedNote;
    private Tween _savedNoteTween;

    private void ShowSavedNote(string text)
    {
        if (_savedNote == null)
        {
            _savedNote = MakeHudPanel();
            _savedNote.Name = "SavedNote";
            _savedNote.MouseFilter = Control.MouseFilterEnum.Ignore;
            _savedNote.AddChild(MakeLabel(text, 15, new Color(0.9f, 0.84f, 0.72f)));
            _savedNote.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
            _savedNote.GrowVertical = Control.GrowDirection.Begin;
            _savedNote.OffsetLeft = 16;
            _savedNote.OffsetTop = _savedNote.OffsetBottom = -6;
            if (_savedNote.GetThemeStylebox("panel") is StyleBoxFlat box)
            {
                box.ContentMarginTop = box.ContentMarginBottom = 3;
                box.ContentMarginLeft = box.ContentMarginRight = 10;
            }
            _hud.AddChild(_savedNote);
        }
        _savedNote.GetChild<Label>(0).Text = text;
        _savedNote.Modulate = Colors.White;
        _savedNote.Visible = true;
        _savedNoteTween?.Kill();
        _savedNoteTween = CreateTween();
        _savedNoteTween.TweenInterval(1.8f);
        _savedNoteTween.TweenProperty(_savedNote, "modulate:a", 0f, 0.6f);
        _savedNoteTween.TweenCallback(Callable.From(() => _savedNote.Visible = false));
    }

    private void FadeToastOut()
    {
        _toastTween?.Kill();
        _toastTween = CreateTween();
        _toastTween.TweenProperty(_toastLabel, "modulate:a", 0f, 0.5f);
        if (_toastPanel != null)
            _toastTween.Parallel().TweenProperty(_toastPanel, "modulate:a", 0f, 0.5f);
        _toastTween.TweenCallback(Callable.From(() =>
        {
            _toastLabel.Visible = false;
            if (_toastPanel != null)
                _toastPanel.Visible = false;
        }));
    }

    /// <summary>Wrapped height of a HUD line in the real font, so chips and
    /// captions can be sized to their words instead of overflowing.</summary>
    private float MeasureHudTextHeight(string text, float width, int fontSize)
    {
        if (_font == null || string.IsNullOrEmpty(text))
            return 0f;
        return _font.GetMultilineStringSize(
            text, HorizontalAlignment.Center, width, fontSize).Y;
    }

    /// <summary>Cutscene captions run long; the caption area grows upward
    /// over the letterbox (stepping the type down if it must) so no line
    /// of the truth ever falls off the bottom of the screen.</summary>
    private void SetCutsceneCaption(string text)
    {
        if (_cutsceneCaption == null)
            return;
        _cutsceneCaption.Text = text ?? string.Empty;

        int size = 30;
        float h = MeasureHudTextHeight(_cutsceneCaption.Text, 942f, size);
        while (h > 250f && size > 22)
        {
            size -= 2;
            h = MeasureHudTextHeight(_cutsceneCaption.Text, 942f, size);
        }
        _cutsceneCaption.AddThemeFontSizeOverride("font_size", size);
        float need = Mathf.Clamp(h + 18f, 138f, 268f);
        _cutsceneCaption.OffsetTop = _cutsceneCaption.OffsetBottom - need;
    }

    // ================================================================= confirm

    /// <summary>The game's own reminder card — parchment-dark panel and
    /// Cormorant buttons like every other surface, never the engine's
    /// default dialog. Used by New Game ("begin again?"), the first-run
    /// tutorial question, and anywhere else a choice must be deliberate.</summary>
    private void BuildConfirmPanel()
    {
        _confirmPanel = new Control { Visible = false, Name = "ConfirmPanel" };
        _confirmPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _confirmPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _confirmPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(580, 0);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 16);
        panel.AddChild(vbox);

        _confirmEyebrow = MakeLabel("THE HOUSE ASKS", 16, new Color(0.82f, 0.72f, 0.54f, 0.9f));
        _confirmEyebrow.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_confirmEyebrow);

        _confirmTextLabel = MakeLabel(string.Empty, 24);
        _confirmTextLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _confirmTextLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _confirmTextLabel.CustomMinimumSize = new Vector2(500, 0);
        vbox.AddChild(_confirmTextLabel);

        vbox.AddChild(new HSeparator());

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 14);
        vbox.AddChild(row);

        _confirmOkButton = MakeButton("Yes", 23);
        _confirmOkButton.CustomMinimumSize = new Vector2(210, 48);
        _confirmOkButton.Pressed += () =>
        {
            var action = _confirmAction;
            CloseConfirm();
            action?.Invoke();
        };
        row.AddChild(_confirmOkButton);

        _confirmCancelButton = MakeButton("Cancel", 23);
        _confirmCancelButton.CustomMinimumSize = new Vector2(210, 48);
        _confirmCancelButton.Pressed += () =>
        {
            var action = _confirmCancelAction;
            CloseConfirm();
            action?.Invoke();
        };
        row.AddChild(_confirmCancelButton);

        AddChild(_confirmPanel);
    }

    public void ShowConfirm(string text, Action onConfirm) => ShowConfirm(text, onConfirm, "Yes", "Cancel", null);

    public void ShowConfirm(string text, Action onConfirm, string okText, string cancelText)
        => ShowConfirm(text, onConfirm, okText, cancelText, null);

    public void ShowConfirm(string text, Action onConfirm, string okText, string cancelText, Action onCancel,
        string eyebrow = null)
    {
        if (_confirmPanel == null)
        {
            onConfirm?.Invoke();
            return;
        }

        if (_confirmEyebrow != null)
            _confirmEyebrow.Text = string.IsNullOrWhiteSpace(eyebrow) ? "THE HOUSE ASKS" : eyebrow;
        _confirmTextLabel.Text = text;
        _confirmOkButton.Text = okText;
        _confirmCancelButton.Text = cancelText;
        _confirmCancelButton.Visible = !string.IsNullOrEmpty(cancelText);
        _confirmAction = onConfirm;
        _confirmCancelAction = onCancel;
        _confirmPanel.Visible = true;
        AudioManager.Play(Sfx.PageTurn, -11f, 0.95f);
        _confirmOkButton.GrabFocus();
    }

    private void CloseConfirm()
    {
        if (_confirmPanel != null)
            _confirmPanel.Visible = false;
        _confirmAction = null;
        _confirmCancelAction = null;
    }

    /// <summary>
    /// SceneManager asks this before honouring forward travel out of a
    /// room whose fragment Mara holds while a practical thing still lies
    /// where it was kept. She may always leave — the fragment is enough
    /// — but she is asked out loud, once, whether she would rather take
    /// a look around a little more. Returns true only when the question
    /// was actually put on screen.
    /// </summary>
    public bool BeginLeavePrompt(string roomName)
    {
        if (_confirmPanel == null || _confirmPanel.Visible ||
            _cutscenePlaying || _endingPlaying || _shatterPlaying)
            return false;

        // She asks herself once per room, out loud, the way a person
        // does at a doorway — not every time she crosses it.
        GameState.Instance?.MarkLeavePromptShown(roomName);

        string nag = roomName switch
        {
            "Room1" => "The brass key's heavy in my hand. But an opened drawer can hold more than the one thing I came for…",
            "Room2" => "I have the photograph. But its backing still nags at me — Dad's pencil, and a room the house keeps editing behind the glass…",
            "Room3" => "The name tape's mine. But jars keep things in layers, and something small and cold may still be sleeping underneath what I came for…",
            "Room4" => "The hallway's said its sentence. But this was a locksmith's house — his tools are somewhere ordinary, in some drawer I may have walked straight past…",
            _ => "I have what this room was holding in its heart. It may still be keeping something practical in its pockets…",
        };

        ShowConfirm($"Am I sure I'm ready to leave?\n\n{nag}",
            () => _ = LeaveAnswerAsync(go: true),
            "I'm ready — go",
            "Not yet",
            () => _ = LeaveAnswerAsync(go: false),
            "Mara, TO HERSELF");
        return _confirmPanel.Visible;
    }

    /// <summary>Her answer, said out loud in the room she is standing
    /// in, before the held scene change is honoured or shelved.</summary>
    private async Task LeaveAnswerAsync(bool go)
    {
        Dialogue.BeginInputBlock();
        try
        {
            await Dialogue.ShowText(this,
                go ? "Okay. Let's do this. I can go back anyway… I hope."
                   : "Okay. Let me get ready first.",
                3.4f, 576f, 486f, fontSize: 24);
        }
        finally
        {
            Dialogue.EndInputBlock();
        }

        if (!GodotObject.IsInstanceValid(this))
            return;
        if (go)
            SceneManager.ConfirmDeferredLeave();
        else
            SceneManager.CancelDeferredLeave();
    }

    // ------------------------------------------------------------ photo

    private void BuildPhotoPanel()
    {
        _photoPanel = new Control { Visible = false, Name = "PhotoPanel" };
        _photoPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _photoPanel.AddChild(DimBackdrop());

        _photoCanvas = new PhotoCanvas { Name = "PhotoCanvas" };
        _photoCanvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _photoPanel.AddChild(_photoCanvas);

        // The flip: a paper-backed card that turns the print over in
        // Mara's hands the first time — the faces on the front, then
        // the room kept on the back. Sized to the canvas's own frame
        // at design size, pivoting on its centre.
        _photoFrontTexture = GD.Load<Texture2D>("res://assets/images/fragments/photograph.png");
        _photoFlipCard = new Control { Name = "PhotoFlipCard", Visible = false };
        _photoFlipCard.MouseFilter = Control.MouseFilterEnum.Ignore;
        _photoFlipCard.AnchorLeft = 0.5f; _photoFlipCard.AnchorRight = 0.5f;
        _photoFlipCard.AnchorTop = 0.5f; _photoFlipCard.AnchorBottom = 0.5f;
        _photoFlipCard.OffsetLeft = -407; _photoFlipCard.OffsetRight = 407;
        _photoFlipCard.OffsetTop = -229; _photoFlipCard.OffsetBottom = 229;
        _photoFlipCard.PivotOffset = new Vector2(407, 229);
        var paper = new ColorRect { Color = new Color(0.93f, 0.9f, 0.82f, 1f) };
        paper.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        paper.MouseFilter = Control.MouseFilterEnum.Ignore;
        _photoFlipCard.AddChild(paper);
        _photoFlipImage = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _photoFlipImage.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _photoFlipImage.OffsetLeft = 16; _photoFlipImage.OffsetRight = -16;
        _photoFlipImage.OffsetTop = 16; _photoFlipImage.OffsetBottom = -16;
        _photoFlipCard.AddChild(_photoFlipImage);
        _photoPanel.AddChild(_photoFlipCard);

        var hint = MakeLabel("Mouse wheel — look closer · drag — move over it", 18,
            new Color(0.85f, 0.79f, 0.67f, 0.85f));
        hint.AnchorLeft = 0.5f; hint.AnchorRight = 0.5f;
        hint.AnchorTop = 1f; hint.AnchorBottom = 1f;
        hint.OffsetLeft = -320; hint.OffsetRight = 320;
        hint.OffsetTop = -82; hint.OffsetBottom = -58;
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.MouseFilter = Control.MouseFilterEnum.Ignore;
        _photoPanel.AddChild(hint);

        var close = MakeButton("Put the photograph away");
        close.AnchorLeft = 0.5f; close.AnchorRight = 0.5f;
        close.AnchorTop = 1f; close.AnchorBottom = 1f;
        close.OffsetLeft = -150; close.OffsetRight = 150;
        close.OffsetTop = -56; close.OffsetBottom = -12;
        close.FocusMode = Control.FocusModeEnum.None;
        close.Pressed += ClosePhoto;
        _photoPanel.AddChild(close);

        AddChild(_photoPanel);
    }

    /// <summary>Hold the sitting-room photograph up to the light. From
    /// the Bag it is a keepsake to study at leisure; from the drawer it
    /// is a threshold — <paramref name="onClosed"/> runs when Mara puts
    /// it away, and the wind is already rising.</summary>
    public void ShowPhotograph(Action onClosed = null, bool flipIntro = false)
    {
        if (_photoPanel == null)
        {
            onClosed?.Invoke();
            return;
        }
        _photoClosedCallback = onClosed;
        _photoCanvas?.ResetView();
        _photoPanel.Visible = true;
        AudioManager.Play(Sfx.PhotoPickup, -10f, 0.9f);

        _photoFlipGen++;
        bool flip = flipIntro && _photoFlipCard != null && _photoFlipImage != null &&
            _photoFrontTexture != null && !Settings.ReduceMotionOrDefault();
        if (_photoFlipCard != null)
            _photoFlipCard.Visible = flip;
        if (flip)
        {
            // Mara turns the print over in her hands: faces first,
            // then the room on its back. The study viewer waits
            // underneath for the moment it settles.
            _photoFlipImage.Texture = _photoFrontTexture;
            _photoFlipCard.Scale = Vector2.One;
            _photoFlipCard.Rotation = 0f;
            if (_photoCanvas != null)
                _photoCanvas.Visible = false;
            PlayPhotoFlipAsync(_photoFlipGen);
        }
        else if (_photoCanvas != null)
        {
            _photoCanvas.Visible = true;
        }
    }

    /// <summary>The print turning over: a held breath on the faces,
    /// edge-on at the swap (front to back with a paper sound),
    /// settling a breath crooked — then the ordinary zoomable
    /// viewer takes over exactly where it lay.</summary>
    private async void PlayPhotoFlipAsync(int gen)
    {
        if (_photoFlipCard == null || _photoFlipImage == null)
            return;

        await ToSignal(GetTree().CreateTimer(0.85, true), SceneTreeTimer.SignalName.Timeout);
        if (gen != _photoFlipGen || !GodotObject.IsInstanceValid(this))
            return;

        _photoFlipTween?.Kill();
        _photoFlipTween = CreateTween();
        _photoFlipTween.TweenProperty(_photoFlipCard, "scale:x", 0.02f, 0.34f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        await ToSignal(_photoFlipTween, Tween.SignalName.Finished);
        if (gen != _photoFlipGen || !GodotObject.IsInstanceValid(this))
            return;

        _photoFlipImage.Texture = GD.Load<Texture2D>(SittingRoomDetails.BackgroundPath);
        AudioManager.Play(Sfx.PageTurn, -9f, 0.85f);
        _photoFlipCard.Rotation = -0.024f;

        _photoFlipTween = CreateTween();
        _photoFlipTween.SetParallel(true);
        _photoFlipTween.TweenProperty(_photoFlipCard, "scale:x", 1f, 0.42f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _photoFlipTween.TweenProperty(_photoFlipCard, "rotation", 0f, 0.42f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        await ToSignal(_photoFlipTween, Tween.SignalName.Finished);
        if (gen != _photoFlipGen || !GodotObject.IsInstanceValid(this))
            return;

        await ToSignal(GetTree().CreateTimer(0.3, true), SceneTreeTimer.SignalName.Timeout);
        if (gen != _photoFlipGen || !GodotObject.IsInstanceValid(this))
            return;

        _photoFlipCard.Visible = false;
        if (_photoCanvas != null)
        {
            _photoCanvas.Visible = true;
            _photoCanvas.ResetView();
        }
    }

    public void ClosePhoto()
    {
        if (_photoPanel == null || !_photoPanel.Visible)
            return;
        _photoFlipGen++;
        if (_photoFlipCard != null)
            _photoFlipCard.Visible = false;
        if (_photoCanvas != null)
            _photoCanvas.Visible = true;
        _photoPanel.Visible = false;
        AudioManager.Play(Sfx.PageTurn, -11f, 0.9f);
        var callback = _photoClosedCallback;
        _photoClosedCallback = null;
        callback?.Invoke();
    }

    public bool IsPhotoOpen => _photoPanel?.Visible ?? false;

    /// <summary>Putting the bag's photograph away while standing in
    /// the very room it remembers: if that room still hasn't been
    /// remembered right, Mara raises the wind herself — from here.
    /// Once the print is hers, the drawer is never the way back to
    /// the difference investigation; the sitting room is.</summary>
    private async void OnBagPhotographClosed()
    {
        var gs = GameState.Instance;
        if (gs == null || !gs.IsShardRecovered(1) ||
            gs.HasFlag("difference_room2_solved"))
            return;

        string path = SceneManager.CurrentScenePath ?? string.Empty;
        int slash = path.LastIndexOf('/');
        string file = slash >= 0 ? path.Substring(slash + 1) : path;
        if (file is not ("room_2.tscn" or "room_2_puzzle.tscn"))
            return;

        // The open bag pauses the game: her line would sit frozen behind it.
        CloseBag(backToPause: false);

        Dialogue.BeginInputBlock();
        try
        {
            await Dialogue.ShowText(this,
                "The room as it was is in my bag. The room as it isn't is waiting. All right, house. Blow.",
                5.0f, 576f, 324f, fontSize: 24);
        }
        finally
        {
            Dialogue.EndInputBlock();
        }
        if (!GodotObject.IsInstanceValid(this))
            return;

        gs.SetFlag("difference_wind_pending", save: false);
        SceneManager.ChangeScene("res://scenes/world/room_2.tscn");
    }

    // --------------------------------------------------------- negatives

    private static string NegativesHeldHereFlag()
    {
        string path = SceneManager.CurrentScenePath ?? string.Empty;
        int slash = path.LastIndexOf('/');
        string file = slash >= 0 ? path.Substring(slash + 1) : path;
        return "negatives_held_" + file.Replace(".tscn", string.Empty);
    }

    // ------------------------------------------------------- in her hand
    //
    // Everything in the bag can be taken back into Mara's palm and
    // looked at again, through the same held moment that greeted
    // it — her hand rises, she lifts it to the light, she says
    // something true about it now, and a click puts it away. For
    // most things that is all: a second look, freely. For the
    // photograph negatives the in-hand look IS their use — the
    // light shining through them is the whole trick they know.

    // What a held inspect should do once the thing is back in the
    // bag (the negatives' effects land then, not on the click).
    private System.Action _heldInspectOnDismiss;

    private static readonly string[] HeldFragmentInspectLines =
    [
        "Her voice, first thing. I can still hear the exact shape of it. Hello to you too.",
        "Pages turning quietly, so somebody small could sleep. I was careful even then.",
        "Names for spiders. Jars for safekeeping. We each had our own way of not being afraid.",
        "\"She would have loved to see how far you've come.\" Mum's voice. It's allowed to help, finally hearing it.",
        "The letter I never send. Holding it doesn't wound the way it used to. It aches. There's a difference, and the difference is mine.",
        "The swing. The trees. The rest of it. I know it now — so I can carry it like this. In the open.",
    ];

    private void InspectSelectedInHand()
    {
        var gs = GameState.Instance;
        if (gs == null || _heldBusy || _heldShowing || Dialogue.IsShowing || _heldRoot == null)
            return;
        if (TryBlockVentCrawlBagAction())
            return;

        var item = FindPracticalItem(BuildPracticalItemViews(gs), _bagSelectedItemId);
        if (item != null)
        {
            if (!item.InBag)
            {
                ShowToast("It's standing in the hallway door. She'd have to take it out to hold it.");
                return;
            }
            CloseBag(backToPause: false);
            if (item.Id == "basement_negatives_taken")
            {
                NegativesInHand();
                return;
            }
            _heldShowingItem = true;
            _heldCurrentItem = null;
            ShowHeldPickup(item.Name, item.IconPath, BagInspectLine(item.Id, gs),
                itemId: item.Id, firstPickup: false);
            return;
        }

        if (_bagSelectedIndex >= 0 && _bagSelectedIndex < GameState.MaxShards &&
            gs.IsCarried(_bagSelectedIndex))
        {
            int index = _bagSelectedIndex;
            CloseBag(backToPause: false);
            _heldShowingItem = false;
            _heldCurrentItem = null;
            ShowHeldPickup(GameState.ShardTitles[index], BagIconPaths[index],
                HeldFragmentInspectLines[index]);
        }
    }

    private static string BagInspectLine(string id, GameState gs) => id switch
    {
        "item_hairpin" => "Still bent. Still true. Mum did more with this than I do with both hands.",
        "item_hall_key_bridge" => "Two posts. One arch. Hold it up and it could almost be the bridge itself — small, and possible.",
        "item_hall_key_door" => "The little door has its own little knob. Somewhere, Dad is still delighted with himself.",
        "item_hall_key_circle" => "Round and round, and it never ends anywhere. That used to frighten me. Now it feels like a promise being kept.",
        "item_lockpick_set" => LockpickInspectLine(gs),
        "item_fine_tension_wrench" => "FOR MARA'S HANDS. I keep reading it like it might change. It doesn't need to.",
        "item_flashlight" => "On. Off. On. It's stupid, how much comfort lives in a switch that still works.",
        "item_iron_cellar_key" => "Plain iron. No games, no pictures cut into it. The only key in this house that never pretended.",
        "item_hammer_nails" => "The handle fits like an argument settled years ago. Some of the mending is still mine to do.",
        "item_paper_crown" => "Baby-sized. She cut the points herself; you can see where the scissors changed their mind.",
        _ => "Hers, and carried. That's reason enough to look at it twice.",
    };

    private static string LockpickInspectLine(GameState gs)
    {
        int left = gs.PicksLeft;
        return left >= GameState.LockpickTotal
            ? "Seven, all sound, counted by touch the way he did it. Steel remembers hands."
            : $"{left} sound. The broken ones ride in their pockets where my fingers can find them. Steel remembers hands — mine included, now.";
    }

    /// <summary>The trunk's negatives, used the only way negatives
    /// can be: taken in hand and held to whatever light the room
    /// has. Once in any place the reversed weather steadies her —
    /// a little corruption undone, a breath of Clarity back — and
    /// the first light that ever goes through them finds the frame
    /// that makes them a map. After that, in a place whose light
    /// has spoken, they can still be held and looked at: looking
    /// was always allowed.</summary>
    private void NegativesInHand()
    {
        var gs = GameState.Instance;
        if (gs == null || !gs.HasFlag("basement_negatives_taken") || _heldRoot == null)
            return;

        string flag = NegativesHeldHereFlag();
        // Left mid-look, a light can be marked used before the frame that
        // matters was ever seen; until it is, no light has finished speaking.
        bool usedHere = gs.HasFlag(flag) &&
            (gs.HasFlag("negatives_developed") || gs.HasFlag("item_hammer_nails"));
        // Older journeys already carrying the hammer have, by
        // definition, seen what the frames know.
        if (gs.HasFlag("item_hammer_nails"))
            gs.SetFlag("negatives_developed", save: false);
        bool developedNow = !usedHere && !gs.HasFlag("negatives_developed");

        string line;
        if (usedHere)
        {
            line = "Still reversed. Still bearable. This light has already told her everything it knows — but looking was never the part that cost anything.";
        }
        else
        {
            gs.SetFlag(flag, save: false);
            string[] lines =
            [
                "Held to the light, the negatives burn backwards: dark faces, bright grass, the canal gone white as bone. Two girls at the edge of an ordinary afternoon. Unprinted isn't unloved. Some of it was only too much, that year, to look at straight.",
                "Reversed weather. Ida mid-laugh, black against a burning garden. She never saw these. Neither did Mum, in the end. I'm the only one left who looks — so I look.",
                "The light through them turns everything honest-side-out: the dark things bright, the bright things bearable. Breathe. Even this can be held up and looked at.",
            ];
            int pick = 0;
            foreach (char ch in flag)
                pick += ch;
            line = lines[Math.Abs(pick) % lines.Length];

            // The steadiness lands when she puts them away — the
            // looking itself is hers, uninterrupted.
            _heldInspectOnDismiss = () =>
            {
                gs.AddCorruption(-3);
                bool clarity = gs.RefillClarity(1);
                AudioManager.Play(Sfx.WordChime, -10f, 0.95f);
                ShowToast(clarity
                    ? "Steadier. MEMORY eased, Clarity +1."
                    : "Steadier. MEMORY eased.");
                gs.SaveGame("negatives held to the light");
                if (developedNow)
                    _ = RevealNegativesFrameAsync();
            };
        }

        _heldShowingItem = true;
        _heldCurrentItem = null;
        AudioManager.Play(Sfx.PageTurn, -10f, 0.9f);
        ShowHeldPickup("Photograph negatives",
            "res://assets/images/items/negatives.png", line,
            itemId: "basement_negatives_taken", firstPickup: false);
    }

    /// <summary>One frame among the reversed weather is not about
    /// Ida at all — and it is the negatives' purpose: they are the
    /// only pictures of rooms as they were actually kept.</summary>
    private async Task RevealNegativesFrameAsync()
    {
        var gs = GameState.Instance;
        if (gs == null)
            return;
        gs.SetFlag("negatives_developed", save: false);
        gs.UnlockClue("negatives_cellar_frame");
        Dialogue.BeginInputBlock();
        try
        {
            await Dialogue.ShowText(this,
                "Wait. This frame. Not the garden — the cellar. Dad, in lamplight, hanging his claw hammer on the inside of the little tool cabinet's door. The inside. She photographed him mid-chore and never printed it. It's been a map this whole time, waiting for a light.",
                7f, 576f, 486f, fontSize: 24);
        }
        finally
        {
            Dialogue.EndInputBlock();
        }
        if (!GodotObject.IsInstanceValid(this))
            return;
        ShowToast("A map in reverse: the hammer hangs inside the cellar cabinet's door — the mending tools, found the moment she's back down there.");
        gs.SaveGame("negatives developed");
    }

    // ------------------------------------------------------- the warning

    /// <summary>When MEMORY runs low enough to break, the meter stops
    /// being polite about it: it glows red, pulses, and says so once,
    /// out loud, per approach.</summary>
    private void UpdateMemoryWarning()
    {
        if (_integrityBar == null || _integrityLabel == null)
            return;

        var gs = GameState.Instance;
        float corruption = gs?.Corruption01 ?? 0f;
        bool warn = _context == UiContext.Game && corruption >= 0.7f && !_shatterPlaying;

        if (warn)
        {
            float pulse = 0.5f + 0.5f * (float)Math.Sin(Time.GetTicksMsec() / 150.0);
            _integrityBar.Modulate = new Color(2.0f, 0.45f + 0.35f * pulse, 0.35f + 0.3f * pulse, 1f);
            _integrityLabel.AddThemeColorOverride("font_color",
                new Color(1f, 0.42f + 0.3f * pulse, 0.38f));
            if (!_memoryWarned)
            {
                _memoryWarned = true;
                ShowToast("MEMORY is about to shatter — ease off, or finish what's in front of her.");
                AudioManager.Play(Sfx.ScreenCrack2, -10f, 0.85f);
            }
        }
        else
        {
            _integrityBar.Modulate = Colors.White;
            _integrityLabel.AddThemeColorOverride("font_color",
                new Color(0.93f, 0.89f, 0.82f, 0.95f));
            if (corruption < 0.55f)
                _memoryWarned = false;
        }
    }

    // ================================================================= bag UI

    private void BuildBagButton()
    {
        // Icon only — a worn satchel, no words. Keep it at the lower-right
        // edge so the always-visible MEMORY / Clarity chip stays clear.
        _bagButton = new Button { Name = "BagButton", Text = string.Empty };
        _bagButton.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        var icon = GD.Load<Texture2D>("res://assets/images/ui/bag.png");
        if (icon != null)
        {
            _bagButton.Icon = icon;
            _bagButton.ExpandIcon = true;
        }
        else
        {
            _bagButton.Text = "Bag"; // texture missing: never leave the bag unreachable
            if (_font != null)
                _bagButton.AddThemeFontOverride("font", _font);
            _bagButton.AddThemeFontSizeOverride("font_size", 20);
            _bagButton.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.82f));
        }

        _bagButton.AnchorLeft = 1;
        _bagButton.AnchorRight = 1;
        _bagButton.AnchorTop = 1;
        _bagButton.AnchorBottom = 1;
        _bagButton.OffsetLeft = -76;
        _bagButton.OffsetRight = -16;
        _bagButton.OffsetTop = -78;
        _bagButton.OffsetBottom = -18;
        _bagButton.CustomMinimumSize = new Vector2(60f, 60f);
        _bagButton.FocusMode = Control.FocusModeEnum.None;

        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.5f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.42f),
        };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(6);
        normal.SetContentMarginAll(7);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.18f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.6f),
        };
        hover.SetBorderWidthAll(1);
        hover.SetCornerRadiusAll(6);
        hover.SetContentMarginAll(7);
        _bagButton.AddThemeStyleboxOverride("normal", normal);
        _bagButton.AddThemeStyleboxOverride("hover", hover);
        _bagButton.AddThemeStyleboxOverride("pressed", hover);
        _bagButton.AddThemeStyleboxOverride("focus", hover);
        _bagButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        _bagButton.Pressed += ToggleBag;
        _hud.AddChild(_bagButton);
        RefreshBagButton();
        BuildClarityButton(normal, hover);
    }

    /// <summary>Clarity by mouse, beside the bag, in the three rooms that
    /// have something false to look through. C does the same.</summary>
    private void BuildClarityButton(StyleBox normal, StyleBox hover)
    {
        _clarityButton = new Button
        {
            Name = "ClarityButton",
            Icon = GD.Load<Texture2D>(ClaritySystem.EyeCursorPath),
            ExpandIcon = true,
            Visible = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(60f, 60f),
        };
        _clarityButton.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _clarityButton.OffsetLeft = -130;
        _clarityButton.OffsetRight = -70;
        _clarityButton.OffsetTop = -78;
        _clarityButton.OffsetBottom = -18;
        _clarityButton.AddThemeStyleboxOverride("normal", normal);
        foreach (string state in new[] { "hover", "pressed", "focus" })
            _clarityButton.AddThemeStyleboxOverride(state, hover);
        _clarityButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        _clarityButton.Pressed += () =>
        {
            if (!Dialogue.IsShowing)
                ClaritySystem.Toggle();
        };

        _clarityButtonCount = MakeLabel(string.Empty, 23, new Color(1f, 0.92f, 0.7f));
        _clarityButtonCount.AddThemeConstantOverride("outline_size", 7);
        _clarityButtonCount.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.03f, 0.03f));
        _clarityButtonCount.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _clarityButtonCount.OffsetRight = -5;
        _clarityButtonCount.HorizontalAlignment = HorizontalAlignment.Right;
        _clarityButtonCount.VerticalAlignment = VerticalAlignment.Bottom;
        _clarityButtonCount.MouseFilter = Control.MouseFilterEnum.Ignore;
        _clarityButton.AddChild(_clarityButtonCount);
        _hud.AddChild(_clarityButton);
    }

    /// <summary>The three rooms with false surfaces: the only places Clarity
    /// and "Remember it all" have anything to show.</summary>
    private static bool InTileRoom() =>
        AmbientSceneFileName(SceneManager.CurrentScenePath) is "room_1.tscn" or "room_2.tscn" or "room_3.tscn";

    /// <summary>Close-ups that bring their own way out. Q still works.</summary>
    private static bool HasOwnWayOut(string scenePath) =>
        AmbientSceneFileName(scenePath) is "kitchen_cabinet.tscn" or "jar_closeup.tscn" or
            "breaker_box.tscn" or "bridge_repair.tscn" or "lockpick_puzzle.tscn";

    private void RefreshClarityButton()
    {
        if (_clarityButton == null)
            return;
        _clarityButton.Visible = InTileRoom();
        if (!_clarityButton.Visible)
            return;
        int left = GameState.Instance?.ClarityCount ?? 0;
        _clarityButtonCount.Text = left.ToString();
        _clarityButton.TooltipText = $"Clarity (C): see one thing as it truly is. {left} left.";
        _clarityButton.Modulate = ClaritySystem.IsArmed ? new Color(1f, 0.86f, 0.5f)
            : left > 0 ? Colors.White : new Color(1f, 1f, 1f, 0.4f);
    }

    private void BuildBagPanel()
    {
        _bagPanel = new Control { Visible = false, Name = "BagPanel" };
        _bagPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bagPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _bagPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(1020, 600);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var title = MakeLabel("Mara's Bag", 34);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        _bagSummary = MakeLabel("", 19, new Color(0.85f, 0.79f, 0.67f, 0.9f));
        _bagSummary.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_bagSummary);
        vbox.AddChild(new HSeparator());

        var split = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(split);

        // The satchel now has two visibly different kinds of contents:
        // memory fragments above, and the ordinary things Mara's hands
        // carry below. The left column scrolls rather than squeezing
        // either set into unreadably small cards.
        var bagScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(548, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        split.AddChild(bagScroll);

        var bagContents = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        bagContents.AddThemeConstantOverride("separation", 8);
        bagScroll.AddChild(bagContents);

        var fragmentHeading = MakeLabel("MEMORY FRAGMENTS", 16, new Color(0.95f, 0.84f, 0.57f, 0.95f));
        fragmentHeading.HorizontalAlignment = HorizontalAlignment.Left;
        bagContents.AddChild(fragmentHeading);

        _bagGrid = new GridContainer
        {
            Columns = 3,
            CustomMinimumSize = new Vector2(540, 284),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _bagGrid.AddThemeConstantOverride("h_separation", 8);
        _bagGrid.AddThemeConstantOverride("v_separation", 8);
        bagContents.AddChild(_bagGrid);

        var itemHeading = MakeLabel("THINGS Mara'S HANDS CARRY", 16, new Color(0.95f, 0.84f, 0.57f, 0.95f));
        itemHeading.HorizontalAlignment = HorizontalAlignment.Left;
        bagContents.AddChild(itemHeading);

        _bagItemGrid = new GridContainer
        {
            Columns = 3,
            CustomMinimumSize = new Vector2(540, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _bagItemGrid.AddThemeConstantOverride("h_separation", 8);
        _bagItemGrid.AddThemeConstantOverride("v_separation", 8);
        bagContents.AddChild(_bagItemGrid);

        var detail = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(340, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        detail.AddThemeConstantOverride("separation", 8);
        split.AddChild(detail);

        _bagDetailTitle = MakeLabel("", 27);
        _bagDetailTitle.AutowrapMode = TextServer.AutowrapMode.Word;
        detail.AddChild(_bagDetailTitle);

        _bagDetailStatus = MakeLabel("", 19, new Color(0.95f, 0.82f, 0.55f, 0.95f));
        _bagDetailStatus.AutowrapMode = TextServer.AutowrapMode.Word;
        detail.AddChild(_bagDetailStatus);

        // One keepsake can be held to the light: the photograph.
        _bagPhotoButton = MakeButton("Look at the photograph");
        _bagPhotoButton.Visible = false;
        _bagPhotoButton.FocusMode = Control.FocusModeEnum.None;
        _bagPhotoButton.Pressed += () =>
        {
            if (TryBlockVentCrawlBagAction())
                return;
            ShowPhotograph(OnBagPhotographClosed);
        };
        detail.AddChild(_bagPhotoButton);

        // Everything she carries can be taken back into her hand
        // and looked at again — held up to the light the same way
        // it first was. For the negatives that IS the using: the
        // light through them is the whole trick they know.
        _bagInspectButton = MakeButton("Take it in hand");
        _bagInspectButton.Visible = false;
        _bagInspectButton.FocusMode = Control.FocusModeEnum.None;
        _bagInspectButton.Pressed += InspectSelectedInHand;
        detail.AddChild(_bagInspectButton);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        detail.AddChild(scroll);

        _bagDetailBody = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (_font != null)
        {
            _bagDetailBody.AddThemeFontOverride("normal_font", _font);
            _bagDetailBody.AddThemeFontOverride("bold_font", _font);
            _bagDetailBody.AddThemeFontOverride("italics_font", _font);
        }
        _bagDetailBody.AddThemeFontSizeOverride("normal_font_size", 21);
        _bagDetailBody.AddThemeColorOverride("default_color", new Color(0.93f, 0.89f, 0.82f));
        scroll.AddChild(_bagDetailBody);

        _bagItemsLabel = MakeLabel("", 18, new Color(0.86f, 0.8f, 0.66f, 0.95f));
        _bagItemsLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _bagItemsLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_bagItemsLabel);

        _bagVerbsLabel = MakeLabel("", 18, new Color(0.82f, 0.78f, 0.68f, 0.9f));
        _bagVerbsLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _bagVerbsLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_bagVerbsLabel);

        vbox.AddChild(new HSeparator());
        var close = MakeButton("Close the bag");
        close.Pressed += () => CloseBag(backToPause: _openedBagFromPause);
        vbox.AddChild(close);

        AddChild(_bagPanel);
    }

    private static readonly string[] VentCrawlBagBlockedLines =
    [
        "Uh, it's too tight in here. I can't reach my bag.",
        "I should get out of here first to inspect. It's too tight.",
        "It's too tight to move.",
    ];

    private int _lastVentCrawlBagBlockedLine = -1;

    private bool TryBlockVentCrawlBagAction()
    {
        if (SceneManager.Instance?.CurrentScene is not VentCrawl)
            return false;
        if (Dialogue.IsShowing)
            return true;

        int index = _lastVentCrawlBagBlockedLine < 0
            ? (int)(GD.Randi() % (uint)VentCrawlBagBlockedLines.Length)
            : (_lastVentCrawlBagBlockedLine + 1 +
                (int)(GD.Randi() % (uint)(VentCrawlBagBlockedLines.Length - 1)))
                % VentCrawlBagBlockedLines.Length;
        _lastVentCrawlBagBlockedLine = index;
        _ = Dialogue.ShowText(this, VentCrawlBagBlockedLines[index],
            5.5f, 576f, 324f, fontSize: 24, forceAboveUi: true);
        return true;
    }

    public void OpenBag(bool fromPause = false)
    {
        if (_context != UiContext.Game || _bagPanel == null || _endingPlaying ||
            _cutscenePlaying || _shatterPlaying)
            return;
        if (!fromPause && Dialogue.IsShowing)
            return;
        if (TryBlockVentCrawlBagAction())
            return;

        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();

        _openedBagFromPause = fromPause || _pausePanel.Visible;
        _pausePanel.Visible = false;
        GetTree().Paused = true;
        _bagPanel.Visible = true;
        AudioManager.Play(Sfx.PageTurn, -8f, 0.92f);
        RefreshBag(selectFirstUsable: true);
    }

    private void CloseBag(bool backToPause = false)
    {
        if (_bagPanel == null)
            return;

        if (_bagPanel.Visible)
            AudioManager.Play(Sfx.UiBack, -7f);
        _bagPanel.Visible = false;
        _openedBagFromPause = false;

        if (backToPause && _context == UiContext.Game)
        {
            _pausePanel.Visible = true;
            GetTree().Paused = true;
        }
        else if (_context == UiContext.Game)
        {
            GetTree().Paused = false;
        }
    }

    private void ToggleBag()
    {
        if (_bagPanel?.Visible ?? false)
            CloseBag(backToPause: _openedBagFromPause);
        else if (_pausePanel?.Visible ?? false)
            OpenBag(fromPause: true);
        else if (!Dialogue.IsShowing && !AnyPanelOpen())
            OpenBag();
    }

    private static List<PracticalItemView> BuildPracticalItemViews(GameState gs)
    {
        var items = new List<PracticalItemView>();
        if (gs == null)
            return items;

        if (gs.HasFlag("item_hairpin"))
        {
            items.Add(new PracticalItemView(
                "item_hairpin",
                "Mum's bent hairpin",
                "res://assets/images/items/hairpin.png",
                "IN BAG",
                "Taken from the bedroom nightstand drawer",
                "One of her mother's hairpins, bent from years of being borrowed for jobs it was never made for. It waited in the little drawer of Mara's childhood nightstand, in the very first room.\n\nThin enough to worry the last preserve jar open without breaking Ida's glass — tap true as the working line crosses where the rubber gives. Small practical things travel farther in this house than grand gestures do."));
        }

        // Where a hallway key currently sleeps, if anywhere: its own
        // bed, a borrowed one, or the bag. (hole word, is home)
        static (string Word, bool Home) KeyBed(GameState g, string key, string homeHole)
        {
            if (g.HasFlag("room4_door_opened"))
                return (homeHole, true);
            if (g.HasFlag($"room4_hole_left_{key}")) return ("left", homeHole == "left");
            if (g.HasFlag($"room4_hole_center_{key}")) return ("centre", homeHole == "centre");
            if (g.HasFlag($"room4_hole_right_{key}")) return ("right", homeHole == "right");
            return (null, false);
        }

        if (gs.HasFlag("item_hall_key_bridge"))
        {
            var (bed, home) = KeyBed(gs, "bridge", "left");
            bool inserted = bed != null;
            items.Add(new PracticalItemView(
                "item_hall_key_bridge",
                "Copper bridge key",
                "res://assets/images/items/bridge_key.png",
                inserted ? $"{bed.ToUpperInvariant()} KEYHOLE" : "IN BAG",
                inserted
                    ? home ? "Standing in the hallway door's left keyhole"
                           : $"Standing in the hallway door's {bed} keyhole — somebody else's bed"
                    : "Found beside the brass key in the kitchen drawer",
                "A smaller copper key gone green at the edges. Its bow is cut like a little bridge: two posts, one arch.\n\nIt is not a fragment. It has actual weight and actual teeth, and it belongs beneath the hallway door's bridge plate.",
                inBag: !inserted));
        }

        if (gs.HasFlag("item_hall_key_door"))
        {
            var (bed, home) = KeyBed(gs, "door", "centre");
            bool inserted = bed != null;
            items.Add(new PracticalItemView(
                "item_hall_key_door",
                "Little door key",
                "res://assets/images/items/door_key.png",
                inserted ? $"{bed.ToUpperInvariant()} KEYHOLE" : "IN BAG",
                inserted
                    ? home ? "Standing in the hallway door's centre keyhole"
                           : $"Standing in the hallway door's {bed} keyhole — somebody else's bed"
                    : "Left waiting beside the sitting room globe",
                "A little iron key whose bow is a miniature door, complete with its own impossible knob.\n\nIt waited behind the photograph until Mara remembered that room right while it crumbled around her. It belongs beneath the hallway door's little-door plate.",
                inBag: !inserted));
        }

        if (gs.HasFlag("item_hall_key_circle"))
        {
            var (bed, home) = KeyBed(gs, "circle", "right");
            bool inserted = bed != null;
            items.Add(new PracticalItemView(
                "item_hall_key_circle",
                "Circle key",
                "res://assets/images/items/circle_key.png",
                inserted ? $"{bed.ToUpperInvariant()} KEYHOLE" : "IN BAG",
                inserted
                    ? home ? "Standing in the hallway door's right keyhole"
                           : $"Standing in the hallway door's {bed} keyhole — somebody else's bed"
                    : "Preserved under Ida's folded name tape",
                "A round-bowed key with no beginning and no end to its ring, kept at the bottom of the last preserve jar.\n\nIt belongs beneath the hallway door's empty brass circle.",
                inBag: !inserted));
        }

        if (gs.HasFlag("item_lockpick_set"))
        {
            items.Add(new PracticalItemView(
                "item_lockpick_set",
                "Father's lockpick set",
                "res://assets/images/items/lockpick_set.png",
                "IN BAG",
                "Father's oilcloth roll, carried in Mara's bag",
                "An oilcloth roll of slender picks and a flat tension wrench, kept clean long after the hands that used them were gone.\n\nThe pick follows the mouse around the top of the lock, locked to it; hold A (or D) to turn. How far it turns before it shakes is the whole secret. There is no gauge for the steel: force a binding pick and the damage stays in it, told only by the worsening tremble and the thinning sound, until it snaps. The roll holds seven. She never saw him break one. The house is teaching her otherwise."));
        }

        if (gs.HasFlag("item_fine_tension_wrench"))
        {
            items.Add(new PracticalItemView(
                "item_fine_tension_wrench",
                "Fine tension wrench",
                "res://assets/images/items/fine_wrench.png",
                "FITTED",
                "Wrapped in tissue under the apology letters",
                "One flat strip of spring steel, thinner than anything in her father's roll. His pencil on the tissue says FOR MARA'S HANDS.\n\nFitted to the lockpick set, deep pins read about a degree sooner and binds bite a little less. It does not pick a lock for her. It only listens more kindly."));
        }

        if (gs.HasFlag(MazeStory.CrownFlag))
        {
            items.Add(new PracticalItemView(
                MazeStory.CrownFlag,
                "Tiny paper crown",
                "res://assets/images/items/paper_crown.png",
                "IN BAG",
                "Given by the child in the hedge maze",
                "Yellow paper, four points, held together with too much glue. Mara made it at eight, for a baby who was coming home that afternoon.\n\nIt opens nothing. It was never lost, only put somewhere nobody could get at it."));
        }

        if (gs.HasFlag("item_flashlight"))
        {
            items.Add(new PracticalItemView(
                "item_flashlight",
                "Flashlight",
                "res://assets/images/items/flashlight.png",
                "IN BAG",
                "Her father's — top shelf of the kitchen cabinet that was never there",
                "Her father's flashlight, heavy as a small hammer, from where his hand could find it blind in any blackout.\n\nA full cell gives about three minutes of continuous light. The HUD shows its charge; a low cell flickers, then a spare is fitted automatically. The maze uses L to switch it on or off. In the house, L controls it in the dark. Move the mouse to aim its beam, including over anything Mara is holding in her hand."));
        }

        if (gs.FlashlightSpareCells > 0)
        {
            int cells = gs.FlashlightSpareCells;
            items.Add(new PracticalItemView(
                "flashlight_spare_cells",
                $"Flashlight spare cells ×{cells}",
                "res://assets/images/items/spare_battery.png",
                $"{cells} IN BAG",
                "Cells recovered from the garden and the rooms below",
                $"{cells} spare flashlight cell{(cells == 1 ? "" : "s")}. The next one fits automatically when the cell in Father's torch runs out."));
        }

        if (gs.HasFlag("item_iron_cellar_key"))
        {
            items.Add(new PracticalItemView(
                "item_iron_cellar_key",
                "Iron cellar key",
                "res://assets/images/items/iron_key.png",
                "IN BAG",
                "Kept beneath the loose stone by the garden gate",
                "Their father kept the below-stairs spare where a child was trusted not to look: under a loose stone by the gate.\n\nIts plain iron teeth belong to the little tool cabinet in the basement wall."));
        }

        if (gs.HasFlag("item_hammer_nails"))
        {
            items.Add(new PracticalItemView(
                "item_hammer_nails",
                "Father's hammer & nails",
                "res://assets/images/items/hammer_nails.png",
                "IN BAG",
                "From the little tool cabinet under the house",
                "A claw hammer worn smooth where his hand lived, and a twist of paper holding bridge nails older than Mara. Screwdrivers in that cabinet stood in size order; the hammer lay on top, where a reaching hand falls first.\n\nSome things in this memory are broken the plain way, and want mending the plain way."));
        }

        if (gs.HasFlag("basement_negatives_taken"))
        {
            items.Add(new PracticalItemView(
                "basement_negatives_taken",
                "Photograph negatives",
                "res://assets/images/items/negatives.png",
                "IN BAG",
                "Taken from the locked trunk below the house",
                "A tin of negatives their mother never had printed. Held to a light they are all reversed weather: dark faces, bright grass, two girls at the edge of an ordinary afternoon.\n\nNot everything unprinted was unloved. Some of it was only too much, that year, to look at straight. Held up and looked at, they steady her — once in any place (MEMORY eased, Clarity +1)."));
        }

        return items;
    }

    private static PracticalItemView FindPracticalItem(List<PracticalItemView> items, string id)
    {
        if (items == null || string.IsNullOrEmpty(id))
            return null;
        foreach (var item in items)
        {
            if (item.Id == id)
                return item;
        }
        return null;
    }

    private void RefreshBagButton()
    {
        if (_bagButton == null)
            return;

        var gs = GameState.Instance;
        int carried = gs?.CountCarried() ?? 0;
        int recovered = gs?.CountRecovered() ?? 0;
        int practical = BuildPracticalItemViews(gs).Count;
        // The button itself stays wordless (satchel icon); the count lives
        // in the tooltip and in the bag panel.
        _bagButton.TooltipText = $"Mara's bag — {carried} fragments carried, {recovered}/6 recovered, {practical} practical thing{(practical == 1 ? "" : "s")} (B or I)";
    }

    private void RefreshBag(bool selectFirstUsable = false)
    {
        if (_bagGrid == null || _bagDetailTitle == null)
            return;

        var gs = GameState.Instance;
        RefreshBagButton();

        if (gs == null)
        {
            if (_bagPhotoButton != null) _bagPhotoButton.Visible = false;
            if (_bagInspectButton != null) _bagInspectButton.Visible = false;
            _bagSummary.Text = "Nothing can be carried yet.";
            _bagDetailTitle.Text = "An empty bag";
            _bagDetailStatus.Text = "";
            _bagDetailBody.Text = "[i]Recover a memory fragment and it will be kept here.[/i]";
            if (_bagItemsLabel != null) _bagItemsLabel.Text = "";
            _bagVerbsLabel.Text = "";
            return;
        }

        var practicalItems = BuildPracticalItemViews(gs);
        var selectedItem = FindPracticalItem(practicalItems, _bagSelectedItemId);
        if (selectedItem == null)
            _bagSelectedItemId = string.Empty;

        void SelectFirstFragment()
        {
            _bagSelectedIndex = -1;
            for (int i = 0; i < GameState.MaxShards; i++)
            {
                if (gs.IsCarried(i))
                {
                    _bagSelectedIndex = i;
                    break;
                }
            }
            if (_bagSelectedIndex < 0)
            {
                for (int i = 0; i < GameState.MaxShards; i++)
                {
                    if (gs.IsShardRecovered(i))
                    {
                        _bagSelectedIndex = i;
                        break;
                    }
                }
            }
        }

        if (selectFirstUsable)
        {
            _bagSelectedItemId = string.Empty;
            selectedItem = null;
            SelectFirstFragment();
            if (_bagSelectedIndex < 0 && practicalItems.Count > 0)
            {
                selectedItem = practicalItems[0];
                _bagSelectedItemId = selectedItem.Id;
            }
        }
        else if (selectedItem != null)
        {
            _bagSelectedIndex = -1;
        }
        else if (_bagSelectedIndex < 0 || _bagSelectedIndex >= GameState.MaxShards ||
                 !gs.IsShardRecovered(_bagSelectedIndex))
        {
            SelectFirstFragment();
            if (_bagSelectedIndex < 0 && practicalItems.Count > 0)
            {
                selectedItem = practicalItems[0];
                _bagSelectedItemId = selectedItem.Id;
            }
        }

        int placed = gs.CountPlaced();
        _bagSummary.Text = $"Fragments carried {gs.CountCarried()} · Recovered {gs.CountRecovered()}/{GameState.MaxShards}" +
                           (placed > 0 ? $" · Returned {placed}" : "") +
                           (gs.LostFragmentCount > 0 ? $" · Lost {gs.LostFragmentCount}" : "") +
                           $" · Practical things {practicalItems.Count}";

        foreach (var child in _bagGrid.GetChildren())
            child.QueueFree();
        if (_bagItemGrid != null)
        {
            foreach (var child in _bagItemGrid.GetChildren())
                child.QueueFree();
        }

        // The bag is a bag: the fragments lie in it jumbled, in no order
        // that means anything. Only Mara knows the order they lived.
        for (int pos = 0; pos < GameState.MaxShards; pos++)
        {
            int index = gs.FragmentDisplayOrder[pos];
            bool carried = gs.IsCarried(index);
            bool lost = gs.IsFragmentLost(index);
            int placedSlot = System.Array.IndexOf(gs.PlacedShardBySlot, index);
            bool recovered = carried || lost || placedSlot >= 0;
            bool selected = selectedItem == null && index == _bagSelectedIndex;

            var slot = MakeButton(string.Empty, 17);
            slot.CustomMinimumSize = new Vector2(164, 138);
            slot.FocusMode = Control.FocusModeEnum.None;
            slot.Disabled = !recovered;
            slot.TooltipText = recovered ? GameState.ShardTitles[index] : "Not recovered yet";
            slot.Pressed += () =>
            {
                _bagSelectedItemId = string.Empty;
                _bagSelectedIndex = index;
                RefreshBag();
            };
            ApplyBagSlotStyle(slot, selected, recovered && !lost, carried);

            var slotBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            slotBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            slotBox.OffsetLeft = 8;
            slotBox.OffsetTop = 7;
            slotBox.OffsetRight = -8;
            slotBox.OffsetBottom = -7;
            slotBox.AddThemeConstantOverride("separation", 3);
            slot.AddChild(slotBox);

            Texture2D icon = recovered && BagIconPaths[index] != null
                ? GD.Load<Texture2D>(BagIconPaths[index])
                : null;
            if (icon != null)
            {
                var image = new TextureRect
                {
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                    Texture = icon,
                    CustomMinimumSize = new Vector2(0, 58),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    Modulate = carried ? Colors.White
                        : lost ? new Color(0.35f, 0.3f, 0.32f, 0.45f)
                               : new Color(0.72f, 0.82f, 1f, 0.72f),
                };
                slotBox.AddChild(image);
            }
            else
            {
                var sigil = MakeLabel(recovered ? "\u25C6" : "?", 31,
                    recovered ? new Color(1f, 0.86f, 0.52f, 0.96f)
                              : new Color(0.55f, 0.5f, 0.44f, 0.55f));
                sigil.CustomMinimumSize = new Vector2(0, 58);
                sigil.HorizontalAlignment = HorizontalAlignment.Center;
                sigil.VerticalAlignment = VerticalAlignment.Center;
                sigil.MouseFilter = Control.MouseFilterEnum.Ignore;
                slotBox.AddChild(sigil);
            }

            var name = MakeLabel(recovered ? BagShortNames[index] : "Unremembered", 17,
                recovered ? new Color(0.94f, 0.9f, 0.82f) : new Color(0.58f, 0.54f, 0.48f, 0.65f));
            name.CustomMinimumSize = new Vector2(0, 40);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.AutowrapMode = TextServer.AutowrapMode.Word;
            name.MouseFilter = Control.MouseFilterEnum.Ignore;
            slotBox.AddChild(name);

            var status = MakeLabel(carried ? "IN BAG" : lost ? "LOST" : placedSlot >= 0 ? "RETURNED" : "NOT FOUND", 14,
                carried ? new Color(1f, 0.84f, 0.5f)
                        : lost ? new Color(0.9f, 0.5f, 0.45f)
                        : placedSlot >= 0 ? new Color(0.66f, 0.8f, 1f)
                                          : new Color(0.55f, 0.51f, 0.46f, 0.55f));
            status.HorizontalAlignment = HorizontalAlignment.Center;
            status.MouseFilter = Control.MouseFilterEnum.Ignore;
            slotBox.AddChild(status);

            _bagGrid.AddChild(slot);
        }

        if (_bagItemGrid != null)
        {
            if (practicalItems.Count == 0)
            {
                var empty = MakeLabel("Nothing practical yet — Mara's hands are empty.", 17,
                    new Color(0.68f, 0.62f, 0.52f, 0.72f));
                empty.CustomMinimumSize = new Vector2(540, 48);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.VerticalAlignment = VerticalAlignment.Center;
                empty.MouseFilter = Control.MouseFilterEnum.Ignore;
                _bagItemGrid.AddChild(empty);
            }
            else
            {
                foreach (var item in practicalItems)
                {
                    var itemView = item;
                    bool itemSelected = selectedItem?.Id == itemView.Id;
                    var slot = MakeButton(string.Empty, 16);
                    slot.CustomMinimumSize = new Vector2(164, 118);
                    slot.FocusMode = Control.FocusModeEnum.None;
                    slot.TooltipText = $"{itemView.Name} — {itemView.DetailStatus}";
                    slot.Pressed += () =>
                    {
                        _bagSelectedItemId = itemView.Id;
                        _bagSelectedIndex = -1;
                        RefreshBag();
                    };
                    ApplyBagSlotStyle(slot, itemSelected, recovered: true, carried: itemView.InBag);

                    var slotBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                    slotBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                    slotBox.OffsetLeft = 8;
                    slotBox.OffsetTop = 6;
                    slotBox.OffsetRight = -8;
                    slotBox.OffsetBottom = -6;
                    slotBox.AddThemeConstantOverride("separation", 2);
                    slot.AddChild(slotBox);

                    Texture2D icon = GD.Load<Texture2D>(itemView.IconPath);
                    if (icon != null)
                    {
                        var image = new TextureRect
                        {
                            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                            Texture = icon,
                            CustomMinimumSize = new Vector2(0, 50),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            MouseFilter = Control.MouseFilterEnum.Ignore,
                            Modulate = itemView.InBag ? Colors.White : new Color(0.72f, 0.82f, 1f, 0.76f),
                        };
                        slotBox.AddChild(image);
                    }
                    else
                    {
                        var sigil = MakeLabel("\u25C6", 28, new Color(1f, 0.86f, 0.52f, 0.96f));
                        sigil.CustomMinimumSize = new Vector2(0, 50);
                        sigil.HorizontalAlignment = HorizontalAlignment.Center;
                        sigil.VerticalAlignment = VerticalAlignment.Center;
                        sigil.MouseFilter = Control.MouseFilterEnum.Ignore;
                        slotBox.AddChild(sigil);
                    }

                    var name = MakeLabel(itemView.Name, 16, new Color(0.94f, 0.9f, 0.82f));
                    name.CustomMinimumSize = new Vector2(0, 36);
                    name.HorizontalAlignment = HorizontalAlignment.Center;
                    name.VerticalAlignment = VerticalAlignment.Center;
                    name.AutowrapMode = TextServer.AutowrapMode.Word;
                    name.MouseFilter = Control.MouseFilterEnum.Ignore;
                    slotBox.AddChild(name);

                    var status = MakeLabel(itemView.CardStatus, 13,
                        itemView.InBag ? new Color(1f, 0.84f, 0.5f) : new Color(0.66f, 0.8f, 1f));
                    status.HorizontalAlignment = HorizontalAlignment.Center;
                    status.AutowrapMode = TextServer.AutowrapMode.Word;
                    status.MouseFilter = Control.MouseFilterEnum.Ignore;
                    slotBox.AddChild(status);

                    _bagItemGrid.AddChild(slot);
                }
            }
        }

        if (selectedItem != null)
        {
            if (_bagPhotoButton != null) _bagPhotoButton.Visible = false;
            if (_bagInspectButton != null)
            {
                bool negatives = selectedItem.Id == "basement_negatives_taken";
                // What's standing in a door can't be held; everything
                // actually in the bag can come back into her hand.
                _bagInspectButton.Visible = selectedItem.InBag;
                _bagInspectButton.Text = negatives
                    ? (gs.HasFlag(NegativesHeldHereFlag()) && gs.HasFlag("negatives_developed")
                        ? "Take in hand — this light has spoken"
                        : "Take in hand — hold to the light")
                    : "Take it in hand";
            }
            _bagDetailTitle.Text = selectedItem.Name;
            _bagDetailStatus.Text = selectedItem.DetailStatus;
            _bagDetailBody.Text = selectedItem.Body;
        }
        else if (_bagSelectedIndex >= 0 && gs.IsShardRecovered(_bagSelectedIndex))
        {
            int index = _bagSelectedIndex;
            if (_bagInspectButton != null)
            {
                _bagInspectButton.Visible = gs.IsCarried(index);
                _bagInspectButton.Text = "Take it in hand";
            }
            if (_bagPhotoButton != null) _bagPhotoButton.Visible = index == 1 && !gs.IsFragmentLost(1);
            _bagDetailTitle.Text = GameState.ShardTitles[index];
            _bagDetailStatus.Text = gs.IsCarried(index)
                ? "In Mara's bag"
                : gs.IsFragmentLost(index)
                    ? "Lost in the hedge maze"
                    : "Returned to the last room";
            string body = !string.IsNullOrWhiteSpace(gs.ShardFragments[index])
                ? gs.ShardFragments[index]
                : GameState.DefaultShardFragments[index];
            _bagDetailBody.Text = body;
        }
        else
        {
            if (_bagPhotoButton != null) _bagPhotoButton.Visible = false;
            if (_bagInspectButton != null) _bagInspectButton.Visible = false;
            _bagDetailTitle.Text = "Nothing carried yet";
            _bagDetailStatus.Text = "The bag is light.";
            _bagDetailBody.Text = "[i]Fragments Mara recovers will be kept here until the last room asks for them back. The Memory Journal (J) still keeps everything she has heard.[/i]";
        }

        var learned = new List<string>();
        foreach (var verb in new[] { MemoryVerb.Echo, MemoryVerb.Anchor, MemoryVerb.Trace, MemoryVerb.Release })
        {
            if (gs.HasVerb(verb))
                learned.Add($"{GameState.VerbDisplayName(verb)} ({MemoryVerbSystem.HotkeyLabel(verb)})");
        }
        _bagVerbsLabel.Text = learned.Count > 0
            ? "Ways of remembering: " + string.Join(" · ", learned) + " — Mara's notes are in the Journal (J)."
            : "Ways of remembering: none learned yet — the house will teach them as the story gives them to her.";

        if (_bagItemsLabel != null)
        {
            _bagItemsLabel.Text = practicalItems.Count > 0
                ? $"Practical things are pictured in the bag below the fragments ({practicalItems.Count}). Click one to turn it over in Mara's hands."
                : "Practical things Mara picks up will be pictured in the bag below the fragments.";
        }
    }

    private static void ApplyBagSlotStyle(Button button, bool selected, bool recovered, bool carried)
    {
        var normal = new StyleBoxFlat
        {
            BgColor = selected
                ? new Color(0.5f, 0.35f, 0.13f, 0.95f)
                : carried
                    ? new Color(0.11f, 0.085f, 0.055f, 0.94f)
                    : recovered
                        ? new Color(0.08f, 0.12f, 0.18f, 0.92f)
                        : new Color(0.05f, 0.045f, 0.04f, 0.62f),
            BorderColor = selected
                ? new Color(1f, 0.87f, 0.5f, 0.98f)
                : new Color(0.72f, 0.62f, 0.45f, recovered ? 0.52f : 0.25f),
        };
        normal.SetBorderWidthAll(selected ? 2 : 1);
        normal.SetCornerRadiusAll(5);
        normal.SetContentMarginAll(6);

        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.62f, 0.44f, 0.17f, 0.94f),
            BorderColor = new Color(1f, 0.9f, 0.58f, 0.95f),
        };
        hover.SetBorderWidthAll(1);
        hover.SetCornerRadiusAll(5);
        hover.SetContentMarginAll(6);

        var disabled = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.5f),
            BorderColor = new Color(0.45f, 0.4f, 0.32f, 0.22f),
        };
        disabled.SetBorderWidthAll(1);
        disabled.SetCornerRadiusAll(5);
        disabled.SetContentMarginAll(6);

        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        button.AddThemeStyleboxOverride("focus", hover);
        button.AddThemeStyleboxOverride("disabled", disabled);
    }

    // ===================================================================== HUD

    private void RevealCurrentRoomTarget()
    {
        string scenePath = SceneManager.CurrentScenePath;
        string sceneFile = SceneFileName(scenePath);
        string targetName = sceneFile switch
        {
            "bedroom_prologue.tscn" => "Door",
            "room_1.tscn" => "DrawerFinal",
            "room_2.tscn" => "TableFinal",
            "room_3.tscn" => "JarsFinal",
            "room_5.tscn" => "DeskDrawerFinal",
            _ => string.Empty,
        };

        Hotspots.HideAll();
        if (sceneFile == "room_4.tscn")
        {
            // The hallway door is deliberately hidden until its sentence is
            // complete, but its marker still points to where it will appear.
            var door = SceneManager.Instance?.CurrentScene?.GetNodeOrNull<Node2D>("Door");
            if (door != null)
                Hotspots.RevealNode(door);
            else
                Hotspots.RevealPosition(new Vector2(951f, 432f));
            _hotspotsHeld = true;
            return;
        }

        if (sceneFile is "room_6.tscn" or "room_7.tscn" or "hedge_maze.tscn")
            return;

        if (!string.IsNullOrEmpty(targetName))
        {
            Hotspots.RevealObject(targetName, seconds: 0f, includeHidden: true);
            _hotspotsHeld = true;
        }
    }

    private void RefreshHud()
    {
        if (_objectiveLabel == null)
            return;

        var gs = GameState.Instance;
        _objectiveLabel.Text = (gs?.GetCurrentObjective() ?? string.Empty);
        var objectivePanel = _objectiveLabel.GetParent<Control>();
        objectivePanel.Visible = !string.IsNullOrWhiteSpace(_objectiveLabel.Text);
        if (objectivePanel.Visible)
        {
            // The objective chip fits its text rather than clipping line two.
            float objectiveH = MeasureHudTextHeight(_objectiveLabel.Text, 516f, 21);
            objectivePanel.OffsetBottom = objectivePanel.OffsetTop
                + Mathf.Max(objectiveH, 25f) + 20f;
        }

        // Clarity pips (ColorRects — no font-glyph roulette).
        int clarity = gs?.ClarityCount ?? 0;
        for (int i = 0; i < _clarityPips.GetChildCount(); i++)
        {
            if (_clarityPips.GetChild(i) is ColorRect pip)
                pip.Color = i < clarity
                    ? new Color(0.95f, 0.87f, 0.65f, 0.95f)
                    : new Color(0.4f, 0.36f, 0.3f, 0.5f);
        }

        var tier = gs?.CurrentTier ?? CorruptionTier.Calm;
        _integrityLabel.Text = "MEMORY — " + GameState.TierDisplayName(tier).ToUpperInvariant();
        _integrityBar.Value = 1f - (gs?.Corruption01 ?? 0f);

        _shardLabel.Text = gs != null
            ? $"Fragments  {gs.CountRecovered() - gs.LostFragmentCount}/{GameState.MaxShards}" +
              (gs.LostFragmentCount > 0 ? $"   ·   Lost {gs.LostFragmentCount}" : "") +
              (gs.CountPlaced() > 0 && gs.LostFragmentCount == 0 ? $"   ·   Returned {gs.CountPlaced()}" : "")
            : string.Empty;

        RefreshBagButton();
        RefreshMemoryVerbBar();
        RefreshFlashlightBatteryHud();
    }

    private void RefreshFlashlightBatteryHud()
    {
        if (_flashlightBatteryLabel == null || _flashlightBatteryBars == null)
            return;

        var gs = GameState.Instance;
        bool show = gs?.HasFlag("item_flashlight") == true;
        bool infinite = gs != null && gs.DevToolsEnabled &&
            (gs.DevInfiniteFlashlightBattery || gs.DevFreeFlashlight);
        _flashlightBatteryLabel.Visible = show;
        _flashlightBatteryBars.Visible = show;
        if (!show || gs == null)
            return;

        int spares = gs.FlashlightSpareCells;
        string reserve = spares == 1 ? "1 spare cell" : $"{spares} spare cells";
        if (infinite)
        {
            _flashlightBatteryLabel.Text = "FLASHLIGHT · INFINITE BATTERY";
            _flashlightBatteryLabel.AddThemeColorOverride("font_color", new Color(0.78f, 0.9f, 0.76f));
        }
        else
        {
            _flashlightBatteryLabel.Text = !gs.FlashlightHasCharge
                ? $"FLASHLIGHT · EMPTY · {reserve}"
                : gs.FlashlightBatteryLow
                    ? $"FLASHLIGHT · LOW · {reserve}"
                    : $"FLASHLIGHT · {reserve}";
            _flashlightBatteryLabel.AddThemeColorOverride("font_color",
                !gs.FlashlightHasCharge
                    ? new Color(1f, 0.44f, 0.34f)
                    : gs.FlashlightBatteryLow
                        ? new Color(1f, 0.7f, 0.38f)
                        : new Color(0.88f, 0.85f, 0.74f));
        }

        int barCount = _flashlightBatteryBars.GetChildCount();
        int litBars = infinite
            ? barCount
            : Mathf.CeilToInt(gs.FlashlightBatteryFraction * barCount);
        Color litColor = !gs.FlashlightHasCharge && !infinite
            ? new Color(0.42f, 0.16f, 0.12f)
            : gs.FlashlightBatteryLow && !infinite
                ? new Color(0.92f, 0.57f, 0.25f)
                : new Color(0.73f, 0.79f, 0.55f);
        for (int i = 0; i < barCount; i++)
        {
            if (_flashlightBatteryBars.GetChild(i) is ColorRect segment)
                segment.Color = i < litBars
                    ? litColor
                    : new Color(0.20f, 0.19f, 0.15f, 0.95f);
        }
    }

    private void RefreshCorruptionShader()
    {
        if (_corruptionMaterial != null)
            _corruptionMaterial.SetShaderParameter("frozen", Settings.ReduceMotionOrDefault() ? 1f : 0f);
    }

    // ============================================================ construction

    private Label MakeLabel(string text, int size = 20, Color? color = null)
    {
        var label = new Label { Text = text };
        if (_font != null)
            label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? new Color(0.93f, 0.89f, 0.82f, 0.95f));
        // A hair of shadow keeps HUD text readable now that the chips under
        // it are translucent over bright rooms.
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.7f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        return label;
    }

    private Button MakeButton(string text, int size = 24)
    {
        var b = new Button { Text = text };
        if (_font != null)
            b.AddThemeFontOverride("font", _font);
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.82f));
        b.AddThemeColorOverride("font_hover_color", new Color(1f, 0.96f, 0.85f));
        b.AddThemeColorOverride("font_disabled_color", new Color(0.45f, 0.42f, 0.38f));

        var flat = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.07f, 0.06f, 0.0f),
        };
        flat.SetContentMarginAll(6);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.14f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.35f),
        };
        hover.SetContentMarginAll(6);
        hover.SetBorderWidthAll(1);
        b.AddThemeStyleboxOverride("normal", flat);
        b.AddThemeStyleboxOverride("hover", hover);
        b.AddThemeStyleboxOverride("pressed", hover);
        b.AddThemeStyleboxOverride("focus", hover);

        b.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -9f);
        b.Pressed += () => AudioManager.Play(Sfx.UiClick, -5f);
        return b;
    }

    /// <summary>Translucent sibling of MakePanel for surfaces that float
    /// over the room itself (objective, MEMORY/Clarity status): the memory
    /// stays visible underneath them. Modal panels keep the solid panel.</summary>
    private static PanelContainer MakeHudPanel()
    {
        var sb = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.8f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.45f),
        };
        sb.SetBorderWidthAll(1);
        sb.SetCornerRadiusAll(4);
        sb.ContentMarginLeft = 14;
        sb.ContentMarginRight = 14;
        sb.ContentMarginTop = 9;
        sb.ContentMarginBottom = 9;

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", sb);
        return panel;
    }

    private static PanelContainer MakePanel()
    {
        var sb = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.92f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.55f),
        };
        sb.SetBorderWidthAll(1);
        sb.SetCornerRadiusAll(4);
        sb.ContentMarginLeft = 28;
        sb.ContentMarginRight = 28;
        sb.ContentMarginTop = 22;
        sb.ContentMarginBottom = 22;

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", sb);
        return panel;
    }

    private static Control DimBackdrop()
    {
        var rect = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = Control.MouseFilterEnum.Stop };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    /// <summary>The house taking a room back: a drowning red tint, spreading
    /// cracks, an explanation, and a huge corrupt count. Sits above the
    /// world and the corruption shader, below the HUD chips and menus;
    /// every part ignores the mouse so play never stops.</summary>
    private void BuildCollapseOverlay()
    {
        _collapseRoot = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Name = "CollapseOverlay" };
        _collapseRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_collapseRoot);

        _collapseTint = new ColorRect
        {
            Color = new Color(0.38f, 0.02f, 0.05f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _collapseTint.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _collapseRoot.AddChild(_collapseTint);

        _collapseCracks = new ShatterCrackOverlay { MouseFilter = Control.MouseFilterEnum.Ignore };
        _collapseCracks.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _collapseRoot.AddChild(_collapseCracks);

        var warningPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var warningStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.09f, 0.015f, 0.025f, 0.84f),
            BorderColor = new Color(0.72f, 0.14f, 0.16f, 0.85f),
        };
        warningStyle.SetBorderWidthAll(1);
        warningStyle.SetCornerRadiusAll(4);
        warningStyle.ContentMarginLeft = 18;
        warningStyle.ContentMarginRight = 18;
        warningStyle.ContentMarginTop = 10;
        warningStyle.ContentMarginBottom = 10;
        warningPanel.AddThemeStyleboxOverride("panel", warningStyle);
        warningPanel.AnchorLeft = 0.5f;
        warningPanel.AnchorRight = 0.5f;
        warningPanel.OffsetLeft = -452;
        warningPanel.OffsetRight = 452;
        warningPanel.OffsetTop = 76;
        warningPanel.OffsetBottom = 146;
        var warning = MakeLabel(
            "CLARITY IS GONE — the house is taking this room back. Find what remains and open its lock before the count ends, or everything here corrupts.",
            21, new Color(0.98f, 0.88f, 0.8f, 0.98f));
        warning.AutowrapMode = TextServer.AutowrapMode.Word;
        warning.HorizontalAlignment = HorizontalAlignment.Center;
        warning.MouseFilter = Control.MouseFilterEnum.Ignore;
        warningPanel.AddChild(warning);
        _collapseRoot.AddChild(warningPanel);

        var timerPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var timerStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.008f, 0.014f, 0.88f),
            BorderColor = new Color(0.8f, 0.18f, 0.2f, 0.9f),
            ShadowColor = new Color(0.4f, 0.02f, 0.03f, 0.55f),
            ShadowSize = 14,
        };
        timerStyle.SetBorderWidthAll(2);
        timerStyle.SetCornerRadiusAll(6);
        timerStyle.ContentMarginLeft = 22;
        timerStyle.ContentMarginRight = 22;
        timerStyle.ContentMarginTop = 2;
        timerStyle.ContentMarginBottom = 6;
        timerPanel.AddThemeStyleboxOverride("panel", timerStyle);
        timerPanel.AnchorLeft = 0.5f;
        timerPanel.AnchorRight = 0.5f;
        timerPanel.OffsetLeft = -78;
        timerPanel.OffsetRight = 78;
        timerPanel.OffsetTop = 156;
        timerPanel.OffsetBottom = 240;
        _collapseTimerLabel = MakeLabel("15", 64, new Color(1f, 0.92f, 0.82f));
        _collapseTimerLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _collapseTimerLabel.VerticalAlignment = VerticalAlignment.Center;
        _collapseTimerLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        timerPanel.AddChild(_collapseTimerLabel);
        _collapseRoot.AddChild(timerPanel);
    }

    private void OnCollapseStarted()
    {
        _collapseUiActive = true;
        if (_collapseRoot != null)
            _collapseRoot.Visible = true;
        _collapseCracks?.ResetCracks();
        _collapseCracks?.SetFracture(0.08f);

        AudioManager.Play(Sfx.CorruptionGlitch, -4f, 0.8f);
        AudioManager.Play(Sfx.ScreenCrack1, -6f);
        AudioManager.Play(Sfx.CorruptionWhisper, -11f, 0.75f);
        AudioManager.Instance?.PlayCollapseMusic();
        UpdateCollapseTimer(GameState.CollapseGraceSeconds);
    }

    private void OnCollapseTicked(float secondsLeft)
    {
        UpdateCollapseTimer(secondsLeft);
        int whole = Mathf.CeilToInt(Mathf.Max(secondsLeft, 0f));

        // The count, audible — rising and louder as the room goes.
        AudioManager.PlayVaried(Sfx.ClockTick, whole <= 5 ? -3.5f : -8f,
            1f + (GameState.CollapseGraceSeconds - whole) * 0.02f, 0.01f);
        if (whole == 10)
            AudioManager.Play(Sfx.ScreenCrack2, -7f, 0.95f);
        else if (whole == 5)
        {
            AudioManager.Play(Sfx.ScreenCrack2, -5f, 1.08f);
            AudioManager.Play(Sfx.CorruptionWhisper, -10f, 0.85f);
        }
    }

    private void UpdateCollapseTimer(float secondsLeft)
    {
        if (_collapseTimerLabel == null)
            return;
        int whole = Mathf.CeilToInt(Mathf.Max(secondsLeft, 0f));
        _collapseTimerLabel.Text = whole.ToString();
        float danger = 1f - Mathf.Clamp(secondsLeft / GameState.CollapseGraceSeconds, 0f, 1f);
        _collapseTimerLabel.AddThemeColorOverride("font_color",
            new Color(1f, Mathf.Lerp(0.92f, 0.3f, danger), Mathf.Lerp(0.82f, 0.2f, danger)));
    }

    private void OnCollapseEnded(bool rescued)
    {
        _collapseUiActive = false;
        if (_collapseRoot != null)
            _collapseRoot.Visible = false;
        _collapseCracks?.ResetCracks();
        if (_collapseTint != null)
            _collapseTint.Color = new Color(0.38f, 0.02f, 0.05f, 0f);

        if (rescued)
        {
            AudioManager.Instance?.RestoreSceneMusic();
            AudioManager.Play(Sfx.ClarifyReveal, -6f, 0.9f);
        }
        // Not rescued: either the shatter sequence owns the audio now, or a
        // scene change already picked the next room's score.
    }

    private void BuildCorruptionOverlay()
    {
        _corruptionRect = new ColorRect
        {
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        _corruptionRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var shader = GD.Load<Shader>(CorruptionShaderPath);
        if (shader != null)
        {
            _corruptionMaterial = new ShaderMaterial { Shader = shader };
            _corruptionMaterial.SetShaderParameter("intensity", 0f);
            _corruptionMaterial.SetShaderParameter("frozen", 0f);
            _corruptionMaterial.SetShaderParameter("flashback", 0f);
            _corruptionRect.Material = _corruptionMaterial;
        }
        else
        {
            Logger.Warning($"GameUI: corruption shader missing at {CorruptionShaderPath}");
        }

        AddChild(_corruptionRect);
    }

    private void BuildGameplayTorchHand()
    {
        if (_blackoutLayer == null)
            return;

        var texture = GD.Load<Texture2D>("res://assets/images/hands/flashlight_flipped.png");
        if (texture == null)
            return;

        _gameplayTorchHand = new TextureRect
        {
            Name = "GameplayFlashlightHand",
            Texture = texture,
            Visible = false,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0.96f),
        };
        _gameplayTorchHand.AnchorLeft = 1f;
        _gameplayTorchHand.AnchorRight = 1f;
        _gameplayTorchHand.AnchorTop = 1f;
        _gameplayTorchHand.AnchorBottom = 1f;
        _gameplayTorchHand.OffsetLeft = -320f;
        _gameplayTorchHand.OffsetRight = 0f;
        _gameplayTorchHand.OffsetTop = -320f * texture.GetHeight() / Mathf.Max(texture.GetWidth(), 1f);
        _gameplayTorchHand.OffsetBottom = 0f;
        _gameplayTorchLensIndicator = new TextureRect
        {
            Name = "FlashlightLensOnGlow",
            Texture = GD.Load<Texture2D>("res://assets/images/hands/flashlight_lens_lit.png"),
            Visible = false,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _gameplayTorchLensIndicator.AnchorLeft = 1f;
        _gameplayTorchLensIndicator.AnchorRight = 1f;
        _gameplayTorchLensIndicator.AnchorTop = 1f;
        _gameplayTorchLensIndicator.AnchorBottom = 1f;
        // Keep the lit lens as a sibling, not a child, so the hand's
        // beam-based dimming cannot wash out the on-state indicator.
        // Layer 1 puts both over the room's darkness, below the speech
        // bubble (2) and the HUD proper (90).
        _blackoutLayer.AddChild(_gameplayTorchHand);
        _blackoutLayer.AddChild(_gameplayTorchLensIndicator);
    }

    private void UpdateGameplayFlashlightHand(float delta)
    {
        if (_gameplayTorchHand == null)
            return;

        var gs = GameState.Instance;
        string path = SceneManager.CurrentScenePath ?? string.Empty;
        int slash = path.LastIndexOf('/');
        string sceneFile = slash >= 0 ? path.Substring(slash + 1) : path;
        bool blackoutRoom = sceneFile is "room_1.tscn" or "room_2.tscn" or "room_3.tscn"
            or "room_4.tscn" or "room_5.tscn" or "journey_to_room_2.tscn"
            or "journey_to_room_3.tscn" or "journey_to_room_4.tscn";
        bool isDark = (blackoutRoom && (gs?.HasFlag("blackout_active") == true
                || gs?.HasFlag("blackout_flickering") == true))
            || (sceneFile is "basement.tscn" or "vent_crawl.tscn");
        bool show = _context == UiContext.Game
            && gs?.HasFlag("item_flashlight") == true
            && isDark
            && !SceneManager.IsChanging
            && !AnyPanelOpen();
        bool beamCanLightHand = gs != null && gs.HasFlag("item_flashlight") && gs.FlashlightLightVisible &&
            (!gs.HasFlag("house_flashlight_off") || (gs.DevToolsEnabled && gs.DevFreeFlashlight)) &&
            !(blackoutRoom && gs.HasFlag("blackout_flickering"));

        float handScale = gs != null && gs.DevToolsEnabled ? gs.DevFlashlightHandScale : 1f;
        float width = 320f * handScale;
        float height = width * _gameplayTorchHand.Texture.GetHeight()
            / Mathf.Max(_gameplayTorchHand.Texture.GetWidth(), 1f);
        bool walking = show && !GetTree().Paused && !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
            (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.A) ||
             Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.D) ||
             Input.IsPhysicalKeyPressed(Key.Up) || Input.IsPhysicalKeyPressed(Key.Left) ||
             Input.IsPhysicalKeyPressed(Key.Down) || Input.IsPhysicalKeyPressed(Key.Right));
        bool reducedMotion = Settings.ReduceMotionOrDefault();
        // Keep the first-person hand's footfall gentle; the vent crawl is
        // slower still than Mara's ordinary house walk.
        float stepSeconds = sceneFile == "vent_crawl.tscn" ? 2.1f : 1.85f;
        if (walking && !reducedMotion)
            _torchHandWalkTime += delta * Mathf.Tau / stepSeconds;

        Vector2 bob = walking && !reducedMotion
            ? new Vector2(Mathf.Sin(_torchHandWalkTime) * 3.5f, 0f)
            : Vector2.Zero;
        Vector2 viewSize = GetViewport().GetVisibleRect().Size;
        Vector2 mouse = GetViewport().GetMousePosition();
        Vector2 aimSway = Vector2.Zero;
        if (show && viewSize.X > 0f && viewSize.Y > 0f)
        {
            float aimX = Mathf.Clamp((mouse.X / viewSize.X - 0.5f) * 2f, -1f, 1f);
            float aimY = Mathf.Clamp((mouse.Y / viewSize.Y - 0.5f) * 2f, -1f, 1f);
            aimSway = new Vector2(aimX * 18f, aimY * 10f);
        }
        Vector2 targetSway = reducedMotion ? aimSway : bob + aimSway;
        targetSway.X = Mathf.Clamp(targetSway.X, -18f, 18f);
        targetSway.Y = Mathf.Clamp(targetSway.Y, -10f, 10f);
        float swayWeight = 1f - Mathf.Exp(-Mathf.Max(delta, 0f) * 10f);
        _torchHandSway = _torchHandSway.Lerp(targetSway, swayWeight);

        const float rightInset = 24f;
        const float bottomInset = 12f;
        _gameplayTorchHand.OffsetLeft = -width - rightInset + _torchHandSway.X;
        _gameplayTorchHand.OffsetRight = -rightInset + _torchHandSway.X;
        _gameplayTorchHand.OffsetTop = -height - bottomInset + _torchHandSway.Y;
        _gameplayTorchHand.OffsetBottom = -bottomInset + _torchHandSway.Y;
        if (_gameplayTorchLensIndicator != null)
        {
            // This overlay uses the same full hand texture coordinates, but
            // contains only its warm, brightened glass pixels. Copying the
            // hand's rect keeps the lens locked exactly to the flashlight.
            _gameplayTorchLensIndicator.OffsetLeft = _gameplayTorchHand.OffsetLeft;
            _gameplayTorchLensIndicator.OffsetRight = _gameplayTorchHand.OffsetRight;
            _gameplayTorchLensIndicator.OffsetTop = _gameplayTorchHand.OffsetTop;
            _gameplayTorchLensIndicator.OffsetBottom = _gameplayTorchHand.OffsetBottom;
            _gameplayTorchLensIndicator.Visible = show && beamCanLightHand;
        }

        Node activeRoom = SceneManager.Instance?.CurrentScene;
        Vector2 beamCenter = _blackoutOverlay?.FlashlightBeamPosition ?? mouse;
        float beamRadius = _blackoutOverlay?.FlashlightBeamRadius ??
            (gs?.HasFlag("basement_battery_taken") == true ? 198f : 152f);
        if (activeRoom is Basement basement)
        {
            beamCenter = basement.FlashlightBeamPosition;
            beamRadius = basement.FlashlightBeamRadius;
        }
        else if (activeRoom is VentCrawl vent)
        {
            beamCenter = vent.FlashlightBeamPosition;
            beamRadius = vent.FlashlightBeamRadius;
        }
        Vector2 lightPoint = new(
            viewSize.X - width * 0.34f + _torchHandSway.X,
            viewSize.Y - height * 0.25f + _torchHandSway.Y);
        float distance = beamCenter.DistanceTo(lightPoint);
        float beamFalloff = 1f - Mathf.Clamp(
            (distance - beamRadius * 0.35f) / Mathf.Max(beamRadius * 0.65f, 1f), 0f, 1f);
        float lightLevel = beamCanLightHand
            ? Mathf.Lerp(0.16f, 1f, beamFalloff)
            : 0.16f;
        // No added amber glow: only the aimed circle lifts the hand out
        // of shadow, in neutral light with a dim silhouette outside it.
        _gameplayTorchHand.Modulate = new Color(lightLevel, lightLevel, lightLevel, 0.96f);
        _gameplayTorchHand.Visible = show;
    }

    private void BuildHud()
    {
        _hud = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _hud.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_hud);
        BuildGameplayTorchHand();

        // Tab briefly marks one room-authored interactive. The status
        // chip, Bag, and Memory tab are persistent gameplay HUD elements.
        _topHud = new Control
        {
            Name = "TopHud",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0f),
        };
        _topHud.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(_topHud);

        // Objective (top-left, parchment-dark chip — translucent over the room).
        _objectivePanel = MakeHudPanel();
        var objectivePanel = _objectivePanel;
        objectivePanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        objectivePanel.OffsetLeft = 16;
        objectivePanel.OffsetTop = 14;
        objectivePanel.OffsetRight = 560;
        objectivePanel.OffsetBottom = 74;
        objectivePanel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _objectiveLabel = MakeLabel("", 21);
        _objectiveLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        objectivePanel.AddChild(_objectiveLabel);
        _topHud.AddChild(objectivePanel);

        // Integrity + clarity (top-right) — translucent over the room.
        _statusPanel = MakeHudPanel();
        var statusPanel = _statusPanel;
        statusPanel.AnchorLeft = 1;
        statusPanel.AnchorRight = 1;
        statusPanel.OffsetLeft = -316;
        statusPanel.OffsetRight = -16;
        statusPanel.OffsetTop = 14;
        statusPanel.OffsetBottom = 168;
        statusPanel.MouseFilter = Control.MouseFilterEnum.Ignore;

        var statusBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        statusBox.AddThemeConstantOverride("separation", 5);
        _integrityLabel = MakeLabel("MEMORY — INTACT", 21);
        statusBox.AddChild(_integrityLabel);

        _integrityBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Value = 1,
            CustomMinimumSize = new Vector2(236, 7),
            ShowPercentage = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var barBg = new StyleBoxFlat { BgColor = new Color(0.25f, 0.22f, 0.18f, 0.8f) };
        var barFill = new StyleBoxFlat { BgColor = new Color(0.82f, 0.71f, 0.5f, 0.95f) };
        _integrityBar.AddThemeStyleboxOverride("background", barBg);
        _integrityBar.AddThemeStyleboxOverride("fill", barFill);
        statusBox.AddChild(_integrityBar);

        var clarityRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        clarityRow.AddThemeConstantOverride("separation", 8);
        clarityRow.AddChild(MakeLabel("Clarity", 19));
        _clarityPips = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _clarityPips.AddThemeConstantOverride("separation", 5);
        for (int i = 0; i < Globals.MaxClarity; i++)
        {
            _clarityPips.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(13, 13),
                Color = new Color(0.95f, 0.87f, 0.65f, 0.95f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }
        clarityRow.AddChild(_clarityPips);
        statusBox.AddChild(clarityRow);

        _shardLabel = MakeLabel("", 19);
        statusBox.AddChild(_shardLabel);

        _flashlightBatteryLabel = MakeLabel("", 16);
        _flashlightBatteryLabel.Visible = false;
        statusBox.AddChild(_flashlightBatteryLabel);
        _flashlightBatteryBars = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(190, 14),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _flashlightBatteryBars.AddThemeConstantOverride("separation", 4);
        for (int i = 0; i < 8; i++)
        {
            _flashlightBatteryBars.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(19, 11),
                Color = new Color(0.73f, 0.79f, 0.55f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }
        statusBox.AddChild(_flashlightBatteryBars);
        statusPanel.AddChild(statusBox);
        _hud.AddChild(statusPanel);

        // Toast (top-centre, under nothing else — dialogue owns the bottom).
        // Toast text floats over bright rooms; sit it on a dark chip so hints
        // stay readable against morning light.
        _toastPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        var toastChip = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.88f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.3f),
        };
        toastChip.SetBorderWidthAll(1);
        toastChip.SetCornerRadiusAll(4);
        _toastPanel.AddThemeStyleboxOverride("panel", toastChip);
        _toastPanel.AnchorLeft = 0.5f;
        _toastPanel.AnchorRight = 0.5f;
        _toastPanel.OffsetLeft = -440;
        _toastPanel.OffsetRight = 440;
        _toastPanel.OffsetTop = 138;
        _toastPanel.OffsetBottom = 206;
        _hud.AddChild(_toastPanel);

        _toastLabel = MakeLabel("", 23, new Color(0.96f, 0.9f, 0.78f, 0.95f));
        _toastLabel.AnchorLeft = 0.5f;
        _toastLabel.AnchorRight = 0.5f;
        _toastLabel.OffsetLeft = -420;
        _toastLabel.OffsetRight = 420;
        _toastLabel.OffsetTop = 148;
        _toastLabel.OffsetBottom = 196;
        _toastLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _toastLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _toastLabel.Visible = false;
        _toastLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _hud.AddChild(_toastLabel);

        // Controls reminder (bottom-left). Bare pale text washed out against
        // the bright rooms, so it sits on a slim dark chip like the toasts.
        var controlsChip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var controlsStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.9f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.3f),
        };
        controlsStyle.SetBorderWidthAll(1);
        controlsStyle.SetCornerRadiusAll(4);
        controlsStyle.ContentMarginLeft = 12;
        controlsStyle.ContentMarginRight = 12;
        controlsStyle.ContentMarginTop = 5;
        controlsStyle.ContentMarginBottom = 5;
        controlsChip.AddThemeStyleboxOverride("panel", controlsStyle);
        controlsChip.AnchorTop = 1;
        controlsChip.AnchorBottom = 1;
        controlsChip.OffsetLeft = 12;
        // Wide enough for the whole line of keys (including Tab's new
        // HUD peek; the panel takes its own minimum, so clear it comfortably).
        controlsChip.OffsetRight = 1004;
        controlsChip.OffsetTop = -40;
        controlsChip.OffsetBottom = -8;
        _controlsLabel = MakeLabel("Tab — room target      C — clarity      E/G/T/R — memory verbs      F — use      H — hint      B — bag      J — journal      Q — back      Esc — pause",
            16, new Color(0.93f, 0.89f, 0.82f, 0.92f));
        _controlsLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        controlsChip.AddChild(_controlsLabel);
        _hud.AddChild(controlsChip);
        _controlsChip = controlsChip;
    }

    private void BuildPausePanel()
    {
        _pausePanel = new Control { Visible = false };
        _pausePanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _pausePanel.AddChild(DimBackdrop());

        var center = new CenterContainer { Name = "Center" };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _pausePanel.AddChild(center);

        var panel = MakePanel();
        panel.Name = "Panel";
        panel.CustomMinimumSize = new Vector2(380, 0);
        center.AddChild(panel);

        var vbox = new VBoxContainer { Name = "VBox" };
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var title = MakeLabel("The house holds its breath.", 30);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);
        vbox.AddChild(new HSeparator());

        var resume = MakeButton("Resume");
        resume.Name = "ResumeButton";
        resume.Pressed += ResumeGame;
        vbox.AddChild(resume);

        var journal = MakeButton("Memory Journal");
        journal.Pressed += () => OpenJournal(fromPause: true);
        vbox.AddChild(journal);

        var bag = MakeButton("Bag / Inventory");
        bag.Pressed += () => OpenBag(fromPause: true);
        vbox.AddChild(bag);

        var hudTour = MakeButton("HUD Tour");
        hudTour.Pressed += StartHudTourFromPause;
        vbox.AddChild(hudTour);

        var settings = MakeButton("Settings");
        settings.Pressed += OnSettingsButtonPressed;
        vbox.AddChild(settings);

        _devPauseButton = MakeButton("Dev Locations");
        _devPauseButton.Visible = false;
        _devPauseButton.Pressed += () => OpenDeveloperPanel(fromPause: true);
        vbox.AddChild(_devPauseButton);

        _pauseSaveButton = MakeButton("Preserve Memory (Save)");
        _pauseSaveButton.Pressed += () =>
        {
            if (GameState.Instance?.DeveloperModeActive == true)
            {
                ShowToast("DEV MODE: this throwaway test session is not saved.");
                return;
            }
            GameState.Instance?.SaveGame("manual");
            ShowToast("Memory preserved.");
        };
        vbox.AddChild(_pauseSaveButton);

        var quit = MakeButton("Leave to Main Menu");
        quit.Pressed += QuitToMenu;
        vbox.AddChild(quit);

        AddChild(_pausePanel);
    }

    private void BuildSettingsPanel()
    {
        _settingsPanel = new Control { Visible = false };
        _settingsPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _settingsPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _settingsPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(540, 0);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 9);
        panel.AddChild(vbox);

        // The title is a real Settings button as well as the
        // heading: it lets the five-press developer shortcut be
        // entered consecutively after the panel is already open.
        var title = MakeButton("Settings", 32);
        title.FocusMode = Control.FocusModeEnum.None;
        title.TooltipText = "Settings";
        title.Pressed += OnSettingsButtonPressed;
        vbox.AddChild(title);
        vbox.AddChild(new HSeparator());

        AddVolumeSlider(vbox, "Master", () => Settings.Instance.MasterVolume, v => Settings.Instance.MasterVolume = v);
        AddVolumeSlider(vbox, "Music", () => Settings.Instance.MusicVolume, v => Settings.Instance.MusicVolume = v);
        AddVolumeSlider(vbox, "Sounds", () => Settings.Instance.SfxVolume, v => Settings.Instance.SfxVolume = v);
        AddVolumeSlider(vbox, "Ambience", () => Settings.Instance.AmbienceVolume, v => Settings.Instance.AmbienceVolume = v);

        vbox.AddChild(new HSeparator());

        AddSliderRow(vbox, "Text speed", 0, 160, 5,
            () => Settings.Instance.TextSpeedCps,
            v => Settings.Instance.TextSpeedCps = v,
            v => v <= 0 ? "instant" : $"{(int)v} chars/s");
        AddToggle(vbox, "Auto-advance dialogue",
            () => Settings.Instance.AutoAdvanceDialogue,
            v => Settings.Instance.AutoAdvanceDialogue = v);

        vbox.AddChild(new HSeparator());

        AddToggle(vbox, "Fullscreen (keep game resolution)",
            () => Settings.Instance.Fullscreen,
            v => Settings.Instance.Fullscreen = v);
        AddToggle(vbox, "Reduce motion / flashing",
            () => Settings.Instance.ReduceMotion,
            v => Settings.Instance.ReduceMotion = v);
        AddSliderRow(vbox, "Corruption effects", 0, 1, 0.05,
            () => Settings.Instance.CorruptionIntensity,
            v => Settings.Instance.CorruptionIntensity = v,
            v => $"{(int)(v * 100)}%");
        vbox.AddChild(new HSeparator());
        var close = MakeButton("Done");
        close.Pressed += () => CloseSettings(backToPause: _openedSettingsFromPause);
        vbox.AddChild(close);

        AddChild(_settingsPanel);
    }

    private void BuildDeveloperPanel()
    {
        _devPanel = new Control { Visible = false, Name = "DeveloperPanel" };
        _devPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _devPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _devPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(1020, 600);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 9);
        panel.AddChild(vbox);

        // Everything above the footer scrolls, so the tools can be
        // added without pushing the Close and Exit buttons off the
        // bottom of the screen.
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        vbox.AddChild(scroll);

        var inner = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        inner.AddThemeConstantOverride("separation", 9);
        scroll.AddChild(inner);

        var title = MakeLabel("DEV MODE — LOCATIONS", 32, new Color(1f, 0.84f, 0.5f, 0.98f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        inner.AddChild(title);

        _devStatusLabel = MakeLabel("", 18, new Color(0.9f, 0.85f, 0.7f, 0.95f));
        _devStatusLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _devStatusLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _devStatusLabel.CustomMinimumSize = new Vector2(0, 52);
        inner.AddChild(_devStatusLabel);

        // The developer tools: one master switch and the tools it
        // turns on. They are ordinary run state on the GameState
        // autoload, so a place being tested on its own can use them
        // without the whole throwaway session.
        inner.AddChild(new HSeparator());
        var toolsTitle = MakeLabel("DEV TOOLS", 21, new Color(0.72f, 0.88f, 0.7f, 0.95f));
        toolsTitle.HorizontalAlignment = HorizontalAlignment.Center;
        inner.AddChild(toolsTitle);

        var toolsRow = new HBoxContainer();
        toolsRow.AddThemeConstantOverride("separation", 18);
        inner.AddChild(toolsRow);

        var toolsLeft = new VBoxContainer();
        toolsLeft.AddThemeConstantOverride("separation", 2);
        toolsRow.AddChild(toolsLeft);
        var toolsRight = new VBoxContainer();
        toolsRight.AddThemeConstantOverride("separation", 2);
        toolsRow.AddChild(toolsRight);

        AddDevToggle(toolsLeft, "Dev tools", () => GameState.Instance?.DevToolsEnabled ?? false,
            v => GameState.Instance?.SetDevToolsEnabled(v), isMaster: true);
        AddDevToggle(toolsLeft, "Coordinates", () => GameState.Instance?.DevShowCoordinates ?? false,
            v => GameState.Instance?.SetDevShowCoordinates(v));
        var copyCoordinates = MakeButton("Copy coordinates", 18);
        copyCoordinates.CustomMinimumSize = new Vector2(190, 36);
        copyCoordinates.FocusMode = Control.FocusModeEnum.None;
        copyCoordinates.TooltipText = "Copy Mara's maze coordinates and heading; also copies the free-camera position when it is detached.";
        copyCoordinates.Pressed += CopyMazeCoordinatesToClipboard;
        toolsLeft.AddChild(copyCoordinates);
        AddDevToggle(toolsLeft, "Free roam (walk through hedges)", () => GameState.Instance?.DevNoClip ?? false,
            v => GameState.Instance?.SetDevNoClip(v));
        AddDevToggle(toolsLeft, "Infinite lockpicks", () => GameState.Instance?.DevInfiniteLockpicks ?? false,
            v => GameState.Instance?.SetDevInfiniteLockpicks(v));
        AddDevToggle(toolsLeft, "Camera follows the mouse", () => GameState.Instance?.DevMouseCamera ?? false,
            v => GameState.Instance?.SetDevMouseCamera(v));
        AddDevToggle(toolsRight, "Free camera", () => GameState.Instance?.DevFreeCamera ?? false,
            v => GameState.Instance?.SetDevFreeCamera(v));
        AddDevToggle(toolsRight, "Light circle follows the mouse", () => GameState.Instance?.DevMouseLight ?? false,
            v => GameState.Instance?.SetDevMouseLight(v));
        AddDevToggle(toolsRight, "Flashlight always on", () => GameState.Instance?.DevFreeFlashlight ?? false,
            v => GameState.Instance?.SetDevFreeFlashlight(v));
        AddDevToggle(toolsRight, "Infinite flashlight battery", () => GameState.Instance?.DevInfiniteFlashlightBattery ?? false,
            v => GameState.Instance?.SetDevInfiniteFlashlightBattery(v));
        AddDevToggle(toolsRight, "Map overlay", () => GameState.Instance?.DevShowMap ?? false,
            v => GameState.Instance?.SetDevShowMap(v));
        AddDevToggle(toolsRight, "Hide gameplay UI", () => GameState.Instance?.DevHideHud ?? false,
            v => GameState.Instance?.SetDevHideHud(v));

        AddDevSlider(toolsLeft, "Light circle size", 0.5, 3, 0.1,
            () => GameState.Instance?.DevFlashlightScale ?? 1f,
            v => GameState.Instance?.SetDevFlashlightScale((float)v),
            v => $"{v:0.0}×");
        AddDevSlider(toolsLeft, "Dev mouse sensitivity", 0.25, 3, 0.05,
            () => GameState.Instance?.DevMouseSensitivity ?? 0.25f,
            v => GameState.Instance?.SetDevMouseSensitivity((float)v),
            v => $"{v:0.00}×");
        AddDevSlider(toolsLeft, "Flashlight hand size", 0.55, 2.2, 0.05,
            () => GameState.Instance?.DevFlashlightHandScale ?? 1f,
            v => GameState.Instance?.SetDevFlashlightHandScale((float)v),
            v => $"{v:0.00}×");

        inner.AddChild(new HSeparator());

        var grid = new GridContainer
        {
            Columns = 3,
            CustomMinimumSize = new Vector2(900, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 6);
        inner.AddChild(grid);

        foreach (var location in DeveloperLocations)
        {
            string label = location.Label;
            string path = location.Path;
            var button = MakeButton(label, 19);
            button.CustomMinimumSize = new Vector2(292, 42);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.FocusMode = Control.FocusModeEnum.None;
            button.TooltipText = path;
            button.Pressed += () => TeleportToDeveloperLocation(label, path);
            grid.AddChild(button);
        }

        vbox.AddChild(new HSeparator());

        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(footer);

        var normalSettings = MakeButton("Normal Settings", 20);
        normalSettings.FocusMode = Control.FocusModeEnum.None;
        normalSettings.Pressed += () =>
        {
            bool backToPause = _context == UiContext.Game;
            _devPanel.Visible = false;
            OpenSettings();
            _openedSettingsFromPause = backToPause;
        };
        footer.AddChild(normalSettings);

        var close = MakeButton("Close", 20);
        close.FocusMode = Control.FocusModeEnum.None;
        close.Pressed += () => CloseDeveloperPanel(backToPause: _context == UiContext.Game);
        footer.AddChild(close);

        var exit = MakeButton("Exit Dev Mode — Restore Save", 20);
        exit.FocusMode = Control.FocusModeEnum.None;
        exit.AddThemeColorOverride("font_color", new Color(1f, 0.72f, 0.62f));
        exit.Pressed += ExitDeveloperMode;
        footer.AddChild(exit);

        AddChild(_devPanel);
    }

    /// <summary>One of the developer tools: a switch that reads and
    /// writes a piece of developer state on the GameState
    /// autoload.</summary>
    private void AddDevToggle(Container parent, string label, Func<bool> get,
        Action<bool> set, bool isMaster = false)
    {
        var check = new CheckBox { Text = "  " + label };
        MakeTickVisible(check);
        if (_font != null)
            check.AddThemeFontOverride("font", _font);
        check.AddThemeFontSizeOverride("font_size", 19);
        check.AddThemeColorOverride("font_color", new Color(0.86f, 0.9f, 0.8f));
        check.ButtonPressed = get();
        check.Toggled += v =>
        {
            set(v);
            AudioManager.Play(Sfx.UiClick, -8f);
            RefreshDevToolToggles();
        };
        _devToolToggles.Add((check, get, isMaster));
        parent.AddChild(check);
    }

    /// <summary>One of the developer tools, on a slider: a number the
    /// place being tested can read.</summary>
    private void AddDevSlider(Container parent, string label, double min, double max, double step,
        Func<float> get, Action<float> set, Func<double, string> format)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);

        var l = MakeLabel(label, 19);
        l.CustomMinimumSize = new Vector2(200, 0);
        row.AddChild(l);

        var slider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        slider.CustomMinimumSize = new Vector2(150, 0);
        var valueLabel = MakeLabel("", 18);
        valueLabel.CustomMinimumSize = new Vector2(60, 0);

        slider.Value = get();
        valueLabel.Text = format(slider.Value);

        slider.ValueChanged += v =>
        {
            set((float)v);
            valueLabel.Text = format(v);
        };
        row.AddChild(slider);
        row.AddChild(valueLabel);
    }

    /// <summary>Keep the developer-tool switches in step with the
    /// state they drive, and grey the tools out while the master
    /// switch is off.</summary>
    private void RefreshDevToolToggles()
    {
        bool master = GameState.Instance?.DevToolsEnabled ?? false;
        foreach (var (box, get, isMaster) in _devToolToggles)
        {
            box.SetPressedNoSignal(get());
            box.Disabled = !isMaster && !master;
            box.Modulate = box.Disabled
                ? new Color(1f, 1f, 1f, 0.45f)
                : new Color(1f, 1f, 1f, 1f);
        }
    }

    private void AddVolumeSlider(Container parent, string label, Func<float> get, Action<float> set)
    {
        AddSliderRow(parent, label, 0, 1, 0.01, get, set, v => $"{(int)(v * 100)}%");
    }

    private void AddSliderRow(Container parent, string label, double min, double max, double step,
        Func<float> get, Action<float> set, Func<double, string> format)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        parent.AddChild(row);

        var l = MakeLabel(label, 21);
        l.CustomMinimumSize = new Vector2(190, 0);
        row.AddChild(l);

        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        slider.CustomMinimumSize = new Vector2(200, 0);
        var valueLabel = MakeLabel("", 19);
        valueLabel.CustomMinimumSize = new Vector2(90, 0);

        slider.ValueChanged += v =>
        {
            if (Settings.Instance == null)
                return;
            set((float)v);
            slider.SetMeta("refresh", v);
            valueLabel.Text = format(v);
            Settings.Instance.NotifyChanged();
        };

        if (Settings.Instance != null)
        {
            slider.Value = get();
            slider.SetMeta("refresh", (double)get());
            valueLabel.Text = format(slider.Value);
        }

        row.AddChild(slider);
        row.AddChild(valueLabel);
        _settingsRefreshers.Add((slider, null));
    }

    private static Texture2D _boxEmpty;
    private static Texture2D _boxTicked;

    /// <summary>The engine's own tick box is dark grey: on these dark panels
    /// nobody could see it, ticked or not.</summary>
    private static void MakeTickVisible(CheckBox check)
    {
        static Texture2D Box(bool ticked)
        {
            var gold = new Color(0.86f, 0.72f, 0.46f);
            var image = Image.CreateEmpty(20, 20, false, Image.Format.Rgba8);
            image.FillRect(new Rect2I(0, 0, 20, 20), gold);
            image.FillRect(new Rect2I(2, 2, 16, 16), new Color(0.09f, 0.075f, 0.065f));
            if (ticked)
                image.FillRect(new Rect2I(5, 5, 10, 10), new Color(1f, 0.88f, 0.58f));
            return ImageTexture.CreateFromImage(image);
        }

        check.AddThemeIconOverride("unchecked", _boxEmpty ??= Box(false));
        check.AddThemeIconOverride("checked", _boxTicked ??= Box(true));
    }

    private void AddToggle(Container parent, string label, Func<bool> get, Action<bool> set)
    {
        var check = new CheckBox { Text = "  " + label };
        MakeTickVisible(check);
        if (_font != null)
            check.AddThemeFontOverride("font", _font);
        check.AddThemeFontSizeOverride("font_size", 21);
        check.AddThemeColorOverride("font_color", new Color(0.93f, 0.89f, 0.82f));

        if (Settings.Instance != null)
            check.ButtonPressed = get();

        check.Toggled += v =>
        {
            if (Settings.Instance == null)
                return;
            set(v);
            Settings.Instance.NotifyChanged();
            AudioManager.Play(Sfx.UiClick, -8f);
        };
        parent.AddChild(check);
    }

    private void BuildJournalPanel()
    {
        _journalPanel = new Control { Visible = false };
        _journalPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _journalPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _journalPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(880, 520);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vbox);

        var title = MakeLabel("Memory Journal", 34);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(title);

        _journalStats = MakeLabel("", 18, new Color(0.8f, 0.75f, 0.68f, 0.85f));
        _journalStats.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_journalStats);
        vbox.AddChild(new HSeparator());

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 8);
        var fragTab = MakeButton("Fragments", 22);
        fragTab.Pressed += () => { _journalTab = 0; RefreshJournal(); };
        var echoTab = MakeButton("Echoes (recent words)", 22);
        echoTab.Pressed += () => { _journalTab = 1; RefreshJournal(); };
        var notesTab = MakeButton("Notes & Clues", 22);
        notesTab.Pressed += () => { _journalTab = 2; RefreshJournal(); };
        tabs.AddChild(fragTab);
        tabs.AddChild(echoTab);
        tabs.AddChild(notesTab);
        vbox.AddChild(tabs);

        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 16);
        split.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        vbox.AddChild(split);

        // Thirty-odd clues by the end: the list scrolls, the book stays put.
        var listScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(318, 300),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        split.AddChild(listScroll);
        _journalList = new VBoxContainer { CustomMinimumSize = new Vector2(296, 0) };
        _journalList.AddThemeConstantOverride("separation", 6);
        listScroll.AddChild(_journalList);

        var rightCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 8);
        split.AddChild(rightCol);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        rightCol.AddChild(scroll);

        _journalBody = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        if (_font != null)
        {
            _journalBody.AddThemeFontOverride("normal_font", _font);
            _journalBody.AddThemeFontOverride("bold_font", _font);
            _journalBody.AddThemeFontOverride("italics_font", _font);
        }
        _journalBody.AddThemeFontSizeOverride("normal_font_size", 21);
        _journalBody.AddThemeColorOverride("default_color", new Color(0.93f, 0.89f, 0.82f));
        scroll.AddChild(_journalBody);

        // The player's own notes page (Notes & Clues tab only).
        _notesBox = new VBoxContainer { Visible = false };
        _notesBox.AddThemeConstantOverride("separation", 6);
        _notesBox.AddChild(new HSeparator());
        _notesBox.AddChild(MakeLabel("Your notes — kept with this memory", 18, new Color(0.85f, 0.8f, 0.7f, 0.85f)));
        _notesEdit = new TextEdit
        {
            CustomMinimumSize = new Vector2(0, 110),
            PlaceholderText = "Write what you want to remember — numbers, names, suspicions…",
            WrapMode = TextEdit.LineWrappingMode.Boundary,
        };
        if (_font != null)
            _notesEdit.AddThemeFontOverride("font", _font);
        _notesEdit.AddThemeFontSizeOverride("font_size", 20);
        _notesEdit.AddThemeColorOverride("font_color", new Color(0.95f, 0.91f, 0.83f));
        _notesEdit.AddThemeColorOverride("font_placeholder_color", new Color(0.75f, 0.7f, 0.62f, 0.6f));
        var notesBg = new StyleBoxFlat
        {
            BgColor = new Color(0.1f, 0.09f, 0.075f, 0.85f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.35f),
        };
        notesBg.SetBorderWidthAll(1);
        notesBg.SetCornerRadiusAll(4);
        notesBg.SetContentMarginAll(10);
        _notesEdit.AddThemeStyleboxOverride("normal", notesBg);
        _notesEdit.AddThemeStyleboxOverride("focus", notesBg);
        _notesEdit.TextChanged += () => _notesDirty = true;
        _notesBox.AddChild(_notesEdit);
        rightCol.AddChild(_notesBox);

        vbox.AddChild(new HSeparator());
        var close = MakeButton("Close the journal");
        close.Pressed += () =>
        {
            bool back = _openedJournalFromPause;
            CloseJournal(backToPause: back);
            if (back)
            {
                _pausePanel.Visible = true;
                _openedJournalFromPause = false;
            }
        };
        vbox.AddChild(close);

        AddChild(_journalPanel);
    }

    // ================================================================ tutorial

    private static readonly (string Title, string Body, string Visual)[] TutorialPages =
    [
        ("The House",
         "Mara's childhood home, as she remembers it — which is not the same as how it was.\n\nFace everything a room is holding, and its locked place opens.",
         "house"),
        ("Look Deeper — Gently",
         "Looking again looks deeper, and deeper looks fray the memory. If the MEMORY meter ever empties, the memory shatters — that is an ending, the hollow one.",
         "meter"),
        ("Clarity",
         "Clarity shows a thing as it truly is, and steadies the memory a little. Spend the LAST charge in an unfinished room and the house starts taking it back: fifteen seconds, in red.\n\nIn a room you nearly know, you may instead Remember it all: spend everything, and everything left shows itself.",
         "clarity"),
        ("Memory Verbs",
         "Four ways of remembering, learned one fragment at a time and written down in Mara's Journal when they wake. Their grammar never changes: choose the verb, then touch the memory.",
         "verbs"),
        ("Finding Things",
         "The house notices being noticed. If you are stuck, it would rather nudge than tell — and finished rooms behind you go quiet, so the way forward is the Return button.",
         "finding"),
        ("What You Are Doing Here",
         "Recover the six fragments of what actually happened, and return them in the last room. Nothing there is labelled.\n\nSome of what the house shows you is a kindness. Your work is to tell the difference.",
         "fragments"),
    ];

    private Control _tutorialPanel;
    private Label _tutorialTitle;
    private HBoxContainer _tutorialVisual;
    private Label _tutorialBody;
    private Label _tutorialPageLabel;
    private Button _tutorialNextButton;
    private Button _tutorialPrevButton;
    private int _tutorialIndex;
    private bool _tutorialFromPause;
    private bool _tutorialFromPrologueAuto;
    private bool _tutorialAutoShown;

    private void BuildTutorialPanel()
    {
        _tutorialPanel = new Control { Visible = false };
        _tutorialPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _tutorialPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _tutorialPanel.AddChild(center);

        var panel = MakePanel();
        panel.CustomMinimumSize = new Vector2(760, 0);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(vbox);

        _tutorialTitle = MakeLabel("", 32);
        _tutorialTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_tutorialTitle);
        vbox.AddChild(new HSeparator());

        // The picture teaches first; the words underneath only caption it.
        _tutorialVisual = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(680, 208),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _tutorialVisual.AddThemeConstantOverride("separation", 16);
        vbox.AddChild(_tutorialVisual);

        _tutorialBody = MakeLabel("", 20);
        _tutorialBody.AutowrapMode = TextServer.AutowrapMode.Word;
        _tutorialBody.CustomMinimumSize = new Vector2(680, 96);
        vbox.AddChild(_tutorialBody);

        _tutorialPageLabel = MakeLabel("", 17, new Color(0.75f, 0.7f, 0.62f, 0.8f));
        _tutorialPageLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_tutorialPageLabel);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        vbox.AddChild(row);

        _tutorialPrevButton = MakeButton("Back", 22);
        _tutorialPrevButton.Pressed += () => ShowTutorialPage(_tutorialIndex - 1);
        row.AddChild(_tutorialPrevButton);

        _tutorialNextButton = MakeButton("Next", 22);
        _tutorialNextButton.Pressed += () =>
        {
            if (_tutorialIndex >= TutorialPages.Length - 1)
                CloseTutorial();
            else
                ShowTutorialPage(_tutorialIndex + 1);
        };
        row.AddChild(_tutorialNextButton);

        var skip = MakeButton("Skip", 22);
        skip.Pressed += CloseTutorial;
        row.AddChild(skip);

        AddChild(_tutorialPanel);
    }

    public void OpenTutorial(bool fromPause = false, bool fromPrologueAuto = false)
    {
        _tutorialFromPause = fromPause;
        _tutorialFromPrologueAuto = fromPrologueAuto;
        if (fromPause)
            _pausePanel.Visible = false;
        else if (_context == UiContext.Game)
            GetTree().Paused = true;

        _tutorialPanel.Visible = true;
        AudioManager.Play(Sfx.PageTurn, -7f);
        ShowTutorialPage(0);
        _tutorialNextButton.GrabFocus();
    }

    private void CloseTutorial()
    {
        bool wasFromPause = _tutorialFromPause;
        _tutorialPanel.Visible = false;
        AudioManager.Play(Sfx.UiBack, -6f);

        if (Settings.Instance != null)
        {
            if (!Settings.Instance.TutorialSeen)
                Settings.Instance.TutorialSeen = true;
            if (_tutorialFromPrologueAuto)
                Settings.Instance.PrologueTutorialSeen = true;
            Settings.Instance.Save();
        }
        _tutorialFromPrologueAuto = false;

        if (_tutorialFromPause)
        {
            _pausePanel.Visible = true;
            _tutorialFromPause = false;
        }
        else if (_context == UiContext.Game)
        {
            GetTree().Paused = false;
        }

        if (!wasFromPause && _context == UiContext.Game)
            TryStartHouseHudTour();
    }

    private void ShowTutorialPage(int index)
    {
        _tutorialIndex = Mathf.Clamp(index, 0, TutorialPages.Length - 1);
        var (title, body, visual) = TutorialPages[_tutorialIndex];
        _tutorialTitle.Text = title;
        _tutorialBody.Text = body;
        BuildTutorialVisual(visual);
        _tutorialPageLabel.Text = $"{_tutorialIndex + 1} / {TutorialPages.Length}";
        _tutorialPrevButton.Disabled = _tutorialIndex == 0;
        _tutorialNextButton.Text = _tutorialIndex == TutorialPages.Length - 1 ? "Begin" : "Next";
    }

    // ------------------------------------------------------- tutorial visuals

    private Control TutorialImage(string path, Vector2 size, bool cover)
    {
        var tex = GD.Load<Texture2D>(path);
        if (tex == null)
            return new ColorRect { CustomMinimumSize = size, Color = new Color(0.1f, 0.09f, 0.07f), MouseFilter = Control.MouseFilterEnum.Ignore };
        return new TextureRect
        {
            Texture = tex,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            CustomMinimumSize = size,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = cover
                ? TextureRect.StretchModeEnum.KeepAspectCovered
                : TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    private Control TutorialChip(string text, Color border, Color? bg = null, int fontSize = 19)
    {
        var chip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var style = new StyleBoxFlat
        {
            BgColor = bg ?? new Color(0.07f, 0.06f, 0.05f, 0.9f),
            BorderColor = border,
        };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(4);
        style.ContentMarginLeft = 12;
        style.ContentMarginRight = 12;
        style.ContentMarginTop = 7;
        style.ContentMarginBottom = 7;
        chip.AddThemeStyleboxOverride("panel", style);
        var label = MakeLabel(text, fontSize);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        chip.AddChild(label);
        return chip;
    }

    private static VBoxContainer TutorialColumn(int separation = 10)
    {
        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", separation);
        return col;
    }

    private void BuildTutorialVisual(string kind)
    {
        if (_tutorialVisual == null)
            return;
        foreach (var child in _tutorialVisual.GetChildren())
        {
            _tutorialVisual.RemoveChild(child);
            child.QueueFree();
        }

        var gold = new Color(0.85f, 0.7f, 0.42f, 0.85f);
        switch (kind)
        {
            case "house":
            {
                _tutorialVisual.AddChild(TutorialImage("res://assets/images/rooms/kitchen.png", new Vector2(400, 205), cover: true));
                var col = TutorialColumn();
                col.AddChild(TutorialChip("CLICK — look closer", gold));
                col.AddChild(TutorialChip("look again — deeper, at a cost", gold));
                col.AddChild(TutorialChip("Tab — circle the room target", gold));
                _tutorialVisual.AddChild(col);
                break;
            }

            case "meter":
            {
                var cracks = new ShatterCrackOverlay
                {
                    CustomMinimumSize = new Vector2(300, 200),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                _tutorialVisual.AddChild(cracks);
                cracks.SetFracture(0.55f);
                var col = TutorialColumn();
                col.AddChild(MakeLabel("MEMORY", 20, new Color(0.85f, 0.79f, 0.67f)));
                col.AddChild(TutorialChip("Intact", new Color(0.82f, 0.71f, 0.5f, 0.9f), new Color(0.3f, 0.25f, 0.14f, 0.9f)));
                col.AddChild(TutorialChip("Strained", new Color(0.8f, 0.62f, 0.38f, 0.9f), new Color(0.32f, 0.2f, 0.1f, 0.9f)));
                col.AddChild(TutorialChip("Fractured", new Color(0.78f, 0.45f, 0.3f, 0.9f), new Color(0.3f, 0.14f, 0.08f, 0.9f)));
                col.AddChild(TutorialChip("Shattered", new Color(0.75f, 0.25f, 0.22f, 0.95f), new Color(0.28f, 0.06f, 0.05f, 0.95f)));
                _tutorialVisual.AddChild(col);
                break;
            }

            case "clarity":
            {
                _tutorialVisual.AddChild(TutorialImage(ClaritySystem.EyeCursorPath, new Vector2(150, 150), cover: false));
                var col = TutorialColumn();
                var pips = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                pips.AddThemeConstantOverride("separation", 6);
                for (int i = 0; i < Globals.MaxClarity; i++)
                {
                    pips.AddChild(new ColorRect
                    {
                        CustomMinimumSize = new Vector2(18, 18),
                        Color = i < Globals.MaxClarity - 1
                            ? new Color(0.95f, 0.87f, 0.65f, 0.95f)
                            : new Color(0.4f, 0.36f, 0.3f, 0.5f),
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    });
                }
                col.AddChild(MakeLabel("C — Clarity, and its charges", 19));
                col.AddChild(pips);
                col.AddChild(TutorialChip("0:15 — spend the last one carelessly",
                    new Color(0.85f, 0.25f, 0.22f, 0.95f), new Color(0.3f, 0.05f, 0.06f, 0.92f)));
                col.AddChild(TutorialChip("\u2726 Remember it all — spend everything, see everything",
                    new Color(1f, 0.82f, 0.45f, 0.9f), new Color(0.2f, 0.14f, 0.05f, 0.92f)));
                _tutorialVisual.AddChild(col);
                break;
            }

            case "verbs":
            {
                var col = TutorialColumn(14);
                var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", 10);
                row.AddChild(TutorialChip("E · Echo\nlisten", gold));
                row.AddChild(TutorialChip("G · Anchor\nhold still", gold));
                row.AddChild(TutorialChip("T · Trace\njoin", gold));
                row.AddChild(TutorialChip("R · Release\ndecide", gold));
                col.AddChild(row);
                var arrow = MakeLabel("choose the verb  \u2192  touch the memory      ·      right-click puts it down", 19,
                    new Color(0.88f, 0.83f, 0.72f, 0.9f));
                arrow.HorizontalAlignment = HorizontalAlignment.Center;
                col.AddChild(arrow);
                _tutorialVisual.AddChild(col);
                break;
            }

            case "finding":
            {
                _tutorialVisual.AddChild(TutorialImage("res://assets/images/ui/bag.png", new Vector2(150, 150), cover: false));
                var col = TutorialColumn();
                col.AddChild(TutorialChip("Tab — room target    ·    H — a nudge", gold));
                col.AddChild(TutorialChip("B — Mara's bag    ·    J — her journal", gold));
                col.AddChild(TutorialChip("Q — step back    ·    Return \u2192 — the new room", gold));
                col.AddChild(TutorialChip("click — dialogue    ·    Esc — pause", gold));
                _tutorialVisual.AddChild(col);
                break;
            }

            default: // "fragments"
            {
                foreach (var path in BagIconPaths)
                    _tutorialVisual.AddChild(TutorialImage(path, new Vector2(96, 120), cover: false));
                break;
            }
        }
    }

    /// <summary>First prologue visit offers the HUD callout tour once;
    /// the same compact tour can be replayed from the pause menu.</summary>
    // ======================================================= memory cutscene

    /// <summary>One still + caption. ImagePath "" = black screen, text only.
    /// The morning Mara wakes into, told with the game's own room art; the
    /// last card states the mission plainly so the objective is never in doubt.
    /// This post-Start introduction is player-paced: each shot remains until
    /// the player clicks, so HoldSeconds only informs the slow zoom here.</summary>
    private static readonly (string ImagePath, string Caption, float HoldSeconds)[] CutsceneShots =
    [
        ("",
         "Mara Voss is thirty-four years old, and she has not truly slept in months.", 4.5f),
        ("res://assets/images/rooms/kitchen.png",
         "So tonight her mind does what it has done since she was twenty-two: it takes her back to Eldfen — to the childhood house, kept exactly as warm as she needs it to be.", 7f),
        ("res://assets/images/rooms/sitting_room.png",
         "Almost exactly. In the true house there was always someone else in the next room. Here, every chair is empty. It has been empty for twelve years.", 6.5f),
        ("res://assets/images/rooms/idas_room.png",
         "Her sister Ida died at fourteen, on an October afternoon when Mara was supposed to come for her at four o'clock — and forgot. That is the sentence this whole house was built to keep Mara from saying.", 8f),
        ("res://assets/images/rooms/hallway.png",
         "Seven rooms. Six fragments of what actually happened. Some of what they show her is memory. Some of it is mercy, arranged nightly by a mind that loves her.", 6.5f),
        ("res://assets/images/rooms/garden.png",
         "You are the part of Mara that still knows the difference. Walk the rooms. Face what each one is holding. Do not let the house be kind at the truth's expense.", 7f),
        ("res://assets/images/closeups/hallway_door.png",
         "Recover the six fragments. Put that day back in its order. And let Mara Voss wake up.", 6f),
    ];

    // =========================================================== recollection

    private void BuildRecollectionPanel()
    {
        _recollectionPanel = new Control { Visible = false };
        _recollectionPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _recollectionPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _recollectionPanel.AddChild(center);

        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.045f, 0.036f, 0.97f),
            BorderColor = new Color(0.78f, 0.65f, 0.43f, 0.78f),
            ShadowColor = new Color(0f, 0f, 0f, 0.55f),
            ShadowSize = 18,
        };
        panelStyle.SetBorderWidthAll(1);
        panelStyle.SetCornerRadiusAll(5);
        panelStyle.ContentMarginLeft = 36;
        panelStyle.ContentMarginRight = 36;
        panelStyle.ContentMarginTop = 28;
        panelStyle.ContentMarginBottom = 28;

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(688, 0) };
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 13);
        panel.AddChild(box);

        box.AddChild(MakeLabel("CLARITY  ·  RECOLLECTION", 17, new Color(0.78f, 0.65f, 0.43f, 0.95f)));
        var title = MakeLabel("This room is almost known to you.", 36, new Color(0.97f, 0.92f, 0.82f));
        box.AddChild(title);

        var rule = new HSeparator();
        var ruleStyle = new StyleBoxLine { Color = new Color(0.78f, 0.65f, 0.43f, 0.45f), Thickness = 1 };
        rule.AddThemeStyleboxOverride("separator", ruleStyle);
        box.AddChild(rule);

        _recollectionBody = MakeLabel(string.Empty, 23, new Color(0.93f, 0.89f, 0.82f, 0.97f));
        _recollectionBody.AutowrapMode = TextServer.AutowrapMode.Word;
        _recollectionBody.CustomMinimumSize = new Vector2(612, 0);
        box.AddChild(_recollectionBody);

        _recollectionHeldLabel = MakeLabel(string.Empty, 19, new Color(0.84f, 0.79f, 0.70f, 0.95f));
        box.AddChild(_recollectionHeldLabel);
        _recollectionBeforePips = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _recollectionBeforePips.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < Globals.MaxClarity; i++)
        {
            _recollectionBeforePips.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(17, 13),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }
        box.AddChild(_recollectionBeforePips);

        _recollectionNextLabel = MakeLabel(string.Empty, 19, new Color(0.74f, 0.86f, 1f, 0.95f));
        box.AddChild(_recollectionNextLabel);
        _recollectionAfterPips = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _recollectionAfterPips.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < Globals.MaxClarity; i++)
        {
            _recollectionAfterPips.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(17, 13),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
        }
        box.AddChild(_recollectionAfterPips);

        _recollectionCost = MakeLabel(string.Empty, 21, new Color(0.74f, 0.86f, 1f, 0.96f));
        _recollectionCost.AutowrapMode = TextServer.AutowrapMode.Word;
        box.AddChild(_recollectionCost);

        var choices = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        choices.AddThemeConstantOverride("separation", 18);
        _recollectionConfirmButton = MakeButton("Remember it all", 25);
        _recollectionConfirmButton.CustomMinimumSize = new Vector2(226, 52);
        _recollectionConfirmButton.Pressed += OnRecollectionConfirmed;
        _recollectionCancelButton = MakeButton("One at a time", 25);
        _recollectionCancelButton.CustomMinimumSize = new Vector2(226, 52);
        _recollectionCancelButton.Pressed += CloseRecollectionPanel;
        choices.AddChild(_recollectionConfirmButton);
        choices.AddChild(_recollectionCancelButton);
        box.AddChild(choices);

        var hint = MakeLabel("Esc or right-click keeps Clarity armed for one careful look.", 17,
            new Color(0.76f, 0.72f, 0.65f, 0.78f));
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        box.AddChild(hint);

        AddChild(_recollectionPanel);
    }

    private void ShowRecollectionPanel(int charges, int remainingCount, int nextRoomClarity, Action onConfirm)
    {
        _recollectionBody.Text =
            $"Spend all {charges} Clarity, and let the room remember itself. " +
            $"The {remainingCount} thing(s) still hidden will take their true forms now, one by one. " +
            "A blue ring will stay around each until you touch it and hear what it remembers.";
        _recollectionHeldLabel.Text = $"Held now — {charges}";
        _recollectionNextLabel.Text = $"In the next room — {nextRoomClarity}";
        _recollectionCost.Text = "Here, remembering will spend every charge you hold — and emptied light invites the house. " +
                                 "If this room's lock is still shut, the red count starts the moment the revealing ends.";

        for (int i = 0; i < _recollectionBeforePips.GetChildCount(); i++)
        {
            if (_recollectionBeforePips.GetChild(i) is ColorRect pip)
                pip.Color = i < charges
                    ? new Color(0.95f, 0.87f, 0.65f, 0.98f)
                    : new Color(0.38f, 0.34f, 0.29f, 0.55f);
        }
        for (int i = 0; i < _recollectionAfterPips.GetChildCount(); i++)
        {
            if (_recollectionAfterPips.GetChild(i) is ColorRect pip)
                pip.Color = i < nextRoomClarity
                    ? new Color(0.62f, 0.82f, 1f, 0.98f)
                    : new Color(0.30f, 0.36f, 0.45f, 0.55f);
        }

        _recollectionConfirmAction = onConfirm;
        _recollectionPanel.Visible = true;
        _recollectionCancelButton.GrabFocus();
        AudioManager.Play(Sfx.PageTurn, -10f);
    }

    private void OnRecollectionConfirmed()
    {
        var action = _recollectionConfirmAction;
        _recollectionConfirmAction = null;
        _recollectionPanel.Visible = false;
        action?.Invoke();
    }

    private void CloseRecollectionPanel()
    {
        _recollectionConfirmAction = null;
        if (_recollectionPanel != null)
            _recollectionPanel.Visible = false;
    }

    private async void PlayRecollectionVisualAsync(List<string> objectNames)
    {
        if (_recollectionVisualPlaying)
            return;

        _recollectionVisualPlaying = true;
        Dialogue.BeginInputBlock();
        try
        {
            AudioManager.Play(Sfx.ClarifyReveal, -5f);
            foreach (string objectName in objectNames)
            {
                if (_shatterPlaying)
                    break;

                var layer = Hotspots.FindLayerForObject(objectName);
                if (layer == null)
                    continue;

                Vector2 center = Hotspots.GetLayerCenter(layer);
                Hotspots.SpawnRipple(center, new Color(0.62f, 0.84f, 1f, 0.98f));
                layer.PlayRecollectionCue();
                await ShatterTimer(0.24f);

                var clarified = ExamineHelper.ApplyClarifyVisual(layer);
                if (clarified != null)
                {
                    PulseClarifiedLayer(clarified);
                    Hotspots.SpawnRipple(center, new Color(0.95f, 0.87f, 0.65f, 0.95f));
                }

                Hotspots.RefreshPersistent();
                await ShatterTimer(0.42f);
            }
        }
        finally
        {
            Dialogue.EndInputBlock();
            _recollectionVisualPlaying = false;
            RefreshHud();
            Hotspots.RefreshPersistent();
            GameState.Instance?.Toast(objectNames.Count == 1
                ? "One last thing has shown its true form. All Clarity spent."
                : $"The room has remembered its remaining {objectNames.Count} things. All Clarity spent.");
        }
    }

    private void PulseClarifiedLayer(TileMapLayer layer)
    {
        if (layer == null || !GodotObject.IsInstanceValid(layer))
            return;

        var modulate = layer.Modulate;
        modulate.A = 0.15f;
        layer.Modulate = modulate;
        var selfModulate = layer.SelfModulate;
        selfModulate.A = 0.15f;
        layer.SelfModulate = selfModulate;

        var tween = CreateTween();
        if (tween == null)
            return;
        tween.TweenProperty(layer, "modulate:a", 1f, 0.48f);
        tween.Parallel().TweenProperty(layer, "self_modulate:a", 1f, 0.48f);
    }

    private void MaybeOfferRecollection()
    {
        var gs = GameState.Instance;
        if (gs == null || _context != UiContext.Game || _shatterPlaying || _cutscenePlaying
            || _recollectionVisualPlaying || Dialogue.IsShowing || AnyPanelOpen())
            return;
        if (!gs.CanRecollect(out var remaining, out int carry))
            return;

        _recollectionOfferedThisArming = true;
        int charges = gs.ClarityCount;
        var remembered = new List<string>(remaining);
        ShowRecollectionPanel(charges, remembered.Count, carry, () =>
        {
            if (gs.PerformRecollection(announce: false) > 0)
            {
                ClaritySystem.Disarm(silent: true);
                RefreshHud();
                PlayRecollectionVisualAsync(remembered);
            }
        });
    }

    // ============================================================ bad ending

    private static readonly string[] ShatterCards =
    [
        "You looked, and looked, until looking was all that was left.",
        "A memory can be handled only so many times before it handles you.",
        "The rooms fold inward. The light goes out of the kitchen first.",
        "Somewhere, in an apartment whose door never opens, Mara Voss sits down in the dark — and does not get up.",
    ];

    private void BuildShatterOverlay()
    {
        _shatterRoot = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _shatterRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_shatterRoot);

        _shatterBlack = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _shatterBlack.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _shatterRoot.AddChild(_shatterBlack);

        _shatterCracks = new ShatterCrackOverlay();
        _shatterCracks.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _shatterRoot.AddChild(_shatterCracks);

        _shatterTitle = MakeLabel(string.Empty, 54, new Color(0.85f, 0.72f, 0.55f));
        _shatterTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _shatterTitle.MouseFilter = Control.MouseFilterEnum.Ignore;
        _shatterTitle.AnchorLeft = 0.5f; _shatterTitle.AnchorRight = 0.5f;
        _shatterTitle.AnchorTop = 0.5f; _shatterTitle.AnchorBottom = 0.5f;
        _shatterTitle.OffsetLeft = -520; _shatterTitle.OffsetRight = 520;
        _shatterTitle.OffsetTop = -250; _shatterTitle.OffsetBottom = -170;
        _shatterRoot.AddChild(_shatterTitle);

        _shatterCaption = MakeLabel(string.Empty, 32, new Color(0.94f, 0.9f, 0.82f));
        _shatterCaption.AutowrapMode = TextServer.AutowrapMode.Word;
        _shatterCaption.HorizontalAlignment = HorizontalAlignment.Center;
        _shatterCaption.VerticalAlignment = VerticalAlignment.Center;
        _shatterCaption.MouseFilter = Control.MouseFilterEnum.Ignore;
        _shatterCaption.AnchorLeft = 0.5f; _shatterCaption.AnchorRight = 0.5f;
        _shatterCaption.AnchorTop = 0.5f; _shatterCaption.AnchorBottom = 0.5f;
        _shatterCaption.OffsetLeft = -520; _shatterCaption.OffsetRight = 520;
        _shatterCaption.OffsetTop = -150; _shatterCaption.OffsetBottom = 80;
        _shatterRoot.AddChild(_shatterCaption);

        _shatterChoices = new HBoxContainer { Visible = false, Alignment = BoxContainer.AlignmentMode.Center };
        _shatterChoices.AddThemeConstantOverride("separation", 28);
        _shatterChoices.AnchorLeft = 0.5f; _shatterChoices.AnchorRight = 0.5f;
        _shatterChoices.AnchorTop = 0.5f; _shatterChoices.AnchorBottom = 0.5f;
        _shatterChoices.OffsetLeft = -340; _shatterChoices.OffsetRight = 340;
        _shatterChoices.OffsetTop = 120; _shatterChoices.OffsetBottom = 180;
        var gather = MakeButton("Gather the pieces", 24);
        gather.Pressed += OnGatherPiecesPressed;
        var letGo = MakeButton("Let it go", 24);
        letGo.Pressed += OnLetGoPressed;
        _shatterChoices.AddChild(gather);
        _shatterChoices.AddChild(letGo);
        _shatterRoot.AddChild(_shatterChoices);

        _shatterRoot.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                _shatterAdvanceRequested = true;
        };
    }

    private async void OnMemoryShattered()
    {
        if (_shatterPlaying)
            return;
        _shatterPlaying = true;

        // The world comes apart first — still live behind the effect.
        Dialogue.NotifySkipPressed();
        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();
        _shatterRoot.Visible = true;
        _shatterChoices.Visible = false;
        _shatterCaption.Text = string.Empty;
        _shatterTitle.Text = string.Empty;
        SetShatterBlack(0f);
        if (_shatterCracks != null)
        {
            _shatterCracks.Modulate = Colors.White;
            _shatterCracks.ResetCracks();
        }

        AudioManager.Play(Sfx.CorruptionGlitch, -5f, 0.8f);
        AudioManager.Play(Sfx.ScreenCrack1, -6f);
        AudioManager.Instance?.SetCorruption01(1f);

        // The room tears itself apart in visible stages: shader corruption,
        // black flicker, and a screen crack that spreads with each sound.
        float[] fractureStages = [0.16f, 0.34f, 0.52f, 0.70f, 0.88f, 1f];
        for (int i = 0; i < fractureStages.Length; i++)
        {
            _shatterCracks?.SetFracture(fractureStages[i]);
            if (i == 1)
                AudioManager.Play(Sfx.ScreenCrack2, -6f, 0.94f);
            else if (i == 3)
                AudioManager.Play(Sfx.ScreenCrack2, -5f, 1.08f);
            else if (i == fractureStages.Length - 1)
            {
                AudioManager.Play(Sfx.ScreenCrack3, -4f);
                AudioManager.Play(Sfx.MemoryShatter, -3f);
            }

            _corruptionMaterial?.SetShaderParameter("frozen", i % 2 == 0 ? 1f : 0f);
            SetShatterBlack(i % 2 == 0 ? 0.28f : 0.06f);
            await ShatterTimer(0.4f);
        }

        // Then the dark takes it.
        AudioManager.Instance?.StopMusic(0.8f);
        AudioManager.Play(Sfx.CorruptionWhisper, -12f, 0.7f);
        var fade = CreateTween();
        fade.TweenMethod(Callable.From<float>(SetShatterBlack), 0.1f, 1f, 1.4f);
        await ToSignal(fade, Tween.SignalName.Finished);
        if (_shatterCracks != null)
            _shatterCracks.Modulate = new Color(1f, 1f, 1f, 0.48f);
        GetTree().Paused = true;
        AudioManager.Instance?.PlayMusic(AudioManager.MusicFinale, -12f, 2.5f);

        foreach (var card in ShatterCards)
        {
            _shatterCaption.Text = card;
            _shatterCaption.Modulate = new Color(1, 1, 1, 0);
            var t = CreateTween(); t.SetPauseMode(Tween.TweenPauseMode.Process);
            t.TweenProperty(_shatterCaption, "modulate:a", 1f, 1.1f);
            await ShatterWaitAdvance(5.5f);
            var t2 = CreateTween(); t2.SetPauseMode(Tween.TweenPauseMode.Process);
            t2.TweenProperty(_shatterCaption, "modulate:a", 0f, 0.7f);
            await ToSignal(t2, Tween.SignalName.Finished);
        }

        _shatterTitle.Text = "THE HOLLOW ENDING";
        _shatterCaption.Text = "The memory, shattered.";
        _shatterTitle.Modulate = new Color(1, 1, 1, 0);
        _shatterCaption.Modulate = new Color(1, 1, 1, 0);
        var t3 = CreateTween(); t3.SetPauseMode(Tween.TweenPauseMode.Process);
        t3.TweenProperty(_shatterTitle, "modulate:a", 1f, 1.6f);
        t3.Parallel().TweenProperty(_shatterCaption, "modulate:a", 0.9f, 1.6f);
        await ToSignal(t3, Tween.SignalName.Finished);
        await ShatterWaitAdvance(2.5f);

        if (GameState.Instance?.DeveloperModeActive != true)
            Settings.Instance?.RecordEnding("hollow");
        _shatterChoices.Visible = true;
    }

    private void SetShatterBlack(float alpha)
    {
        if (_shatterBlack != null)
            _shatterBlack.Color = new Color(0, 0, 0, Mathf.Clamp(alpha, 0f, 1f));
    }

    private async System.Threading.Tasks.Task ShatterTimer(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private async System.Threading.Tasks.Task ShatterWaitAdvance(float seconds)
    {
        _shatterAdvanceRequested = false;
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000f);
        while (Time.GetTicksMsec() < deadline && !_shatterAdvanceRequested)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _shatterAdvanceRequested = false;
    }

    private void OnGatherPiecesPressed()
    {
        AudioManager.Play(Sfx.ClarifyReveal, -6f);
        GameState.Instance?.RecoverFromShatter();
        EndShatter(toMenu: false);
    }

    private void OnLetGoPressed()
    {
        // Recover first so a later Continue never loads into the ending.
        GameState.Instance?.RecoverFromShatter();
        EndShatter(toMenu: true);
    }

    private async void EndShatter(bool toMenu)
    {
        _shatterChoices.Visible = false;
        _shatterTitle.Text = string.Empty;
        _shatterCaption.Text = toMenu ? string.Empty : "Steady. Breathe. The house holds — barely.";
        GetTree().Paused = false;
        RefreshCorruptionShader();

        if (toMenu)
        {
            _shatterPlaying = false;
            _shatterRoot.Visible = false;
            _shatterCracks?.ResetCracks();
            QuitToMenu();
            return;
        }

        AudioManager.Instance?.PlayMusicForScene(SceneManager.CurrentScenePath);
        if (_shatterCracks != null)
            _shatterCracks.Modulate = Colors.White;
        var fade = CreateTween();
        fade.TweenMethod(Callable.From<float>(SetShatterBlack), 1f, 0f, 1.6f);
        fade.Parallel().TweenProperty(_shatterCaption, "modulate:a", 0f, 1.6f);
        if (_shatterCracks != null)
        {
            float fractureFrom = _shatterCracks.Fracture;
            fade.Parallel().TweenMethod(Callable.From<float>(_shatterCracks.SetFracture), fractureFrom, 0f, 1.6f);
        }
        await ToSignal(fade, Tween.SignalName.Finished);
        _shatterRoot.Visible = false;
        _shatterPlaying = false;
        RefreshHud();
        Hotspots.RefreshPersistent();

        // A seventh-pick collapse leaves its close-up already
        // on its way out. Fading back to that state would strand
        // Mara there; the lock scene wakes her in its room
        // instead, with the gathered roll whole again.
        if (SceneManager.Instance?.CurrentScene is LockpickPuzzle lockpick)
            lockpick.RecoverAfterShatter();
    }

    private void BuildEndingOverlay()
    {
        _endingRoot = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _endingRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_endingRoot);

        var black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _endingRoot.AddChild(black);

        _endingImage = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _endingImage.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _endingRoot.AddChild(_endingImage);

        // The branch wash: light for waking, black for the kept house.
        _endingFade = new ColorRect { Color = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _endingFade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _endingRoot.AddChild(_endingFade);

        // Mara's eyelids, borrowed from the first room: black
        // bars closing from above and below over the still. They
        // sit below the captions so her words stay readable even
        // while her eyes are barely open.
        _endingLidTop = new ColorRect
        {
            Color = Colors.Black,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0,
            AnchorRight = 1,
            AnchorTop = 0,
            AnchorBottom = 0,
            OffsetLeft = 0,
            OffsetRight = 0,
            OffsetTop = 0,
            OffsetBottom = 0,
        };
        _endingRoot.AddChild(_endingLidTop);
        _endingLidBottom = new ColorRect
        {
            Color = Colors.Black,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0,
            AnchorRight = 1,
            AnchorTop = 1,
            AnchorBottom = 1,
            OffsetLeft = 0,
            OffsetRight = 0,
            OffsetTop = 0,
            OffsetBottom = 0,
        };
        _endingRoot.AddChild(_endingLidBottom);

        _endingTitle = MakeLabel(string.Empty, 54, new Color(0.9f, 0.78f, 0.56f));
        _endingTitle.AddThemeConstantOverride("outline_size", 10);
        _endingTitle.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.03f, 0.03f, 0.85f));
        _endingTitle.HorizontalAlignment = HorizontalAlignment.Center;
        _endingTitle.MouseFilter = Control.MouseFilterEnum.Ignore;
        _endingTitle.AnchorLeft = 0; _endingTitle.AnchorRight = 1;
        _endingTitle.OffsetLeft = 70; _endingTitle.OffsetRight = -70;
        _endingTitle.OffsetTop = 52; _endingTitle.OffsetBottom = 128;
        _endingRoot.AddChild(_endingTitle);

        var band = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.72f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorTop = 1,
            AnchorBottom = 1,
            AnchorRight = 1,
            OffsetTop = -218,
            OffsetBottom = 0,
        };
        _endingRoot.AddChild(band);

        _endingCaption = MakeLabel(string.Empty, 30, new Color(0.96f, 0.92f, 0.84f));
        _endingCaption.AutowrapMode = TextServer.AutowrapMode.Word;
        _endingCaption.HorizontalAlignment = HorizontalAlignment.Center;
        _endingCaption.VerticalAlignment = VerticalAlignment.Center;
        _endingCaption.MouseFilter = Control.MouseFilterEnum.Ignore;
        _endingCaption.AnchorLeft = 0; _endingCaption.AnchorRight = 1;
        _endingCaption.AnchorTop = 1; _endingCaption.AnchorBottom = 1;
        _endingCaption.OffsetLeft = 90; _endingCaption.OffsetRight = -90;
        _endingCaption.OffsetTop = -204; _endingCaption.OffsetBottom = -96;
        _endingRoot.AddChild(_endingCaption);

        _endingStats = MakeLabel(string.Empty, 17, new Color(0.9f, 0.86f, 0.78f, 0.72f));
        _endingStats.HorizontalAlignment = HorizontalAlignment.Center;
        _endingStats.AutowrapMode = TextServer.AutowrapMode.Word;
        _endingStats.MouseFilter = Control.MouseFilterEnum.Ignore;
        _endingStats.Visible = false;
        _endingStats.AnchorLeft = 0; _endingStats.AnchorRight = 1;
        _endingStats.AnchorTop = 1; _endingStats.AnchorBottom = 1;
        _endingStats.OffsetLeft = 70; _endingStats.OffsetRight = -70;
        _endingStats.OffsetTop = -94; _endingStats.OffsetBottom = -62;
        _endingRoot.AddChild(_endingStats);

        _endingReturnButton = MakeButton("Return to title", 21);
        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.8f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.5f),
        };
        normal.SetBorderWidthAll(1); normal.SetCornerRadiusAll(4); normal.SetContentMarginAll(8);
        var hover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.18f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.6f),
        };
        hover.SetBorderWidthAll(1); hover.SetCornerRadiusAll(4); hover.SetContentMarginAll(8);
        _endingReturnButton.AddThemeStyleboxOverride("normal", normal);
        _endingReturnButton.AddThemeStyleboxOverride("hover", hover);
        _endingReturnButton.AddThemeStyleboxOverride("pressed", hover);
        _endingReturnButton.AddThemeStyleboxOverride("focus", hover);
        _endingReturnButton.Visible = false;
        _endingReturnButton.AnchorLeft = 0.5f; _endingReturnButton.AnchorRight = 0.5f;
        _endingReturnButton.AnchorTop = 1; _endingReturnButton.AnchorBottom = 1;
        _endingReturnButton.OffsetLeft = -150; _endingReturnButton.OffsetRight = 150;
        _endingReturnButton.OffsetTop = -56; _endingReturnButton.OffsetBottom = -14;
        _endingReturnButton.Pressed += OnEndingReturnPressed;
        _endingRoot.AddChild(_endingReturnButton);

        _endingRoot.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                _endingAdvanceRequested = true;
        };
    }

    private static (string ImagePath, string FinalStillPath, string MusicPath, string Title, string FinalCaption, string[] Cards) EndingData(string endingId)
    {
        return endingId switch
        {
            "unfinished" => (
                "res://assets/images/endings/unfinished_morning.png",
                string.Empty,
                AudioManager.MusicEndingRelease,
                "THE UNFINISHED MORNING",
                "She woke. The rest will take longer.",
                new[]
                {
                    "It is morning, and she is awake, and it still hurts exactly as much.",
                    "She picks up the post from behind the door. She doesn't open it. She puts it on the table, where she will see it.",
                    "Then she opens the curtains. Not all the way.",
                }),
            "house_keeps" => (
                "res://assets/images/endings/house_keeps_kitchen.png",
                "res://assets/images/endings/kept_mara_curled.png",
                AudioManager.MusicEndingKept,
                "THE HOUSE KEEPS HER",
                "She did not choose to stay. She forgot there was anywhere else.",
                new[]
                {
                    "The kettle clicks off in the kitchen. The room fills with warm yellow light. A chair scrapes.",
                    "A voice from the kitchen: Mara! Toast!",
                    "Mara: …Coming!",
                    "She can't think why she was crying. It's a lovely morning.",
                    "There are two cups on the table. It is almost four o'clock. It is always almost four o'clock.",
                    "The front door closes by itself, very gently.",
                }),
            "kept_house" => (
                "res://assets/images/endings/kept_house.png",
                "res://assets/images/endings/kept_mara_curled.png",
                AudioManager.MusicEndingKept,
                "THE KEPT HOUSE",
                "Nothing changes. That was the choice.",
                new[]
                {
                    "Mara looks at the whole morning — every room, every name, every empty chair in its proper order.",
                    "Then, very gently, she closes the last door from the inside.",
                    "The kettle will always be warm here. The swing will never quite finish moving. No one will be asked to leave again.",
                    "Outside the memory, an apartment grows dark around a woman sitting perfectly still, smiling at a house only she can see.",
                }),
            _ => (
                "res://assets/images/endings/waking.png",
                // No final still for waking: the ending stays on
                // the dawn itself — the porch, chin-on-hand portrait
                // that used to close it is gone.
                string.Empty,
                AudioManager.MusicEndingRelease,
                "THE WAKING ENDING",
                "She does not stop grieving. She stops living inside the grief.",
                WakingCards()),
        };
    }

    private static string[] WakingCards()
    {
        var cards = new List<string>
        {
            "Mara opens her eyes on an ordinary ceiling she has not really seen in four months.",
            "Ida is not in the kitchen. Ida will not be in the kitchen. The sentence lands all at once — and, this time, Mara does not build a house over it.",
            "She finds the last unsent letter and writes no address on it. Some apologies are not messages. They are weights set down where they were carried.",
            "Then she puts on her coat. The stairs are only stairs. The street is wet, and loud, and continuing without permission.",
            "At the door she says her sister's name once — not to call her back. To take her with her, the way the living are supposed to carry the dead.",
        };
        if (GameState.Instance?.HasFlag(MazeStory.AnswerYesFlag) == true)
            cards.Add("There is a paper crown in her coat pocket. She has no idea how long it has been there. She leaves it where it is.");
        return cards.ToArray();
    }

    /// <summary>First-person frames + lines for the last conversation.
    /// Frames: 0 = listening, 1 = speaking, 2 = her last expression
    /// (a smile if Mara lets go; turned away if she does not).</summary>
    private static (string[] Frames, (int Frame, string Speaker, string Text)[] Lines) IdaConversation(string endingId)
    {
        if (endingId == "unfinished")
        {
            return (
                new[] { "res://assets/images/endings/unfinished_garden.png" },
                new (int, string, string)[]
                {
                    (0, "", "The garden, but the light is grey, and it is early. There are holes in it, where she has lost the pieces."),
                    (0, "Mara", "I had something to say to you. I had all of it. I've lost some."),
                    (0, "Ida", "That's all right."),
                    (0, "Mara", "It isn't. I was supposed to bring you everything."),
                    (0, "Ida", "Mara. It wasn't your fault."),
                    (0, "Mara", "…I can't hear that yet. I'm sorry. I can hear you saying it."),
                    (0, "Ida", "Then I'll say it again next time."),
                    (0, "Mara", "There's a next time?"),
                    (0, "Ida", "There's an October every year. Go on. You'll be late."),
                });
        }

        if (endingId == "kept_house")
        {
            return (
                new[]
                {
                    "res://assets/images/endings/kept_ida.png",
                    "res://assets/images/endings/kept_ida_speaking.png",
                    "res://assets/images/endings/kept_ida_away.png",
                },
                new (int, string, string)[]
                {
                    (0, "Mara", "Ida. Stay. Please — the house is right here. Everything is where you left it."),
                    (1, "Ida", "That's the problem. Nothing here is allowed to change. Not even me."),
                    (0, "Mara", "I kept it all for you. The jars. Your coat. If I let any of it go, then that day—"),
                    (1, "Ida", "That day happened whether you keep the coat or not. I'm not in the coat, Mara."),
                    (0, "Mara", "Then where are you? Tell me where to be sorry. Tell me how to fix it."),
                    (1, "Ida", "You can't fix it. You can only stop living in the fixing. I didn't wait all this time to watch you do this."),
                    (2, "Ida", "I'm tired of being the reason you won't wake up."),
                    (2, "Mara", "Ida—"),
                    (2, "", "She does not turn back. The rain takes the rest."),
                });
        }

        return (
            new[]
            {
                "res://assets/images/endings/waking_ida_listening.png",
                "res://assets/images/endings/waking_ida_speaking.png",
                "res://assets/images/endings/waking_ida.png",
            },
            new (int, string, string)[]
            {
                (0, "Mara", "Ida. Ida — look at me. I'm so sorry. I was supposed to come at four."),
                (1, "Ida", "I know what time you came. I've had twelve years of you telling me."),
                (0, "Mara", "Then you know. If I'd just— if I hadn't—"),
                (1, "Ida", "Mara. Listen to me properly, for once. It wasn't your fault."),
                (0, "Mara", "Don't. Don't be kind about it. I chose what I was doing. I remember choosing."),
                (1, "Ida", "And I chose too. I chose to stop waiting and walk. No one made me. That's mine."),
                (0, "Mara", "You were fourteen."),
                (1, "Ida", "And you were twenty-two, and late, and human. Late isn't the same as gone. You came."),
                (2, "Ida", "I let go a long time ago, Mara. I've just been waiting for you to notice I'm not the one holding on."),
                (2, "Mara", "...Okay. Okay. I'll carry you differently, then."),
            });
    }

    /// <summary>Before the last conversation, they have to reach each
    /// other — and both ways go down before they get up: the
    /// migraine collects its price and Mara passes out either way.
    /// She comes back through her eyelids, as she did in the
    /// first room. If she chose to wake, she opens them on sky,
    /// looks around the garden, finds Ida leaning over her, and
    /// stands to face her. If she chose the house, she opens
    /// them on a dark rainy sky, looks left to nobody, then
    /// right to where Ida stands. First person throughout.
    /// Leaves the stage dark and quiet for the conversation's
    /// own opening frame.</summary>
    private async System.Threading.Tasks.Task PlayEndingApproachAsync(
        string endingId,
        (string[] Frames, (int Frame, string Speaker, string Text)[] Lines) convo)
    {
        _endingImage.PivotOffset = _endingImage.Size / 2f;
        _endingImage.Position = Vector2.Zero;
        _endingImage.Modulate = new Color(1, 1, 1, 0);
        SetEndingEyelids(1f);

        if (endingId == "waking")
            await WakingApproachAsync(convo);
        else
            await KeptApproachAsync(convo);

        if (!GodotObject.IsInstanceValid(this))
            return;
        _endingTween?.Kill();
        _endingTween = null;
        _endingLidTween?.Kill();
        _endingLidTween = null;
        SetEndingEyelids(1f);
        _endingCaption.Text = string.Empty;
        _endingCaption.Modulate = new Color(1, 1, 1, 0);
        if (_endingSkipRequested)
            AudioManager.Instance?.StopAmbience();
        _endingImage.Modulate = new Color(1, 1, 1, 0);
        _endingImage.Position = Vector2.Zero;
        _endingImage.Scale = Vector2.One * 1.03f;
    }

    /// <summary>Short, click-proof beats — a knock's rhythm, running
    /// feet. Timers run through the ending's pause, like its tweens.</summary>
    private async System.Threading.Tasks.Task EndingBeatAsync(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private async System.Threading.Tasks.Task EndingCaptionAsync(string speaker, string text, float holdSeconds)
    {
        if (_endingSkipRequested)
            return;
        _endingCaption.Text = string.IsNullOrEmpty(speaker) ? text : $"{speaker}: {text}";
        var capIn = CreateTween();
        capIn.SetPauseMode(Tween.TweenPauseMode.Process);
        capIn.TweenProperty(_endingCaption, "modulate:a", 1f, 0.5f);
        AudioManager.Play(Sfx.PageTurn, -16f, 0.7f);
        await WaitForEndingAdvance(holdSeconds);
        if (!GodotObject.IsInstanceValid(this))
            return;
        var capOut = CreateTween();
        capOut.SetPauseMode(Tween.TweenPauseMode.Process);
        capOut.TweenProperty(_endingCaption, "modulate:a", 0f, 0.4f);
        await ToSignal(capOut, Tween.SignalName.Finished);
    }

    /// <summary>A dip, the swap, the rise — the same grammar as Ida's
    /// changing expressions in the conversation itself, with a slow
    /// push-in left running on the ending's shared tween.</summary>
    private async System.Threading.Tasks.Task EndingShotAsync(string texturePath, float fromScale, float toScale, float zoomSeconds)
    {
        if (_endingSkipRequested)
            return;
        var dip = CreateTween();
        dip.SetPauseMode(Tween.TweenPauseMode.Process);
        dip.TweenProperty(_endingImage, "modulate:a", 0f, 0.45f);
        await ToSignal(dip, Tween.SignalName.Finished);
        if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
            return;
        _endingImage.Texture = GD.Load<Texture2D>(texturePath);
        _endingImage.Position = Vector2.Zero;
        _endingImage.Scale = Vector2.One * fromScale;
        _endingTween?.Kill();
        _endingTween = CreateTween();
        _endingTween.SetPauseMode(Tween.TweenPauseMode.Process);
        _endingTween.TweenProperty(_endingImage, "modulate:a", 1f, 0.7f);
        _endingTween.Parallel().TweenProperty(_endingImage, "scale", Vector2.One * toScale, zoomSeconds);
    }

    private void SetEndingEyelids(float openFraction)
    {
        _endingEyelidOpen = Mathf.Clamp(openFraction, 0f, 1f);
        float height = GetViewport().GetVisibleRect().Size.Y;
        if (height <= 0f)
            height = 648f;
        float lidHeight = (1f - _endingEyelidOpen) * height * 0.5f;

        if (_endingLidTop != null)
        {
            _endingLidTop.Visible = lidHeight > 0.5f;
            _endingLidTop.OffsetBottom = lidHeight;
        }
        if (_endingLidBottom != null)
        {
            _endingLidBottom.Visible = lidHeight > 0.5f;
            _endingLidBottom.OffsetTop = -lidHeight;
        }
    }

    private async System.Threading.Tasks.Task EndingBlinkToAsync(float openFraction, float seconds)
    {
        if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
            return;

        float target = Mathf.Clamp(openFraction, 0f, 1f);
        if (seconds <= 0f || Mathf.Abs(target - _endingEyelidOpen) < 0.001f)
        {
            SetEndingEyelids(target);
            return;
        }

        _endingLidTween?.Kill();
        _endingLidTween = CreateTween();
        _endingLidTween.SetPauseMode(Tween.TweenPauseMode.Process);
        _endingLidTween.TweenMethod(
            Callable.From<float>(SetEndingEyelids),
            _endingEyelidOpen,
            target,
            seconds);
        await ToSignal(_endingLidTween, Tween.SignalName.Finished);
    }

    /// <summary>The first room taught the house how Mara wakes:
    /// not all at once, but in fought-for openings that keep
    /// almost closing again. Reduce Motion gets one clean
    /// opening instead, just as it did under the ceiling.</summary>
    private async System.Threading.Tasks.Task EndingWakeEyelidsAsync()
    {
        if (_endingSkipRequested)
            return;
        if (Settings.ReduceMotionOrDefault())
        {
            await EndingBlinkToAsync(1f, 0.9f);
            return;
        }

        await EndingBeatAsync(0.55f);
        if (_endingSkipRequested) return;
        await EndingBlinkToAsync(0.25f, 0.28f);
        await EndingBeatAsync(0.16f);
        if (_endingSkipRequested) return;
        await EndingBlinkToAsync(0.02f, 0.22f);
        await EndingBeatAsync(0.22f);
        if (_endingSkipRequested) return;
        await EndingBlinkToAsync(0.55f, 0.3f);
        await EndingBeatAsync(0.18f);
        if (_endingSkipRequested) return;
        await EndingBlinkToAsync(0.1f, 0.2f);
        await EndingBeatAsync(0.26f);
        if (_endingSkipRequested) return;
        await EndingBlinkToAsync(1f, 0.45f);
    }

    /// <summary>Put the waking view behind closed eyes, start its
    /// slow drift, then let Mara's eyelids discover it.</summary>
    private async System.Threading.Tasks.Task EndingWakeShotAsync(
        string texturePath, float fromScale, float toScale, float zoomSeconds)
    {
        if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
            return;

        _endingTween?.Kill();
        SetEndingEyelids(0f);
        _endingImage.Texture = GD.Load<Texture2D>(texturePath);
        _endingImage.Position = Vector2.Zero;
        _endingImage.Scale = Vector2.One * fromScale;
        _endingImage.Modulate = Colors.White;

        _endingTween = CreateTween();
        _endingTween.SetPauseMode(Tween.TweenPauseMode.Process);
        _endingTween.TweenProperty(_endingImage, "scale", Vector2.One * toScale, zoomSeconds);

        AudioManager.Play(Sfx.BreathSlow, -13f, 0.95f);
        await EndingWakeEyelidsAsync();
    }

    /// <summary>Turn Mara's head while she is still on the
    /// ground. A positive offset moves the world right in her
    /// view, which is what looking left does; negative is her
    /// look to the right.</summary>
    private async System.Threading.Tasks.Task EndingLookAsync(float xOffset, float seconds)
    {
        if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
            return;

        float targetX = Settings.ReduceMotionOrDefault() ? xOffset * 0.35f : xOffset;
        var look = CreateTween();
        look.SetPauseMode(Tween.TweenPauseMode.Process);
        look.TweenProperty(
                _endingImage,
                "position",
                new Vector2(targetX, _endingImage.Position.Y),
                seconds)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.InOut);
        await ToSignal(look, Tween.SignalName.Finished);
    }

    /// <summary>The way into BOTH endings now: the memory's price
    /// lands all at once. A cry, the light strobing like the
    /// journeys taught, and then — nothing, for a breath.</summary>
    private async System.Threading.Tasks.Task EndingMigrainePassOutAsync(string flashFramePath)
    {
        AudioManager.Play(Sfx.ScreenCrack2, -7f, 0.8f);
        await EndingCaptionAsync("Mara", "Ah—!", 1.2f);
        if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
            return;

        _endingImage.Texture = GD.Load<Texture2D>(flashFramePath);
        for (int i = 0; i < 3; i++)
        {
            var flash = CreateTween();
            flash.SetPauseMode(Tween.TweenPauseMode.Process);
            flash.TweenProperty(_endingImage, "modulate:a", 0.38f - i * 0.11f, 0.09f);
            await ToSignal(flash, Tween.SignalName.Finished);
            if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
                return;
            var drop = CreateTween();
            drop.SetPauseMode(Tween.TweenPauseMode.Process);
            drop.TweenProperty(_endingImage, "modulate:a", 0f, 0.13f);
            await ToSignal(drop, Tween.SignalName.Finished);
            if (_endingSkipRequested || !GodotObject.IsInstanceValid(this))
                return;
        }
        AudioManager.Play(Sfx.BreathSlow, -14f, 0.8f);
        await EndingBeatAsync(1.4f);
    }

    private async System.Threading.Tasks.Task WakingApproachAsync(
        (string[] Frames, (int Frame, string Speaker, string Text)[] Lines) convo)
    {
        // The last piece goes where the others went — and the
        // migraine that has been charging interest all night
        // collects, all at once.
        await EndingBeatAsync(0.9f);
        if (_endingSkipRequested) return;
        await EndingCaptionAsync("Mara", "The last of it goes where the others went. All of me, in order. And for one moment the whole house holds its breath—", 6.0f);
        if (_endingSkipRequested) return;

        await EndingMigrainePassOutAsync(convo.Frames[2]);
        if (_endingSkipRequested) return;

        // Waking the slow way, through the same eyelids that
        // opened on her childhood ceiling. The game opened
        // looking up at plaster; it ends looking up at sky.
        // First she only looks at it — then her eyes move,
        // then the one face in the world moves into her sky,
        // upside down the way faces are to someone on the
        // ground, and only then does standing up turn her
        // the right way round at last.
        AudioManager.Instance?.PlayCutsceneAmbience(AudioManager.AmbienceGardenLoopPath, -20f);
        await EndingWakeShotAsync("res://assets/images/endings/waking_ida_above.png", 1.5f, 1.22f, 9f);
        if (_endingSkipRequested) return;

        await EndingCaptionAsync("Mara", "…sky. Not a ceiling. Sky, going pink, with the evening coming up through it.", 6.0f);

        // Looking around with only her eyes: the frame widens
        // out to the whole of what overhead means now.
        await EndingShotAsync("res://assets/images/endings/waking_ida_above.png", 1.22f, 1.03f, 9f);
        await EndingCaptionAsync("Mara", "Grass, if I turn my eyes. The garden going gold. Someone close enough to shadow me — someone's hand, keeping the hair off my face the way—", 6.4f);
        await EndingCaptionAsync("Mara", "Ida? Is— is that you?", 4.8f);
        await EndingCaptionAsync("Ida", "Steady. You went down like the ceiling did. I caught the important part.", 5.8f);
        await EndingCaptionAsync("Mara", "Give me a second. Just — one more second of the sky being true.", 6.0f);
        await EndingCaptionAsync("Ida", "One second. I'm counting. …Done. Up you get. On your feet, Mara.", 6.0f);
        if (_endingSkipRequested) return;

        // Standing turns the world — and her — the right way up.
        await EndingShotAsync(convo.Frames[0], 1.22f, 1.06f, 9f);
        AudioManager.Play(Sfx.PhotoPickup, -13f, 0.75f);
        await EndingCaptionAsync("Mara", "The world tips once, coming up to meet me. Then it holds. So does she.", 6.0f);
    }

    private async System.Threading.Tasks.Task KeptApproachAsync(
        (string[] Frames, (int Frame, string Speaker, string Text)[] Lines) convo)
    {
        // The way back, in first person, with the weather turning —
        // and the same price, collected the same way.
        AudioManager.Instance?.PlayCutsceneAmbience(AudioManager.AmbienceRainLoopPath, -19f);
        await EndingBeatAsync(0.8f);
        if (_endingSkipRequested) return;
        await EndingCaptionAsync("Mara", "Going back is easy. That's the worst part. Somewhere behind me it starts to rain, and the rain just — follows.", 6.4f);
        if (_endingSkipRequested) return;

        await EndingMigrainePassOutAsync("res://assets/images/truth/bridge.png");
        if (_endingSkipRequested) return;

        // Back through her eyelids, but onto the other sky:
        // dark cloud and rain straight overhead, with nobody
        // in it yet.
        await EndingWakeShotAsync("res://assets/images/endings/kept_rain_sky.png", 1.28f, 1.16f, 12f);
        if (_endingSkipRequested) return;
        await EndingCaptionAsync("Mara", "Rain. A dark sky, all rain, straight over me. How long was I—", 5.8f);
        if (_endingSkipRequested) return;

        // Left first: the world slides the way a turned head
        // makes it slide, and there is no one in it.
        await EndingLookAsync(82f, 1.35f);
        if (_endingSkipRequested) return;
        await EndingCaptionAsync("Mara", "Left — more rain tearing out of the dark. Branches. Nobody.", 5.2f);
        if (_endingSkipRequested) return;

        // Then right, all the way across the empty sky, to
        // where Ida is standing in it.
        await EndingLookAsync(-82f, 1.5f);
        if (_endingSkipRequested) return;
        await EndingShotAsync(convo.Frames[0], 1.18f, 1.07f, 12f);
        await EndingCaptionAsync("Mara", "—Ida?", 3.6f);
        AudioManager.Play(Sfx.PhotoPickup, -13f, 0.75f);
        await EndingCaptionAsync("Mara", "Ida — stay there. Don't go anywhere. I'm getting up. I'm— just stay exactly there.", 6.4f);
        await EndingCaptionAsync("Ida", "…Mara? You're on the ground. You're all wet.", 5.4f);
        // The rain stays for what she says next. It was always going
        // to: "she does not turn back. The rain takes the rest."
    }

    /// <summary>Play one of the authored endings reached in Room 7.
    /// Reaching its title records cross-run completion and deletes the run
    /// save; Return to title deliberately does not call QuitToMenu/SaveGame.</summary>
    public static readonly string[] RoomSevenEndings = ["waking", "kept_house", "unfinished", "house_keeps"];

    public async void PlayAuthoredEnding(string endingId, bool withIdaConversation = false)
    {
        if (_endingPlaying || _endingRoot == null || Array.IndexOf(RoomSevenEndings, endingId) < 0)
            return;

        _endingPlaying = true;
        _endingSkipRequested = false;
        _endingAdvanceRequested = false;
        _endingId = endingId;

        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);
        Hotspots.HideAll();
        _endingRoot.Visible = true;
        _endingReturnButton.Visible = false;
        _endingStats.Visible = false;
        _endingTitle.Text = string.Empty;
        _endingCaption.Text = string.Empty;
        _endingTitle.Modulate = new Color(1, 1, 1, 0);
        _endingCaption.Modulate = new Color(1, 1, 1, 0);
        if (_endingFade != null)
            _endingFade.Color = new Color(1, 1, 1, 0);
        _endingImage.Position = Vector2.Zero;
        SetEndingEyelids(1f);
        GetTree().Paused = true;

        var (imagePath, finalStillPath, musicPath, title, finalCaption, cards) = EndingData(endingId);
        AudioManager.Instance?.StopAmbience();
        // Each ending carries its own weather: relief, or gloom.
        AudioManager.Instance?.PlayMusic(musicPath, -10f, 2.2f);

        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            string startImage = imagePath;
            (string[] Frames, (int Frame, string Speaker, string Text)[] Lines) convo = default;
            if (withIdaConversation)
            {
                convo = IdaConversation(endingId);
                startImage = convo.Frames[convo.Lines[0].Frame];
                // Before they speak, they have to reach each other. In the
                // unfinished one she is simply there, and parts of her aren't.
                if (endingId != "unfinished")
                    await PlayEndingApproachAsync(endingId, convo);
            }
            _endingImage.Texture = GD.Load<Texture2D>(startImage);
            _endingImage.PivotOffset = _endingImage.Size / 2f;
            _endingImage.Scale = Vector2.One * 1.03f;
            _endingImage.Modulate = new Color(1, 1, 1, 0);

            _endingTween?.Kill();
            _endingTween = CreateTween();
            _endingTween.SetPauseMode(Tween.TweenPauseMode.Process);
            _endingTween.TweenProperty(_endingImage, "modulate:a", 1f, 1.4f);
            _endingTween.Parallel().TweenProperty(_endingImage, "scale", Vector2.One * 1.08f, 18f);
            await WaitForEndingAdvance(1.2f);

            if (withIdaConversation)
            {
                // Talk to Ida — from inside Mara's own eyes. Her expression
                // changes as the conversation turns; a slow drift keeps the
                // frame breathing between the changes.
                _endingTween?.Kill();
                _endingTween = CreateTween();
                _endingTween.SetPauseMode(Tween.TweenPauseMode.Process);
                _endingTween.TweenProperty(_endingImage, "scale", Vector2.One * 1.1f, 45f);

                int currentFrame = convo.Lines[0].Frame;
                foreach (var line in convo.Lines)
                {
                    if (_endingSkipRequested)
                        break;

                    if (line.Frame != currentFrame)
                    {
                        currentFrame = line.Frame;
                        var outTween = CreateTween();
                        outTween.SetPauseMode(Tween.TweenPauseMode.Process);
                        outTween.TweenProperty(_endingImage, "modulate:a", 0.25f, 0.35f);
                        await ToSignal(outTween, Tween.SignalName.Finished);
                        if (_endingSkipRequested)
                            break;
                        _endingImage.Texture = GD.Load<Texture2D>(convo.Frames[currentFrame]);
                        var inTween = CreateTween();
                        inTween.SetPauseMode(Tween.TweenPauseMode.Process);
                        inTween.TweenProperty(_endingImage, "modulate:a", 1f, 0.45f);
                    }

                    _endingCaption.Text = string.IsNullOrEmpty(line.Speaker)
                        ? line.Text
                        : $"{line.Speaker}: {line.Text}";
                    var capIn = CreateTween();
                    capIn.SetPauseMode(Tween.TweenPauseMode.Process);
                    capIn.TweenProperty(_endingCaption, "modulate:a", 1f, 0.5f);
                    AudioManager.Play(Sfx.PageTurn, -16f, 0.7f);
                    await WaitForEndingAdvance(6.4f);
                    if (_endingSkipRequested)
                        break;
                    var capOut = CreateTween();
                    capOut.SetPauseMode(Tween.TweenPauseMode.Process);
                    capOut.TweenProperty(_endingCaption, "modulate:a", 0f, 0.4f);
                    await ToSignal(capOut, Tween.SignalName.Finished);
                }

                // Out of the conversation the way each choice deserves:
                // waking dissolves into light; the kept house cuts to black.
                AudioManager.Instance?.StopAmbience();
                _endingCaption.Text = string.Empty;
                _endingImage.Modulate = Colors.White;
                _endingTween?.Kill();
                _endingTween = null;
                if (_endingFade != null)
                {
                    bool wakes = endingId is "waking" or "unfinished";
                    _endingFade.Color = wakes
                        ? new Color(1f, 0.98f, 0.92f, 0f)
                        : new Color(0f, 0f, 0f, 0f);
                    var washIn = CreateTween();
                    washIn.SetPauseMode(Tween.TweenPauseMode.Process);
                    washIn.TweenProperty(_endingFade, "color:a", 1f, wakes ? 1.8f : 1.1f);
                    await ToSignal(washIn, Tween.SignalName.Finished);
                    _endingImage.Texture = GD.Load<Texture2D>(imagePath);
                    _endingImage.Scale = Vector2.One * 1.03f;
                    var washOut = CreateTween();
                    washOut.SetPauseMode(Tween.TweenPauseMode.Process);
                    washOut.TweenProperty(_endingFade, "color:a", 0f, 1.4f);
                    washOut.Parallel().TweenProperty(_endingImage, "scale", Vector2.One * 1.08f, 16f);
                    await WaitForEndingAdvance(1.2f);
                }
                else
                {
                    _endingImage.Texture = GD.Load<Texture2D>(imagePath);
                }
            }

            foreach (var card in cards)
            {
                if (_endingSkipRequested)
                    break;
                _endingAdvanceRequested = false;
                _endingCaption.Text = card;
                var fadeIn = CreateTween();
                fadeIn.SetPauseMode(Tween.TweenPauseMode.Process);
                fadeIn.TweenProperty(_endingCaption, "modulate:a", 1f, 0.8f);
                await WaitForEndingAdvance(5.8f);
                if (_endingSkipRequested)
                    break;
                var fadeOut = CreateTween();
                fadeOut.SetPauseMode(Tween.TweenPauseMode.Process);
                fadeOut.TweenProperty(_endingCaption, "modulate:a", 0f, 0.5f);
                await ToSignal(fadeOut, Tween.SignalName.Finished);
            }

            // For the kept house, the very last thing seen is Mara
            // herself, still curled in the corner of her room,
            // keeping everything. Waking has no such still — it
            // ends on the dawn it walked into.
            if (!string.IsNullOrEmpty(finalStillPath))
            {
                if (!_endingSkipRequested)
                {
                    var stillOut = CreateTween();
                    stillOut.SetPauseMode(Tween.TweenPauseMode.Process);
                    stillOut.TweenProperty(_endingImage, "modulate:a", 0f, 0.9f);
                    await ToSignal(stillOut, Tween.SignalName.Finished);
                    _endingImage.Texture = GD.Load<Texture2D>(finalStillPath);
                    _endingImage.Scale = Vector2.One * 1.02f;
                    var stillIn = CreateTween();
                    stillIn.SetPauseMode(Tween.TweenPauseMode.Process);
                    stillIn.TweenProperty(_endingImage, "modulate:a", 1f, 1.2f);
                    stillIn.Parallel().TweenProperty(_endingImage, "scale", Vector2.One * 1.06f, 14f);
                    await WaitForEndingAdvance(2.4f);
                }
                else
                {
                    _endingImage.Texture = GD.Load<Texture2D>(finalStillPath);
                    _endingImage.Modulate = Colors.White;
                }
            }

            // The decision is complete once its title appears. Record it
            // now; if the player closes here, the ending is still found.
            GameState.Instance?.FinishRun(_endingId);
            int found = 0;
            foreach (var id in RoomSevenEndings)
            {
                if (Settings.Instance?.HasSeenEnding(id) == true)
                    found++;
            }
            if (Settings.Instance?.HasSeenEnding("hollow") == true)
                found++;
            _endingStats.Text = $"{GameState.Instance?.StatsSummary() ?? string.Empty}\nEndings found: {found}/{RoomSevenEndings.Length + 1}";
            _endingStats.Visible = true;
            _endingTitle.Text = title;
            _endingCaption.Text = finalCaption;
            var finalTween = CreateTween();
            finalTween.SetPauseMode(Tween.TweenPauseMode.Process);
            finalTween.TweenProperty(_endingTitle, "modulate:a", 1f, 1.4f);
            finalTween.Parallel().TweenProperty(_endingCaption, "modulate:a", 1f, 1.4f);
            await ToSignal(finalTween, Tween.SignalName.Finished);
            _endingReturnButton.Visible = true;
            _endingReturnButton.GrabFocus();
        }
        catch (Exception ex)
        {
            Logger.Warning($"Ending interrupted: {ex.Message}");
            GameState.Instance?.FinishRun(_endingId);
            _endingTitle.Text = title;
            _endingCaption.Text = finalCaption;
            _endingTitle.Modulate = Colors.White;
            _endingCaption.Modulate = Colors.White;
            _endingReturnButton.Visible = true;
        }
    }

    private async System.Threading.Tasks.Task WaitForEndingAdvance(float seconds)
    {
        _endingAdvanceRequested = false;
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000f);
        while (Time.GetTicksMsec() < deadline && !_endingAdvanceRequested && !_endingSkipRequested)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _endingAdvanceRequested = false;
    }

    private void OnEndingReturnPressed()
    {
        if (!_endingPlaying)
            return;
        _endingPlaying = false;
        _endingTween?.Kill();
        _endingTween = null;
        _endingRoot.Visible = false;
        GetTree().Paused = false;
        AudioManager.Instance?.StopAmbience();
        // FinishRun already let go of the save. Do not SaveGame here.
        GetTree().ChangeSceneToFile(MainMenuScenePath);
    }

    // ---------------------------------------------------------- Mara's voice

    /// <summary>The blackout's own canvas: layer 1, built after the
    /// ambient life so the dark also covers the weather, but still under
    /// the speech bubble (2) and the HUD proper (90). All of its
    /// behaviour lives in <see cref="BlackoutOverlay"/>; this only
    /// mounts it.</summary>
    private void BuildBlackoutOverlay()
    {
        _blackoutLayer = new CanvasLayer { Name = "Blackout", Layer = 1 };
        AddChild(_blackoutLayer);
        _blackoutOverlay = new BlackoutOverlay();
        _blackoutLayer.AddChild(_blackoutOverlay);
    }

    private void BuildAmbientLife()
    {
        // Canvas layer 1: over the room (0), under the speech bubble (2)
        // and under every scrap of GameUI proper (90). By default, no
        // animated sprite ever clips across somebody's words.
        _ambientLayer = new CanvasLayer { Name = "AmbientLife", Layer = 1 };
        AddChild(_ambientLayer);

        _ambientRects = new TextureRect[AmbientPoolSize];
        for (int i = 0; i < AmbientPoolSize; i++)
        {
            var rect = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            _ambientRects[i] = rect;
            _ambientLayer.AddChild(rect);
        }
    }

    private Texture2D[] AmbientFrames(string effect)
    {
        if (_ambientFrameCache.TryGetValue(effect, out var cached))
            return cached;

        string[] paths = effect switch
        {
            "steam" => ["res://assets/images/ambient/steam_0.png", "res://assets/images/ambient/steam_1.png", "res://assets/images/ambient/steam_2.png"],
            "flame" => ["res://assets/images/ambient/flame_0.png", "res://assets/images/ambient/flame_1.png", "res://assets/images/ambient/flame_2.png"],
            "leaves" => ["res://assets/images/ambient/leaves_0.png", "res://assets/images/ambient/leaves_1.png", "res://assets/images/ambient/leaves_2.png"],
            "rain" => ["res://assets/images/ambient/rain_0.png", "res://assets/images/ambient/rain_1.png", "res://assets/images/ambient/rain_2.png"],
            "dust" => ["res://assets/images/ambient/dust_0.png", "res://assets/images/ambient/dust_1.png", "res://assets/images/ambient/dust_2.png"],
            "moth" => ["res://assets/images/ambient/moth_0.png", "res://assets/images/ambient/moth_1.png", "res://assets/images/ambient/moth_2.png"],
            "branch" => ["res://assets/images/ambient/branch.png"],
            _ => ["res://assets/images/ambient/glow.png"],
        };
        var frames = new Texture2D[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            frames[i] = ResourceLoader.Exists(paths[i]) ? GD.Load<Texture2D>(paths[i]) : null;
        _ambientFrameCache[effect] = frames;
        return frames;
    }

    private static string AmbientSceneFileName(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    private readonly Dictionary<string, CanvasItem> _roomNodeCache = new();

    private CanvasItem FindRoomCanvasItem(string path)
    {
        if (_roomNodeCache.TryGetValue(path, out var cached)
            && GodotObject.IsInstanceValid(cached))
            return cached;
        var node = SceneManager.Instance?.CurrentScene?.GetNodeOrNull<CanvasItem>(path);
        if (node != null)
            _roomNodeCache[path] = node;
        return node;
    }

    /// <summary>Is this TileMap examine layer the one currently showing?
    /// ExamineHelper shows/hides by modulate alpha, and layers advanced
    /// past are freed outright — both read as "not showing" here.</summary>
    private bool RoomLayerShowing(string path)
    {
        var item = FindRoomCanvasItem(path);
        return item != null && item.Modulate.A > 0.5f && item.SelfModulate.A > 0.5f;
    }

    /// <summary>Polled scene watch (a UI-context lag on the exact frame of
    /// a scene change can never eat a room's weather).</summary>
    private void WatchAmbientScene()
    {
        string file = AmbientSceneFileName(SceneManager.CurrentScenePath);
        if (string.IsNullOrEmpty(file) || file == _ambientSceneFile)
            return;
        if (_context != UiContext.Game)
            return; // unspent — retried next frame, once we're in the game
        _ambientSceneFile = file;
        _roomNodeCache.Clear(); // last room's layers are freed; drop their wrappers
        _ambientActive = AmbientByScene.TryGetValue(file, out var specs)
            ? specs
            : System.Array.Empty<AmbientSpec>();
    }

    private void HideAmbientRects()
    {
        if (_ambientRects == null)
            return;
        foreach (var rect in _ambientRects)
        {
            if (rect != null)
                rect.Visible = false;
        }
    }

    private void UpdateAmbientLife(double delta)
    {
        WatchAmbientScene();
        if (_ambientRects == null)
            return;

        bool show = _context == UiContext.Game
            && !SceneManager.IsChanging // rain does not fall on the dark between rooms
            && !_cutscenePlaying && !_endingPlaying && !_shatterPlaying
            && _ambientActive.Length > 0
            // While her eyes are still closed, no weather over the black.
            && !(_ambientSceneFile == "bedroom_prologue.tscn"
                && GameState.Instance?.HasFlag("prologue_awake") != true)
            // And once the wind has taken the sitting-room fire, the
            // flames are the first thing gone — before any dark has
            // time to close — in the real room and the remembered
            // one alike, until something lights them again.
            && !((_ambientSceneFile == "room_2.tscn"
                    || _ambientSceneFile == "difference_investigation.tscn")
                && (GameState.Instance?.HasFlag("difference_fire_out") ?? false));
        if (!show)
        {
            HideAmbientRects();
            return;
        }

        // Reduce Motion keeps the weather but holds it perfectly still.
        bool frozen = Settings.ReduceMotionOrDefault();
        if (!frozen && !GetTree().Paused)
            _ambientTime += (float)delta;

        Vector2 view = GetViewport().GetVisibleRect().Size;
        float scale = view.Y / 648f; // specs are authored at 1152x648
        for (int i = 0; i < _ambientRects.Length; i++)
        {
            var rect = _ambientRects[i];
            if (i >= _ambientActive.Length)
            {
                rect.Visible = false;
                continue;
            }

            var spec = _ambientActive[i];
            if (spec.CupNodePath != null && !RoomLayerShowing(spec.CupNodePath))
            {
                rect.Visible = false;
                continue;
            }
            string effect = spec.Effect;
            var frames = AmbientFrames(effect);
            int frame = 0;
            if (frames.Length > 1 && !frozen)
            {
                int step = (int)((_ambientTime + spec.Phase) * spec.Fps);
                frame = AmbientPingPong[Mathf.Abs(step) % AmbientPingPong.Length] % frames.Length;
            }
            var tex = frame < frames.Length ? frames[frame] : null;
            if (tex == null)
            {
                rect.Visible = false;
                continue;
            }

            float w = spec.W, h = spec.H;
            float aspect = tex.GetSize().X / Mathf.Max(tex.GetSize().Y, 1f);
            if (w <= 0f && h > 0f) w = h * aspect;
            else if (h <= 0f && w > 0f) h = w / aspect;
            w *= scale;
            h *= scale;

            rect.Texture = tex;
            rect.TextureFilter = effect == "glow"
                ? CanvasItem.TextureFilterEnum.Linear
                : CanvasItem.TextureFilterEnum.Nearest;
            rect.Size = new Vector2(w, h);
            rect.PivotOffset = new Vector2(w * spec.PivotX, 0f);
            var pos = new Vector2(
                spec.Cx * view.X - w / 2f, spec.Cy * view.Y - h / 2f);
            if (spec.OrbitRx > 0f && !frozen)
            {
                // A moth's errand: two sines arguing, never a clean circle.
                float t = _ambientTime;
                pos.X += (spec.OrbitRx * Mathf.Sin(t * 1.9f + spec.Phase)
                    + spec.OrbitRx * 0.35f * Mathf.Sin(t * 4.7f + spec.Phase * 2.1f)) * scale;
                pos.Y += (spec.OrbitRy * Mathf.Sin(t * 2.6f + spec.Phase * 1.3f)
                    + spec.OrbitRy * 0.4f * Mathf.Cos(t * 5.3f + spec.Phase)) * scale;
            }
            rect.Position = pos;

            float alpha = spec.Alpha;
            if (spec.Pulse > 0f && !frozen)
                alpha += spec.Pulse * Mathf.Sin(_ambientTime * spec.PulseSpeed + spec.Phase);
            rect.Modulate = new Color(spec.Tint, Mathf.Clamp(alpha, 0f, 1f));
            rect.Rotation = spec.SwayDegrees > 0f && !frozen
                ? Mathf.DegToRad(spec.SwayDegrees * Mathf.Sin(_ambientTime * spec.SwaySpeed + spec.Phase))
                : 0f;
            rect.Visible = true;
        }
    }

    private void BuildFragmentHeld()
    {
        _heldRoot = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _heldRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        // Draw the hand and held item immediately before the room's native
        // blackout pass. The real beam then falls over them in its normal
        // draw order; no inspection-only filter touches the room.
        _heldSceneRoot = new Control
        {
            Name = "HeldItemSceneLayer",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _heldSceneRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _blackoutLayer.AddChild(_heldSceneRoot);
        if (_blackoutOverlay != null)
            _blackoutLayer.MoveChild(_heldSceneRoot, _blackoutOverlay.GetIndex());

        _heldHand = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/images/hands/palm.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _heldSceneRoot.AddChild(_heldHand);

        _heldIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspect,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _heldSceneRoot.AddChild(_heldIcon);

        // The native blackout canvas is already drawn over this layer in
        // rooms that use it. The under-house rooms draw darkness beneath UI,
        // so their real beam position also drives a local-only mask on these
        // two sprites (never on the inspection background).
        var heldLightShader = GD.Load<Shader>(HeldInspectionLightShaderPath);
        if (heldLightShader != null)
        {
            _heldInspectionLightMaterial = new ShaderMaterial { Shader = heldLightShader };
            _heldHand.Material = _heldInspectionLightMaterial;
            _heldIcon.Material = _heldInspectionLightMaterial;
        }

        _heldName = MakeLabel(string.Empty, 30, new Color(0.97f, 0.9f, 0.76f));
        _heldName.HorizontalAlignment = HorizontalAlignment.Center;
        _heldName.MouseFilter = Control.MouseFilterEnum.Ignore;
        _heldRoot.AddChild(_heldName);

        _heldLine = MakeLabel(string.Empty, 24, new Color(0.93f, 0.88f, 0.79f));
        _heldLine.HorizontalAlignment = HorizontalAlignment.Center;
        _heldLine.AutowrapMode = TextServer.AutowrapMode.Word;
        _heldLine.MouseFilter = Control.MouseFilterEnum.Ignore;
        _heldRoot.AddChild(_heldLine);

        _heldHint = MakeLabel("click — put it in the bag", 20, new Color(0.98f, 0.92f, 0.78f));
        _heldHint.HorizontalAlignment = HorizontalAlignment.Center;
        _heldHint.MouseFilter = Control.MouseFilterEnum.Ignore;
        _heldRoot.AddChild(_heldHint);

        // These words float over the room itself, bright kitchens included.
        foreach (var label in new[] { _heldName, _heldLine, _heldHint })
        {
            label.AddThemeConstantOverride("outline_size", 8);
            label.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.035f, 0.03f, 0.85f));
        }

        AddChild(_heldRoot);
    }

    /// <summary>Back at the menu: nothing in hand, nothing waiting to be, and
    /// no input held for it, whatever the run was in the middle of.</summary>
    private void ForgetHeldMoments()
    {
        _heldBaselineSynced = _heldItemBaselineSynced = false;
        _toastUntilMsec = 0;
        if (_toastLabel != null)
            _toastLabel.Visible = false;
        if (_toastPanel != null)
            _toastPanel.Visible = false;
        _heldPending = -1;
        _heldItemQueue.Clear();
        _heldInspectOnDismiss = null;
        _heldTween?.Kill();
        if (_heldBusy)
            Dialogue.EndInputBlock();
        _heldBusy = _heldShowing = _heldShowingItem = false;
        _heldCurrentItem = null;
        if (_heldRoot != null)
            _heldRoot.Visible = false;
        if (_heldSceneRoot != null)
            _heldSceneRoot.Visible = false;
    }

    private void ShowFragmentHeld(int index)
    {
        if (_heldRoot == null)
            return;

        _heldSeen[index] = true;
        _heldPending = -1;
        _heldShowingItem = false;
        _heldCurrentItem = null;
        ShowHeldPickup(GameState.ShardTitles[index], BagIconPaths[index], HeldFragmentLines[index],
            firstPickup: true);
    }

    private void ShowPracticalHeld(HeldPracticalDefinition item)
    {
        if (_heldRoot == null || item == null)
            return;

        _heldItemSeen.Add(item.Flag);
        _heldItemQueue.Remove(item);
        _heldShowingItem = true;
        _heldCurrentItem = item;
        ShowHeldPickup(item.Name, item.IconPath, item.Line,
            itemId: item.Flag, firstPickup: true);
    }

    private void ShowHeldPickup(string title, string iconPath, string line,
        string itemId = null, bool firstPickup = false)
    {
        if (_heldRoot == null)
            return;

        // Taken out again while the last thing was still sinking into the bag:
        // that one never got to give the input back, so this one inherits it.
        if (!_heldBusy)
            Dialogue.BeginInputBlock();
        if (_maraAsideLabel != null)
            _maraAsideLabel.Visible = false; // both would sit on the same line
        _heldShowing = true;
        _heldBusy = true;
        _heldPhase = 0;
        _heldAge = 0f;
        _heldItemId = itemId ?? string.Empty;
        _heldFirstPickup = firstPickup;
        _heldTorchLit = false;

        Vector2 view = GetViewport().GetVisibleRect().Size;
        float cx = view.X / 2f;

        // First it is simply in her hand; the words come with the second
        // beat, when she lifts it to the light (AdvanceHeldToShowcase).
        _heldName.Text = title;
        _heldName.Position = new Vector2(cx - 380f, view.Y * 0.13f);
        _heldName.Size = new Vector2(760f, 44f);
        _heldName.Modulate = new Color(1, 1, 1, 0);

        _heldLine.Text = line;
        _heldLine.Position = new Vector2(cx - 380f, view.Y * 0.68f);
        _heldLine.Size = new Vector2(760f, 96f);
        _heldLine.Modulate = new Color(1, 1, 1, 0);

        _heldHint.Text = "click";
        _heldHint.Position = new Vector2(cx - 380f, view.Y * 0.835f);
        _heldHint.Size = new Vector2(760f, 30f);
        _heldHint.Modulate = new Color(1, 1, 1, 0);

        // The hand rises into frame from below, the fragment already
        // resting in the palm, close enough to touch.
        // Match the smaller hand used in the first-door held-item cutscene.
        float handW = 370f;
        float handH = handW * HeldHandAspect;
        Vector2 handRest = new Vector2(cx - handW / 2f, view.Y - handH * 0.92f);
        _heldHand.Size = new Vector2(handW, handH);
        _heldHand.Position = handRest + new Vector2(0f, 180f);
        _heldHand.Modulate = Colors.White;
        _heldHand.Visible = true;

        Vector2 palm = handRest + new Vector2(handW * HeldPalmX, handH * HeldPalmY);
        _heldIcon.Texture = GD.Load<Texture2D>(iconPath);
        _heldIcon.Size = new Vector2(300f, 300f);
        _heldIcon.PivotOffset = new Vector2(150f, 150f);
        _heldIcon.Scale = new Vector2(0.55f, 0.55f);
        _heldIcon.Position = palm - _heldIcon.PivotOffset + new Vector2(0f, 180f);

        // Blackout light is earned, then aimed by the player.
        // UpdateHeldTorchLighting owns the whole question: until
        // Dad's flashlight has actually been clicked into the Bag
        // (its own first held moment included), there is no beam,
        // no warm glow and no lit hand here. Once it is bagged,
        // the actual scene beam decides whether her hand and its object are lit.
        _heldIcon.Modulate = Colors.White;
        UpdateHeldTorchLighting();
        _heldHint.Text = _heldTorchLit
            ? "move mouse — aim Dad's torch · click"
            : "click";

        _heldRoot.Modulate = new Color(1, 1, 1, 0);
        _heldRoot.Visible = true;
        _heldSceneRoot.Modulate = new Color(1, 1, 1, 0);
        _heldSceneRoot.Visible = true;
        UpdateHeldTorchLighting();
        AudioManager.Play(Sfx.PhotoPickup, -12f);

        _heldTween?.Kill();
        _heldTween = CreateTween();
        _heldTween.SetParallel(true);
        _heldTween.TweenProperty(_heldRoot, "modulate:a", 1f, 0.4f);
        _heldTween.TweenProperty(_heldSceneRoot, "modulate:a", 1f, 0.4f);
        _heldTween.TweenProperty(_heldHand, "position", handRest, 0.65f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _heldTween.TweenProperty(_heldIcon, "position", palm - _heldIcon.PivotOffset, 0.65f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _heldTween.TweenProperty(_heldHint, "modulate:a", 0.75f, 0.4f).SetDelay(0.55f);
    }

    /// <summary>Second beat: the hand lowers away and the fragment is held
    /// up large — title, one line of Mara, then a click bags it.</summary>
    private void AdvanceHeldToShowcase()
    {
        if (!_heldShowing || _heldPhase != 0 || _heldRoot == null)
            return;
        _heldPhase = 1;
        _heldAge = 0f;
        AudioManager.Play(_heldShowingItem ? Sfx.KeyType : Sfx.ShardCollect,
            _heldShowingItem ? -10f : -7f, _heldShowingItem ? 1.05f : 1f);

        Vector2 view = GetViewport().GetVisibleRect().Size;
        float cx = view.X / 2f;
        _heldHint.Text = _heldTorchLit
            ? "move mouse — aim Dad's torch · click — put it in the bag"
            : "click — put it in the bag";

        // The wrist stays planted; the scene's flashlight circle is
        // aimed independently and only brightens the hand when it lands.

        _heldTween?.Kill();
        _heldTween = CreateTween();
        _heldTween.SetParallel(true);
        _heldTween.TweenProperty(_heldHand, "position:y", _heldHand.Position.Y + 240f, 0.5f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        _heldTween.TweenProperty(_heldHand, "modulate:a", 0f, 0.5f);
        _heldTween.TweenProperty(_heldIcon, "position",
                new Vector2(cx - 150f, view.Y * 0.42f - 150f), 0.55f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _heldTween.TweenProperty(_heldIcon, "scale", Vector2.One, 0.55f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _heldTween.TweenProperty(_heldName, "modulate:a", 1f, 0.4f).SetDelay(0.15f);
        _heldTween.TweenProperty(_heldLine, "modulate:a", 1f, 0.4f).SetDelay(0.2f);
        _heldTween.TweenProperty(_heldHint, "modulate:a", 0.75f, 0.4f).SetDelay(0.3f);
    }

    private void DismissFragmentHeld()
    {
        if (!_heldShowing || _heldRoot == null)
            return;
        _heldShowing = false;
        _heldTorchLit = false;
        AudioManager.Play(_heldShowingItem ? Sfx.DrawerClose : Sfx.ShardPlace, -9f,
            _heldShowingItem ? 1.12f : 1f);

        // The icon's visual centre is Position + PivotOffset; land that
        // centre on the bag as it shrinks away into it.
        Vector2 bagCenter = _bagButton != null
            ? _bagButton.GetGlobalRect().GetCenter()
            : new Vector2(GetViewport().GetVisibleRect().Size.X - 60f, 60f);

        _heldTween?.Kill();
        _heldTween = CreateTween();
        _heldTween.SetParallel(true);
        _heldTween.TweenProperty(_heldIcon, "position",
                bagCenter - _heldIcon.PivotOffset, 0.55f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        _heldTween.TweenProperty(_heldIcon, "scale", new Vector2(0.12f, 0.12f), 0.55f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        _heldTween.TweenProperty(_heldRoot, "modulate:a", 0f, 0.55f);
        _heldTween.TweenProperty(_heldSceneRoot, "modulate:a", 0f, 0.55f);
        _heldTween.Chain().TweenCallback(Callable.From(() =>
        {
            if (_heldRoot != null)
                _heldRoot.Visible = false;
            if (_heldSceneRoot != null)
                _heldSceneRoot.Visible = false;
            _heldBusy = false; // bagged — the house may move on now
            _heldShowingItem = false;
            _heldCurrentItem = null;
            _heldItemId = string.Empty;
            _heldFirstPickup = false;
            _heldTorchLit = false;
            Dialogue.EndInputBlock();
            SceneManager.ResumeDeferredSceneChange();
            // A bag inspect may owe the room something once the
            // thing is away again (the negatives' steadiness).
            var afterInspect = _heldInspectOnDismiss;
            _heldInspectOnDismiss = null;
            afterInspect?.Invoke();
        }));
    }

    /// <summary>Has Dad's flashlight actually reached the Bag, in
    /// the sense the held moment itself uses? Its item flag goes
    /// up in the cabinet when Mara clicks it on, but while the
    /// flashlight is still queued for — or sitting in — its own
    /// first "click, and it flies to the bag" moment, it is in
    /// her hand, not in the Bag yet.</summary>
    private bool FlashlightInBagForHeldMoment(GameState gs)
    {
        if (gs == null || !gs.HasFlag("item_flashlight"))
            return false;
        if (_heldFirstPickup && _heldItemId == "item_flashlight")
            return false;
        if (_heldCurrentItem != null && _heldCurrentItem.Flag == "item_flashlight")
            return false;
        foreach (var queued in _heldItemQueue)
        {
            if (queued.Flag == "item_flashlight")
                return false;
        }
        return true;
    }

    /// <summary>Read the same beam position and radius the active dark
    /// scene uses so any held-sprite shading stays locked to that beam.</summary>
    private bool TryGetMainFlashlightBeam(out Vector2 centre, out float radius)
    {
        var gs = GameState.Instance;
        centre = GetViewport().GetMousePosition();
        radius = gs?.HasFlag("basement_battery_taken") == true ? 198f : 152f;
        if (gs == null || !FlashlightInBagForHeldMoment(gs) ||
            !gs.HasFlag("item_flashlight"))
            return false;

        Node activeRoom = SceneManager.Instance?.CurrentScene;
        if (activeRoom is HedgeMaze maze)
        {
            centre = GetViewport().GetCanvasTransform() * maze.FlashlightBeamPosition;
            radius = maze.FlashlightBeamRadius;
            return maze.FlashlightBeamActive;
        }
        if (!gs.FlashlightLightVisible ||
            (gs.HasFlag("house_flashlight_off") && !(gs.DevToolsEnabled && gs.DevFreeFlashlight)))
            return false;
        Transform2D worldToViewport = GetViewport().GetCanvasTransform();
        if (activeRoom is Basement basement)
        {
            centre = worldToViewport * basement.FlashlightBeamPosition;
            radius = basement.FlashlightBeamRadius;
            return true;
        }
        if (activeRoom is VentCrawl vent)
        {
            centre = worldToViewport * vent.FlashlightBeamPosition;
            radius = vent.FlashlightBeamRadius;
            return true;
        }

        string sceneFile = SceneFileName(SceneManager.CurrentScenePath);
        if (gs.HasFlag("blackout_active") && !gs.HasFlag("blackout_flickering") &&
            sceneFile is "room_1.tscn" or "room_2.tscn" or "room_3.tscn" or
                "room_4.tscn" or "room_5.tscn" or "journey_to_room_2.tscn" or
                "journey_to_room_3.tscn" or "journey_to_room_4.tscn")
        {
            centre = _blackoutOverlay?.FlashlightBeamPosition ?? centre;
            radius = _blackoutOverlay?.FlashlightBeamRadius ?? radius;
            return true;
        }

        return false;
    }

    /// <summary>Track the actual room beam for both the inspection hint
    /// and the held sprites. The blackout canvas naturally falls over the
    /// hand and item in its rooms; under the house, where the scene's dark
    /// is behind GameUI, a matching local mask shades only those sprites.</summary>
    private void UpdateHeldTorchLighting()
    {
        if (_heldHand == null || _heldIcon == null)
            return;

        var gs = GameState.Instance;
        bool blackoutDark = gs != null && gs.HasFlag("blackout_active") &&
            !gs.HasFlag("backup_power_on");
        string sceneFile = SceneFileName(SceneManager.CurrentScenePath);
        bool placeDark = sceneFile is
            "basement.tscn" or "vent_crawl.tscn" or "breaker_box.tscn" or "hedge_maze.tscn";
        bool beamActive = TryGetMainFlashlightBeam(out Vector2 centre, out float radius);
        _heldTorchLit = (blackoutDark || placeDark) && beamActive && _heldShowing;

        if (_heldInspectionLightMaterial == null)
            return;

        Node activeRoom = SceneManager.Instance?.CurrentScene;
        bool sceneDarknessSitsBehindUi = activeRoom is Basement or VentCrawl or HedgeMaze;
        Vector2 viewSize = GetViewport().GetVisibleRect().Size;
        bool applyLocalDarkness = (_heldSceneRoot?.Visible ?? false) && sceneDarknessSitsBehindUi &&
            viewSize.X > 0f && viewSize.Y > 0f;
        bool flashlightOn = applyLocalDarkness && beamActive;
        float shadowBrightness = activeRoom is HedgeMaze ? 0.15f
            : activeRoom is VentCrawl ? 0.048f : 0.072f;
        float penumbraBrightness = activeRoom is HedgeMaze ? 0.58f
            : activeRoom is VentCrawl ? 0.32f : 0.4f;

        _heldInspectionLightMaterial.SetShaderParameter("darkness_active", applyLocalDarkness);
        _heldInspectionLightMaterial.SetShaderParameter("beam_active", flashlightOn);
        Vector2 shaderViewSize = new(
            Mathf.Max(viewSize.X, 1f), Mathf.Max(viewSize.Y, 1f));
        _heldInspectionLightMaterial.SetShaderParameter("beam_center_uv", new Vector2(
            Mathf.Clamp(centre.X / shaderViewSize.X, 0f, 1f),
            Mathf.Clamp(centre.Y / shaderViewSize.Y, 0f, 1f)));
        _heldInspectionLightMaterial.SetShaderParameter("viewport_size", shaderViewSize);
        _heldInspectionLightMaterial.SetShaderParameter("beam_radius", radius);
        _heldInspectionLightMaterial.SetShaderParameter("penumbra_width", 58f);
        _heldInspectionLightMaterial.SetShaderParameter("shadow_brightness", shadowBrightness);
        _heldInspectionLightMaterial.SetShaderParameter("penumbra_brightness", penumbraBrightness);
    }

    private void UpdateFragmentHeld(double delta)
    {
        if (_heldBusy)
        {
            _heldAge += (float)delta;
            if (_heldSceneRoot?.Visible ?? false)
                UpdateHeldTorchLighting();
            return;
        }

        DetectNewFragments();
        DetectNewPracticalItems();
        if (!HeldMomentCanShow())
            return;

        // A fragment and the practical thing kept with it are shown in
        // the order Mara earned them: memory first, then the weight in
        // her hand. Each must be clicked into the bag before the next.
        if (_heldPending >= 0)
            ShowFragmentHeld(_heldPending);
        else if (_heldItemQueue.Count > 0)
            ShowPracticalHeld(_heldItemQueue[0]);
    }

    private void DetectNewFragments()
    {
        var gs = GameState.Instance;
        if (gs == null || _context != UiContext.Game)
            return;

        // First sight of a (re)started run: whatever she already carries
        // is old news — only fragments earned from here get the moment.
        if (!_heldBaselineSynced)
        {
            for (int i = 0; i < _heldSeen.Length; i++)
                _heldSeen[i] = gs.IsShardRecovered(i);
            _heldBaselineSynced = true;
            return;
        }

        for (int i = 0; i < _heldSeen.Length; i++)
        {
            bool recovered = gs.IsShardRecovered(i);
            if (!recovered)
            {
                _heldSeen[i] = false; // a fresh run forgets with her
                if (_heldPending == i)
                    _heldPending = -1;
            }
            else if (!_heldSeen[i] && _heldPending < 0)
                _heldPending = i;
        }
    }

    private void DetectNewPracticalItems()
    {
        var gs = GameState.Instance;
        if (gs == null || _context != UiContext.Game)
            return;

        if (!_heldItemBaselineSynced)
        {
            _heldItemSeen.Clear();
            _heldItemQueue.Clear();
            foreach (var item in HeldPracticalDefinitions)
            {
                if (gs.HasFlag(item.Flag))
                    _heldItemSeen.Add(item.Flag);
            }
            _heldItemBaselineSynced = true;
            return;
        }

        foreach (var item in HeldPracticalDefinitions)
        {
            if (!gs.HasFlag(item.Flag))
            {
                // A fresh run forgets with her; a moment not yet shown
                // for a thing she no longer has is forgotten too.
                _heldItemSeen.Remove(item.Flag);
                _heldItemQueue.Remove(item);
                continue;
            }

            if (_heldItemSeen.Contains(item.Flag) || _heldCurrentItem == item ||
                _heldItemQueue.Contains(item))
                continue;

            _heldItemQueue.Add(item);
        }
    }

    private bool HeldMomentCanShow() =>
        !GetTree().Paused && !Dialogue.IsShowing && !AnyPanelOpen()
        && !_cutscenePlaying && !_endingPlaying && !_shatterPlaying;

    /// <summary>Asked by SceneManager before it honours a scene change:
    /// is a fragment still owed its moment (waiting to be picked up, or
    /// already in her hand / flying to the bag)? If so the change is
    /// deferred and resumed when the bag closes over it. Detection runs
    /// here too, so a fragment collected and left behind in the very same
    /// breath (Room 4's door) is still caught. Outside ordinary play —
    /// menus, pause, cutscenes, endings — the answer is always no: the
    /// house is never held hostage.</summary>
    public bool IsHeldMomentPending()
    {
        if (_heldBusy)
            return true;
        if (_context != UiContext.Game || GetTree().Paused
            || _cutscenePlaying || _endingPlaying || _shatterPlaying)
            return false;
        DetectNewFragments();
        DetectNewPracticalItems();
        return _heldPending >= 0 || _heldItemQueue.Count > 0;
    }

    private void BuildMaraAside()
    {
        _maraAsideLabel = MakeLabel(string.Empty, 21, new Color(0.95f, 0.9f, 0.8f));
        _maraAsideLabel.AnchorLeft = 0.5f;
        _maraAsideLabel.AnchorRight = 0.5f;
        _maraAsideLabel.AnchorTop = 1f;
        _maraAsideLabel.AnchorBottom = 1f;
        _maraAsideLabel.OffsetLeft = -460;
        _maraAsideLabel.OffsetRight = 460;
        // Above the close-ups' own captions, which sit just over the MEMORY tab.
        _maraAsideLabel.OffsetTop = -126;
        _maraAsideLabel.OffsetBottom = -80;
        _maraAsideLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _maraAsideLabel.VerticalAlignment = VerticalAlignment.Center;
        _maraAsideLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        _maraAsideLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _maraAsideLabel.Modulate = new Color(1, 1, 1, 0);

        var chip = new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.035f, 0.03f, 0.72f),
            BorderColor = new Color(0.78f, 0.66f, 0.46f, 0.4f),
        };
        chip.SetBorderWidthAll(1);
        chip.SetCornerRadiusAll(4);
        chip.ContentMarginLeft = 14;
        chip.ContentMarginRight = 14;
        chip.ContentMarginTop = 6;
        chip.ContentMarginBottom = 6;
        _maraAsideLabel.AddThemeStyleboxOverride("normal", chip);
        _hud.AddChild(_maraAsideLabel);
    }

    /// <summary>Mara, thinking out loud — a caption in her own voice that
    /// never takes the controls away from the player.</summary>
    private void ShowMaraAside(string line)
    {
        if (_maraAsideLabel == null || string.IsNullOrWhiteSpace(line))
            return;

        _maraAsideTween?.Kill();
        _maraAsideLabel.Text = line;
        _maraAsideLabel.Visible = true;
        _maraAsideLabel.Modulate = new Color(1, 1, 1, 0);
        _maraAsideTween = CreateTween();
        _maraAsideTween.TweenProperty(_maraAsideLabel, "modulate:a", 1f, 0.3f);
        _maraAsideTween.TweenInterval(2.6f);
        _maraAsideTween.TweenProperty(_maraAsideLabel, "modulate:a", 0f, 0.7f);
    }

    private void UpdateMaraAsides(double delta)
    {
        _asideCooldown = Mathf.Max(0f, _asideCooldown - (float)delta);

        var gs = GameState.Instance;
        if (gs == null || _context != UiContext.Game)
            return;

        int examines = gs.ExaminesPerformed;
        if (_lastExaminesPerformed < 0 || examines < _lastExaminesPerformed)
        {
            _lastExaminesPerformed = examines;
            return;
        }
        if (examines == _lastExaminesPerformed)
            return;

        // Something was just looked at. Wait until Mara can be heard — the
        // look's own words finished, no panel up — then let her mutter.
        if (GetTree().Paused || Dialogue.IsShowing || AnyPanelOpen() || _heldBusy ||
            _cutscenePlaying || _endingPlaying || _shatterPlaying)
            return;

        _lastExaminesPerformed = examines;
        if (_asideCooldown > 0f)
            return;
        if (_asideRandom.NextDouble() > 0.55)
        {
            _asideCooldown = 10f;
            return;
        }

        string line = NextAsideLine(GameState.CurrentRoomName());
        if (line == null)
            return;
        ShowMaraAside(line);
        _asideCooldown = 35f;
    }

    private string NextAsideLine(string room)
    {
        room ??= string.Empty;
        if (_asideBag.Count == 0 || _asideBagRoom != room)
        {
            _asideBagRoom = room;
            _asideBag.Clear();
            _asideBag.AddRange(GenericAsideLines);
            _asideBag.AddRange(room switch
            {
                "Room1" => Room1AsideLines,
                "Room2" => Room2AsideLines,
                "Room3" => Room3AsideLines,
                "Room4" => Room4AsideLines,
                "Room5" => Room5AsideLines,
                "Room6" => Room6AsideLines,
                "Room7" => Room7AsideLines,
                _ => System.Array.Empty<string>(),
            });
            for (int i = _asideBag.Count - 1; i > 0; i--)
            {
                int j = _asideRandom.Next(i + 1);
                (_asideBag[i], _asideBag[j]) = (_asideBag[j], _asideBag[i]);
            }
        }

        if (_asideBag.Count == 0)
            return null;
        int last = _asideBag.Count - 1;
        string line = _asideBag[last];
        _asideBag.RemoveAt(last);
        return line;
    }

    private static string RoomEntryFlag(string roomKey) => $"room_entry_monologue_{roomKey}";

    private static string RandomRoomFlashChoiceFlag(string roomKey) => $"random_room_flash_choice_{roomKey}";

    private static string SceneFileName(string scenePath)
    {
        if (string.IsNullOrWhiteSpace(scenePath))
            return string.Empty;
        int slash = scenePath.LastIndexOf('/');
        return slash >= 0 ? scenePath.Substring(slash + 1) : scenePath;
    }

    private static string ArrivalParentRoomKey(string roomKey) => roomKey switch
    {
        "Room1Puzzle" => "Room1",
        "Room2Puzzle" => "Room2",
        "Room4Flashback" => "Room4",
        "ApartmentNow" => "Room5",
        _ => roomKey,
    };

    private static bool IsArrivalAlreadyUnderway(GameState gs, string roomKey)
    {
        RoomExamineTracker.GetRoomProgress(roomKey, out int done, out int total, out _);
        if (total > 0 && done > 0)
            return true;
        if (gs.IsRoomCompleted(ArrivalParentRoomKey(roomKey)))
            return true;

        return roomKey switch
        {
            "Room1Puzzle" => gs.IsShardRecovered(0),
            "Room2Puzzle" => gs.IsShardRecovered(1),
            "Room7" => gs.CountPlaced() > 0 || !string.IsNullOrWhiteSpace(gs.CompletedEnding),
            _ => false,
        };
    }

    /// <summary>Choose — once, and saved with the run — which non-kitchen
    /// main room will briefly lose its colour and show Mara everything in
    /// it. Choosing on the first eligible threshold keeps older saves in
    /// the game: rooms already entered or underway drop out, leaving the
    /// current and later rooms as the little deck.</summary>
    private string EnsureRandomRoomFlashChoice(GameState gs, string currentRoomKey)
    {
        foreach (string room in RandomRoomFlashRooms)
        {
            if (gs.HasFlag(RandomRoomFlashChoiceFlag(room)))
                return room;
        }

        if (gs.HasFlag(RandomRoomFlashSeenFlag) ||
            System.Array.IndexOf(RandomRoomFlashRooms, currentRoomKey) < 0)
            return null;

        var candidates = new List<string>();
        foreach (string room in RandomRoomFlashRooms)
        {
            bool underway = IsArrivalAlreadyUnderway(gs, room);
            if (room == currentRoomKey)
            {
                if (!underway)
                    candidates.Add(room);
            }
            else if (!underway && !gs.HasFlag(RoomEntryFlag(room)))
            {
                candidates.Add(room);
            }
        }

        if (candidates.Count == 0)
            return null;

        string chosen = candidates[_asideRandom.Next(candidates.Count)];
        gs.SetFlag(RandomRoomFlashChoiceFlag(chosen), save: false);
        gs.SaveGame($"random room flash chosen: {chosen}");
        return chosen;
    }

    private void SetRoomFlashAmount(float amount)
    {
        _corruptionMaterial?.SetShaderParameter("flashback", Mathf.Clamp(amount, 0f, 1f));
    }

    /// <summary>The lockpick Clarity rewind is watched in true
    /// black-and-white from the snapping lock all the way back to
    /// the kitchen. It borrows the room-flash monochrome for that
    /// one backwards run and hands the colour back on arrival.</summary>
    public void SetMonochromeFlashback(float amount) => SetRoomFlashAmount(amount);

    private async Task WaitArrivalSeconds(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private bool StillInArrivalScene(string scenePath) =>
        IsInsideTree() && SceneManager.CurrentScenePath == scenePath;

    /// <summary>First-entry room voice, plus the once-per-run monochrome
    /// flash. The flash rings everything still to be faced for a few
    /// seconds — a memory accidentally pointing — then gives the room its
    /// colour back before Mara names where she is.</summary>
    private async Task PlayRoomArrivalAsync(string scenePath)
    {
        if (_roomArrivalPlaying || _cutscenePlaying || _endingPlaying || _shatterPlaying)
            return;
        if (!RoomEntryMonologuesByScene.TryGetValue(SceneFileName(scenePath), out var entry))
            return;

        var gs = GameState.Instance;
        if (gs == null)
            return;

        // With too much of the day lost there is nothing left to decide in the
        // last room, and Room 7 says so itself.
        if (gs.LostFragmentCount >= MazeStory.TooManyLost && SceneFileName(scenePath) == "room_7.tscn")
            return;

        string roomKey = entry.RoomKey;
        string entryFlag = RoomEntryFlag(roomKey);
        bool entrySeen = gs.HasFlag(entryFlag);
        bool underway = IsArrivalAlreadyUnderway(gs, roomKey);
        string flashRoom = EnsureRandomRoomFlashChoice(gs, roomKey);
        bool playFlash = flashRoom == roomKey
            && !gs.HasFlag(RandomRoomFlashSeenFlag)
            && !gs.IsRoomCompleted(ArrivalParentRoomKey(roomKey));

        if (!playFlash && (entrySeen || underway))
        {
            if (!entrySeen)
            {
                gs.SetFlag(entryFlag, save: false);
                gs.SaveGame($"room entry already underway: {roomKey}");
            }
            return;
        }

        _roomArrivalPlaying = true;
        try
        {
            await WaitArrivalSeconds(0.35f);
            if (!StillInArrivalScene(scenePath))
                return;

            if (playFlash)
            {
                await PlayRandomRoomFlashAsync(scenePath);
                if (!StillInArrivalScene(scenePath))
                    return;
                gs.SetFlag(RandomRoomFlashSeenFlag, save: false);
                gs.SaveGame($"random room flash seen: {roomKey}");
            }

            if (!gs.HasFlag(entryFlag) && !underway)
            {
                foreach (string line in entry.Lines)
                {
                    await Dialogue.ShowText(this, line, 5.2f, 576f, 324f, fontSize: 24);
                    if (!StillInArrivalScene(scenePath))
                        return;
                }
                gs.SetFlag(entryFlag, save: false);
                gs.SaveGame($"room entry monologue: {roomKey}");
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"[GameUI] Room arrival interrupted: {ex.Message}");
        }
        finally
        {
            SetRoomFlashAmount(0f);
            _roomArrivalPlaying = false;
        }
    }

    private async Task PlayRandomRoomFlashAsync(string scenePath)
    {
        Dialogue.BeginInputBlock();
        bool revealed = false;
        _roomFlashPlaying = true;
        try
        {
            Hotspots.RevealAll();
            revealed = true;
            AudioManager.Play(Sfx.CorruptionGlitch, -10f, 0.72f);

            if (Settings.ReduceMotionOrDefault())
            {
                SetRoomFlashAmount(0.85f);
                await WaitArrivalSeconds(0.35f);
            }
            else
            {
                // A blink, not a lighting state: seven hard changes in
                // under half a second, then the room has its colour back
                // before Mara even names what happened.
                (float Amount, float Seconds)[] flicker =
                [
                    (1f, 0.055f),
                    (0.12f, 0.035f),
                    (0.94f, 0.06f),
                    (0.22f, 0.03f),
                    (1f, 0.07f),
                    (0.45f, 0.035f),
                    (1f, 0.16f),
                ];
                foreach (var step in flicker)
                {
                    if (!StillInArrivalScene(scenePath))
                        return;
                    SetRoomFlashAmount(step.Amount);
                    await WaitArrivalSeconds(step.Seconds);
                }
            }

            if (!StillInArrivalScene(scenePath))
                return;

            SetRoomFlashAmount(0f);
            await Dialogue.ShowText(this, "What was that?", 2.8f, 576f, 324f, fontSize: 27);
            if (!StillInArrivalScene(scenePath))
                return;
            await Dialogue.ShowText(this,
                "For a second the room went black and white — and everything in it showed itself at once.",
                5f, 576f, 324f, fontSize: 24);
            if (!StillInArrivalScene(scenePath))
                return;

            await WaitArrivalSeconds(0.12f);
        }
        finally
        {
            SetRoomFlashAmount(0f);
            _roomFlashPlaying = false;
            if (revealed && StillInArrivalScene(scenePath) && !_hotspotsHeld)
            {
                Hotspots.HideAll();
                Hotspots.RefreshPersistent();
            }
            Dialogue.EndInputBlock();
        }
    }

    private void RequestCutsceneAdvance()
    {
        _cutsceneAdvanceRequested = true;
        if (!_cutsceneWaitingForContinue)
            return;

        _cutsceneWaitingForContinue = false;
        AudioManager.Play(Sfx.UiClick, -10f, 0.9f);
        _cutsceneContinueSource?.TrySetResult(true);
    }

    private void RequestCutsceneSkip()
    {
        _cutsceneSkipRequested = true;
        _cutsceneWaitingForContinue = false;
        _cutsceneContinueSource?.TrySetResult(true);
    }

    private void UpdateCutsceneContinuePrompt(double delta)
    {
        if (_cutsceneContinueLabel == null)
            return;

        float target = _cutsceneWaitingForContinue
            ? (Settings.ReduceMotionOrDefault()
                ? 0.96f
                : 0.82f + 0.16f * (float)Math.Sin(Time.GetTicksMsec() / 520.0))
            : 0f;
        // The words themselves drift in slowly after the still and caption
        // are already there; once clicked, they clear promptly with the shot.
        float rate = _cutsceneWaitingForContinue ? 0.55f : 2.4f;
        var modulate = _cutsceneContinueLabel.Modulate;
        modulate.A = Mathf.MoveToward(modulate.A, target, (float)delta * rate);
        _cutsceneContinueLabel.Modulate = modulate;
        _cutsceneContinueLabel.Visible = modulate.A > 0.01f;
    }

    private async Task WaitForCutsceneSeconds(float seconds)
    {
        var timer = CreateTween();
        timer.SetPauseMode(Tween.TweenPauseMode.Process);
        timer.TweenInterval(seconds);
        await ToSignal(timer, Tween.SignalName.Finished);
    }

    /// <summary>Hold the current post-Start introduction still until the
    /// player explicitly continues. This is event-driven rather than a
    /// deadline or an indefinite frame-polling loop: input completes the
    /// source, so a caption can stay readable for as long as the player
    /// needs.</summary>
    private async Task WaitForCutsceneContinue()
    {
        if (_cutsceneSkipRequested)
            return;

        _cutsceneContinueSource = new TaskCompletionSource<bool>();
        // Clicks made while the still was fading in do not count: the
        // prompt appears only once the caption is fully readable.
        _cutsceneAdvanceRequested = false;
        _cutsceneWaitingForContinue = true;
        if (_cutsceneContinueLabel != null)
        {
            var modulate = _cutsceneContinueLabel.Modulate;
            modulate.A = 0f;
            _cutsceneContinueLabel.Modulate = modulate;
            _cutsceneContinueLabel.Visible = true;
        }

        await _cutsceneContinueSource.Task;
        _cutsceneWaitingForContinue = false;
    }

    private void BuildCutscene()
    {
        _cutsceneRoot = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _cutsceneRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_cutsceneRoot);

        var black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _cutsceneRoot.AddChild(black);
        _cutsceneBackdrop = black;

        _cutsceneImage = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cutsceneImage.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _cutsceneRoot.AddChild(_cutsceneImage);

        // The truth reveal arrives through white, not black (see
        // PlayFinaleTruthReveal); this wash stays transparent otherwise.
        _cutsceneWash = new ColorRect
        {
            Color = new Color(1, 1, 1, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cutsceneWash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _cutsceneRoot.AddChild(_cutsceneWash);

        var band = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.5f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AnchorLeft = 0,
            AnchorRight = 1,
            AnchorTop = 1,
            AnchorBottom = 1,
            OffsetLeft = 0,
            OffsetRight = 0,
            OffsetTop = -196,
            OffsetBottom = 0,
        };
        _cutsceneRoot.AddChild(band);
        _cutsceneBand = band;

        _cutsceneCaption = MakeLabel("", 30, new Color(0.96f, 0.92f, 0.84f));
        _cutsceneCaption.AutowrapMode = TextServer.AutowrapMode.Word;
        _cutsceneCaption.HorizontalAlignment = HorizontalAlignment.Center;
        _cutsceneCaption.VerticalAlignment = VerticalAlignment.Center;
        _cutsceneCaption.MouseFilter = Control.MouseFilterEnum.Ignore;
        _cutsceneCaption.AnchorLeft = 0;
        _cutsceneCaption.AnchorRight = 1;
        _cutsceneCaption.AnchorTop = 1;
        _cutsceneCaption.AnchorBottom = 1;
        _cutsceneCaption.OffsetLeft = 90;
        _cutsceneCaption.OffsetRight = -90;
        _cutsceneCaption.OffsetTop = -182;
        _cutsceneCaption.OffsetBottom = -44;
        _cutsceneRoot.AddChild(_cutsceneCaption);

        _cutsceneHint = MakeLabel("Click — continue      Esc — skip", 16, new Color(0.9f, 0.86f, 0.78f, 0.55f));
        _cutsceneHint.HorizontalAlignment = HorizontalAlignment.Right;
        _cutsceneHint.MouseFilter = Control.MouseFilterEnum.Ignore;
        _cutsceneHint.AnchorLeft = 1;
        _cutsceneHint.AnchorRight = 1;
        _cutsceneHint.AnchorTop = 1;
        _cutsceneHint.AnchorBottom = 1;
        _cutsceneHint.OffsetLeft = -430;
        _cutsceneHint.OffsetRight = -26;
        _cutsceneHint.OffsetTop = -38;
        _cutsceneHint.OffsetBottom = -12;
        _cutsceneRoot.AddChild(_cutsceneHint);

        // The post-Start introduction has its own unmistakable prompt:
        // centered under the caption and shown only while that still is
        // waiting for the player's click.
        _cutsceneContinueLabel = MakeLabel("Click to continue", 21,
            new Color(0.96f, 0.92f, 0.83f));
        _cutsceneContinueLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _cutsceneContinueLabel.VerticalAlignment = VerticalAlignment.Center;
        _cutsceneContinueLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _cutsceneContinueLabel.AnchorLeft = 0.5f;
        _cutsceneContinueLabel.AnchorRight = 0.5f;
        _cutsceneContinueLabel.AnchorTop = 1;
        _cutsceneContinueLabel.AnchorBottom = 1;
        _cutsceneContinueLabel.OffsetLeft = -180;
        _cutsceneContinueLabel.OffsetRight = 180;
        _cutsceneContinueLabel.OffsetTop = -40;
        _cutsceneContinueLabel.OffsetBottom = -10;
        _cutsceneContinueLabel.Visible = false;
        _cutsceneContinueLabel.Modulate = new Color(1, 1, 1, 0);
        // Just the words on the image: no panel, border, or background chip.
        _cutsceneContinueLabel.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        _cutsceneRoot.AddChild(_cutsceneContinueLabel);

        var skip = MakeButton("Skip", 20);
        // MakeButton's normal state is transparent — invisible over the bright
        // kitchen still. Give Skip the dark chip the Step Back button uses.
        var skipNormal = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.045f, 0.04f, 0.72f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.35f),
        };
        skipNormal.SetBorderWidthAll(1);
        skipNormal.SetCornerRadiusAll(4);
        skipNormal.SetContentMarginAll(8);
        var skipHover = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.75f, 0.55f, 0.16f),
            BorderColor = new Color(0.85f, 0.75f, 0.55f, 0.5f),
        };
        skipHover.SetBorderWidthAll(1);
        skipHover.SetCornerRadiusAll(4);
        skipHover.SetContentMarginAll(8);
        skip.AddThemeStyleboxOverride("normal", skipNormal);
        skip.AddThemeStyleboxOverride("hover", skipHover);
        skip.AddThemeStyleboxOverride("pressed", skipHover);
        skip.AddThemeStyleboxOverride("focus", skipHover);
        skip.AnchorLeft = 1;
        skip.AnchorRight = 1;
        skip.OffsetLeft = -168;
        skip.OffsetRight = -24;
        skip.OffsetTop = 16;
        skip.OffsetBottom = 58;
        skip.FocusMode = Control.FocusModeEnum.None;
        _cutsceneSkipButton = skip;
        skip.Pressed += RequestCutsceneSkip;
        _cutsceneRoot.AddChild(skip);

        _cutsceneRoot.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left
                && (_cutsceneSkipButton == null
                    || !_cutsceneSkipButton.GetGlobalRect().HasPoint(mb.Position)))
            {
                RequestCutsceneAdvance();
            }
        };
    }

    /// <summary>New Game → the original memory cutscene plays first, over the
    /// bedroom's first open; Mara's first-person waking follows it. The
    /// pointed HUD tour starts after the waking dialogue; Continue skips this.</summary>
    private void MaybePlayCutsceneThenTutorial(string scenePath)
    {
        var gs = GameState.Instance;

        // Just walked out of a bedroom straight into the kitchen: that
        // deserves a word before anything else the opening has to say.
        if (gs != null && scenePath != null && scenePath.EndsWith("/room_1.tscn")
            && gs.HasFlag("prologue_from_bedroom") && !gs.HasFlag("prologue_kitchen_confused"))
        {
            gs.SetFlag("prologue_kitchen_confused");
            PlayKitchenConfusionThenOpening(scenePath);
            return;
        }

        if (gs != null && gs.CutscenePending && scenePath != null
            && (scenePath.EndsWith("/bedroom_prologue.tscn") || scenePath.EndsWith("/room_1.tscn")))
        {
            gs.ConsumeCutscenePending();
            PlayCutsceneAsync();
            return;
        }

        if (scenePath != null && scenePath.EndsWith("/bedroom_prologue.tscn") &&
            GameState.Instance?.HasFlag("prologue_awake") == true)
            TryStartPrologueTutorial();
    }

    /// <summary>"…The kitchen?" — Mara names the wrongness out loud, then
    /// the story follows its original opening flow. First-run how-to-play
    /// and HUD teaching are offered only after the bedroom-prologue wake.</summary>
    private async void PlayKitchenConfusionThenOpening(string scenePath)
    {
        Dialogue.BeginInputBlock();
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await Dialogue.ShowText(this, "…The kitchen?", 2.6f, 576f, 324f, fontSize: 28);
            await Dialogue.ShowText(this, "I was in bed. I was just in bed — in my room, upstairs. There was a whole hallway between that door and here.", 5.5f, 576f, 324f, fontSize: 24);
            await Dialogue.ShowText(this, "No hallway. No upstairs. Just this. …Okay. Okay. One room at a time, Mara.", 5f, 576f, 324f, fontSize: 24);
        }
        finally
        {
            Dialogue.EndInputBlock();
        }

        MaybePlayCutsceneThenTutorial(scenePath);
    }

    private async void PlayCutsceneAsync()
    {
        if (_cutscenePlaying || _cutsceneRoot == null)
            return;

        _cutscenePlaying = true;
        _cutsceneSkipRequested = false;
        _cutsceneAdvanceRequested = false;
        _cutsceneWaitingForContinue = false;
        _cutsceneContinueSource = null;
        // Only the original post-Start introduction (no borrowed shot list)
        // is click-paced. Borrowed screenings such as the finale truth
        // reveal keep their authored timed flow.
        _cutsceneClickOnly = _activeShots == null;
        if (_cutsceneHint != null)
            _cutsceneHint.Visible = !_cutsceneClickOnly;
        if (_cutsceneContinueLabel != null)
        {
            _cutsceneContinueLabel.Visible = false;
            _cutsceneContinueLabel.Modulate = new Color(1, 1, 1, 0);
        }
        _cutsceneRoot.Visible = true;
        GetTree().Paused = true;

        try
        {
            // One frame so the full-rect controls have real sizes (zoom pivot).
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            bool fromWhite = _cutsceneFadeFromWhite;
            if (fromWhite && _cutsceneWash != null)
            {
                // The room behind whites out: backdrop and caption band hide
                // so nothing dark stands between the player and the light,
                // and the wash reads as the world going overexposed into
                // somewhere else entirely.
                if (_cutsceneBackdrop != null)
                    _cutsceneBackdrop.Visible = false;
                if (_cutsceneBand != null)
                    _cutsceneBand.Visible = false;
                _cutsceneCaption.Modulate = new Color(1, 1, 1, 0);
                _cutsceneWash.Color = new Color(1, 1, 1, 0);
                AudioManager.Play(Sfx.ClarifyReveal, -12f, 0.8f);
                _cutsceneTween = CreateTween();
                _cutsceneTween.SetPauseMode(Tween.TweenPauseMode.Process);
                _cutsceneTween.TweenProperty(_cutsceneWash, "color:a", 1f,
                    Settings.ReduceMotionOrDefault() ? 0.3f : 1.5f);
                await ToSignal(_cutsceneTween, Tween.SignalName.Finished);
                if (_cutsceneBackdrop != null)
                    _cutsceneBackdrop.Visible = true;
                if (_cutsceneBand != null)
                    _cutsceneBand.Visible = true;
            }

            bool firstShot = true;
            var shots = _activeShots ?? CutsceneShots;
            for (int shotIndex = 0; shotIndex < shots.Length; shotIndex++)
            {
                var shot = shots[shotIndex];
                if (_cutsceneSkipRequested)
                    break;

                _cutsceneAdvanceRequested = false;
                _cutsceneImage.Texture = string.IsNullOrEmpty(shot.ImagePath)
                    ? null
                    : GD.Load<Texture2D>(shot.ImagePath);
                SetCutsceneCaption(shot.Caption);

                _cutsceneTween?.Kill();
                _cutsceneImage.PivotOffset = _cutsceneImage.Size / 2f;
                _cutsceneImage.Scale = Vector2.One;
                _cutsceneImage.Modulate = new Color(1, 1, 1, 0);
                _cutsceneCaption.Modulate = new Color(1, 1, 1, 0);

                _cutsceneTween = CreateTween();
                _cutsceneTween.SetPauseMode(Tween.TweenPauseMode.Process);
                if (fromWhite && firstShot && _cutsceneWash != null)
                {
                    // The place resolves out of the white: the image is
                    // already at full strength underneath, the wash
                    // lifting off it like breath off glass.
                    _cutsceneImage.Modulate = new Color(1, 1, 1, 1);
                    _cutsceneTween.TweenProperty(_cutsceneWash, "color:a", 0f, 1.4f);
                    _cutsceneTween.Parallel().TweenProperty(_cutsceneCaption, "modulate:a", 1f, 1.2f);
                }
                else
                {
                    _cutsceneTween.TweenProperty(_cutsceneImage, "modulate:a", 1f, 0.9);
                    _cutsceneTween.Parallel().TweenProperty(_cutsceneCaption, "modulate:a", 1f, 0.9);
                }
                float zoomSeconds = _cutsceneClickOnly
                    ? Math.Max(shot.HoldSeconds + 1.5f, 18f)
                    : shot.HoldSeconds + 1.5f;
                _cutsceneTween.Parallel().TweenProperty(_cutsceneImage, "scale", Vector2.One * 1.07f, zoomSeconds);
                firstShot = false;
                if (_truthCutsceneActive)
                    PlayTruthShotAudio(shotIndex);
                else
                    AudioManager.Play(Sfx.PageTurn, -16f, 0.65f);

                if (_cutsceneClickOnly)
                {
                    // Let the still and caption finish fading in and sit
                    // quietly for a beat before the bare continue words
                    // begin their own slow fade. HoldSeconds no longer acts
                    // as a reading deadline for the post-Start introduction.
                    await WaitForCutsceneSeconds(1.75f);
                    if (!_cutsceneSkipRequested)
                        await WaitForCutsceneContinue();
                }
                else
                {
                    ulong deadline = Time.GetTicksMsec() + (ulong)(shot.HoldSeconds * 1000f);
                    while (Time.GetTicksMsec() < deadline && !_cutsceneAdvanceRequested && !_cutsceneSkipRequested)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                if (_cutsceneSkipRequested)
                    break;

                _cutsceneTween?.Kill();
                _cutsceneTween = CreateTween();
                _cutsceneTween.SetPauseMode(Tween.TweenPauseMode.Process);
                _cutsceneTween.TweenProperty(_cutsceneImage, "modulate:a", 0f, 0.55);
                _cutsceneTween.Parallel().TweenProperty(_cutsceneCaption, "modulate:a", 0f, 0.55);
                await ToSignal(_cutsceneTween, Tween.SignalName.Finished);
            }
        }
        catch (Exception ex)
        {
            Logger.Warning($"Cutscene interrupted: {ex.Message}");
        }
        finally
        {
            EndCutscene();
        }
    }

    private void EndCutscene()
    {
        _cutsceneTween?.Kill();
        _cutsceneTween = null;
        _cutscenePlaying = false;
        _cutsceneWaitingForContinue = false;
        _cutsceneClickOnly = false;
        _cutsceneContinueSource?.TrySetResult(true);
        _cutsceneContinueSource = null;
        if (_cutsceneContinueLabel != null)
        {
            _cutsceneContinueLabel.Visible = false;
            _cutsceneContinueLabel.Modulate = new Color(1, 1, 1, 0);
        }
        if (_cutsceneHint != null)
            _cutsceneHint.Visible = true;
        if (_cutsceneRoot != null)
            _cutsceneRoot.Visible = false;

        if (GetTree().Paused)
            GetTree().Paused = false;

        bool wasTruthCutscene = _truthCutsceneActive;
        _truthCutsceneActive = false;
        if (wasTruthCutscene)
        {
            // Whether the player reached the bridge or skipped away, the
            // last room gets its own score and room tone back underneath
            // the choice that follows.
            AudioManager.Instance?.RestoreSceneMusic();
            AudioManager.Instance?.PlayAmbienceForScene(SceneManager.CurrentScenePath);
        }

        // A borrowed screening (the finale's truth reveal) hands control
        // back to its caller instead of falling into the tutorial flow.
        _activeShots = null;
        _cutsceneFadeFromWhite = false;
        if (_cutsceneWash != null)
            _cutsceneWash.Color = new Color(1, 1, 1, 0);
        if (_cutsceneBackdrop != null)
            _cutsceneBackdrop.Visible = true;
        if (_cutsceneBand != null)
            _cutsceneBand.Visible = true;
        if (_cutsceneOnComplete != null)
        {
            var onComplete = _cutsceneOnComplete;
            _cutsceneOnComplete = null;
            onComplete();
            return;
        }

        // The prologue schedules the how-to-play prompt after Mara wakes.
    }

    /// <summary>What really happened, replayed first-person once the six
    /// fragments stand in order and Release is spent — before any choice is
    /// offered. The last room fades to white and Mara finds herself back in
    /// the garden on that day: she recognises it, she tries to be heard,
    /// and then she can only watch the whole of it — the morning Ida left
    /// home, the promise, the waiting, Mara's own ordinary lateness, the
    /// walk, the bridge — the way it actually went. Click advances;
    /// Esc/Skip works as everywhere.</summary>
    private static readonly (string ImagePath, string Caption, float HoldSeconds)[] TruthShots =
    [
        ("res://assets/images/rooms/garden.png",
         "“Where... am I?”", 4f),
        ("res://assets/images/rooms/garden.png",
         "“This place. I know this place. The apple trees — the swing —”", 5f),
        ("res://assets/images/truth/ida_waits.png",
         "“Wai—”", 3f),
        ("res://assets/images/truth/ida_waits.png",
         "“Ida. Ida, look at me — please look at me.” She doesn't. She can't.", 5f),
        ("res://assets/images/truth/ida_waits.png",
         "This isn't a place I've walked into. It's that day — the whole of it. And all I can do is watch it the way it actually went.", 6f),
        ("res://assets/images/rooms/kitchen.png",
         "That day she left home loud — toast in one hand, already talking. I said I'd fetch her at four. I said it like a fact. She believed me.", 6.5f),
        ("res://assets/images/rooms/idas_room.png",
         "She spent her days naming the things that frightened her so they couldn't jump out of the dark. It was her whole way of being brave.", 6f),
        ("res://assets/images/truth/ida_waits.png",
         "She waited by the apples, where I'd told her to wait. One swing for every minute she meant not to mind. She counted a long way past four.", 6.5f),
        ("res://assets/images/rooms/kitchen.png",
         "And me? A book. Somebody's kitchen. A clock I didn't look at. I remember being sure there would be time. I remember choosing.", 6.5f),
        ("res://assets/images/truth/ida_walks.png",
         "Nobody came for her, so in the end she came for herself. Her own hand worried that latch loose. Her own feet took the road home.", 6.5f),
        ("res://assets/images/truth/ida_walks.png",
         "“Ida, don't —” She never looked back. There was no stranger on that road. No monster waiting. There never was.", 6f),
        ("res://assets/images/truth/bridge.png",
         "The little bridge over the Harren canal, a child's walk from home. Its railing was older than both of us. Rotten through. Nobody's job to mend.", 6.5f),
        ("res://assets/images/truth/bridge.png",
         "It gave all at once, the way bad wood gives. She went into the black water in her yellow coat. The water keeps moving whether anyone crosses or not.", 7f),
        ("res://assets/images/rooms/porch_447.png",
         "4:47. I came through that gate calling her name — and the garden gave me back a swing, still moving, finishing its swing.", 6.5f),
        ("res://assets/images/rooms/hallway.png",
         "That night our mother sat on the landing until morning, under the light she left for latecomers. All of us, waiting for a girl on a road.", 6.5f),
        ("res://assets/images/rooms/apartment_now.png",
         "Afterwards I built a quieter life and came back here every night instead of living in either. I became the one on the swing. I just count in years.", 6.5f),
        ("res://assets/images/rooms/last_room.png",
         "Nothing in those rooms was a monster. Only minutes, and who did not come in them. I did not come. Say it the way it was.", 6.5f),
    ];

    /// <summary>Room 7 calls this after a true Release; the choice is
    /// offered only once Mara (and the player) has seen the whole of it.</summary>
    public void PlayFinaleTruthReveal(Action onComplete)
    {
        if (_cutscenePlaying || _cutsceneRoot == null)
        {
            onComplete?.Invoke();
            return;
        }
        _activeShots = TruthShots;
        _cutsceneFadeFromWhite = true;
        _cutsceneOnComplete = onComplete;
        _truthCutsceneActive = true;

        // A quiet score sits under the telling now — the felt-piano
        // warmth of the house as it was that morning, kept well beneath
        // the places themselves: garden air, rooms, gathering rain. It
        // holds that warmth right up to the bridge. What it becomes
        // there is PlayTruthShotAudio's business (shot 12).
        AudioManager.Instance?.PlayMusic(AudioManager.MusicRoom2, -27f, 2.5f);
        AudioManager.Instance?.StopAmbience(0.25f);
        PlayCutsceneAsync();
    }

    /// <summary>Diegetic sound for the replay, keyed to TruthShots. A
    /// gentle score carries the telling — the morning, the waiting,
    /// Mara's own lateness, the walk in gathering rain — and on shot 12
    /// it turns: the old wooden railing gives, the canal takes her, and
    /// the music stops remembering a morning and starts carrying a loss.
    /// The finale's grief holds from there to the final frame, where
    /// EndCutscene hands the last room its own score back.</summary>
    private void PlayTruthShotAudio(int shotIndex)
    {
        var audio = AudioManager.Instance;
        if (audio == null)
            return;

        switch (shotIndex)
        {
            case 0:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceGardenLoopPath, -17f);
                break;
            case 5:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRoomToneLoopPath, -18f);
                break;
            case 6:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRoomToneLoopPath, -19f);
                break;
            case 7:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceGardenLoopPath, -16f);
                break;
            case 8:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRoomToneLoopPath, -19f);
                break;
            case 9:
                // Rain reaches the road before Mara does.
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRainLoopPath, -19f);
                break;
            case 11:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRainLoopPath, -15f);
                AudioManager.Play(Sfx.TruthBridgeSteps, -10f);
                break;
            case 12:
                AudioManager.Play(Sfx.TruthRailingBreak, -6f);
                AudioManager.Play(Sfx.TruthWaterSplash, -7f);
                audio.PlayMusic(AudioManager.MusicFinale, -19f, 2.8f);
                break;
            case 13:
                audio.PlayCutsceneAmbience(AudioManager.AmbiencePorchLoopPath, -18f);
                break;
            case 14:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRoomToneLoopPath, -19f);
                break;
            case 15:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRainLoopPath, -18f);
                break;
            case 16:
                audio.PlayCutsceneAmbience(AudioManager.AmbienceRoomToneLoopPath, -19f);
                break;
        }
    }

    /// <summary>The prologue starts the pointed HUD callouts after Mara's
    /// waking dialogue finishes. The same tour can be replayed from pause.</summary>
    public void TryStartPrologueTutorial()
    {
        if (_tutorialAutoShown || _hudTourShowing)
            return;

        // BedroomPrologue calls this at the end of its waking sequence, so
        // start here rather than routing through a best-effort auto-show
        // check that could discard the tour on a transient busy frame.
        _tutorialAutoShown = true;
        ShowHudTour(isMaze: false);
    }
}
