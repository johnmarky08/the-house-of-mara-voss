using System;
using System.Threading.Tasks;
using Godot;

public partial class SceneManager : Node
{
	public static SceneManager Instance { get; private set; }
	public static bool IsChanging { get; private set; }
	private static string _pendingScenePath;
	private static string _directScenePath;

	/// <summary>A scene change held back while GameUI plays a just-earned
	/// fragment's moment (hand, showcase, bag). GameUI resumes it via
	/// <see cref="ResumeDeferredSceneChange"/> when the bag closes over it.</summary>
	private static string _deferredScenePath;

	/// <summary>One-shot pass set when Mara has just been asked "leave
	/// anyway?" about a practical thing left behind, and answered yes.</summary>
	private static bool _leavePromptBypass;

	/// <summary>Fired after a scene has been swapped in (before fade-in completes).
	/// GameState uses it for music, objectives and autosave.</summary>
	public static event System.Action<string> SceneChanged;

	/// <summary>Path of the currently loaded sub-scene ("" before the first load).</summary>
	public static string CurrentScenePath { get; private set; } = string.Empty;

	/// <summary>
	/// Reverse navigation by scene file name: puzzle close-ups step back to
	/// their room ("Step Back"), each room steps back to the previous room.
	/// Forward travel stays gated by the in-world arrows/drawers as authored;
	/// this only adds the way back.
	/// </summary>
	private static readonly System.Collections.Generic.Dictionary<string, (string Target, string Label)> BackTargets = new()
	{
		// The kitchen once had no way back — the house had moved the
		// hallway. It relents for one small reason: a hairpin sleeping
		// in a nightstand drawer is allowed to be fetched.
		["room_1.tscn"] = ("res://scenes/world/bedroom_prologue.tscn", "← Previous Room"),
		["room_1_puzzle.tscn"] = ("res://scenes/world/room_1.tscn", "← Go Back"),
		["room_2.tscn"] = ("res://scenes/world/room_1.tscn", "← Previous Room"),
		["kitchen_cabinet.tscn"] = ("res://scenes/world/room_1.tscn", "← Go Back"),
		["room_2_puzzle.tscn"] = ("res://scenes/world/room_2.tscn", "← Go Back"),
		["difference_investigation.tscn"] = ("res://scenes/world/room_2_puzzle.tscn", "← Go Back"),
		["room_3.tscn"] = ("res://scenes/world/room_2.tscn", "← Previous Room"),
		["jar_closeup.tscn"] = ("res://scenes/world/room_3.tscn", "← Go Back"),
		["room_4.tscn"] = ("res://scenes/world/room_3.tscn", "← Previous Room"),
		["Room_4_puzzle.tscn"] = ("res://scenes/world/room_4.tscn", "← Go Back"),
		["flashback_landing.tscn"] = ("res://scenes/world/room_4.tscn", "← Go Back"),
		["room_5.tscn"] = ("res://scenes/world/room_4.tscn", "← Previous Room"),
		["apartment_now.tscn"] = ("res://scenes/world/room_5.tscn", "← Go Back"),
		["vent_crawl.tscn"] = ("res://scenes/world/room_5.tscn", "← Go Back"),
		["basement.tscn"] = ("res://scenes/world/room_5.tscn", "← Go Back Up"),
		["breaker_box.tscn"] = ("res://scenes/world/basement.tscn", "← Go Back"),
		["room_6.tscn"] = ("res://scenes/world/room_5.tscn", "← Previous Room"),
		["bridge_repair.tscn"] = ("res://scenes/world/room_6.tscn", "← Back to the Garden"),
		["room_7.tscn"] = ("res://scenes/world/hedge_maze.tscn", "← Back to the Maze"),
	};

	/// <summary>Where "step back" leads from <paramref name="scenePath"/>, if anywhere.</summary>
	public static bool TryGetBackTarget(string scenePath, out string targetPath, out string label)
	{
		targetPath = string.Empty;
		label = string.Empty;
		if (string.IsNullOrEmpty(scenePath))
			return false;

		int slash = scenePath.LastIndexOf('/');
		string fileName = slash >= 0 ? scenePath.Substring(slash + 1) : scenePath;
		if (!BackTargets.TryGetValue(fileName, out var entry))
			return false;

		targetPath = entry.Target;
		label = entry.Label;
		return true;
	}


	[ExportCategory("Scene Manager Variables")]
	[Export] public NodePath SceneRootPath = "../Control/SubViewportContainer/SubViewport";
	[Export] public NodePath FadeRectPath = "../Control/FadeRect";
	[Export(PropertyHint.Range, "0.05,2.0,0.05")] public float FadeDuration = 0.25f;

	private Node _sceneRoot;
	private ColorRect _fadeRect;

	public Node CurrentScene { get; private set; }

	public override void _Ready()
	{
		Instance = this;
		IsChanging = false;
		_sceneRoot = GetNodeOrNull(SceneRootPath);
		_fadeRect = GetNodeOrNull<ColorRect>(FadeRectPath);

		if (_sceneRoot == null)
			Logger.Error($"SceneManager could not resolve SceneRootPath: {SceneRootPath}");


		if (_fadeRect == null)
			Logger.Error($"SceneManager could not resolve FadeRectPath: {FadeRectPath}");
		else
		{
			var color = _fadeRect.Color;
			color.A = 1.0f;
			_fadeRect.Color = color;
			_fadeRect.Visible = true;
			_fadeRect.MouseFilter = Control.MouseFilterEnum.Ignore;
		}

		Logger.Info("Initializing Scene Manager...");

		if (!string.IsNullOrWhiteSpace(_pendingScenePath))
		{
			string pendingScenePath = _pendingScenePath;
			_pendingScenePath = null;
			ChangeScene(pendingScenePath);
		}
	}

	/// <summary>A run was started or loaded from the menu: forget where the
	/// previous session stood, so its last room cannot turn the first scene
	/// of this one into a hallway walk.</summary>
	public static void BeginRunAt(string scenePath) => CurrentScenePath = scenePath ?? string.Empty;

	public override void _ExitTree()
	{
		// The room is freed along with this manager (quit to menu). Let go
		// of it so per-frame HUD code never touches a disposed scene.
		CurrentScene = null;
	}

	/// <summary>Going on to the next room is walked (hold W). Going back is
	/// not: the walk only ever shows the way forward, so the way back is a
	/// few footsteps in the dark between two rooms. The
	/// seen flags reserve spoken lines for first forward crossings
	/// and shorten the road. Centralised here so that *how* she leaves — Leave
	/// button, Step Back, an in-world arrow, a door — no longer
	/// decides whether the walk happens.</summary>
	private static bool _walkingBack;

	private static string ApplyFirstDepartureJourney(string scenePath)
	{
		var gs = GameState.Instance;
		if (gs == null)
			return scenePath;

		_walkingBack = false;
		string from = FileNameOf(CurrentScenePath);
		string to = FileNameOf(scenePath);

		// A developer jump names the exact scene it wants. Do not
		// turn it into a neighbouring-room walk on the way there.
		if (!string.IsNullOrWhiteSpace(_directScenePath) && scenePath == _directScenePath)
		{
			if (to == "hedge_maze.tscn")
				HedgeMaze.ArmEntry(fromNorth: false);
			return scenePath;
		}

		// The porch stop is gone. Any older deferred request or save
		// still naming it belongs on the far side of the bridge now,
		// inside the hedge walls that replaced it.
		if (to == "porch_447.tscn")
		{
			HedgeMaze.ArmEntry(fromNorth: false);
			return "res://scenes/world/hedge_maze.tscn";
		}
		if (to == "journey_to_porch.tscn")
			return "res://scenes/world/journey_to_hedge_maze.tscn";
		if (to == "hedge_maze.tscn")
			HedgeMaze.ArmEntry(fromNorth: from == "room_7.tscn");

		string journey = null;
		if (to == "room_2.tscn" && (from == "room_1.tscn" || from == "room_1_puzzle.tscn"))
			journey = "journey_to_room_2.tscn";
		else if (to == "room_3.tscn" && (from == "room_2.tscn" || from == "room_2_puzzle.tscn"))
			journey = "journey_to_room_3.tscn";
		else if (to == "room_4.tscn" && (from == "room_3.tscn" || from == "jar_closeup.tscn"))
			journey = "journey_to_room_4.tscn";
		else if (to == "hedge_maze.tscn" && from == "room_6.tscn")
			journey = "journey_to_hedge_maze.tscn";

		// Walked every time now, at her own pace: the seen flags
		// reserve spoken lines for first forward crossings (and a
		// shorter road) inside the journey itself.
		if (journey != null)
			return "res://scenes/world/" + journey;

		// The neighbouring exception is the three-key brass door.
		// It is itself the threshold between Rooms 4 and 5, with no
		// further hallway folded inside it: opening it takes Mara
		// through at once, in either direction, blackout included.
		// An already-unlocked door therefore never replays a walk.

		_walkingBack = (from, to) is
			("room_2.tscn" or "room_2_puzzle.tscn", "room_1.tscn" or "room_1_puzzle.tscn") or
			("room_3.tscn", "room_2.tscn" or "room_2_puzzle.tscn") or
			("room_4.tscn", "room_3.tscn");
		return scenePath;
	}

	private static string FileNameOf(string scenePath)
	{
		if (string.IsNullOrEmpty(scenePath))
			return string.Empty;
		int slash = scenePath.LastIndexOf('/');
		return slash >= 0 ? scenePath.Substring(slash + 1) : scenePath;
	}

	/// <summary>Arm a one-shot exact scene load for a developer
	/// jump. Kept separate from ChangeSceneDirect so the main menu
	/// can arm it before the GameManager root (and this manager's
	/// instance) exist.</summary>
	public static void ArmDirectSceneChange(string scenePath)
	{
		if (string.IsNullOrWhiteSpace(scenePath))
			return;
		_directScenePath = scenePath;
		_leavePromptBypass = true;
	}

	/// <summary>Load exactly the named scene, without the usual
	/// neighbouring-room journey substitution or leave prompt.</summary>
	public static void ChangeSceneDirect(string scenePath)
	{
		ArmDirectSceneChange(scenePath);
		ChangeScene(scenePath);
	}

	public static async void ChangeScene(string scenePath)
	{
		if (string.IsNullOrWhiteSpace(scenePath))
			return;

		if (Instance == null)
		{
			Logger.Debug($"SceneManager Instance is null, deferring scene path: {scenePath}");
			_pendingScenePath = scenePath;
			return;
		}

		scenePath = ApplyFirstDepartureJourney(scenePath);

		// A fragment just earned gets its moment before the house moves
		// on: hold this request; GameUI resumes it once the fragment
		// is in the bag. (No waiting loops — the request simply waits.)
		if (GameUI.Instance != null && GameUI.Instance.IsHeldMomentPending())
		{
			_deferredScenePath = scenePath;
			Logger.Debug($"Scene change held for a fragment moment: {scenePath}");
			return;
		}

		// A fragment alone is enough to leave a room by — but before the
		// house lets her walk out light, Mara gets one honest chance to
		// say "maybe I should take a look around more." GameUI asks;
		// her answer resumes or shelves this exact request.
		if (!_leavePromptBypass && GameState.Instance != null && GameUI.Instance != null &&
		    GameState.Instance.TryGetLeavePrompt(CurrentScenePath, scenePath, out string leaveRoom) &&
		    GameUI.Instance.BeginLeavePrompt(leaveRoom))
		{
			_deferredScenePath = scenePath;
			Logger.Debug($"Scene change held for a leave-anyway prompt: {scenePath}");
			return;
		}
		_leavePromptBypass = false;
		_deferredScenePath = null; // explicit travel supersedes a held request

		while (IsChanging)
			await Instance.ToSignal(Instance.GetTree(), SceneTree.SignalName.ProcessFrame);

		IsChanging = true;

		try
		{
			await Instance.LoadScene(scenePath);
			await Instance.FadeIn();
		}
		catch (Exception ex)
		{
			Logger.Error($"Scene change failed: {ex.Message}\nStackTrace: {ex.StackTrace}");
		}
		finally
		{
			IsChanging = false;
		}
	}

	/// <summary>Called by GameUI when Mara answers "leave anyway": the held
	/// change proceeds, and the prompt is not asked twice about it.</summary>
	public static void ConfirmDeferredLeave()
	{
		if (string.IsNullOrWhiteSpace(_deferredScenePath))
			return;
		string next = _deferredScenePath;
		_deferredScenePath = null;
		_leavePromptBypass = true;
		ChangeScene(next);
	}

	/// <summary>Called by GameUI when Mara decides to look around a little
	/// more instead: the held change is simply forgotten.</summary>
	public static void CancelDeferredLeave()
	{
		_deferredScenePath = null;
	}

	/// <summary>Called by GameUI the moment a held fragment lands in the
	/// bag: if a scene change was held for it, finally let the house move.</summary>
	public static void ResumeDeferredSceneChange()
	{
		if (string.IsNullOrWhiteSpace(_deferredScenePath))
			return;
		string next = _deferredScenePath;
		_deferredScenePath = null;
		ChangeScene(next);
	}

	private async Task LoadScene(string scenePath)
	{
		if (_sceneRoot == null)
			Logger.Error("_sceneRoot is null in LoadScene");

		if (CurrentScene != null)
		{
			await FadeOut();
			if (_walkingBack)
				await WalkBackSteps();
			_sceneRoot.RemoveChild(CurrentScene);
			CurrentScene.QueueFree();
			CurrentScene = null;
		}

		CurrentScene = await BuildScene(scenePath);
		_sceneRoot.AddChild(CurrentScene);
		CurrentScenePath = scenePath;
		if (_directScenePath == scenePath)
			_directScenePath = null;
		SceneChanged?.Invoke(scenePath);
	}

	/// <summary>Godot 4.8 can, very rarely, fail to hand a loaded room to C#
	/// (godotengine/godot#112067). Asking again a frame later works.</summary>
	private async Task<Node> BuildScene(string scenePath)
	{
		for (int tries = 0; tries < 3; tries++)
		{
			try
			{
				if (GD.Load<PackedScene>(scenePath)?.Instantiate() is { } scene)
					return scene;
			}
			catch (InvalidOperationException e)
			{
				Logger.Warning("Room did not load, trying again: " + e.Message);
			}
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		}
		throw new Exception("Could not load scene at path: " + scenePath);
	}

	private async Task FadeOut()
	{
		if (_fadeRect == null)
			return;

		Tween tween = CreateTween();
		tween.TweenProperty(_fadeRect, "color:a", 1.0f, FadeDuration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	/// <summary>The way back to an earlier room: heard, not shown.</summary>
	private async Task WalkBackSteps()
	{
		_walkingBack = false;
		for (int i = 0; i < 3; i++)
		{
			AudioManager.PlayVaried(i % 2 == 0 ? Sfx.FootstepCarpetA : Sfx.FootstepCarpetB, -11f, 1f, 0.04f);
			await ToSignal(GetTree().CreateTimer(0.3f), SceneTreeTimer.SignalName.Timeout);
		}
	}

	private async Task FadeIn()
	{
		if (_fadeRect == null)
			return;

		Tween tween = CreateTween();
		tween.TweenProperty(_fadeRect, "color:a", 0.0f, FadeDuration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}
}
