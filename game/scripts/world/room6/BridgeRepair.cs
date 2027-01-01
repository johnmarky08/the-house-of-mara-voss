using System;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The bridge on the empty road — the last broken thing between the
/// garden and whatever the memory has put beyond the water.
///
/// The road out of Room 6 crosses water, and in this memory the
/// crossing is broken the way it broke her in life: two planks gone
/// to kindling, one hanging by its nails, a railing that gave. Mara
/// cannot cross it on wishes. Without her father's hammer and nails
/// (the little tool cabinet under the house, behind the iron cellar
/// key) she can only stand here and know whose tools would mend it.
///
/// With them, it is work, at elbow height over October water: six
/// nails, two to a plank, each wanting two true strikes landed as
/// its glint crosses the gold. A glanced blow shifts the plank and
/// puts her within the water's reach — every fall strains MEMORY,
/// and enough of them will break it outright, the ordinary way.
/// Nailed planks stay nailed, whatever the water says. When the
/// last one holds, the bridge is only a bridge again. Crossing it
/// for the first time is where the day gives out: the sky is taken
/// down hand over hand, Mara's exhausted mind follows, and she
/// wakes somewhere green, walled and night-dark.
/// </summary>
public partial class BridgeRepair : Node2D
{
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private const string PointerCursorPath = "res://assets/images/ui/cursor_pointer.png";
    private const string BackgroundPath = "res://assets/images/journeys/empty_road.png";
    private const string Room6ScenePath = "res://scenes/world/room_6.tscn";
    private const string HedgeMazeScenePath = "res://scenes/world/hedge_maze.tscn";
    private const string ToolsFlag = "item_hammer_nails";
    private const string FixedFlag = "bridge_fixed";

    private const int PlankCount = 7;
    private const int FirstBrokenPlank = 2; // planks 2,3,4 are down
    private const int StrikesPerNail = 1;
    private const float DeckTop = 452f;
    private const float DeckBottom = 486f;
    private const float SpanLeft = 121f;
    private const float PlankWidth = 130f;

    private Rect2 LeaveRect => this.Area("Leave", new Rect2(16, 468, 216, 44));

    private enum BridgeState
    {
        Intro,
        NoTools,
        Hammering,
        CompleteBeat,
        Crossable,
        Leaving,
    }

    private static readonly string[] FallLines =
    [
        "Whoa! The board moved! I'm okay. I caught the rail.",
        "The whole bridge is shaking. Don't look down. Just breathe.",
        "Slower. Wait for the right moment, Mara.",
        "My hands are shaking. Slow down.",
    ];

    private Texture2D _background;
    private FontFile _font;
    private Label _titleLabel;
    private Label _helpLabel;
    private Label _leaveLabel;
    private readonly RandomNumberGenerator _rng = new();

    private BridgeState _state = BridgeState.Intro;
    private bool _busy;
    private bool _hasTools;
    private int _strikesOnCurrent;
    private int _falls;
    private float _lurch;
    private float _plunge;
    private bool _plunging;
    private float _nightfall;
    private bool _nightfallActive;
    private bool _dizzy;
    private bool _cursorOwned;
    private bool _hintedAim;

    private static string NailFlag(int nail) => $"bridge_nail_{nail + 1}";

    private bool NailDone(int nail) =>
        GameState.Instance?.HasFlag(NailFlag(nail)) ?? false;

    private int NailsDone
    {
        get
        {
            int n = 0;
            for (int i = 0; i < 6; i++)
                if (NailDone(i)) n++;
            return n;
        }
    }

    private int CurrentNail
    {
        get
        {
            for (int i = 0; i < 6; i++)
                if (!NailDone(i)) return i;
            return -1;
        }
    }

    private bool BridgeFixed => GameState.Instance?.HasFlag(FixedFlag) ?? false;

    private static Vector2 NailPosition(int nail)
    {
        int plank = FirstBrokenPlank + nail / 2;
        float cx = SpanLeft + plank * PlankWidth + PlankWidth * 0.5f;
        return nail % 2 == 0
            ? new Vector2(cx - 36f, DeckTop + 9f)
            : new Vector2(cx + 36f, DeckTop + 23f);
    }

    // The timing bar: a marker runs from end to end, and the middle is green.
    private const float GreenZone = 0.3f;

    /// <summary>Where the marker is, -1 at the left end, 1 at the right.</summary>
    private float Marker(int nail)
    {
        float freq = 0.38f + 0.035f * NailsDone;
        double seconds = Time.GetTicksMsec() / 1000.0;
        return (float)Math.Sin(2.0 * Math.PI * freq * seconds + nail * 1.7);
    }

    /// <summary>How good a hit would be now: 1 in the middle of the green.</summary>
    private float Glint(int nail) => 1f - 0.18f * Mathf.Abs(Marker(nail)) / GreenZone;

    private Texture2D _plankTexture;
    private Texture2D _plankBrokenTexture;
    private Texture2D _postTexture;
    private Texture2D _railTexture;
    private Texture2D _stoneTexture;
    private Texture2D _hammerTexture;

    public override void _Ready()
    {
        _plankTexture = GD.Load<Texture2D>("res://assets/images/closeups/bridge_plank.png");
        _plankBrokenTexture = GD.Load<Texture2D>("res://assets/images/closeups/bridge_plank_broken.png");
        _postTexture = GD.Load<Texture2D>("res://assets/images/closeups/bridge_post.png");
        _railTexture = GD.Load<Texture2D>("res://assets/images/closeups/bridge_rail.png");
        _stoneTexture = GD.Load<Texture2D>("res://assets/images/closeups/bridge_stone.png");
        _hammerTexture = GD.Load<Texture2D>("res://assets/images/closeups/hammer.png");
        _background = this.TakeBackground(BackgroundPath);
        _font = GD.Load<FontFile>(FontPath);
        _rng.Randomize();
        _hasTools = GameState.Instance?.HasFlag(ToolsFlag) ?? false;
        BuildLabels();
        QueueRedraw();
        _ = PlayIntroAsync();
    }

    private void BuildLabels()
    {
        _titleLabel = MakeLabel("The Broken Bridge",
            new Vector2(492, 22), new Vector2(426, 38), 29,
            new Color(0.96f, 0.9f, 0.76f, 0.97f));
        _helpLabel = MakeLabel(string.Empty,
            new Vector2(196, 565), new Vector2(760, 26), 20,
            new Color(0.9f, 0.86f, 0.76f, 0.94f));
        _leaveLabel = MakeLabel(
            BridgeFixed ? "Cross the Bridge" : "Back to the Garden",
            LeaveRect.Position, LeaveRect.Size, 20,
            new Color(0.95f, 0.88f, 0.72f, 0.97f));
        UpdateHelp();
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

    private void UpdateHelp()
    {
        if (_helpLabel == null)
            return;
        _helpLabel.Text = _state switch
        {
            BridgeState.NoTools => "You can't fix this with bare hands. Dad's hammer is in the basement.",
            BridgeState.Hammering => $"Click When the Marker Is in the Green  ·  Nails: {NailsDone} of 6  ·  Slips: {_falls} of 3",
            BridgeState.Crossable => "The bridge is fixed. Click to cross it.",
            _ => string.Empty,
        };
    }

    private async Task PlayIntroAsync()
    {
        Dialogue.BeginInputBlock(this);
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!StillHere())
                return;

            if (BridgeFixed)
            {
                _state = BridgeState.Crossable;
                await Say("The bridge is fixed. It's just a bridge now.");
                return;
            }

            await Say("The road ends at the water. Here's the bridge. And the railing...");
            if (!StillHere())
                return;
            await Say("Stop. Breathe. I know this place. This is where it happened.");
            if (!StillHere())
                return;
            await Say("It's broken, just like it was that day. She was crossing it, and the railing broke.");
            if (!StillHere())
                return;

            if (!_hasTools)
            {
                _state = BridgeState.NoTools;
                await Say("I can't cross that. I need Dad's hammer. He kept it in the basement, in his tool cabinet.");
                if (!StillHere())
                    return;
                UpdateHelp();
                return;
            }

            _state = BridgeState.Hammering;
            await Say("I have Dad's hammer and the nails. Six nails, one at a time. Don't think about the water. Just think about the nails.");
            if (!StillHere())
                return;
            UpdateHelp();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private bool InputFree() =>
        !_busy && !GetTree().Paused && !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
        !(GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen());

    public override void _UnhandledInput(InputEvent @event)
    {
        bool clicked = @event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left && mouseButton.Pressed;
        // F is the house's hand, but only for the ways out: the
        // hammering is a matter of where the mouse is, not of a key.
        bool useKey = @event is InputEventKey keyEvent && keyEvent.Pressed &&
            !keyEvent.Echo && keyEvent.PhysicalKeycode == Key.F;
        if (!clicked && !useKey)
            return;
        if (!InputFree())
            return;

        Vector2 pos = GetGlobalMousePosition();

        if (LeaveRect.HasPoint(pos))
        {
            GetViewport().SetInputAsHandled();
            _ = LeaveAsync();
            return;
        }

        if (_state == BridgeState.Crossable)
        {
            GetViewport().SetInputAsHandled();
            _ = LeaveAsync();
            return;
        }

        if (_state == BridgeState.NoTools)
        {
            GetViewport().SetInputAsHandled();
            _ = RefuseCrossingAsync();
            return;
        }

        if (_state == BridgeState.Hammering)
        {
            GetViewport().SetInputAsHandled();
            if (clicked)
                StrikeAt(pos);
        }
    }

    private void StrikeAt(Vector2 pos)
    {
        int nail = CurrentNail;
        if (nail < 0 || _busy)
            return;

        Vector2 target = NailPosition(nail);
        _swing = 1f;
        if (pos.DistanceTo(target) > 100f)
        {
            AudioManager.Play(Sfx.HammerHit, -16f, 0.6f);
            if (!_hintedAim)
            {
                _hintedAim = true;
                GameState.Instance?.Toast("You hit the wood. Click on the nail with the yellow arrow above it.");
            }
            return;
        }

        if (Glint(nail) >= 0.82f)
        {
            _strikesOnCurrent++;
            AudioManager.Play(Sfx.HammerHit, -4f, 0.95f + _strikesOnCurrent * 0.08f);
            Hotspots.SpawnRipple(target, new Color(1f, 0.88f, 0.55f));
            if (_strikesOnCurrent >= StrikesPerNail)
            {
                _strikesOnCurrent = 0;
                var gs = GameState.Instance;
                gs?.SetFlag(NailFlag(nail), save: false);
                gs?.SaveGame("bridge nail home");
                AudioManager.Play(Sfx.BridgeCreak, -12f, 1.1f);
                if (CurrentNail < 0)
                {
                    _ = CompleteAsync();
                    return;
                }
            }
            UpdateHelp();
            QueueRedraw();
        }
        else
        {
            _ = FallAsync();
        }
    }

    private async Task FallAsync()
    {
        if (_busy)
            return;
        _busy = true;
        _falls++;
        _strikesOnCurrent = 0;
        try
        {
            // Twice she catches the rail. The third time, the memory
            // stops letting her.
            if (_falls >= 3)
            {
                await FallCutsceneAsync();
                return;
            }

            _lurch = 0.55f;
            AudioManager.Play(Sfx.HammerGlance, -6f);
            AudioManager.Play(Sfx.BridgeCreak, -5f, 0.9f);
            Dialogue.BeginInputBlock(this);
            try
            {
                await Say(FallLines[Mathf.Min(_falls - 1, FallLines.Length - 1)]);
            }
            finally
            {
                Dialogue.EndInputBlock(this);
            }
            GameState.Instance?.AddCorruption(2);
            UpdateHelp();
        }
        finally
        {
            _busy = false;
            if (StillHere())
                QueueRedraw();
        }
    }

    /// <summary>The fall the little catches were rehearsals for: the
    /// world tips, the water takes her, and the memory breaks the
    /// ordinary way. Nailed planks stay nailed; she wakes gathered
    /// at the near bank with the falls forgiven.</summary>
    private async Task FallCutsceneAsync()
    {
        Dialogue.BeginInputBlock(this);
        try
        {
            AudioManager.Play(Sfx.HammerGlance, -5f);
            AudioManager.Play(Sfx.BridgeCreak, -3f, 0.75f);
            await Say("The board is slipping! I'm falling! The railing...");
            if (!StillHere())
                return;

            _plunging = true;
            await WaitSeconds(0.95f);
            if (!StillHere())
                return;

            AudioManager.Play(Sfx.TruthWaterSplash, -3f);
            AudioManager.Play(Sfx.ScreenCrack1, -4f, 0.85f);
            await Say("It's so cold. I can't...");
            if (!StillHere())
                return;

            _falls = 0;
            GameState.Instance?.AddCorruption(GameState.ShatterThreshold);
            await WaitSeconds(1.4f);
            _plunging = false;
            _plunge = 0f;
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private async Task RefuseCrossingAsync()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            AudioManager.Play(Sfx.BridgeCreak, -10f, 0.8f);
            await Say("No. It would break under me. I need Dad's hammer first.");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task CompleteAsync()
    {
        if (_busy)
            return;
        _busy = true;
        _state = BridgeState.CompleteBeat;
        Dialogue.BeginInputBlock(this);
        try
        {
            AudioManager.Play(Sfx.BridgeCreak, -9f, 1.15f);
            AudioManager.Play(Sfx.PuzzleSolve, -9f, 0.95f);
            var gs = GameState.Instance;
            gs?.SetFlag(FixedFlag, save: false);
            gs?.SaveGame("bridge mended");
            if (_leaveLabel != null)
                _leaveLabel.Text = "Cross the Bridge";
            QueueRedraw();

            await Say("That's the last nail. It holds. It's just a bridge now.");
            if (!StillHere())
                return;
            await Say("I can't fix the real one. It's too late for that. But I fixed this one. That still matters.");
            if (!StillHere())
                return;
            _state = BridgeState.Crossable;
            UpdateHelp();
        }
        finally
        {
            Dialogue.EndInputBlock(this);
            _busy = false;
            if (StillHere())
                QueueRedraw();
        }
    }

    private async Task LeaveAsync()
    {
        if (_busy || _state == BridgeState.Leaving)
            return;
        BridgeState from = _state;
        _state = BridgeState.Leaving;
        await WaitSeconds(0.15f);
        if (!StillHere())
            return;

        if (BridgeFixed || from == BridgeState.Crossable)
        {
            var gs = GameState.Instance;
            bool wakeSeen = (gs?.HasFlag(HedgeMaze.AwakenedFlag) ?? false) ||
                (gs?.HasFlag(HedgeMaze.IntroPendingFlag) ?? false);
            if (!wakeSeen)
            {
                await PlayExhaustionCrossingAsync();
                await WaitSeconds(0.6f);
                if (StillHere() && _state == BridgeState.Leaving && !SceneManager.IsChanging)
                {
                    // The change was held back by one of the house's
                    // ordinary prompts. Give Mara the bridge back;
                    // the pending wake still waits on the next crossing.
                    _state = BridgeState.Crossable;
                    _nightfall = 0f;
                    _nightfallActive = false;
                    _dizzy = false;
                    if (_titleLabel != null)
                        _titleLabel.Visible = true;
                    if (_helpLabel != null)
                        _helpLabel.Visible = true;
                    if (_leaveLabel != null)
                        _leaveLabel.Visible = true;
                    UpdateHelp();
                    QueueRedraw();
                }
                return;
            }

            AudioManager.PlayVaried(Sfx.FootstepDirtA, -11f, 0.95f, 0.03f);
            SceneManager.ChangeScene(HedgeMazeScenePath);
        }
        else
        {
            AudioManager.PlayVaried(Sfx.FootstepDirtB, -12f, 0.9f, 0.03f);
            SceneManager.ChangeScene(Room6ScenePath);
        }

        await WaitSeconds(0.6f);
        if (StillHere() && _state == BridgeState.Leaving)
            _state = from;
    }

    /// <summary>The first crossing is the one her mind cannot finish
    /// upright. The day does not set so much as get taken away,
    /// slowly enough for her to watch it go; by the far bank her
    /// head is swimming, and sitting down for one second becomes
    /// waking somewhere else entirely.</summary>
    private async Task PlayExhaustionCrossingAsync()
    {
        _busy = true;
        Dialogue.BeginInputBlock(this);
        try
        {
            if (_helpLabel != null)
                _helpLabel.Text = string.Empty;

            AudioManager.PlayVaried(Sfx.FootstepDirtA, -11f, 0.95f, 0.03f);
            await WaitSeconds(0.35f);
            if (!StillHere())
                return;
            AudioManager.PlayVaried(Sfx.FootstepDirtB, -12f, 0.9f, 0.03f);

            _nightfallActive = true;
            await WaitSeconds(1.1f);
            if (!StillHere())
                return;
            await Say("I'm walking on it, and it's holding.");
            if (!StillHere())
                return;

            AudioManager.Play(Sfx.WindGust, -18f, 0.8f);
            await WaitSeconds(1.4f);
            if (!StillHere())
                return;
            await Say("Look at the sky. It's getting dark so fast.");
            if (!StillHere())
                return;

            _dizzy = true;
            AudioManager.Play(Sfx.BreathSlow, -12f, 0.82f);
            await WaitSeconds(1.3f);
            if (!StillHere())
                return;
            await Say("My head... I feel dizzy. Everything is spinning.");
            if (!StillHere())
                return;

            await WaitSeconds(1.6f);
            if (!StillHere())
                return;
            await Say("I'll just sit down for a second. Just for one second...");
            if (!StillHere())
                return;

            await WaitSeconds(1.8f);
            if (!StillHere())
                return;
            _nightfall = 1f;
            _nightfallActive = false;
            _dizzy = false;
            if (_titleLabel != null)
                _titleLabel.Visible = false;
            if (_helpLabel != null)
                _helpLabel.Visible = false;
            if (_leaveLabel != null)
                _leaveLabel.Visible = false;
            QueueRedraw();

            await WaitSeconds(1.25f);
            if (!StillHere())
                return;

            var gs = GameState.Instance;
            if (gs != null)
            {
                gs.SetFlag(HedgeMaze.IntroPendingFlag, save: false);
                gs.SaveGame("Mara lost the light after the bridge");
            }
            SceneManager.ChangeScene(HedgeMazeScenePath);
        }
        finally
        {
            Dialogue.EndInputBlock(this);
            _busy = false;
            if (StillHere())
                QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        _lurch = Mathf.Max(0f, _lurch - (float)delta);
        if (_plunging)
            _plunge = Mathf.MoveToward(_plunge, 1f, (float)delta / 0.85f);
        if (_nightfallActive)
            _nightfall = Mathf.MoveToward(_nightfall, 1f, (float)delta / 16f);
        _swing = Mathf.MoveToward(_swing, 0f, (float)delta / 0.24f);
        UpdateCursor();
        QueueRedraw();
    }

    private float _swing;

    private bool HammerInHand => _state == BridgeState.Hammering && InputFree() &&
        !LeaveRect.HasPoint(GetGlobalMousePosition()) &&
        GameUI.Instance?.IsPointOverInteractiveHud(GetGlobalMousePosition()) != true;

    private void UpdateCursor()
    {
        Vector2 pos = GetGlobalMousePosition();
        // One thing in her hand at a time: while she holds the hammer, the
        // pointer is put away.
        bool hammer = HammerInHand;
        bool over = hammer || InputFree() && (LeaveRect.HasPoint(pos) || _state == BridgeState.Crossable);
        if (over)
        {
            CursorHelper.BeginHover(this, hammer ? CursorHelper.Nothing : PointerCursorPath);
            _cursorOwned = true;
        }
        else if (_cursorOwned)
        {
            CursorHelper.EndHover(this);
            _cursorOwned = false;
        }
    }

    public override void _ExitTree()
    {
        if (_cursorOwned)
        {
            CursorHelper.EndHover(this);
            _cursorOwned = false;
        }
    }

    private async Task Say(string line)
    {
        await Dialogue.ShowText(this, line, 6f, fontSize: 23);
    }

    private async Task WaitSeconds(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private bool StillHere() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        bool dizzy = _dizzy && !Settings.ReduceMotionOrDefault();
        bool lurching = (_lurch > 0.01f && !Settings.ReduceMotionOrDefault()) || _plunge > 0.01f || dizzy;
        if (lurching)
        {
            float s = _lurch > 0.01f && !Settings.ReduceMotionOrDefault() ? 7f * (_lurch / 0.55f) : 0f;
            double seconds = Time.GetTicksMsec() / 1000.0;
            Vector2 dizzyOffset = dizzy
                ? new Vector2(
                    (float)Math.Sin(seconds * 1.7) * 10f * _nightfall,
                    (float)Math.Cos(seconds * 1.3) * 5f * _nightfall)
                : Vector2.Zero;
            var offset = new Vector2(
                _rng.RandfRange(-s, s), _rng.RandfRange(-s * 0.5f, s * 0.8f))
                + new Vector2(0, _plunge * 310f)
                + dizzyOffset;
            float rot = _rng.RandfRange(-0.006f, 0.006f) * (s > 0f ? _lurch / 0.55f : 0f)
                + _plunge * 0.13f
                + (dizzy ? (float)Math.Sin(seconds * 0.9) * 0.012f * _nightfall : 0f);
            DrawSetTransform(offset, rot, Vector2.One);
        }

        DrawRoad();
        DrawBridge();
        if (_state == BridgeState.Hammering)
        {
            DrawTimingBar();
            DrawHammer();
        }

        if (lurching)
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (_plunge > 0.01f)
            DrawRect(new Rect2(0, 0, 1152, 648),
                new Color(0.004f, 0.01f, 0.016f, _plunge * 0.94f), true);

        DrawLeaveControl();
        if (_nightfall > 0.01f)
            DrawRect(new Rect2(0, 0, 1152, 648),
                new Color(0.002f, 0.006f, 0.018f, _nightfall * 0.97f), true);
        DrawRect(new Rect2(0, 0, 1152, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 626, 1152, 22), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(0, 0, 24, 648), new Color(0, 0, 0, 0.22f), true);
        DrawRect(new Rect2(1128, 0, 24, 648), new Color(0, 0, 0, 0.22f), true);
    }

    private void DrawRoad()
    {
        var screen = new Rect2(Vector2.Zero, new Vector2(1152, 648));
        if (_background != null)
            DrawTextureRect(_background, screen, false);
        else
            DrawRect(screen, new Color(0.06f, 0.07f, 0.1f), true);
        // Dusk sits a little deeper at the water.
        DrawRect(screen, new Color(0.02f, 0.03f, 0.06f, 0.22f), true);
    }

    private bool PlankFixed(int plank)
    {
        if (BridgeFixed)
            return true;
        int local = plank - FirstBrokenPlank;
        if (local < 0 || local > 2)
            return true;
        return NailDone(local * 2) && NailDone(local * 2 + 1);
    }

    private void DrawBridge()
    {
        // The canal, doing its October best to be looked at last.
        var water = new Rect2(0, DeckBottom + 8f, 1152, 648f - DeckBottom - 8f);
        DrawRect(water, new Color(0.03f, 0.06f, 0.085f, 0.97f), true);
        float drift = (float)(Time.GetTicksMsec() / 1000.0);
        var glint = new Color(0.75f, 0.82f, 0.9f, 0.16f);
        for (int i = 0; i < 9; i++)
        {
            float y = DeckBottom + 30f + i * 16f;
            float x = (80f + i * 137f + drift * (6f + i)) % 1152f;
            DrawLine(new Vector2(x, y), new Vector2(x + 34f, y), glint, 2f, true);
        }

        // Banks and abutments, with the stringers running between them.
        DrawTextureRect(_stoneTexture, new Rect2(SpanLeft - 48f, DeckTop - 6f, 48, 120), false);
        DrawTextureRect(_stoneTexture, new Rect2(SpanLeft + PlankCount * PlankWidth, DeckTop - 6f, 48, 120), false);
        DrawRect(new Rect2(SpanLeft, DeckBottom, PlankCount * PlankWidth, 10),
            new Color(0.13f, 0.085f, 0.055f), true);

        for (int plank = 0; plank < PlankCount; plank++)
            DrawPlank(plank);
        DrawRailing();
        if (_state == BridgeState.Hammering || _state == BridgeState.CompleteBeat)
            DrawNails();
    }

    private void DrawPlank(int plank)
    {
        float x = SpanLeft + plank * PlankWidth;
        var size = new Vector2(PlankWidth, 36f);
        if (PlankFixed(plank))
        {
            DrawTextureRect(_plankTexture, new Rect2(new Vector2(x, DeckTop), size), false);
            return;
        }

        // Sagging, twisted a thumb's width out of true.
        float tilt = plank % 2 == 0 ? 0.055f : -0.048f;
        DrawSetTransform(new Vector2(x + PlankWidth * 0.5f, DeckTop + 12f), tilt, Vector2.One);
        DrawTextureRect(_plankBrokenTexture, new Rect2(new Vector2(-PlankWidth * 0.5f, -12f), size), false);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawRailing()
    {
        float postTop = DeckTop - 54f;
        for (int i = 0; i <= PlankCount; i++)
            DrawTextureRect(_postTexture, new Rect2(SpanLeft + i * PlankWidth - 6f, postTop, 12, 57), false);

        // The rail runs in plank lengths. Over the broken middle it hangs in
        // two splintered halves until its planks hold.
        for (int plank = 0; plank < PlankCount; plank++)
        {
            float x = SpanLeft + plank * PlankWidth;
            if (PlankFixed(plank))
            {
                DrawTextureRect(_railTexture, new Rect2(x, postTop - 3f, PlankWidth + 2f, 12), false);
                continue;
            }
            DrawSetTransform(new Vector2(x, postTop - 3f), 0.26f, Vector2.One);
            DrawTextureRectRegion(_railTexture, new Rect2(0, 0, 54, 12), new Rect2(0, 0, 54, 12));
            DrawSetTransform(new Vector2(x + PlankWidth, postTop - 3f), -0.34f, Vector2.One);
            DrawTextureRectRegion(_railTexture, new Rect2(-48, 0, 48, 12), new Rect2(84, 0, 48, 12));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    private void DrawNails()
    {
        int current = CurrentNail;
        for (int nail = 0; nail < 6; nail++)
        {
            Vector2 pos = NailPosition(nail);
            if (NailDone(nail))
            {
                DrawCircle(pos, 4.5f, new Color(0.16f, 0.15f, 0.14f, 0.98f));
                DrawCircle(pos + new Vector2(-1.2f, -1.2f), 1.5f, new Color(0.75f, 0.74f, 0.7f, 0.8f));
                continue;
            }

            // Not driven yet: it stands up out of the plank.
            bool isCurrent = nail == current && _state == BridgeState.Hammering;
            bool ready = isCurrent && Mathf.Abs(Marker(nail)) <= GreenZone;
            Color steel = ready ? new Color(1f, 0.9f, 0.55f)
                : isCurrent ? new Color(0.88f, 0.87f, 0.82f) : new Color(0.55f, 0.54f, 0.5f);
            DrawRect(new Rect2(pos + new Vector2(-3f, -24f), new Vector2(6f, 27f)), new Color(0.05f, 0.045f, 0.04f), true);
            DrawRect(new Rect2(pos + new Vector2(-1.5f, -24f), new Vector2(3f, 25f)), steel, true);
            DrawRect(new Rect2(pos + new Vector2(-9f, -30f), new Vector2(18f, 9f)), new Color(0.05f, 0.045f, 0.04f), true);
            DrawRect(new Rect2(pos + new Vector2(-7.5f, -28.5f), new Vector2(15f, 6f)), steel, true);
        }
    }

    /// <summary>When to hit, kept well above the nail and the hammer.</summary>
    private void DrawTimingBar()
    {
        int nail = CurrentNail;
        if (nail < 0)
            return;
        Vector2 at = NailPosition(nail);
        var bar = new Rect2(at.X - 120f, 266f, 240f, 24f);
        float marker = Marker(nail);
        bool ready = Mathf.Abs(marker) <= GreenZone;
        DrawRect(bar.Grow(6f), new Color(0.04f, 0.03f, 0.025f, 0.9f), true);
        DrawRect(bar.Grow(6f), new Color(0.78f, 0.63f, 0.36f, 0.9f), false, 2f);
        DrawRect(bar, new Color(0.36f, 0.13f, 0.1f), true);
        float half = bar.Size.X / 2f * GreenZone;
        DrawRect(new Rect2(at.X - half, bar.Position.Y, half * 2f, bar.Size.Y),
            ready ? new Color(0.5f, 0.86f, 0.36f) : new Color(0.24f, 0.5f, 0.2f), true);
        float x = at.X + marker * (bar.Size.X / 2f - 4f);
        DrawRect(new Rect2(x - 4f, bar.Position.Y - 6f, 8f, bar.Size.Y + 12f), new Color(0.04f, 0.03f, 0.025f), true);
        DrawRect(new Rect2(x - 2.5f, bar.Position.Y - 4.5f, 5f, bar.Size.Y + 9f), new Color(1f, 0.96f, 0.82f), true);

        // An arrow from the bar to the nail it is about.
        float bob = Settings.ReduceMotionOrDefault() ? 0f : Mathf.Sin(Time.GetTicksMsec() / 220f) * 3f;
        var tip = new Vector2(at.X, at.Y - 44f + bob);
        Vector2[] arrow = [tip, tip + new Vector2(-9f, -13f), tip + new Vector2(9f, -13f)];
        DrawColoredPolygon(arrow, new Color(1f, 0.86f, 0.46f));
    }

    private void DrawHammer()
    {
        Vector2 mouse = GetGlobalMousePosition();
        if (!HammerInHand && _swing <= 0f)
            return;

        // Her father's hammer, held from the right and raised, so the nail
        // stays in view. A click brings the face of it down on the spot.
        var grip = new Vector2(10f, 100f);
        Vector2 hand = mouse + new Vector2(88f, -14f);
        float down = Settings.ReduceMotionOrDefault() ? 0f : Mathf.Sin(_swing * Mathf.Pi);
        DrawSetTransform(hand, Mathf.DegToRad(Mathf.Lerp(-38f, -92f, down)), Vector2.One);
        DrawTextureRect(_hammerTexture, new Rect2(-grip, _hammerTexture.GetSize()), false);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawLeaveControl()
    {
        bool hover = LeaveRect.HasPoint(GetGlobalMousePosition()) && InputFree();
        DrawRect(LeaveRect,
            hover ? new Color(0.2f, 0.14f, 0.07f, 0.92f) : new Color(0.05f, 0.04f, 0.03f, 0.84f),
            true);
        DrawRect(LeaveRect, new Color(0.78f, 0.63f, 0.36f, hover ? 0.95f : 0.6f), false, 1.5f);
        if (_leaveLabel != null)
            _leaveLabel.Modulate = hover ? new Color(1.08f, 1.02f, 0.88f) : Colors.White;
    }
}
