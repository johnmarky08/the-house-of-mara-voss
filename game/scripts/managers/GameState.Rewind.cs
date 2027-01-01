using System.Collections.Generic;
using Godot;
using Godot.Collections;

/// <summary>
/// Retrying after the memory has shattered. The run keeps its last moments,
/// and a retry goes back to one of them: a little the first time, and further
/// with every retry after that.
/// </summary>
public partial class GameState
{
    private sealed record Moment(string Scene, double Time, string Run);

    private const int MomentsKept = 12;
    private const double SecondsBetweenMoments = 40;
    /// <summary>A retry goes back at least this long, times the retries so far.</summary>
    private const double SecondsPerRetry = 20;
    private const int MemoryLostAfterRetry = 10;

    private readonly List<Moment> _moments = new();

    /// <summary>How often this run was retried after the Hollow Ending.</summary>
    public int Retries { get; private set; }

    /// <summary>Keeps the run as it is now, if enough has happened since the
    /// last time: another place, or a good while in the same one.</summary>
    private void KeepMoment()
    {
        string scene = SceneManager.CurrentScenePath ?? string.Empty;
        if (_shattered || _restoringRun || Globals.Instance == null || scene.Length == 0 ||
            !string.IsNullOrEmpty(CompletedEnding) || FileNameOf(scene).StartsWith("journey_"))
            return;
        if (_moments.Count > 0 && _moments[^1] is var last && last.Scene == scene &&
            PlayTimeSeconds - last.Time < SecondsBetweenMoments)
            return;
        _moments.Add(new Moment(scene, PlayTimeSeconds, WriteRun(autosave: true, withMoments: false)));
        if (_moments.Count > MomentsKept)
            _moments.RemoveAt(0);
    }

    /// <summary>Takes the run back after a shatter. Returns the scene to open,
    /// and the places that go by on the way there, nearest first.</summary>
    public string RewindForRetry(out List<string> places)
    {
        places = new List<string>();
        int retries = Retries + 1;
        bool knowsTheMaze = HasFlag(GameUI.MazeGuideSeenFlag);
        string scene = SceneManager.CurrentScenePath;

        int target = Mathf.Max(0, _moments.Count - retries);
        while (target > 0 && PlayTimeSeconds - _moments[target].Time < SecondsPerRetry * retries)
            target--;

        if (_moments.Count > 0)
        {
            places.Add(scene);
            for (int i = _moments.Count - 1; i >= target; i--)
                if (_moments[i].Scene != places[^1])
                    places.Add(_moments[i].Scene);

            var kept = _moments.GetRange(0, target + 1);
            _restoringRun = true;
            scene = ReadRun(kept[^1].Run) ?? scene;
            _restoringRun = false;
            _moments.AddRange(kept);
        }

        Retries = retries;
        if (knowsTheMaze)
            SetFlag(GameUI.MazeGuideSeenFlag, save: false);
        _shattered = false;
        Globals.Instance.CORRUPTION_COUNT = Mathf.Min(Globals.Instance.CORRUPTION_COUNT, MemoryLostAfterRetry);
        RestoreAllPicks("gathered after the shatter");
        AudioManager.Instance?.SetCorruption01(Corruption01);
        CorruptionChanged?.Invoke(Globals.Instance.CORRUPTION_COUNT, CurrentTier);
        SaveGame("shatter recovery");
        Logger.Info($"GameState: retry {Retries}, back to {scene} ({_moments.Count} moments left).");
        return scene;
    }

    private bool _restoringRun;

    private void WriteMoments(Dictionary data)
    {
        var list = new Array<Dictionary>();
        foreach (var moment in _moments)
            list.Add(new Dictionary { ["scene"] = moment.Scene, ["time"] = moment.Time, ["run"] = moment.Run });
        data["moments"] = list;
        data["retries"] = Retries;
    }

    private void ReadMoments(Dictionary data)
    {
        Retries = Get(data, "retries", 0).AsInt32();
        if (Get(data, "moments").VariantType != Variant.Type.Array)
            return;
        foreach (var item in data["moments"].AsGodotArray())
            if (item.VariantType == Variant.Type.Dictionary && item.AsGodotDictionary() is var moment)
                _moments.Add(new Moment(Get(moment, "scene", string.Empty).AsString(),
                    Get(moment, "time", 0).AsDouble(), Get(moment, "run", string.Empty).AsString()));
    }

    private void ForgetMoments()
    {
        _moments.Clear();
        Retries = 0;
    }
}
