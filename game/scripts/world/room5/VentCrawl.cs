using System.Threading.Tasks;
using Godot;

/// <summary>
/// The way under the house, at elbow height.
///
/// A first-person crawl through the Room 5 vent: holding W moves
/// Mara forward at elbow height, releasing it stops her where she
/// is, and the flashlight follows the mouse directly with no click or
/// hold. Nothing is said in the duct — she crawls in silence and only
/// speaks at the far end; the faraway grille eventually fills the
/// dark. It is latched from the other
/// side, the way her father fitted them — so it does not open. It is
/// kicked: three true kicks, timed as a ring closes on the gold,
/// each one bending the grille further off its frame. A first crawl
/// takes its time. Later crawls remember the route and are brief.
///
/// Stepping back is handled by the ordinary contextual navigation
/// (SceneManager's "Back Out" to Room 5), so this scene only owns the
/// forward journey and the final grille click.
/// </summary>
public partial class VentCrawl : Node2D
{
    private const string BackgroundPath = "res://assets/images/rooms/vent.png";
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private const string Room5ScenePath = "res://scenes/world/room_5.tscn";
    private const string BasementScenePath = "res://scenes/world/basement.tscn";

    private enum CrawlStage
    {
        Intro,
        Crawling,
        Speaking,
        AtGrate,
        Kicking,
        Leaving,
    }

    private static readonly Vector2 ScreenCenter = new(576, 324);

    private Texture2D _background;
    private FontFile _font;
    private Label _promptLabel;
    private CrawlStage _stage = CrawlStage.Intro;
    private bool _repeat;
    private float _duration = 14f;
    private float _elapsed;
    private float _progress;
    private float _gratePromptTimer;
    private float _fade;
    private bool _left;
    private Vector2 _beamPosition = ScreenCenter;
    private bool _beamReady;
    private bool _crawlMoving;

    public Vector2 FlashlightBeamPosition => _beamPosition;
    public float FlashlightBeamRadius
    {
        get
        {
            var gs = GameState.Instance;
            float radius = gs?.HasFlag("basement_battery_taken") == true ? 205f : 172f;
            if (gs != null && gs.FlashlightBatteryLow)
                radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
            return gs?.DevToolsEnabled == true ? radius * gs.DevFlashlightScale : radius;
        }
    }

    private readonly RandomNumberGenerator _rng = new();
    private int _kicksLanded;
    private float _ringRadius = 168f;
    private float _ringDir = -1f;
    private float _grateShake;
    private int _kickMisses;

    public override void _Ready()
    {
        _background = this.TakeBackground(BackgroundPath);
        // Only there for the editor: GameUI draws the real one, lit by the beam.
        GetNodeOrNull<CanvasItem>("FlashlightHandPreview")?.Hide();
        TextureFilter = TextureFilterEnum.Nearest;
        _font = GD.Load<FontFile>(FontPath);
        _repeat = GameState.Instance?.HasFlag("basement_entered") ?? false;
        _duration = _repeat ? 3.5f : 7f;
        _rng.Randomize();
        BuildPrompt();
        QueueRedraw();
        _ = PlayIntroAsync();
    }

    private void BuildPrompt()
    {
        _promptLabel = new Label
        {
            Text = "Hold W to Crawl  ·  Move the Mouse to Aim the Light",
            Position = new Vector2(296, 468),
            Size = new Vector2(560, 38),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, 0),
            ZIndex = 100,
        };
        if (_font != null)
            _promptLabel.AddThemeFontOverride("font", _font);
        _promptLabel.AddThemeFontSizeOverride("font_size", 24);
        _promptLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.91f, 0.78f, 0.96f));
        _promptLabel.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
        _promptLabel.AddThemeConstantOverride("shadow_offset_x", 2);
        _promptLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(_promptLabel);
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
            if (gs != null && !gs.HasFlag("item_flashlight"))
            {
                await Say("No. I'm not going in there without a light.");
                if (StillHere())
                    SceneManager.ChangeScene(Room5ScenePath);
                return;
            }

            // No talking in the duct. The torch clicks on, and
            // then it's elbows, knees and dripping water the whole
            // way down — Mara saves her voice for the far grille.
            if (gs == null || !gs.HasFlag("house_flashlight_off") ||
                (gs.DevToolsEnabled && gs.DevFreeFlashlight))
                AudioManager.Play(Sfx.FlashlightClick, -5f);
            _stage = CrawlStage.Crawling;
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_stage != CrawlStage.Kicking || GetTree().Paused || Dialogue.IsShowing ||
            Dialogue.IsInputBlocked)
            return;

        bool kick = false;
        if (@event is InputEventMouseButton mouse && mouse.Pressed &&
            mouse.ButtonIndex == MouseButton.Left)
            kick = true;
        else if (@event is InputEventKey key && key.Pressed && !key.Echo &&
            key.PhysicalKeycode == Key.Space)
            kick = true;

        if (!kick)
            return;
        GetViewport().SetInputAsHandled();
        if (GameState.Instance?.BlockedByDark() != true)
            TryKick();
    }

    // Each kick's gold ring sits at a different diameter — wide,
    // narrower, narrowest — and the travelling ring breathes in and
    // out between its stops. The boot lands when the two meet.
    private float TargetRadius => _kicksLanded switch
    {
        0 => 114f,
        1 => 90f,
        _ => 68f,
    };

    private float KickTolerance => _kicksLanded >= 2 ? 9f : 11f;

    private void TryKick()
    {
        if (Mathf.Abs(_ringRadius - TargetRadius) <= KickTolerance)
        {
            _kicksLanded++;
            _grateShake = 0.35f;
            _ringRadius = 168f;
            _ringDir = -1f;
            AudioManager.Play(Sfx.VentKick, -3f, 0.95f + _kicksLanded * 0.06f);
            if (_kicksLanded >= 3)
            {
                _ = BreakGrateAsync();
            }
            else
            {
                GameState.Instance?.Toast(_kicksLanded == 1
                    ? "One! It moved a little. Two more."
                    : "Two! One more.");
            }
        }
        else
        {
            _kickMisses++;
            _grateShake = Mathf.Max(_grateShake, 0.12f);
            AudioManager.Play(Sfx.VentKick, -10f, 0.6f);
            if (_kicksLanded > 0)
            {
                // One bad kick and the frame springs back square:
                // the whole sequence starts again from the first.
                _kicksLanded = 0;
                _ringRadius = 168f;
                _ringDir = -1f;
                GameState.Instance?.Toast(
                    "Missed! Start again from the first kick. You need three in a row.");
            }
            else
            {
                GameState.Instance?.Toast(_kickMisses == 1
                    ? "Missed. Kick when the white ring meets the gold ring."
                    : "Missed again. Wait for the gold ring.");
            }
        }
        QueueRedraw();
    }

    private async Task PlayGrateBeatAsync()
    {
        _stage = CrawlStage.Speaking;
        Dialogue.BeginInputBlock(this);
        try
        {
            // A grille that's already been kicked off its frame
            // once never asks the whole performance again: it hangs
            // by the thread she left it, and one shove remembers
            // the way down for both of them.
            if (_repeat)
            {
                await Say("I already broke this one. One push and it's open.");
                if (!StillHere())
                    return;
                AudioManager.Play(Sfx.VentKick, -5f, 0.9f);
                _grateShake = 0.35f;
                _kicksLanded = 3;
                _stage = CrawlStage.Kicking;
                _ = BreakGrateAsync();
                return;
            }

            await Say("Here's the end. But the lock is on the other side.");
            if (!StillHere())
                return;
            await Say("Then I'll have to kick it open. Sorry, Dad.");
            if (!StillHere())
                return;
            _stage = CrawlStage.Kicking;
            _kicksLanded = 0;
            _ringRadius = 168f;
            _ringDir = -1f;
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private async Task BreakGrateAsync()
    {
        if (_stage != CrawlStage.Kicking)
            return;
        _stage = CrawlStage.Leaving;
        AudioManager.Play(Sfx.VentBreak, -2f);
        AudioManager.Play(Sfx.DrawerOpen, -8f, 0.6f);
        Dialogue.BeginInputBlock(this);
        try
        {
            await Say(_repeat
                ? "Down again."
                : "It's open! It smells like stone and old apples. This is the basement.");
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        UpdateBeam(dt);

        bool hardBlocked = GetTree().Paused || Dialogue.IsInputBlocked ||
            (GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen());
        bool blocked = hardBlocked || Dialogue.IsShowing;
        bool crawlingish = _stage == CrawlStage.Crawling;
        _crawlMoving = crawlingish && !hardBlocked &&
            Input.IsPhysicalKeyPressed(Key.W);

        if (crawlingish && !hardBlocked)
        {
            if (_crawlMoving)
            {
                _elapsed += dt;
                Crawl(dt);
                _progress = Mathf.Clamp(_elapsed / _duration, 0f, 1f);

                // Silence the whole way down: nothing is said in
                // the duct at all. She speaks when she arrives.
                if (_progress >= 1f)
                {
                    _gratePromptTimer = 0.35f;
                    AudioManager.Play(Sfx.LockpickTick, -9f, 0.7f);
                    _ = PlayGrateBeatAsync();
                }
            }
            // Releasing W is a full stop: no elapsed drift, no scrape of
            // elbows. The next press goes on from the same movement.
        }
        else if (_stage == CrawlStage.AtGrate)
        {
            _gratePromptTimer -= dt;
        }
        else if (_stage == CrawlStage.Kicking && !blocked)
        {
            float speed = 105f + 38f * _kicksLanded;
            _ringRadius += _ringDir * speed * dt;
            if (_ringRadius >= 168f) { _ringRadius = 168f; _ringDir = -1f; }
            else if (_ringRadius <= 38f) { _ringRadius = 38f; _ringDir = 1f; }
            _gratePromptTimer -= dt;
        }
        else if (_stage == CrawlStage.Leaving && !Dialogue.IsShowing && !_left)
        {
            _fade = Mathf.Min(1f, _fade + dt * 1.15f);
            if (_fade >= 1f)
            {
                _left = true;
                GameState.Instance?.SetFlag("basement_entered");
                SceneManager.ChangeScene(BasementScenePath);
            }
        }
        _grateShake = Mathf.Max(0f, _grateShake - dt);

        UpdatePrompt(dt);
        QueueRedraw();
    }

    /// <summary>One reach after another. Each landing makes one short sound,
    /// so letting go and pressing again can never lay two over each other.</summary>
    private void Crawl(float dt)
    {
        const float kneesLand = HandLands + 0.5f;
        float before = _crawlCycle;
        _crawlCycle += dt * 0.85f;
        if (before < HandLands && _crawlCycle >= HandLands)
            AudioManager.PlayVaried(Sfx.VentCrawlA, -8f, 1f, 0.05f);
        else if (before < kneesLand && _crawlCycle >= kneesLand)
            AudioManager.PlayVaried(Sfx.VentCrawlB, -9f, 1f, 0.05f);
        _crawlCycle = Mathf.PosMod(_crawlCycle, 1f);
        if (!Settings.ReduceMotionOrDefault())
            _handCycle = _crawlCycle;
    }

    private void UpdateBeam(float dt)
    {
        Vector2 mouse = GetGlobalMousePosition();
        mouse = new Vector2(
            Mathf.Clamp(mouse.X, 0f, 1152f),
            Mathf.Clamp(mouse.Y, 0f, 648f));
        if (!_beamReady)
        {
            _beamPosition = mouse;
            _beamReady = true;
            return;
        }

        // Fast enough to read as Mara's hand on the handle, with just
        // enough travel that the beam sweeps instead of teleporting.
        float weight = 1f - Mathf.Exp(-20f * Mathf.Max(dt, 0f));
        _beamPosition = _beamPosition.Lerp(mouse, Mathf.Clamp(weight, 0f, 1f));
    }

    private void UpdatePrompt(float dt)
    {
        if (_promptLabel == null)
            return;

        string text = _stage == CrawlStage.Kicking
            ? "Space or Click: Kick When the White Ring Meets the Gold Ring"
            : _stage == CrawlStage.AtGrate
                ? "It's Locked From the Other Side"
                : "Hold W to Crawl  ·  Move the Mouse to Aim the Light";
        if (_promptLabel.Text != text)
            _promptLabel.Text = text;

        float target = _stage switch
        {
            CrawlStage.Crawling => _crawlMoving ? 0.38f : 0.95f,
            CrawlStage.AtGrate => _gratePromptTimer <= 0f ? 1f : 0f,
            CrawlStage.Kicking => _gratePromptTimer <= 0f ? 0.95f : 0f,
            _ => 0f,
        };
        if (GameUI.Instance?.IsHoldingSomething == true)
            target = 0f;
        float alpha = Mathf.MoveToward(_promptLabel.Modulate.A, target, dt * 2.4f);
        _promptLabel.Modulate = new Color(1, 1, 1, alpha);
    }

    private async Task Say(string line)
    {
        await Dialogue.ShowText(this, line, 5.5f, fontSize: 24);
    }

    private bool StillHere() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    public override void _Draw()
    {
        DrawCrawlView();
        DrawFarGrate();
        DrawLeftHand();
        DrawFlashlightDarkness();
        // The far grille is the whole point of the dark: an unlit
        // steel square seated in the duct's mouth from the very
        // first elbow, growing as she nears it. Outside the beam only a
        // faint shape of it shows.
        if (_background != null)
            DrawTextureRect(_grate, _grateRect, false, new Color(0.55f, 0.6f, 0.7f, 0.3f));
        if (_stage == CrawlStage.Kicking)
            DrawKickRing();
        if (_fade > 0f)
            DrawRect(new Rect2(0, 0, 1152, 648), new Color(0, 0, 0, _fade), true);
    }

    /// <summary>Where the painting currently sits on screen — one
    /// computation shared by the view and by the grille, so the
    /// drawn grille can be seated IN the painted duct mouth and
    /// ride the same zoom and sway instead of swimming near it.</summary>
    private void BackgroundTransform(out Vector2 position, out Vector2 drawnSize)
    {
        float eased = _progress * _progress * (3f - 2f * _progress);
        float zoom = Mathf.Lerp(1.14f, 2.68f, eased);
        Vector2 textureSize = _background.GetSize();
        float coverScale = Mathf.Max(1152f / textureSize.X, 648f / textureSize.Y);
        drawnSize = textureSize * coverScale * zoom;

        Vector2 sway = Vector2.Zero;
        if (!Settings.ReduceMotionOrDefault() && _crawlMoving)
        {
            sway = new Vector2(
                (float)System.Math.Sin(_elapsed * 0.72f) * 0.009f,
                (float)System.Math.Cos(_elapsed * 0.58f) * 0.007f) *
                (1f - _progress * 0.45f);
        }
        Vector2 focus = new(0.5f + sway.X, 0.5f + sway.Y);
        position = ScreenCenter - focus * drawnSize;
    }

    private void DrawCrawlView()
    {
        DrawRect(new Rect2(0, 0, 1152, 648), new Color(0.015f, 0.015f, 0.018f), true);
        if (_background == null)
            return;

        BackgroundTransform(out Vector2 position, out Vector2 drawnSize);
        DrawTextureRect(_background, new Rect2(position, drawnSize), false);
    }

    private readonly Texture2D _leftHand = GD.Load<Texture2D>("res://assets/images/hands/crawl.png");
    private const float HandLands = 0.4f; // the part of the cycle spent in the air
    private float _handCycle = 0.45f;
    private float _crawlCycle = 0.45f;

    /// <summary>Mara's free hand. It used to be painted into the duct, so
    /// it was left behind as she crawled. Now it travels with her: it
    /// reaches ahead, comes down, and the floor slides back under it.</summary>
    private void DrawLeftHand()
    {
        if (_leftHand == null || _stage == CrawlStage.Kicking || _stage == CrawlStage.Leaving)
            return;
        const float reach = HandLands;
        float forward = _handCycle < reach
            ? Mathf.SmoothStep(0f, 1f, _handCycle / reach)
            : 1f - Mathf.SmoothStep(0f, 1f, (_handCycle - reach) / (1f - reach));
        float lift = _handCycle < reach ? Mathf.Sin(_handCycle / reach * Mathf.Pi) : 0f;
        float size = Mathf.Lerp(404f, 364f, forward);
        var at = new Vector2(Mathf.Lerp(-34f, -6f, forward),
            Mathf.Lerp(742f, 662f, forward) - size + lift * -8f);
        if (lift <= 0.05f)
            DrawTextureRect(_leftHand, new Rect2(at + new Vector2(7f, 9f), new Vector2(size, size)), false,
                new Color(0f, 0f, 0f, 0.35f));
        DrawTextureRect(_leftHand, new Rect2(at.Round(), new Vector2(size, size)), false,
            new Color(0.82f, 0.84f, 0.9f));
    }

    private void DrawFlashlightDarkness()
    {
        Vector2 beam = _beamPosition;
        var gs = GameState.Instance;
        if (gs == null || !gs.HasFlag("item_flashlight") || !gs.FlashlightLightVisible ||
            (gs.HasFlag("house_flashlight_off") && !(gs.DevToolsEnabled && gs.DevFreeFlashlight)))
        {
            DrawRect(new Rect2(0, 0, 1152, 648), new Color(0.003f, 0.003f, 0.005f, BlackoutOverlay.NoLightDark), true);
            return;
        }
        float radius = gs.HasFlag("basement_battery_taken") ? 205f : 172f;
        if (gs.FlashlightBatteryLow)
            radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
        float falloffScale = 1f;
        if (gs != null && gs.DevToolsEnabled)
        {
            radius *= gs.DevFlashlightScale;
            falloffScale = gs.DevFlashlightScale;
        }
        BlackoutOverlay.DrawAroundBeam(this, new Vector2(1152f, 648f), beam, radius, 72f * falloffScale,
            new Color(0.003f, 0.003f, 0.005f), 0.6f);
    }

    // The duct's far opening in the painting, as fractions of its size, so
    // the grate stays seated in it at every zoom.
    private static readonly Vector2 OpeningMin = new(0.4484f, 0.4306f);
    private static readonly Vector2 OpeningMax = new(0.5538f, 0.5602f);
    private Rect2 _grateRect;
    private readonly Texture2D _grate = GD.Load<Texture2D>("res://assets/images/objects/vent_grate.png");

    private void DrawFarGrate()
    {
        if (_background == null)
            return;

        BackgroundTransform(out Vector2 bgPos, out Vector2 bgSize);
        Vector2 topLeft = bgPos + OpeningMin * bgSize;
        Vector2 bottomRight = bgPos + OpeningMax * bgSize;
        var rect = new Rect2(topLeft, bottomRight - topLeft);
        float scale = rect.Size.Y / 153f;

        // Every true kick bends it further off its frame.
        rect.Position += new Vector2(7f * _kicksLanded, 4f * _kicksLanded) * scale;
        if (_grateShake > 0.01f && !Settings.ReduceMotionOrDefault())
        {
            float s = 3.4f * (_grateShake / 0.35f);
            rect.Position += new Vector2(
                _rng.RandfRange(-s, s), _rng.RandfRange(-s * 0.6f, s * 0.6f));
        }
        if (_stage == CrawlStage.Leaving)
            rect.Position += new Vector2(28, 12);

        // Dark steel in a dark mouth, on the painting's own pixel grid so
        // it grows with the duct as she crawls.
        _grateRect = rect;
        DrawTextureRect(_grate, rect, false);
    }

    private void DrawKickRing()
    {
        // The closing ring and the gold it has to meet.
        Vector2 center = new(576, 324);
        DrawArc(center, TargetRadius, 0f, Mathf.Tau, 56,
            new Color(1f, 0.84f, 0.45f, 0.85f), 3f, true);
        DrawArc(center, _ringRadius, 0f, Mathf.Tau, 56,
            new Color(0.88f, 0.86f, 0.8f, 0.9f), 3f, true);
        for (int i = 0; i < 3; i++)
        {
            Vector2 pip = center + new Vector2((i - 1) * 26f, 176f);
            DrawCircle(pip, 6f, i < _kicksLanded
                ? new Color(1f, 0.84f, 0.45f, 0.98f)
                : new Color(0.9f, 0.84f, 0.68f, 0.3f));
        }
    }
}
