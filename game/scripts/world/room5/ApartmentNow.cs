using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The Apartment, Now — the present tense, reached through Room 5's rain
/// window once the room has been Anchored.
///
/// Not a puzzle room: the place the story was missing on the other side.
/// Room 5 keeps sliding between the childhood bedroom and this apartment;
/// stepping through the rain puts Mara inside the adult life the slide keeps
/// interrupting — unopened mail, a silent phone, a chair in the corner.
/// Facing all three writes "The life that continued" into the Journal.
/// The entry door returns to Room 5 at any time. One practical thing
/// also waits here — or seemed to: the heavy flashlight in the
/// far-left cupboard, bought for power cuts. It has been dead in
/// that cupboard for years, like most of this apartment's claim on
/// her. The light the old house wants is an older light, kept
/// where a father's hands left it.
/// </summary>
public partial class ApartmentNow : MemoryRoomBase
{
    private const string SeenFlag = "apartment_seen";
    private const string Room5ScenePath = "res://scenes/world/room_5.tscn";

    protected override string RoomName => "ApartmentNow";
    protected override string BackgroundPath => "res://assets/images/rooms/apartment_now.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        // Later entries win overlaps: furniture first, the door last.
        yield return new Hotspot("SilentPhone", "The Phone Table",
            new Rect2(400, 355, 202, 224), new Vector2(501, 468), Sfx.KeyType, 0.8f);
        yield return new Hotspot("UnopenedMail", "The Mail",
            new Rect2(634, 492, 256, 82), new Vector2(762, 533), Sfx.PageTurn, 0.9f);
        yield return new Hotspot("CornerChair", "The Chair in the Corner",
            new Rect2(884, 338, 244, 284), new Vector2(1004, 480), Sfx.Examine, 0.7f);
        // The painted cupboard at the far-left edge. Practical, not one
        // of the three silences this room asks Mara to face.
        yield return new Hotspot("UtilityCupboard", "The Cupboard",
            new Rect2(0, 458, 110, 106), new Vector2(55, 509),
            Sfx.DrawerOpen, 0.8f, PointerCursorPath, false);
        yield return new Hotspot("EntryDoor", "The Entry Door",
            new Rect2(604, 64, 206, 424), new Vector2(706, 276),
            Sfx.DoorOpen, 0.95f, PointerCursorPath, false);
    }

    protected override void OnRoomReady()
    {
        _ = PlayStoryLessonOnceAsync("story_lesson_apartment_now",
            "This is now. This is Mara's real apartment, where her real life is.");
    }

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        // A cupboard is opened with hands, whatever verb happens to be armed.
        if (hotspot.Id == "UtilityCupboard")
        {
            _ = OpenUtilityCupboardAsync();
            return;
        }

        if (MemoryVerbSystem.Active != MemoryVerb.None)
        {
            _ = NoVerbHereAsync();
            return;
        }

        switch (hotspot.Id)
        {
            case "UnopenedMail":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "There's so much mail behind my door. Bills. A birthday card I never opened. A postcard from Mum. I don't have to read it to know what it says.",
                    "All these people wrote to me. I stopped opening the envelopes years ago.",
                }, "I should open them. I know I should.");
                break;

            case "SilentPhone":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "I can hear someone else's phone through the wall. Someone answers it. They sound happy.",
                    "Mine hasn't rung in a long time. I used to like that. Now I'm not so sure.",
                }, "No messages.");
                break;

            case "CornerChair":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "My chair in the corner. I sit here at night when I can't sleep, thinking about one afternoon, twelve years ago.",
                    "Everything else in here is just so it looks like I'm okay.",
                }, "My chair in the corner.");
                break;

            case "EntryDoor":
                _ = LeaveApartmentAsync();
                break;
        }
    }

    private async Task OpenUtilityCupboardAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            AudioManager.Play(Sfx.DrawerOpen, -8f, 0.8f);

            if (gs != null && gs.HasFlag("item_flashlight"))
            {
                await Say("Batteries, a plunger, and my own dead flashlight. Dad's is in my bag. His still works.", 4.5f, 24);
                return;
            }

            // The present tense cannot lend her this. Her own torch
            // died years ago like everything else she stopped feeding;
            // the working light belongs to the house, in a father's
            // keeping. (Older saves already carrying a flashlight keep
            // it — nothing is taken from a player, only found sooner.)
            AudioManager.Play(Sfx.FlashlightClick, -7f, 0.8f);
            await WaitSeconds(0.25f);
            if (!GodotObject.IsInstanceValid(this))
                return;
            AudioManager.Play(Sfx.FlashlightClick, -9f, 0.7f);
            bool remembersCabinet = gs?.HasFlag("blackout_remembered_cabinet") ?? false;
            await SaySequence(
                "I never open this cupboard. Cleaning things, a plunger, and a big flashlight I bought once.",
                "Click. Click. It's dead. I never changed the batteries.",
                remembersCabinet
                    ? "This one won't help. Dad's would. It's in the kitchen cabinet."
                    : "If I ever need a flashlight, Dad's always worked. He kept it in the kitchen cabinet.");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task NoVerbHereAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -11f, 0.95f);
            await Say("Mara's powers don't work here. This isn't a memory. This is real life.", 4.5f, 23);
        }
        finally
        {
            Busy = false;
        }
    }

    private async Task LeaveApartmentAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            if (AllRequiredExamined())
            {
                gs?.SetFlag(SeenFlag);
                await SaySequence(
                    "At the door, I look back once. This is where I actually live. It's so quiet.",
                    "Then the sound of the rain takes me back to my room in the house.");
            }
            else
            {
                await Say("I'll come back here another time.", 4.5f, 23);
            }

            AudioManager.Play(Sfx.DoorOpen, -8f, 0.95f);
            await WaitSeconds(0.25f);
            SceneManager.ChangeScene(Room5ScenePath);
        }
        finally
        {
            Busy = false;
        }
    }
}
