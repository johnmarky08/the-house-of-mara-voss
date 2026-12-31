using System;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Her father's trade, remembered with Mara's hands — played the way
/// Dying Light taught a generation to feel a lock.
///
/// The pick is locked to the mouse: it follows it around the top of
/// the lock exactly, no sliding, no drift, no mouse button involved.
/// Holding A (or D) turns the cylinder. How far the cylinder turns
/// before the pick starts to shake is the whole secret — barely
/// turning means the pick is far from the pins' truth; turning most
/// of the way means it is close. Let go and the unset part springs
/// back; reseat the pick a breath sideways and turn again.
///
/// Each lock is a sequence of pin layers with its own hidden sweet
/// spot. A layer turned all the way home sets with the unlocked
/// click of a little lock inside the lock, and stays set; deeper
/// layers sit narrower. And the picks *break*: the roll holds
/// seven, forcing a bind until the trembling tops out snaps one.
/// A snap costs the pick and Mara nerve — never MEMORY. Break
/// them all and the panic takes the room, but the choice comes
/// before the fall: spend every saved Clarity charge to rewind
/// to the flashlight, remembering nothing, or let go and MEMORY
/// empties all at once. That is what saving Clarity is for.
///
/// The scene serves both locks in the under-house chain. Choice of
/// target arrives through saved transient flags (with a progress-based
/// fallback): the Room 5 vent latch, or the harder little trunk in the
/// basement. Success, failure and the drawn "put the tools away" control
/// all return to the place the lock belongs.
/// </summary>
public partial class LockpickPuzzle : Node2D
{
    private const string BackgroundPath = "res://assets/images/closeups/lockpick_door.png";
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private const string PointerCursorPath = "res://assets/images/ui/cursor_pointer.png";
    private const string Room5ScenePath = "res://scenes/world/room_5.tscn";
    private const string VentCrawlScenePath = "res://scenes/world/vent_crawl.tscn";
    private const string BasementScenePath = "res://scenes/world/basement.tscn";
    private const string HedgeMazeChestBackgroundPath = "res://assets/images/closeups/lockpick_chest.png";
    private const string HedgeMazeScenePath = "res://scenes/world/hedge_maze.tscn";
    private const float MaxPickDegrees = 78f;
    private const float PlugOpenDegrees = 90f;
    private const float TurnSpeedDegreesPerSecond = 62f;
    private const float SpringBackDegreesPerSecond = 110f;

    private enum PickState
    {
        Intro,
        Picking,
        Broken,
        Panic,
        Rewinding,
        Success,
        Leaving,
    }

    private Rect2 LeaveRect => this.Area("Leave", new Rect2(16, 468, 216, 44));
    // Beside the lock, clear of the objective box and the MEMORY chip.
    private Rect2 HelpRect => this.Area("Help", new Rect2(16, 142, 216, 300));
    private static readonly Vector2 HouseLockCenter = new(576, 324);
    private static readonly Vector2 GardenLockCenter = new(576, 312);
    private Vector2 LockCenter => _targetGardenChest ? GardenLockCenter : HouseLockCenter;
    private static readonly string[] NearLines =
    [
        "There. Did you hear that? The little clean sound. Stay there.",
        "That's not the knock. That's the pins. Easy. Easy.",
    ];

    // One for each of the seven, in the order they go. The seventh
    // has no line here — the panic speaks for it.
    private static readonly string[] SnapLines =
    [
        "—the pick. It— no. No no. Dad's pick just snapped in my hands. Forty years he's had these. Okay. Okay. There are more in the roll. There are more.",
        "Another one. My hands won't— stop shaking first, then pick. That's the order, Mara. Hands first.",
        "Three. I'm forcing it. He told me never to push a sound I didn't like and I pushed it anyway—",
        "Four gone. The whole of my childhood fits in this roll and I'm spending it like loose change. Breathe. Breathe.",
        "Five. They feel like they're breaking easier. They aren't. It's not the steel getting weaker. It's the hands.",
        "Six— God. One left. One. If this one goes I can't open anything ever again in this house— stop. Stop. Slow down. His voice. Slow.",
    ];
    private static readonly string[] GardenSnapLines =
    [
        "The pick gives with a little tick. I pushed too hard; ease off and try the pin again.",
        "Another pick gone. The brass is stubborn, not worth forcing. Breathe, then listen.",
        "Third pick. I can still take my time with this lock.",
        "That one snapped too. Ease the tension before I turn again.",
        "Five gone. The pin is still there; forcing it won't make it kinder.",
        "Six picks gone. One left in the roll. Slow hands, Mara.",
    ];

    private Rect2 RewindRect => this.Area("Rewind", new Rect2(216, 468, 350, 54));
    private Rect2 LetGoRect => this.Area("LetGo", new Rect2(586, 468, 350, 54));
    private const float PanicSeconds = 10f;
    // A broken pick is only a broken pick until the roll is down
    // to its last three. From there the panic presentation joins
    // the mechanical strain: the shaking bubble, the red flinch,
    // the tearing/cracking glass and the red edge pulse.
    private const int PanicEffectsMaxPicksLeft = 3;
    private const string RewindJourneyScenePath = "res://scenes/world/lockpick_rewind.tscn";

    private bool DevInfinitePicks
    {
        get
        {
            var gs = GameState.Instance;
            return gs != null && gs.DevToolsEnabled && gs.DevInfiniteLockpicks;
        }
    }
    private int PicksLeftNow => DevInfinitePicks
        ? int.MaxValue
        : (GameState.Instance?.PicksLeft ?? GameState.LockpickTotal);
    private bool PanicEffectsActive => !_targetGardenChest && !DevInfinitePicks &&
        PicksLeftNow <= PanicEffectsMaxPicksLeft;
    private int PanicEffectsDepth =>
        Mathf.Clamp(PanicEffectsMaxPicksLeft - PicksLeftNow, 0, PanicEffectsMaxPicksLeft);

    // The screen's own glass, giving up while the choice runs out.
    private static readonly Vector2[][] PanicCracks =
    [
        [new Vector2(576, -8), new Vector2(548, 96), new Vector2(590, 190), new Vector2(552, 290), new Vector2(588, 392), new Vector2(566, 500)],
        [new Vector2(-8, 260), new Vector2(110, 290), new Vector2(206, 262), new Vector2(306, 298), new Vector2(398, 274)],
        [new Vector2(1160, 380), new Vector2(1040, 356), new Vector2(944, 390), new Vector2(850, 362), new Vector2(764, 394)],
        [new Vector2(240, 656), new Vector2(284, 546), new Vector2(252, 448), new Vector2(296, 356)],
    ];

    private Texture2D _background;
    private FontFile _font;
    private Label _titleLabel;
    private Label _helpLabel;
    private Label _statusLabel;
    private Label _leaveLabel;

    private bool _targetTrunk;
    private bool _targetGardenChest;
    private bool _hasFineWrench;
    private float[] _layerSweetDegrees = System.Array.Empty<float>();
    private float[] _layerEnds = System.Array.Empty<float>();
    private float[] _layerTolerances = System.Array.Empty<float>();
    private float[] _layerStressScales = System.Array.Empty<float>();
    private int _layerIndex;
    private float _pickDegrees;
    private float _plugDegrees;
    // Instantaneous strain — the trembling itself. Rises fast while
    // a bind is forced, drains the moment she lets go. It drives
    // the shake and the sound, and nothing else. There is no
    // gauge for it anywhere on screen.
    private float _stress;
    // The Dying Light truth of the thing, kept hidden: every
    // second spent forcing a binding pick does PERMANENT damage to
    // that pick (worse the farther from the sweet spot it binds),
    // and letting go only spares it further damage — it never
    // un-bends steel. At 1.0 the pick snaps. The only instruments
    // Mara gets are the worsening tremble and the changing sound.
    private float _pickDamage;
    private bool _binding;
    private int _lastPickTickBand;
    private int _lastPlugTickStep;
    private int _nearLineLayer = -1;
    private ulong _lastBindSoundMsec;
    private bool _leaveCursorOwned;
    private PickState _state = PickState.Intro;
    private float _panicLeft;
    private float _panicRumbleTimer;
    private bool _panicDecided;
    // The fall has been chosen (or the seconds have run out), so
    // the view keeps coming apart through her last line even
    // though the state has already moved on to Leaving.
    private bool _panicCollapse;
    // The snap's red weather: a hot flash at the edges of her
    // vision the moment steel goes, cooling over about a second.
    private float _snapFlashLeft;
    // The rewind, played backwards for her eyes: grey strobing,
    // cracks un-walking, picks mending, her own words reversing.
    private const float RewindSeconds = 3.4f;
    private float _rewindT;
    private int _rewindSnippet = -1;
    private float _rewindSnippetTimer;
    private int _rewindFromLayer;
    private Label _rewindTextLabel;
    private Label _rewindBigLabel;
    private Label _rewindLabel;
    private Label _letGoLabel;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        var gs = GameState.Instance;
        _targetGardenChest = gs?.HasFlag(HedgeMaze.LockboxTargetFlag) ?? false;
        _targetTrunk = !_targetGardenChest && gs != null &&
            (gs.HasFlag("lockpick_target_trunk") ||
             (!gs.HasFlag("lockpick_target_vent") && gs.HasFlag("room5_vent_open")));
        _background = this.TakeBackground(BackgroundPath);
        if (_targetGardenChest)
            _background = GD.Load<Texture2D>(HedgeMazeChestBackgroundPath);
        _font = GD.Load<FontFile>(FontPath);
        _hasFineWrench = gs?.HasFlag("item_fine_tension_wrench") ?? false;
        _rng.Randomize();
        BuildLayers();
        _lastPickTickBand = Mathf.RoundToInt(_pickDegrees / 4f);

        // A is also Anchor elsewhere in the house. Here it belongs to the
        // pick alone; verb/clarity modes do not enter the lock with her.
        MemoryVerbSystem.Cancel(silent: true);
        ClaritySystem.Disarm(silent: true);

        BuildLabels();
        QueueRedraw();
        _ = PlayIntroAsync();
    }

    private void BuildLayers()
    {
        if (_targetGardenChest)
        {
            // The garden chest has one simple pin layer and keeps the
            // tactile pick logic, without the house-lock panic sequence.
            _layerEnds = [PlugOpenDegrees];
            _layerTolerances = [8f];
            _layerStressScales = [1f];
        }
        else if (_targetTrunk)
        {
            _layerEnds = [18f, 36f, 54f, 72f, PlugOpenDegrees];
            _layerTolerances = [11f, 9f, 7.5f, 6f, 5f];
            _layerStressScales = [1f, 1.08f, 1.16f, 1.24f, 1.34f];
        }
        else
        {
            _layerEnds = [30f, 60f, PlugOpenDegrees];
            _layerTolerances = [13f, 10f, 8f];
            _layerStressScales = [0.9f, 1f, 1.12f];
        }

        _layerSweetDegrees = new float[_layerEnds.Length];
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        float previousSweet = 0f;
        for (int i = 0; i < _layerSweetDegrees.Length; i++)
        {
            float candidate = rng.RandfRange(-58f, 58f);
            int attempts = 0;
            // Consecutive layers should feel like different pins, not the
            // same fortunate wrist angle wearing a new number.
            while (i > 0 && Mathf.Abs(candidate - previousSweet) < 24f && attempts < 24)
            {
                candidate = rng.RandfRange(-58f, 58f);
                attempts++;
            }
            _layerSweetDegrees[i] = candidate;
            previousSweet = candidate;
        }
    }

    private int LayerCount => _layerEnds.Length;
    private float CurrentLayerStart => _layerIndex <= 0 ? 0f : _layerEnds[_layerIndex - 1];
    private float CurrentLayerEnd => _layerIndex < LayerCount ? _layerEnds[_layerIndex] : PlugOpenDegrees;
    private float CurrentSweetDegrees => _layerIndex < _layerSweetDegrees.Length
        ? _layerSweetDegrees[_layerIndex]
        : 0f;
    private float CurrentToleranceDegrees
    {
        get
        {
            float tolerance = _layerIndex < _layerTolerances.Length
                ? _layerTolerances[_layerIndex]
                : 5f;
            // The Room 5 upgrade is deliberately modest: pins read about
            // a degree sooner, it does not pick the lock for her.
            return tolerance + (_hasFineWrench ? 1f : 0f);
        }
    }
    private float CurrentStressScale
    {
        get
        {
            float scale = _layerIndex < _layerStressScales.Length
                ? _layerStressScales[_layerIndex]
                : 1.2f;
            return scale * (_hasFineWrench ? 0.82f : 1f);
        }
    }

    private void BuildLabels()
    {
        _titleLabel = MakeLabel(
            _targetGardenChest ? "The leaf-plate lockbox"
                : _targetTrunk ? "The little trunk's lock" : "The vent latch",
            new Vector2(492, 16), new Vector2(426, 38), 29,
            new Color(0.96f, 0.9f, 0.76f, 0.97f));
        _helpLabel = MakeLabel(
            _targetGardenChest
                ? "Mouse — seat the pick in the leaf keyway      Hold A/D — turn. Find the quiet point in each pin.\nEase off when it binds; force it too long and the pick can snap."
                : "Mouse — seat the pick      Hold A — turn the lock. How far it turns before it shakes tells the truth.\nNo gauge for the steel — only the shake and the sound. Force a bind and the damage stays in the pick until it snaps. She has seven.",

            HelpRect.Position + new Vector2(10, 8), HelpRect.Size - new Vector2(20, 16), 18,
            new Color(0.9f, 0.86f, 0.76f, 0.94f));
        _statusLabel = MakeLabel(string.Empty,
            new Vector2(326, 560), new Vector2(500, 42), 21,
            new Color(0.94f, 0.9f, 0.8f, 0.97f));
        _leaveLabel = MakeLabel("Put the tools away",
            LeaveRect.Position, LeaveRect.Size, 20,
            new Color(0.95f, 0.88f, 0.72f, 0.97f));
        _rewindLabel = MakeLabel(string.Empty,
            RewindRect.Position, RewindRect.Size, 21,
            new Color(0.97f, 0.93f, 0.82f, 0.98f));
        _letGoLabel = MakeLabel("Let MEMORY go",
            LetGoRect.Position, LetGoRect.Size, 21,
            new Color(0.94f, 0.88f, 0.78f, 0.98f));
        _rewindLabel.Visible = false;
        _letGoLabel.Visible = false;
        // Her own evening, coming back at her backwards.
        _rewindTextLabel = MakeLabel(string.Empty,
            new Vector2(176, 140), new Vector2(800, 90), 26,
            new Color(0.94f, 0.94f, 0.94f, 0.98f));
        _rewindTextLabel.ZIndex = 300;
        _rewindTextLabel.Visible = false;
        // No mistaking what the world is doing while it does it.
        _rewindBigLabel = MakeLabel("<<  R E W I N D",
            new Vector2(276, 236), new Vector2(600, 70), 44,
            new Color(0.96f, 0.96f, 0.96f, 0.95f));
        _rewindBigLabel.ZIndex = 310;
        _rewindBigLabel.Visible = false;
    }

    private Label MakeLabel(string text, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Size = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 100,
        };
        if (_font != null)
            label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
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

            var gs = GameState.Instance;
            if (gs != null && !gs.HasFlag("item_lockpick_set"))
            {
                await Say("A lock is only a question if you brought the grammar for it. I did not.");
                if (StillHere())
                    ReturnFromLock();
                return;
            }

            if (_targetGardenChest)
            {
                await Say("A leaf worked into the brass, a narrow keyway at its heart. One little pin, perhaps. This one belongs to the garden, not the house.");
            }
            else if (_targetTrunk)
            {
                await Say("Small lock. Old lock. Five layers deep, if my fingers are reading it right. The kind Dad called honest — which meant it would tell you exactly where you were wrong, one pin at a time.");
            }
            else
            {
                await Say("Pick across the pins. Wrench under it. Three layers in this latch, each deeper than the last. Dad's voice, from over my shoulder: don't push a sound you don't like.");
            }
            if (!StillHere())
                return;
            if (_targetGardenChest)
                await Say("No rush. Let the pick find each quiet point; when the brass resists, ease off and listen again. Force a bind, though, and the steel can still snap.");
            else
                await Say("Seven picks in the roll. He oiled them like they were alive, and they'll take a lot — but force one while it's binding and even his steel remembers it can break. So: don't push a sound I don't like. His words. I'm going to try and deserve them.");
            if (!StillHere())
                return;

            if (gs != null && gs.PicksLeft <= 0)
            {
                // At the garden lock, running the roll empty ends this
                // attempt without the house's panic/rewind sequence.
                // The roll is whole again when Mara comes back to try.
                gs.RestoreAllPicks("the empty roll was restored before another lock attempt");
                await Say(_targetGardenChest
                    ? "All seven picks are back in the roll. I'll take another careful try."
                    : "Seven. All seven lying whole in their pockets, like the breaking got gathered back along with everything else. …All right. I won't waste that twice.");
                if (!StillHere())
                    return;
            }
            else if (gs != null && gs.BrokenPickCount > 0)
            {
                await Say(_targetGardenChest
                    ? $"{gs.PicksLeft} sound picks left in the roll. The broken ones stay broken; I need to ease off when the brass binds."
                    : $"{gs.PicksLeft} sound picks left in the roll. The broken ones are still in their pockets. I keep them there so my hands remember what forcing costs.");
                if (!StillHere())
                    return;
            }

            _pickDamage = 0f;
            _state = PickState.Picking;
            UpdateStatus();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    public override void _Input(InputEvent @event)
    {
        // Consume A/D before GameUI can read A as Anchor.
        if (@event is InputEventKey keyEvent &&
            (keyEvent.PhysicalKeycode == Key.A || keyEvent.PhysicalKeycode == Key.D))
        {
            GetViewport().SetInputAsHandled();
        }

        // The ten-second choice is heard at viewport level too:
        // in a panic, whether a click lands must never depend on
        // which HUD control happened to be lying over the lock.
        if (_state == PickState.Panic)
            HandlePanicClick(@event);
    }

    private void HandlePanicClick(InputEvent @event)
    {
        if (_state != PickState.Panic || GetTree().Paused ||
            Dialogue.IsShowing || _panicDecided)
            return;
        if (@event is not InputEventMouseButton panicClick ||
            panicClick.ButtonIndex != MouseButton.Left || !panicClick.Pressed)
            return;

        if (RewindRect.HasPoint(panicClick.Position))
        {
            GetViewport().SetInputAsHandled();
            _ = ChooseRewindAsync();
        }
        else if (LetGoRect.HasPoint(panicClick.Position))
        {
            GetViewport().SetInputAsHandled();
            _panicDecided = true;
            _ = FallToShatterAsync();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Picking itself needs no mouse button at all: _Process reads the
        // mouse position (the pick) and the A/D keys (the turn) directly.
        // This handler exists only for the drawn "put the tools away"
        // control. Waiting for unhandled input keeps Bag, Journal, Pause
        // and navigation ordinary buttons over the lock close-up.
        if (_state == PickState.Panic)
        {
            HandlePanicClick(@event);
            return;
        }

        if (_state != PickState.Picking || GetTree().Paused || Dialogue.IsShowing)
            return;

        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left && mouseButton.Pressed &&
            LeaveRect.HasPoint(mouseButton.Position))
        {
            GetViewport().SetInputAsHandled();
            _ = LeaveAsync();
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        UpdateCursor();

        if (_snapFlashLeft > 0f)
            _snapFlashLeft = Mathf.Max(0f, _snapFlashLeft - dt);

        // Time running backwards has its own weather and ignores
        // every other rule in the room while it runs.
        if (_state == PickState.Rewinding)
        {
            _rewindT = Mathf.Clamp(_rewindT + dt / RewindSeconds, 0f, 1f);
            _plugDegrees = Mathf.MoveToward(_plugDegrees, 0f, 150f * dt);
            // Set layers unset themselves as the moment unspools.
            _layerIndex = Mathf.RoundToInt((1f - _rewindT) * _rewindFromLayer);
            if (_rewindBigLabel != null)
            {
                bool strobeOn = Settings.ReduceMotionOrDefault() ||
                    (Time.GetTicksMsec() / 110) % 2 == 0;
                _rewindBigLabel.Modulate = new Color(1, 1, 1,
                    (strobeOn ? 0.95f : 0.45f) * (1f - _rewindT * 0.55f));
            }
            _rewindSnippetTimer -= dt;
            if (_rewindSnippetTimer <= 0f && _rewindT < 1f)
            {
                _rewindSnippetTimer = Settings.ReduceMotionOrDefault() ? 0.5f : 0.24f;
                _rewindSnippet++;
                if (_rewindTextLabel != null)
                {
                    _rewindTextLabel.Text = RewindSnippetText(_rewindSnippet);
                    _rewindTextLabel.Visible = true;
                }
                // Tape-sounds: ticks racing up as the moment unspools.
                AudioManager.Play(Sfx.LockpickTick, -13f, 0.55f + 0.09f * _rewindSnippet);
                if (_rewindSnippet % 3 == 2)
                    AudioManager.Play(Sfx.WindGust, -18f, 1.15f + 0.06f * _rewindSnippet);
            }
            QueueRedraw();
            return;
        }

        bool blocked = GetTree().Paused || Dialogue.IsShowing || Dialogue.IsInputBlocked ||
            (GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen());

        // The panic runs its own ten seconds while the screen goes.
        if (_state == PickState.Panic && !blocked && !_panicDecided)
        {
            _panicLeft -= dt;
            _panicRumbleTimer -= dt;
            if (_panicRumbleTimer <= 0f)
            {
                _panicRumbleTimer = _rng.RandfRange(0.9f, 1.6f);
                AudioManager.Play(Sfx.CrumbleRumble, -9f, _rng.RandfRange(0.75f, 0.95f));
                AudioManager.Play(Sfx.ScreenCrack3, -13f, _rng.RandfRange(0.8f, 1.1f));
            }
            if (_panicLeft <= 0f)
            {
                _panicDecided = true;
                _ = FallToShatterAsync();
            }
            QueueRedraw();
            return;
        }

        if (_state != PickState.Picking || blocked)
        {
            _binding = false;
            QueueRedraw();
            return;
        }

        // The pick IS the mouse: it sits wherever around the top of the
        // lock the hand is pointing, every frame, exactly. Nothing is
        // accumulated, so nothing can feel slippery.
        Vector2 mouse = GetGlobalMousePosition();
        Vector2 fromLock = mouse - LockCenter;
        if (fromLock.LengthSquared() > 4f)
        {
            float pointing = Mathf.RadToDeg(Mathf.Atan2(fromLock.X, -fromLock.Y));
            _pickDegrees = Mathf.Clamp(pointing, -MaxPickDegrees, MaxPickDegrees);
            int band = Mathf.RoundToInt(_pickDegrees / 4f);
            if (band != _lastPickTickBand)
            {
                _lastPickTickBand = band;
                PlayPickTick();
            }
        }

        // Holding A (or D) turns the cylinder, Dying-Light fashion: it
        // travels until the wrong pins catch it, and how far it got is
        // the information. In the sweet spot it runs all the way home
        // to this layer's gate. Let go and the unset layer springs back.
        bool turning = Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.D);
        float error = PickError();
        float tolerance = CurrentToleranceDegrees;

        if (turning && _layerIndex < LayerCount)
        {
            float limit = error <= tolerance ? CurrentLayerEnd : BindLimitFor(error, tolerance);
            _plugDegrees = Mathf.MoveToward(_plugDegrees, limit, TurnSpeedDegreesPerSecond * dt);
            _binding = error > tolerance && _plugDegrees >= limit - 0.05f;

            if (_binding)
            {
                // Strain is the moment; damage is the memory. The
                // pick trembles now, and keeps every injury: the
                // farther past tolerance it is being forced, the
                // faster the steel gives up its future. Nothing on
                // screen counts this. Her hands are the instrument.
                // Tuned so forcing is never free: a hard bind kills
                // a pick in well under a second of greed, a barely-
                // wrong one in a little over a second — the tremble
                // and the thinning sound are the only warnings.
                _stress = Mathf.MoveToward(_stress, 1f, 2.2f * CurrentStressScale * dt);
                float extraError = Mathf.Max(0f, error - tolerance);
                if (!DevInfinitePicks)
                    _pickDamage += dt * CurrentStressScale * (0.78f + 0.03f * extraError);
                ulong nowBind = Time.GetTicksMsec();
                if (nowBind - _lastBindSoundMsec > 120)
                {
                    _lastBindSoundMsec = nowBind;
                    // The sound climbs and thins as the pick's hidden
                    // hurt grows — the only meter she gets.
                    AudioManager.Play(Sfx.LockpickTick,
                        -13f + 3f * _pickDamage, 0.6f + 0.25f * _pickDamage);
                }
            }
            else
            {
                _stress = Mathf.MoveToward(_stress, 0f, 1.8f * dt);
            }

            // Bent past what bent steel forgives, his pick
            // remembers what steel does.
            if (_binding && _pickDamage >= 1f && !DevInfinitePicks)
            {
                SnapPick();
                return;
            }

            if (error <= tolerance)
            {
                float layerSpan = Mathf.Max(1f, CurrentLayerEnd - CurrentLayerStart);
                float layerProgress = (_plugDegrees - CurrentLayerStart) / layerSpan;
                if (_nearLineLayer != _layerIndex && layerProgress > 0.45f)
                {
                    _nearLineLayer = _layerIndex;
                    GameState.Instance?.Toast(NearLines[_targetTrunk ? 1 : 0]);
                }
                if (_plugDegrees >= CurrentLayerEnd - 0.05f)
                    SetCurrentLayer();
            }
        }
        else
        {
            _binding = false;
            _plugDegrees = Mathf.MoveToward(_plugDegrees, CurrentLayerStart, SpringBackDegreesPerSecond * dt);
            _stress = Mathf.MoveToward(_stress, 0f, 2.6f * dt);
        }

        int plugStep = Mathf.FloorToInt(_plugDegrees / 6f);
        if (plugStep != _lastPlugTickStep)
        {
            _lastPlugTickStep = plugStep;
            if (turning)
                AudioManager.Play(Sfx.LockpickTick, -15f, 0.82f + plugStep * 0.025f);
        }

        UpdateStatus();
        QueueRedraw();
    }

    /// <summary>How far this layer lets the cylinder turn with the pick
    /// where it is: nearly-right almost reaches the gate, far-wrong
    /// knocks almost at once. A bind never crosses an unset gate.</summary>
    private float BindLimitFor(float error, float tolerance)
    {
        float layerStart = CurrentLayerStart;
        float layerSpan = CurrentLayerEnd - layerStart;
        float travelFraction = 1f - Mathf.Clamp((error - tolerance) / 62f, 0f, 1f);
        return layerStart + Mathf.Clamp(
            layerSpan * travelFraction, 4f, Mathf.Max(4f, layerSpan - 3f));
    }


    private void SetCurrentLayer()
    {
        if (_state != PickState.Picking || _layerIndex >= LayerCount)
            return;

        int completed = _layerIndex + 1;
        _plugDegrees = CurrentLayerEnd;
        _stress = 0f;
        _lastPlugTickStep = Mathf.FloorToInt(_plugDegrees / 6f);
        // Every set layer clicks like the little lock it is — the
        // unlocked sound of one more depth giving way.
        AudioManager.Play(Sfx.LockOpen, -8f, 0.95f + completed * 0.07f);
        AudioManager.Play(Sfx.LockpickTick, -12f, 1.3f);

        if (completed >= LayerCount)
        {
            _ = SucceedAsync();
            return;
        }

        _layerIndex = completed;
        GameState.Instance?.Toast(
            $"{Ordinal(completed)} layer set. The next pins sit deeper.");
        UpdateStatus();
        QueueRedraw();
    }

    private static string Ordinal(int value) => value switch
    {
        1 => "First",
        2 => "Second",
        3 => "Third",
        4 => "Fourth",
        5 => "Fifth",
        _ => value.ToString(),
    };

    private float PickError() => Mathf.Abs(_pickDegrees - CurrentSweetDegrees);

    private void PlayPickTick()
    {
        float closeness = 1f - Mathf.Clamp(PickError() / 70f, 0f, 1f);
        AudioManager.Play(
            Sfx.LockpickTick,
            -18f + closeness * 5f,
            0.76f + closeness * 0.42f);
    }

    // ------------------------------------------------------- the breaking

    private void SnapPick()
    {
        if (_state != PickState.Picking)
            return;
        if (DevInfinitePicks)
        {
            // Dev infinite mode keeps the pick intact even if this
            // is reached from a future or alternate breaking path.
            _pickDamage = 0f;
            _stress = 0f;
            _binding = false;
            _plugDegrees = CurrentLayerStart;
            UpdateStatus();
            QueueRedraw();
            return;
        }
        _state = PickState.Broken;
        _binding = false;
        _stress = 0f;
        _plugDegrees = CurrentLayerStart;

        var gs = GameState.Instance;
        gs?.RegisterPickBroken();
        int broken = gs?.BrokenPickCount ?? 1;
        // Every snap is steel going. Only once this break leaves
        // three picks or fewer does the panic also show on the
        // screen: red at the edges of the world and a crack in
        // its glass, before the words arrive.
        _snapFlashLeft = PanicEffectsActive ? 0.9f : 0f;
        AudioManager.Play(Sfx.LockpickSnap, -5f, 1f);
        AudioManager.Play(Sfx.LockpickTick, -6f, 0.45f);
        if (PanicEffectsActive)
            AudioManager.Play(Sfx.ScreenCrack1, -4f, 1.1f);
        // A snap costs a pick, not MEMORY — not the first, not
        // the sixth, and not even the seventh in the instant it
        // breaks. The seventh opens the ten-second choice first;
        // MEMORY is drained only if Mara lets go or those
        // seconds run out, in FallToShatterAsync.
        UpdateStatus();
        QueueRedraw();
        _ = SnapBeatAsync(broken);
    }

    private async Task SnapBeatAsync(int broken)
    {
        Dialogue.BeginInputBlock(this);
        try
        {
            await WaitSeconds(0.45f);
            if (!StillHere())
                return;

            var gs = GameState.Instance;
            if (gs != null && gs.PicksLeft <= 0)
            {
                if (_targetGardenChest)
                {
                    await Say("The last pick snaps. That's all seven; I won't force the brass with an empty roll. I'll step out and try again with the roll whole.");
                    if (StillHere())
                        ReturnFromLock();
                }
                else
                {
                    BeginPanic();
                }
                return;
            }

            // Mara still has a line for every snap. The house locks
            // add their panic shake as the roll thins; the garden lock
            // keeps the words calm and lets the steel carry the warning.
            bool panicDialogue = PanicEffectsActive;
            if (panicDialogue)
                Dialogue.BeginPanic(0.9f + 0.3f * PanicEffectsDepth);
            string snapLine = _targetGardenChest
                ? GardenSnapLines[Mathf.Min(broken - 1, GardenSnapLines.Length - 1)]
                : SnapLines[Mathf.Min(broken - 1, SnapLines.Length - 1)];
            await Say(snapLine);
            if (panicDialogue)
                Dialogue.EndPanic();
            if (!StillHere())
                return;
            // A fresh pick out of the roll: unbent steel, whatever
            // her hands have learned about the price.
            _pickDamage = 0f;
            _state = PickState.Picking;
            UpdateStatus();
            QueueRedraw();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    /// <summary>Seven gone. The room starts coming apart at the
    /// glass, but MEMORY does not move yet: she has ten seconds
    /// to decide what her saved Clarity was for.</summary>
    private void BeginPanic()
    {
        _state = PickState.Panic;
        _panicLeft = PanicSeconds;
        _panicRumbleTimer = 0.2f;
        _panicDecided = false;
        _panicCollapse = false;
        AudioManager.Play(Sfx.ScreenCrack2, -3f, 0.8f);
        AudioManager.Play(Sfx.CrumbleRumble, -6f, 0.8f);
        // Sustained, not a two-second gust: every word she gets
        // out during the choice shakes with her.
        Dialogue.BeginPanic(1.9f);

        var gs = GameState.Instance;
        int clarity = gs?.ClarityCount ?? 0;
        if (_titleLabel != null)
            _titleLabel.Text = "Seven. All seven.";
        if (_helpLabel != null)
        {
            _helpLabel.Text = clarity > 0
                ? "Her breath goes. The glass goes. Choose first — spend every saved Clarity charge to go back, or let MEMORY empty all at once."
                : "Her breath goes. The glass goes. There is no Clarity left to buy the moment back; when the seconds end, MEMORY empties all at once.";
        }
        if (_rewindLabel != null)
        {
            _rewindLabel.Text = clarity > 0
                ? $"Spend all my Clarity ({clarity}) — go back"
                : "No Clarity left to spend";
            _rewindLabel.Visible = true;
        }
        if (_letGoLabel != null)
            _letGoLabel.Visible = true;
        if (_leaveLabel != null)
            _leaveLabel.Visible = false;
        UpdateStatus();
        QueueRedraw();
        _ = PanicCryAsync();
    }

    private async Task PanicCryAsync()
    {
        // Short, and said over the counting — the ten seconds do
        // not politely wait for her to finish the sentence.
        await Say("No— no no no, not the last one, not Dad's last— I can't open anything, I'm stuck in the walls of this—");
    }

    private async Task ChooseRewindAsync()
    {
        if (_panicDecided || _state != PickState.Panic)
            return;
        var gs = GameState.Instance;
        if (gs == null || gs.ClarityCount <= 0)
        {
            GameState.Instance?.Toast("Nothing left to spend. That's why it mattered to keep some.");
            return;
        }
        _panicDecided = true;
        Dialogue.BeginInputBlock(this);
        try
        {
            if (_rewindLabel != null) _rewindLabel.Visible = false;
            if (_letGoLabel != null) _letGoLabel.Visible = false;
            AudioManager.Play(Sfx.WordChime, -7f, 0.7f);
            AudioManager.Play(Sfx.BreathSlow, -9f, 0.8f);
            await Say("Back. Take it all — every clear thought I've been saving, take them — just give me back the bit where my hands hadn't—");
            Dialogue.EndPanic();
            if (!StillHere())
                return;

            // And it goes back WHERE SHE CAN SEE IT GO: the room
            // drains to black-and-white and strobes like tape
            // screaming through a VCR, the cracks un-walk the
            // glass, the roll mends pick by pick, the cylinder
            // turns itself un-done — and her own voice runs past
            // her ears in reverse, word over word, too fast to hold.
            _state = PickState.Rewinding;
            GameUI.Instance?.SetMonochromeFlashback(1f);
            _rewindT = 0f;
            _rewindSnippet = -1;
            _rewindSnippetTimer = 0f;
            _rewindFromLayer = _layerIndex;
            if (_rewindBigLabel != null)
                _rewindBigLabel.Visible = true;
            AudioManager.Play(Sfx.WindGust, -9f, 1.3f);
            await WaitSeconds(RewindSeconds);
            if (!StillHere())
                return;
            if (_rewindTextLabel != null)
                _rewindTextLabel.Visible = false;
            if (_rewindBigLabel != null)
                _rewindBigLabel.Visible = false;
            AudioManager.Play(Sfx.BreathSlow, -9f, 0.9f);

            // Snapshot the attempt as it stands before unmaking
            // it: the backwards run home shows these very things
            // coming undone (lamps cooling, looks un-looked, the
            // duct's far grille settling back into its frame).
            bool fromBasement = _targetTrunk;
            bool breakerWasOn = gs.HasFlag("backup_power_on");
            bool ductWasOpen = fromBasement ||
                gs.HasFlag("room5_vent_open") || gs.HasFlag("basement_entered");
            int investigatedMask = BasementInvestigatedMask();

            gs.SpendAllClarityForRewind();
            gs.RestoreAllPicks("time rewound before the breaking");
            ClearTargetFlags(gs);
            // The places rewind with the picks: duct shut and
            // un-entered, the basement's investigated things
            // un-investigated, and a thrown breaker un-thrown.
            gs.ResetUnderHouseForLockpickRewind();
            if (fromBasement)
                gs.SetFlag(LockpickRewindJourney.FromBasementFlag, save: false);
            else
                gs.ClearFlag(LockpickRewindJourney.FromBasementFlag, save: false);
            if (breakerWasOn)
                gs.SetFlag(LockpickRewindJourney.BreakerWasOnFlag, save: false);
            else
                gs.ClearFlag(LockpickRewindJourney.BreakerWasOnFlag, save: false);
            // She does not remember the attempt. That is the mercy
            // and the price of it. The cabinet will ask her the
            // rest ("I feel like I've done this before…") — after
            // she has watched the house run backwards to reach it.
            gs.SetFlag("lockpick_rewound", save: false);
            gs.SaveGame("clarity rewind from the lock");
            LockpickRewindJourney.Arm(
                fromBasement, breakerWasOn, ductWasOpen, investigatedMask);
            SceneManager.ChangeScene(RewindJourneyScenePath);
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private async Task FallToShatterAsync()
    {
        if (_state != PickState.Panic)
            return;
        _state = PickState.Leaving;
        _panicCollapse = true;
        Dialogue.BeginInputBlock(this);
        try
        {
            if (_rewindLabel != null) _rewindLabel.Visible = false;
            if (_letGoLabel != null) _letGoLabel.Visible = false;
            AudioManager.Play(Sfx.ScreenCrack1, -3f, 0.8f);
            await Say("—I can't— Dad, I can't— the walls—");
        }
        finally
        {
            Dialogue.EndPanic();
            Dialogue.EndInputBlock(this);
        }
        if (!StillHere())
            return;

        // Only now — after the rewind was refused or the choice
        // ran out — does MEMORY move, and it does not trickle:
        // the whole meter empties in one step. The gathering
        // after the shatter puts her father's roll back together
        // too (GameState sees to it), so the lock can be faced
        // again rather than never.
        GameState.Instance?.DrainMemoryToShatter();
    }

    /// <summary>The shatter's gathering is finished and the roll
    /// is whole again. This close-up, though, was left in its
    /// non-interactive Leaving state by the fall: simply fading
    /// back to it would strand Mara at a lock she can neither
    /// work nor walk away from. Put her back in the room the
    /// lock belongs to, where she can face it again on purpose.
    /// Ordinary shatters during picking do not take this exit:
    /// only the seventh-pick collapse arms it.</summary>
    public void RecoverAfterShatter()
    {
        if (!_panicCollapse || !StillHere())
            return;

        _panicCollapse = false;
        _snapFlashLeft = 0f;
        Dialogue.EndPanic();

        var gs = GameState.Instance;
        if (gs != null)
            ClearTargetFlags(gs);
        ReturnFromLock();
    }

    private async Task SucceedAsync()
    {
        if (_state != PickState.Picking)
            return;

        _state = PickState.Success;
        _plugDegrees = PlugOpenDegrees;
        _stress = 0f;
        AudioManager.Play(Sfx.LockpickTick, -9f, 1.22f);
        AudioManager.Play(Sfx.DoorUnlock, -6f, _targetTrunk ? 0.92f : 1.05f);
        UpdateStatus();
        if (_targetGardenChest)
        {
            if (_titleLabel != null) _titleLabel.Visible = false;
            if (_helpLabel != null) _helpLabel.Visible = false;
            if (_statusLabel != null) _statusLabel.Visible = false;
            if (_leaveLabel != null) _leaveLabel.Visible = false;
        }
        QueueRedraw();

        Dialogue.BeginInputBlock(this);
        try
        {
            await WaitSeconds(0.4f);
            if (!StillHere())
                return;

            var gs = GameState.Instance;
            if (_targetGardenChest)
            {
                if (gs != null)
                {
                    gs.SetFlag(HedgeMaze.LockboxOpenedFlag, save: false);
                    gs.SetFlag(HedgeMaze.LockboxBatteriesFlag, save: false);
                    ClearTargetFlags(gs);
                    gs.SaveGame("the hedge lockbox opened and its batteries were taken");
                }
                await Say("The leaf in the brass gives with a soft click. Inside: three flashlight cells, still wrapped together. Dad kept them dry. The beam reaches further now.");
                if (StillHere())
                    SceneManager.ChangeScene(HedgeMazeScenePath);
            }
            else if (_targetTrunk)
            {
                if (gs != null)
                {
                    gs.SetFlag("basement_trunk_open", save: false);
                    ClearTargetFlags(gs);
                    gs.SaveGame("basement trunk picked");
                }
                await Say("There. A small, honest click. Now let's see what the house kept under itself.");
                if (StillHere())
                    SceneManager.ChangeScene(BasementScenePath);
            }
            else
            {
                if (gs != null)
                {
                    gs.SetFlag("room5_vent_open", save: false);
                    ClearTargetFlags(gs);
                    gs.SaveGame("room5 vent picked");
                }
                bool hasLight = gs?.HasFlag("item_flashlight") ?? false;
                await Say(hasLight
                    ? "The latch sighs open. I was listening after all. Flashlight on, then."
                    : "The latch sighs open. I was listening after all. Though that dark wants a light before it wants me.");
                if (StillHere())
                    SceneManager.ChangeScene(hasLight ? VentCrawlScenePath : Room5ScenePath);
            }
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private async Task LeaveAsync()
    {
        if (_state != PickState.Picking)
            return;
        _state = PickState.Leaving;
        AudioManager.Play(Sfx.PageTurn, -10f, 0.82f);
        Dialogue.BeginInputBlock(this);
        try
        {
            await Say(_targetGardenChest
                ? "Tools away. The chest can wait; there is no hurry in this garden."
                : _targetTrunk
                    ? "Tools away. The trunk can keep its counsel a while longer."
                    : "Tools away. A latch isn't a memory. It will still be a latch when I come back.");
            if (StillHere())
                ReturnFromLock();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private void ReturnFromLock()
    {
        if (_targetGardenChest)
        {
            if (GameState.Instance is GameState gs)
                ClearTargetFlags(gs);
            SceneManager.ChangeScene(HedgeMazeScenePath);
            return;
        }

        SceneManager.ChangeScene(_targetTrunk ? BasementScenePath : Room5ScenePath);
    }

    private static void ClearTargetFlags(GameState gs)
    {
        gs.ClearFlag("lockpick_target_vent", save: false);
        gs.ClearFlag("lockpick_target_trunk", save: false);
        gs.ClearFlag("lockpick_origin_room5", save: false);
        gs.ClearFlag("lockpick_origin_basement", save: false);
        gs.ClearFlag(HedgeMaze.LockboxTargetFlag, save: false);
    }

    /// <summary>Which of the basement's investigated things Mara had
    /// already looked at on this attempt (bit 0 furnace, bit 1
    /// preserve shelves, bit 2 toy crate) — captured before the
    /// reset so the backwards run can show those looks closing.</summary>
    private static int BasementInvestigatedMask()
    {
        string[] ids = ["Furnace", "PreserveShelves", "ToyCrate"];
        int mask = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            if (RoomExamineTracker.GetClickedLayers("Basement", ids[i]) != null)
                mask |= 1 << i;
        }
        return mask;
    }

    private void UpdateStatus()
    {
        if (_statusLabel == null)
            return;
        string toolNote = _hasFineWrench ? " · fine wrench" : string.Empty;
        string picks = DevInfinitePicks
            ? "∞ lockpicks (dev)"
            : $"{PicksLeftNow} of {GameState.LockpickTotal} picks sound";
        _statusLabel.Text = _state switch
        {
            PickState.Success => "It turns.",
            PickState.Panic => "—",
            PickState.Rewinding => "—",
            _ when _binding && _pickDamage > 0.78f => "That thin sound. That is the sound steel makes last. LET GO.",
            _ when _binding && _pickDamage > 0.5f => "The steel has started to sound tired. Let go. Breathe. Bent doesn't un-bend.",
            _ when _binding => "It binds there. Let go, breathe, try a hair to one side.",
            _ => $"Layer {Mathf.Min(_layerIndex + 1, LayerCount)} of {LayerCount} · {_layerIndex} set{toolNote} · {picks}",
        };
    }

    private void UpdateCursor()
    {
        bool overLeave = _state == PickState.Picking &&
            !GetTree().Paused && !Dialogue.IsShowing &&
            LeaveRect.HasPoint(GetGlobalMousePosition());
        if (overLeave && !_leaveCursorOwned)
        {
            CursorHelper.BeginHover(this, PointerCursorPath);
            _leaveCursorOwned = true;
        }
        else if (!overLeave && _leaveCursorOwned)
        {
            CursorHelper.EndHover(this);
            _leaveCursorOwned = false;
        }
    }

    public override void _ExitTree()
    {
        Dialogue.EndPanic();
        // Hand the colour back on any exit that is not the rewind
        // route's (the route scene re-arms the monochrome itself
        // the moment it is added, before the next frame draws).
        if (_state == PickState.Rewinding && GameUI.Instance != null &&
            GodotObject.IsInstanceValid(GameUI.Instance))
            GameUI.Instance.SetMonochromeFlashback(0f);
        if (_leaveCursorOwned)
        {
            CursorHelper.EndHover(this);
            _leaveCursorOwned = false;
        }
    }

    private async Task Say(string line)
    {
        await Dialogue.ShowText(this, line, 5.5f, 576f, 324f, fontSize: 24);
    }

    private async Task WaitSeconds(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private bool StillHere() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    public override void _Draw()
    {
        var screen = new Rect2(0, 0, 1152, 648);
        DrawRect(screen, new Color(0.02f, 0.015f, 0.01f), true);

        // Panic is in Mara's eyes before it is in the glass: the
        // painted lock and tools shake as one view, while the
        // labels, clickable controls, cracks and choice boxes
        // stay fixed to the viewport over them.
        Vector2 viewOffset = PanicViewOffset();
        bool viewShaking = viewOffset != Vector2.Zero;
        if (viewShaking)
            DrawSetTransform(viewOffset, 0f, Vector2.One);

        var backgroundRect = viewShaking
            ? new Rect2(-20, -20, 1192, 688)
            : screen;
        if (_background != null)
            DrawTextureRect(_background, backgroundRect, false);
        else
            DrawRect(backgroundRect, new Color(0.08f, 0.07f, 0.06f), true);

        if (viewShaking)
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        DrawRect(new Rect2(492, 8, 426, 54), new Color(0.03f, 0.025f, 0.02f, 0.86f), true);
        DrawRect(new Rect2(492, 8, 426, 54), new Color(0.72f, 0.58f, 0.34f, 0.55f), false, 1.5f);
        DrawRect(HelpRect, new Color(0.03f, 0.025f, 0.02f, 0.9f), true);
        DrawRect(HelpRect, new Color(0.72f, 0.58f, 0.34f, 0.45f), false, 1.5f);
        DrawRect(new Rect2(300, 548, 552, 58), new Color(0.03f, 0.025f, 0.02f, 0.86f), true);
        DrawRect(new Rect2(300, 548, 552, 58), new Color(0.72f, 0.58f, 0.34f, 0.45f), false, 1.5f);

        if (viewShaking)
            DrawSetTransform(viewOffset, 0f, Vector2.One);
        DrawPlugAndTools();
        DrawLayerPips();
        DrawPickRoll();
        if (viewShaking)
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        DrawLeaveControl();

        // A held-breath vignette, in plain strips so it stays in the
        // game's chunky visual language.
        DrawRect(new Rect2(0, 0, 1152, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 626, 1152, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 0, 24, 648), new Color(0, 0, 0, 0.22f), true);
        DrawRect(new Rect2(1128, 0, 24, 648), new Color(0, 0, 0, 0.22f), true);

        if (_state == PickState.Panic)
            DrawPanic();
        else if (_state == PickState.Rewinding)
            DrawRewind();
        else
        {
            DrawEchoCracks();
            DrawSnapFlash();
        }

        if (_targetGardenChest && _state == PickState.Success)
            DrawGardenChestReveal(screen);
    }

    /// <summary>A close, slightly top-down view into the chest after
    /// the leaf-brass lock gives: raised lid behind the mouth, deep
    /// velvet-lined cavity, and the three spare cells resting inside.</summary>
    private void DrawGardenChestReveal(Rect2 screen)
    {
        DrawRect(screen, new Color(0.035f, 0.043f, 0.032f, 0.98f), true);
        DrawRect(new Rect2(34, 28, 1084, 592), new Color(0.07f, 0.082f, 0.057f, 0.72f), true);
        DrawRect(new Rect2(34, 28, 1084, 592), new Color(0.48f, 0.46f, 0.31f, 0.42f), false, 2f);

        // The opened lid rises behind the box; its inner planks and
        // framing remain visible above the opening, as with the house cabinets.
        DrawRevealPolygon(
            [new(276, 52), new(876, 52), new(930, 260), new(222, 260)],
            new Color(0.19f, 0.13f, 0.08f), new Color(0.57f, 0.40f, 0.23f), 5f);
        DrawRevealPolygon(
            [new(305, 75), new(847, 75), new(884, 228), new(270, 228)],
            new Color(0.115f, 0.078f, 0.052f), new Color(0.33f, 0.24f, 0.14f), 3f);
        DrawLine(new Vector2(294, 130), new Vector2(865, 130),
            new Color(0.29f, 0.19f, 0.12f), 12f, true);
        DrawLine(new Vector2(282, 184), new Vector2(877, 184),
            new Color(0.24f, 0.16f, 0.10f), 10f, true);
        DrawLine(new Vector2(294, 132), new Vector2(865, 132),
            new Color(0.42f, 0.29f, 0.17f, 0.8f), 2f, true);
        DrawLine(new Vector2(282, 186), new Vector2(877, 186),
            new Color(0.39f, 0.26f, 0.15f, 0.72f), 2f, true);
        DrawRevealPolygon(
            [new(494, 86), new(658, 86), new(679, 122), new(474, 122)],
            new Color(0.40f, 0.34f, 0.18f), new Color(0.70f, 0.58f, 0.31f), 3f);
        DrawRevealLeaf(new Vector2(545, 103), new Vector2(520, 90), 15f);
        DrawRevealLeaf(new Vector2(575, 103), new Vector2(598, 90), 15f);
        DrawRevealLeaf(new Vector2(610, 104), new Vector2(628, 117), 13f);

        // Moss and ivy creep over the lid edges, but leave its old grain
        // and the brasswork legible.
        DrawLine(new Vector2(310, 91), new Vector2(382, 110), new Color(0.20f, 0.28f, 0.14f), 7f, true);
        DrawLine(new Vector2(382, 110), new Vector2(443, 101), new Color(0.20f, 0.28f, 0.14f), 7f, true);
        DrawRevealLeaf(new Vector2(336, 98), new Vector2(321, 78), 18f);
        DrawRevealLeaf(new Vector2(364, 106), new Vector2(372, 84), 17f);
        DrawRevealLeaf(new Vector2(397, 108), new Vector2(411, 128), 18f);
        DrawRevealLeaf(new Vector2(424, 104), new Vector2(440, 85), 16f);
        DrawLine(new Vector2(782, 97), new Vector2(830, 120), new Color(0.20f, 0.28f, 0.14f), 7f, true);
        DrawLine(new Vector2(830, 120), new Vector2(847, 164), new Color(0.20f, 0.28f, 0.14f), 7f, true);
        DrawRevealLeaf(new Vector2(799, 104), new Vector2(790, 82), 17f);
        DrawRevealLeaf(new Vector2(822, 117), new Vector2(842, 103), 16f);
        DrawRevealLeaf(new Vector2(836, 139), new Vector2(817, 151), 15f);
        DrawRevealLeaf(new Vector2(846, 158), new Vector2(862, 171), 14f);

        // Main chest body, with the cavity drawn before the near rim so
        // the front lip reads as wood in front of the lining.
        DrawRevealPolygon(
            [new(218, 244), new(934, 244), new(994, 548), new(158, 548)],
            new Color(0.20f, 0.135f, 0.084f), new Color(0.56f, 0.39f, 0.22f), 6f);

        // Deep, widening mouth: raised side walls, velvet floor and a
        // front-facing inner edge make the viewer look down inside it.
        DrawRevealPolygon(
            [new(289, 244), new(861, 244), new(950, 402), new(202, 402)],
            new Color(0.43f, 0.29f, 0.17f), new Color(0.68f, 0.49f, 0.28f), 5f);
        DrawRevealPolygon(
            [new(331, 263), new(819, 263), new(884, 378), new(270, 378)],
            new Color(0.07f, 0.044f, 0.04f), new Color(0.22f, 0.15f, 0.10f), 3f);
        DrawRevealPolygon(
            [new(354, 278), new(796, 278), new(851, 364), new(303, 364)],
            new Color(0.20f, 0.075f, 0.105f), new Color(0.39f, 0.17f, 0.20f), 2f);
        DrawLine(new Vector2(370, 294), new Vector2(781, 294),
            new Color(0.34f, 0.15f, 0.17f, 0.85f), 3f, true);
        DrawLine(new Vector2(323, 349), new Vector2(831, 349),
            new Color(0.12f, 0.055f, 0.08f, 0.9f), 3f, true);

        // Three spare cells lie across the velvet, with metal ends catching
        // just a little of the warm light from the room.
        DrawRevealBattery(new Vector2(425, 315), 0.25f);
        DrawRevealBattery(new Vector2(574, 321), 0.25f);
        DrawRevealBattery(new Vector2(721, 315), 0.25f);

        // Near rim and front panel.
        DrawRevealPolygon(
            [new(202, 378), new(950, 378), new(994, 414), new(158, 414)],
            new Color(0.35f, 0.23f, 0.14f), new Color(0.68f, 0.48f, 0.27f), 4f);
        DrawRevealPolygon(
            [new(158, 410), new(994, 410), new(905, 573), new(247, 573)],
            new Color(0.27f, 0.18f, 0.11f), new Color(0.59f, 0.41f, 0.23f), 5f);
        DrawLine(new Vector2(197, 445), new Vector2(954, 445),
            new Color(0.15f, 0.10f, 0.063f), 7f, true);
        DrawLine(new Vector2(232, 533), new Vector2(924, 533),
            new Color(0.13f, 0.085f, 0.05f), 8f, true);

        // Leaf-carved hasp on the near face, now unlocked.
        DrawRevealPolygon(
            [new(510, 418), new(642, 418), new(655, 493), new(498, 493)],
            new Color(0.42f, 0.34f, 0.18f), new Color(0.72f, 0.59f, 0.32f), 3f);
        DrawCircle(new Vector2(576, 448), 13f, new Color(0.04f, 0.035f, 0.025f));
        DrawRect(new Rect2(570, 448, 12, 27), new Color(0.04f, 0.035f, 0.025f), true);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 stem = new(576 + side * 30, 479);
            DrawLine(stem, stem + new Vector2(side * 22, -25),
                new Color(0.23f, 0.27f, 0.13f), 4f, true);
            DrawRevealLeaf(stem + new Vector2(side * 7, -7), stem + new Vector2(side * 25, -26), 13f);
            DrawRevealLeaf(stem + new Vector2(side * 12, -14), stem + new Vector2(side * 27, -8), 12f);
        }

        // The lid hinges and small brass corner studs anchor the close-up.
        for (int i = 0; i < 5; i++)
        {
            float x = 310f + i * 132f;
            DrawRect(new Rect2(x, 249, 48, 10), new Color(0.43f, 0.34f, 0.20f), true);
            DrawCircle(new Vector2(x + 8, 254), 4f, new Color(0.78f, 0.65f, 0.36f));
            DrawCircle(new Vector2(x + 40, 254), 4f, new Color(0.78f, 0.65f, 0.36f));
        }
        DrawRect(new Rect2(0, 0, 1152, 20), new Color(0.015f, 0.018f, 0.012f, 0.48f), true);
        DrawRect(new Rect2(0, 628, 1152, 20), new Color(0.015f, 0.018f, 0.012f, 0.48f), true);
    }

    private void DrawRevealPolygon(Vector2[] points, Color fill, Color outline, float outlineWidth = 2f)
    {
        DrawColoredPolygon(points, fill);
        for (int i = 0; i < points.Length; i++)
            DrawLine(points[i], points[(i + 1) % points.Length], outline, outlineWidth, true);
    }

    private void DrawRevealLeaf(Vector2 start, Vector2 tip, float width)
    {
        Vector2 axis = (tip - start).Normalized();
        Vector2 side = new(-axis.Y, axis.X);
        Vector2 mid = start.Lerp(tip, 0.52f);
        Vector2[] leaf =
        [
            start,
            start.Lerp(tip, 0.26f) + side * width * 0.45f,
            mid + side * width * 0.5f,
            tip,
            mid - side * width * 0.5f,
            start.Lerp(tip, 0.26f) - side * width * 0.45f,
        ];
        DrawRevealPolygon(leaf, new Color(0.25f, 0.34f, 0.16f),
            new Color(0.105f, 0.15f, 0.075f), 2f);
        DrawLine(start.Lerp(tip, 0.2f), tip,
            new Color(0.57f, 0.61f, 0.31f, 0.92f), 2f, true);
    }

    private void DrawRevealBattery(Vector2 center, float angle)
    {
        Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 side = new(-axis.Y, axis.X);
        Vector2 left = center - axis * 48f;
        Vector2 right = center + axis * 48f;
        float half = 12f;
        DrawRevealPolygon(
            [left - side * half + new Vector2(2, 4), right - side * half + new Vector2(2, 4),
             right + side * half + new Vector2(2, 4), left + side * half + new Vector2(2, 4)],
            new Color(0.025f, 0.02f, 0.018f, 0.8f), new Color(0.025f, 0.02f, 0.018f, 0.8f), 1f);
        DrawRevealPolygon(
            [left - side * half, right - side * half, right + side * half, left + side * half],
            new Color(0.22f, 0.29f, 0.21f), new Color(0.10f, 0.13f, 0.10f), 3f);
        DrawLine(left + side * 5f, right + side * 5f,
            new Color(0.48f, 0.55f, 0.35f, 0.8f), 3f, true);
        DrawLine(left - side * 6f, left + side * 6f,
            new Color(0.73f, 0.53f, 0.28f), 8f, true);
        DrawLine(right - side * 6f, right + side * 6f,
            new Color(0.73f, 0.53f, 0.28f), 8f, true);
        DrawCircle(right, 6f, new Color(0.76f, 0.77f, 0.68f));
        DrawCircle(right, 3f, new Color(0.38f, 0.4f, 0.35f));
    }

    /// <summary>How far Mara view of the lock is knocked off
    /// centre this frame. Ordinary binding strain stays in the
    /// pick itself; the whole view only starts to tremor once
    /// three picks or fewer remain. The seventh turns that into
    /// a shaking that grows as the ten seconds drain. Reduce
    /// Motion stills all of it.</summary>
    private Vector2 PanicViewOffset()
    {
        if (Settings.ReduceMotionOrDefault())
            return Vector2.Zero;

        bool panicEffects = PanicEffectsActive;
        int depth = PanicEffectsDepth;
        float amp = 0f;
        if (_panicCollapse)
        {
            amp = 12f;
        }
        else if (_state == PickState.Panic)
        {
            float gone = 1f - Mathf.Clamp(_panicLeft / PanicSeconds, 0f, 1f);
            amp = 5f + 8f * gone;
        }
        else if (_state == PickState.Broken)
        {
            amp = panicEffects ? 2.4f + 1.1f * depth : 0f;
        }
        else if (_state == PickState.Rewinding)
        {
            amp = 3f * (1f - _rewindT);
        }
        else if (_state == PickState.Picking)
        {
            amp = panicEffects ? 0.65f + 0.45f * depth + 3.2f * _stress : 0f;
        }

        amp += 6f * Mathf.Clamp(_snapFlashLeft / 0.9f, 0f, 1f);
        if (amp <= 0.05f)
            return Vector2.Zero;

        double t = Time.GetTicksMsec() / 1000.0;
        return new Vector2(
            (float)((Math.Sin(t * 37.0) +
                0.55 * Math.Sin(t * 61.0 + 1.7)) * amp * 0.62),
            (float)((Math.Cos(t * 43.0 + 0.6) +
                0.5 * Math.Sin(t * 71.0 + 2.3)) * amp * 0.38));
    }

    /// <summary>The panic itself: a red held breath over everything,
    /// the screen's glass walking apart segment by segment, the
    /// two ways out of the next ten seconds, and the seconds.</summary>
    private void DrawPanic()
    {
        var screen = new Rect2(0, 0, 1152, 648);
        float gone = 1f - Mathf.Clamp(_panicLeft / PanicSeconds, 0f, 1f);
        float pulse = Settings.ReduceMotionOrDefault()
            ? 0.3f
            : 0.3f + 0.12f * (float)Math.Sin(Time.GetTicksMsec() / 120.0);
        DrawRect(screen, new Color(0.3f, 0.02f, 0.02f, 0.24f + 0.3f * gone), true);
        DrawPanicTears(0.25f + 0.75f * gone);
        var edge = new Color(0.55f, 0.05f, 0.04f, pulse);
        float edgeDepth = 54f + 34f * gone +
            (Settings.ReduceMotionOrDefault()
                ? 0f
                : 6f * (float)Math.Sin(Time.GetTicksMsec() / 120.0));
        DrawRect(new Rect2(0, 0, 1152, edgeDepth), edge, true);
        DrawRect(new Rect2(0, 648 - edgeDepth, 1152, edgeDepth), edge, true);
        DrawRect(new Rect2(0, 0, edgeDepth, 648), edge, true);
        DrawRect(new Rect2(1152 - edgeDepth, 0, edgeDepth, 648), edge, true);

        var bright = new Color(0.93f, 0.96f, 1f, 0.25f + 0.6f * gone);
        var faint = new Color(0.93f, 0.96f, 1f, 0.08f + 0.25f * gone);
        var twin = new Vector2(1.5f, 1.5f);
        foreach (var chain in PanicCracks)
        {
            int segments = Mathf.Clamp(
                Mathf.FloorToInt(gone * (chain.Length - 1) + 0.001f), 0, chain.Length - 1);
            for (int i = 0; i < segments; i++)
            {
                DrawLine(chain[i] + twin, chain[i + 1] + twin, faint, 2.4f, true);
                DrawLine(chain[i], chain[i + 1], bright, 1.2f, true);
            }
        }

        bool canRewind = (GameState.Instance?.ClarityCount ?? 0) > 0;
        DrawPanicChoice(RewindRect, canRewind);
        DrawPanicChoice(LetGoRect, true);

        // The ten seconds, draining red above the choice.
        var track = new Rect2(316, 446, 520, 8);
        DrawRect(track, new Color(1f, 0.92f, 0.68f, 0.15f), true);
        DrawRect(new Rect2(track.Position,
                new Vector2(track.Size.X * Mathf.Clamp(_panicLeft / PanicSeconds, 0f, 1f), track.Size.Y)),
            new Color(1f, 0.36f, 0.26f, 0.95f), true);
    }

    private void DrawPanicChoice(Rect2 rect, bool live)
    {
        bool hover = live && rect.HasPoint(GetGlobalMousePosition());
        DrawRect(rect, new Color(0.05f, 0.04f, 0.03f, live ? (hover ? 0.95f : 0.86f) : 0.6f), true);
        DrawRect(rect, new Color(0.82f, 0.68f, 0.45f, live ? (hover ? 1f : 0.65f) : 0.3f),
            false, hover ? 2.5f : 1.5f);
    }

    /// <summary>Her vision will not hold one picture: pale and
    /// dark strips skate across it in plain chunky bands, each
    /// with a darker twin a few pixels below, so the world looks
    /// briefly doubled before it tears on.</summary>
    private void DrawPanicTears(float severity)
    {
        if (severity <= 0f || Settings.ReduceMotionOrDefault())
            return;

        float strength = Mathf.Clamp(severity, 0f, 1f);
        var tearRng = new RandomNumberGenerator();
        tearRng.Seed = (ulong)(Time.GetTicksMsec() / 85);
        int tears = 2 + Mathf.RoundToInt(4f * strength);
        for (int i = 0; i < tears; i++)
        {
            float y = tearRng.RandfRange(0f, 648f);
            float h = tearRng.RandfRange(2f, 5f + 10f * strength);
            bool pale = tearRng.Randf() > 0.48f;
            var tear = pale
                ? new Color(0.92f, 0.94f, 0.96f, 0.05f + 0.11f * strength)
                : new Color(0f, 0f, 0f, 0.08f + 0.14f * strength);
            DrawRect(new Rect2(0, y, 1152, h), tear, true);
            DrawRect(new Rect2(0, y + h + 2f, 1152, 2f),
                new Color(0.35f, 0.02f, 0.02f, 0.08f + 0.12f * strength), true);
        }
    }

    private void DrawLeaveControl()
    {
        bool hover = _state == PickState.Picking &&
            LeaveRect.HasPoint(GetGlobalMousePosition());
        DrawRect(LeaveRect,
            hover ? new Color(0.2f, 0.14f, 0.07f, 0.92f) : new Color(0.05f, 0.04f, 0.03f, 0.84f),
            true);
        DrawRect(LeaveRect, new Color(0.78f, 0.63f, 0.36f, hover ? 0.95f : 0.6f), false, 1.5f);
        if (_leaveLabel != null)
            _leaveLabel.Modulate = hover ? new Color(1.08f, 1.02f, 0.88f) : Colors.White;
    }

    private void DrawPlugAndTools()
    {
        float plugRad = Mathf.DegToRad(_plugDegrees);
        Vector2 plugUp = DirectionFromDegrees(_plugDegrees);
        // The painted lock is the housing; this darker plug turns inside it.
        // The chest's lock is oxidized leaf-brass rather than the house's plain brass.
        Color housing = _targetGardenChest
            ? new Color(0.075f, 0.09f, 0.055f, 0.98f)
            : new Color(0.09f, 0.07f, 0.05f, 0.98f);
        Color brightBrass = _targetGardenChest
            ? new Color(0.63f, 0.62f, 0.34f, 0.97f)
            : new Color(0.72f, 0.55f, 0.28f, 0.95f);
        Color shadedBrass = _targetGardenChest
            ? new Color(0.36f, 0.4f, 0.22f, 0.93f)
            : new Color(0.45f, 0.34f, 0.2f, 0.9f);
        DrawCircle(LockCenter, 72f, housing);
        DrawArc(LockCenter, 72f, 0f, Mathf.Tau, 48, brightBrass, 3f, true);
        DrawCircle(LockCenter, 58f, _targetGardenChest
            ? new Color(0.17f, 0.19f, 0.11f, 0.98f)
            : new Color(0.22f, 0.16f, 0.1f, 0.98f));
        DrawArc(LockCenter, 58f, 0f, Mathf.Tau, 44, shadedBrass, 2f, true);
        if (_targetGardenChest)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 leafStart = LockCenter + new Vector2(side * 67f, -18f);
                Vector2 leafTip = LockCenter + new Vector2(side * 87f, -34f);
                DrawLine(leafStart, leafTip, brightBrass, 2.2f, true);
                DrawLine(leafStart, LockCenter + new Vector2(side * 83f, -13f),
                    shadedBrass, 1.8f, true);
            }
        }

        // Keyway, carried around by the plug.
        DrawLine(LockCenter + plugUp * 8f, LockCenter + plugUp * 48f,
            new Color(0.015f, 0.012f, 0.01f), 17f, true);
        DrawCircle(LockCenter, 15f, new Color(0.015f, 0.012f, 0.01f));
        Vector2 plugSide = new(-plugUp.Y, plugUp.X);
        DrawLine(LockCenter - plugUp * 3f, LockCenter - plugUp * 3f + plugSide * 15f,
            new Color(0.015f, 0.012f, 0.01f), 9f, true);

        DrawTensionWrench(plugRad);
        DrawPick();
    }

    private void DrawTensionWrench(float plugRad)
    {
        Vector2 Rotate(Vector2 local)
        {
            float cos = Mathf.Cos(plugRad);
            float sin = Mathf.Sin(plugRad);
            return LockCenter + new Vector2(
                local.X * cos - local.Y * sin,
                local.X * sin + local.Y * cos);
        }

        var steel = new Color(0.78f, 0.8f, 0.78f, 0.98f);
        var steelShadow = new Color(0.28f, 0.29f, 0.29f, 0.98f);
        // Short leg in the bottom of the keyway, long flat leg to Mara
        // other hand at lower left. The mouse turns this whole tool.
        DrawLine(Rotate(new Vector2(0, 7)), Rotate(new Vector2(-34, 48)), steelShadow, 13f, true);
        DrawLine(Rotate(new Vector2(-34, 48)), Rotate(new Vector2(-238, 48)), steelShadow, 13f, true);
        DrawLine(Rotate(new Vector2(0, 6)), Rotate(new Vector2(-34, 46)), steel, 8f, true);
        DrawLine(Rotate(new Vector2(-34, 46)), Rotate(new Vector2(-238, 46)), steel, 8f, true);
        DrawLine(Rotate(new Vector2(-238, 46)), Rotate(new Vector2(-262, 69)), steel, 10f, true);
    }

    private void DrawPick()
    {
        Vector2 direction = DirectionFromDegrees(_pickDegrees);
        Vector2 side = new(-direction.Y, direction.X);
        Vector2 jitter = Vector2.Zero;
        if (_state == PickState.Picking && !Settings.ReduceMotionOrDefault())
        {
            // The trembling is the durability gauge she was born
            // with: strain now, damage underneath it. A pick that
            // has been forced hard trembles worse at every later
            // bind at any point in the roll. Her hands add their
            // own panic nerves only once three picks or fewer
            // remain. No numbers anywhere; just shake.
            float strain = Mathf.Max(_stress,
                _binding ? _pickDamage * 0.9f : _pickDamage * 0.22f);
            float nerves = PanicEffectsActive ? 0.7f + 0.45f * PanicEffectsDepth : 0f;
            float shake = Mathf.Max(0f, strain - 0.18f) * 9f + nerves;
            jitter = side * (float)Math.Sin(Time.GetTicksMsec() / 28.0) * shake;
        }

        var steel = new Color(0.84f, 0.85f, 0.82f, 0.99f);
        var darkSteel = new Color(0.32f, 0.33f, 0.33f, 0.99f);
        Vector2 tip = LockCenter + direction * 12f + jitter;
        Vector2 shaftEnd = LockCenter + direction * 176f + jitter;
        Vector2 handleEnd = LockCenter + direction * 258f + jitter;

        if (_state == PickState.Broken || _state == PickState.Panic)
        {
            // The snap, held a moment too long: a stub in her hand,
            // the working end already somewhere on the floor.
            Vector2 stubEnd = LockCenter + direction * 92f;
            DrawLine(stubEnd, handleEnd, darkSteel, 6f, true);
            DrawLine(stubEnd, handleEnd, steel, 3.5f, true);
            DrawLine(stubEnd, stubEnd + side * 6f - direction * 7f, steel, 3f, true);
            DrawLine(shaftEnd, handleEnd, new Color(0.16f, 0.12f, 0.09f), 15f, true);
            Vector2 frag = LockCenter + new Vector2(30, 58);
            DrawLine(frag, frag + new Vector2(15, 9), steel, 3f, true);
            return;
        }



        DrawLine(tip, shaftEnd, darkSteel, 6f, true);
        DrawLine(tip, shaftEnd, steel, 3.5f, true);
        // The little hook that worries one pin at a time.
        DrawLine(tip, tip + side * 13f - direction * 4f, steel, 3.5f, true);
        // Wrapped handle.
        DrawLine(shaftEnd, handleEnd, new Color(0.16f, 0.12f, 0.09f), 15f, true);
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = shaftEnd + direction * (12f + i * 17f);
            DrawLine(p - side * 7f, p + side * 7f,
                new Color(0.55f, 0.43f, 0.28f, 0.95f), 3f, true);
        }
    }

    private void DrawLayerPips()
    {
        if (LayerCount <= 0)
            return;

        const float spacing = 30f;
        float startX = LockCenter.X - (LayerCount - 1) * spacing * 0.5f;
        float y = 512f;
        float pulse = Settings.ReduceMotionOrDefault()
            ? 0.75f
            : 0.62f + 0.22f * (float)Math.Sin(Time.GetTicksMsec() / 220.0);

        for (int i = 0; i < LayerCount; i++)
        {
            var center = new Vector2(startX + i * spacing, y);
            bool set = _state == PickState.Success || i < _layerIndex;
            bool current = i == _layerIndex && _state == PickState.Picking;
            if (set)
            {
                DrawCircle(center, 8f, new Color(1f, 0.82f, 0.42f, 0.96f));
                DrawArc(center, 10f, 0f, Mathf.Tau, 28,
                    new Color(0.55f, 0.39f, 0.18f, 0.9f), 1.5f, true);
            }
            else
            {
                DrawCircle(center, 6f, new Color(0.08f, 0.07f, 0.05f, 0.9f));
                DrawArc(center, current ? 10f : 8f, 0f, Mathf.Tau, 28,
                    new Color(1f, 0.86f, 0.52f, current ? pulse : 0.42f),
                    current ? 2f : 1.2f, true);
            }

            // Gate ticks around the plug: gold once that layer has set,
            // pale while it is still the depth Mara is trying to reach.
            Vector2 direction = DirectionFromDegrees(_layerEnds[i]);
            Color tick = set
                ? new Color(1f, 0.82f, 0.42f, 0.95f)
                : new Color(0.9f, 0.82f, 0.64f, current ? pulse : 0.38f);
            DrawLine(LockCenter + direction * 79f, LockCenter + direction * 91f,
                tick, set || current ? 3f : 2f, true);
        }
    }

    /// <summary>The roll, unrolled along the bottom right: seven
    /// picks in their pockets, the broken ones drawn in two dim
    /// pieces with the gap where the steel gave up.</summary>
    private void DrawPickRoll()
    {
        int broken = DevInfinitePicks
            ? 0
            : (GameState.Instance?.BrokenPickCount ?? 0);
        // While time runs backwards the roll is seen mending,
        // pick by pick, newest wound first.
        if (_state == PickState.Rewinding)
            broken = Mathf.RoundToInt((1f - _rewindT) * broken);
        var sound = new Color(0.88f, 0.78f, 0.5f, 0.95f);
        var gone = new Color(0.55f, 0.5f, 0.44f, 0.55f);
        DrawRect(new Rect2(866, 566, 150, 64), new Color(0.03f, 0.025f, 0.02f, 0.66f), true);
        DrawRect(new Rect2(866, 566, 150, 64), new Color(0.72f, 0.58f, 0.34f, 0.45f), false, 1.5f);
        for (int i = 0; i < GameState.LockpickTotal; i++)
        {
            float x = 882f + i * 18f; // left of the bag
            if (i < GameState.LockpickTotal - broken)
            {
                DrawLine(new Vector2(x, 576), new Vector2(x, 618), sound, 3f, true);
                DrawLine(new Vector2(x, 576), new Vector2(x + 5, 570), sound, 2f, true);
            }
            else
            {
                DrawLine(new Vector2(x, 576), new Vector2(x, 592), gone, 2.5f, true);
                DrawLine(new Vector2(x + 2, 600), new Vector2(x, 618), gone, 2.5f, true);
            }
        }
    }

    /// <summary>What stays on the screen once the roll is down
    /// to its last three: one more hairline in the glass for
    /// each further snap, and a red pulse at the edges of her
    /// vision that breathes faster the emptier the roll gets.
    /// Above that threshold a snap leaves only the broken steel
    /// and Mara's words. The panic never becomes a number.</summary>
    private void DrawEchoCracks()
    {
        int broken = GameState.Instance?.BrokenPickCount ?? 0;
        if (broken <= 0 || _state == PickState.Success || !PanicEffectsActive)
            return;

        int depth = PanicEffectsDepth;
        if (_state == PickState.Broken || _panicCollapse)
            DrawPanicTears(0.3f + 0.13f * depth);

        var line = new Color(0.93f, 0.96f, 1f, 0.19f + 0.05f * depth);
        var twin = new Vector2(1.5f, 1.5f);
        for (int c = 0; c < Mathf.Min(depth + 1, PanicCracks.Length); c++)
        {
            var chain = PanicCracks[c];
            for (int i = 0; i < chain.Length - 1; i++)
            {
                DrawLine(chain[i] + twin, chain[i + 1] + twin,
                    new Color(0, 0, 0, line.A * 0.8f), 2.2f, true);
                DrawLine(chain[i], chain[i + 1], line, 1.1f, true);
            }
        }

        float pace = 390f - 45f * depth;
        float pulse = Settings.ReduceMotionOrDefault()
            ? 0.5f
            : 0.5f + 0.5f * (float)Math.Sin(Time.GetTicksMsec() / (double)pace);
        var edge = new Color(0.55f, 0.05f, 0.04f, (0.085f + 0.03f * depth) * pulse + 0.035f * depth);
        DrawRect(new Rect2(0, 0, 1152, 44), edge, true);
        DrawRect(new Rect2(0, 604, 1152, 44), edge, true);
        DrawRect(new Rect2(0, 0, 44, 648), edge, true);
        DrawRect(new Rect2(1108, 0, 44, 648), edge, true);
    }

    /// <summary>The instant of a snap, worn on the whole screen:
    /// a hot red wash strobing at the edges, cooling inside a
    /// second — flinch first, words after.</summary>
    private void DrawSnapFlash()
    {
        if (_snapFlashLeft <= 0f)
            return;
        float heat = Mathf.Clamp(_snapFlashLeft / 0.9f, 0f, 1f);
        bool on = Settings.ReduceMotionOrDefault()
            ? true
            : (Time.GetTicksMsec() / 80) % 2 == 0;
        var screen = new Rect2(0, 0, 1152, 648);
        DrawRect(screen, new Color(0.5f, 0.03f, 0.02f, 0.16f * heat * (on ? 1f : 0.4f)), true);
        var edge = new Color(0.62f, 0.04f, 0.03f, 0.5f * heat * (on ? 1f : 0.45f));
        DrawRect(new Rect2(0, 0, 1152, 64), edge, true);
        DrawRect(new Rect2(0, 584, 1152, 64), edge, true);
        DrawRect(new Rect2(0, 0, 64, 648), edge, true);
        DrawRect(new Rect2(1088, 0, 64, 648), edge, true);
    }

    /// <summary>Time going back in plain sight: the colour drains
    /// to grey, the picture strobes and tears like abused tape,
    /// the cracks walk themselves OFF the glass, and underneath
    /// it all the evening reassembles — plug unturning, picks
    /// rising whole into the roll, her words reversing overhead.</summary>
    private void DrawRewind()
    {
        var screen = new Rect2(0, 0, 1152, 648);
        float t = _rewindT;
        bool calm = Settings.ReduceMotionOrDefault();

        // The grey comes for everything, then deeper towards black.
        DrawRect(screen, new Color(0.55f, 0.55f, 0.55f, 0.45f * (1f - t) + 0.15f), true);
        if (!calm && (Time.GetTicksMsec() / 90) % 2 == 0)
            DrawRect(screen, new Color(0.92f, 0.92f, 0.92f, 0.22f * (1f - t)), true);
        DrawRect(screen, new Color(0, 0, 0, 0.55f * t * t), true);

        // Tape tears: pale and dark bands skating sideways.
        var tearRng = new RandomNumberGenerator();
        tearRng.Seed = (ulong)(Time.GetTicksMsec() / 70);
        for (int i = 0; i < 5; i++)
        {
            float y = tearRng.RandfRange(0f, 648f);
            float h = tearRng.RandfRange(3f, 14f);
            bool pale = tearRng.Randf() > 0.5f;
            DrawRect(new Rect2(0, y, 1152, h),
                pale ? new Color(0.9f, 0.9f, 0.9f, 0.14f) : new Color(0, 0, 0, 0.2f), true);
        }

        // The cracks, leaving the way they came.
        float remain = 1f - t;
        var bright = new Color(0.95f, 0.97f, 1f, 0.75f * remain + 0.1f);
        var twin = new Vector2(1.5f, 1.5f);
        foreach (var chain in PanicCracks)
        {
            int segments = Mathf.Clamp(
                Mathf.FloorToInt(remain * (chain.Length - 1)), 0, chain.Length - 1);
            for (int i = 0; i < segments; i++)
            {
                DrawLine(chain[i] + twin, chain[i + 1] + twin,
                    new Color(0, 0, 0, bright.A * 0.6f), 2.2f, true);
                DrawLine(chain[i], chain[i + 1], bright, 1.2f, true);
            }
        }
    }

    /// <summary>Her words, unspooling: fragments of the snap lines
    /// and the intro, word order reversed, walking backwards
    /// through the evening faster than she can hold them.</summary>
    private static string RewindSnippetText(int index)
    {
        string[] pool =
        [
            SnapLines[5], SnapLines[4], SnapLines[3],
            SnapLines[2], SnapLines[1], SnapLines[0],
            "don't push a sound you don't like",
            "seven picks in the roll",
        ];
        string source = pool[Mathf.Min(index, pool.Length - 1)];
        // A bite of it, not the whole sentence — tape at speed.
        var words = source.Split(' ');
        int take = Mathf.Min(words.Length, 9);
        var bite = new string[take];
        System.Array.Copy(words, bite, take);
        System.Array.Reverse(bite);
        return "…" + string.Join(" ", bite) + "…";
    }

    private static Vector2 DirectionFromDegrees(float degrees)
    {
        float rad = Mathf.DegToRad(degrees);
        return new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
    }
}
