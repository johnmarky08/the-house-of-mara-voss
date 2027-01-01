using Godot;
using Godot.Collections;

/// <summary>
/// Six saved games. The player can save in any of them; the autosave always
/// uses slot 1. GameState reads and writes the game itself; this only knows
/// which file it belongs in.
/// </summary>
public static class SaveSlots
{
    public const int Count = 6;
    private const string Folder = "user://saves";
    // Where the one and only saved game used to be.
    private const string OldSavePath = "user://mara_voss_save.json";

    /// <summary>Where the game saves by itself.</summary>
    public const int AutoSlot = 1;

    public static event System.Action Changed;

    /// <summary>What a slot's card shows.</summary>
    public sealed record Info(string Scene, int Fragments, double PlayTime, string SavedAt, bool Autosave);

    public static string PathOf(int slot) => $"{Folder}/slot_{slot}.json";

    public static bool Exists(int slot) => FileAccess.FileExists(PathOf(slot));

    public static bool AnySaved => Latest > 0;

    /// <summary>The slot saved last, or 0 when there is none.</summary>
    public static int Latest
    {
        get
        {
            int latest = 0;
            ulong newest = 0;
            for (int slot = 1; slot <= Count; slot++)
            {
                if (!Exists(slot))
                    continue;
                ulong when = FileAccess.GetModifiedTime(PathOf(slot));
                // Opening the pause menu autosaves, so a save made by hand in
                // the same second is the later one.
                if (latest == 0 || when > newest || (when == newest && latest == AutoSlot))
                    (latest, newest) = (slot, when);
            }
            return latest;
        }
    }

    /// <summary>Writes one saved game. False when the file could not be opened.</summary>
    public static bool Write(int slot, string text)
    {
        using (var file = FileAccess.Open(PathOf(slot), FileAccess.ModeFlags.Write))
        {
            if (file == null)
            {
                Logger.Error($"SaveSlots: could not write slot {slot} ({FileAccess.GetOpenError()}).");
                return false;
            }
            file.StoreString(text);
        }
        Changed?.Invoke();
        return true;
    }

    public static string ReadText(int slot)
    {
        using var file = Exists(slot) ? FileAccess.Open(PathOf(slot), FileAccess.ModeFlags.Read) : null;
        return file?.GetAsText();
    }

    public static void Delete(int slot)
    {
        if (Exists(slot))
            DirAccess.RemoveAbsolute(PathOf(slot));
        Changed?.Invoke();
    }

    /// <summary>Called once when the game starts: makes the folder, and gives
    /// a saved game from before there were slots the first free one.</summary>
    public static void Prepare()
    {
        DirAccess.MakeDirRecursiveAbsolute(Folder);
        if (FileAccess.FileExists(OldSavePath))
        {
            for (int slot = 1; slot <= Count; slot++)
            {
                if (Exists(slot))
                    continue;
                if (DirAccess.RenameAbsolute(OldSavePath, PathOf(slot)) == Error.Ok)
                    Logger.Info($"SaveSlots: the old saved game is now in slot {slot}.");
                break;
            }
        }
    }

    /// <summary>A short look inside, or null for an empty or broken file.</summary>
    public static Info Read(int slot)
    {
        if (ReadText(slot) is not { } text ||
            Json.ParseString(text) is not { VariantType: Variant.Type.Dictionary } parsed)
            return null;

        var data = parsed.AsGodotDictionary();
        int fragments = 0;
        for (int i = 0; i < GameState.MaxShards; i++)
            if (Flag(data, "shards_collected", i) || Flag(data, "shards_placed", i))
                fragments++;
        if (data.TryGetValue("lost_fragments", out var lost) && lost.VariantType == Variant.Type.Array)
            fragments -= lost.AsGodotArray().Count;

        string savedAt = data.TryGetValue("saved_at", out var stamp) ? stamp.AsString()
            : Time.GetDatetimeStringFromUnixTime((long)FileAccess.GetModifiedTime(PathOf(slot)) +
                (long)Time.GetTimeZoneFromSystem()["bias"].AsInt32() * 60);
        return new Info(
            data.TryGetValue("scene", out var scene) ? scene.AsString() : string.Empty,
            Mathf.Clamp(fragments, 0, GameState.MaxShards),
            data.TryGetValue("playtime", out var played) ? played.AsDouble() : 0,
            savedAt,
            // Saved games from before there were slots were all autosaves.
            data.TryGetValue("autosave", out var auto) ? auto.AsBool() : slot == AutoSlot);
    }

    private static bool Flag(Dictionary data, string key, int index) =>
        data.TryGetValue(key, out var list) && list.VariantType == Variant.Type.Array &&
        list.AsGodotArray() is var items && index < items.Count && items[index].AsBool();
}
