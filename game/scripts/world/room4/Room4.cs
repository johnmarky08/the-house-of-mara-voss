using System.Threading.Tasks;
using Godot;

public partial class Room4 : Node2D
{
	[ExportCategory("Door Transition")]
	[Export(PropertyHint.File, "*.tscn")] public string DoorTargetScenePath = "res://scenes/world/Room_4_puzzle.tscn";
	[Export] public NodePath DoorClickAreaPath = "Door/Area2D";

	[Export] public float HoverPaddingPixels = 14f;
	[Export] public Vector2 HoverLabelNudge = new Vector2(3f, -14f);
	private const string HoverFontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";

	private string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";


	private static readonly string[] HoverWords =
	[
		"She",
		"would",
		"have",
		"loved",
		"to",
		"see",
		"how",
		"far",
		"you've",
		"come."
	];

	private static readonly string[] PictureNodePaths =
	[
		"Pic 1",
		"Pic 2",
		"Pic 3",
		"Pic 4",
		"Pic 5",
		"Pic 6",
		"Pic 7",
		"Pic 8",
		"Pic 9",
		"Pic 10"
	];

	private static readonly Vector2[] HoverLabelOffsets =
	[
		new Vector2(2f, 83f),
		new Vector2(97f, 98f),
		new Vector2(10f, -17f),
		new Vector2(75f, 1f),
		new Vector2(125f, 18f),
		new Vector2(171f, 29f),
		new Vector2(-159f, 102f),
		new Vector2(-64f, 104f),
		new Vector2(11f, 109f),
		new Vector2(75f, 112f)
	];

	private static readonly float[] HoverPaddingByIndex =
	[
		44f,
		40f,
		14f,
		14f,
		14f,
		14f,
		14f,
		14f,
		14f,
		14f
	];

	private int _currentHoveredIndex = -1;
	private Label _runtimeHoverLabel;
	private Tween _hoverTween;
	private int _currentSequenceIndex = 0;
	private AnimatedSprite2D _doorAnimation;
	private Area2D _doorClickArea;
	private Area2D _mirrorCollisionArea;
	private Area2D _drawerCollisionArea;
	private Area2D _pic11Area;
	private Area2D _pic12Area;
	private bool _mirrorBusy;
	private bool _framesBusy;
	private bool _drawerBusy;

	private const string FlashbackScenePath = "res://scenes/world/flashback_landing.tscn";
	private const string Room5ScenePath = "res://scenes/world/room_5.tscn";
	private const string DoorOpenedFlag = "room4_door_opened";
	private const string DoorwayLinesSeenFlag = "room4_doorway_lines_seen";
	private bool _doorUnlocked = false;
	private bool _doorBusy;
	private Label _sentenceLabel;
	private CanvasLayer _sentenceLayer;
	private bool _echoHintShown;
	private bool _echoUseRegistered;
	private bool _wasEchoArmed;
	private bool _echoArmLessonShown;
	private bool _echoOutOfOrderHintShown;
	private static readonly Vector2 SentencePosition = new Vector2(216, 500);

	public override void _Ready()
	{
		EnsureRuntimeHoverLabel();
		SetProcess(true);
		HideRuntimeLabel(true);

		_doorAnimation = GetNodeOrNull<AnimatedSprite2D>("Door");
		if (_doorAnimation != null)
			_doorAnimation.Visible = false;

		_mirrorCollisionArea = GetNodeOrNull<Area2D>("Mirror/Mirror");
		if (_mirrorCollisionArea != null)
			_mirrorCollisionArea.InputPickable = true;

		// In the scene the clickable area is the parent and the sprite its
		// child of the same name; looking for the child left the drawer dead.
		_drawerCollisionArea = GetNodeOrNull<Area2D>("Drawer");
		if (_drawerCollisionArea != null)
			_drawerCollisionArea.InputPickable = true;

		// Pic 11 and Pic 12 were always on this wall with nothing to say:
		// the two frames Mara turned to the wall. Now they are the hallway's
		// third kept thing, beside the mirror and the drawer.
		_pic11Area = GetNodeOrNull<Area2D>("Pic 11");
		if (_pic11Area != null)
			_pic11Area.InputPickable = true;
		_pic12Area = GetNodeOrNull<Area2D>("Pic 12");
		if (_pic12Area != null)
			_pic12Area.InputPickable = true;

		_doorClickArea = GetNodeOrNull<Area2D>(DoorClickAreaPath);
		if (_doorClickArea == null)
			Logger.Error("[ Room4 ] Door click area not found at path: " + DoorClickAreaPath);

		_sentenceLayer = GetNodeOrNull<CanvasLayer>("SentenceLayer");
		if (_sentenceLayer == null)
		{
			_sentenceLayer = new CanvasLayer
			{
				Name = "SentenceLayer"
			};
			AddChild(_sentenceLayer);
		}

		_sentenceLabel = GetNodeOrNull<Label>("SentenceLabel");
		if (_sentenceLabel == null)
		{
			_sentenceLabel = new Label
			{
				Name = "SentenceLabel",
				Position = SentencePosition,
				Text = string.Empty,
				Visible = true,
				CustomMinimumSize = new Vector2(720, 60),
				ZIndex = 4096  // Fixed: was 10000, Godot max is 4096
			};
			_sentenceLayer.AddChild(_sentenceLabel);
		}

		if (_sentenceLabel != null)
		{
			_sentenceLabel.AddThemeColorOverride("font_color", Colors.White);
			var font = ResourceLoader.Load<FontFile>(HoverFontPath);
			if (font != null)
				_sentenceLabel.AddThemeFontOverride("font", font);
			_sentenceLabel.AddThemeFontSizeOverride("font_size", 36);
			_sentenceLabel.HorizontalAlignment = HorizontalAlignment.Center;
			_sentenceLabel.VerticalAlignment = VerticalAlignment.Top;
			_sentenceLabel.Position = SentencePosition;
			_sentenceLabel.Visible = true;
			_sentenceLabel.Modulate = Colors.White;
			_sentenceLabel.AutowrapMode = TextServer.AutowrapMode.Word;
			_sentenceLabel.Size = new Vector2(720, 60);
		}

		RestoreCompletedState();
		_ = MaybePlayHallwayLessonAsync();
	}

	private async Task MaybePlayHallwayLessonAsync()
	{
		const string lessonFlag = "story_lesson_room4_hallway_echo";
		var gs = GameState.Instance;
		if (gs == null || gs.HasFlag(lessonFlag) || gs.HasFlag("room4_sentence_complete") || gs.IsShardRecovered(3))
			return;

		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!GodotObject.IsInstanceValid(this))
			return;

		Dialogue.BeginInputBlock(this);
		try
		{
			await Dialogue.ShowText(this, "These photos have words on them. Together they make one sentence. It's something Mum said to me, right here.", 5.5f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "I can see the words, but I can't hear her say them. Maybe if I listen in the right order...", 5.0f, HoverFontPath, 24);
		}
		finally
		{
			Dialogue.EndInputBlock(this);
		}

		if (GodotObject.IsInstanceValid(this))
		{
			gs.SetFlag(lessonFlag, save: false);
			gs.SaveGame("story lesson: hallway Echo");
		}
	}

	private void RestoreCompletedState()
	{
		var gs = GameState.Instance;
		if (gs == null || (!gs.HasFlag("room4_sentence_complete") && !gs.IsShardRecovered(3)))
			return;

		gs.SetFlag("room4_sentence_complete", save: false);
		_currentSequenceIndex = HoverWords.Length;
		_doorUnlocked = true;
		if (_doorAnimation != null)
		{
			_doorAnimation.Visible = true;
			var animations = _doorAnimation.SpriteFrames?.GetAnimationNames();
			if (animations != null && animations.Length > 0)
			{
				_doorAnimation.Animation = animations[0];
				_doorAnimation.Frame = Mathf.Max(0, _doorAnimation.SpriteFrames.GetFrameCount(animations[0]) - 1);
			}
		}
	}

	private void CompleteSentence()
	{
		_currentSequenceIndex = HoverWords.Length;
		GameState.Instance?.SetFlag("room4_sentence_complete");
		GameState.Instance?.UnlockClue("hallway_sentence");
		GameState.Instance?.CollectShard(3);
		GameState.Instance?.MarkRoomCompleted("Room4");
		MemoryVerbSystem.Cancel(silent: true);
		FadeSentence();
		TriggerDoorAnimation();
		_ = TeachAnchorAsync();
	}

	/// <summary>The whole sentence stands there long enough to be read once.</summary>
	private void FadeSentence()
	{
		if (_sentenceLabel == null)
			return;
		var tween = CreateTween();
		tween.TweenInterval(3.5f);
		tween.TweenProperty(_sentenceLabel, "modulate:a", 0f, 1.2f);
		tween.TweenCallback(Callable.From(() => _sentenceLabel.Visible = false));
	}

	private async Task TeachAnchorAsync()
	{
		const string lessonFlag = "story_lesson_anchor_awakens";
		var gs = GameState.Instance;
		if (gs == null || gs.HasFlag(lessonFlag))
			return;

		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!GodotObject.IsInstanceValid(this))
			return;

		Dialogue.BeginInputBlock(this);
		try
		{
			await Dialogue.ShowText(this, "\"She would have loved to see how far you've come.\" I'd forgotten Mum said that. It makes me feel steady.", 5.5f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "If I hold on to one true thing, everything else stops spinning. Anchor. That's what I'll call it.", 5.0f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "There's a door at the end of the hall now.", 4.5f, HoverFontPath, 24);
		}
		finally
		{
			Dialogue.EndInputBlock(this);
		}

		if (GodotObject.IsInstanceValid(this))
		{
			gs.SetFlag(lessonFlag, save: false);
			gs.SaveGame("story lesson: Anchor awakens");
		}
	}

	private async void OnMirrorCollisionPressed()
	{
		if (_mirrorBusy)
			return;
		_mirrorBusy = true;
		try
		{
			bool facedBefore = RoomExamineTracker.HasObjectBeenFullyExamined("Room4", "Mirror");
			RoomExamineTracker.RecordExamine("Room4", "Mirror");
			AudioManager.Play(Sfx.Reveal, -12f, 0.8f);

			if (facedBefore)
			{
				// The second honest look: the mirror stops showing the
				// evening and lets Mara stand in it.
				await Dialogue.ShowText(this, "There's that woman again, sitting on the floor under a light. It's not a picture. It's a place. I think I can go in.", 6.0f, HoverFontPath, 22);
				await Dialogue.ShowText(this, "I lean closer. The glass feels like cold water.", 5.0f, HoverFontPath, 24);
				AudioManager.Play(Sfx.Reveal, -8f, 0.65f);
				SceneManager.ChangeScene(FlashbackScenePath);
				return;
			}

			await Dialogue.ShowText(this, "I can see the hallway behind me in the mirror. All the photos, and Ida in every one of them, looking away.", 6.0f, HoverFontPath, 20);
			await Dialogue.ShowText(this, "No, wait. The mirror is showing something else. It's this hallway, but on a different day.", 6.0f, HoverFontPath, 20);
			await Dialogue.ShowText(this, "That's not now. That's a long time ago.", 4.0f, HoverFontPath, 32);
			await Dialogue.ShowText(this, "There's a woman in the mirror. She's sitting on the floor.", 5.0f, HoverFontPath, 28);
			await Dialogue.ShowText(this, "She's under a light, waiting for someone. I think it's Mum. If I look again, maybe I can go in there.", 6.0f, HoverFontPath, 22);
		}
		finally
		{
			_mirrorBusy = false;
		}
	}

	private async void OnDrawerCollisionPressed()
	{
		if (_drawerBusy)
			return;
		_drawerBusy = true;
		try
		{
			bool facedBefore = RoomExamineTracker.HasObjectBeenFullyExamined("Room4", "HallDrawer");
			var gs = GameState.Instance;
			bool needsLockpickSet = gs != null && !gs.HasFlag("item_lockpick_set");
			RoomExamineTracker.RecordExamine("Room4", "HallDrawer");
			AudioManager.Play(Sfx.DrawerOpen, -7f);

			if (facedBefore && !needsLockpickSet)
			{
				gs?.RegisterRepeatExaminePenalty();
				await Dialogue.ShowText(this, "Just the blank keys. I already took the lockpicks.", 4.0f, HoverFontPath, 24);
				return;
			}

			if (!facedBefore)
			{
				await Dialogue.ShowText(this, "The drawer in the hall table. It sticks a bit. I always walked past it.", 5.0f, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "There's a ring of blank keys in here. Dad cut keys for half the town at this table.", 5.0f, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "One of them has a tag in Ida's writing: \"For when I'm taller.\" He never got to make it for her.", 6.0f, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
			}
			else
			{
				// A drawer faced before the roll existed gets this one
				// honest second look without a repeat-examine penalty.
				await Dialogue.ShowText(this, "I didn't look properly last time. There's something under the keys.", 5.0f, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
			}

			if (gs == null || gs.HasFlag("item_lockpick_set"))
				return;

			AudioManager.Play(Sfx.PhotoPickup, -9f, 0.92f);
			AudioManager.Play(Sfx.KeyType, -12f, 1.2f);
			await Dialogue.ShowText(this, "Something rolled up in cloth. Dad wrote on it: \"Mara, do not lose these.\"", 6.0f, HoverFontPath, 24);
			if (!GodotObject.IsInstanceValid(this)) return;
			await Dialogue.ShowText(this, "His lockpicks! Seven of them. I used to hold the lamp while he opened locks for people. I watched everything he did.", 6.0f, HoverFontPath, 24);
			if (!GodotObject.IsInstanceValid(this)) return;

			gs.SetFlag("item_lockpick_set", save: false);
			gs.UnlockClue("father_lockpicks");
			gs.Toast("You got Dad's Lockpicks. They are in your bag (B). Your Journal (J) tells you how to use them.");
		}
		finally
		{
			_drawerBusy = false;
		}
	}

	private async void OnTurnedFramesPressed(Area2D frameArea)
	{
		if (_framesBusy)
			return;
		_framesBusy = true;
		try
		{
			bool facedBefore = RoomExamineTracker.HasObjectBeenFullyExamined("Room4", "TurnedFrames");
			RoomExamineTracker.RecordExamine("Room4", "TurnedFrames");
			AudioManager.Play(Sfx.PhotoPickup, -8f);
			var pos = frameArea.GlobalPosition;

			if (facedBefore)
			{
				GameState.Instance?.RegisterRepeatExaminePenalty();
				await Dialogue.ShowText(this, "Two frames, turned to the wall. I'm not ready to look at those.", 4.0f, HoverFontPath, 24);
				return;
			}

			await Dialogue.ShowText(this, "Someone turned these two frames around so they face the wall. They didn't take them down. They just couldn't look at them.", 6.0f, HoverFontPath, 22);
			await Dialogue.ShowText(this, "On the back of one, Mum wrote \"later\". That was twelve years ago.", 6.0f, HoverFontPath, 22);
			await Dialogue.ShowText(this, "I won't turn them around yet. But I like that word. Later. Maybe there is a later for me too.", 6.0f, HoverFontPath, 22);
		}
		finally
		{
			_framesBusy = false;
		}
	}

	private bool TryHandleTurnedFramesCollision()
	{
		if (Dialogue.IsInputBlocked)
			return false;

		Vector2 globalMouse = GetGlobalMousePosition();
		foreach (var area in new[] { _pic11Area, _pic12Area })
		{
			if (area != null && IsInsideArea2D(area, globalMouse, 6f))
			{
				OnTurnedFramesPressed(area);
				GetTree().Root.SetInputAsHandled();
				return true;
			}
		}
		return false;
	}

	private bool TryHandleMirrorCollision()
	{
		if (Dialogue.IsInputBlocked || _mirrorCollisionArea == null)
			return false;

		Vector2 globalMouse = GetGlobalMousePosition();
		if (!IsInsideArea2D(_mirrorCollisionArea, globalMouse, 0f))
			return false;

		OnMirrorCollisionPressed();
		GetTree().Root.SetInputAsHandled();
		return true;
	}

	private bool TryHandleDrawerCollision()
	{
		if (Dialogue.IsInputBlocked || _drawerCollisionArea == null)
			return false;

		Vector2 globalMouse = GetGlobalMousePosition();
		if (!IsInsideArea2D(_drawerCollisionArea, globalMouse, 0f))
			return false;

		OnDrawerCollisionPressed();
		GetTree().Root.SetInputAsHandled();
		return true;
	}

	/// <summary>The brass door is an exit, not one of the hallway's
	/// examinables, so Room 4 going sealed must never swallow it —
	/// the flashlight trek comes back through here in the dark long
	/// after the room itself has gone quiet. While the three-key
	/// work is unfinished, the door leads to its close-up. Once all
	/// three keys have turned, the door is simply open: clicking it
	/// in the hall takes Mara straight through.</summary>
	private bool TryHandleDoorCollision()
	{
		if (Dialogue.IsInputBlocked || Dialogue.IsShowing || _doorBusy ||
			_doorClickArea == null)
			return false;

		var gs = GameState.Instance;
		bool opened = gs?.HasFlag(DoorOpenedFlag) == true;
		bool sentenceReady = _doorUnlocked ||
			gs?.HasFlag("room4_sentence_complete") == true ||
			gs?.IsShardRecovered(3) == true;
		if (!opened && !sentenceReady)
			return false;

		if (!IsInsideArea2D(_doorClickArea, GetGlobalMousePosition(), 0f))
			return false;

		GetTree().Root.SetInputAsHandled();
		_ = UseDoorAsync(opened);
		return true;
	}

	private async Task UseDoorAsync(bool opened)
	{
		if (_doorBusy)
			return;
		_doorBusy = true;
		try
		{
			// An opened three-key door stays an ordinary open door:
			// no close-up to re-solve, no walk, no blackout exception.
			if (opened)
			{
				AudioManager.Play(Sfx.DoorOpen, -7f);
				SceneManager.ChangeScene(Room5ScenePath);
				return;
			}

			if (string.IsNullOrWhiteSpace(DoorTargetScenePath))
				return;

			var gs = GameState.Instance;
			// The threshold keeps its lines for the first approach
			// only; coming back to finish the key work is wordless.
			// Older saves prove a previous approach by the door
			// close-up's own once-only lesson.
			if (gs == null || (!gs.HasFlag(DoorwayLinesSeenFlag) &&
				!gs.HasFlag("story_lesson_room4_door_keys")))
			{
				gs?.SetFlag(DoorwayLinesSeenFlag, save: false);
				await Dialogue.ShowText(this, "\"Ida used to run down this hallway in her socks. She'd start in the kitchen and slide all the way to the mirror.\"", 6.0f, FontPath, 20);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "\"It took her eleven seconds. She counted out loud, and she made everyone else count too.\"", 6.0f, FontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "\"I still remember that. Eleven seconds.\"", 6.0f, FontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "My room is behind this door.", 5.0f, FontPath, 28);
				if (!GodotObject.IsInstanceValid(this)) return;
			}

			if (gs != null && !gs.IsShardRecovered(3))
				gs.CollectShard(3);
			gs?.MarkRoomCompleted("Room4");
			gs?.SaveGame("room 4 complete");
			AudioManager.Play(Sfx.DoorOpen, -7f);
			SceneManager.ChangeScene(DoorTargetScenePath);
		}
		finally
		{
			if (GodotObject.IsInstanceValid(this))
				_doorBusy = false;
		}
	}

	private void EnsureRuntimeHoverLabel()
	{
		var layer = GetNodeOrNull<CanvasLayer>("HoverLabelLayer");
		if (layer == null)
		{
			layer = new CanvasLayer
			{
				Name = "HoverLabelLayer"
			};
			AddChild(layer);
		}

		var font = ResourceLoader.Load<FontFile>(HoverFontPath);

		_runtimeHoverLabel = layer.GetNodeOrNull<Label>("RuntimeHoverLabel");
		if (_runtimeHoverLabel == null)
		{
			_runtimeHoverLabel = new Label
			{
				Name = "RuntimeHoverLabel",
				Visible = false,
				Text = string.Empty,
				ZIndex = 1000
			};
			layer.AddChild(_runtimeHoverLabel);
		}

		if (font != null)
			_runtimeHoverLabel.AddThemeFontOverride("font", font);

		_runtimeHoverLabel.AddThemeFontSizeOverride("font_size", 14);
		_runtimeHoverLabel.AddThemeColorOverride("font_color", Colors.White);
		_runtimeHoverLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_runtimeHoverLabel.AddThemeFontSizeOverride("font_size", 32);

	}

	private const string LookCursorPath = "res://assets/images/ui/cursor_magnifier.png";
	private const string GoCursorPath = "res://assets/images/ui/cursor_pointer.png";
	private Area2D _framed;

	/// <summary>The gold box, the name and the cursor for whatever in the
	/// hall answers a click, the same as in every other room.</summary>
	private void UpdateHoverFrame()
	{
		var gs = GameState.Instance;
		Vector2 mouse = GetGlobalMousePosition();
		bool quiet = Dialogue.IsInputBlocked || Dialogue.IsShowing || SceneManager.IsChanging ||
			GameUI.Instance?.IsPointOverInteractiveHud(mouse) == true;
		bool isSealed = gs?.IsRoomSealed("Room4") == true || gs?.TooDarkToSee == true;
		Area2D next = null;
		string name = string.Empty;
		string cursor = LookCursorPath;
		if (!quiet)
		{
			bool doorReady = _doorUnlocked || gs?.HasFlag("room4_sentence_complete") == true || gs?.IsShardRecovered(3) == true;
			if (!isSealed && _mirrorCollisionArea != null && IsInsideArea2D(_mirrorCollisionArea, mouse, 0f))
				(next, name) = (_mirrorCollisionArea, "Mirror");
			else if ((!isSealed || (gs?.HasFlag("item_lockpick_set") == false && !gs.TooDarkToSee)) &&
				_drawerCollisionArea != null && IsInsideArea2D(_drawerCollisionArea, mouse, 0f))
				(next, name) = (_drawerCollisionArea, "Hall Table");
			else if (!isSealed && _pic11Area != null && IsInsideArea2D(_pic11Area, mouse, 6f))
				(next, name) = (_pic11Area, "Turned Frame");
			else if (!isSealed && _pic12Area != null && IsInsideArea2D(_pic12Area, mouse, 6f))
				(next, name) = (_pic12Area, "Turned Frame");
			else if (doorReady && _doorClickArea != null && IsInsideArea2D(_doorClickArea, mouse, 0f))
				(next, name, cursor) = (_doorClickArea, "Brass Door", GoCursorPath);
			else if (!isSealed && GetHoveredIndex(mouse) is var picture and >= 0)
				next = GetNodeOrNull<Area2D>(PictureNodePaths[picture]);
		}

		if (next != _framed)
		{
			if (_framed != null)
				CursorHelper.EndHover(this);
			_framed = next;
			if (next != null)
			{
				CursorHelper.BeginHover(this, cursor);
				AudioManager.Play(Sfx.UiHover, -13f);
			}
		}
		if (next == null)
			HoverFrame.Hide(this);
		else
			HoverFrame.Show(this, AreaRect(next), name);
	}

	public override void _ExitTree()
	{
		CursorHelper.EndHover(this);
		HoverFrame.Hide(this);
	}

	private static Rect2 AreaRect(Area2D area)
	{
		var shape = area.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (shape?.Shape is not RectangleShape2D box)
			return new Rect2(area.GlobalPosition - new Vector2(20, 20), new Vector2(40, 40));
		return shape.GlobalTransform * new Rect2(-box.Size / 2f, box.Size);
	}

	public override void _Process(double delta)
	{
		UpdateHoverFrame();
		// A finished hallway, revisited from further on, keeps its words.
		if (GameState.Instance?.IsRoomSealed("Room4") == true)
		{
			if (_currentHoveredIndex != -1)
			{
				HideRuntimeLabel();
				_currentHoveredIndex = -1;
			}
			return;
		}

		if (Dialogue.IsInputBlocked)
		{
			if (_currentHoveredIndex != -1)
			{
				HideRuntimeLabel();
				_currentHoveredIndex = -1;
			}
			return;
		}

		bool echoArmedNow = MemoryVerbSystem.IsArmed(MemoryVerb.Echo);
		if (echoArmedNow && !_wasEchoArmed && !_echoArmLessonShown && _currentSequenceIndex < HoverWords.Length)
		{
			_echoArmLessonShown = true;
			GameState.Instance?.Toast("Echo is on. Move the mouse over the photographs, from the top left.");
		}
		_wasEchoArmed = echoArmedNow;

		Vector2 mousePosition = GetGlobalMousePosition();
		int hoveredIndex = GetHoveredIndex(mousePosition);

		if (hoveredIndex == _currentHoveredIndex)
			return;

		if (_currentHoveredIndex != -1)
			HideRuntimeLabel();

		_currentHoveredIndex = hoveredIndex;

		if (_currentHoveredIndex != -1)
			ShowRuntimeLabel(_currentHoveredIndex);
	}

	public override void _Input(InputEvent @event)
	{
		if (SceneManager.IsChanging)
			return;

		// A click, or F: the house's hand, for the thing under the
		// cursor. Same reach, same rules, either way.
		bool pressed = (@event is InputEventMouseButton mouseButton && mouseButton.Pressed &&
			mouseButton.ButtonIndex == MouseButton.Left)
			|| (@event is InputEventKey key && key.Pressed && !key.Echo &&
				key.PhysicalKeycode == Key.F);
		if (!pressed)
			return;

		if (GameState.Instance?.IsRoomSealed("Room4") == true)
		{
			// Exits never seal. The brass door in particular is
			// the only way onward from the blackout's trek home,
			// so it is heard before the quiet-room refusal.
			if (TryHandleDoorCollision())
				return;
			// One practical retrieval survives sealing: a save that
			// faced this drawer before Father's roll lived under
			// its keys may still come back and look underneath.
			if (TooDarkForThis())
				return;
			if (GameState.Instance.HasFlag("item_lockpick_set") == false &&
				TryHandleDrawerCollision())
				return;
			GameState.Instance.NotifySealedInteraction();
			GetTree().Root.SetInputAsHandled();
			return;
		}

		if (TooDarkForThis())
			return;

		if (TryHandleMirrorCollision())
			return;

		if (TryHandleDrawerCollision())
			return;

		if (TryHandleTurnedFramesCollision())
			return;

		if (TryHandleDoorCollision())
			return;

		// The door is a real thing even before it can open, so clicking it
		// early must not count as clicking on nothing.
		if (_doorClickArea != null && IsInsideArea2D(_doorClickArea, GetGlobalMousePosition(), 0f))
			GetTree().Root.SetInputAsHandled();
	}

	/// <summary>In the dark only the door can be found by hand.</summary>
	private bool TooDarkForThis()
	{
		if (GameState.Instance?.TooDarkToSee != true || (_doorClickArea != null &&
			IsInsideArea2D(_doorClickArea, GetGlobalMousePosition(), 0f)))
			return false;
		GameState.Instance.BlockedByDark();
		GetTree().Root.SetInputAsHandled();
		return true;
	}

	private int GetHoveredIndex(Vector2 mousePosition)
	{
		for (int index = 0; index < PictureNodePaths.Length; index++)
		{
			var pictureArea = GetNodeOrNull<Area2D>(PictureNodePaths[index]);
			if (pictureArea == null)
				continue;


			float padding = HoverPaddingByIndex[index] + HoverPaddingPixels;
			if (IsInsideArea2D(pictureArea, mousePosition, padding))
				return index;
		}

		return -1;
	}

	private void ShowRuntimeLabel(int index)
	{
		if (Dialogue.IsInputBlocked)
			return;

		if (_runtimeHoverLabel == null)
			return;

		var pictureArea = GetNodeOrNull<Area2D>(PictureNodePaths[index]);
		if (pictureArea == null)
			return;

		Vector2 labelPosition = pictureArea.GlobalPosition + HoverLabelOffsets[index] + HoverLabelNudge;

		_runtimeHoverLabel.Text = HoverWords[index];
		_runtimeHoverLabel.Position = labelPosition;
		_runtimeHoverLabel.Visible = true;
		_runtimeHoverLabel.Modulate = new Color(1, 1, 1, 0);

		_hoverTween?.Kill();
		_hoverTween = CreateTween();
		_hoverTween.TweenProperty(_runtimeHoverLabel, "modulate:a", 1f, 0.22f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);

		if (_currentSequenceIndex >= HoverWords.Length)
			return;

		// Ordinary looking can find the words; only Echo hears them as a
		// sentence. Teach that once, then let the hover labels remain.
		if (!MemoryVerbSystem.IsArmed(MemoryVerb.Echo))
		{
			if (!_echoHintShown)
			{
				_echoHintShown = true;
				AudioManager.Play(Sfx.Denied, -12f, 0.8f);
				GameState.Instance?.Toast("You can see the words, but not hear them. Press E to use Echo.");
			}
			return;
		}

		if (index != _currentSequenceIndex)
		{
			AudioManager.Play(Sfx.WordChime, -13f, 0.72f);
			if (!_echoOutOfOrderHintShown)
			{
				_echoOutOfOrderHintShown = true;
				GameState.Instance?.Toast("That word comes later in the sentence.");
			}
		}

		// Compare by index, not word text, so repeated words can't satisfy
		// the sequence out of order.
		if (index == _currentSequenceIndex)
		{
			// Each correct word chimes one step higher — an F natural-minor
			// ladder (0,2,3,5,7,8,10,12,14,15 st) to match the score's key.
			float[] steps = [1f, 1.122f, 1.189f, 1.335f, 1.498f, 1.587f, 1.782f, 2f, 2.245f, 2.378f];
			float pitch = _currentSequenceIndex < steps.Length ? steps[_currentSequenceIndex] : 1f;
			AudioManager.Play(Sfx.WordChime, -7f, pitch);
			if (!_echoUseRegistered)
			{
				_echoUseRegistered = true;
				MemoryVerbSystem.RegisterUse(MemoryVerb.Echo);
			}
			GameState.Instance?.Toast($"\"{HoverWords[index]}\"  ({_currentSequenceIndex + 1}/{HoverWords.Length})");

			if (_sentenceLabel != null)
			{
				if (_currentSequenceIndex == 0)
					_sentenceLabel.Text = HoverWords[index];
				else
					_sentenceLabel.Text = $"{_sentenceLabel.Text} {HoverWords[index]}";

				_sentenceLabel.Visible = true;
				_sentenceLabel.Modulate = Colors.White;
			}

			_currentSequenceIndex++;

			if (_currentSequenceIndex >= HoverWords.Length)
				CompleteSentence();
		}
	}

	private void HideRuntimeLabel(bool instant = false)
	{
		if (_runtimeHoverLabel == null)
			return;

		_hoverTween?.Kill();

		if (instant)
		{
			_runtimeHoverLabel.Modulate = new Color(1, 1, 1, 0);
			_runtimeHoverLabel.Visible = false;
			return;
		}

		_hoverTween = CreateTween();
		_hoverTween.TweenProperty(_runtimeHoverLabel, "modulate:a", 0f, 0.18f)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.In);
		_hoverTween.TweenCallback(Callable.From(() => _runtimeHoverLabel.Visible = false));
	}

	private static bool IsInsideArea2D(Area2D area, Vector2 globalMousePosition, float paddingPixels)
	{
		var collisionShape = area.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (collisionShape == null || collisionShape.Shape is not RectangleShape2D rectangleShape)
			return false;

		Vector2 localMousePosition = collisionShape.ToLocal(globalMousePosition);
		Vector2 halfSize = rectangleShape.Size / 2f;
		Vector2 expandedHalfSize = halfSize + new Vector2(paddingPixels, paddingPixels);
		bool inside = localMousePosition.X >= -expandedHalfSize.X &&
			localMousePosition.X <= expandedHalfSize.X &&
			localMousePosition.Y >= -expandedHalfSize.Y &&
			localMousePosition.Y <= expandedHalfSize.Y;

		return inside;
	}

	private void TriggerDoorAnimation()
	{
		if (_doorAnimation == null || _doorUnlocked)
			return;

		AudioManager.Play(Sfx.DoorOpen, -6f);
		AudioManager.Play(Sfx.PuzzleSolve, -9f);
		_doorAnimation.Visible = true;

		var animations = _doorAnimation.SpriteFrames.GetAnimationNames();
		if (animations.Length > 0)
			_doorAnimation.Play(animations[0]);

		_doorAnimation.Frame = 0;

		var speedVar = _doorAnimation.SpriteFrames.GetAnimationSpeed(animations.Length > 0 ? animations[0] : "default");
		double animSpeed = speedVar is double speed ? speed : 5.0;
		var tween = CreateTween();
		tween.TweenCallback(Callable.From(() =>
		{
			_doorAnimation.Stop();
			int frameCount = 0;
			if (animations.Length > 0)
				frameCount = _doorAnimation.SpriteFrames.GetFrameCount(animations[0]);

			_doorAnimation.Frame = Mathf.Max(0, frameCount - 1);
			_doorUnlocked = true;
			AudioManager.Play(Sfx.DoorUnlock, -6f);
			GameState.Instance?.Toast("A brass door has appeared at the end of the hall.");
		})).SetDelay(5.0 / animSpeed);
	}
}