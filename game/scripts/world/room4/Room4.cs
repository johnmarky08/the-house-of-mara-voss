using System.Threading.Tasks;
using Godot;

public partial class Room4 : Node2D
{
	[ExportCategory("Door Transition")]
	[Export(PropertyHint.File, "*.tscn")] public string DoorTargetScenePath = "res://scenes/world/Room_4_puzzle.tscn";
	[Export] public NodePath DoorClickAreaPath = "Door/Area2D";

	[Export] public bool DebugHoverDetection = true;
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
	private bool _doorAnimationStarted = false;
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
			await Dialogue.ShowText(this, "These photos aren't captions. They're one sentence Mum once said in this hall — broken across the wall so I wouldn't have to hear it all at once.", 5.5f, 576f, 324f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "Looking finds the words. They don't sound like anyone speaking. Not yet.", 5.0f, 576f, 324f, HoverFontPath, 24);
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
		_doorAnimationStarted = true;
		if (_sentenceLabel != null)
		{
			_sentenceLabel.Text = string.Join(" ", HoverWords);
			_sentenceLabel.Visible = true;
			_sentenceLabel.Modulate = Colors.White;
		}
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
		TriggerDoorAnimation();
		_ = TeachAnchorAsync();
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
			await Dialogue.ShowText(this, "It doesn't rescue me. It gives me one sentence that stays still when I say it back: She would have loved to see how far you've come.", 5.5f, 576f, 324f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "That stillness has a name now, the way listening did. Anchor.", 5.0f, 576f, 324f, HoverFontPath, 24);
			await Dialogue.ShowText(this, "Somewhere down the hall, brass is listening.", 4.5f, 576f, 324f, HoverFontPath, 24);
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
			AudioManager.Play(Sfx.ClarifyReveal, -12f, 0.8f);
			var globalPosition = _mirrorCollisionArea.GlobalPosition;

			if (facedBefore)
			{
				// The second honest look: the mirror stops showing the
				// evening and lets Mara stand in it.
				await Dialogue.ShowText(this, "She hasn't moved. She never will. That's not what she's for. This isn't a picture the mirror's showing me. It's a place it's been keeping.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 22);
				await Dialogue.ShowText(this, "I lean in — the way I've refused to for twelve years — and the glass gives like cold water.", 5.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				AudioManager.Play(Sfx.ClarifyReveal, -8f, 0.65f);
				SceneManager.ChangeScene(FlashbackScenePath);
				return;
			}

			await Dialogue.ShowText(this, "The hall stretches back in the mirror. All the photos backwards. Ida at fourteen, mirrored, looking the other way.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 20);
			await Dialogue.ShowText(this, "No — the mirror's showing something else. This hall, but different. More taken down.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 20);
			await Dialogue.ShowText(this, "That's not this hallway. That's somewhere else.", 4.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 32);
			await Dialogue.ShowText(this, "There's a woman in the mirror. Sitting on a floor. She's not here.", 5.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 28);
			await Dialogue.ShowText(this, "She's on a landing. Under a light left on for someone who never came home. If I look again — really look — I think it would let me stand in that evening. It's waiting to be allowed.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 22);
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
			var globalPosition = _drawerCollisionArea.GlobalPosition;

			if (facedBefore && !needsLockpickSet)
			{
				gs?.RegisterRepeatExaminePenalty();
				await Dialogue.ShowText(this, "Blank keys, still bright. The practical thing underneath them is already in Mara's hands now.", 4.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				return;
			}

			if (!facedBefore)
			{
				await Dialogue.ShowText(this, "The hall drawer. Old wood, a bit sticky. I've opened it a hundred times in here and never once seen inside. The house is gentle like that. I've let it be.", 5.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "Inside — blank keys on a ring, bright as new pennies. Dad cut keys for half of Eldfen at this table. He kept the uncut ones here, ready.", 5.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "One has a string tag, in a kid's careful letters: FOR WHEN I'M TALLER. He never got to cut hers. The house keeps them bright so I won't have to see them dull.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
			}
			else
			{
				// A drawer faced before the roll existed gets this one
				// honest second look without a repeat-examine penalty.
				await Dialogue.ShowText(this, "Under the blank keys. I saw the bright ring every time and let the house stop my eyes there. Not this time.", 5.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
			}

			if (gs == null || gs.HasFlag("item_lockpick_set"))
				return;

			AudioManager.Play(Sfx.PhotoPickup, -9f, 0.92f);
			AudioManager.Play(Sfx.KeyType, -12f, 1.2f);
			await Dialogue.ShowText(this, "Under the keys is an oilcloth roll, tied twice. Dad's handwriting on the cloth: MARA DO NOT — and then, in smaller letters, — lose these.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
			if (!GodotObject.IsInstanceValid(this)) return;
			await Dialogue.ShowText(this, "His proper lockpicks. Seven of them. Slender steel, oiled and clean, each one in its pocket. I held the lamp while he opened half the street's doors with these. I was listening, even when I pretended I was only holding the light.", 6.0f, globalPosition.X, globalPosition.Y, HoverFontPath, 24);
			if (!GodotObject.IsInstanceValid(this)) return;

			gs.SetFlag("item_lockpick_set", save: false);
			gs.UnlockClue("father_lockpicks");
			gs.Toast("Father's lockpick set — kept in Mara's bag (B). The Journal (J) remembers how he taught her to listen.");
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
				await Dialogue.ShowText(this, "Two frames, still facing the wall. Some things Mara is allowed to approach in her own order.", 4.0f, pos.X, pos.Y, HoverFontPath, 24);
				return;
			}

			await Dialogue.ShowText(this, "Two frames at the end of the hall, turned to the wall. Not taken down. Turned — like a face you can't stop seeing but can't bear to meet.", 6.0f, pos.X, pos.Y, HoverFontPath, 22);
			await Dialogue.ShowText(this, "Brown paper backs. Old tape. On one, in Mum's pencil: 'later.' On the other, nothing. Later is twelve years long now.", 6.0f, pos.X, pos.Y, HoverFontPath, 22);
			await Dialogue.ShowText(this, "I don't turn them round. Not yet. But I read Mum's word, and for the first time there's something on my clock besides four o'clock. Later. I'm allowed a later.", 6.0f, pos.X, pos.Y, HoverFontPath, 22);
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
				AudioManager.Play(Sfx.DoorCreak, -7f);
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
				await Dialogue.ShowText(this, "\"She used to run this hallway. Slide on the wooden floor in her socks — she'd get a running start from the kitchen doorway and coast all the way to the mirror at the end.\"", 6.0f, GlobalPosition.X, GlobalPosition.Y, FontPath, 20);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "\"She could make it from one end to the other in eleven seconds. She counted. She made everyone count.\"", 6.0f, GlobalPosition.X, GlobalPosition.Y, FontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "\"She made me count. I counted. Eleven seconds. I still know the number. Some numbers stay.\"", 6.0f, GlobalPosition.X, GlobalPosition.Y, FontPath, 24);
				if (!GodotObject.IsInstanceValid(this)) return;
				await Dialogue.ShowText(this, "Beyond the door is not the end of the house. It is the room Mara has been keeping between then and now.", 5.0f, GlobalPosition.X, GlobalPosition.Y, FontPath, 28);
				if (!GodotObject.IsInstanceValid(this)) return;
			}

			if (gs != null && !gs.IsShardRecovered(3))
				gs.CollectShard(3);
			gs?.MarkRoomCompleted("Room4");
			gs?.SaveGame("room 4 complete");
			AudioManager.Play(Sfx.DoorCreak, -7f);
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

	public override void _Process(double delta)
	{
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
			GameState.Instance?.Toast("Echo settles over the hall like a voice from another room.");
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
			if (GameState.Instance.HasFlag("item_lockpick_set") == false &&
				TryHandleDrawerCollision())
				return;
			GameState.Instance.NotifySealedInteraction();
			GetTree().Root.SetInputAsHandled();
			return;
		}

		if (TryHandleMirrorCollision())
			return;

		if (TryHandleDrawerCollision())
			return;

		if (TryHandleTurnedFramesCollision())
			return;

		TryHandleDoorCollision();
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
				GameState.Instance?.Toast("The words are separate when you only look.");
			}
			return;
		}

		if (index != _currentSequenceIndex)
		{
			AudioManager.Play(Sfx.WordChime, -13f, 0.72f);
			if (!_echoOutOfOrderHintShown)
			{
				_echoOutOfOrderHintShown = true;
				GameState.Instance?.Toast("That word belongs later.");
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

	private void ShuffleArray(string[] array)
	{
		var random = new RandomNumberGenerator();
		for (int i = array.Length - 1; i > 0; i--)
		{
			int randomIndex = (int)(random.Randi() % (i + 1));
			(array[i], array[randomIndex]) = (array[randomIndex], array[i]);
		}
	}

	private void TriggerDoorAnimation()
	{
		if (_doorAnimation == null || _doorUnlocked)
			return;

		AudioManager.Play(Sfx.DoorCreak, -6f);
		AudioManager.Play(Sfx.PuzzleSolve, -9f);
		_doorAnimation.Visible = true;
		_doorAnimationStarted = true;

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
			GameState.Instance?.Toast("Somewhere down the hall, a door decides to be a door again.");
		})).SetDelay(5.0 / animSpeed);
	}
}