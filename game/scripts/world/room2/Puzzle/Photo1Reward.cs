using Godot;

/// <summary>
/// The photograph in the sitting-room drawer — shard 1, and behind it,
/// a second thing entirely.
///
/// The photograph is faced and taken — and then it turns over in her
/// hands. On its back is a second photograph: the sitting room itself,
/// exactly as it was, kept in her bag from then on to study whenever
/// she likes (B, then "Look at the photograph"). Under the print, in
/// her father's pencil, is FOR WHEN YOU REMEMBER IT RIGHT. Something
/// small and metal is taped behind this picture; something in the
/// room it shows has been edited for twelve years to keep it hidden.
///
/// The wind does the rest. It takes the fire, the light, and Mara —
/// into the room from the photograph, with something off, crumbling
/// around a memory held wrong. Name what moved before it breaks, and
/// the steadied room sets the little door key down beside the globe
/// in the real sitting room, to be picked up by hand.
/// </summary>
public partial class Photo1Reward : Area2D
{
	// The investigation itself is entered from the sitting room
	// (Room2's wind beat), never straight from this drawer.
	private const string PointerCursorPath = "res://assets/images/ui/cursor_pointer.png";
	private const string FragmentText =
		"Ida loved falling asleep in that chair " +
		"while someone else was in the room. Someone breathing. " +
		"Someone turning a page.";
	private string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";

	private bool _isHovering = false;
	private bool _collecting;

	/// <summary>Every durable spelling of "the photograph is Mara's
	/// now". The shard record is canonical; the two legacy Globals
	/// mirrors are accepted too, so an older save can never leave a
	/// second print lying in the drawer behind the one in her bag.</summary>
	public static bool PhotographInBag =>
		(GameState.Instance?.IsShardRecovered(1) ?? false) ||
		(Globals.Instance != null &&
			(Globals.Instance.PHOTO1_COLLECTED || Globals.SHARDS_COLLECTED[1]));

	public override void _Ready()
	{
		// Taken is taken: once the photograph rides in Mara's bag,
		// the drawer keeps nothing where it lay. From then on the
		// print is faced from the bag itself (B — "Look at the
		// photograph"), in the sitting room it remembers — the
		// drawer is never the way back to it.
		if (PhotographInBag)
		{
			HideTakenPhotograph();
			return;
		}

		InputPickable = true;
		SetProcess(true);
		SetProcessInput(true);
	}

	/// <summary>The only door through which the drawer may show this
	/// photograph. Room2Puzzle used to set Visible directly whenever
	/// its lock replayed SolveAsync, resurrecting the print after
	/// _Ready had correctly hidden it. Reveal and taken-state now
	/// live in the same place, so reopening the drawer can reveal
	/// the photograph only while Mara does not already carry it.</summary>
	public bool RevealFromDrawer()
	{
		if (PhotographInBag)
		{
			HideTakenPhotograph();
			return false;
		}

		foreach (var child in GetChildren())
		{
			if (child is CanvasItem canvasItem)
				canvasItem.Visible = true;
			if (child is CollisionShape2D collisionShape)
				collisionShape.SetDeferred("disabled", false);
		}
		Visible = true;
		InputPickable = true;
		SetProcess(true);
		SetProcessInput(true);
		return true;
	}

	/// <summary>Remove every trace of the print from the drawer:
	/// hide the area and its sprite, stop its input and hover, and
	/// retire its collision shape. Hiding the sprite separately is
	/// deliberate defence in depth — a stray Visible=true from any
	/// future caller still cannot paint a photograph Mara owns.</summary>
	public void HideTakenPhotograph()
	{
		if (_isHovering)
		{
			CursorHelper.EndHover(this);
			_isHovering = false;
		}

		Visible = false;
		InputPickable = false;
		foreach (var child in GetChildren())
		{
			if (child is CanvasItem canvasItem)
				canvasItem.Visible = false;
			if (child is CollisionShape2D collisionShape)
				collisionShape.SetDeferred("disabled", true);
		}
		SetProcess(false);
		SetProcessInput(false);
	}

	public override void _ExitTree()
	{
		if (_isHovering)
		{
			CursorHelper.EndHover(this);
			_isHovering = false;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!Visible || _collecting || Dialogue.IsInputBlocked)
			return;

		// A click, or F: the house's hand, for the thing under the
		// cursor. Same reach, same rules, either way.
		bool clicked = @event is InputEventMouseButton mouseEvent && mouseEvent.Pressed &&
			mouseEvent.ButtonIndex == MouseButton.Left;
		bool useKey = @event is InputEventKey keyEvent && keyEvent.Pressed &&
			!keyEvent.Echo && keyEvent.PhysicalKeycode == Key.F;
		if (!clicked && !useKey)
			return;

		var shapeOwner = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (shapeOwner == null || shapeOwner.Shape is not RectangleShape2D rectShape)
			return;

		var globalMousePos = GetGlobalMousePosition();
		var localMousePos = shapeOwner.ToLocal(globalMousePos);

		var size = rectShape.Size;
		var rect = new Rect2(-size / 2, size);

		if (rect.HasPoint(localMousePos))
		{
			GetTree().Root.SetInputAsHandled();
			var gs = GameState.Instance;
			// A sealed sitting room goes quiet — unless the little door
			// key still sleeps behind this photograph. Untaken things
			// stay takeable, however finished the memory around them.
			if (gs?.IsRoomSealed("Room2") == true &&
				gs?.RoomHasUnclaimedPracticalItem("Room2") != true)
			{
				gs.NotifySealedInteraction();
				return;
			}

			if (gs == null || !gs.IsShardRecovered(1))
				CollectAndChangeScene();
			else if (!gs.HasFlag("difference_room2_solved"))
				EnterDifferenceInvestigation();
			else
				CollectAndChangeScene();
		}
	}

	public override void _Process(double delta)
	{
		if (!Visible)
		{
			if (_isHovering)
			{
				CursorHelper.EndHover(this);
				_isHovering = false;
			}

			return;
		}

		var shapeOwner = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		if (shapeOwner?.Shape is not RectangleShape2D rectShape)
		{
			if (_isHovering)
			{
				CursorHelper.EndHover(this);
				_isHovering = false;
			}

			return;
		}

		var globalMousePos = GetGlobalMousePosition();
		var localMousePos = shapeOwner.ToLocal(globalMousePos);
		var size = rectShape.Size;
		var rect = new Rect2(-size / 2, size);
		bool isHovering = rect.HasPoint(localMousePos);

		if (isHovering)
			HoverFrame.Show(this, shapeOwner.GlobalTransform * rect, "Photograph");
		else
			HoverFrame.Hide(this);

		if (isHovering)
		{
			if (!_isHovering)
			{
				CursorHelper.BeginHover(this, PointerCursorPath);
				_isHovering = true;
				AudioManager.Play(Sfx.UiHover, -12f);
			}
		}
		else if (_isHovering)
		{
			CursorHelper.EndHover(this);
			_isHovering = false;
		}
	}

	private async void EnterDifferenceInvestigation()
	{
		_collecting = true;
		AudioManager.Play(Sfx.PhotoPickup, -7f, 0.94f);
		await Dialogue.ShowText(this, "\"For when you remember it right.\" That's Dad's writing. And there's something flat and hard under the tape.", 6.5f, FontPath, 22);
		if (!GodotObject.IsInstanceValid(this))
			return;
		await Dialogue.ShowText(this, "I have the photo now. I know how the room really looked. Let's go.", 5.0f, FontPath, 24);
		if (!GodotObject.IsInstanceValid(this))
			return;
		await WindTakesTheRoomAsync();
	}

	/// <summary>Every version of this moment ends in the real sitting
	/// room. The wind itself belongs there — standing in front of the
	/// actual fire while it goes out — so the drawer only raises the
	/// weather's flag and puts Mara back in the room to meet it. (The
	/// flag is unsaved on purpose: quit mid-beat and clicking the
	/// photograph simply raises it again.)</summary>
	private async System.Threading.Tasks.Task WindTakesTheRoomAsync()
	{
		await Dialogue.ShowText(this, "I feel like the room is watching me. I should go back and look at it.", 5.0f, FontPath, 24);
		if (!GodotObject.IsInstanceValid(this))
			return;
		HideTakenPhotograph();
		GameState.Instance?.SetFlag("difference_wind_pending", save: false);
		SceneManager.ChangeScene("res://scenes/world/room_2.tscn");
	}

	/// <summary>Hold the flipped photograph up to the light and study
	/// it — zoom, drag, take as long as memory needs. The room waits
	/// (input-blocked) until she puts it away.</summary>
	private async System.Threading.Tasks.Task LookAtPhotographAsync()
	{
		var ui = GameUI.Instance;
		if (ui == null)
			return;

		bool putAway = false;
		Dialogue.BeginInputBlock(this);
		try
		{
			ui.ShowPhotograph(() => putAway = true, flipIntro: true);
			while (!putAway && GodotObject.IsInstanceValid(this) && IsInsideTree())
				await ToSignal(GetTree().CreateTimer(0.1, true), SceneTreeTimer.SignalName.Timeout);
		}
		finally
		{
			Dialogue.EndInputBlock(this);
		}
	}

	private async void CollectAndChangeScene()
	{
		_collecting = true;

		if (Globals.Instance != null)
			Globals.Instance.PHOTO1_COLLECTED = true;

		AudioManager.Play(Sfx.PhotoPickup, -5f);
		AudioManager.Play(Sfx.CameraShutter, -10f);
		bool firstTime;
		if (GameState.Instance != null)
		{
			firstTime = GameState.Instance.CollectShard(1, FragmentText);
		}
		else
		{
			firstTime = !Globals.SHARDS_COLLECTED[1];
			Globals.SHARDS_COLLECTED[1] = true;
		}

		// Keep the print visible through Mara's dialogue and held-up
		// study. It leaves the drawer only after this moment is complete.
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

		if (firstTime)
		{
			await Dialogue.ShowText(this, "\"Ida loved falling asleep in that chair. She said it was the best thing in the world.\"", 6.0f, FontPath, 18);
			await Dialogue.ShowText(this, "\"She didn't like it when it was quiet. She wanted someone there.\"", 4.0f, FontPath, 30);
			await Dialogue.ShowText(this, "\"Someone breathing. Someone turning a page.\"", 4.0f, FontPath, 30);
			if (!GodotObject.IsInstanceValid(this))
				return;

			// Something on the back. There is always something on the back.
			AudioManager.Play(Sfx.PageTurn, -8f, 0.85f);
			await Dialogue.ShowText(this, "Wait. There's something on the back. I turn it over...", 4.5f, FontPath, 24);
			if (!GodotObject.IsInstanceValid(this))
				return;
			await Dialogue.ShowText(this, "It's another photo. This room, a long time ago. And Dad wrote something: \"For when you remember it right.\"", 6.5f, FontPath, 22);
			if (!GodotObject.IsInstanceValid(this))
				return;

			await LookAtPhotographAsync();
			if (!GodotObject.IsInstanceValid(this))
				return;

			await Dialogue.ShowText(this, "Something is taped behind it. Something flat and hard. A key? He always hid things like this.", 6.0f, FontPath, 22);
			if (!GodotObject.IsInstanceValid(this))
				return;

			await WindTakesTheRoomAsync();
			return;
		}

		// Passing through again on a later visit — keep it brief.
		await Dialogue.ShowText(this, "\"Someone breathing. Someone turning a page.\"", 2.5f, FontPath, 26);
		if (!GodotObject.IsInstanceValid(this))
			return;
		HideTakenPhotograph();

		// Having the fragment opens the way on; taking it is the
		// Leave button's work now (top right of the screen) — and the
		// first-departure walk waits there, by seen-flag, however
		// long she looks around first.
		_collecting = false;
		if (GameState.Instance != null &&
			!GameState.Instance.HasFlag("journey_seen_Room2ToRoom3"))
			GameState.Instance.Toast("You can leave now. Click the button at the bottom right.");
	}
}
