using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Beyond the mended bridge, the memory runs out of road.
///
/// The first crossing ends with the light going and Mara's mind
/// following it. She wakes at night inside box-hedge walls too
/// high to climb, with her father's flashlight still in the Bag
/// and no idea which green corridor was meant to be a road.
///
/// This first version is deliberately only the explorable place:
/// a chunky first-person hedge maze. Her body keeps the house's
/// own manners. W and S walk at the same unhurried pace as every
/// walked journey (footfalls 0.92 s apart on the dirt road); A and
/// D turn her at one steady rate that stops the instant the key is
/// let go, so the view can never drift. The mouse is her wrist on
/// Father's flashlight: the same circle of light, with the same
/// chunky dark around it, that the vent, the basement and the
/// blackout use.
///
/// The torch is a sprite of its own now - both hands wrapped round
/// the cloth-bound head of it, drawn in the same pixel art as
/// every other thing in this game (assets/images/hands/
/// flashlight_flipped.png) - held low on the bottom-right with
/// the sleeve of her jumper visible, sliding a little left and right
/// with the beam, but never turning in her hands. The world it
/// lights is painted too: the night sky, the grass she walks on,
/// the box-hedge walls and the stone pillars
/// are all projected from the same tiles the garden outside is
/// drawn from (assets/images/hedge/), and the torchlight falls on
/// them in flat bands of light and shade, the way the rest of the
/// house is painted, so the maze finally looks like the house it
/// belongs to instead of like coloured rectangles.
///
/// Crouching and jumping are hers again, and the camera goes with
/// them: a crouch drops her eye, so the hedge tops lean in and
/// less ground shows under her boots; a jump lifts her, so the
/// whole maze falls away and comes back. Crouching is a tap - one
/// press of C to go down and stand, one press to come back up.
/// Page Up and Page Down tilt her view without changing her heading;
/// the developer mouse-camera tool can look vertically as well as turn.
/// The torch has a button of its own, the way his did: L lets the
/// light off and brings it back. Looking behind her is a thing she
/// *holds*, not a thing she taps: keep Caps Lock down and the view
/// turns all the way round at a calm, even rate, and lets go and it
/// turns back. It is only her *view* that turns: her body keeps
/// its heading, so she walks on the way she was going while she
/// looks over her shoulder.
///
/// The south break returns to the bridge and the far north-west
/// break continues to the last room, so exploring it can never
/// strand a run while its future puzzles are still being thought
/// about.
/// </summary>
public partial class HedgeMaze : Node2D
{
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    // The torch she actually carries in here: both hands round the
    // cloth-bound head, as one sprite, in the house's own pixel art.
    private const string TorchHandsTexturePath = "res://assets/images/hands/flashlight_flipped.png";
    private const string TorchLensLitTexturePath = "res://assets/images/hands/flashlight_lens_lit.png";
    private const string HedgeWallTexturePath = "res://assets/images/hedge/hedge_wall.png";
    private const string HedgeBaseTexturePath = "res://assets/images/hedge/hedge_base.png";
    private const string NightSkyTexturePath = "res://assets/images/hedge/night_sky.png";
    private const string GrassTexturePath = "res://assets/images/hedge/grass_ground.png";
    private const string StoneTexturePath = "res://assets/images/hedge/stone_tiles.png";
    private const string BridgeScenePath = "res://scenes/world/bridge_repair.tscn";
    // The things she can walk up to and use, and the one she can
    // pick up. Their art is built by tools/build_hedge_art.py in the
    // same chunky blocks as the garden itself.
    private const string LampPostTexturePath = "res://assets/images/hedge/props/lamp_post.png";
    private const string LampPostLitTexturePath = "res://assets/images/hedge/props/lamp_post_lit.png";
    private const string WheelbarrowTexturePath = "res://assets/images/hedge/props/wheelbarrow.png";
    private const string WateringCanTexturePath = "res://assets/images/hedge/props/watering_can.png";
    private const string SpareBatteryTexturePath = "res://assets/images/hedge/props/flashlight_bulb.png";
    private const string LockboxTexturePath = "res://assets/images/hedge/props/lockbox_chest.png";
    private const string LockboxEmptyTexturePath = "res://assets/images/hedge/props/lockbox_chest_empty.png";
    private const string LockpickScenePath = "res://scenes/world/lockpick_puzzle.tscn";
    private const string SpareBatteryFlag = "hedge_spare_battery";
    public const string LockboxOpenedFlag = "hedge_maze_lockbox_opened";
    public const string LockboxBatteriesFlag = "hedge_maze_lockbox_batteries";
    public const string LockboxTargetFlag = "lockpick_target_hedge_chest";
    private const string LampOnFlag = "hedge_lamp_on";
    private const string Room7ScenePath = "res://scenes/world/room_7.tscn";

    public const string IntroPendingFlag = "hedge_maze_intro_pending";
    public const string AwakenedFlag = "hedge_maze_awakened";
    public const string FarSideReachedFlag = "hedge_maze_far_side_reached";

    private const float ScreenWidth = 1152f;
    private const float ScreenHeight = 648f;

    // 324 is level gaze. Her crouch and jump move the eye; Page Up,
    // Page Down and the dev mouse-camera tilt the horizon itself.
    // Heights are in the same world units the maze grid uses.
    private const float Horizon = 324f;
    // Wider pixel columns and fewer vertical wall bands keep the software-
    // drawn first-person view responsive without changing its 1152x648 canvas.
    private const float ColumnWidth = 12f;
    private const int ColumnCount = 96;
    private const float FieldOfView = 1.08f;
    private static float ProjectionScale => FocalLength;
    private const float MaxProjectedVerticalAngle = 1.35f;
    private const int WallVerticalSegments = 4;
    private const int PropVerticalSegments = 4;
    private const float MaxPropInteractionDistance = 1.8f;
    private const float BaseEyeHeight = 0.37f;
    private const float CrouchEyeDrop = 0.16f;
    private const float LandingEyeDip = 0.055f;
    private const float EyeHeightResponse = 15f;
    private const float SkyBand = 24f;
    private const float PlayerRadius = 0.23f;

    // How tall each kind of wall is, measured from the path. A wall
    // is drawn as everything that rises above her eye, so dropping
    // her eye makes the hedges lean in and lifting it lets them
    // fall away again.
    private const float HedgeWallHeight = 2.5f;
    private const float PillarHeight = 1.45f;
    private const float FountainHeight = 0.85f;
    private const float TopiaryHeight = 2.35f;

    // How much of each painted tile covers one world unit. The tiles
    // are mirrored 2x2 by tools/build_hedge_art.py, so they repeat
    // forever without a seam.
    private const float HedgeTexScale = 150f;
    private const float StoneTexScale = 165f;
    private const float GrassTexScale = 132f;
    private const float SkyPixelsPerRadian = 118f;
    private const float HedgeBaseHeight = 0.16f;

    // Walking pace. Every walked journey sets its footfalls about
    // 0.92 s apart on the dirt road; the maze uses that cadence
    // and a slow ground speed to match it.
    private const float WalkSpeed = 0.85f;
    private const float RunSpeed = 1.7f;
    private const float CrouchSpeed = 0.45f;
    private const float BackwardFactor = 0.7f;
    private const float LookingBackFactor = 0.82f;
    private const float MovementResponse = 14f;
    private const float WalkStepSeconds = 0.68f;
    private const float RunStepSeconds = 0.4f;
    private const float CrouchStepSeconds = 0.95f;

    // Turning is a constant angular speed with no inertia: holding
    // an arrow key turns, releasing stops on that frame. A/D strafe.
    private const float TurnSpeed = 1.3f;

    // Looking behind her is a hold, and it turns at one even rate:
    // a whole half-turn takes a little over half a second.
    private const float LookBackTurnRate = 1.7f;

    // Jump and crouch are Mara's body, shown through her hand and
    // through the camera that follows it. A jump lifts the eye by a
    // little less than she actually rises, so the maze falls away
    // without the whole world turning into a floor.
    private const float JumpVelocity = 3.4f;
    private const float JumpGravity = 11f;
    private const float JumpEyeScale = 0.55f;

    // The flashlight circle, exactly the basement's (the stronger
    // battery from older saves widens it the same way).
    private const float BeamRadius = 158f;
    private const float StrongBeamRadius = 208f;
    public Vector2 FlashlightBeamPosition => _beamPosition;
    public float FlashlightBeamRadius => BeamRadiusNow();
    public bool FlashlightSwitchOn
    {
        get
        {
            var gs = GameState.Instance;
            bool developerOn = gs?.DevToolsEnabled == true && gs.DevFreeFlashlight;
            return _hasFlashlight && (_flashlightOn || developerOn) &&
                (developerOn || gs?.HasFlag("house_flashlight_off") != true);
        }
    }
    public bool FlashlightBeamActive => FlashlightSwitchOn &&
        (GameState.Instance?.FlashlightLightVisible ?? true);

    /// <summary>Coordinates suitable for pasting into a dev note. When
    /// the free camera is away from Mara, include both positions.</summary>
    public string GetCoordinatesForClipboard()
    {
        int cellX = Mathf.FloorToInt(_playerPosition.X);
        int cellY = Mathf.FloorToInt(_playerPosition.Y);
        string player =
            $"player x={_playerPosition.X:0.00}, y={_playerPosition.Y:0.00}, " +
            $"cell=({cellX},{cellY}), heading={HeadingDegrees(_yaw):0}°";
        if (!_freeCamera)
            return player;

        return $"{player}; camera x={_cameraPosition.X:0.00}, y={_cameraPosition.Y:0.00}, heading={HeadingDegrees(_cameraYaw):0}°";
    }

    public string CopyCoordinatesToClipboard()
    {
        string coordinates = GetCoordinatesForClipboard();
        DisplayServer.ClipboardSet(coordinates);
        return coordinates;
    }

    private static float HeadingDegrees(float radians)
    {
        float degrees = Mathf.RadToDeg(radians) % 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }

    // The garden lamp is a machine of her own: when it is switched
    // on it throws its own warm light, this far across the path.
    private const float LampLightRadius = 2.9f;
    private const float LampPoolRadius = 1.9f;

    // The torch she carries in here is one sprite: both hands round
    // the cloth-bound head of it, with the sleeve of her jumper
    // running off the bottom-right corner of the frame. The ember of
    // the torch and the place her hands hold it are fixed points
    // inside that sprite (measured by tools/build_hedge_art.py).
    // It is drawn as big as the house draws its held hand elsewhere,
    // and it does not turn: it slides along the bottom of the frame,
    // left and right, with where she is pointing. Dev light sizing
    // changes the circle only; the separate hand-size slider changes
    // only this sprite.
    private const float TorchSpriteBaseWidth = 320f;
    private const float TorchRightInset = -12f;
    private const float TorchSlideRange = 26f;
    private const float TorchRiseDistance = 430f;
    // How fast the view turns when a developer puts it on the mouse.
    private const float MouseTurnScale = 0.006f;
    private const float MousePitchScale = 0.0015f;
    private const float LookPitchSpeed = 0.75f;
    private const float MaxLookPitch = 0.24f;
    private const float MaxStoryPitch = 0.32f; // the horizon stays on screen
    // This maze-only texture is horizontally mirrored from the house sprite:
    // grip stays in the right hand and the lens faces into the frame.
    private static readonly Vector2 TorchSpriteGrip = new(0.5651f, 0.4884f);
    private static readonly Vector2 TorchSpriteLens = new(0.1632f, 0.1681f);

    // # dense hedge, T distinctive tree-like topiaries, C the garden
    // lockbox, g a small grassy clearing, w a patch of wildflowers,
    // S the south waking place, B the bridge opening, X the far opening. Open ground is
    // deliberately uneven: branches reconnect around a few short
    // dead ends rather than repeating a clipped, regular grid.
    //
    // The plan itself lives in the scene's MazeMap, where it can be seen and
    // edited. This copy is what the maze falls back to without one.
    private static readonly string[] DefaultRows =
    [
        "##########X##########",
        "##########.##########",
        "#######.......#######",
        "#######.#####.#######",
        "###.....#####.....###",
        "###.###.......###.###",
        "#C..###.##T##.###...#",
        "#.#.....#...#.....#.#",
        "#.#####.#.w.#.#####.#",
        "#....##.......##....#",
        "####.####...####.####",
        "#....#...........####",
        "#.##.#.###.###.#....#",
        "#.##...#.....#.#.##.#",
        "#....#...#T#...#.####",
        "####.#.#.....#......#",
        "####...###S###.######",
        "##########B##########",
    ];

    private string[] _mapRows = DefaultRows;
    private MazeMap _map;
    private MazeStory _story;

    // ------------------------------------------------ what the story may use

    public Vector2 PlayerPosition => _playerPosition;
    public float PlayerYaw => _yaw;
    public bool IsWalking => _moving;
    public bool StoryFree => InputFree();

    /// <summary>0 is her ordinary light; 1 is almost none of it.</summary>
    public float StoryDim { get; set; }
    private float _storyDimNow;
    private Vector2? _lookAt;
    private float _lookAtHeight;
    private float? _pitchHome;

    /// <summary>Turn her gently to face somebody, or let her go.</summary>
    public void LookAt(Vector2? spot, float height = 0.3f)
    {
        if (spot != null && _lookAt == null)
            _pitchHome ??= _lookPitchRadians;
        _lookAt = spot;
        _lookAtHeight = height;
    }

    /// <summary>Where somebody's face sits on screen while she faces them:
    /// above the words, whether they are standing or on the grass.</summary>
    private const float FaceScreenY = 236f;

    private void FaceWhoeverIsThere(float dt)
    {
        float pitch;
        if (_lookAt is Vector2 spot && spot.DistanceTo(_playerPosition) > 0.05f)
        {
            Vector2 to = spot - _playerPosition;
            _yaw = NormalizeAngle(_yaw + Mathf.AngleDifference(_yaw, to.Angle()) * Mathf.Min(1f, dt * 4f));
            pitch = Mathf.Atan2(_lookAtHeight - _eyeHeight, to.Length())
                - Mathf.Atan((Horizon - FaceScreenY) / ProjectionScale);
        }
        else if (_lookAt == null && _pitchHome is float home)
        {
            pitch = home;
            if (Mathf.Abs(_lookPitchRadians - home) < 0.004f)
                _pitchHome = null;
        }
        else
        {
            return;
        }
        pitch = Mathf.Clamp(pitch, -MaxStoryPitch, MaxLookPitch);
        _lookPitchRadians += (pitch - _lookPitchRadians) * Mathf.Min(1f, dt * 4f);
    }

    /// <summary>A marker's place in the scene, or the built-in one.</summary>
    public Vector2 Spot(string id, Vector2 fallback) => _map?.Spot(id, fallback) ?? fallback;

    /// <summary>A clear spot in front of her, no further than asked.</summary>
    public Vector2 SpotAhead(float distance)
    {
        Vector2 facing = new(Mathf.Cos(_yaw), Mathf.Sin(_yaw));
        Vector2 at = _playerPosition;
        for (float d = 0.25f; d <= distance; d += 0.25f)
        {
            Vector2 next = _playerPosition + facing * d;
            if (IsSolid(CellAt((Vector2I)next.Floor())))
                break;
            at = next;
        }
        return at;
    }

    /// <summary>No hedge between her and there.</summary>
    public bool CanSee(Vector2 spot)
    {
        float distance = _playerPosition.DistanceTo(spot);
        int steps = Mathf.CeilToInt(distance / 0.1f);
        for (int i = 1; i < steps; i++)
        {
            if (IsSolid(CellAt((Vector2I)_playerPosition.Lerp(spot, i / (float)steps).Floor())))
                return false;
        }
        return true;
    }

    public MazeProp AddFigure(string id, string texturePath, Vector2 at, float height, string name)
    {
        var figure = new MazeProp
        {
            Kind = PropKind.Figure,
            Id = id,
            Name = name,
            Position = at,
            HeightUnits = height,
            Texture = GD.Load<Texture2D>(texturePath),
        };
        _props.Add(figure);
        return figure;
    }

    private struct RayHit
    {
        public bool Hit;
        public float Distance;
        public Vector2I Cell;
        public char Tile;
        public int Side;
        public float WallX;
    }

    private static bool _pendingFromNorth;
    private static Vector2? _pendingReturnPosition;
    private static float _pendingReturnYaw;

    /// <summary>SceneManager arms the physical end Mara is entering
    /// from immediately before a scene change. Consumed in _Ready.</summary>
    public static void ArmEntry(bool fromNorth) => _pendingFromNorth = fromNorth;

    /// <summary>The next maze to load puts Mara back exactly here: used
    /// by the lockbox close-up and by Continue. Consumed in _Ready.</summary>
    public static void ArmReturn(Vector2 position, float yaw)
    {
        _pendingReturnPosition = position;
        _pendingReturnYaw = yaw;
    }

    /// <summary>A new or loaded run must not inherit the last one's entry.</summary>
    public static void ClearPendingReturn()
    {
        _pendingReturnPosition = null;
        _pendingFromNorth = false;
    }

    /// <summary>Where a save should put Mara back: her own feet while she
    /// is in the maze, or the spot she left to work the lockbox.</summary>
    public static bool TryGetSavePose(out Vector2 position, out float yaw)
    {
        if (SceneManager.Instance?.CurrentScene is HedgeMaze maze)
        {
            position = maze._playerPosition;
            yaw = maze._yaw;
            return true;
        }
        position = _pendingReturnPosition ?? Vector2.Zero;
        yaw = _pendingReturnYaw;
        return _pendingReturnPosition.HasValue;
    }

    private FontFile _font;
    private Texture2D _torchHandsTexture;
    private Texture2D _torchLensLitTexture;
    private Texture2D _hedgeTexture;
    private Texture2D _hedgeBaseTexture;
    private Texture2D _skyTexture;
    private Texture2D _grassTexture;
    private Texture2D _stoneTexture;
    private float _torchSpriteWidth = TorchSpriteBaseWidth;
    private float _torchSpriteHeight = TorchSpriteBaseWidth;
    private Label _titleLabel;
    private Label _exitLabel;

    private Vector2 _playerPosition = new(7.5f, 9.5f);

    // Where the view is actually coming from. Normally this is her
    // own two eyes; a developer camera can leave her body behind
    // and fly about the hedges on its own.
    private Vector2 _cameraPosition = new(7.5f, 9.5f);
    private float _cameraYaw;
    private float _cameraHeight = BaseEyeHeight;
    private bool _freeCamera;
    private bool _devMapOverlay;
    private float _wheelDelta;
    private readonly List<Vector2> _litSpans = new(2);
    private readonly List<LightHole> _softHoles = new(2);
    private float _mouseDeltaX;
    private float _mouseDeltaY;
    private Label _devLabel;
    private Button _copyCoordinatesButton;
    private ulong _coordinateCopyFeedbackUntilMsec;
    private Vector2 _velocity = Vector2.Zero;
    private float _yaw = Mathf.Pi;
    private float _lookPitchRadians;
    private float _lookBackAmount;
    private bool _lookBackHeld;
    private bool _moving;
    private bool _running;

    private float _crouchAmount;
    private bool _crouchToggled;
    private float _jumpHeight;
    private float _verticalVelocity;
    private bool _grounded = true;
    private float _landDip;
    private float _eyeHeight = BaseEyeHeight;
    private float _stepPhase;
    private bool _stepping;
    private float _bobAmount;
    private float _bobAmpX;
    private float _bobAmpY;
    private bool _footstepAlternate;

    private Vector2 _beamPosition = new(576f, 324f);
    private bool _beamReady;
    private float _handRise = 1f;
    private Tween _handTween;

    private float _eyeOpen = 1f;
    private Tween _eyeTween;
    private bool _exploring;
    private bool _leaving;
    private bool _exitArmed = true;
    private bool _playWakeIntro;
    private bool _hasFlashlight;
    private bool _flashlightOn;

    /// <summary>Something in the maze she can walk up to and use.</summary>
    public enum PropKind { Lamp, Wheelbarrow, WateringCan, Battery, Lockbox, Figure }

    public sealed class MazeProp
    {
        public string Id = string.Empty;
        public PropKind Kind;
        public Vector2 Position;
        public string Name = string.Empty;
        public string Examine = string.Empty;
        public Texture2D Texture;
        public float HeightUnits;
        public bool Taken;
        public bool SwitchedOn;
        /// <summary>1 is solid, 0 cannot be seen.</summary>
        public float Alpha = 1f;
    }

    private readonly List<MazeProp> _props = new();
    private readonly List<MazeProp> _drawOrder = new();
    private Vector2I _startCell = new(7, 9);
    private Vector2I _southExitCell = new(7, 10);
    private Vector2I _northExitCell = new(3, 0);
    private readonly float[] _depthByColumn = new float[ColumnCount];
    private readonly float[] _shortDepthByColumn = new float[ColumnCount];
    private readonly float[] _skyLimitByColumn = new float[ColumnCount];
    private readonly float[] _rayAngleByColumn = new float[ColumnCount];
    private float _drawViewYaw;

    /// <summary>How wide the world is at a depth of one: the number
    /// of pixels one world unit covers across the screen.</summary>
    private static readonly float FocalLength = ScreenWidth * 0.5f / Mathf.Tan(FieldOfView * 0.5f);
    private string _exitHintCache = string.Empty;

    public override void _Ready()
    {
        _font = GD.Load<FontFile>(FontPath);
        _torchHandsTexture = GD.Load<Texture2D>(TorchHandsTexturePath);
        _torchLensLitTexture = GD.Load<Texture2D>(TorchLensLitTexturePath);
        _hedgeTexture = GD.Load<Texture2D>(HedgeWallTexturePath);
        _hedgeBaseTexture = GD.Load<Texture2D>(HedgeBaseTexturePath);
        _skyTexture = GD.Load<Texture2D>(NightSkyTexturePath);
        _grassTexture = GD.Load<Texture2D>(GrassTexturePath);
        _stoneTexture = GD.Load<Texture2D>(StoneTexturePath);
        TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        // The painted tiles are mirrored 2x2 and repeat across the
        // maze, so they have to be allowed to run past their edges.
        TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled;

        if (_torchHandsTexture != null && _torchHandsTexture.GetWidth() > 0)
        {
            _torchSpriteHeight = _torchSpriteWidth *
                ((float)_torchHandsTexture.GetHeight() / _torchHandsTexture.GetWidth());
        }

        bool fromNorth = _pendingFromNorth;
        _pendingFromNorth = false;

        _map = GetNodeOrNull<MazeMap>("Map");
        if (_map is { Rows.Length: > 0 })
            _mapRows = _map.Rows;
        FindSpecialCells();
        PlaceAtEntry(fromNorth);
        PlaceProps();
        _story = new MazeStory { Name = "Story" };
        AddChild(_story);
        _story.Begin(this);

        var gs = GameState.Instance;
        _playWakeIntro = gs?.HasFlag(IntroPendingFlag) ?? false;
        _hasFlashlight = gs?.HasFlag("item_flashlight") ?? false;
        _flashlightOn = !_playWakeIntro && _hasFlashlight;
        _eyeOpen = _playWakeIntro ? 0f : 1f;
        _handRise = 1f;

        for (int i = 0; i < ColumnCount; i++)
        {
            _depthByColumn[i] = 40f;
            _shortDepthByColumn[i] = float.MaxValue;
            _skyLimitByColumn[i] = Horizon;
        }

        BuildLabels();
        QueueRedraw();
        _ = PlayIntroAsync();
    }

    /// <summary>The things she can walk up to, each at its real size beside
    /// her: one unit is a little under four metres. The lamp is a machine
    /// that can be switched on and off, the barrow and the can are
    /// only there to be looked at, and the battery is a pickup that
    /// goes into her bag like any other practical thing.</summary>
    private void PlaceProps()
    {
        _props.Clear();
        bool chestOpened = GameState.Instance?.HasFlag(LockboxOpenedFlag) ?? false;
        AddProp(PropKind.Lockbox, Spot("Lockbox", new Vector2(1.32f, 6.4f)), "Locked Chest",
            chestOpened
                ? "The chest is open and empty. I already took the battery."
                : "A little wooden chest in the grass. It has a small brass lock.",
            chestOpened ? LockboxEmptyTexturePath : LockboxTexturePath,
            chestOpened ? 0.155f : 0.13f);
        AddProp(PropKind.Lamp, Spot("Lamp", new Vector2(17.5f, 9.3f)), "Garden Lamp",
            "A garden lamp. It isn't switched on.",
            (GameState.Instance?.HasFlag(LampOnFlag) ?? false) ? LampPostLitTexturePath : LampPostTexturePath, 0.95f);
        AddProp(PropKind.Wheelbarrow, Spot("Wheelbarrow", new Vector2(3.5f, 6.35f)), "Wheelbarrow",
            "An old wheelbarrow full of last year's leaves. The wheel is bent.",
            WheelbarrowTexturePath, 0.2f);
        AddProp(PropKind.WateringCan, Spot("WateringCan", new Vector2(18.5f, 6.35f)), "Watering Can",
            "An old red watering can. It has been here for a long time.",
            WateringCanTexturePath, 0.11f);
        AddProp(PropKind.Battery, Spot("Battery", new Vector2(5.5f, 16.4f)), "Flashlight Bulb",
            "A light bulb for a flashlight, wrapped in cloth. It's bigger than the one I have.",
            SpareBatteryTexturePath, 0.045f);
    }

    private void AddProp(PropKind kind, Vector2 position, string name, string examine,
        string texturePath, float heightUnits)
    {
        var gs = GameState.Instance;
        if (kind == PropKind.Battery && (gs?.HasFlag(SpareBatteryFlag) ?? false))
            return; // she has already taken it

        _props.Add(new MazeProp
        {
            Kind = kind,
            Position = position,
            Name = name,
            Examine = examine,
            Texture = GD.Load<Texture2D>(texturePath),
            HeightUnits = heightUnits,
            // A lamp she has already switched on stays on.
            SwitchedOn = kind == PropKind.Lamp && (gs?.HasFlag(LampOnFlag) ?? false),
        });
    }

    private void FindSpecialCells()
    {
        for (int y = 0; y < _mapRows.Length; y++)
        {
            string row = _mapRows[y];
            for (int x = 0; x < row.Length; x++)
            {
                char tile = row[x];
                if (tile == 'S')
                    _startCell = new Vector2I(x, y);
                else if (tile == 'B')
                    _southExitCell = new Vector2I(x, y);
                else if (tile == 'X')
                    _northExitCell = new Vector2I(x, y);
            }
        }
    }

    private void PlaceAtEntry(bool fromNorth)
    {
        if (fromNorth)
        {
            _playerPosition = new Vector2(_northExitCell.X + 0.5f, _northExitCell.Y + 1.5f);
            _yaw = Mathf.Pi * 0.5f; // south, back into the walls
        }
        else
        {
            _playerPosition = new Vector2(_startCell.X + 0.5f, _startCell.Y + 0.5f);
            _yaw = -Mathf.Pi * 0.5f; // north, away from the bridge
        }
        // A saved spot inside a hedge (free roam, or a map changed since
        // the save) falls back to the entrance rather than trapping her.
        if (_pendingReturnPosition is Vector2 pose && pose.IsFinite() &&
            float.IsFinite(_pendingReturnYaw) && CanStand(pose))
        {
            _playerPosition = pose;
            _yaw = _pendingReturnYaw;
        }
        _pendingReturnPosition = null;
        _velocity = Vector2.Zero;
        _lookPitchRadians = 0f;
        _lookBackAmount = 0f;
        _lookBackHeld = false;
        // Restored while standing in an opening: one step inside it, so
        // Continue neither walks her straight out nor leaves her stuck there.
        char under = CellAt((Vector2I)_playerPosition.Floor());
        if (under == 'X')
            _playerPosition = new Vector2(_northExitCell.X + 0.5f, _northExitCell.Y + 1.5f);
        else if (under == 'B')
            _playerPosition = new Vector2(_southExitCell.X + 0.5f, _southExitCell.Y - 0.5f);
        _exitArmed = true;
    }

    private void BuildLabels()
    {
        // Keep the exit captions at bottom-left, opposite the torch hand;
        // the narrative and status chips own the top of the view.
        _exitLabel = MakeLabel(string.Empty,
            new Vector2(24, 494), new Vector2(560, 32), 20,
            new Color(0.96f, 0.9f, 0.72f, 0.95f), HorizontalAlignment.Left);
        _titleLabel = MakeLabel("The Hedge Maze",
            new Vector2(24, 526), new Vector2(560, 34), 17,
            new Color(0.88f, 0.94f, 0.82f, 0.95f), HorizontalAlignment.Left);
        bool labelsVisible = !_playWakeIntro;
        _exitLabel.Visible = labelsVisible;
        _titleLabel.Visible = labelsVisible;
    }

    private Label MakeLabel(string text, Vector2 position, Vector2 size, int fontSize,
        Color color, HorizontalAlignment alignment)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Size = size,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 100,
            // The maze node draws its pixel-art hand and torch with
            // nearest filtering; the words keep ordinary filtering.
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        if (_font != null)
            label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.9f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(label);
        // Size again: until wrapping was on, Godot held the label at least as
        // wide as its unwrapped text, which pushed long lines off the picture.
        label.Size = size;
        return label;
    }

    private async Task PlayIntroAsync()
    {
        Dialogue.BeginInputBlock(this);
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!StillHere())
                return;

            if (_playWakeIntro)
            {
                AudioManager.Play(Sfx.BreathSlow, -13f, 0.9f);
                await WakeEyelidsAsync();
                if (!StillHere())
                    return;

                if (_exitLabel != null)
                    _exitLabel.Visible = true;
                if (_titleLabel != null)
                    _titleLabel.Visible = true;
                var gs = GameState.Instance;
                if (gs != null)
                {
                    gs.ClearFlag(IntroPendingFlag, save: false);
                    gs.SetFlag(AwakenedFlag, save: false);
                    gs.SaveGame("Mara woke inside the hedge walls");
                }

                await Say("I'm lying on grass. It's cold. How long was I asleep?");
                if (!StillHere())
                    return;
                await Say("It's night. It was still light a minute ago.");
                if (!StillHere())
                    return;

                if (_hasFlashlight)
                {
                    AudioManager.Play(Sfx.FlashlightClick, -5f);
                    _flashlightOn = true;
                    RaiseHand();
                    QueueRedraw();
                    await WaitSeconds(0.45f);
                    if (!StillHere())
                        return;
                    await Say("I still have Dad's flashlight. Good.");
                    if (!StillHere())
                        return;
                }
                else
                {
                    await Say("I don't have a flashlight. I'll have to use the moonlight.");
                    if (!StillHere())
                        return;
                }

                await Say("Hedges. They're taller than me. Where did the road go?");
                if (!StillHere())
                    return;
                await Say("I don't know where I am. So I'll walk until I do.");
                if (!StillHere())
                    return;
            }
            else if (_hasFlashlight)
            {
                AudioManager.Play(Sfx.FlashlightClick, -7f);
                RaiseHand();
            }

            _exploring = true;
            QueueRedraw();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }

        if (StillHere())
            GameUI.Instance?.ShowMazeGuideOnce();
    }

    private async Task WakeEyelidsAsync()
    {
        if (Settings.ReduceMotionOrDefault())
        {
            await BlinkToAsync(1f, 0.9f);
            return;
        }

        await WaitSeconds(0.7f);
        if (!StillHere())
            return;
        await BlinkToAsync(0.25f, 0.28f);
        await WaitSeconds(0.18f);
        if (!StillHere())
            return;
        await BlinkToAsync(0.02f, 0.22f);
        await WaitSeconds(0.25f);
        if (!StillHere())
            return;
        await BlinkToAsync(0.55f, 0.3f);
        await WaitSeconds(0.2f);
        if (!StillHere())
            return;
        await BlinkToAsync(0.1f, 0.2f);
        await WaitSeconds(0.3f);
        if (!StillHere())
            return;
        await BlinkToAsync(1f, 0.45f);
    }

    private async Task BlinkToAsync(float openFraction, float seconds)
    {
        if (!StillHere())
            return;
        float target = Mathf.Clamp(openFraction, 0f, 1f);
        _eyeTween?.Kill();
        _eyeTween = CreateTween();
        _eyeTween.TweenMethod(Callable.From<float>(SetEyeOpen), _eyeOpen, target, seconds);
        await ToSignal(_eyeTween, Tween.SignalName.Finished);
    }

    private void SetEyeOpen(float openFraction)
    {
        _eyeOpen = Mathf.Clamp(openFraction, 0f, 1f);
        QueueRedraw();
    }

    /// <summary>The same entrance the held-item hand makes everywhere
    /// else: it rises into frame from below over 0.65 s, eased out.</summary>
    private void RaiseHand()
    {
        if (!_hasFlashlight)
            return;
        _handTween?.Kill();
        if (Settings.ReduceMotionOrDefault())
        {
            SetHandRise(0f);
            return;
        }
        _handTween = CreateTween();
        _handTween.TweenMethod(Callable.From<float>(SetHandRise), _handRise, 0f, 0.65f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
    }

    /// <summary>The torch has a button of its own, the way his did:
    /// tap F and the light goes out, tap it again and it comes back.
    /// The torch stays in her hands either way — she is only letting
    /// the light off.</summary>
    private void ToggleFlashlight()
    {
        if (!_hasFlashlight)
            return;
        var gs = GameState.Instance;
        if (gs?.DevToolsEnabled == true && gs.DevFreeFlashlight)
        {
            // A developer has the torch held on; it will not go out.
            AudioManager.Play(Sfx.FlashlightClick, -12f);
            return;
        }

        if (FlashlightSwitchOn)
        {
            gs?.SetFlag("house_flashlight_off", save: false);
        }
        else
        {
            if (gs != null && !gs.TryPrepareFlashlight())
            {
                gs.Toast("The flashlight is still recharging. Wait a moment.");
                QueueRedraw();
                return;
            }
            _flashlightOn = true;
            gs?.ClearFlag("house_flashlight_off", save: false);
        }
        AudioManager.Play(Sfx.FlashlightClick, FlashlightSwitchOn ? -7f : -9f);
        QueueRedraw();
    }

    private void SetHandRise(float value)
    {
        _handRise = Mathf.Clamp(value, 0f, 1f);
        QueueRedraw();
    }

    // ------------------------------------------------------------ input

    public override void _Input(InputEvent @event)
    {
        // Do not steal WASD/C/Space from the pause menu, Bag,
        // Journal notes or any other panel opened over the maze.
        if (GetTree().Paused ||
            (GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen()))
            return;

        // Captured mouse-look reports relative motion even when the cursor
        // would otherwise run into a screen edge. Never infer this delta
        // from the cursor's absolute position while the mode is enabled.
        var gameState = GameState.Instance;
        if (@event is InputEventMouseMotion motion && gameState != null &&
            gameState.DevToolsEnabled && gameState.DevMouseCamera)
        {
            _mouseDeltaX += motion.Relative.X;
            _mouseDeltaY += motion.Relative.Y;
            GetViewport().SetInputAsHandled();
            return;
        }

        // The mouse wheel raises and lowers the developer camera. It
        // comes as button presses, the way the house reads it
        // everywhere else.
        if (@event is InputEventMouseButton wheel && wheel.Pressed)
        {
            if (wheel.ButtonIndex == MouseButton.WheelUp)
                _wheelDelta += 1f;
            else if (wheel.ButtonIndex == MouseButton.WheelDown)
                _wheelDelta -= 1f;
        }

        // Clicking is using, the way it is everywhere else in the
        // house: she reaches for the visible thing only when it is close.
        if (@event is InputEventMouseButton click &&
            click.ButtonIndex == MouseButton.Left && click.Pressed)
        {
            MazeProp clicked = PropUnderMouse();
            if (clicked != null && InputFree())
            {
                GetViewport().SetInputAsHandled();
                _ = InteractWithPropAsync(clicked);
                return;
            }
            if (InputFree() && PropUnderMouse(requireReach: false) != null)
            {
                GetViewport().SetInputAsHandled();
                GameUI.Instance?.ShowToast("Move closer to reach that.", 2.2f, true);
                return;
            }
        }

        if (@event is not InputEventKey keyEvent)
            return;

        if (keyEvent.PhysicalKeycode == Key.F12 && keyEvent.Pressed && !keyEvent.Echo &&
            gameState?.DevToolsEnabled == true)
        {
            CopyCoordinatesFromOverlay();
            GetViewport().SetInputAsHandled();
            return;
        }

        bool capsLock = keyEvent.PhysicalKeycode == Key.Capslock ||
            keyEvent.Keycode == Key.Capslock;
        bool shift = keyEvent.PhysicalKeycode == Key.Shift ||
            keyEvent.Keycode == Key.Shift;
        bool movementKey = capsLock || shift ||
            keyEvent.PhysicalKeycode is
                Key.W or Key.A or Key.S or Key.D or Key.C or Key.Space or
                Key.Left or Key.Right or Key.Up or Key.Down or Key.Pageup or Key.Pagedown or
                Key.L or Key.F;
        if (!movementKey)
            return;

        // Crouching is a tap: one press to go down and stand, one
        // press to come back up.
        if (keyEvent.PhysicalKeycode == Key.C && keyEvent.Pressed &&
            !keyEvent.Echo && InputFree())
        {
            _crouchToggled = !_crouchToggled;
        }

        // The torch has a button of its own: tap L and the light
        // goes out, tap it again and it comes back. She keeps the
        // torch in her hand either way. (F is the house's hand -
        // it is for using the things she is looking at.)
        if (keyEvent.PhysicalKeycode == Key.L && keyEvent.Pressed &&
            !keyEvent.Echo && InputFree())
        {
            ToggleFlashlight();
        }

        // F is the house's hand: use the thing she is looking at when it is within reach.
        if (keyEvent.PhysicalKeycode == Key.F && keyEvent.Pressed &&
            !keyEvent.Echo && InputFree())
        {
            MazeProp looked = PropUnderMouse() ?? PropAtHerFeet();
            if (looked != null)
                _ = InteractWithPropAsync(looked);
            else if (PropUnderMouse(requireReach: false) != null)
                GameUI.Instance?.ShowToast("Move closer to reach that.", 2.2f, true);
        }

        // Looking behind her is a hold, not a tap, so there is nothing
        // to do on the press of Caps Lock: the key is claimed here and
        // the turn itself is read every frame in UpdateLookBack.
        if (keyEvent.PhysicalKeycode == Key.Space && keyEvent.Pressed &&
            !keyEvent.Echo && InputFree())
        {
            TryJump();
        }

        // Space still belongs to a line of dialogue while one is on
        // screen. Every other movement key is claimed here so A
        // cannot arm Anchor and C does nothing else.
        if (!(keyEvent.PhysicalKeycode == Key.Space && Dialogue.IsShowing))
            GetViewport().SetInputAsHandled();
    }

    private bool InputFree() =>
        _exploring && !_leaving && !GetTree().Paused && !SceneManager.IsChanging &&
        !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
        !(GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen());

    private void TryJump()
    {
        if (!_grounded || _crouchAmount > 0.5f)
            return;
        _grounded = false;
        _verticalVelocity = JumpVelocity;
        AudioManager.PlayVaried(Sfx.FootstepDirtB, -15f, 0.84f, 0.03f);
    }

    // ------------------------------------------------------------ simulation

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.05f);
        bool free = InputFree();

        UpdateBeam(dt);
        UpdateCrouch(dt, free);
        UpdateJump(dt);
        UpdateLookBack(dt, free);
        UpdateEyeHeight(dt);
        _storyDimNow = Mathf.MoveToward(_storyDimNow, StoryDim, dt * 1.6f);
        FaceWhoeverIsThere(dt);
        if (free)
        {
            UpdateTurning(dt);
            UpdateLookPitch(dt);
            UpdateMovement(dt);
            CheckExit();
        }
        else
        {
            // A dialogue line, a panel or a scene change is a full stop.
            _velocity = Vector2.Zero;
            _moving = false;
            _running = false;
        }

        UpdateGait(dt);
        UpdateExitHint();
        UpdateDevTools(dt, free);
        _mouseDeltaX = 0f;
        _mouseDeltaY = 0f;
        QueueRedraw();
    }

    // ------------------------------------------------------ developer tools

    /// <summary>The developer tools, all of them switched off unless
    /// the Dev panel says otherwise: where she is, a camera that can
    /// leave her behind, a torch that will not go out, and hedges
    /// that can be walked through.</summary>
    private void UpdateDevTools(float dt, bool free)
    {
        var gs = GameState.Instance;
        bool tools = gs != null && gs.DevToolsEnabled;
        bool wantFreeCamera = tools && gs.DevFreeCamera;
        bool wantMap = tools && gs.DevShowMap;
        bool wantCoordinates = tools && gs.DevShowCoordinates;
        bool hideHud = tools && gs.DevHideHud;

        bool showLabels = !hideHud && !_playWakeIntro && !Dialogue.IsShowing && !ChoicePanel.IsOpen;
        if (_exitLabel != null)
            _exitLabel.Visible = showLabels;
        if (_titleLabel != null)
            _titleLabel.Visible = showLabels;

        if (wantFreeCamera != _freeCamera)
        {
            _freeCamera = wantFreeCamera;
            if (_freeCamera)
            {
                // Start the camera where she is standing, looking
                // the way she is looking.
                _cameraPosition = _playerPosition;
                _cameraYaw = ViewYaw;
                _cameraHeight = _eyeHeight;
            }
        }
        if (wantMap != _devMapOverlay)
        {
            _devMapOverlay = wantMap;
            QueueRedraw();
        }

        if (_freeCamera)
        {
            UpdateFreeCamera(dt, free);
        }
        else
        {
            _cameraPosition = _playerPosition;
            _cameraYaw = ViewYaw;
            _wheelDelta = 0f;
        }

        // The torch can be held on for a developer, whatever the F
        // button says.
        if (tools && gs.DevFreeFlashlight)
            _flashlightOn = true;

        UpdateDevReadout(wantCoordinates);
    }

    /// <summary>The free camera: W/S flies it forward and back, A/D
    /// strafes, the left and right arrows turn it, and the mouse wheel
    /// lifts it over the hedge tops. It goes through everything.</summary>
    private void UpdateFreeCamera(float dt, bool free)
    {
        if (!free)
            return;

        var gs = GameState.Instance;
        bool mouseTurns = gs != null && gs.DevToolsEnabled && gs.DevMouseCamera;
        float turn = 0f;
        if (!mouseTurns)
        {
            if (Input.IsPhysicalKeyPressed(Key.Left))
                turn -= 1f;
            if (Input.IsPhysicalKeyPressed(Key.Right))
                turn += 1f;
        }
        if (turn != 0f)
            _cameraYaw = NormalizeAngle(_cameraYaw + turn * TurnSpeed * dt);

        Vector2 dir = new(Mathf.Cos(_cameraYaw), Mathf.Sin(_cameraYaw));
        Vector2 right = new(-dir.Y, dir.X);
        Vector2 move = Vector2.Zero;
        if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up))
            move += dir;
        if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down))
            move -= dir;
        if (Input.IsPhysicalKeyPressed(Key.A))
            move -= right;
        if (Input.IsPhysicalKeyPressed(Key.D))
            move += right;
        if (move.LengthSquared() > 0f)
            _cameraPosition += move.Normalized() * 6f * dt;

        // The wheel arrives as mouse button presses, not as a
        // per-frame delta, so what it left behind is spent here.
        if (_wheelDelta != 0f)
        {
            _cameraHeight = Mathf.Clamp(_cameraHeight + _wheelDelta * 0.35f, 0.05f, 8f);
            _wheelDelta = 0f;
        }
    }

    private void CopyCoordinatesFromOverlay()
    {
        CopyCoordinatesToClipboard();
        if (_copyCoordinatesButton != null)
        {
            _copyCoordinatesButton.Text = "COPIED";
            _coordinateCopyFeedbackUntilMsec = Time.GetTicksMsec() + 1300;
        }
        GameUI.Instance?.ShowToast("Position copied (F12).", 1.8f, true);
    }

    /// <summary>The readout: where she is, where the camera is, and
    /// how the place is running.</summary>
    private void UpdateDevReadout(bool wantCoordinates)
    {
        if (_devLabel == null)
        {
            // The default map lives in the top-left; keep its readout beside
            // it, below the main HUD so turning coordinates on adds no overlap.
            _devLabel = MakeLabel(string.Empty, new Vector2(194, 136), new Vector2(430, 96), 16,
                new Color(0.72f, 0.92f, 0.72f, 0.92f), HorizontalAlignment.Left);
            _devLabel.Visible = false;
        }

        if (_copyCoordinatesButton == null)
        {
            _copyCoordinatesButton = new Button
            {
                Text = "Copy · F12",
                Position = new Vector2(636, 136),
                Size = new Vector2(100, 34),
                MouseFilter = Control.MouseFilterEnum.Stop,
                FocusMode = Control.FocusModeEnum.None,
                TooltipText = "Copy current maze coordinates and heading (F12)",
                ZIndex = 101,
            };
            if (_font != null)
                _copyCoordinatesButton.AddThemeFontOverride("font", _font);
            _copyCoordinatesButton.AddThemeFontSizeOverride("font_size", 15);
            _copyCoordinatesButton.AddThemeColorOverride("font_color", new Color(0.82f, 0.91f, 0.78f));
            var normal = new StyleBoxFlat
            {
                BgColor = new Color(0.04f, 0.07f, 0.05f, 0.9f),
                BorderColor = new Color(0.48f, 0.63f, 0.46f, 0.8f),
            };
            normal.SetBorderWidthAll(1);
            normal.SetCornerRadiusAll(3);
            var hover = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.19f, 0.12f, 0.96f),
                BorderColor = new Color(0.72f, 0.83f, 0.67f, 0.95f),
            };
            hover.SetBorderWidthAll(1);
            hover.SetCornerRadiusAll(3);
            _copyCoordinatesButton.AddThemeStyleboxOverride("normal", normal);
            _copyCoordinatesButton.AddThemeStyleboxOverride("hover", hover);
            _copyCoordinatesButton.AddThemeStyleboxOverride("pressed", hover);
            _copyCoordinatesButton.Pressed += CopyCoordinatesFromOverlay;
            AddChild(_copyCoordinatesButton);
        }

        _devLabel.Visible = wantCoordinates;
        _copyCoordinatesButton.Visible = wantCoordinates;
        if (Time.GetTicksMsec() >= _coordinateCopyFeedbackUntilMsec)
            _copyCoordinatesButton.Text = "Copy · F12";
        if (!wantCoordinates)
            return;

        int cellX = Mathf.FloorToInt(_playerPosition.X);
        int cellY = Mathf.FloorToInt(_playerPosition.Y);
        float fps = (float)Engine.GetFramesPerSecond();
        string line1 = $"x {_playerPosition.X:0.00}  y {_playerPosition.Y:0.00}   cell {cellX},{cellY}   " +
            $"heading {Mathf.Round(Mathf.RadToDeg(_yaw)) % 360}°";
        string line2 = $"camera x {_cameraPosition.X:0.00}  y {_cameraPosition.Y:0.00}   " +
            $"eye {_eyeHeight:0.00}   fps {fps}" +
            (_freeCamera ? "   FREE CAMERA" : string.Empty) +
            (FlashlightBeamActive ? "   torch on" : "   torch off");
        string line3 = _freeCamera
            ? "free camera: W/S forward/back · A/D strafe · ←/→ turn · wheel raises/lowers · F12 copies"
            : "F12 copies coordinates";
        _devLabel.Text = line1 + "\n" + line2 + (line3.Length > 0 ? "\n" + line3 : string.Empty);
    }

    /// <summary>The beam is Mara's hand on the torch: it follows the
    /// mouse directly, smoothed exactly as the basement, the vent and
    /// the blackout smooth theirs.</summary>
    private void UpdateBeam(float dt)
    {
        var gs = GameState.Instance;
        if (gs != null && gs.DevToolsEnabled && gs.DevMouseCamera)
        {
            _beamPosition = new Vector2(ScreenWidth * 0.5f, ScreenHeight * 0.5f);
            _beamReady = true;
            return;
        }

        Vector2 mouse = GetGlobalMousePosition();
        mouse = new Vector2(
            Mathf.Clamp(mouse.X, 0f, ScreenWidth),
            Mathf.Clamp(mouse.Y, 0f, ScreenHeight));
        if (!_beamReady)
        {
            _beamPosition = mouse;
            _beamReady = true;
            return;
        }

        // A developer can park the circle of light where it is and
        // walk about with it, instead of carrying it on the mouse.
        if (gs != null && gs.DevToolsEnabled && !gs.DevMouseLight)
            return;

        // The mouse is busy with the answers while she is facing somebody,
        // so her hand keeps the light on them by itself.
        float speed = 20f;
        if (_lookAt != null)
        {
            mouse = new Vector2(ScreenWidth * 0.5f, FaceScreenY + 24f);
            speed = 5f;
        }

        float weight = 1f - Mathf.Exp(-speed * Mathf.Max(dt, 0f));
        _beamPosition = _beamPosition.Lerp(mouse, Mathf.Clamp(weight, 0f, 1f));
    }

    private void UpdateCrouch(float dt, bool free)
    {
        // Crouching is a tap, not a hold: one press of C to go down
        // and stand, one press to come back up.
        bool wantsCrouch = free && _crouchToggled;
        _crouchAmount = Mathf.MoveToward(_crouchAmount, wantsCrouch ? 1f : 0f, dt * 6f);
    }

    /// <summary>Looking behind her is something she holds, not
    /// something she taps. Keep the key down and the view turns all
    /// the way round at one calm rate; let it go and the view comes
    /// back to the way she is facing.</summary>
    private void UpdateLookBack(float dt, bool free)
    {
        bool held = free && Input.IsPhysicalKeyPressed(Key.Capslock);
        if (held && !_lookBackHeld)
            AudioManager.Play(Sfx.PageTurn, -15f, 0.82f);
        _lookBackHeld = held;

        float target = held ? 1f : 0f;
        _lookBackAmount = Mathf.MoveToward(_lookBackAmount, target, dt * LookBackTurnRate);
    }

    /// <summary>The camera goes with her body. A crouch drops her
    /// eye, so the hedges lean in over her and the path comes up to
    /// meet her; a jump lifts her, so the whole maze falls away and
    /// settles back when she lands.</summary>
    private void UpdateEyeHeight(float dt)
    {
        float target = _freeCamera
            ? _cameraHeight
            : BaseEyeHeight
                - _crouchAmount * CrouchEyeDrop
                + _jumpHeight * JumpEyeScale
                + _landDip * LandingEyeDip;
        float weight = Mathf.Clamp(1f - Mathf.Exp(-EyeHeightResponse * dt), 0f, 1f);
        _eyeHeight = Mathf.Lerp(_eyeHeight, target, weight);
    }

    private void UpdateJump(float dt)
    {
        if (!_grounded)
        {
            _verticalVelocity -= JumpGravity * dt;
            _jumpHeight += _verticalVelocity * dt;
            if (_jumpHeight <= 0f)
            {
                _jumpHeight = 0f;
                _verticalVelocity = 0f;
                _grounded = true;
                _landDip = 1f;
                AudioManager.PlayVaried(Sfx.FootstepDirtA, -12f, 0.8f, 0.03f);
                _stepPhase = Mathf.Floor(_stepPhase); // the landing is a step
            }
        }
        _landDip = Mathf.MoveToward(_landDip, 0f, dt / 0.3f);
    }

    private void UpdateTurning(float dt)
    {
        // A developer can take the camera off the keys and put it on
        // the mouse: moving the mouse across the screen turns the
        // view, hers or the free camera's.
        var gs = GameState.Instance;
        if (gs != null && gs.DevToolsEnabled && gs.DevMouseCamera)
        {
            float mouseSensitivity = gs.DevMouseSensitivity;
            if (Mathf.Abs(_mouseDeltaX) > 0.01f)
            {
                float mouseTurn = _mouseDeltaX * MouseTurnScale * mouseSensitivity;
                _yaw = NormalizeAngle(_yaw + mouseTurn);
                if (_freeCamera)
                    _cameraYaw = NormalizeAngle(_cameraYaw + mouseTurn);
            }
            _lookPitchRadians = Mathf.Clamp(
                _lookPitchRadians - _mouseDeltaY * MousePitchScale * mouseSensitivity,
                -MaxLookPitch, MaxLookPitch);
            return;
        }

        // While the developer camera has the keys, her body keeps
        // its heading and stays where it is.
        if (_freeCamera)
            return;

        float turn = 0f;
        if (Input.IsPhysicalKeyPressed(Key.Left))
            turn -= 1f;
        if (Input.IsPhysicalKeyPressed(Key.Right))
            turn += 1f;
        if (turn != 0f)
            _yaw = NormalizeAngle(_yaw + turn * TurnSpeed * dt);
    }

    private void UpdateLookPitch(float dt)
    {
        float direction = 0f;
        if (Input.IsPhysicalKeyPressed(Key.Up) || Input.IsPhysicalKeyPressed(Key.Pageup))
            direction += 1f;
        if (Input.IsPhysicalKeyPressed(Key.Down) || Input.IsPhysicalKeyPressed(Key.Pagedown))
            direction -= 1f;
        if (direction == 0f)
            return;

        _lookPitchRadians = Mathf.Clamp(
            _lookPitchRadians + direction * LookPitchSpeed * dt,
            -MaxLookPitch, MaxLookPitch);
    }

    private void UpdateMovement(float dt)
    {
        if (_freeCamera)
        {
            _velocity = Vector2.Zero;
            _moving = false;
            _running = false;
            return;
        }

        float forward = 0f;
        if (Input.IsPhysicalKeyPressed(Key.W))
            forward += 1f;
        if (Input.IsPhysicalKeyPressed(Key.S))
            forward -= 1f;
        float strafe = 0f;
        if (Input.IsPhysicalKeyPressed(Key.A))
            strafe -= 1f;
        if (Input.IsPhysicalKeyPressed(Key.D))
            strafe += 1f;

        bool crouching = _crouchAmount >= 0.45f;
        _running = !crouching && forward > 0f && Input.IsKeyPressed(Key.Shift);
        float speed = crouching ? CrouchSpeed : _running ? RunSpeed : WalkSpeed;
        if (forward < 0f)
            speed *= BackwardFactor;
        if (_lookBackAmount > 0.5f)
            speed *= LookingBackFactor;

        // Looking back changes only the view. Movement stays relative
        // to her body heading; A/D slide sideways without turning it.
        Vector2 facing = new(Mathf.Cos(_yaw), Mathf.Sin(_yaw));
        Vector2 right = new(-facing.Y, facing.X);
        Vector2 movement = facing * forward + right * strafe;
        if (movement.LengthSquared() > 1f)
            movement = movement.Normalized();
        Vector2 desired = movement * speed;
        float weight = Mathf.Clamp(1f - Mathf.Exp(-MovementResponse * dt), 0f, 1f);
        _velocity = _velocity.Lerp(desired, weight);
        if (forward == 0f && strafe == 0f && _velocity.LengthSquared() < 0.0004f)
            _velocity = Vector2.Zero;

        // Free roam walks her straight through the hedges; otherwise
        // she stops at them the way she always has.
        bool noClip = GameState.Instance?.DevNoClip == true &&
            GameState.Instance.DevToolsEnabled;

        Vector2 candidateX = _playerPosition + new Vector2(_velocity.X * dt, 0f);
        if (noClip || CanStand(candidateX))
            _playerPosition.X = candidateX.X;
        else
            _velocity.X = 0f;

        Vector2 candidateY = _playerPosition + new Vector2(0f, _velocity.Y * dt);
        if (noClip || CanStand(candidateY))
            _playerPosition.Y = candidateY.Y;
        else
            _velocity.Y = 0f;

        _moving = (forward != 0f || strafe != 0f) && _velocity.Length() > 0.05f;
    }

    /// <summary>Footfalls on the journeys' cadence, and the hand's
    /// sway riding the same steps.</summary>
    private void UpdateGait(float dt)
    {
        bool crouching = _crouchAmount >= 0.45f;
        float stepSeconds = crouching ? CrouchStepSeconds : _running ? RunStepSeconds : WalkStepSeconds;
        float targetAmpY = crouching ? 2.5f : _running ? 9f : 5f;
        float targetAmpX = crouching ? 2f : _running ? 7f : 4f;
        _bobAmpY = Mathf.MoveToward(_bobAmpY, targetAmpY, dt * 24f);
        _bobAmpX = Mathf.MoveToward(_bobAmpX, targetAmpX, dt * 24f);

        if (_moving && _grounded)
        {
            if (!_stepping)
            {
                _stepping = true;
                if (_bobAmount < 0.2f)
                    _stepPhase = Mathf.Floor(_stepPhase) + 0.55f;
            }

            float before = _stepPhase;
            _stepPhase += dt / stepSeconds;
            if (Mathf.Floor(_stepPhase) > Mathf.Floor(before))
                PlayFootstep(crouching);
            _bobAmount = Mathf.MoveToward(_bobAmount, 1f, dt * 4f);
        }
        else
        {
            _stepping = false;
            _bobAmount = Mathf.MoveToward(_bobAmount, 0f, dt * 3f);
        }
    }

    private void PlayFootstep(bool crouching)
    {
        _footstepAlternate = !_footstepAlternate;
        AudioManager.PlayVaried(
            _footstepAlternate ? Sfx.FootstepDirtA : Sfx.FootstepDirtB,
            crouching ? -19f : _running ? -9.5f : -12f,
            crouching ? 0.86f : _running ? 1.06f : 0.97f,
            0.035f);
    }

    private bool CanStand(Vector2 position)
    {
        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iy = -1; iy <= 1; iy += 2)
            {
                Vector2 corner = position + new Vector2(ix * PlayerRadius, iy * PlayerRadius);
                var cell = new Vector2I(Mathf.FloorToInt(corner.X), Mathf.FloorToInt(corner.Y));
                char tile = CellAt(cell);
                if (IsSolid(tile) || (tile == 'X' && !MazeStory.ExitOpen))
                    return false;
            }
        }
        return true;
    }

    private void CheckExit()
    {
        var cell = new Vector2I(
            Mathf.FloorToInt(_playerPosition.X),
            Mathf.FloorToInt(_playerPosition.Y));
        char tile = CellAt(cell);
        if (tile != 'B' && tile != 'X')
        {
            _exitArmed = true;
            return;
        }
        if (!_exitArmed || _leaving)
            return;

        _exitArmed = false;
        if (tile == 'X')
        {
            var gs = GameState.Instance;
            if (gs != null && !gs.HasFlag(FarSideReachedFlag))
            {
                gs.SetFlag(FarSideReachedFlag, save: false);
                gs.SaveGame("Mara reached the far side of the hedge walls");
            }
            _ = CrossNorthAsync();
        }
        else
        {
            _ = LeaveToAsync(BridgeScenePath);
        }
    }

    /// <summary>Whatever is still lost is lost for good past this point, so
    /// it has to be said out loud. The last room is what seals it.</summary>
    private async Task CrossNorthAsync()
    {
        int lost = GameState.Instance?.LostFragmentCount ?? 0;
        if (lost > 0 && GameState.Instance?.HasFlag(MazeStory.SealedFlag) != true)
        {
            int answer = await ChoicePanel.Ask(this,
                lost == 1
                    ? "You still have one fragment missing in the maze. If you leave now, it is lost for good."
                    : $"You still have {lost} fragments missing in the maze. If you leave now, they are lost for good.",
                "Go Back and Look", "Leave Without");
            if (!StillHere() || answer != 1)
                return;
        }
        await LeaveToAsync(Room7ScenePath);
    }

    private async Task LeaveToAsync(string scenePath)
    {
        if (_leaving)
            return;
        _leaving = true;
        _exploring = false;
        AudioManager.PlayVaried(Sfx.FootstepDirtA, -11f, 0.94f, 0.03f);
        SceneManager.ChangeScene(scenePath);

        await WaitSeconds(0.85f);
        if (StillHere() && _leaving && !SceneManager.IsChanging)
        {
            // A deferred change can be answered "not yet" by the
            // house's ordinary leave prompt. The opening stays
            // disarmed until Mara steps off it and returns, so
            // declining that prompt cannot reopen it every frame.
            _leaving = false;
            _exploring = true;
        }
    }

    private void UpdateExitHint()
    {
        if (_exitLabel == null)
            return;

        Vector2 south = new(_southExitCell.X + 0.5f, _southExitCell.Y + 0.5f);
        Vector2 north = new(_northExitCell.X + 0.5f, _northExitCell.Y + 0.5f);
        string text = string.Empty;
        MazeProp looked = PropUnderMouse() ?? PropAtHerFeet();
        if (looked != null && IsLit(looked.Position))
        {
            // The thing she is looking at comes first: it is the
            // only one of these she can act on.
            text = $"F: {looked.Name}";
        }
        else if (_playerPosition.DistanceTo(south) < 2.25f)
            text = "This Way Leads Back to the Bridge";
        else if (_playerPosition.DistanceTo(north) < 2.45f)
            text = MazeStory.ExitOpen
                ? "The Way Out"
                : "The Way Out Is Blocked by Hedges";
        else if (_lookBackAmount > 0.5f)
            text = "Looking Back";
        else if (_crouchAmount >= 0.45f)
            text = "Crouching";
        else if (_hasFlashlight && !FlashlightSwitchOn)
            text = GameState.Instance?.FlashlightHasCharge == false
                ? "Flashlight Recharging..."
                : GameState.Instance?.FlashlightRecharging == true
                    ? "Flashlight Recharging... (L: Switch On Early)"
                    : "Flashlight Off (L: Switch On)";

        if (text != _exitHintCache)
        {
            _exitHintCache = text;
            _exitLabel.Text = text;
        }
    }

    // ------------------------------------------------------------ world

    private char CellAt(Vector2I cell)
    {
        if (cell.Y < 0 || cell.Y >= _mapRows.Length)
            return '#';
        string row = _mapRows[cell.Y];
        if (cell.X < 0 || cell.X >= row.Length)
            return '#';
        return row[cell.X];
    }

    private static bool IsSolid(char tile) => tile is '#' or 'P' or 'F' or 'T';

    /// <summary>One grid ray. Low garden features block her feet but
    /// not her eyes: they are reported separately and the ray carries
    /// on to the hedge behind them.</summary>
    private RayHit CastRay(float angle, out RayHit shortHit)
    {
        shortHit = default;
        Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
        int mapX = Mathf.FloorToInt(_cameraPosition.X);
        int mapY = Mathf.FloorToInt(_cameraPosition.Y);

        float deltaX = Mathf.Abs(dir.X) < 0.00001f ? 100000f : Mathf.Abs(1f / dir.X);
        float deltaY = Mathf.Abs(dir.Y) < 0.00001f ? 100000f : Mathf.Abs(1f / dir.Y);
        int stepX = dir.X < 0f ? -1 : 1;
        int stepY = dir.Y < 0f ? -1 : 1;
        float sideX = stepX < 0
            ? (_cameraPosition.X - mapX) * deltaX
            : (mapX + 1f - _cameraPosition.X) * deltaX;
        float sideY = stepY < 0
            ? (_cameraPosition.Y - mapY) * deltaY
            : (mapY + 1f - _cameraPosition.Y) * deltaY;

        float distance;
        int side = 0;
        for (int i = 0; i < 72; i++)
        {
            if (sideX < sideY)
            {
                distance = sideX;
                sideX += deltaX;
                mapX += stepX;
                side = 0;
            }
            else
            {
                distance = sideY;
                sideY += deltaY;
                mapY += stepY;
                side = 1;
            }

            var cell = new Vector2I(mapX, mapY);
            char tile = CellAt(cell);
            if (!IsSolid(tile))
                continue;

            Vector2 hitPoint = _cameraPosition + dir * distance;
            float wallX = side == 0
                ? hitPoint.Y - Mathf.Floor(hitPoint.Y)
                : hitPoint.X - Mathf.Floor(hitPoint.X);
            var hit = new RayHit
            {
                Hit = true,
                Distance = Mathf.Max(distance, 0.001f),
                Cell = cell,
                Tile = tile,
                Side = side,
                WallX = Mathf.Clamp(wallX, 0f, 0.999f),
            };

            if (tile == 'F')
            {
                if (!shortHit.Hit)
                    shortHit = hit;
                continue;
            }
            return hit;
        }

        return new RayHit
        {
            Hit = true,
            Distance = 40f,
            Cell = new Vector2I(mapX, mapY),
            Tile = '#',
            Side = side,
            WallX = 0f,
        };
    }

    /// <summary>Where she is looking. The turn behind her is a held
    /// half-turn, so the view eases round and settles again instead
    /// of snapping the way a tap would.</summary>
    private float ViewYaw => NormalizeAngle(_yaw + _lookBackAmount * Mathf.Pi);
    private float LookHorizon => Horizon + ProjectionScale * Mathf.Tan(_lookPitchRadians);

    /// <summary>Project an actual world height through the pitched camera.
    /// Using the angular projection (rather than translating a flat horizon
    /// while leaving every vertical ray unchanged) keeps walls and props
    /// from stretching as Mara looks up or down.</summary>
    private float ProjectWorldY(float worldHeight, float depth)
    {
        float verticalAngle = Mathf.Atan2(worldHeight - _eyeHeight, Mathf.Max(depth, 0.001f))
                              - _lookPitchRadians;
        // Keep points near the camera plane on the visible side of the
        // projection singularity instead of flipping their height when
        // she is close to a wall and looking steeply up or down.
        verticalAngle = Mathf.Clamp(verticalAngle,
            -MaxProjectedVerticalAngle, MaxProjectedVerticalAngle);
        return Horizon - ProjectionScale * Mathf.Tan(verticalAngle);
    }

    /// <summary>Depth of the ground plane at a screen row, after the
    /// camera's pitch is included in that row's viewing ray.</summary>
    private float GroundDepthAtScreenY(float screenY)
    {
        float rayAngle = Mathf.Atan((Horizon - screenY) / ProjectionScale) + _lookPitchRadians;
        float downSlope = -Mathf.Tan(rayAngle);
        if (downSlope <= 0.001f)
            return 30f;
        return Mathf.Clamp(_eyeHeight / downSlope, 0.25f, 30f);
    }

    private float SkyTextureVAtScreenY(float screenY)
    {
        float worldAngle = _lookPitchRadians + Mathf.Atan((Horizon - screenY) / ProjectionScale);
        return Mathf.Max(0f, Horizon - ProjectionScale * Mathf.Tan(worldAngle));
    }

    private float BeamFlicker() => Settings.ReduceMotionOrDefault()
        ? 1f
        : 0.95f + 0.05f * Mathf.Sin(Time.GetTicksMsec() / 57f);

    private float BeamRadiusNow()
    {
        var gs = GameState.Instance;
        float radius = gs?.HasFlag("basement_battery_taken") == true ? StrongBeamRadius : BeamRadius;
        // The brighter bulb she can find on the path reaches further.
        if (gs != null && gs.HasFlag(SpareBatteryFlag))
            radius = StrongBeamRadius;
        if (gs != null && gs.FlashlightBatteryLow)
            radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
        // and a developer can make the torch as big as they like
        if (gs != null && gs.DevToolsEnabled)
            radius *= gs.DevFlashlightScale;
        // The torch loses its nerve when one of them is close.
        return radius * (1f - 0.45f * _storyDimNow);
    }

    /// <summary>A patch of the screen that keeps its light, because
    /// something in the world is lighting it.</summary>
    private readonly struct LightHole
    {
        public readonly Vector2 Centre;
        public readonly float Radius;

        public LightHole(Vector2 centre, float radius)
        {
            Centre = centre;
            Radius = radius;
        }
    }

    /// <summary>How much of Father's torch reaches something at this
    /// depth. The circle itself decides where on screen it lands.</summary>
    private float TorchReach(float depth)
    {
        if (!FlashlightBeamActive)
            return 0f;
        return Mathf.Clamp(1.15f - depth / 7f, 0f, 1f) * BeamFlicker();
    }

    /// <summary>How much of Father's torch reaches something at this
    /// depth. The circle itself decides where on screen it lands.
    ///
    /// The light is stepped, not smoothed: the rest of the house is
    /// painted in flat bands of light and shade, and a smooth
    /// falloff is what makes a drawn scene look like a rendered
    /// one. So the hedges are lit in a handful of steps, the way the
    /// rooms are.</summary>
    /// <summary>What the moon alone gives: enough to walk by when the
    /// flashlight is out.</summary>
    private const float NightLight = 0.4f;

    private float SurfaceLight(float depth) =>
        Posterize(Mathf.Clamp(NightLight + 0.95f * TorchReach(depth), 0.06f, 1.05f));

    /// <summary>The same light, for a place in the world rather than
    /// a distance away: the torch by depth, the garden lamp by how
    /// far it is from her feet.</summary>
    private float SurfaceLight(float depth, Vector2 worldPoint) =>
        Posterize(Mathf.Clamp(NightLight + 0.95f * TorchReach(depth) + LampLightAt(worldPoint), 0.06f, 1.05f));

    /// <summary>Round a light level onto the house's five steps of
    /// paint.</summary>
    private static float Posterize(float light) =>
        Mathf.Clamp(Mathf.Round(light * 4f) * 0.25f, 0.125f, 1f);

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        // The view comes from wherever the camera is: from her own
        // eyes, or from a developer camera that has left her behind.
        float viewYaw = _cameraYaw;

        float horizon = LookHorizon;
        DrawRect(new Rect2(0, 0, ScreenWidth, horizon), SkyColorAt(horizon * 0.5f), true);
        DrawGroundBase(viewYaw);
        DrawWalls(viewYaw);
        DrawGroundTufts(viewYaw);
        DrawProps();

        DrawTorchDarkness();
        DrawSkyAboveWalls(viewYaw);
        DrawTorchRings();
        DrawPropGlows();

        DrawBeamShaft();
        DrawHeldFlashlight();

        DrawRect(new Rect2(0, 0, ScreenWidth, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 626, ScreenWidth, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 0, 24, ScreenHeight), new Color(0, 0, 0, 0.22f), true);
        DrawRect(new Rect2(1128, 0, 24, ScreenHeight), new Color(0, 0, 0, 0.22f), true);
        DrawEyelids();
        DrawDevMap();
    }

    private static Color SkyColorAt(float y)
    {
        float t = Mathf.Clamp(y / Horizon, 0f, 1f);
        return new Color(
            Mathf.Lerp(0.01f, 0.04f, t),
            Mathf.Lerp(0.016f, 0.062f, t),
            Mathf.Lerp(0.036f, 0.105f, t));
    }

    /// <summary>The grass she walks on, painted in the same tiles as
    /// the garden outside and projected with the walls' own eye
    /// height, so it flows past at exactly their speed. Each band of
    /// the floor is one flat quad, so the whole floor costs a couple
    /// of dozen draws rather than a column of them.</summary>
    private void DrawGroundBase(float viewYaw)
    {
        if (_grassTexture == null)
        {
            DrawFlatGround();
            return;
        }

        Vector2 dir = new(Mathf.Cos(viewYaw), Mathf.Sin(viewYaw));
        Vector2 right = new(-dir.Y, dir.X);
        float focal = ScreenWidth * 0.5f / Mathf.Tan(FieldOfView * 0.5f);
        float halfWidth = ScreenWidth * 0.5f / focal;
        Vector2 textureSize = new(_grassTexture.GetWidth(), _grassTexture.GetHeight());
        var points = new Vector2[4];
        var uvs = new Vector2[4];
        var colors = new Color[4];

        const int bands = 16;
        float horizon = LookHorizon;
        float bandHeight = (ScreenHeight - horizon) / bands;
        for (int band = 0; band < bands; band++)
        {
            float y0 = horizon + band * bandHeight;
            float y1 = Mathf.Min(y0 + bandHeight, ScreenHeight);
            float depthFar = GroundDepthAtScreenY(y0);
            float depthNear = GroundDepthAtScreenY(y1);

            Vector2 farLeft = _cameraPosition + dir * depthFar - right * (halfWidth * depthFar);
            Vector2 farRight = _cameraPosition + dir * depthFar + right * (halfWidth * depthFar);
            Vector2 nearRight = _cameraPosition + dir * depthNear + right * (halfWidth * depthNear);
            Vector2 nearLeft = _cameraPosition + dir * depthNear - right * (halfWidth * depthNear);

            points[0] = new Vector2(0f, y0);
            points[1] = new Vector2(ScreenWidth, y0);
            points[2] = new Vector2(ScreenWidth, y1);
            points[3] = new Vector2(0f, y1);
            uvs[0] = Norm(new Vector2(farLeft.X * GrassTexScale, farLeft.Y * GrassTexScale), textureSize);
            uvs[1] = Norm(new Vector2(farRight.X * GrassTexScale, farRight.Y * GrassTexScale), textureSize);
            uvs[2] = Norm(new Vector2(nearRight.X * GrassTexScale, nearRight.Y * GrassTexScale), textureSize);
            uvs[3] = Norm(new Vector2(nearLeft.X * GrassTexScale, nearLeft.Y * GrassTexScale), textureSize);
            // The lamp lights the grass it stands on as well as the
            // hedges; the band is judged from the point of it directly
            // in front of her.
            Vector2 farPoint = _cameraPosition + dir * depthFar;
            Vector2 nearPoint = _cameraPosition + dir * depthNear;
            float lightFar = SurfaceLight(depthFar, farPoint);
            float lightNear = SurfaceLight(depthNear, nearPoint);
            colors[0] = colors[1] = ScaleColor(Colors.White, lightFar);
            colors[2] = colors[3] = ScaleColor(Colors.White, lightNear);
            DrawPolygon(points, colors, uvs, _grassTexture);
        }
    }

    /// <summary>The flat green the floor used to be, kept for the
    /// moment before the painted grass is available.</summary>
    private void DrawFlatGround()
    {
        float horizon = LookHorizon;
        for (float y = horizon; y < ScreenHeight; y += 12f)
        {
            float height = Mathf.Min(12f, ScreenHeight - y);
            float centre = y + height * 0.5f;
            float depth = GroundDepthAtScreenY(centre);
            float light = SurfaceLight(depth);
            DrawRect(new Rect2(0, y, ScreenWidth, height),
                ScaleColor(new Color(0.055f, 0.15f, 0.06f), light), true);
        }
    }

    private void DrawWalls(float viewYaw)
    {
        float tanHalfFov = Mathf.Tan(FieldOfView * 0.5f);
        _drawViewYaw = viewYaw;

        for (int column = 0; column < ColumnCount; column++)
        {
            float screenX = column * ColumnWidth;
            float centerX = screenX + ColumnWidth * 0.5f;
            float cameraX = 2f * centerX / ScreenWidth - 1f;
            float rayAngle = viewYaw + Mathf.Atan(cameraX * tanHalfFov);
            _rayAngleByColumn[column] = rayAngle;
            float fisheye = Mathf.Cos(rayAngle - viewYaw);
            RayHit hit = CastRay(rayAngle, out RayHit shortHit);

            float depth = Mathf.Max(hit.Distance * fisheye, 0.05f);
            _depthByColumn[column] = depth;
            float top = DrawWallSlice(screenX, depth, hit, out float crown);
            float skyLimit = top - crown;

            if (shortHit.Hit && shortHit.Distance < hit.Distance)
            {
                float shortDepth = Mathf.Max(shortHit.Distance * fisheye, 0.05f);
                _shortDepthByColumn[column] = shortDepth;
                // Close enough, the low fountain can stand taller on
                // screen than a far hedge; the sky must not clip it.
                float shortTop = DrawWallSlice(screenX, shortDepth, shortHit, out _);
                skyLimit = Mathf.Min(skyLimit, shortTop);
            }
            else
            {
                _shortDepthByColumn[column] = float.MaxValue;
            }
            _skyLimitByColumn[column] = Mathf.Clamp(skyLimit, 0f, Mathf.Max(0f, LookHorizon));
        }
    }

    /// <summary>How tall a wall of this kind stands, in world units
    /// measured from the path she walks on.</summary>
    private static float WallTopUnits(char tile) => tile switch
    {
        'F' => FountainHeight,
        'P' => PillarHeight,
        'T' => TopiaryHeight,
        _ => HedgeWallHeight,
    };

    private Texture2D WallTextureFor(char tile) => tile switch
    {
        'P' => _stoneTexture,
        'F' => _stoneTexture,
        _ => _hedgeTexture,
    };

    /// <summary>Draw one projected slice; returns its top edge.</summary>
    private float DrawWallSlice(float screenX, float depth, RayHit hit, out float crown)
    {
        crown = 0f;
        float wallTop = WallTopUnits(hit.Tile);
        float bottom = ProjectWorldY(0f, depth);
        float top = ProjectWorldY(wallTop, depth);
        float groundAngle = Mathf.Atan2(-_eyeHeight, depth) - _lookPitchRadians;
        float groundDerivative = depth / Mathf.Max(depth * depth + _eyeHeight * _eyeHeight, 0.001f);
        float groundLineHeight = ProjectionScale * groundDerivative /
            Mathf.Max(Mathf.Cos(groundAngle) * Mathf.Cos(groundAngle), 0.1f);

        // The rays down this column: the left edge, the middle and
        // the right edge of it.
        float tanHalfFov = Mathf.Tan(FieldOfView * 0.5f);
        float phiLeft = Mathf.Atan((2f * screenX / ScreenWidth - 1f) * tanHalfFov);
        float phiRight = Mathf.Atan((2f * (screenX + ColumnWidth) / ScreenWidth - 1f) * tanHalfFov);
        float phiCentre = Mathf.Atan((2f * (screenX + ColumnWidth * 0.5f) / ScreenWidth - 1f) * tanHalfFov);
        Vector2 dirLeft = new(Mathf.Cos(_drawViewYaw + phiLeft), Mathf.Sin(_drawViewYaw + phiLeft));
        Vector2 dirRight = new(Mathf.Cos(_drawViewYaw + phiRight), Mathf.Sin(_drawViewYaw + phiRight));
        Vector2 dirCentre = new(Mathf.Cos(_drawViewYaw + phiCentre), Mathf.Sin(_drawViewYaw + phiCentre));

        // The wall's own place in the world, so the garden lamp can
        // reach the hedge it stands beside.
        Vector2 wallPoint = _cameraPosition + dirCentre * hit.Distance;
        float light = SurfaceLight(depth, wallPoint) * (hit.Side == 0 ? 1f : 0.84f);

        Texture2D texture = WallTextureFor(hit.Tile);
        if (texture == null)
        {
            DrawFlatWallSlice(screenX, top, bottom, hit, light);
            return top;
        }

        float texScale = hit.Tile is 'P' or 'F' ? StoneTexScale : HedgeTexScale;

        // u runs along the face of the wall: the world coordinate
        // that runs along it (Y for a wall that faces along X, X for
        // a wall that faces along Y). It is worked out separately for
        // each end of the column by asking where the ray at that end
        // of the column would meet the face, so neighbouring columns
        // show one unbroken stretch of hedge instead of eight little
        // pictures of one.

        float uLeft;
        float uRight;
        if (hit.Side == 0)
        {
            float faceX = dirCentre.X > 0f ? hit.Cell.X : hit.Cell.X + 1f;
            float across = faceX - _cameraPosition.X;
            float yLeft = _cameraPosition.Y + across * (dirLeft.Y / dirLeft.X);
            float yRight = _cameraPosition.Y + across * (dirRight.Y / dirRight.X);
            uLeft = yLeft * texScale;
            uRight = yRight * texScale;
        }
        else
        {
            float faceY = dirCentre.Y > 0f ? hit.Cell.Y : hit.Cell.Y + 1f;
            float across = faceY - _cameraPosition.Y;
            float xLeft = _cameraPosition.X + across * (dirLeft.X / dirLeft.Y);
            float xRight = _cameraPosition.X + across * (dirRight.X / dirRight.Y);
            uLeft = xLeft * texScale;
            uRight = xRight * texScale;
        }

        // A wall seen almost edge-on would otherwise smear the whole
        // tile into one column; it is held to a sane stretch instead.
        float uSpread = Mathf.Abs(uRight - uLeft);
        float maxSpread = ColumnWidth / FocalLength * depth * texScale * 4f;
        if (uSpread > maxSpread && uSpread > 0.001f)
        {
            float centre = (uLeft + uRight) * 0.5f;
            uLeft = centre - maxSpread * 0.5f;
            uRight = centre + maxSpread * 0.5f;
        }

        Color shade = ScaleColor(Colors.White, Mathf.Clamp(light, 0f, 1.05f));
        if (hit.Tile == 'F')
            shade = new Color(shade.R * 0.72f, shade.G * 0.86f, shade.B, shade.A);

        Vector2 textureSize = new(texture.GetWidth(), texture.GetHeight());
        var points = new Vector2[4];
        var uvs = new Vector2[4];
        var colors = new[] { shade, shade, shade, shade };
        // A single flat quad maps vertical texture coordinates linearly
        // even though a pitched pinhole camera projects height nonlinearly.
        // Divide the wall into short world-height bands so the UVs follow
        // the camera projection instead of stretching the whole hedge.
        for (int band = 0; band < WallVerticalSegments; band++)
        {
            float bottomHeight = wallTop * band / WallVerticalSegments;
            float topHeight = wallTop * (band + 1) / WallVerticalSegments;
            float bandTop = ProjectWorldY(topHeight, depth);
            float bandBottom = ProjectWorldY(bottomHeight, depth);
            if (bandBottom <= bandTop)
                continue;

            float vTop = (wallTop - topHeight) * texScale;
            float vBottom = (wallTop - bottomHeight) * texScale;
            points[0] = new Vector2(screenX, bandTop);
            points[1] = new Vector2(screenX + ColumnWidth + 1f, bandTop);
            points[2] = new Vector2(screenX + ColumnWidth + 1f, bandBottom);
            points[3] = new Vector2(screenX, bandBottom);
            uvs[0] = Norm(new Vector2(uLeft, vTop), textureSize);
            uvs[1] = Norm(new Vector2(uRight, vTop), textureSize);
            uvs[2] = Norm(new Vector2(uRight, vBottom), textureSize);
            uvs[3] = Norm(new Vector2(uLeft, vBottom), textureSize);
            DrawPolygon(points, colors, uvs, texture);
        }

        if (hit.Tile is '#' or 'T')
        {
            crown = DrawHedgeCrown(screenX, top, bottom, hit, uLeft, uRight, groundLineHeight, shade);
            DrawHedgeBase(screenX, bottom, groundLineHeight, uLeft, uRight, shade);
        }
        else if (hit.Tile == 'F')
        {
            float rimY = top + Mathf.Min(18f, (bottom - top) * 0.14f);
            DrawRect(new Rect2(screenX, top, ColumnWidth + 1f, Mathf.Max(2f, (bottom - top) * 0.05f)),
                ScaleColor(new Color(0.5f, 0.54f, 0.55f), light), true);
            DrawRect(new Rect2(screenX, rimY, ColumnWidth + 1f, 4f),
                ScaleColor(new Color(0.35f, 0.55f, 0.68f), light), true);
        }
        return top;
    }

    /// <summary>The flat colours the walls were before they were
    /// painted, kept for the moment before the tiles are available.</summary>
    private void DrawFlatWallSlice(float screenX, float top, float bottom, RayHit hit, float light)
    {
        Color baseColor = hit.Tile switch
        {
            'P' => new Color(0.34f, 0.35f, 0.34f),
            'F' => new Color(0.28f, 0.36f, 0.4f),
            'T' => new Color(0.035f, 0.24f, 0.07f),
            _ => new Color(0.045f, 0.27f, 0.075f),
        };
        DrawRect(new Rect2(screenX, top, ColumnWidth + 1f, bottom - top),
            ScaleColor(baseColor, light), true);
    }

    /// <summary>A hand's width of leaves over the top of the hedge,
    /// so the skyline is cut and not shaved.</summary>
    private float DrawHedgeCrown(float screenX, float top, float bottom, RayHit hit,
        float uLeft, float uRight, float groundLineHeight, Color shade)
    {
        float height = bottom - top;
        // Only the near hedges are tall enough on screen for a fringe
        // of leaves over the top to be worth the draw.
        if (height <= 46f || _hedgeTexture == null)
            return 0f;

        float crown = Hash01(hit.Cell.X * 9, hit.Cell.Y * 5, 31) * Mathf.Min(12f, height * 0.08f);
        if (crown < 1.5f)
            return 0f;

        float v = crown / groundLineHeight * HedgeTexScale;
        Vector2 textureSize = new(_hedgeTexture.GetWidth(), _hedgeTexture.GetHeight());
        var points = new Vector2[]
        {
            new Vector2(screenX, top - crown),
            new Vector2(screenX + ColumnWidth + 1f, top - crown),
            new Vector2(screenX + ColumnWidth + 1f, top + 1f),
            new Vector2(screenX, top + 1f),
        };
        var uvs = new Vector2[]
        {
            Norm(new Vector2(uLeft, 0f), textureSize),
            Norm(new Vector2(uRight, 0f), textureSize),
            Norm(new Vector2(uRight, v), textureSize),
            Norm(new Vector2(uLeft, v), textureSize),
        };
        Color crownShade = shade;
        if (hit.Tile == 'T')
            crownShade = new Color(shade.R * 0.72f, shade.G * 0.92f, shade.B, shade.A);
        DrawPolygon(points, new Color[] { crownShade, crownShade, crownShade, crownShade }, uvs,
            _hedgeTexture);

        // A cool, very faint moon edge catches only the uppermost leaves;
        // the hedge faces remain governed by the existing torch beam.
        float rimWidth = ColumnWidth * (0.35f + 0.65f * Hash01(hit.Cell.X, hit.Cell.Y, 83));
        DrawRect(new Rect2(screenX, top - crown, rimWidth, Mathf.Min(2.5f, crown)),
            new Color(0.62f, 0.7f, 0.82f, 0.18f), true);
        return crown;
    }

    /// <summary>The roots and rough grass at the foot of the hedge,
    /// so it is planted in the ground instead of standing on it.</summary>
    private void DrawHedgeBase(float screenX, float bottom, float groundLineHeight,
        float uLeft, float uRight, Color shade)
    {
        if (_hedgeBaseTexture == null)
            return;

        float bandHeight = HedgeBaseHeight * groundLineHeight;
        if (bandHeight < 2f)
            return;

        float baseScale = _hedgeBaseTexture.GetWidth() / 1.78f;
        Vector2 textureSize = new(_hedgeBaseTexture.GetWidth(), _hedgeBaseTexture.GetHeight());
        var points = new Vector2[]
        {
            new Vector2(screenX, bottom - bandHeight),
            new Vector2(screenX + ColumnWidth + 1f, bottom - bandHeight),
            new Vector2(screenX + ColumnWidth + 1f, bottom + 1f),
            new Vector2(screenX, bottom + 1f),
        };
        var uvs = new Vector2[]
        {
            Norm(new Vector2(uLeft / HedgeTexScale * baseScale, 0f), textureSize),
            Norm(new Vector2(uRight / HedgeTexScale * baseScale, 0f), textureSize),
            Norm(new Vector2(uRight / HedgeTexScale * baseScale, textureSize.Y), textureSize),
            Norm(new Vector2(uLeft / HedgeTexScale * baseScale, textureSize.Y), textureSize),
        };
        DrawPolygon(points, new Color[] { shade, shade, shade, shade }, uvs, _hedgeBaseTexture);
    }

    /// <summary>Grass tufts and pebbles fixed in the world and
    /// projected with the walls' own eye height, so the ground flows
    /// past at exactly the speed the hedge bases do.</summary>
    private void DrawGroundTufts(float viewYaw)
    {
        Vector2 dir = new(Mathf.Cos(viewYaw), Mathf.Sin(viewYaw));
        Vector2 right = new(-dir.Y, dir.X);
        float focal = ScreenWidth * 0.5f / Mathf.Tan(FieldOfView * 0.5f);
        int px = Mathf.FloorToInt(_cameraPosition.X);
        int py = Mathf.FloorToInt(_cameraPosition.Y);

        for (int cy = py - 6; cy <= py + 6; cy++)
        {
            for (int cx = px - 6; cx <= px + 6; cx++)
            {
                char groundTile = CellAt(new Vector2I(cx, cy));
                if (IsSolid(groundTile))
                    continue;

                var world = new Vector2(
                    cx + 0.08f + 0.84f * Hash01(cx, cy, 11),
                    cy + 0.08f + 0.84f * Hash01(cx, cy, 23));
                Vector2 rel = world - _cameraPosition;
                float depth = rel.Dot(dir);
                if (depth < 0.18f || depth > 6.5f)
                    continue;

                float screenX = ScreenWidth * 0.5f + rel.Dot(right) / depth * focal;
                if (screenX < -12f || screenX > ScreenWidth + 12f)
                    continue;
                int column = Mathf.Clamp(Mathf.FloorToInt(screenX / ColumnWidth), 0, ColumnCount - 1);
                if (depth > _depthByColumn[column] || depth > _shortDepthByColumn[column])
                    continue;

                float screenY = ProjectWorldY(0f, depth);
                if (screenY > ScreenHeight + 4f)
                    continue;

                float hash = Hash01(cx * 3, cy * 5, 71);
                float size = Mathf.Clamp(9f / depth, 2f, 12f);
                float light = SurfaceLight(depth, world);
                Vector2 ground = new(screenX, screenY);

                // The painted ground already carries uneven earth, leaves
                // and stones. A sparse, fixed-world accent pass adds little
                // weeds, fallen leaves, exposed roots and moon-muted flowers
                // without turning the paths into a cluttered carpet.
                if (hash > 0.965f || (groundTile == 'w' && hash > 0.35f))
                {
                    Color stem = ScaleColor(new Color(0.28f, 0.36f, 0.22f), light);
                    Color bloom = ScaleColor(new Color(0.66f, 0.66f, 0.57f), light);
                    int flowers = groundTile == 'w' ? 3 : 1;
                    for (int flower = 0; flower < flowers; flower++)
                    {
                        float offset = (flower - (flowers - 1) * 0.5f) * size * 0.34f;
                        Vector2 foot = ground + new Vector2(offset, size * 0.12f);
                        Vector2 head = ground + new Vector2(offset - size * 0.04f, -size * 0.38f);
                        DrawLine(foot, head, stem, Mathf.Max(1f, size * 0.08f));
                        DrawCircle(head, Mathf.Max(1f, size * 0.11f), bloom);
                    }
                }
                else if (hash > 0.90f)
                {
                    Color pebble = ScaleColor(new Color(0.35f, 0.34f, 0.30f), light);
                    DrawRect(new Rect2(ground.X - size * 0.3f, ground.Y - size * 0.1f,
                        size * 0.6f, Mathf.Max(1.5f, size * 0.22f)), pebble, true);
                }
                else if (hash > 0.83f)
                {
                    Color leaf = ScaleColor(new Color(0.42f, 0.29f, 0.16f), light);
                    DrawLine(ground + new Vector2(-size * 0.32f, size * 0.06f),
                        ground + new Vector2(size * 0.3f, -size * 0.08f), leaf,
                        Mathf.Max(1f, size * 0.2f));
                    DrawLine(ground + new Vector2(-size * 0.1f, 0f),
                        ground + new Vector2(size * 0.01f, -size * 0.22f),
                        ScaleColor(new Color(0.57f, 0.4f, 0.22f), light), 1f);
                }
                else if (hash > 0.76f)
                {
                    Color root = ScaleColor(new Color(0.29f, 0.22f, 0.15f), light);
                    DrawLine(ground + new Vector2(-size * 0.46f, 0f),
                        ground + new Vector2(size * 0.42f, -size * 0.08f), root,
                        Mathf.Max(1f, size * 0.12f));
                }
                else
                {
                    Color weed = ScaleColor(new Color(0.11f, 0.29f, 0.12f), light);
                    DrawLine(ground + new Vector2(-size * 0.24f, 0f),
                        ground + new Vector2(-size * 0.16f, -size * 0.34f), weed, 1f);
                    DrawLine(ground + new Vector2(size * 0.08f, 0f),
                        ground + new Vector2(size * 0.2f, -size * 0.28f), weed, 1f);
                }
            }
        }
    }

    /// <summary>The flashlight circle, drawn exactly as the basement
    /// draws it: the dark comes on in small steps around it.</summary>
    private void DrawTorchDarkness()
    {
        // The lamp is a light of its own: the torch's dark is kept
        // out of it, or the garden would go out again the moment
        // she turned the torch off.
        bool lampOn = LampLightCircle(out Vector2 lampCentre, out float lampRadius);

        if (!FlashlightBeamActive)
        {
            // Moonlit silhouettes only, and the lamp's soft patch of light.
            if (!lampOn)
            {
                DrawRect(new Rect2(0, 0, ScreenWidth, ScreenHeight),
                    new Color(0.002f, 0.002f, 0.005f, 0.42f), true);
                return;
            }
            var dark = new Color(0.002f, 0.002f, 0.005f, BlackoutOverlay.DarknessPerStep(0.42f));
            for (int step = 0; step < BlackoutOverlay.BeamSteps; step++)
            {
                _softHoles.Clear();
                _softHoles.Add(new LightHole(lampCentre, BlackoutOverlay.BeamStepRadius(lampRadius * 0.7f, lampRadius * 0.5f, step)));
                DrawDarkOutsideHoles(dark, _softHoles);
            }
            return;
        }

        float radius = BeamRadiusNow();
        var layer = new Color(0.002f, 0.002f, 0.004f, BlackoutOverlay.DarknessPerStep(0.514f));
        for (int step = 0; step < BlackoutOverlay.BeamSteps; step++)
        {
            _softHoles.Clear();
            if (lampOn)
                _softHoles.Add(new LightHole(lampCentre, BlackoutOverlay.BeamStepRadius(lampRadius * 0.8f, lampRadius * 0.3f, step)));
            _softHoles.Add(new LightHole(_beamPosition, BlackoutOverlay.BeamStepRadius(radius, 72f, step)));
            DrawDarkOutsideHoles(layer, _softHoles);
        }
    }

    private void DrawTorchRings()
    {
        // The flashlight circle is already the clear patch left by the
        // darkness pass. Keep only the developer reticle when the torch is off;
        // no extra warm rings or item glows sit inside the beam.
        if (FlashlightBeamActive)
            return;

        var gs = GameState.Instance;
        if (gs != null && gs.DevToolsEnabled && gs.DevMouseCamera)
            DrawCircle(new Vector2(ScreenWidth * 0.5f, ScreenHeight * 0.5f),
                3f, new Color(1f, 0.92f, 0.68f, 0.62f));
    }

    /// <summary>The dark, laid down everywhere except inside the
    /// patches of light. It is drawn in horizontal strips, the way
    /// the rest of the house lays its shadow down, so the edges of
    /// a circle of light stay soft and stepped rather than smooth.</summary>
    private void DrawDarkOutsideHoles(Color dark, List<LightHole> holes)
    {
        const float stripHeight = 3f; // whole pixels, touching, never overlapping
        float fullFrom = 0f;
        bool fullRun = false;

        for (float y = 0f; y < ScreenHeight; y += stripHeight)
        {
            float height = Mathf.Min(stripHeight, ScreenHeight - y);
            float centreY = y + height * 0.5f;

            // What this strip of the screen keeps: the widths of
            // every circle of light that reaches it.
            _litSpans.Clear();
            foreach (LightHole hole in holes)
            {
                float dy = centreY - hole.Centre.Y;
                if (Mathf.Abs(dy) >= hole.Radius)
                    continue;
                float half = Mathf.Sqrt(Mathf.Max(0f, hole.Radius * hole.Radius - dy * dy));
                float left = Mathf.Clamp(Mathf.Round((hole.Centre.X - half) / stripHeight) * stripHeight, 0f, ScreenWidth);
                float right = Mathf.Clamp(Mathf.Round((hole.Centre.X + half) / stripHeight) * stripHeight, 0f, ScreenWidth);
                if (right > left)
                    _litSpans.Add(new Vector2(left, right));
            }

            if (_litSpans.Count == 0)
            {
                // Nothing lit here: let the dark run on rather than
                // laying it down a strip at a time.
                if (!fullRun)
                {
                    fullRun = true;
                    fullFrom = y;
                }
                continue;
            }

            if (fullRun)
            {
                fullRun = false;
                DrawRect(new Rect2(0, fullFrom, ScreenWidth, y - fullFrom), dark, true);
            }

            if (_litSpans.Count == 2 && _litSpans[0].X > _litSpans[1].X)
            {
                Vector2 first = _litSpans[0];
                _litSpans[0] = _litSpans[1];
                _litSpans[1] = first;
            }
            float cursor = 0f;
            foreach (Vector2 span in _litSpans)
            {
                if (span.X > cursor)
                    DrawRect(new Rect2(cursor, y, span.X - cursor, height), dark, true);
                cursor = Mathf.Max(cursor, span.Y);
            }
            if (cursor < ScreenWidth)
                DrawRect(new Rect2(cursor, y, ScreenWidth - cursor, height), dark, true);
        }

        if (fullRun)
            DrawRect(new Rect2(0, fullFrom, ScreenWidth, ScreenHeight - fullFrom), dark, true);
    }

    /// <summary>How much of the garden lamp's own light reaches a
    /// place in the world. It is a second light, not the torch: it
    /// does not move, it does not flicker, and it stays on.</summary>
    private float LampLightAt(Vector2 worldPoint)
    {
        float best = 0f;
        foreach (MazeProp prop in _props)
        {
            if (prop.Taken || prop.Kind != PropKind.Lamp || !prop.SwitchedOn)
                continue;
            float reach = Mathf.Clamp(1f - worldPoint.DistanceTo(prop.Position) / LampLightRadius, 0f, 1f);
            if (reach > best)
                best = reach;
        }
        return best * 0.9f;
    }

    /// <summary>Where the lit lamp's light falls on screen, and how
    /// far it spreads, for the torch's dark to be kept out of. This
    /// is the light rather than the lamp: it spills round a corner
    /// and over a hedge, so it is found by its place in the world and
    /// not by whether the post itself can be seen.</summary>
    private bool LampLightCircle(out Vector2 centre, out float radius)
    {
        centre = Vector2.Zero;
        radius = 0f;
        foreach (MazeProp prop in _props)
        {
            if (prop.Taken || prop.Kind != PropKind.Lamp || !prop.SwitchedOn)
                continue;

            Vector2 dir = new(Mathf.Cos(_cameraYaw), Mathf.Sin(_cameraYaw));
            Vector2 right = new(-dir.Y, dir.X);
            Vector2 rel = prop.Position - _cameraPosition;
            float depth = rel.Dot(dir);
            if (depth < 0.4f)
                continue; // it is behind her
            // A hedge in front of the lamp hides its light as well. Coming
            // round a corner, the light grows with the part that can be seen.
            if (!PropRect(prop, out Rect2 whole, out float away))
                continue;
            float seen = VisiblePartOfRect(whole, away).Size.X / Mathf.Max(whole.Size.X, 1f);
            if (seen <= 0.02f)
                continue;

            float screenX = ScreenWidth * 0.5f + rel.Dot(right) / depth * FocalLength;
            float groundY = ProjectWorldY(0f, depth);
            float topY = ProjectWorldY(prop.HeightUnits, depth);
            float heightPx = Mathf.Max(groundY - topY, 1f);
            centre = new Vector2(screenX, groundY - heightPx * 0.82f);

            // It grows as she comes up to it, but it is a patch of
            // light standing in the dark, not the end of the dark:
            // it never grows past a circle the torch could match.
            radius = Mathf.Min(LampLightRadius * ProjectionScale / depth * 0.55f, 300f) * Mathf.Sqrt(Mathf.Min(seen, 1f));
            return true;
        }
        return false;
    }

    /// <summary>The torch lights hedges, not the sky. After the dark
    /// is laid down, the night sky is put back wherever it shows
    /// above the hedge tops, so the walls keep a moonlit outline.</summary>
    private void DrawSkyAboveWalls(float viewYaw)
    {
        if (_skyTexture != null)
            DrawPaintedSky(viewYaw);
        else
            DrawFlatSky();

        float tanHalfFov = Mathf.Tan(FieldOfView * 0.5f);
        float moonRelative = NormalizeAngle(2.45f - viewYaw);
        if (Mathf.Abs(moonRelative) < FieldOfView * 0.55f)
        {
            float moonX = ScreenWidth * 0.5f +
                Mathf.Tan(moonRelative) / tanHalfFov * ScreenWidth * 0.5f;
            float moonWorldAngle = Mathf.Atan((Horizon - 88f) / ProjectionScale);
            float moonY = Horizon - ProjectionScale * Mathf.Tan(moonWorldAngle - _lookPitchRadians);
            var moon = new Vector2(moonX, moonY);
            DrawSkyDisc(moon, 31f, new Color(0.72f, 0.8f, 0.92f, 0.13f));
            DrawSkyDisc(moon, 19f, new Color(0.78f, 0.84f, 0.92f, 0.72f));
            DrawSkyDisc(moon + new Vector2(7, -3), 15f, new Color(0.018f, 0.03f, 0.055f, 0.82f));
        }
    }

    /// <summary>The painted night sky, put back in above the hedge
    /// tops once the torch's dark has been laid down, so the walls
    /// keep a moonlit outline and the clouds drift as she turns.</summary>
    private void DrawPaintedSky(float viewYaw)
    {
        float tanHalfFov = Mathf.Tan(FieldOfView * 0.5f);
        float vScale = _skyTexture.GetHeight() / Horizon;
        Vector2 textureSize = new(_skyTexture.GetWidth(), _skyTexture.GetHeight());
        Color tint = new Color(0.92f, 0.96f, 1f, 1f);

        for (int column = 0; column < ColumnCount; column++)
        {
            float limit = _skyLimitByColumn[column];
            if (limit <= 0.5f)
                continue;

            float x0 = column * ColumnWidth;
            float x1 = x0 + ColumnWidth;
            float u0 = (viewYaw + Mathf.Atan((2f * x0 / ScreenWidth - 1f) * tanHalfFov)) * SkyPixelsPerRadian;
            float u1 = (viewYaw + Mathf.Atan((2f * x1 / ScreenWidth - 1f) * tanHalfFov)) * SkyPixelsPerRadian;
            // Sample a fixed angular sky texture through the pitched
            // view. Looking up/down crops it; it never stretches to fit.
            float vTop = SkyTextureVAtScreenY(0f) * vScale;
            float vBottom = SkyTextureVAtScreenY(limit) * vScale;

            var points = new Vector2[]
            {
                new Vector2(x0, 0f),
                new Vector2(x1, 0f),
                new Vector2(x1, limit),
                new Vector2(x0, limit),
            };
            var uvs = new Vector2[]
            {
                Norm(new Vector2(u0, vTop), textureSize),
                Norm(new Vector2(u1, vTop), textureSize),
                Norm(new Vector2(u1, vBottom), textureSize),
                Norm(new Vector2(u0, vBottom), textureSize),
            };
            DrawPolygon(points, new Color[] { tint, tint, tint, tint }, uvs, _skyTexture);
        }
    }

    /// <summary>Godot's polygons want their texture coordinates as a
    /// fraction of the texture, not as a pixel in it.</summary>
    private static Vector2 Norm(Vector2 pixelUv, Vector2 textureSize) => new(
        pixelUv.X / Mathf.Max(textureSize.X, 1f),
        pixelUv.Y / Mathf.Max(textureSize.Y, 1f));

    /// <summary>The flat night the sky was before it was painted.</summary>
    private void DrawFlatSky()
    {
        float horizon = LookHorizon;
        for (float y = 0f; y < horizon; y += SkyBand)
        {
            float bandBottom = Mathf.Min(y + SkyBand, horizon);
            Color color = SkyColorAt((y + bandBottom) * 0.5f);
            int runStart = -1;
            for (int column = 0; column <= ColumnCount; column++)
            {
                bool full = column < ColumnCount && _skyLimitByColumn[column] >= bandBottom;
                if (full)
                {
                    if (runStart < 0)
                        runStart = column;
                    continue;
                }

                if (runStart >= 0)
                {
                    DrawRect(new Rect2(runStart * ColumnWidth, y,
                        (column - runStart) * ColumnWidth, bandBottom - y), color, true);
                    runStart = -1;
                }
                if (column < ColumnCount && _skyLimitByColumn[column] > y)
                {
                    DrawRect(new Rect2(column * ColumnWidth, y,
                        ColumnWidth, _skyLimitByColumn[column] - y), color, true);
                }
            }
        }
    }

    private void DrawSkyDisc(Vector2 centre, float radius, Color color)
    {
        const float row = 3f;
        for (float y = centre.Y - radius; y < centre.Y + radius; y += row)
        {
            float dy = y + row * 0.5f - centre.Y;
            float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - dy * dy));
            if (half > 0.5f)
                DrawSkyMaskedRun(centre.X - half, centre.X + half, y, row, color);
        }
    }

    private void DrawSkyMaskedRun(float x0, float x1, float y, float height, Color color)
    {
        x0 = Mathf.Max(0f, x0);
        x1 = Mathf.Min(ScreenWidth, x1);
        if (x1 <= x0)
            return;

        int firstColumn = Mathf.Clamp((int)(x0 / ColumnWidth), 0, ColumnCount - 1);
        int lastColumn = Mathf.Clamp((int)((x1 - 0.001f) / ColumnWidth), 0, ColumnCount - 1);
        float runStart = -1f;
        for (int column = firstColumn; column <= lastColumn + 1; column++)
        {
            bool open = column <= lastColumn && _skyLimitByColumn[column] >= y + height;
            if (open)
            {
                if (runStart < 0f)
                    runStart = Mathf.Max(x0, column * ColumnWidth);
                continue;
            }
            if (runStart >= 0f)
            {
                float runEnd = Mathf.Min(x1, column * ColumnWidth);
                if (runEnd > runStart)
                    DrawRect(new Rect2(runStart, y, runEnd - runStart, height), color, true);
                runStart = -1f;
            }
        }
    }

    // ------------------------------------------------------------ Mara's hand

    /// <summary>Where her hands hold the torch this frame. The steps
    /// sway it and the landing dips it, and it rises into frame when
    /// the torch comes on. The camera carries the crouch and the jump
    /// now, so the hands in front of her eyes do not have to.
    ///
    /// The torch never turns in her hands: it is held low on the
    /// right of the frame with the sleeve running off the
    /// corner, and it slides left and right along the bottom with
    /// where she is pointing.</summary>
    private void GetHandPose(out Vector2 grip, out float torchAngle, out Vector2 lens)
    {
        Vector2 offset = Vector2.Zero;
        if (!Settings.ReduceMotionOrDefault())
        {
            offset.Y += Mathf.Cos(_stepPhase * Mathf.Tau) * _bobAmpY * _bobAmount;
            offset.X += Mathf.Sin(_stepPhase * Mathf.Pi) * _bobAmpX * _bobAmount;
        }
        offset.Y += _landDip * _landDip * 16f;
        offset.Y += _handRise * TorchRiseDistance;

        torchAngle = 0f;
        float handScale = CurrentTorchHandScale();
        float spriteWidth = _torchSpriteWidth * handScale;
        float spriteHeight = _torchSpriteHeight * handScale;
        float left = ScreenWidth - spriteWidth - TorchRightInset + TorchSlide() + offset.X;
        float top = ScreenHeight - spriteHeight + 10f + offset.Y;
        Vector2 pivot = new(TorchSpriteGrip.X * spriteWidth, TorchSpriteGrip.Y * spriteHeight);
        grip = new Vector2(left + pivot.X, top + pivot.Y);
        lens = grip + TorchLensOffset;
    }

    /// <summary>How far along the bottom of the frame the torch has
    /// slid to follow where she is pointing. It moves left and
    /// right, and no other way.</summary>
    private float TorchSlide()
    {
        if (!FlashlightBeamActive)
            return 0f;
        float t = Mathf.Clamp((_beamPosition.X - 180f) / 620f, 0f, 1f);
        return t * TorchSlideRange;
    }

    /// <summary>Where the ember of the torch sits, measured from the
    /// place her hands hold it.</summary>
    private float CurrentTorchHandScale()
    {
        var gs = GameState.Instance;
        return gs != null && gs.DevToolsEnabled ? gs.DevFlashlightHandScale : 1f;
    }

    private Vector2 TorchLensOffset
    {
        get
        {
            float scale = CurrentTorchHandScale();
            return new Vector2(
                (TorchSpriteLens.X - TorchSpriteGrip.X) * _torchSpriteWidth * scale,
                (TorchSpriteLens.Y - TorchSpriteGrip.Y) * _torchSpriteHeight * scale);
        }
    }


    /// <summary>The hand is only as bright as the main circle landing
    /// on it; the torch adds no separate warm pool of light.</summary>
    private float HandLightLevel(Vector2 grip)
    {
        if (!FlashlightBeamActive)
            return 0.16f;
        float radius = BeamRadiusNow();
        float distance = _beamPosition.DistanceTo(grip);
        float falloff = 1f - Mathf.Clamp(
            (distance - radius * 0.35f) / Mathf.Max(radius * 0.65f, 1f), 0f, 1f);
        return Mathf.Lerp(0.16f, 1f, falloff) * BeamFlicker();
    }

    private static Color TorchTint(float level) =>
        new(level, level, level, 1f);

    /// <summary>The light itself, thrown from the ember in her hand
    /// to the circle she has put on the hedges. The circle is the
    /// house's own: one clean ring of torchlight with the chunky
    /// dark around it, and nothing else drawn inside it. The ray is
    /// only a breath of white between the ember and the circle, so
    /// the light has a direction without becoming a second sun.</summary>
    private void DrawBeamShaft()
    {
        if (!FlashlightBeamActive || _handRise >= 0.995f)
            return;

        GetHandPose(out _, out _, out Vector2 lens);
        float strength = BeamFlicker() * (1f - _handRise);

        // The ray: a faint, transparent wedge of white from the
        // ember out towards the circle, fading away before it gets
        // there. Three thin wedges, so the edges of the light are
        // soft rather than cut.
        Vector2 toPool = _beamPosition - lens;
        float length = toPool.Length();
        if (length > 12f)
        {
            Vector2 dir = toPool / length;
            Vector2 side = new(-dir.Y, dir.X);
            Vector2 far = lens + dir * length;
            for (int i = 0; i < 3; i++)
            {
                float spread = Mathf.Lerp(30f, 12f, i / 2f);
                float alpha = Mathf.Lerp(0.05f, 0.025f, i / 2f) * strength;
                float width = Mathf.Tan(Mathf.DegToRad(spread)) * length;
                var points = new Vector2[]
                {
                    lens,
                    far + side * width,
                    far - side * width,
                };
                var colors = new Color[]
                {
                    new Color(1f, 1f, 1f, alpha),
                    new Color(1f, 1f, 1f, 0f),
                    new Color(1f, 1f, 1f, 0f),
                };
                DrawPolygon(points, colors);
            }
        }

    }

    /// <summary>Her hands round Father's torch: one sprite of its own,
    /// held low on the right side and swung about her grip so
    /// the ember always points at the circle of light the mouse has
    /// put on the dark.</summary>
    private void DrawHeldFlashlight()
    {
        if (!_hasFlashlight || _torchHandsTexture == null || _handRise >= 0.995f)
            return;

        GetHandPose(out Vector2 grip, out float torchAngle, out _);
        float level = HandLightLevel(grip);

        DrawSetTransform(grip, torchAngle, Vector2.One);
        float handScale = CurrentTorchHandScale();
        float spriteWidth = _torchSpriteWidth * handScale;
        float spriteHeight = _torchSpriteHeight * handScale;
        DrawTextureRect(_torchHandsTexture,
            new Rect2(-TorchSpriteGrip.X * spriteWidth,
                -TorchSpriteGrip.Y * spriteHeight,
                spriteWidth, spriteHeight),
            false, TorchTint(level));
        if (FlashlightBeamActive && _torchLensLitTexture != null)
        {
            // Reuse the painted lit-lens state used by the held torch in
            // the other rooms, aligned to the same grip and sprite scale.
            DrawTextureRect(_torchLensLitTexture,
                new Rect2(-TorchSpriteGrip.X * spriteWidth,
                    -TorchSpriteGrip.Y * spriteHeight,
                    spriteWidth, spriteHeight),
                false, Colors.White);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

    }

    /// <summary>A plan of the maze for a developer: the hedges as they
    /// stand, her as a mark on them, and the free camera as another
    /// mark with a line between the two.</summary>
    private void DrawDevMap()
    {
        if (!_devMapOverlay)
            return;

        const float cell = 10f;
        int columns = 0;
        foreach (string row in _mapRows)
            columns = Mathf.Max(columns, row.Length);

        float width = columns * cell;
        float height = _mapRows.Length * cell;
        Vector2 origin = new(26f, 136f);

        DrawRect(new Rect2(origin - new Vector2(5f, 5f), new Vector2(width + 10f, height + 10f)),
            new Color(0f, 0f, 0f, 0.5f), true);
        for (int y = 0; y < _mapRows.Length; y++)
        {
            string row = _mapRows[y];
            for (int x = 0; x < row.Length; x++)
            {
                Color color;
                switch (row[x])
                {
                    case '#': color = new Color(0.1f, 0.28f, 0.12f, 0.95f); break;
                    case 'P': color = new Color(0.44f, 0.44f, 0.48f, 0.95f); break;
                    case 'F': color = new Color(0.2f, 0.42f, 0.52f, 0.95f); break;
                    case 'T': color = new Color(0.18f, 0.44f, 0.2f, 0.95f); break;
                    case 'C': color = new Color(0.64f, 0.48f, 0.24f, 0.98f); break;
                    case 'S': color = new Color(0.85f, 0.8f, 0.45f, 0.95f); break;
                    case 'B': color = new Color(0.88f, 0.58f, 0.38f, 0.95f); break;
                    case 'X': color = new Color(0.88f, 0.4f, 0.4f, 0.95f); break;
                    case 'g': color = new Color(0.24f, 0.39f, 0.23f, 0.95f); break;
                    case 'w': color = new Color(0.48f, 0.48f, 0.32f, 0.95f); break;
                    default: continue;
                }
                DrawRect(new Rect2(origin + new Vector2(x * cell, y * cell),
                    new Vector2(cell, cell)), color, true);
            }
        }

        Vector2 her = origin + _playerPosition * cell;
        Vector2 facing = new(Mathf.Cos(_yaw), Mathf.Sin(_yaw));
        Vector2 flank = new(-facing.Y, facing.X);
        Vector2 tip = her + facing * 4.7f;
        Vector2 tail = her - facing * 3.1f;
        DrawColoredPolygon(
            new[] { tip, tail + flank * 3.1f, tail - flank * 3.1f },
            new Color(0.04f, 0.035f, 0.02f, 0.98f));
        DrawColoredPolygon(
            new[]
            {
                her + facing * 3.8f,
                her - facing * 2.5f + flank * 2.0f,
                her - facing * 2.5f - flank * 2.0f,
            },
            new Color(1f, 0.95f, 0.7f, 1f));
        if (_freeCamera)
        {
            Vector2 cam = origin + _cameraPosition * cell;
            DrawLine(her, cam, new Color(0.5f, 0.85f, 1f, 0.55f), 1.5f);
            DrawCircle(cam, 2.8f, new Color(0.5f, 0.85f, 1f, 0.95f));
        }
    }

    /// <summary>The things in the maze, drawn from the ground up with
    /// the walls' own projection, so they stand in the world instead
    /// of on the glass.</summary>
    private void DrawProps()
    {
        MazeProp hovered = PropUnderMouse();
        if (hovered != null && !IsLit(hovered.Position))
            hovered = null;
        if (hovered?.Kind == PropKind.Figure)
            hovered = null; // people do not get a box drawn round them
        // Furthest first, so that whatever is nearer covers what is behind it.
        _drawOrder.Clear();
        _drawOrder.AddRange(_props);
        _drawOrder.Sort((a, b) => b.Position.DistanceSquaredTo(_cameraPosition)
            .CompareTo(a.Position.DistanceSquaredTo(_cameraPosition)));
        foreach (MazeProp prop in _drawOrder)
        {
            if (prop.Taken || prop.Texture == null)
                continue;
            if (!PropRect(prop, out Rect2 rect, out float depth))
                continue;

            // A hedge in front of a thing hides it. The walls are
            // drawn first, so all that is left is to cut the thing
            // down to the columns the wall is not standing in.
            Rect2 visible = VisiblePartOfRect(rect, depth);
            if (visible.Size.X <= 0.5f)
                continue;

            float light = SurfaceLight(depth, prop.Position);
            bool isHovered = ReferenceEquals(hovered, prop);
            if (isHovered)
                light = Mathf.Min(1.1f, light * 1.35f + 0.12f);
            var tint = new Color(light, light * 0.97f, light * 0.88f, prop.Alpha);

            // Only the part of the sprite that the hedge is not
            // standing in front of is drawn, and it is drawn where
            // it belongs rather than squeezed into the gap.
            float textureWidth = prop.Texture.GetWidth();
            float textureHeight = prop.Texture.GetHeight();
            float aspect = textureWidth / Mathf.Max(textureHeight, 1f);
            float worldWidth = prop.HeightUnits * aspect;
            Vector2 direction = new(Mathf.Cos(_cameraYaw), Mathf.Sin(_cameraYaw));
            Vector2 right = new(-direction.Y, direction.X);
            Vector2 relative = prop.Position - _cameraPosition;
            float lateral = relative.Dot(right);
            float horizontalDepth = relative.Dot(direction);
            float pitchSin = Mathf.Sin(_lookPitchRadians);
            float pitchCos = Mathf.Cos(_lookPitchRadians);

            // Slice the billboard into world-height bands too. Each band
            // gets its own pitched projection and camera-space width, so
            // looking up/down does not turn a prop into a stretched card.
            for (int band = 0; band < PropVerticalSegments; band++)
            {
                float bottomHeight = prop.HeightUnits * band / PropVerticalSegments;
                float topHeight = prop.HeightUnits * (band + 1) / PropVerticalSegments;
                float middleHeight = (bottomHeight + topHeight) * 0.5f - _eyeHeight;
                float cameraDepth = horizontalDepth * pitchCos + middleHeight * pitchSin;
                if (cameraDepth <= 0.1f)
                    continue;

                float bandCenterX = ScreenWidth * 0.5f + lateral / cameraDepth * FocalLength;
                float bandWidth = worldWidth * FocalLength / cameraDepth;
                float bandTop = ProjectWorldY(topHeight, horizontalDepth);
                float bandBottom = ProjectWorldY(bottomHeight, horizontalDepth);
                var projectedBand = new Rect2(
                    bandCenterX - bandWidth * 0.5f, bandTop, bandWidth, bandBottom - bandTop);
                Rect2 visibleBand = VisiblePartOfRect(projectedBand, horizontalDepth);
                if (visibleBand.Size.X <= 0.5f || visibleBand.Size.Y <= 0f)
                    continue;

                float sliceStart = (visibleBand.Position.X - projectedBand.Position.X) /
                    Mathf.Max(projectedBand.Size.X, 0.001f);
                float sliceWidth = visibleBand.Size.X / Mathf.Max(projectedBand.Size.X, 0.001f);
                float sourceTop = (1f - topHeight / prop.HeightUnits) * textureHeight;
                float sourceBottom = (1f - bottomHeight / prop.HeightUnits) * textureHeight;
                var source = new Rect2(textureWidth * sliceStart, sourceTop,
                    textureWidth * sliceWidth, sourceBottom - sourceTop);
                DrawTextureRectRegion(prop.Texture, visibleBand, source, tint);
            }

            // A thin warm line around the thing she is looking at,
            // so she knows F will reach it.
            if (isHovered)
            {
                var edge = new Color(1f, 0.9f, 0.62f, 0.5f);
                DrawRect(new Rect2(visible.Position.X - 1f, visible.Position.Y - 1f,
                    visible.Size.X + 2f, visible.Size.Y + 2f), edge, false, 1.5f);
            }
        }
    }

    /// <summary>The part of a thing on screen that a hedge is not
    /// standing in front of. It is cut column by column, the way
    /// the hedges themselves are drawn, so a lamp behind a corner
    /// of box hedge shows one shoulder of itself and no more.</summary>
    private Rect2 VisiblePartOfRect(Rect2 rect, float depth)
    {
        int firstColumn = Mathf.Clamp(Mathf.FloorToInt(rect.Position.X / ColumnWidth), 0, ColumnCount - 1);
        int lastColumn = Mathf.Clamp(Mathf.FloorToInt((rect.End.X - 0.5f) / ColumnWidth), 0, ColumnCount - 1);

        int visibleFirst = -1;
        int visibleLast = -1;
        for (int column = firstColumn; column <= lastColumn; column++)
        {
            if (_depthByColumn[column] <= depth || _shortDepthByColumn[column] <= depth)
                continue;
            if (visibleFirst < 0)
                visibleFirst = column;
            visibleLast = column;
        }

        if (visibleFirst < 0)
            return new Rect2(0, 0, 0, 0);

        float left = Mathf.Max(rect.Position.X, visibleFirst * ColumnWidth);
        float right = Mathf.Min(rect.End.X, (visibleLast + 1) * ColumnWidth);
        if (right <= left)
            return new Rect2(0, 0, 0, 0);
        return new Rect2(left, rect.Position.Y, right - left, rect.Size.Y);
    }

    private readonly Texture2D _softLight = GD.Load<Texture2D>("res://assets/images/ambient/glow.png");

    /// <summary>A light that fades out to nothing, with no edge to it.</summary>
    private void DrawSoftLight(Vector2 centre, Vector2 radius, Color color) =>
        DrawTextureRect(_softLight, new Rect2(centre - radius, radius * 2f), false, color);

    /// <summary>The lamp's own light, drawn after the torch's dark so
    /// that it really does shine: a warm pool on the grass beneath
    /// it and the glass at the top of the post alight.</summary>
    private void DrawPropGlows()
    {
        foreach (MazeProp prop in _props)
        {
            // Glass catches the light now and then, or nobody would ever see
            // a thing that small in the grass.
            if (prop is { Kind: PropKind.Battery, Taken: false } && IsLit(prop.Position) &&
                PropRect(prop, out Rect2 bulb, out float away) && VisiblePartOfRect(bulb, away).Size.X > 0.5f)
            {
                float glint = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 420f), 4f);
                DrawSoftLight(bulb.Position + bulb.Size * new Vector2(0.7f, 0.4f),
                    Vector2.One * Mathf.Max(bulb.Size.X, 16f) * 1.1f, new Color(1f, 0.93f, 0.7f, 0.15f + 0.5f * glint));
            }
            if (prop.Taken || prop.Texture == null || !prop.SwitchedOn)
                continue;
            if (!PropRect(prop, out Rect2 rect, out float depth))
                continue;
            if (VisiblePartOfRect(rect, depth).Size.X <= 0.5f)
                continue;

            float x = rect.Position.X + rect.Size.X * 0.5f;
            float glassY = rect.Position.Y + rect.Size.Y * 0.16f;
            float groundY = rect.End.Y;

            // The pool it throws on the grass: squashed, the way a
            // light on the ground is seen from standing height.
            // Bounded, so the pool never washes across the whole
            // frame when she stands right beside the lamp.
            float poolRadius = Mathf.Min(LampPoolRadius * ProjectionScale / depth, ScreenWidth * 0.42f);
            DrawSoftLight(new Vector2(x, groundY), new Vector2(poolRadius, poolRadius * 0.34f), new Color(1f, 0.88f, 0.55f, 0.42f));

            // And the glass at the top of the post.
            float radius = Mathf.Max(rect.Size.Y * 0.09f, 3f);
            DrawSoftLight(new Vector2(x, glassY), Vector2.One * radius * 4.6f, new Color(1f, 0.86f, 0.5f, 0.5f));
            DrawSoftLight(new Vector2(x, glassY), Vector2.One * radius * 1.7f, new Color(1f, 0.96f, 0.76f, 0.7f));
        }
    }

    /// <summary>Where a thing in the maze lands on the screen, and
    /// how far away it is.</summary>
    private bool PropRect(MazeProp prop, out Rect2 rect, out float depth)
    {
        rect = default;
        depth = 0f;
        if (prop.Texture == null)
            return false;

        Vector2 dir = new(Mathf.Cos(_cameraYaw), Mathf.Sin(_cameraYaw));
        Vector2 right = new(-dir.Y, dir.X);
        Vector2 rel = prop.Position - _cameraPosition;
        depth = rel.Dot(dir);
        if (depth < 0.15f || depth > 9f)
            return false;

        float aspect = (float)prop.Texture.GetWidth() / Mathf.Max(prop.Texture.GetHeight(), 1);
        float centreHeight = prop.HeightUnits * 0.5f - _eyeHeight;
        float pitchSin = Mathf.Sin(_lookPitchRadians);
        float pitchCos = Mathf.Cos(_lookPitchRadians);
        float cameraDepth = depth * pitchCos + centreHeight * pitchSin;
        if (cameraDepth <= 0.1f)
            return false;

        float screenX = ScreenWidth * 0.5f + rel.Dot(right) / cameraDepth * FocalLength;
        float groundY = ProjectWorldY(0f, depth);
        float topY = ProjectWorldY(prop.HeightUnits, depth);
        float widthPx = prop.HeightUnits * aspect * FocalLength / cameraDepth;
        float rectTop = Mathf.Min(topY, groundY);
        float heightPx = Mathf.Max(Mathf.Abs(groundY - topY), 1f);
        rect = new Rect2(screenX - widthPx * 0.5f, rectTop, widthPx, heightPx);

        // A thing off the side of the frame is not there to be
        // looked at, and its column would be the wrong one to
        // measure the hedges against.
        return rect.End.X >= 0f && rect.Position.X <= ScreenWidth;
    }

    /// <summary>The thing she is looking at, if she is looking at
    /// one.</summary>
    private MazeProp PropUnderMouse(bool requireReach = true)
    {
        var gs = GameState.Instance;
        Vector2 mouse = gs != null && gs.DevToolsEnabled && gs.DevMouseCamera
            ? new Vector2(ScreenWidth * 0.5f, ScreenHeight * 0.5f)
            : GetGlobalMousePosition();
        MazeProp best = null;
        float bestDepth = float.MaxValue;
        foreach (MazeProp prop in _props)
        {
            if (prop.Taken || (requireReach &&
                prop.Position.DistanceTo(_cameraPosition) > MaxPropInteractionDistance))
                continue;
            if (!PropRect(prop, out Rect2 rect, out float depth))
                continue;
            Rect2 visible = VisiblePartOfRect(rect, depth);
            if (visible.Size.X <= 0.5f)
                continue; // a hedge is in front of it
            // Small things are easy to see and hard to hit: give them room.
            visible = visible.GrowIndividual(
                Mathf.Max(0f, 32f - visible.Size.X * 0.5f), Mathf.Max(0f, 32f - visible.Size.Y * 0.5f),
                Mathf.Max(0f, 32f - visible.Size.X * 0.5f), Mathf.Max(0f, 32f - visible.Size.Y * 0.5f));
            if (!visible.HasPoint(mouse) || depth >= bestDepth)
                continue;
            best = prop;
            bestDepth = depth;
        }
        return best;
    }

    /// <summary>A small thing right in front of her is below the edge of the
    /// screen: F still reaches down for it.</summary>
    private MazeProp PropAtHerFeet()
    {
        foreach (MazeProp prop in _props)
        {
            Vector2 to = prop.Position - _cameraPosition;
            if (!prop.Taken && prop.Kind != PropKind.Figure && to.Length() < 1.4f &&
                Mathf.Abs(Mathf.AngleDifference(_cameraYaw, to.Angle())) < 0.7f && CanSee(prop.Position))
                return prop;
        }
        return null;
    }

    /// <summary>Whether there is light to see something there: her own
    /// flashlight, or the garden lamp when it is on.</summary>
    public bool IsLit(Vector2 spot)
    {
        if (GameState.Instance?.TooDarkToSee != true)
            return true;
        foreach (MazeProp prop in _props)
            if (prop.SwitchedOn && prop.Position.DistanceTo(spot) <= LampLightRadius)
                return true;
        return false;
    }

    /// <summary>Using a thing: the lamp switches, the battery is
    /// picked up, the rest are only looked at.</summary>
    private async Task InteractWithPropAsync(MazeProp prop)
    {
        if (prop.Taken || prop.Position.DistanceTo(_cameraPosition) > MaxPropInteractionDistance)
            return;
        if (!IsLit(prop.Position) && GameState.Instance?.BlockedByDark() == true)
            return;

        if (prop.Kind == PropKind.Figure)
        {
            _story?.Use(prop.Id);
            return;
        }
        string hidingPlace = prop.Kind switch
        {
            PropKind.Lamp => "lamp",
            PropKind.Wheelbarrow => "wheelbarrow",
            PropKind.WateringCan => "can",
            _ => null,
        };
        if (hidingPlace != null && _story?.TryFindAt(hidingPlace) == true)
            return;

        // The house's own ripple, where her hand went out.
        if (PropRect(prop, out Rect2 reach, out _))
            Hotspots.SpawnRipple(reach.Position + reach.Size * 0.5f, new Color(1f, 0.9f, 0.62f));

        if (prop.Kind == PropKind.Lockbox)
        {
            var gs = GameState.Instance;
            if (gs == null)
                return;
            if (gs.HasFlag(LockboxOpenedFlag))
            {
                AudioManager.Play(Sfx.Examine, -12f);
                await Say(prop.Examine);
                return;
            }
            if (!gs.HasFlag("item_lockpick_set"))
            {
                await Say("It's locked. I need Dad's lockpicks.");
                return;
            }

            AudioManager.Play(Sfx.DrawerOpen, -8f, 0.86f);
            ArmReturn(_playerPosition, _yaw);
            gs.SetFlag(LockboxTargetFlag, save: false);
            SceneManager.ChangeScene(LockpickScenePath);
            return;
        }

        if (prop.Kind == PropKind.Lamp)
        {
            prop.SwitchedOn = !prop.SwitchedOn;
            prop.Texture = GD.Load<Texture2D>(prop.SwitchedOn ? LampPostLitTexturePath : LampPostTexturePath);
            AudioManager.Play(Sfx.FlashlightClick, -9f, prop.SwitchedOn ? 1.12f : 0.84f);
            var gs = GameState.Instance;
            if (gs != null)
            {
                if (prop.SwitchedOn)
                    gs.SetFlag(LampOnFlag, save: false);
                else
                    gs.ClearFlag(LampOnFlag, save: false);
                gs.SaveGame(prop.SwitchedOn ? "the garden lamp is on" : "the garden lamp is off");
            }
            await Say(prop.SwitchedOn
                ? "It works! That's much better."
                : "I switched it off. It's dark again.");
            QueueRedraw();
            return;
        }

        if (prop.Kind == PropKind.Battery)
        {
            var gs = GameState.Instance;
            if (gs == null || gs.HasFlag(SpareBatteryFlag))
                return;
            AudioManager.Play(Sfx.PhotoPickup, -8f, 0.95f);
            await Say(prop.Examine);
            if (!StillHere() || gs == null)
                return;
            gs.SetFlag(SpareBatteryFlag, save: false);
            gs.SaveGame("spare battery taken");
            gs.Toast("You got the Flashlight Bulb. The light reaches further now.");
            prop.Taken = true;
            QueueRedraw();
            return;
        }

        AudioManager.Play(Sfx.Examine, -12f);
        await Say(prop.Examine);
    }

    private void DrawEyelids()
    {
        float lid = (1f - _eyeOpen) * ScreenHeight * 0.5f;
        if (lid <= 0.5f)
            return;
        DrawRect(new Rect2(0, 0, ScreenWidth, lid), Colors.Black, true);
        DrawRect(new Rect2(0, ScreenHeight - lid, ScreenWidth, lid), Colors.Black, true);
    }

    // ------------------------------------------------------------ helpers

    private async Task Say(string line)
    {
        await Dialogue.ShowText(this, line, 5.8f, fontSize: 23);
    }

    private async Task WaitSeconds(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private bool StillHere() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    private static float NormalizeAngle(float angle)
    {
        while (angle > Mathf.Pi)
            angle -= Mathf.Tau;
        while (angle < -Mathf.Pi)
            angle += Mathf.Tau;
        return angle;
    }

    private static Color ScaleColor(Color color, float scale) =>
        new(
            Mathf.Clamp(color.R * scale, 0f, 1f),
            Mathf.Clamp(color.G * scale, 0f, 1f),
            Mathf.Clamp(color.B * scale, 0f, 1f),
            color.A);

    private static float Hash01(int x, int y, int salt)
    {
        unchecked
        {
            uint hash = (uint)x * 374761393u ^ (uint)y * 668265263u ^ (uint)salt * 974634211u;
            hash ^= hash >> 13;
            hash *= 1274126177u;
            hash ^= hash >> 16;
            return (hash % 1000u) / 999f;
        }
    }
}
