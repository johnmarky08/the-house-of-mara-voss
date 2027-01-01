using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Room 6 — the last afternoon.
///
/// The garden is not solved by finding a hidden object. After each stop has
/// been faced, Trace links them as causes in the order they happened:
/// apple basket (waiting) → swing (counting) → broken gate (leaving) →
/// empty road (Mara never appeared). Completing the line recovers
/// Fragment VI and teaches Release through GameState's shard progression.
///
/// One ordinary secret also lives here: beneath a loose stone by the
/// gate, their father hid the iron key to a little cabinet under the
/// house. It is outside the Trace line, and touching it never breaks it.
/// </summary>
public partial class Room6Final : MemoryRoomBase
{
    private const string TracedFlag = "room6_traced";

    private static readonly string[] TraceSequence =
    [
        "AppleBasket",
        "Swing",
        "BrokenGate",
        "EmptyRoad",
    ];

    private static readonly float[] TracePitches = [1f, 1.189f, 1.498f, 1.782f];

    private readonly List<Vector2> _tracePoints = new();
    private int _traceIndex;
    private bool _traceUseRegistered;
    private Label _traceLabel;

    protected override string RoomName => "Room6";

    /// <summary>The garden goes quiet once she has walked beyond it, but
    /// its road never does: it is the only way back to the bridge after
    /// she returns for the cellar key and her father's hammer.</summary>
    protected override bool HotspotSealedException(Hotspot hotspot) =>
        hotspot != null && hotspot.Id == "EmptyRoad" &&
        (GameState.Instance?.IsShardRecovered(5) ?? false);
    protected override string BackgroundPath => "res://assets/images/rooms/garden.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        yield return new Hotspot("AppleBasket", "Apple Basket",
            new Rect2(152, 452, 106, 122), new Vector2(205, 512), Sfx.Examine, 0.92f);
        yield return new Hotspot("Swing", "Swing",
            new Rect2(444, 180, 84, 204), new Vector2(488, 337), Sfx.Examine, 0.78f);
        yield return new Hotspot("BrokenGate", "Garden Gate",
            new Rect2(756, 352, 140, 194), new Vector2(818, 459),
            Sfx.DoorOpen, 0.88f, PointerCursorPath);
        yield return new Hotspot("LooseGateStone", "Loose Stone",
            new Rect2(1018, 478, 80, 66), new Vector2(1058, 511),
            Sfx.Examine, 0.62f, PointerCursorPath, false);
        yield return new Hotspot("EmptyRoad", "The Road",
            new Rect2(930, 255, 210, 145), new Vector2(1035, 320),
            Sfx.Examine, 0.64f, PointerCursorPath);
    }

    protected override void OnRoomReady()
    {
        _traceLabel = CreateLabel("The Way Ida Went",
            new Vector2(405, 128), 19,
            new Color(1f, 0.9f, 0.62f, 0.92f), new Vector2(342, 34));
        _traceLabel.Visible = false;

        var gs = GameState.Instance;
        if (gs == null || (!gs.HasFlag(TracedFlag) && !gs.IsShardRecovered(5)))
        {
            if (gs != null && !gs.IsShardRecovered(5))
            {
                _ = PlayStoryLessonOnceAsync("story_lesson_room6_trace_garden",
                    "This is the garden, on that afternoon. There are four places to look at. Together they show what happened to Ida.");
            }
            return;
        }

        gs.SetFlag(TracedFlag, save: false);
        _traceIndex = TraceSequence.Length;
        _traceUseRegistered = true;
        foreach (var id in TraceSequence)
        {
            var hotspot = GetHotspot(id);
            if (hotspot != null)
                _tracePoints.Add(hotspot.Center);
        }
        SetBackgroundTint(new Color(0.78f, 0.72f, 0.9f));
        _traceLabel.Visible = true;

        // Left in the breath between the line closing and the fragment
        // arriving: finish that moment, or the afternoon is never hers.
        if (!gs.IsShardRecovered(5) && GetHotspot("EmptyRoad") is { } road)
            _ = CompleteTraceAsync(road);
    }

    protected override async Task OnRequiredExaminesCompletedAsync()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.IsShardRecovered(5))
            return;

        await SayStoryLessonOnceAsync("story_monologue_room6_afternoon",
            "Nothing scary happened here. That is what makes it so hard. There is nobody to blame.",
            "A girl waited for her sister to pick her up. Her sister was reading a book in a friend's kitchen and forgot the time. That is all. Mara has blamed herself for it every night for twelve years.",
            "Trace can't change what happened. But Mara can follow it from the beginning to the end, just once.");
        await SayStoryLessonOnceAsync("story_lesson_room6_all_faced",
            "You have seen all four places. Now put them in the order Ida went.");
    }

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        // A loose stone is pried with fingers, not remembered at. Keeping
        // it ahead of Trace routing means it can never break the line.
        if (hotspot.Id == "LooseGateStone")
        {
            _ = PryLooseStoneAsync(hotspot);
            return;
        }

        var activeVerb = MemoryVerbSystem.Active;
        if (activeVerb == MemoryVerb.Trace)
        {
            HandleTraceClick(hotspot);
            return;
        }

        if (activeVerb != MemoryVerb.None)
        {
            _ = WrongVerbAsync(activeVerb);
            return;
        }

        var gs = GameState.Instance;
        if (gs != null && gs.IsShardRecovered(5) && hotspot.Id == "EmptyRoad")
        {
            _ = ExitToLastRoomAsync();
            return;
        }

        ExamineOrdinary(hotspot);
    }

    private void ExamineOrdinary(Hotspot hotspot)
    {
        switch (hotspot.Id)
        {
            case "AppleBasket":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "Ida's basket of apples, under the tree. She packed enough for both of us.",
                    "One apple has a bite in it. She waited here first. She was waiting for me.",
                }, "The apple still looks fresh.");
                break;

            case "Swing":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "The swing is almost still. The ropes have rubbed the branch smooth.",
                    "She played here to pass the time. One swing for every minute. She counted out loud. Then she stopped counting.",
                }, "It's moving a little, as if someone just got off.");
                break;

            case "BrokenGate":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "The gate is broken. Nobody kicked it in. She pulled at the lock until it came loose. She got tired of waiting.",
                    "There's one small shoe print, going out. There isn't one coming back.",
                    "If anyone else offered to pick her up, she'd say, \"I can walk. I've got legs. I'm fourteen.\" She only ever let me do it.",
                }, "The gate is open.");
                break;

            case "EmptyRoad":
                _ = ExamineObjectAsync(hotspot, new[]
                {
                    "The road goes down to the little bridge. That's all it is. Just a road.",
                    "At 4:47 I ran through that gate, calling her name. The swing was still moving behind me.",
                }, "There's nobody on the road. I was too late.");
                break;
        }
    }

    private async Task PryLooseStoneAsync(Hotspot stone)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            AudioManager.Play(Sfx.PhotoPickup, -10f, 0.62f);

            if (gs != null && gs.HasFlag("item_iron_cellar_key"))
            {
                await Say("There's nothing in the hole now. Just a woodlouse. Sorry, little one.", 4.5f, 24);
                return;
            }

            await SaySequence(
                "One of the stones is loose. This looks like one of Dad's hiding places.",
                "A heavy iron key, wrapped in cloth! Dad thought we didn't know about this. We always knew.");
            if (!GodotObject.IsInstanceValid(this) || gs == null)
                return;

            AudioManager.Play(Sfx.KeyType, -9f, 0.8f);
            gs.SetFlag("item_iron_cellar_key", save: false);
            gs.UnlockClue("iron_cellar_key");
            Hotspots.SpawnRipple(stone.Center, new Color(0.9f, 0.86f, 0.72f));
            gs.Toast("You got the Iron Key. It is in your bag (B). It opens something in the basement.");
            QueueRedraw();
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private void HandleTraceClick(Hotspot hotspot)
    {
        var gs = GameState.Instance;

        // If the afternoon is already understood, the road is the way onward
        // even if the player still has Trace armed from habit.
        if (gs != null && gs.IsShardRecovered(5))
        {
            if (hotspot.Id == "EmptyRoad")
            {
                MemoryVerbSystem.Cancel(silent: true);
                _ = ExitToLastRoomAsync();
            }
            else
            {
                AudioManager.Play(Sfx.UiHover, -10f, 0.9f);
                gs.Toast("The line is finished. Click the road to go on.");
            }
            return;
        }

        // Trace can be armed before every stop is known; in that case the
        // click still performs the ordinary first look and Trace stays armed.
        if (!WasExamined(hotspot.Id))
        {
            ExamineOrdinary(hotspot);
            return;
        }

        if (!AllRequiredExamined())
        {
            AudioManager.Play(Sfx.Denied, -8f);
            gs?.Toast("First look at all four places. Then use Trace.");
            return;
        }

        if (_traceIndex >= TraceSequence.Length)
            return;

        // Clicking the most recent correct stop again is harmless.
        if (_traceIndex > 0 && hotspot.Id == TraceSequence[_traceIndex - 1])
        {
            AudioManager.Play(Sfx.UiHover, -11f, 1.05f);
            gs?.Toast($"Clicked: {hotspot.DisplayName}.");
            return;
        }

        string expectedId = TraceSequence[_traceIndex];
        if (hotspot.Id != expectedId)
        {
            AudioManager.Play(Sfx.Denied, -7f, 0.82f);
            if (_traceIndex > 0)
            {
                _traceIndex = 0;
                _tracePoints.Clear();
                QueueRedraw();
                gs?.Toast("That's not the right order. Start again.");
            }
            else
            {
                gs?.Toast("That's not where it starts. Try another place.");
            }
            return;
        }

        if (!_traceUseRegistered)
        {
            _traceUseRegistered = true;
            MemoryVerbSystem.RegisterUse(MemoryVerb.Trace);
        }

        float pitch = TracePitches[Mathf.Min(_traceIndex, TracePitches.Length - 1)];
        AudioManager.Play(Sfx.WordChime, -6f, pitch);
        Hotspots.SpawnRipple(hotspot.Center, new Color(1f, 0.88f, 0.55f));
        _tracePoints.Add(hotspot.Center);
        _traceIndex++;
        QueueRedraw();

        if (_traceIndex >= TraceSequence.Length)
        {
            _ = CompleteTraceAsync(hotspot);
        }
        else
        {
            gs?.Toast($"{hotspot.DisplayName} ({_traceIndex}/{TraceSequence.Length})");
        }
    }

    private async Task CompleteTraceAsync(Hotspot finalHotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            gs?.SetFlag(TracedFlag);
            gs?.UnlockClue("last_afternoon_trace");
            MemoryVerbSystem.Cancel(silent: true);

            AudioManager.Play(Sfx.PuzzleSolve, -6f);
            AudioManager.Play(Sfx.Reveal, -8f, 1.05f);
            SetBackgroundTint(new Color(0.78f, 0.72f, 0.9f));
            if (_traceLabel != null)
                _traceLabel.Visible = true;
            QueueRedraw();

            await WaitSeconds(0.35f);
            if (!GodotObject.IsInstanceValid(this))
                return;

            bool first = gs != null && gs.CollectShard(5);
            gs?.MarkRoomCompleted("Room6");
            Hotspots.SpawnRipple(finalHotspot.Center, new Color(1f, 0.88f, 0.55f));

            if (first)
            {
                await SaySequence(
                    "The basket. The swing. The gate. The road.",
                    "She waited with the apples. She played on the swing. She got tired of waiting and opened the gate. And then she walked home, by herself.",
                    "I was twenty-two. I thought I had plenty of time. When I got here at 4:47, the swing was still moving, and the road was empty.",
                    "That's what this whole house is about. There was no monster. My sister waited for me, and I didn't come.",
                    "I followed it all the way to the end. I know what happened now. I think I can decide what to do with it. Release. That's what I'll call it.");
            }
            else
            {
                await Say("The basket, the swing, the gate, the road. It still hurts. But I'm not hiding from it.");
            }
        }
        finally
        {
            Busy = false;
            QueueRedraw();
        }
    }

    private async Task WrongVerbAsync(MemoryVerb verb)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -9f, 0.92f);
            string line = verb switch
            {
                MemoryVerb.Echo => "Echo doesn't help here. Use Trace (T).",
                MemoryVerb.Anchor => "Anchor doesn't help here. Use Trace (T).",
                MemoryVerb.Release => "Release doesn't help here yet. Use Trace (T).",
                _ => "That doesn't help here. Use Trace (T).",
            };
            await Say(line, 4f, 23);
        }
        finally
        {
            Busy = false;
        }
    }

    private async Task ExitToLastRoomAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.DoorOpen, -8f, 0.82f);
            await WaitSeconds(0.25f);
            if (!GodotObject.IsInstanceValid(this))
                return;
            SceneManager.ChangeScene("res://scenes/world/journey_to_hedge_maze.tscn");
        }
        finally
        {
            Busy = false;
        }
    }

    private Texture2D _stone;
    private Texture2D _stoneGap;

    private void DrawLooseStone()
    {
        bool opened = GameState.Instance?.HasFlag("item_iron_cellar_key") ?? false;
        _stone ??= GD.Load<Texture2D>("res://assets/images/closeups/loose_stone.png");
        _stoneGap ??= GD.Load<Texture2D>("res://assets/images/closeups/loose_stone_gap.png");
        // Closed, one stone sits a shade proud of the rest: just enough for a
        // careful reader of walls. Taken, it lies in the grass by the wall.
        if (opened)
            DrawTexture(_stoneGap, new Vector2(1032, 489));
        DrawTexture(_stone, opened ? new Vector2(1004, 592) : new Vector2(1032, 489));
    }

    protected override void DrawRoom()
    {
        DrawLooseStone();

        if (_tracePoints.Count == 0)
            return;

        bool solved = _traceIndex >= TraceSequence.Length;
        var line = solved
            ? new Color(1f, 0.88f, 0.55f, 0.92f)
            : new Color(1f, 0.9f, 0.62f, 0.76f);
        var shadow = new Color(0.08f, 0.05f, 0.02f, 0.5f);

        for (int i = 1; i < _tracePoints.Count; i++)
        {
            DrawLine(_tracePoints[i - 1] + new Vector2(2, 2), _tracePoints[i] + new Vector2(2, 2),
                shadow, 5f, true);
            DrawLine(_tracePoints[i - 1], _tracePoints[i], line, 2.5f, true);
        }

        if (!solved && MemoryVerbSystem.IsArmed(MemoryVerb.Trace) && !Busy &&
            !Dialogue.IsInputBlocked && !GetTree().Paused)
        {
            DrawLine(_tracePoints[^1], GetGlobalMousePosition(),
                new Color(1f, 0.9f, 0.62f, 0.28f), 1.5f, true);
        }

        foreach (var point in _tracePoints)
        {
            DrawArc(point, 19f, 0f, Mathf.Tau, 40, line, 2.2f, true);
            DrawArc(point, 10f, 0f, Mathf.Tau, 32,
                new Color(line.R, line.G, line.B, 0.4f), 1.2f, true);
            DrawCircle(point, 3f, line);
        }
    }
}
