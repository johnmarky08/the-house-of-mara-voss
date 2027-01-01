using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Room 5 — the room that will not stay one room.
///
/// Mara's present-day bedroom keeps sliding under the childhood house —
/// and it shows. Everything Mara inspects starts to shift in appearance,
/// sliding between its childhood and adult selves (double-exposed, torn,
/// tinted by two years at once). Everything except the bedside lamp, which
/// simply stays itself — and which will not be touched until everything
/// else has been. Reach for it early and Mara stops herself, out loud: the
/// sliding things first, all of them; that is apparently the rule. Only
/// once every shifting thing has been faced can she actually touch it —
/// and in the touching, she notices it herself, the way a person would:
/// "that lamp is the only thing in here that isn't weird." What to do
/// about a still thing stays the player's to put together. Anchoring it
/// settles every shifted object back into one year, holds the writing desk
/// still long enough to recover the unsent apology, and once the letters
/// are Mara's, the inside of the wardrobe — past the coats and the yellow
/// raincoat — stops being a wardrobe and becomes the garden, waiting to be
/// clicked through.
///
/// The room also keeps something practical. Her father's proper lockpick
/// set is earned earlier, in the hallway drawer's keeping; beneath the
/// apology letters here is either that same set (for a Mara who reached
/// this room before she ever saw inside the hall drawer, including older
/// saves) or the finer tension wrench that makes the set kinder in a
/// hard lock. Low in the wall beneath the writing desk is a latched
/// ventilation grille. Together with a light from Mara's present-day
/// apartment, they open a way under the house that the main remembering
/// never required her to find.
///
/// Then the house runs out of light. Once the letters are Mara's and
/// her father's tools are back in her hands, the room's one still
/// thing fails like everything else: the lamp flickers and dies, the
/// garden stops showing through the coats, and the old rooms stand
/// dark behind her. What follows is childhood procedure, remembered
/// with her whole body — the blackout games she and Ida played in
/// the pitch dark, her father's big torch from a kitchen cabinet
/// this house never showed her on the way in, and the one door in
/// the house she cannot picture at all: the basement's. The way
/// down she can find is the way the house breathes.
/// </summary>
public partial class Room5Final : MemoryRoomBase
{
    private const string AnchoredFlag = "room5_anchored_lamp";

    /// <summary>The room's colour with the power out: cold enough that
    /// even under the blackout overlay, this room reads as a place
    /// whose light has been taken, not a painting at dusk.</summary>
    private static readonly Color BlackoutTint = new(0.66f, 0.73f, 0.9f);
    private const string DrawerOpenedFlag = "room5_drawer_opened";
    private const string LampNoticeFlag = "story_monologue_room5_lamp_still";
    private const string LockpickScenePath = "res://scenes/world/lockpick_puzzle.tscn";
    private const string VentCrawlScenePath = "res://scenes/world/vent_crawl.tscn";
    private const string BasementScenePath = "res://scenes/world/basement.tscn";
    private Rect2 VentRect => this.Area("LowVent", new Rect2(798, 435, 78, 48));

    private Label _anchorLabel;
    private Label _gardenLabel;
    private Texture2D _gardenTexture;
    private readonly Texture2D _wardrobeCoats = GD.Load<Texture2D>("res://assets/images/objects/maras_wardrobe_coats.png");
    private readonly Texture2D _unlitRoom = GD.Load<Texture2D>("res://assets/images/rooms/maras_bedroom_unlit.png");
    private readonly Texture2D _ventOpen = GD.Load<Texture2D>("res://assets/images/objects/maras_vent_open.png");
    private Tween _wardrobeZoomTween;
    private Tween _wardrobeStepTween;

    /// <summary>Everything that starts sliding once inspected. The lamp is
    /// deliberately absent: it is the only thing in the room that does not
    /// change. Its stillness is the clue — pointed at, eventually, only by
    /// Mara noticing it herself.</summary>
    private static readonly string[] ShiftingIds =
    [
        "RainWindow", "Bed", "Desk", "RotaryPhone", "Wardrobe", "AlarmClock", "FloorPhotographs",
    ];

    /// <summary>Reached for too soon, the lamp is refused — by the room, by
    /// Mara; here the difference is academic. She says why out loud,
    /// plainly, the way a person talks herself out of a door she is not
    /// ready to open. Nothing is recorded, nothing frays: it is not time.</summary>
    private static readonly string[] LampRefusalLines =
    [
        "Not yet. I want to look at everything else first.",
        "No, not the lamp. The rest of the room first.",
        "The lamp is just on, like always. I'll look at the other things first.",
        "Not yet. The other things first.",
    ];

    /// <summary>The individual face-down photographs painted on the floor
    /// in front of the desk, in 1152×648 screen space. They are one logical
    /// examinable, but each painted photograph gets its own rect so hover,
    /// Tab rings and the double-exposed shift land on photographs rather
    /// than on one broad patch of empty floor.</summary>
    private static readonly Rect2[] FloorPhotographRects =
    [
        // The same six painted centres as before, with a modest pad on
        // every side. MemoryRoomBase now asks GameUI for the live rects
        // of its actual buttons instead of treating the whole lower
        // room as HUD, so each of these can be hovered and clicked on
        // its own; if one print is awkward, another will answer.
        new Rect2(732, 522, 64, 36),
        new Rect2(510, 555, 76, 46),
        new Rect2(795, 553, 82, 44),
        new Rect2(610, 576, 78, 50),
        new Rect2(696, 580, 82, 48),
        new Rect2(763, 618, 88, 30),
    ];

    private int _lampRefusalCount;
    private readonly RandomNumberGenerator _rng = new();

    /// <summary>Every thing in this room that slides has been faced at
    /// least once. Only then will the lamp let itself be touched.</summary>
    private bool AllShiftersTouched()
    {
        foreach (var id in ShiftingIds)
        {
            if (!WasExamined(id))
                return false;
        }
        return true;
    }

    /// <summary>The wardrobe's open interior in the Room 5 painting.</summary>
    private Rect2 WardrobePortalRect => this.Area("WardrobePortal", new Rect2(939, 102, 130, 404));

    protected override string RoomName => "Room5";

    /// <summary>The room may go sealed-quiet once she's done with
    /// it; its two thresholds never do. The wardrobe is a door to
    /// October and the low vent is the way under the house — both
    /// stay enterable on every single visit, which errands to the
    /// garden and the cellar rather depend on.</summary>
    protected override bool HotspotSealedException(Hotspot hotspot) =>
        hotspot != null && (hotspot.Id == "Wardrobe" || hotspot.Id == "LowVent");
    // Without a light she still knows where the dead lamp and the coats are,
    // and both tell her what to do next. The vent needs the flashlight.
    protected override bool FoundByTouch(Hotspot hotspot) =>
        hotspot.Id is "Lamp" or "Wardrobe" && GameState.Instance?.HasFlag("item_flashlight") != true;

    protected override string BackgroundPath => "res://assets/images/rooms/maras_bedroom.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        // Later entries win overlaps, so broad furniture comes before the
        // smaller objects sitting on or inside it.
        yield return new Hotspot("RainWindow", "Rainy Window",
            new Rect2(44, 10, 250, 392), new Vector2(169, 198), Sfx.Examine, 1.2f);
        yield return new Hotspot("Bed", "Bed",
            new Rect2(52, 298, 458, 344), new Vector2(276, 478), Sfx.Examine, 0.72f);
        yield return new Hotspot("Lamp", "Bedside Lamp",
            new Rect2(530, 282, 54, 102), new Vector2(557, 334), Sfx.WordChime, 1.08f);
        yield return new Hotspot("Desk", "Writing Desk",
            new Rect2(612, 340, 284, 192), new Vector2(754, 436), Sfx.PageTurn, 0.95f);
        yield return new Hotspot("DeskDrawerFinal", "Desk Drawer",
            new Rect2(790, 389, 94, 40), new Vector2(837, 409),
            Sfx.DrawerOpen, 1f, PointerCursorPath, false);
        yield return new Hotspot("RotaryPhone", "Telephone",
            new Rect2(813, 313, 84, 62), new Vector2(855, 344), Sfx.KeyType, 0.84f);
        yield return new Hotspot("Wardrobe", "Wardrobe",
            new Rect2(896, 74, 252, 472), new Vector2(1022, 310),
            Sfx.Examine, 0.82f, PointerCursorPath);
        yield return new Hotspot("AlarmClock", "Alarm Clock",
            new Rect2(576, 332, 36, 54), new Vector2(594, 359), Sfx.ClockTick, 1f);
        // Low in the wall beneath the desk drawer, stopping at the
        // floor line. It is yielded after the broad writing-desk hotspot
        // so the little grille wins their overlap; the painted wall
        // there gets a code-drawn vent in DrawRoom. Utility, not a
        // required examine.
        yield return new Hotspot("LowVent", "The Vent",
            VentRect, VentRect.GetCenter(), Sfx.Examine, 0.7f,
            PointerCursorPath, false);
        foreach (var photoRect in FloorPhotographRects)
        {
            yield return new Hotspot("FloorPhotographs", "Photographs on the Floor",
                photoRect, photoRect.GetCenter(), Sfx.PhotoPickup, 1f);
        }
    }

    protected override void OnRoomReady()
    {
        bool anchored = GameState.Instance?.HasFlag(AnchoredFlag) ?? false;
        _anchorLabel = CreateLabel(IsBlackoutOn() ? "The Lamp Is Off" : "The Lamp Stayed On",
            new Vector2(450, 194), 18,
            new Color(1f, 0.9f, 0.62f, 0.9f), new Vector2(215, 34));
        _anchorLabel.Visible = anchored;
        if (anchored)
            SetBackgroundTint(new Color(0.9f, 0.94f, 1f));
        if (IsBlackoutOn())
            SetBackgroundTint(BlackoutTint);

        // What waits inside the wardrobe once the letters are Mara's.
        _gardenTexture = GD.Load<Texture2D>("res://assets/images/rooms/garden.png");
        _gardenLabel = CreateLabel("The Garden, Through the Coats",
            new Vector2(640, 160), 18,
            new Color(1f, 0.9f, 0.62f, 0.92f), new Vector2(268, 34));
        _gardenLabel.Visible = (GameState.Instance?.IsShardRecovered(4) ?? false) && !IsBlackoutOn();

        var gs = GameState.Instance;
        if (gs == null || !gs.IsShardRecovered(4))
        {
            _ = PlayStoryLessonOnceAsync("story_lesson_room5_anchor_room",
                "This is Mara's room. But it is two rooms at once: her room as a child, and her room now. Everything keeps moving between them.");
        }

        // The blackout can already be due the moment Mara walks back in
        // (an older save that took the letters and the tools before the
        // house learned to go dark), and her errands resume where they
        // stopped: power to greet, or a vent still to notice by torchlight.
        if (gs != null)
        {
            MaybeBeginBlackout();
            if (gs.HasFlag("backup_power_on") && !gs.HasFlag("room5_power_restored_seen") &&
                gs.HasFlag("blackout_began"))
                _ = PowerRestoredBeatAsync();
            else if (IsBlackoutOn() && gs.HasFlag("item_flashlight") &&
                !gs.HasFlag("blackout_vent_noticed"))
                _ = AutoNoticeVentAsync();
        }
    }

    protected override async Task OnRequiredExaminesCompletedAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.IsShardRecovered(4) || gs.HasFlag(AnchoredFlag))
            return;

        await SayStoryLessonOnceAsync("story_monologue_room5_two_years",
            "When she was little, Mara slept here, and her little sister thought she could do anything. Now she can't sleep at all.",
            "Mara left Eldfen when she was twenty-two. She has a quiet life in the city. But every night she comes back here in her dreams, and she waits.");
        await SayStoryLessonOnceAsync("story_lesson_room5_all_faced",
            "You have seen everything in the room, and it is still moving. Something has to hold it still.");
    }

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        var gs = GameState.Instance;
        var activeVerb = MemoryVerbSystem.Active;

        // The lamp will not be touched — looked at closely or Anchored —
        // until everything that slides has been faced. The room has an
        // order, and the still thing comes last.
        if (hotspot.Id == "Lamp" && !(gs?.HasFlag(AnchoredFlag) ?? false) && !AllShiftersTouched())
        {
            _ = LampNotYetAsync(hotspot);
            return;
        }

        // In a blackout the still thing is only a dead thing. Handle it
        // before everything else so no verb goes looking for light here.
        if (hotspot.Id == "Lamp" && IsBlackoutOn())
        {
            _ = BlackoutLampAsync();
            return;
        }

        // The vent is a practical thing, not a memory to address with a
        // verb. Handle it before verb routing so it stays reachable even
        // if a way of remembering happens to be armed.
        if (hotspot.Id == "LowVent")
        {
            _ = UseVentAsync();
            return;
        }

        if (activeVerb == MemoryVerb.Anchor)
        {
            if (hotspot.Id == "Lamp")
                _ = AnchorLampAsync(hotspot);
            else
                _ = WrongAnchorAsync(hotspot);
            return;
        }

        if (activeVerb != MemoryVerb.None)
        {
            _ = WrongVerbAsync(activeVerb);
            return;
        }

        if (hotspot.Id == "DeskDrawerFinal")
        {
            _ = OpenDeskDrawerAsync(hotspot);
            return;
        }

        if (hotspot.Id == "Wardrobe" && gs != null && gs.IsShardRecovered(4))
        {
            // No light, no garden. The October behind the coats went out
            // with the rest of the house and will not be walked into blind.
            if (IsBlackoutOn())
                _ = BlackoutWardrobeAsync();
            else
                _ = ExitToGardenAsync();
            return;
        }

        // Once the room holds still in the present tense, the rain window
        // stops being a view and becomes a threshold: her own building,
        // her own window, the life that continued.
        if (hotspot.Id == "RainWindow" && gs != null && gs.HasFlag(AnchoredFlag)
            && WasExamined("RainWindow"))
        {
            _ = EnterApartmentAsync();
            return;
        }

        switch (hotspot.Id)
        {
            case "RainWindow":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "It's raining. And there's a city out there. There was never a city outside our house.",
                    "That's the view from my apartment. I haven't opened my curtains in months.",
                }, "The city is still there.");
                break;

            case "Bed":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "Someone slept on one side of the bed. The other side is perfectly neat.",
                    "It's my old bed, but the sheets are from my apartment.",
                }, "Nobody sleeps on the neat side.");
                break;

            case "Lamp":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "The lamp is warm. It's really warm. Someone left it on.",
                    "Mum always left a light on for whoever came home late. I still do that.",
                    "Wait. Everything else I touched in here started to move. The lamp didn't. It's the only thing that stays the same.",
                }, "The lamp is still on. It's the only thing in here that isn't moving.");
                break;

            case "Desk":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "Paper, envelopes, an old pen. I've started so many letters here.",
                    "\"I should have been there at four.\" They all start like that. I never know what to write next.",
                }, "I've been writing the same letter for twelve years.");
                break;

            case "RotaryPhone":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "The phone isn't even plugged in. But I still know the number of our old house.",
                    "Somebody should have called home by four. That somebody was me.",
                }, "No sound.");
                break;

            case "Wardrobe":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "My winter coats. And in the middle, a yellow raincoat. It's so small.",
                    "I hid it in here, where I wouldn't see it every day.",
                }, "The yellow coat isn't mine. It was Ida's.");
                break;

            case "AlarmClock":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "The clock stopped at four. Someone turned the alarm off.",
                    "At four o'clock she was still waiting for me. She still thought I would come.",
                }, "Four o'clock.");
                break;

            case "FloorPhotographs":
                _ = ExamineShiftingAsync(hotspot, new[]
                {
                    "Photos on the floor, all face down. There's something written on each one: kitchen, chairs, jars, hall, garden.",
                    "Those are all the rooms I've been in tonight.",
                }, "I don't want to turn them over.");
                break;
        }
    }

    private async Task AnchorLampAsync(Hotspot lamp)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            bool firstLook = RecordExamine(lamp);
            var gs = GameState.Instance;
            AudioManager.Play(Sfx.WordChime, -6f, 1.12f);

            if (gs != null && gs.HasFlag(AnchoredFlag))
            {
                MemoryVerbSystem.ConsumeActive(MemoryVerb.Anchor);
                await Say("The lamp is holding the room still.");
                return;
            }

            gs?.SetFlag(AnchoredFlag);
            MemoryVerbSystem.ConsumeActive(MemoryVerb.Anchor);
            AudioManager.Play(Sfx.Reveal, -5f, 0.94f);
            Hotspots.SpawnRipple(lamp.Center, new Color(1f, 0.88f, 0.55f));
            SetBackgroundTint(new Color(0.9f, 0.94f, 1f));
            if (_anchorLabel != null)
                _anchorLabel.Visible = true;
            QueueRedraw();

            if (firstLook)
            {
                var lines = new List<string>
                {
                    "The lamp is warm. It's really warm. Someone left it on.",
                };
                // If she never examined it first, the noticing still happens
                // — here, in the touching, the way the room insisted.
                if (gs != null && !gs.HasFlag(LampNoticeFlag))
                {
                    gs.SetFlag(LampNoticeFlag);
                    lines.Add("Everything else in here moves. The lamp never does.");
                }
                lines.Add("I hold on to the lamp. The light Mum left on for whoever came home late. The walls stop moving. The bed stops moving. It's just my room.");
                lines.Add("It worked. One true thing, and everything else holds still around it.");
                await SaySequence(lines.ToArray());
            }
            else
            {
                await SaySequence(
                    "I hold on to the lamp. It's the one thing that never changed.",
                    "The room is still. Now I can open the desk drawer.");
            }

            await Say("Now that the room is still, I can see my real apartment through the window.");
        }
        finally
        {
            Busy = false;
            QueueRedraw();
        }
    }

    private async Task WrongAnchorAsync(Hotspot hotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -8f, 0.88f);
            string line = hotspot.Id switch
            {
                "RainWindow" => "Not the window. The view keeps changing.",
                "Bed" => "Not the bed. It keeps changing size.",
                "Desk" or "DeskDrawerFinal" => "Not the desk. It keeps changing.",
                "RotaryPhone" => "Not the phone. It keeps moving.",
                "Wardrobe" => "Not the wardrobe. It keeps changing.",
                "AlarmClock" => "Not the clock. It keeps moving.",
                "FloorPhotographs" => "Not the photographs. They keep changing.",
                _ => "Not that. It keeps moving.",
            };
            await Say(line, 4f, 23);
        }
        finally
        {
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
            AudioManager.Play(Sfx.Denied, -9f, 0.95f);
            string line = verb switch
            {
                MemoryVerb.Echo => "Echo doesn't help here. I need something to hold the room still. Anchor (G).",
                MemoryVerb.Trace => "Trace doesn't help here. I need something to hold the room still. Anchor (G).",
                MemoryVerb.Release => "Release doesn't help here. I need something to hold the room still. Anchor (G).",
                _ => "That doesn't help here. I need something to hold the room still. Anchor (G).",
            };
            await Say(line, 4f, 23);
        }
        finally
        {
            Busy = false;
        }
    }

    private async Task OpenDeskDrawerAsync(Hotspot drawer)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs != null && gs.IsShardRecovered(4))
            {
                AudioManager.Play(Sfx.DrawerOpen, -7f);
                await Say("The drawer is empty now.");
                // Saves that took the letters before the picks existed can
                // still find what lay underneath them.
                await TakeLockpicksAsync(drawer, foundUnderLetters: false);
                MaybeBeginBlackout();
                return;
            }

            if (!AllRequiredExamined())
            {
                AudioManager.Play(Sfx.Denied, -7f);
                await Say("The drawer won't open. It keeps moving.");
                return;
            }

            if (gs == null || !gs.HasFlag(AnchoredFlag))
            {
                AudioManager.Play(Sfx.DrawerClose, -7f);
                await SaySequence(
                    "For a second it's my old school desk, with pencils and crayons inside.",
                    "Then it's my desk from now, and it's shut. I have to make the room hold still first.");
                return;
            }

            AudioManager.Play(Sfx.DrawerOpen, -5f);
            bool first = gs.CollectShard(4);
            gs.SetFlag(DrawerOpenedFlag);
            gs.MarkRoomCompleted("Room5");
            Hotspots.SpawnRipple(drawer.Center, new Color(1f, 0.88f, 0.55f));

            // The letters are Mara's — and across the room, past the coats
            // and the yellow raincoat, the wardrobe's inside is a garden now.
            if (first)
            {
                if (_gardenLabel != null)
                    _gardenLabel.Visible = true;
                var wardrobe = GetHotspot("Wardrobe");
                if (wardrobe != null)
                    Hotspots.SpawnRipple(wardrobe.Center, new Color(1f, 0.88f, 0.55f));
                AudioManager.Play(Sfx.DoorOpen, -13f, 0.7f);
                QueueRedraw();
            }

            if (first)
            {
                await SaySequence(
                    "Twelve envelopes. One for every October since Ida died. I never put an address on any of them.",
                    "\"I should have been there at four. I was having a good time. I thought there was still time. I chose to stay.\"",
                    "The last one isn't finished. I never knew how to end it.",
                    "It wasn't just one minute. I stayed, so she waited. She waited, so she got tired. She got tired, so she walked. One thing led to the next.",
                    "If I follow those steps, I can see what really happened. Trace. That's what I'll call it.");
                await TakeLockpicksAsync(drawer, foundUnderLetters: true);
                // Letters in one hand, her father's tools in the other.
                // The house chooses this exact moment to lose its light.
                MaybeBeginBlackout();
            }
            else
            {
                await Say("The letters are in my bag now. It's just an empty drawer.");
            }
        }
        finally
        {
            Busy = false;
            QueueRedraw();
        }
    }

    /// <summary>The practical thing under the apology. The main road now
    /// earns Father's oilcloth roll in Room 4's hall drawer, so this desk
    /// has two honest jobs: it is still the fallback grant for a save (old
    /// or new) that somehow reached the letters without the set, and for
    /// everyone who already carries the set it holds the one tool the
    /// roll was missing — a finer tension wrench for Mara's hands.</summary>
    private async Task TakeLockpicksAsync(Hotspot drawer, bool foundUnderLetters)
    {
        var gs = GameState.Instance;
        if (gs == null)
            return;

        bool needsSet = !gs.HasFlag("item_lockpick_set");
        bool needsFineWrench = !needsSet && !gs.HasFlag("item_fine_tension_wrench");
        if (!needsSet && !needsFineWrench)
            return;

        AudioManager.Play(Sfx.PhotoPickup, -9f, 0.92f);
        AudioManager.Play(Sfx.KeyType, -13f, 1.25f);
        if (needsSet)
        {
            if (foundUnderLetters)
            {
                await SaySequence(
                    "Under the last envelope there's something rolled up in cloth. Dad wrote on it: \"Mara, do not lose these.\"",
                    "His lockpicks! I used to hold the lamp while he opened doors for our neighbours.");
            }
            else
            {
                await SaySequence(
                    "There's something else at the back of the drawer, rolled up in cloth.",
                    "Dad's lockpicks! I used to hold the lamp for him. I remember what every one of them does.");
            }
            if (!GodotObject.IsInstanceValid(this))
                return;

            gs.SetFlag("item_lockpick_set", save: false);
            gs.UnlockClue("father_lockpicks");
            Hotspots.SpawnRipple(drawer.Center, new Color(1f, 0.85f, 0.5f));
            gs.Toast("You got Dad's Lockpicks. They are in your bag (B). Your Journal (J) tells you how to use them.");
            return;
        }

        if (foundUnderLetters)
        {
            await SaySequence(
                "There's something under the last envelope, wrapped in tissue. A thin piece of steel. Dad wrote on it: \"For Mara's hands.\"",
                "It's a little wrench for picking locks. He made it just for me. It should make the locks easier.");
        }
        else
        {
            await SaySequence(
                "There's something else at the back of the drawer, wrapped in tissue. A thin piece of steel.",
                "\"For Mara's hands.\" It's a little wrench for picking locks. Dad made it for me.");
        }
        if (!GodotObject.IsInstanceValid(this))
            return;

        gs.SetFlag("item_fine_tension_wrench", save: false);
        gs.UnlockClue("fine_tension_wrench");
        Hotspots.SpawnRipple(drawer.Center, new Color(1f, 0.85f, 0.5f));
        gs.Toast("You got the Fine Wrench. It is with Dad's lockpicks. Every lock is a little easier now.");
    }

    /// <summary>The low vent: a latched grille, a proper tool earned in
    /// another room, and a dark that also wants the apartment's
    /// flashlight.</summary>
    private async Task UseVentAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs == null)
                return;

            bool firstFound = gs.SetFlag("room5_vent_found", save: false);
            if (firstFound)
                gs.UnlockClue("under_house_vent");

            if (!gs.HasFlag(AnchoredFlag))
            {
                AudioManager.Play(Sfx.Denied, -10f, 0.72f);
                await Say(firstFound
                    ? "There's a vent in the wall, under the desk. Cold air is coming out of it."
                    : "I can't do anything with it while the room keeps moving.", 4.5f, 24);
                return;
            }

            // During the blackout, the vent is found twice: once by a
            // hand that cannot see it, and once by torchlight, properly.
            // Only the second finding becomes a way down.
            if (IsBlackoutOn() && !gs.HasFlag("blackout_vent_noticed"))
            {
                if (!gs.HasFlag("item_flashlight"))
                {
                    AudioManager.Play(Sfx.Denied, -10f, 0.7f);
                    await Say("I can feel the vent, but I can't see the lock. I need a light first. Dad's flashlight is in the kitchen cabinet.", 4.5f, 24);
                }
                else
                {
                    await NoticeVentBeatAsync();
                }
                return;
            }

            if (gs.HasFlag("room5_vent_open"))
            {
                if (!gs.HasFlag("item_flashlight"))
                {
                    AudioManager.Play(Sfx.Denied, -9f, 0.8f);
                    await Say("It's too dark in there. I need Dad's flashlight from the kitchen cabinet first.", 5f, 24);
                    return;
                }

                AudioManager.Play(Sfx.FlashlightClick, -6f);
                // The duct only needs crawling once. After that the
                // house keeps the way worn: in, down, out — the
                // cellar receives her without the whole journey.
                if (gs.HasFlag("basement_entered"))
                {
                    await Say("The vent again. Down I go.", 4f, 24);
                    if (GodotObject.IsInstanceValid(this))
                        SceneManager.ChangeScene(BasementScenePath);
                    return;
                }
                await Say("Flashlight on. Here we go. It's going to be tight.", 4.5f, 24);
                if (GodotObject.IsInstanceValid(this))
                    SceneManager.ChangeScene(VentCrawlScenePath);
                return;
            }

            if (!gs.HasFlag("item_lockpick_set"))
            {
                AudioManager.Play(Sfx.DrawerClose, -7f, 0.65f);
                await SaySequence(
                    "A vent, low in the wall. It has a small lock on it.",
                    "Dad put these in. I need his lockpicks to open it.");
                return;
            }

            await Say("Dad put this lock in, and I have his lockpicks. Let's see if I remember how.", 4.5f, 24);
            if (!GodotObject.IsInstanceValid(this))
                return;
            gs.SetFlag("lockpick_target_vent", save: false);
            gs.SetFlag("lockpick_origin_room5", save: false);
            gs.ClearFlag("lockpick_target_trunk", save: false);
            gs.ClearFlag("lockpick_origin_basement", save: false);
            gs.SaveGame("lockpick vent armed");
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

    // ----------------------------------------------------------------
    // The blackout. Letters read, her father's tools in hand — and the
    // house loses its light the way it used to when weather got into
    // the wires. Everything after is childhood procedure.
    // ----------------------------------------------------------------

    private static bool IsBlackoutOn() =>
        GameState.Instance?.HasFlag("blackout_active") ?? false;

    /// <summary>The letters and the tools are both hers, so the house owes
    /// her its blackout. "active", not "began": a run left during the lamp's
    /// last flicker has begun one that never arrived. A Mara who slipped out
    /// to the garden before the lights could go still owes it on return,
    /// because the flashlight and the hammer are only reachable through it.</summary>
    private static bool BlackoutIsDue()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag("blackout_active") || gs.HasFlag("backup_power_on"))
            return false;
        if (!gs.IsShardRecovered(4) || !gs.HasFlag("item_lockpick_set"))
            return false;
        return !gs.IsShardRecovered(5) || !(gs.HasFlag("item_flashlight") ||
            gs.HasFlag("item_hammer_nails") || gs.HasFlag("bridge_fixed"));
    }

    private void MaybeBeginBlackout()
    {
        if (BlackoutIsDue())
            _ = BeginBlackoutAsync();
    }

    private async Task WaitForHandsFreeAsync()
    {
        // Hands free means *free*: no dialogue, and nothing still
        // rising in her palm on its way into the bag. The lamp's
        // dying is a thing to be watched with both eyes, not read
        // about afterwards over a held keepsake.
        while ((Busy || Dialogue.IsShowing ||
                (GameUI.Instance?.IsHeldMomentPending() ?? false)) &&
            GodotObject.IsInstanceValid(this) && IsInsideTree())
            await WaitSeconds(0.25f);
    }

    private bool _blackoutBeginning;

    private async Task BeginBlackoutAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || _blackoutBeginning || gs.HasFlag("blackout_active"))
            return;
        _blackoutBeginning = true;

        await WaitForHandsFreeAsync();
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;

        Busy = true;
        try
        {
            // The lamp does not simply go out. Nothing she loves ever
            // simply went out: it argues first.
            gs.SetFlag("blackout_began", save: false);
            gs.SetFlag("blackout_flickering", save: false);
            for (int i = 0; i < 5; i++)
            {
                AudioManager.Play(Sfx.UiHover, -16f, 1.7f);
                await WaitSeconds(_rng.RandfRange(0.09f, 0.30f));
                if (!GodotObject.IsInstanceValid(this))
                    return;
            }
            AudioManager.Play(Sfx.LockOpen, -11f, 0.42f);
            gs.ClearFlag("blackout_flickering", save: false);
            gs.SetFlag("blackout_active", save: false);
            // Set with the dark itself, not after her speech: the kitchen
            // cabinet hangs on it, and a run left mid-speech never came
            // back to say the rest, which made the flashlight unreachable.
            gs.SetFlag("blackout_remembered_cabinet", save: false);
            SetBackgroundTint(BlackoutTint);
            AudioManager.Instance?.PlayCutsceneAmbience(
                AudioManager.AmbienceRoomToneLoopPath, -22f);
            if (_gardenLabel != null)
                _gardenLabel.Visible = false;
            if (_anchorLabel != null)
                _anchorLabel.Text = "The Lamp Is Off";
            QueueRedraw();

            await WaitSeconds(0.5f);
            if (!GodotObject.IsInstanceValid(this))
                return;

            await SaySequence(
                "Ah! What happened? The lamp went out!",
                "It's a blackout. The whole house is dark.",
                "Okay. Breathe, Mara. It's just the dark. I've been in this house in the dark a hundred times.",
                "The garden is gone from the wardrobe too. It's just coats again.",
                "Ida and I loved blackouts. We used to sneak around and scare each other. The first one to scream lost.",
                "Then Dad would come with the big flashlight from the kitchen cabinet. \"All right, you two. Ghosts go to bed.\"",
                "The kitchen cabinet. That's where the flashlight is.");
            if (!GodotObject.IsInstanceValid(this))
                return;

            gs.UnlockClue("blackout_games");
            gs.Toast("The lights are out! Get Dad's flashlight from the kitchen cabinet. Press Q (bottom left) to go back through the rooms.");
            gs.SaveGame("blackout began");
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

    private async Task BlackoutLampAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -11f, 0.7f);
            await SaySequence(
                "The lamp is off. It's still warm.",
                "It's not the bulb. The whole house has no power. I need a flashlight.");
            GameState.Instance?.Toast("Dad's flashlight. It's in the kitchen cabinet.");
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

    private async Task BlackoutWardrobeAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Examine, -9f, 0.75f);
            await SaySequence(
                "Just coats. The garden was right behind them.",
                "I think the garden is still there. It just needs the light. When the power went out, Dad always turned it back on in the basement.");
            GameState.Instance?.Toast("I have to turn the power back on. The breaker box is in the basement.");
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

    private async Task AutoNoticeVentAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag("blackout_vent_noticed"))
            return;
        await WaitForHandsFreeAsync();
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree() || !IsBlackoutOn())
            return;
        if (gs.HasFlag("blackout_vent_noticed") || !gs.HasFlag("item_flashlight"))
            return;

        Busy = true;
        try
        {
            await NoticeVentBeatAsync();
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

    /// <summary>Torchlight back in the room — and the one door Mara
    /// cannot picture. The migraine is the memory refusing; the vent
    /// is the house offering its other mouth. Caller owns Busy.</summary>
    private async Task NoticeVentBeatAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag("blackout_vent_noticed"))
            return;

        AudioManager.Play(Sfx.FlashlightClick, -7f);
        await SaySequence(
            "I can see! Dad's flashlight still works. Of course it does.",
            "Now the basement. Dad always went down there to turn the power back on. The basement door is... it's...");
        if (!GodotObject.IsInstanceValid(this))
            return;

        AudioManager.Play(Sfx.ScreenCrack2, -11f, 0.8f);
        await SaySequence(
            "Ow! My head. I know we have a basement, but I can't remember where the door is. Why can't I remember?",
            "Okay. Slow down. Look around. Wait, there's cold air coming from somewhere. There, under the desk. A vent.",
            "All the vents in this house go down to the basement. I don't need the door. I can crawl.");
        if (!GodotObject.IsInstanceValid(this))
            return;

        gs.SetFlag("blackout_vent_noticed", save: false);
        gs.UnlockClue("vent_route");
        gs.Toast("Click the vent under the desk to pick its lock.");
        gs.SaveGame("vent noticed in blackout");
        Hotspots.SpawnRipple(VentRect.GetCenter(), new Color(1f, 0.85f, 0.5f));
    }

    private async Task PowerRestoredBeatAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag("room5_power_restored_seen"))
            return;
        await WaitForHandsFreeAsync();
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;
        if (gs.HasFlag("room5_power_restored_seen"))
            return;

        Busy = true;
        try
        {
            gs.SetFlag("room5_power_restored_seen", save: false);
            AudioManager.Play(Sfx.WordChime, -11f, 0.95f);
            SetBackgroundTint(gs.HasFlag(AnchoredFlag) ? new Color(0.9f, 0.94f, 1f) : Colors.White);
            if (_anchorLabel != null)
                _anchorLabel.Text = "The Lamp Stayed On";
            await SaySequence(
                "The lamp is back on! It worked.",
                "And there's light behind the coats again. The garden is back.");
            gs.SaveGame("room5 power restored greeted");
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

    private async Task EnterApartmentAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Reveal, -9f, 0.85f);
            await SaySequence(
                "I can see it through the rain. My building. My window. That's where I really live.",
                "I step closer. For a moment, I'm not in the house at all.");
            SceneManager.ChangeScene("res://scenes/world/apartment_now.tscn");
        }
        finally
        {
            Busy = false;
        }
    }

    private async Task ExitToGardenAsync()
    {
        // Between the drawer giving up its letters and the lamp's first
        // flicker the wardrobe still looks open. It is not: the dark is next.
        if (BlackoutIsDue())
        {
            MaybeBeginBlackout();
            return;
        }
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.DoorOpen, -6f);
            await SaySequence(
                "There's no back in this wardrobe. There's only sunlight, and it smells like apples and wet leaves.",
                "Ida's yellow raincoat moves a little in the wind. That's the garden. I haven't been there in twelve years.");
            if (!GodotObject.IsInstanceValid(this))
                return;
            await ZoomIntoWardrobeAsync();
            if (!GodotObject.IsInstanceValid(this))
                return;
            SceneManager.ChangeScene("res://scenes/world/room_6.tscn");
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>The HUD's "Leave for the last afternoon" lands here.
    /// The button may name the intention from the moment the room's
    /// fragment is hers — but the road itself is and stays the
    /// wardrobe. In the blackout the coats refuse her in her own
    /// words; with the light back, October takes her the authored
    /// way, walked, not teleported.</summary>
    public void LeaveForAfternoon()
    {
        if (Busy)
            return;
        var gs = GameState.Instance;
        if (gs == null || !gs.IsShardRecovered(4))
            return;
        if (IsBlackoutOn() && !gs.HasFlag("backup_power_on"))
        {
            var wardrobe = GetHotspot("Wardrobe");
            if (wardrobe != null)
                _ = BlackoutWardrobeAsync();
            return;
        }
        _ = ExitToGardenAsync();
    }

    /// <summary>Do not cut from the wardrobe's mouth to the garden. Mara
    /// crosses her own floor and goes through it: the whole authored room
    /// (painting, portal, coats and labels together) leans toward the open
    /// wardrobe until October fills the doorway, and only then does Room 6
    /// take over.</summary>
    private async Task ZoomIntoWardrobeAsync()
    {
        Vector2 screenCenter = new(576f, 324f);
        Vector2 focus = WardrobePortalRect.GetCenter();
        Position = Vector2.Zero;
        Scale = Vector2.One;

        if (Settings.ReduceMotionOrDefault())
        {
            const float gentleScale = 1.25f;
            Scale = Vector2.One * gentleScale;
            Position = screenCenter - focus * gentleScale;
            QueueRedraw();
            await WaitSeconds(0.35f);
            return;
        }

        _wardrobeZoomTween?.Kill();
        _wardrobeStepTween?.Kill();

        // Three soft steps from the rug toward the boards while the room
        // moves; the garden itself takes over the soundscape on arrival.
        AudioManager.PlayVaried(Sfx.FootstepCarpetA, -11.5f, 0.95f, 0.03f);
        _wardrobeStepTween = CreateTween();
        _wardrobeStepTween.TweenInterval(0.62f);
        _wardrobeStepTween.TweenCallback(Callable.From(
            () => AudioManager.PlayVaried(Sfx.FootstepCarpetB, -11f, 1f, 0.03f)));
        _wardrobeStepTween.TweenInterval(0.62f);
        _wardrobeStepTween.TweenCallback(Callable.From(
            () => AudioManager.PlayVaried(Sfx.FootstepCarpetA, -10.5f, 1.05f, 0.03f)));
        _wardrobeStepTween.TweenInterval(0.62f);
        _wardrobeStepTween.TweenCallback(Callable.From(
            () => AudioManager.PlayVaried(Sfx.FootstepCarpetB, -10f, 1.08f, 0.03f)));

        const float finalScale = 4.6f;
        Vector2 finalPosition = screenCenter - focus * finalScale;
        _wardrobeZoomTween = CreateTween();
        _wardrobeZoomTween.SetParallel(true);
        _wardrobeZoomTween.TweenProperty(this, "scale", Vector2.One * finalScale, 2.45f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        _wardrobeZoomTween.TweenProperty(this, "position", finalPosition, 2.45f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        await ToSignal(_wardrobeZoomTween, Tween.SignalName.Finished);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        var gs = GameState.Instance;
        if (gs == null)
            return;

        if (_gardenLabel != null && gs.IsShardRecovered(4) && !_gardenLabel.Visible && !IsBlackoutOn())
            _gardenLabel.Visible = true;

        if (Settings.ReduceMotionOrDefault())
            return;

        // The sliding and the garden light are alive; keep redrawing while
        // either is on screen.
        if (gs.IsShardRecovered(4))
        {
            QueueRedraw();
            return;
        }
        if (!gs.HasFlag(AnchoredFlag))
        {
            foreach (var id in ShiftingIds)
            {
                if (WasExamined(id))
                {
                    QueueRedraw();
                    return;
                }
            }
        }
    }

    /// <summary>Ordinary examine, plus the room's answer: whatever Mara has
    /// just inspected starts sliding between years — except the lamp.</summary>
    private async Task ExamineShiftingAsync(Hotspot hotspot, string[] firstLines, string repeatLine)
    {
        bool wasExamined = WasExamined(hotspot.Id);
        await ExamineObjectAsync(hotspot, firstLines, repeatLine);
        if (!GodotObject.IsInstanceValid(this) || wasExamined)
            return;

        var gs = GameState.Instance;
        if (hotspot.Id != "Lamp" && gs != null && !gs.HasFlag(AnchoredFlag))
        {
            AudioManager.Play(Sfx.CorruptionGlitch, -9f, 0.85f);
            // The photographs are one memory scattered across several
            // painted pieces; when they begin to slide, every piece answers.
            var shiftingHotspots = GetHotspots(hotspot.Id);
            if (shiftingHotspots.Count == 0)
                shiftingHotspots.Add(hotspot);
            foreach (var shiftingHotspot in shiftingHotspots)
                Hotspots.SpawnRipple(shiftingHotspot.Center, new Color(0.65f, 0.8f, 1f));
            QueueRedraw();
        }

        if (hotspot.Id == "Lamp")
        {
            // The noticing lives in the lamp's own first lines now; this
            // only remembers that she has said it.
            gs?.SetFlag(LampNoticeFlag);
        }
    }

    /// <summary>The lamp, reached for before its time. Mara stops her own
    /// hand and says so; the room keeps its order.</summary>
    private async Task LampNotYetAsync(Hotspot lamp)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -10f, 0.94f);
            Hotspots.SpawnRipple(lamp.Center, new Color(0.75f, 0.72f, 0.68f));
            string line = LampRefusalLines[_lampRefusalCount % LampRefusalLines.Length];
            _lampRefusalCount++;
            await Say(line, 4.5f, 24);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private Rect2 SourceRectFor(Rect2 screenRect, Texture2D texture)
    {
        Vector2 scale = texture.GetSize() / new Vector2(1152f, 648f);
        return new Rect2(screenRect.Position * scale, screenRect.Size * scale);
    }

    /// <summary>One inspected thing, unable to stay one thing: its piece of
    /// the painting redrawn double-exposed — a warm childhood copy and a
    /// cold adult copy sliding against each other, the middle band torn.
    /// Small kept objects (the phone, the clock) also ghost mirror-flipped.</summary>
    private void DrawShifted(Hotspot hotspot, float phase)
    {
        var texture = BackgroundTexture;
        if (texture == null || hotspot == null)
            return;

        Rect2 rect = hotspot.Rect;
        Rect2 src = SourceRectFor(rect, texture);
        Vector2 texel = texture.GetSize() / new Vector2(1152f, 648f);

        bool still = Settings.ReduceMotionOrDefault();
        float t = still
            ? 0.5f
            : 0.5f + 0.5f * (float)System.Math.Sin(Time.GetTicksMsec() / 640.0 + phase);

        // Every few seconds the room hiccups: the two years jump hard apart
        // for a blink before settling back into the slow slide. Between the
        // travel, the colour split and the doubled outline, a shifted thing
        // should be impossible to miss — that is the point of it.
        float hiccup = 0f;
        if (!still)
        {
            double cycle = Time.GetTicksMsec() / 4300.0 + phase;
            if (cycle - System.Math.Floor(cycle) < 0.055)
                hiccup = 9f;
        }
        float slide = still ? 8f : Mathf.Lerp(-9f, 9f, t) + hiccup;
        float drop = slide * 0.35f;

        var warm = new Color(1.34f, 0.94f, 0.56f, 0.52f + 0.34f * t);
        var cold = new Color(0.48f, 0.72f, 1.38f, 0.86f - 0.34f * t);

        // Childhood copy, slid one way and sitting slightly higher.
        DrawTextureRectRegion(texture, rect,
            new Rect2(src.Position + new Vector2(-slide * texel.X, -drop * texel.Y), src.Size), warm);

        // Adult copy, slid the other, in three bands so the middle tears.
        float bandH = rect.Size.Y / 3f;
        for (int band = 0; band < 3; band++)
        {
            float extra = band == 1 ? 12f + hiccup : 0f;
            var dest = new Rect2(rect.Position + new Vector2(0f, band * bandH),
                new Vector2(rect.Size.X, bandH + 1f));
            var bandSrc = new Rect2(
                src.Position + new Vector2((slide + extra) * texel.X, (band * bandH + drop) * texel.Y),
                new Vector2(src.Size.X, src.Size.Y / 3f));
            DrawTextureRectRegion(texture, dest, bandSrc, cold);
        }

        if (hotspot.Id is "RotaryPhone" or "AlarmClock")
        {
            // Mirror-flipped ghost. This Godot version's C# binding for
            // DrawTextureRectRegion takes no flip flags, so mirror the draw
            // transform around the rect's centre instead, then restore it.
            Vector2 centre = rect.GetCenter();
            DrawSetTransform(centre, 0f, new Vector2(-1f, 1f));
            DrawTextureRectRegion(texture, new Rect2(-rect.Size / 2f, rect.Size), src,
                new Color(1f, 1f, 1f, 0.3f + 0.22f * t));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // No outline: boxes in this game mean "the mouse is on this".
    }

    /// <summary>After the letters: the wardrobe's inside is October. The
    /// garden (Room 6's own painting) shows through the open doors, with
    /// the coats and Ida's yellow raincoat still hanging in front of it,
    /// and its light spilling onto Mara's floor.</summary>
    private void DrawWardrobePortal()
    {
        if (_gardenTexture == null)
            return;

        float pulse = Settings.ReduceMotionOrDefault()
            ? 0.5f
            : 0.5f + 0.5f * (float)System.Math.Sin(Time.GetTicksMsec() / 620.0);

        Vector2 gardenSize = _gardenTexture.GetSize();
        float srcWidth = gardenSize.Y * (WardrobePortalRect.Size.X / WardrobePortalRect.Size.Y);
        var gardenSrc = new Rect2((gardenSize.X - srcWidth) / 2f, 0f, srcWidth, gardenSize.Y);
        DrawTextureRectRegion(_gardenTexture, WardrobePortalRect, gardenSrc,
            new Color(1.06f, 1f, 0.9f, 1f));

        // The wardrobe's own coats and the yellow raincoat, cut from the
        // painting, still hang in front of the view.
        DrawTexture(_wardrobeCoats, WardrobePortalRect.Position + new Vector2(-1, 36));

        DrawRect(WardrobePortalRect, new Color(0.72f, 0.67f, 0.55f, 0.24f + 0.18f * pulse), false, 2f);
        DrawRect(WardrobePortalRect.Grow(-6f), new Color(0.72f, 0.67f, 0.55f, 0.1f), false, 1f);
    }

    /// <summary>The vent on the wall under the desk. Once picked, the duct mouth is dark and
    /// the grille leans against the wall beside it.</summary>
    private void DrawVent()
    {
        // Closed, it is part of the painting itself, so it slides and tears
        // with the desk it sits under like everything else in the room.
        if (GameState.Instance?.HasFlag("room5_vent_open") != true)
            return;
        // The open sprite is wider: the grille stands to the left of the duct.
        DrawTexture(_ventOpen, VentRect.Position - new Vector2(39, 0), BackgroundTint);
    }

    protected override void DrawRoom()
    {
        var gs = GameState.Instance;
        if (gs == null)
            return;

        bool anchored = gs.HasFlag(AnchoredFlag);

        // In the blackout the one true thing goes dark like everything
        // else: the same painting, without a trace of lamplight in it.
        bool lampDark = anchored && (IsBlackoutOn() || gs.HasFlag("blackout_flickering"));
        if (lampDark)
            DrawTexture(_unlitRoom, Vector2.Zero, BackgroundTint);

        // Until the lamp holds it, everything inspected slides — the lamp
        // pointedly does not. After the anchor, the sliding simply stops:
        // one year at a time.
        if (!anchored)
        {
            for (int i = 0; i < ShiftingIds.Length; i++)
            {
                if (!WasExamined(ShiftingIds[i]))
                    continue;

                // Usually one rect per object; all six floor photographs
                // share an ID and each painted piece shifts in place.
                var hotspots = GetHotspots(ShiftingIds[i]);
                for (int j = 0; j < hotspots.Count; j++)
                    DrawShifted(hotspots[j], i * 1.37f + j * 0.43f);
            }
        }

        // In the blackout the wardrobe is only a wardrobe again.
        if (gs.IsShardRecovered(4) && !IsBlackoutOn())
            DrawWardrobePortal();

        DrawVent();

        if (!anchored)
            return;

        var lamp = GetHotspot("Lamp");
        if (lamp == null)
            return;

        // Dark, it has nothing to hold on to.
        if (lampDark)
            return;

        var gold = new Color(1f, 0.88f, 0.55f, 0.82f);
        var faintGold = new Color(1f, 0.88f, 0.55f, 0.22f);
        DrawArc(lamp.Center, 57f, 0f, Mathf.Tau, 48, gold, 2f, true);
        DrawArc(lamp.Center, 41f, 0f, Mathf.Tau, 40, faintGold, 1.4f, true);
        DrawLine(lamp.Center + new Vector2(0, -58), lamp.Center + new Vector2(0, 152),
            faintGold, 2f, true);
    }
}
