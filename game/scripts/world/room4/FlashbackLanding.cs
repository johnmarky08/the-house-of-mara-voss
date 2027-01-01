using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The Landing, That Evening — a flashback inside Room 4's mirror.
///
/// Not a puzzle room: a place the story was missing. The hallway mirror in
/// Room 4 has always shown "a woman sitting on a floor — somewhere else."
/// Stepping closer to it a second time puts Mara inside that evening: the
/// night Ida did not come home, kept by the house in blue held-breath light.
/// Three looks (the last photograph, the wall light, the carpet runner)
/// carry the reveal the main rooms only circle: what that night actually
/// looked like, why Ida's face is half-turned in every photograph the house
/// keeps, and Mara's first clean sight of her sister — an illusion the
/// memory performs out of habit, not haunting. Completing the three looks
/// writes "The landing, that evening" into the Journal's Notes &amp; Clues.
/// The far end of the hall returns to Room 4 at any time.
/// </summary>
public partial class FlashbackLanding : MemoryRoomBase
{
    private const string SeenFlag = "flashback_landing_seen";
    private const string Room4ScenePath = "res://scenes/world/room_4.tscn";

    protected override string RoomName => "Room4Flashback";
    protected override string BackgroundPath => "res://assets/images/rooms/hallway.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        // Broad floor first; later entries win overlaps.
        yield return new Hotspot("CarpetRunner", "The Carpet",
            new Rect2(330, 462, 480, 158), new Vector2(570, 540), Sfx.Examine, 0.7f);
        yield return new Hotspot("LastPhotograph", "The Last Photograph",
            new Rect2(14, 44, 402, 324), new Vector2(214, 206), Sfx.PhotoPickup, 1f);
        yield return new Hotspot("WallLight", "Wall Light",
            new Rect2(692, 112, 84, 72), new Vector2(734, 148), Sfx.WordChime, 0.9f);
        yield return new Hotspot("HallEnd", "The End of the Hall",
            new Rect2(428, 132, 236, 254), new Vector2(546, 259),
            Sfx.DoorOpen, 0.9f, PointerCursorPath, false);
    }

    protected override void OnRoomReady()
    {
        // That evening, remembered in a held breath: the same hallway art,
        // drowned toward blue so it can never be confused with the present.
        SetBackgroundTint(new Color(0.62f, 0.72f, 0.95f));

        _ = PlayStoryLessonOnceAsync("story_lesson_flashback_landing",
            "This is the upstairs landing, on that evening. Everything looks a bit strange, because this is how I remember it.");
    }

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        if (MemoryVerbSystem.Active != MemoryVerb.None)
        {
            _ = NoVerbHereAsync();
            return;
        }

        switch (hotspot.Id)
        {
            case "LastPhotograph":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "Ida's last school photo. She has a new jumper, and she's grinning at whoever is taking the picture.",
                    "In every photo on this wall, she's looking away. She wasn't shy. I just can't remember her face any more, not from the front.",
                    "The house does that. It changes her a little, to make it hurt less. I never asked it to. That scares me.",
                }, "She's looking away in every single one.");
                break;

            case "WallLight":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "Mum always left this light on for whoever came home late. That night it was on until morning. She sat under it, on the floor, waiting for Ida.",
                    "I wasn't here that night. I was still outside, looking for her. Mum only told me about it years later, right here in this hall.",
                }, "The light for whoever comes home late. It was still on in the morning. Mum was still sitting under it.");
                break;

            case "CarpetRunner":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "If I stand still, I can almost see her. A girl in socks, sliding along the carpet, all the way down the hall.",
                    "She's not a ghost. I just remember her so well. She slides to the mirror, counts to eleven, laughs, and she's gone.",
                    "I didn't try to grab her this time. I always do.",
                }, "Eleven seconds, from the kitchen to the mirror. She made everyone count.");
                break;

            case "HallEnd":
                _ = LeaveEveningAsync();
                break;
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
            await Say("Mara's powers don't work here. Just look around.", 5f, 23);
        }
        finally
        {
            Busy = false;
        }
    }

    private async Task LeaveEveningAsync()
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
                    "She slides past one last time, and I count. Eleven seconds. I don't remember that number because it hurts. I remember it because I loved her.",
                    "The evening fades away. But now I know it's there.");
            }
            else
            {
                await Say("I'll come back to this later. The mirror will still be here.", 4.5f, 23);
            }

            AudioManager.Play(Sfx.DoorOpen, -8f, 0.92f);
            await WaitSeconds(0.25f);
            SceneManager.ChangeScene(Room4ScenePath);
        }
        finally
        {
            Busy = false;
        }
    }
}
