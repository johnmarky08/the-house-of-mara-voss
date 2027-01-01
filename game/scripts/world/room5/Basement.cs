using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Under the house — reached only by putting three rooms' practical
/// things together: her father's lockpicks from the hall drawer, his
/// flashlight from the kitchen cabinet, and the low vent between them.
/// Since the blackout it is also the way back to light: the breaker
/// box on the wall is the little heart her father always went down
/// to throw, and it wants setting the way he set it — by his rule.
///
/// This is not a seventh fragment room. It is the house's kept-under
/// place: a cold furnace, preserves, a crate of outgrown toys, a locked
/// trunk that yields to the harder lockpick sitting, and a little tool
/// cabinet whose iron key is hidden by the garden gate. The flashlight
/// follows the mouse directly, with no click or hold; outside its beam
/// the painting is genuinely hard
/// to read, and clicking at unseen darkness still counts as a loose
/// click against MEMORY. The cabinet keeps her father's hammer and
/// a twist of bridge nails — no use down here at all, and the only
/// thing that will do, later, where the empty road crosses water.
/// </summary>
public partial class Basement : MemoryRoomBase
{
    private const string Room5ScenePath = "res://scenes/world/room_5.tscn";
    private const string LockpickScenePath = "res://scenes/world/lockpick_puzzle.tscn";
    private const string BreakerScenePath = "res://scenes/world/breaker_box.tscn";
    private readonly Texture2D _breakerOn = GD.Load<Texture2D>("res://assets/images/objects/basement_breaker_on.png");
    private readonly Texture2D _breakerOff = GD.Load<Texture2D>("res://assets/images/objects/basement_breaker_off.png");
    private readonly Texture2D _cabinetClosed = GD.Load<Texture2D>("res://assets/images/objects/basement_cabinet_closed.png");
    private readonly Texture2D _trunkOpen = GD.Load<Texture2D>("res://assets/images/objects/basement_trunk_open.png");
    private readonly Texture2D _negativesTin = GD.Load<Texture2D>("res://assets/images/objects/basement_negatives_tin.png");
    private Rect2 BreakerRect => this.Area("BreakerBox", new Rect2(492, 84, 150, 108));

    private Vector2 _beamPosition = new(576, 324);
    private bool _beamReady;

    public Vector2 FlashlightBeamPosition => _beamPosition;
    public float FlashlightBeamRadius
    {
        get
        {
            var gs = GameState.Instance;
            float radius = gs?.HasFlag("basement_battery_taken") == true ? 208f : 158f;
            if (gs != null && gs.FlashlightBatteryLow)
                radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
            return gs?.DevToolsEnabled == true ? radius * gs.DevFlashlightScale : radius;
        }
    }

    protected override string RoomName => "Basement";
    protected override string BackgroundPath => "res://assets/images/rooms/basement.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        // Later entries win overlaps: the trunk therefore comes after
        // the toy crate it stands in front of, and the vent after the
        // furnace pipework beside it.
        yield return new Hotspot("Furnace", "The Furnace",
            new Rect2(32, 140, 278, 468), new Vector2(171, 374), Sfx.Examine, 0.62f);
        yield return new Hotspot("PreserveShelves", "Shelves of Jars",
            new Rect2(302, 198, 374, 284), new Vector2(489, 340), Sfx.PhotoPickup, 0.9f);
        yield return new Hotspot("PreserveShelves", "Shelves of Jars",
            new Rect2(935, 112, 214, 250), new Vector2(1042, 238), Sfx.PhotoPickup, 0.9f);
        yield return new Hotspot("ToyCrate", "The Toy Crate",
            new Rect2(745, 328, 198, 178), new Vector2(844, 418), Sfx.Examine, 0.86f);
        yield return new Hotspot("ToolCabinet", "The Tool Cabinet",
            new Rect2(699, 212, 126, 109), new Vector2(762, 266),
            Sfx.KeyType, 0.78f, PointerCursorPath, false);
        yield return new Hotspot("VentDuct", "The Vent",
            new Rect2(254, 96, 144, 70), new Vector2(326, 131),
            Sfx.Examine, 0.72f, PointerCursorPath, false);
        // The reason her father came down here in every blackout. It
        // was not in the painting either; drawn on the wall like the
        // cabinet, in chunky bands. Utility, not a required examine.
        yield return new Hotspot("BreakerBox", "The Breaker Box",
            BreakerRect, BreakerRect.GetCenter(),
            Sfx.KeyType, 0.6f, PointerCursorPath, false);
        yield return new Hotspot("LockedTrunk",
            GameState.Instance?.HasFlag("basement_trunk_open") == true ? "The Open Trunk" : "The Locked Trunk",
            new Rect2(882, 411, 254, 224), new Vector2(1008, 522),
            Sfx.DrawerClose, 0.78f, PointerCursorPath, false);
    }

    protected override void OnRoomReady()
    {
        var gs = GameState.Instance;
        if (gs != null && !gs.HasFlag("item_flashlight"))
        {
            _ = RefuseTheDarkAsync();
            return;
        }

        if (gs == null || !gs.HasFlag("house_flashlight_off") ||
            (gs.DevToolsEnabled && gs.DevFreeFlashlight))
            AudioManager.Play(Sfx.FlashlightClick, -7f);
        _ = PlayStoryLessonOnceAsync("story_lesson_basement",
            "The basement. Nobody ever took photos down here. This is where the family kept everything they didn't need.");
    }

    public override void _Process(double delta)
    {
        UpdateBeam((float)delta);
        base._Process(delta);
        // The mouse is Mara's hand on the flashlight. The room must
        // follow it every frame, with no button involved at all.
        QueueRedraw();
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

        float weight = 1f - Mathf.Exp(-20f * Mathf.Max(dt, 0f));
        _beamPosition = _beamPosition.Lerp(mouse, Mathf.Clamp(weight, 0f, 1f));
    }

    protected override async Task OnRequiredExaminesCompletedAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag("basement_seen"))
            return;

        AudioManager.Play(Sfx.RoomComplete, -8f, 0.9f);
        await SaySequence(
            "A furnace. Jars. Old toys, packed away. Nobody could throw any of it out.",
            "There's nothing scary down here. It's just full of things that were too sad to look at.");
        if (!GodotObject.IsInstanceValid(this))
            return;

        gs.SetFlag("basement_seen", save: false);
        gs.MarkRoomCompleted("Basement");
        gs.SaveGame("basement faced");
        gs.Toast("You have looked at everything down here. Some things are still locked.");
    }

    // She knows by touch where she came in, and nothing else.
    protected override bool FoundByTouch(Hotspot hotspot) => hotspot.Id == "VentDuct";

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        // Practical things stay practical even if a Memory Verb is armed.
        switch (hotspot.Id)
        {
            case "LockedTrunk":
                _ = UseTrunkAsync(hotspot);
                return;
            case "ToolCabinet":
                _ = UseToolCabinetAsync(hotspot);
                return;
            case "BreakerBox":
                _ = UseBreakerBoxAsync();
                return;
            case "VentDuct":
                _ = ClimbBackAsync();
                return;
        }

        var activeVerb = MemoryVerbSystem.Active;
        if (activeVerb != MemoryVerb.None)
        {
            _ = WrongVerbAsync(activeVerb);
            return;
        }

        switch (hotspot.Id)
        {
            case "Furnace":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "The furnace is cold. When I was little I thought it was a sleeping dragon.",
                    "There's only ash inside. Nobody has lit this in twelve years.",
                }, "Cold. The dragon is still asleep.");
                break;

            case "PreserveShelves":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "Rows of jars. Mum wrote every label: apples, plums, beans. She made too many every October.",
                    "This little one has no fruit in it. It's full of marbles. Ida must have put it there.",
                }, "Mum's jars.");
                break;

            case "ToyCrate":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "A box of old toys. Wooden animals, a broken kite, one tiny shoe.",
                    "They packed her things away so carefully. They didn't hide them. They just couldn't look at them.",
                }, "Ida's old toys.");
                break;
        }
    }

    private async Task RefuseTheDarkAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            // Let the room finish entering the tree first, like every other
            // entry line does: a node cannot be given children mid-_Ready.
            await WaitSeconds(0.35f);
            if (!GodotObject.IsInstanceValid(this))
                return;
            await Say("No. It's too dark. I need the flashlight first.");
            if (GodotObject.IsInstanceValid(this))
                SceneManager.ChangeScene(Room5ScenePath);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task UseTrunkAsync(Hotspot trunk)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs == null)
                return;

            if (gs.HasFlag("basement_negatives_taken"))
            {
                AudioManager.Play(Sfx.DrawerOpen, -8f, 0.82f);
                await Say("Just blankets now. I already took the photos.");
                return;
            }

            if (gs.HasFlag("basement_trunk_open"))
            {
                await TakeNegativesAsync(trunk);
                return;
            }

            AudioManager.Play(Sfx.DrawerClose, -6f, 0.78f);
            if (!gs.HasFlag("item_lockpick_set"))
            {
                await Say("It's locked. I need Dad's lockpicks.");
                return;
            }

            await Say("This lock is harder than the one on the vent. Let's try it.");
            if (!GodotObject.IsInstanceValid(this))
                return;

            gs.SetFlag("lockpick_target_trunk", save: false);
            gs.SetFlag("lockpick_origin_basement", save: false);
            gs.ClearFlag("lockpick_target_vent", save: false);
            gs.ClearFlag("lockpick_origin_room5", save: false);
            gs.SaveGame("lockpick trunk armed");
            SceneManager.ChangeScene(LockpickScenePath);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    private async Task TakeNegativesAsync(Hotspot trunk)
    {
        var gs = GameState.Instance;
        AudioManager.Play(Sfx.DrawerOpen, -6f, 0.86f);
        await SaySequence(
            "Blankets. And at the bottom, a flat tin. Mum wrote on it: \"Not printed.\"",
            "They're negatives. Old photos that were never printed. I hold one up to the light...",
            "It's Ida. She's looking right at me. In every single one, she's looking right at me.",
            "That's her face. I'd forgotten it. I won't forget it again.");
        if (!GodotObject.IsInstanceValid(this) || gs == null)
            return;

        AudioManager.Play(Sfx.PhotoPickup, -8f, 0.95f);
        gs.SetFlag("basement_negatives_taken", save: false);
        gs.UnlockClue("basement_negatives");
        gs.AddCorruption(-3);
        Hotspots.SpawnRipple(trunk.Center, new Color(1f, 0.88f, 0.58f));
        gs.Toast("You got the Old Negatives. They are in your bag (B). Memory up. You can hold them up to the light in your bag.");
        QueueRedraw();
    }

    private async Task UseToolCabinetAsync(Hotspot cabinet)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs == null)
                return;

            if (gs.HasFlag("item_hammer_nails") || gs.HasFlag("basement_battery_taken"))
            {
                AudioManager.Play(Sfx.DrawerOpen, -9f, 0.85f);
                await Say("Just the screwdrivers. I already took the hammer.");
                return;
            }

            if (!gs.HasFlag("item_iron_cellar_key"))
            {
                AudioManager.Play(Sfx.DrawerClose, -7f, 0.8f);
                await Say("Dad's tool cabinet. It's locked. He hid the key somewhere, probably outside.");
                return;
            }

            AudioManager.Play(Sfx.KeyType, -9f, 0.82f);
            await WaitSeconds(0.22f);
            AudioManager.Play(Sfx.DoorUnlock, -7f, 0.94f);
            AudioManager.Play(Sfx.DrawerOpen, -8f, 0.86f);

            // The cabinet opens for the iron key — but knowing where
            // in it the mending tools actually live is a different
            // kind of key, and it is printed on nothing. It sleeps
            // in the trunk's unprinted frames.
            if (!gs.HasFlag("negatives_developed"))
            {
                await SaySequence(
                    "The iron key works. Screwdrivers, some wire, some pencils. Everything is very tidy.",
                    "But there's no hammer. Dad had a hammer. Where did he keep it?",
                    "Maybe there's a photo of this room somewhere. Mum took photos of everything.");
                if (!GodotObject.IsInstanceValid(this))
                    return;
                return;
            }

            await SaySequence(
                "The iron key works. And this time I know where to look. In the photo, Dad was hanging his hammer on the inside of the door.",
                "There it is! The hammer, and some nails wrapped in paper. Thanks, Dad. Now I can fix the bridge.");
            if (!GodotObject.IsInstanceValid(this))
                return;

            AudioManager.Play(Sfx.HammerHit, -8f, 0.9f);
            gs.SetFlag("item_hammer_nails", save: false);
            gs.AddCorruption(-2);
            gs.SaveGame("hammer and nails taken");
            Hotspots.SpawnRipple(cabinet.Center, new Color(1f, 0.9f, 0.62f));
            gs.Toast("You got Dad's Hammer and Nails. They are in your bag (B). Memory up.");
            QueueRedraw();
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    /// <summary>The little heart. Up close it is its own scene: six
    /// small switches, his pencilled rule, and one big handle.</summary>
    private async Task UseBreakerBoxAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs == null)
                return;

            if (gs.HasFlag("backup_power_on"))
            {
                AudioManager.Play(Sfx.WordChime, -13f, 0.7f);
                await Say("It's humming. Three green lights. The power is back on.", 4.5f, 24);
                return;
            }

            AudioManager.Play(Sfx.DrawerOpen, -8f, 0.6f);
            await Say("There it is, the breaker box. Dad always came down here when the lights went out. Let's see what he wrote.", 5f, 24);
            if (!GodotObject.IsInstanceValid(this))
                return;
            SceneManager.ChangeScene(BreakerScenePath);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    private async Task ClimbBackAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.VentCrawl, -11f, 0.9f);
            await Say("Back up through the vent, to my room.");
            if (GodotObject.IsInstanceValid(this))
                SceneManager.ChangeScene(Room5ScenePath);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task WrongVerbAsync(MemoryVerb verb)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -10f, 0.88f);
            string line = verb switch
            {
                MemoryVerb.Echo => "Echo doesn't help down here. Just look around and click on things.",
                MemoryVerb.Anchor => "Anchor doesn't help down here. Just look around and click on things.",
                MemoryVerb.Trace => "Trace doesn't help down here. Just look around and click on things.",
                MemoryVerb.Release => "Release doesn't help down here. Just look around and click on things.",
                _ => "That doesn't help down here. Just look around and click on things.",
            };
            await Say(line, 4.5f, 23);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    // ------------------------------------------------------------ drawing

    protected override void DrawRoom()
    {
        DrawStateOverlays();
        DrawFlashlight();
    }

    private void DrawStateOverlays()
    {
        var gs = GameState.Instance;
        if (gs == null)
            return;

        DrawCabinetState(gs.HasFlag("item_hammer_nails") || gs.HasFlag("basement_battery_taken"));
        DrawBreakerBox(gs.HasFlag("backup_power_on"));
        if (gs.HasFlag("basement_trunk_open"))
            DrawOpenTrunk(gs.HasFlag("basement_negatives_taken"));
    }

    /// <summary>Not in the painting: a grey steel box on the pipe above the
    /// shelves. Dead, its three small lamps are dark and the handle is down;
    /// set right, three green eyes stay open down here.</summary>
    private void DrawBreakerBox(bool powerOn)
    {
        DrawTexture(powerOn ? _breakerOn : _breakerOff, BreakerRect.Position);
    }

    /// <summary>The painting shows the cabinet with one door ajar, which is
    /// how it looks once opened. Until then the closed doors cover it.</summary>
    private void DrawCabinetState(bool opened)
    {
        if (!opened)
            DrawTexture(_cabinetClosed, new Vector2(699, 212));
    }

    /// <summary>The painted trunk is shut and padlocked; this is the same
    /// trunk with its lid thrown back.</summary>
    private void DrawOpenTrunk(bool negativesTaken)
    {
        DrawTexture(_trunkOpen, new Vector2(882, 342));
        // The tin of negatives stays dark until the flashlight circle
        // reaches it; avoid a separate warm shine on the item itself.
        if (!negativesTaken)
            DrawTexture(_negativesTin, new Vector2(1005, 489));
    }

    private void DrawFlashlight()
    {
        var gs = GameState.Instance;
        if (gs == null || !gs.HasFlag("item_flashlight") || !gs.FlashlightLightVisible ||
            (gs.HasFlag("house_flashlight_off") && !(gs.DevToolsEnabled && gs.DevFreeFlashlight)))
        {
            DrawRect(new Rect2(0, 0, 1152, 648), new Color(0, 0, 0, BlackoutOverlay.NoLightDark), true);
            return;
        }

        Vector2 beam = _beamPosition;
        float radius = gs.HasFlag("basement_battery_taken") ? 208f : 158f;
        if (gs.FlashlightBatteryLow)
            radius *= Mathf.Lerp(0.72f, 1f, gs.FlashlightBatteryFraction / GameState.FlashlightLowThreshold);
        float falloffScale = 1f;
        if (gs.DevToolsEnabled)
        {
            radius *= gs.DevFlashlightScale;
            falloffScale = gs.DevFlashlightScale;
        }

        BlackoutOverlay.DrawAroundBeam(this, new Vector2(1152f, 648f), beam, radius, 72f * falloffScale,
            new Color(0.002f, 0.002f, 0.004f), 0.6f);
    }
}
