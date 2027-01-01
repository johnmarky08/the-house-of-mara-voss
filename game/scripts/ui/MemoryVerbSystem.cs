/// <summary>
/// Arm/cancel/consume handling for the four late-game Memory Verbs.
/// GameState owns unlocks and persistence; this service owns player-facing
/// mode behaviour (cursor, sound, instruction toast) so room scripts only
/// ask "which verb is active?" when an object is used.
/// </summary>
public static class MemoryVerbSystem
{
    private const string EyeCursor = "res://assets/images/ui/cursor_eye.png";
    private const string PointerCursor = "res://assets/images/ui/cursor_pointer.png";
    private const string SearchCursor = "res://assets/images/ui/cursor_magnifier.png";

    public static MemoryVerb Active => GameState.Instance?.ActiveVerb ?? MemoryVerb.None;

    public static bool IsArmed(MemoryVerb verb) => verb != MemoryVerb.None && Active == verb;

    public static string DisplayName(MemoryVerb verb) => GameState.VerbDisplayName(verb);

    public static string HotkeyLabel(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => "E",
        MemoryVerb.Anchor => "G",
        MemoryVerb.Trace => "T",
        MemoryVerb.Release => "R",
        _ => string.Empty,
    };

    public static string Description(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => "Hear a memory in the right order.",
        MemoryVerb.Anchor => "Make one thing hold still.",
        MemoryVerb.Trace => "Follow what happened, in order.",
        MemoryVerb.Release => "Decide what to do with a finished memory.",
        _ => string.Empty,
    };

    private static string Instruction(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => "Echo is on.",
        MemoryVerb.Anchor => "Anchor is on.",
        MemoryVerb.Trace => "Trace is on.",
        MemoryVerb.Release => "Release is on.",
        _ => string.Empty,
    };

    private static string CursorFor(MemoryVerb verb) => verb switch
    {
        MemoryVerb.Echo => EyeCursor,
        MemoryVerb.Anchor => PointerCursor,
        MemoryVerb.Trace => SearchCursor,
        MemoryVerb.Release => PointerCursor,
        _ => PointerCursor,
    };

    /// <summary>Toggle a verb. Locked verbs explain themselves rather than failing silently.</summary>
    public static bool Toggle(MemoryVerb verb)
    {
        var gs = GameState.Instance;
        if (gs == null || verb == MemoryVerb.None || Dialogue.IsInputBlocked)
            return false;

        if (!gs.HasVerb(verb))
        {
            AudioManager.Play(Sfx.Denied, -7f);
            gs.Toast(verb switch
            {
                MemoryVerb.Echo => "Mara has not learned Echo yet. She learns it from the last jar in Ida's room.",
                MemoryVerb.Anchor => "Mara has not learned Anchor yet. She learns it in the hallway.",
                MemoryVerb.Trace => "Mara has not learned Trace yet. She learns it in her own room.",
                MemoryVerb.Release => "Mara has not learned Release yet. She learns it in the garden.",
                _ => "Mara has not learned this power yet.",
            });
            return false;
        }

        if (Active == verb)
        {
            Cancel();
            return false;
        }

        gs.SetActiveVerb(verb);
        CursorHelper.ApplyCursor(CursorFor(verb));
        AudioManager.Play(verb == MemoryVerb.Echo ? Sfx.WordChime : Sfx.PowerOn, -6f,
            verb switch { MemoryVerb.Anchor => 0.88f, MemoryVerb.Trace => 1.05f, MemoryVerb.Release => 1.15f, _ => 1f });
        gs.Toast(Instruction(verb));
        return true;
    }

    public static void Cancel(bool silent = false)
    {
        var gs = GameState.Instance;
        if (gs == null || gs.ActiveVerb == MemoryVerb.None)
            return;

        // Clear the mode first: CursorHelper preserves a verb cursor while
        // a verb is active, by design.
        gs.SetActiveVerb(MemoryVerb.None);
        CursorHelper.ResetCursor();
        if (!silent)
            AudioManager.Play(Sfx.UiBack, -8f);
    }

    /// <summary>Consume the active mode after a room has successfully used it.</summary>
    public static bool ConsumeActive(MemoryVerb expected)
    {
        var gs = GameState.Instance;
        if (gs == null || gs.ActiveVerb != expected)
            return false;

        gs.RegisterVerbUsed(expected);
        Cancel(silent: true);
        return true;
    }

    /// <summary>Record a successful use without ending a multi-step verb mode.</summary>
    public static void RegisterUse(MemoryVerb verb)
    {
        if (Active == verb)
            GameState.Instance?.RegisterVerbUsed(verb);
    }
}
