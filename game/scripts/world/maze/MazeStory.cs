using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Who is in the hedge maze, and what happens when Mara meets them.
///
/// Four versions of her are stuck at one moment each: Guilt, Regret, Sadness
/// and Anger. Each is faced with a way of remembering she already has, and
/// each can take a fragment when she fails. The footsteps behind her belong
/// to a fifth: Mara at eight, who finds what the others take and hides it.
///
/// The maze (<see cref="HedgeMaze"/>) owns walking, light and drawing. This
/// node owns the people, the words and the flags. Script: docs/MAZE_SCRIPT.md.
/// </summary>
public partial class MazeStory : Node
{
    /// <summary>From this many lost fragments on, the house decides.</summary>
    public const int TooManyLost = 4;

    public const string FootstepsFlag = "maze_footsteps_heard";
    public const string ChildMetFlag = "maze_child_met";
    public const string AnsweredFlag = "maze_child_answered";
    public const string AnswerYesFlag = "maze_answer_yes";
    public const string AnswerNotYetFlag = "maze_answer_not_yet";
    public const string AnswerUnsureFlag = "maze_answer_unsure";
    public const string CrownFlag = "item_paper_crown";
    /// <summary>She has gone on to the last room: what is lost stays lost.</summary>
    public const string SealedFlag = "maze_sealed";
    private const string SadnessMovedFlag = "maze_sadness_moved";

    public static readonly string[] Emotions = ["guilt", "regret", "sadness", "anger"];

    public static string MetFlag(string who) => "maze_met_" + who;
    public static string WonFlag(string who) => "maze_won_" + who;
    private static string TookFlag(string who, int fragment) => $"maze_took_{who}_{fragment}";

    private const string Art = "res://assets/images/characters/";
    private const float WomanHeight = 0.43f;
    private const float SeatedHeight = 0.26f;
    private const float ChildHeight = 0.31f;

    private static GameState GS => GameState.Instance;
    private static bool Has(string flag) => GS?.HasFlag(flag) == true;

    private HedgeMaze _maze;
    private readonly Dictionary<string, HedgeMaze.MazeProp> _people = new();
    private HedgeMaze.MazeProp _child;
    private bool _busy;
    private float _walked;
    private float _walkTime;
    private float _echoStepIn = -1f;
    private Vector2 _lastPosition;
    private int _regretLeg;
    private Vector2[] _regretLoop = Array.Empty<Vector2>();
    private readonly RandomNumberGenerator _rng = new();

    public bool Busy => _busy;

    // -------------------------------------------------------------- progress

    public static int MetCount
    {
        get
        {
            int n = 0;
            foreach (string who in Emotions)
                if (Has(MetFlag(who)))
                    n++;
            return n;
        }
    }

    public static bool AllMet => MetCount == Emotions.Length;

    /// <summary>The way to the last room. Runs from before the maze had anyone
    /// in it already know the far side, and are never shut out of it.</summary>
    public static bool ExitOpen => Has(AnsweredFlag) || Has(SealedFlag) || Has(HedgeMaze.FarSideReachedFlag);

    public static string Objective()
    {
        if (ExitOpen)
        {
            int lost = Has(SealedFlag) ? 0 : GS.LostFragmentCount;
            return lost > 0
                ? $"The far opening is clear. {Pieces(lost)} still lost in the hedges: go back for {(lost == 1 ? "it" : "them")}, or go on without."
                : "The far opening is clear. The last room waits beyond it.";
        }
        if (AllMet)
            return "Someone small is waiting by the northern opening.";
        if (!Has(FootstepsFlag))
            return "Night inside the box-hedge walls. Keep the flashlight up and learn the turns.";
        string who = $"Four of them are lost in here, and all of them are her ({MetCount}/4 met).";
        return GS.LostFragmentCount > 0 ? who + $" {Pieces(GS.LostFragmentCount)} taken." : who;
    }

    public static string Hint(int level)
    {
        if (GS.LostFragmentCount > 0 && level >= 2)
        {
            return Has(ChildMetFlag)
                ? "The child has hidden it: \"" + ClueFor(GS.LostFragments()[0]) + "\""
                : "Whoever took it will give it back, if she is faced again and answered truly.";
        }
        foreach (string who in Emotions)
        {
            if (Has(MetFlag(who)))
                continue;
            return (who, level) switch
            {
                ("guilt", 1) => "Something is ticking, away to the east of where she woke.",
                ("guilt", _) => "Guilt remembers Ida frightened. Ida was never frightened out loud. Choose the voice that is bossy, or funny, or proud.",
                ("regret", 1) => "Someone is walking in circles, to the west.",
                ("regret", _) => "Regret offers a kinder day at every stone. Choose the plain, less flattering one.",
                ("sadness", 1) => "In the middle of the hedges it goes quiet.",
                ("sadness", _) => "Sadness does not want to be fixed. Sit with her, and answer nothing at all until the light turns.",
                ("anger", 1) => "Branches are breaking on the way north.",
                _ => "Anger only quietens for the truth. Say the thing Mara would rather not.",
            };
        }
        return AllMet && !ExitOpen
            ? "Follow the red boots to the northern opening."
            : "The far opening is clear.";
    }

    private static string Pieces(int n) => n == 1 ? "One fragment is" : $"{n} fragments are";

    // ----------------------------------------------------------------- setup

    public void Begin(HedgeMaze maze)
    {
        _maze = maze;
        _rng.Randomize();
        _lastPosition = maze.PlayerPosition;
        if (Has(SealedFlag) || (Has(HedgeMaze.FarSideReachedFlag) && !Has(FootstepsFlag)))
            return; // They have all gone home.

        Vector2 loop = maze.Spot("Regret", new Vector2(1.5f, 11.5f));
        _regretLoop =
        [
            loop, loop + new Vector2(3f, 0f), loop + new Vector2(3f, 3f), loop + new Vector2(0f, 3f),
        ];

        Place("guilt", "Guilt", new Vector2(19.5f, 13.5f), WomanHeight, "A woman holding a clock");
        Place("regret", "Regret", loop, WomanHeight, "A woman in a hurry");
        Place("anger", "Anger", new Vector2(10.5f, 5.5f), WomanHeight, "A woman tearing at the hedge");
        Place("sadness", Has(SadnessMovedFlag) && !Has(WonFlag("sadness")) ? "SadnessAgain" : "Sadness",
            new Vector2(10.5f, 8.5f), SeatedHeight, "A woman sitting on the grass");
        maze.AddFigure("swing", Art + "swing.png",
            maze.Spot("Swing", new Vector2(9.6f, 8.3f)), 0.62f, "An empty swing");

        if (Has(AnsweredFlag))
            ShowChild("child", maze.Spot("ChildEnd", new Vector2(10.5f, 2.5f)));
        else if (AllMet)
            ShowChild("child_sit", maze.Spot("ChildEnd", new Vector2(10.5f, 2.5f)), 0.22f);
    }

    private void Place(string who, string marker, Vector2 fallback, float height, string name)
    {
        string picture = Has(WonFlag(who)) ? who + "_calm" : who;
        _people[who] = _maze.AddFigure(who, Art + picture + ".png",
            _maze.Spot(marker, fallback), height, Has(MetFlag(who)) ? Title(who) : name);
    }

    private static string Title(string who) => char.ToUpperInvariant(who[0]) + who[1..];

    private void ShowChild(string picture, Vector2 at, float height = ChildHeight)
    {
        if (_child == null)
            _child = _maze.AddFigure("child", Art + picture + ".png", at, height, "A child in red boots");
        _child.Texture = GD.Load<Texture2D>(Art + picture + ".png");
        _child.Position = at;
        _child.HeightUnits = height;
        _child.Taken = false;
    }

    private void HideChild()
    {
        if (_child != null)
            _child.Taken = true;
    }

    // --------------------------------------------------------------- walking

    public override void _Process(double delta)
    {
        if (_maze == null || GS == null)
            return;
        float dt = (float)delta;
        WalkRegret(dt);

        if (_busy || !_maze.StoryFree || Has(SealedFlag) || _people.Count == 0)
            return;

        Vector2 here = _maze.PlayerPosition;
        _walked += here.DistanceTo(_lastPosition);
        _lastPosition = here;
        SecondFootsteps(dt);
        HearThem(dt);

        if (!Has(FootstepsFlag))
        {
            if (_walked > 2.4f)
                Run(FootstepsAsync);
            return;
        }

        foreach (string who in Emotions)
        {
            if (!Has(MetFlag(who)) && Near(_people[who].Position, 1.3f))
            {
                Run(() => FaceAsync(who));
                return;
            }
        }
        if (MetCount > 0 && !Has(ChildMetFlag) && Near(_maze.Spot("Lamp", new Vector2(17.5f, 9.3f)), 1.8f))
            Run(MeetChildAsync);
        else if (AllMet && !Has(AnsweredFlag) && Near(_maze.Spot("ChildEnd", new Vector2(10.5f, 2.5f)), 1.5f))
            Run(LastQuestionAsync);
    }

    private bool Near(Vector2 spot, float distance) =>
        _maze.PlayerPosition.DistanceTo(spot) <= distance && _maze.CanSee(spot);

    /// <summary>Until she knows who it is, every stop is answered by one step
    /// more than she took.</summary>
    private void SecondFootsteps(float dt)
    {
        if (_echoStepIn > 0f)
        {
            _echoStepIn -= dt;
            if (_echoStepIn <= 0f)
                AudioManager.PlayVaried(Sfx.FootstepDirtB, -13f, 1.28f, 0.04f);
        }
        if (_maze.IsWalking)
        {
            _walkTime += dt;
            return;
        }
        if (_walkTime > 1.1f && !Has(ChildMetFlag))
            _echoStepIn = 0.42f;
        _walkTime = 0f;
    }

    private readonly Dictionary<string, float> _nextSound = new();

    /// <summary>Each of them can be heard before she can be seen, and louder
    /// with every corner: that is how Mara finds them.</summary>
    private void HearThem(float dt)
    {
        const float Far = 8f;
        foreach (string who in Emotions)
        {
            float wait = _nextSound.GetValueOrDefault(who) - dt;
            _nextSound[who] = wait;
            float distance = _maze.PlayerPosition.DistanceTo(_people[who].Position);
            if (wait > 0f || distance > Far || Has(WonFlag(who)))
                continue;

            var (sound, every, loudest) = who switch
            {
                "guilt" => (Sfx.ClockTick, 1f, -5f),
                "regret" => (Sfx.FootstepDirtA, 0.62f, -13f),
                "sadness" => (Sfx.SwingCreak, 4.2f, -7f),
                _ => (Sfx.HedgeTear, 3.1f, -12f),
            };
            _nextSound[who] = every;
            AudioManager.PlayVaried(sound, loudest - 26f * distance / Far, 1f, 0.03f);
        }
    }

    private void WalkRegret(float dt)
    {
        if (_regretLoop.Length == 0 || Has(MetFlag("regret")) || !_people.TryGetValue("regret", out var her) ||
            (_busy && !_maze.StoryFree) || GetTree().Paused)
            return;
        Vector2 goal = _regretLoop[_regretLeg];
        her.Position = her.Position.MoveToward(goal, 0.95f * dt);
        if (her.Position.DistanceTo(goal) < 0.02f)
            _regretLeg = (_regretLeg + 1) % _regretLoop.Length;
    }

    private async void Run(Func<Task> scene)
    {
        if (_busy)
            return;
        _busy = true;
        Dialogue.BeginInputBlock(this);
        try
        {
            await scene();
        }
        catch (Exception ex)
        {
            Logger.Error($"[MazeStory] {ex.Message}\n{ex.StackTrace}");
        }
        finally
        {
            Dialogue.EndInputBlock(this);
            if (Here())
            {
                _maze.StoryDim = 0f;
                _maze.LookAt(null);
                _lastPosition = _maze.PlayerPosition;
            }
            _busy = false;
        }
    }

    private bool Here() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    /// <summary>F or a click on somebody already standing here.</summary>
    public bool Use(string id)
    {
        if (_busy)
            return true;
        if (id == "child")
        {
            Run(async () =>
            {
                _maze.LookAt(_child.Position, _child.HeightUnits * 0.78f);
                await Child(AllMet && !Has(AnsweredFlag)
                    ? "You have to come *closer*. It's a secret sort of question."
                    : GS.LostFragmentCount > 0
                        ? ClueFor(GS.LostFragments()[0])
                        : "Go on, then. I'm right behind you. I always was.");
            });
            return true;
        }
        if (id == "swing")
        {
            Run(async () => await Mara("It hangs from nothing at all, and it still creaks."));
            return true;
        }
        if (Array.IndexOf(Emotions, id) < 0)
            return false;
        Run(() => Has(WonFlag(id)) ? AfterwardsAsync(id) : FaceAsync(id));
        return true;
    }

    // ------------------------------------------------------------- the words

    private Task Mara(string line) => Speak(null, line);
    private Task Child(string line) => Speak(Has(AnsweredFlag) || _nameKnown ? "Mara, eight" : "The child", line);
    private bool _nameKnown;

    private async Task Speak(string who, string line)
    {
        if (Here())
            await Dialogue.ShowText(_maze, line, 5.5f, 576f, 324f, fontSize: 25, speaker: who);
    }

    private async Task Wait(float seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, false), SceneTreeTimer.SignalName.Timeout);

    private void Save(string flag, string why)
    {
        GS.SetFlag(flag, save: false);
        GS.SaveGame(why);
    }

    // ------------------------------------------------- 1. the second footsteps

    private async Task FootstepsAsync()
    {
        AudioManager.PlayVaried(Sfx.FootstepDirtA, -14f, 1.2f, 0.02f);
        await Wait(0.45f);
        AudioManager.PlayVaried(Sfx.FootstepDirtB, -10f, 1.26f, 0.02f);
        await Wait(0.7f);
        await Mara("That was an echo.");
        await Mara("Hedges don't echo.");
        _maze.StoryDim = 0.8f;
        AudioManager.Play(Sfx.WindGust, -16f, 1.1f);
        ShowChild("child_run", _maze.SpotAhead(3.4f));
        await Wait(0.55f);
        HideChild();
        _maze.StoryDim = 0f;
        await Wait(0.4f);
        await Mara("…Hello?");
        AudioManager.Play(Sfx.ChildGiggle, -5f);
        await Wait(0.5f);
        await Mara("No. Absolutely not. I am thirty-four years old and I am not being giggled at by a hedge.");
        Save(FootstepsFlag, "something else is walking in the maze");
    }

    // ----------------------------------------------------- facing one of them

    /// <summary>Unfinished means nothing was settled: she is still waiting.</summary>
    private enum Outcome { Unfinished, Lost, Won }

    private async Task FaceAsync(string who)
    {
        var her = _people[who];
        bool again = Has(MetFlag(who));
        _maze.LookAt(her.Position, her.HeightUnits * 0.78f);
        _maze.StoryDim = 0.45f;

        Outcome outcome = who switch
        {
            "guilt" => await GuiltAsync(again),
            "regret" => await RegretAsync(again),
            "sadness" => await SadnessAsync(again),
            _ => await AngerAsync(again),
        };
        if (!Here())
            return;
        if (outcome == Outcome.Unfinished)
        {
            GS.SaveGame($"walked away from {who}");
            return;
        }

        GS.SetFlag(MetFlag(who), save: false);
        her.Name = Title(who);
        if (outcome == Outcome.Won)
        {
            GS.SetFlag(WonFlag(who), save: false);
            int back = ReturnWhatSheTook(who);
            if (back > 0)
                GS.Toast(back == 1 ? "She gives back what she took." : "She gives back everything she took.");
        }
        GS.SaveGame($"faced {who}");
        if (AllMet && !Has(AnsweredFlag))
        {
            ShowChild("child_sit", _maze.Spot("ChildEnd", new Vector2(10.5f, 2.5f)), 0.22f);
            GS.Toast("Somewhere to the north, a branch lets go. The way is opening.");
        }
    }

    private void Soothe(string who)
    {
        _people[who].Texture = GD.Load<Texture2D>(Art + who + "_calm.png");
        _maze.StoryDim = 0f;
        AudioManager.Play(Sfx.ClarifyReveal, -10f, 0.92f);
    }

    private async Task AfterwardsAsync(string who)
    {
        _maze.LookAt(_people[who].Position, _people[who].HeightUnits * 0.78f);
        await Speak(Title(who), who switch
        {
            "guilt" => "It's very quiet without the ticking. I keep listening for it.",
            "regret" => "I might sit down in a minute. I've never tried it.",
            "sadness" => "You came back. You said you would, and then you did.",
            _ => "My hands hurt. That's all right. They're supposed to, after that.",
        });
    }

    // --------------------------------------------------------------- 2. Guilt

    private async Task<Outcome> GuiltAsync(bool again)
    {
        const string G = "Guilt";
        AudioManager.Play(Sfx.ClockTick, -4f, 0.8f);
        if (!again)
        {
            await Speak(G, "Four o'clock. You said four o'clock.");
            await Mara("I know what I said.");
            await Speak(G, "She heard you say it. She heard it all the way down.");
            await Mara("You don't know that.");
            await Speak(G, "I know everything she said. I've kept it for you. Listen.");
        }
        else
        {
            await Speak(G, "You came back to hear it again. You always do.");
        }
        if (!await ChoicePanel.OfferVerb(_maze, "Two voices, out of the dark. Only one of them was ever hers.",
                "E  ·  Echo — listen", Key.E))
            return Outcome.Unfinished;
        GS.RegisterVerbUsed(MemoryVerb.Echo);

        (string True, string False)[] rounds =
        [
            ("“Fetch me at four! Don't be boring about it!”", "“Please don't be late. Please.”"),
            ("“His name is Gerald, and he's scared of you.”", "“I was so frightened, Mara.”"),
            ("“I can walk. I've got legs. I'm fourteen.”", "“You left me there.”"),
        ];
        int wrong = 0;
        for (int i = 0; i < rounds.Length;)
        {
            AudioManager.Play(Sfx.CorruptionWhisper, -17f, 1.1f);
            int pick = await Between("Which did Ida really say?", rounds[i].True, rounds[i].False);
            if (pick == ChoicePanel.Abandoned)
                return Outcome.Unfinished;
            if (pick == 0)
            {
                AudioManager.Play(Sfx.WordChime, -7f, 1f + 0.12f * i);
                i++;
                continue;
            }
            AudioManager.Play(Sfx.ClockTick, 0f, 0.55f);
            _maze.StoryDim = 0.8f;
            if (++wrong >= 2)
            {
                await Speak(G, "Then I'll hold this one. You only hurt yourself with it.");
                await TakeFragmentAsync("guilt");
                return Outcome.Lost;
            }
            await Speak(G, "Yes. That's the one. That's the one I play the most.");
        }

        await Speak(G, "…She never said it. The one I play the most. She never said it.");
        await Mara("No. We did. You and me.");
        Soothe("guilt");
        await Mara("Give me the clock. There. It's stopped. It stopped years ago; you've been doing the ticking.");
        await Speak(G, "What do I do with my hands now?");
        await Mara("I don't know. I've never had them free either.");
        return Outcome.Won;
    }

    /// <summary>Two answers in an unpredictable order. 0 is the true one.</summary>
    private async Task<int> Between(string prompt, string truth, string other)
    {
        bool swap = _rng.Randf() < 0.5f;
        int pick = await ChoicePanel.Ask(_maze, prompt, swap ? other : truth, swap ? truth : other);
        return pick < 0 ? ChoicePanel.Abandoned : swap ? 1 - pick : pick;
    }

    // -------------------------------------------------------------- 4. Regret

    private async Task<Outcome> RegretAsync(bool again)
    {
        const string R = "Regret";
        if (!again)
        {
            await Speak(R, "If I leave now I can still make it.");
            await Mara("You can't.");
            await Speak(R, "You didn't even look at the time! I'm looking. Walk with me. We'll do it right. Nobody has to know it ever went the other way.");
            await Mara("…I'd like that so much it frightens me.");
        }
        else
        {
            await Speak(R, "Again? Good. We'll get it right this time. I've thought of some improvements.");
        }
        if (!await ChoicePanel.OfferVerb(_maze, "Walk that day with her, one stone at a time, without changing it.",
                "T  ·  Trace — follow it as it was", Key.T))
            return Outcome.Unfinished;
        GS.RegisterVerbUsed(MemoryVerb.Trace);

        (string True, string Kind)[] stones =
        [
            ("I read to the end of the chapter.", "I put the book down at half past three."),
            ("I didn't look at the clock. I was happy.", "I looked at the clock."),
            ("I walked. I thought there was time.", "I ran the whole way."),
            ("The swing was still moving.", "She was on the swing."),
        ];
        int strayed = 0;
        for (int i = 0; i < stones.Length;)
        {
            int pick = await Between($"Stone {i + 1} of {stones.Length}. What happened?", stones[i].True, stones[i].Kind);
            if (pick == ChoicePanel.Abandoned)
                return Outcome.Unfinished;
            if (pick == 0)
            {
                AudioManager.PlayVaried(Sfx.FootstepDirtA, -7f, 0.95f, 0.02f);
                AudioManager.Play(Sfx.WordChime, -9f, 1f + 0.12f * i);
                i++;
                continue;
            }
            AudioManager.Play(Sfx.BridgeCreak, -9f, 1.3f);
            _maze.StoryDim = 0.8f;
            if (++strayed >= 2)
            {
                await Speak(R, "I'll look after this. In mine, she comes home.");
                await TakeFragmentAsync("regret");
                return Outcome.Lost;
            }
            await Speak(R, "Yes! See? See how easy it would have been?");
            await Mara("The hedges just moved. It doesn't like being told that. …From the beginning, then.");
            i = 0;
        }

        await Speak(R, "I was happy. That's the part I can't— it was a nice afternoon. I was having a nice afternoon.");
        await Mara("You're allowed to have had it.");
        await Speak(R, "Am I?");
        await Mara("It was a book and a warm kitchen. It wasn't a crime. It was just the wrong day for it.");
        Soothe("regret");
        await Mara("She's stopped. I don't think her feet have ever been still before.");
        return Outcome.Won;
    }

    // ------------------------------------------------------------- 5. Sadness

    private async Task<Outcome> SadnessAsync(bool again)
    {
        const string S = "Sadness";
        if (!again && !Has(SadnessMovedFlag))
        {
            await Mara("Hey.");
            await Wait(0.8f);
            await Mara("I can fix the swing. I've got a hammer.");
            await Wait(0.8f);
        }
        else
        {
            await Mara("There you are. …I'm not going to say anything clever this time.");
        }
        if (!await ChoicePanel.OfferVerb(_maze, "She doesn't turn round.", "G  ·  Anchor — sit down and stay", Key.G))
            return Outcome.Unfinished;
        GS.RegisterVerbUsed(MemoryVerb.Anchor);

        bool childCame = false;
        int left = await ChoicePanel.AskWhileStaying(_maze, "",
            ["Tell her it will be all right", "Tell her to get up", "Leave quietly"], 40f, t =>
            {
                _maze.StoryDim = 0.6f * (1f - t);
                if (t > 0.72f && !childCame)
                {
                    childCame = true;
                    ShowChild("child_sit", _people["sadness"].Position + new Vector2(0.55f, 0.15f), 0.22f);
                    AudioManager.PlayVaried(Sfx.FootstepDirtB, -16f, 1.3f, 0.02f);
                }
            });
        if (!Here() || left == ChoicePanel.Abandoned)
            return Outcome.Unfinished;

        if (left != ChoicePanel.TimeRanOut)
        {
            HideChild();
            await Mara(left switch
            {
                0 => "It's going to be all right. …No. She didn't believe that either.",
                1 => "Come on. Up you get. …Oh. That's what everybody said.",
                _ => "I'll just— I'll give her some room.",
            });
            _maze.StoryDim = 0.85f;
            if (Has(SadnessMovedFlag))
            {
                await Mara("She doesn't say anything. My hand is empty. I didn't feel it go.");
                await TakeFragmentAsync("sadness");
                return Outcome.Lost;
            }
            GS.SetFlag(SadnessMovedFlag, save: false);
            _people["sadness"].Position = _maze.Spot("SadnessAgain", new Vector2(13.5f, 9.5f));
            _maze.LookAt(_people["sadness"].Position, SeatedHeight * 0.78f);
            await Mara("She's got up and gone further in. She wasn't asking for anything. That was the whole of what she was asking for.");
            return Outcome.Unfinished;
        }

        await Speak(S, "…Everyone always goes to put the kettle on.");
        await Mara("I know.");
        await Speak(S, "You didn't.");
        await Mara("No kettle.");
        Soothe("sadness");
        await Speak(S, "Will you come back?");
        await Mara("Every October. And some Tuesdays. I won't stay, though. I'm going to visit you, and then I'm going to go home.");
        HideChild();
        return Outcome.Won;
    }

    // --------------------------------------------------------------- 6. Anger

    private async Task<Outcome> AngerAsync(bool again)
    {
        const string A = "Anger";
        AudioManager.Play(Sfx.HedgeTear, -3f);
        if (!again)
        {
            await Speak(A, "Ten minutes! She could have waited TEN MORE MINUTES!");
            await Mara("Don't.");
            await Speak(A, "Say it! You've thought it every single night! Whose coat was it, Mara? Whose legs? Who opened that gate?");
            await Mara("She was fourteen.");
            await Speak(A, "AND I WAS TWENTY-TWO! I was twenty-two, and it was a railing, and somebody should have mended the bloody RAILING!");
        }
        else
        {
            await Speak(A, "Back for more? Try not LYING this time!");
        }
        if (!await ChoicePanel.OfferVerb(_maze, "She is waiting for Mara to say it out loud.",
                "R  ·  Release — let it out", Key.R))
            return Outcome.Unfinished;
        GS.RegisterVerbUsed(MemoryVerb.Release);

        (string Says, string True, string Deny)[] charges =
        [
            ("You're angry at THEM.", "They never said it was my fault. They should have. Or they should have said it wasn't.", "Mum and Dad did their best."),
            ("You're angry at YOURSELF.", "Every day. It's the only thing I'm never late for.", "I've made my peace with it."),
            ("You're angry at HER.", "I'm furious with her. I've been furious for twelve years, and too ashamed to say so.", "How could I be?"),
        ];
        int denied = 0;
        for (int i = 0; i < charges.Length;)
        {
            int pick = await Between(charges[i].Says, charges[i].True, charges[i].Deny);
            if (pick == ChoicePanel.Abandoned)
                return Outcome.Unfinished;
            if (pick == 0)
            {
                AudioManager.Play(Sfx.WordChime, -7f, 1.3f - 0.14f * i);
                _maze.StoryDim = Mathf.Max(0f, _maze.StoryDim - 0.2f);
                i++;
                continue;
            }
            AudioManager.Play(Sfx.CorruptionGlitch, -7f, 0.8f);
            _maze.StoryDim = 0.85f;
            if (++denied >= 2)
            {
                await Speak(A, "Fine! Lie to me! Lie to HER!");
                await TakeFragmentAsync("anger");
                return Outcome.Lost;
            }
            await Speak(A, "LIAR! Say it PROPERLY!");
        }

        await Speak(A, "…That's it? You said it, and nothing fell down?");
        await Mara("Nothing fell down.");
        Soothe("anger");
        await Speak(A, "I love her.");
        await Mara("I know. That's what you're made of. I should have noticed.");
        return Outcome.Won;
    }

    // -------------------------------------------------------- lost and found

    private static readonly Dictionary<string, int> FirstTaken = new()
    {
        ["guilt"] = 4,   // The Unsent Apology
        ["regret"] = 5,  // The Last Afternoon
        ["sadness"] = 1, // The Photograph
        ["anger"] = 3,   // The Hallway Sentence
    };

    /// <summary>Her own piece first, then one of the two nobody owns. Two at
    /// most, and never one that is already gone.</summary>
    private static int NextToTake(string who)
    {
        int taken = 0;
        for (int i = 0; i < GameState.MaxShards; i++)
            if (Has(TookFlag(who, i)))
                taken++;
        if (taken >= 2)
            return -1;
        foreach (int fragment in new[] { FirstTaken[who], 0, 2 })
        {
            if (!GS.IsFragmentLost(fragment) && !Has(TookFlag(who, fragment)))
                return fragment;
        }
        return -1;
    }

    private async Task TakeFragmentAsync(string who)
    {
        int fragment = NextToTake(who);
        if (fragment < 0 || !GS.LoseFragment(fragment))
        {
            await Mara("There's nothing else of mine she wants. That's almost worse.");
            return;
        }
        GS.SetFlag(TookFlag(who, fragment), save: false);
        AudioManager.Play(Sfx.MemoryShatter, -13f, 1.3f);
        GS.Toast($"Lost: {GameState.ShardTitles[fragment]}. {GS.FragmentsInHand} of {GameState.MaxShards} left.");
        await Wait(0.6f);
        await Mara("No— that's mine. Give it— …She's put it where I can't see. I'll have to come back. I'll have to do better than that.");
        if (Has(ChildMetFlag))
            await Child("I saw! I saw where it went! " + ClueFor(fragment));
    }

    private static int ReturnWhatSheTook(string who)
    {
        int back = 0;
        for (int i = 0; i < GameState.MaxShards; i++)
        {
            if (!Has(TookFlag(who, i)))
                continue;
            GS.ClearFlag(TookFlag(who, i), save: false);
            if (GS.RegainFragment(i))
                back++;
        }
        return back;
    }

    /// <summary>Where the child hides each fragment. A fragment always goes to
    /// the same place, so a clue stays true however many are missing.</summary>
    private static string PlaceFor(int fragment) => fragment switch
    {
        3 or 4 => "lamp",
        0 or 5 => "wheelbarrow",
        _ => "can",
    };

    private static string ClueFor(int fragment) => PlaceFor(fragment) switch
    {
        "lamp" => "It's under the thing that forgot how to be the moon.",
        "wheelbarrow" => "It's having a ride, and it isn't going anywhere.",
        _ => "It's in the elephant that can't stand up.",
    };

    /// <summary>Looking properly at the lamp, the barrow or the can. True when
    /// something was hidden there.</summary>
    public bool TryFindAt(string place)
    {
        if (_busy || !Has(ChildMetFlag) || Has(SealedFlag))
            return false;
        int fragment = GS.LostFragments().FindIndex(f => PlaceFor(f) == place);
        if (fragment < 0)
            return false;
        fragment = GS.LostFragments()[fragment];
        Run(async () =>
        {
            AudioManager.Play(Sfx.PhotoPickup, -8f, 1.05f);
            await Mara(place switch
            {
                "lamp" => "Under the lamp. Wrapped in a leaf, with a bow made of grass. …Eleven. I counted to eleven.",
                "wheelbarrow" => "In with last year's leaves. She's tucked it in. She's given it a pillow.",
                _ => "In the watering can. Of course it's an elephant. How did I ever stop seeing that?",
            });
            foreach (string who in Emotions)
                GS.ClearFlag(TookFlag(who, fragment), save: false);
            GS.RegainFragment(fragment);
            AudioManager.Play(Sfx.ShardCollect, -6f);
            GS.Toast($"Found: {GameState.ShardTitles[fragment]}. {GS.FragmentsInHand} of {GameState.MaxShards}.");
            GS.SaveGame("found a hidden fragment");
        });
        return true;
    }

    // ----------------------------------------------------------- 3. the child

    private async Task MeetChildAsync()
    {
        Vector2 lamp = _maze.Spot("Lamp", new Vector2(17.5f, 9.3f));
        // Half behind the post, on whichever side Mara can see from here.
        Vector2 across = (lamp - _maze.PlayerPosition).Normalized().Orthogonal() * 0.24f;
        ShowChild("child", _maze.CanSee(lamp + across) ? lamp + across : lamp - across);
        _maze.LookAt(_child.Position, _child.HeightUnits * 0.78f);
        AudioManager.Play(Sfx.ChildGiggle, -3f, 1.03f);
        await Mara("A paper crown. And behind the lamp post, one red boot.");
        await Child("You're not looking properly. You have to count first.");
        await Mara("Who are you?");
        await Child("That's a boring question. Count to eleven.");
        await Mara("Why eleven?");
        await Child("Because ten's for babies.");
        await Mara("It was you. Behind me. The whole time.");
        Save(ChildMetFlag, "met the child in the maze");
        var lost = GS.LostFragments();
        if (lost.Count == 0)
        {
            await Child("You've still got all yours. Show-off.");
        }
        else
        {
            await Child("She took one of yours. I took it back, and I hid it. That's the game.");
            await Child(ClueFor(lost[0]));
        }
        ShowChild("child_run", _child.Position);
        await Wait(0.35f);
        HideChild();
    }

    // --------------------------------------------- 7. are you allowed to be happy

    private async Task LastQuestionAsync()
    {
        ShowChild("child_sit", _maze.Spot("ChildEnd", new Vector2(10.5f, 2.5f)), 0.22f);
        _maze.LookAt(_child.Position, _child.HeightUnits * 0.78f);
        await Mara("Her boots are on the wrong feet. I used to do that on purpose.");
        await Mara("I know who you are now. You're me.");
        _nameKnown = true;
        await Child("You took ages.");
        await Mara("Why eight? Why this one?");
        ShowChild("child_crown", _child.Position);
        await Child("Because of today! Dad's bringing the baby home. I made a crown. I made her one too, but it's only little.");
        await Mara("…That's the best day I ever had.");
        await Child("I know. You put me in here so nobody could get at it.");

        int answer = await ChoicePanel.Ask(_maze, "“Are you allowed to be happy yet?”", "Yes.", "Not yet.", "I don't know.");
        if (answer < 0)
            return;
        await Child(answer switch
        {
            0 => "Finally. Hold my hand, then.",
            1 => "Okay. I'll wait at the door. I'm good at it. I'm not cross.",
            _ => "That's better than last time. Last time you didn't even come.",
        });
        GS.SetFlag(answer switch { 0 => AnswerYesFlag, 1 => AnswerNotYetFlag, _ => AnswerUnsureFlag }, save: false);
        if (GS.LostFragmentCount == 0)
        {
            await Child("You didn't lose any. So you can carry hers. Don't squash it.");
            GS.SetFlag(CrownFlag, save: false);
        }
        else
        {
            await Child(GS.LostFragmentCount == 1
                ? "You're still missing one. You can go and look. I'd go and look."
                : $"You're still missing {GS.LostFragmentCount}. You can go and look. I'd go and look.");
        }
        ShowChild("child", _child.Position);
        Save(AnsweredFlag, "the way out of the maze is open");
        GS.Toast("The northern opening is clear.");
    }

    /// <summary>Called by the last room, once she is really in it.</summary>
    public static void Seal()
    {
        if (!Has(SealedFlag))
            GS?.SetFlag(SealedFlag, save: false);
    }
}
