using Godot;

/// <summary>
/// The night the house went out of power, drawn over whichever memory
/// Mara is standing in.
///
/// GameUI builds this on canvas layer 1 — above the room paintings (0),
/// below the dialogue box (2) and every scrap of HUD (90) — so the
/// dark can swallow a whole room while dialogue, the Bag and the way
/// back stay readable, the way a voice stays findable in a blackout.
/// It only ever darkens the five remembered rooms themselves: close-ups
/// are lit by whatever she is holding to them, the Apartment's building
/// never lost power, and the duct and basement keep their own dark.
///
/// Without a flashlight the rooms are silhouettes. With her father's,
/// the beam follows the mouse — no click, no hold — in the same chunky
/// strip language as the basement's light. While the transient
/// "blackout_flickering" flag is up (a lamp dying, a migraine arriving)
/// the darkness judders instead of settling.
/// </summary>
public partial class BlackoutOverlay : Control
{
    /// <summary>The rooms that lose their light. Everything else either
    /// has its own darkness or was never wired into this house.</summary>
    private static readonly string[] DarkenableScenes =
    [
        "room_1.tscn", "room_2.tscn", "room_3.tscn", "room_4.tscn", "room_5.tscn",
        // The hallways between them lose their light too — the
        // flashlight trek is walked now, both ways: silhouettes
        // on the way to the kitchen, the beam on the way back.
        "journey_to_room_2.tscn", "journey_to_room_3.tscn", "journey_to_room_4.tscn",
    ];

    /// <summary>How dark it gets without the flashlight, everywhere in the
    /// game: night, but a night the player can still find a way through.</summary>
    public const float NoLightDark = 0.55f;

    private Vector2 _beamPosition = new(576, 324);
    private bool _beamReady;

    public Vector2 FlashlightBeamPosition => _beamPosition;
    public float FlashlightBeamRadius
    {
        get
        {
            var gs = GameState.Instance;
            float radius = gs?.HasFlag("basement_battery_taken") == true ? 198f : 152f;
            if (gs != null && gs.FlashlightBatteryLow)
                radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
            return gs?.DevToolsEnabled == true ? radius * gs.DevFlashlightScale : radius;
        }
    }
    private float _darkAlpha;
    private float _flickerLevel = 0.8f;
    private float _flickerTimer;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        Name = "BlackoutOverlay";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
        _rng.Randomize();
    }

    /// <summary>The size to darken. A full-rect Control under a
    /// CanvasLayer should resolve to the viewport on its own — but
    /// "should" is not a rendering strategy, so the viewport itself
    /// is the fallback and the truth.</summary>
    private Vector2 ViewSize => Size.X > 10f && Size.Y > 10f ? Size : GetViewportRect().Size;

    private static string CurrentSceneFile()
    {
        string path = SceneManager.CurrentScenePath ?? string.Empty;
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path.Substring(slash + 1) : path;
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Max((float)delta, 0f);
        var gs = GameState.Instance;
        bool inScope = gs != null &&
            System.Array.IndexOf(DarkenableScenes, CurrentSceneFile()) >= 0;
        bool flickering = inScope && gs.HasFlag("blackout_flickering");
        bool active = inScope && gs.HasFlag("blackout_active");

        if (flickering)
        {
            if (Settings.ReduceMotionOrDefault())
            {
                _flickerLevel = 0.72f;
            }
            else
            {
                _flickerTimer -= dt;
                if (_flickerTimer <= 0f)
                {
                    _flickerTimer = _rng.RandfRange(0.05f, 0.13f);
                    // A dying lamp mostly fails, and now and then almost
                    // catches — brief hopes included in the effect.
                    _flickerLevel = _rng.Randf() < 0.3f
                        ? _rng.RandfRange(0.08f, 0.35f)
                        : _rng.RandfRange(0.6f, 1f);
                }
            }
        }

        float target = flickering ? _flickerLevel : active ? 1f : 0f;
        float rate = flickering ? 22f : 1.5f;
        _darkAlpha = Mathf.MoveToward(_darkAlpha, target, rate * dt);

        // The beam is Mara's hand: it follows the mouse directly,
        // smoothed the same way the basement's light is.
        Vector2 view = ViewSize;
        Vector2 mouse = GetGlobalMousePosition();
        mouse = new Vector2(
            Mathf.Clamp(mouse.X, 0f, view.X),
            Mathf.Clamp(mouse.Y, 0f, view.Y));
        if (!_beamReady)
        {
            _beamPosition = mouse;
            _beamReady = true;
        }
        else
        {
            float weight = 1f - Mathf.Exp(-20f * dt);
            _beamPosition = _beamPosition.Lerp(mouse, Mathf.Clamp(weight, 0f, 1f));
        }

        Visible = _darkAlpha > 0.01f;
        if (Visible)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_darkAlpha <= 0.01f)
            return;

        var gs = GameState.Instance;
        bool flickering = gs?.HasFlag("blackout_flickering") ?? false;
        bool hasLight = gs != null && gs.HasFlag("item_flashlight") && gs.FlashlightLightVisible &&
            (!gs.HasFlag("house_flashlight_off") || (gs.DevToolsEnabled && gs.DevFreeFlashlight));

        if (flickering || !hasLight)
        {
            // Silhouettes only. She knows these rooms by heart; the
            // player has the cursor, the HUD, and the way back.
            DrawRect(new Rect2(Vector2.Zero, ViewSize),
                new Color(0.002f, 0.002f, 0.005f, (flickering ? 0.94f : NoLightDark) * _darkAlpha), true);
            return;
        }

        float radius = (gs?.HasFlag("basement_battery_taken") ?? false) ? 198f : 152f;
        if (gs != null && gs.FlashlightBatteryLow)
            radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
        float falloffScale = 1f;
        if (gs != null && gs.DevToolsEnabled)
        {
            radius *= gs.DevFlashlightScale;
            falloffScale = gs.DevFlashlightScale;
        }
        DrawAroundBeam(this, ViewSize, _beamPosition, radius, 118f * falloffScale,
            new Color(0.002f, 0.002f, 0.004f), 0.55f * _darkAlpha);
    }

    /// <summary>Everything outside the flashlight's circle goes dark, and the
    /// dark comes on step by step instead of at one hard edge. Shared by every
    /// dark place, so one flashlight feels like one flashlight.
    /// <paramref name="darkness"/> is how dark it is far from the light.</summary>
    public static void DrawAroundBeam(CanvasItem canvas, Vector2 view, Vector2 beam,
        float radius, float falloff, Color dark, float darkness)
    {
        var layer = new Color(dark.R, dark.G, dark.B, DarknessPerStep(darkness));
        for (int i = 0; i < BeamSteps; i++)
            DrawOutsideCircle(canvas, view, beam, BeamStepRadius(radius, falloff, i), layer);
    }

    public const int BeamSteps = 7;

    public static float DarknessPerStep(float darkness) =>
        1f - Mathf.Pow(1f - Mathf.Clamp(darkness, 0f, 0.99f), 1f / BeamSteps);

    public static float BeamStepRadius(float radius, float falloff, int step) =>
        radius - 10f + (falloff + 10f) * step / (BeamSteps - 1);

    // Rows on whole pixels that touch and never overlap: a row laid twice
    // shows as a thin dark line across the screen.
    private static void DrawOutsideCircle(CanvasItem canvas, Vector2 view, Vector2 center, float radius, Color dark)
    {
        const float row = 3f;
        float top = Mathf.Clamp(Mathf.Round((center.Y - radius) / row) * row, 0f, view.Y);
        float bottom = Mathf.Clamp(Mathf.Round((center.Y + radius) / row) * row, 0f, view.Y);
        if (top > 0f)
            canvas.DrawRect(new Rect2(0, 0, view.X, top), dark, true);
        if (bottom < view.Y)
            canvas.DrawRect(new Rect2(0, bottom, view.X, view.Y - bottom), dark, true);
        for (float y = top; y < bottom; y += row)
        {
            float height = Mathf.Min(row, bottom - y);
            float dy = y + height * 0.5f - center.Y;
            float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - dy * dy));
            float left = Mathf.Clamp(Mathf.Round((center.X - half) / row) * row, 0f, view.X);
            float right = Mathf.Clamp(Mathf.Round((center.X + half) / row) * row, 0f, view.X);
            if (left > 0f)
                canvas.DrawRect(new Rect2(0, y, left, height), dark, true);
            if (right < view.X)
                canvas.DrawRect(new Rect2(right, y, view.X - right, height), dark, true);
        }
    }
}
