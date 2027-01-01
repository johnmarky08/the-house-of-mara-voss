using Godot;

public partial class DrawerExamine1 : ExamineHandler
{
	protected override bool FoundByTouch =>
		GameState.Instance is { } gs && gs.HasFlag("blackout_remembered_cabinet") && !gs.HasFlag("item_flashlight");

	public override void _Input(InputEvent @event)
	{
		if (Dialogue.IsInputBlocked)
			return;

		// A click, or F: the house's hand, for the thing under the
		// cursor. Same reach, same rules, either way.
		bool clicked = @event is InputEventMouseButton mouseEvent && mouseEvent.Pressed &&
			mouseEvent.ButtonIndex == MouseButton.Left;
		bool useKey = @event is InputEventKey keyEvent && keyEvent.Pressed &&
			!keyEvent.Echo && keyEvent.PhysicalKeycode == Key.F;
		if (!clicked && !useKey)
			return;

		bool hasTile = UnderMouse() == this;

		// A sealed kitchen turns Mara away — unless the drawer still
		// keeps something practical she walked past, or the blackout has
		// sent her back here for the cabinet she swears was never there.
		var gs = GameState.Instance;
		bool drawerStillKeeping = gs != null &&
			(gs.RoomHasUnclaimedPracticalItem("Room1") ||
			 (gs.HasFlag("blackout_remembered_cabinet") && !gs.HasFlag("item_flashlight")));
		// The cabinet with the flashlight is the one thing she can find by hand.
		if (hasTile && !FoundByTouch && gs?.BlockedByDark() == true)
		{
			GetTree().Root.SetInputAsHandled();
			return;
		}
		if (hasTile && gs?.IsRoomSealed("Room1") == true && !drawerStillKeeping)
		{
			gs.NotifySealedInteraction();
			GetTree().Root.SetInputAsHandled();
			return;
		}

		if (hasTile)
		{
			RoomExamineTracker.OnExamineClicked(this);
			OnExamineClicked();
			GetTree().Root.SetInputAsHandled();
		}
	}


	protected override async void OnExamineClicked()
	{
		// Re-entering after the shard is taken stays allowed: with step-back
		// navigation the drawer remains a way through, and collecting the
		// brass key again is idempotent (short line, onward to Room 2).

		string roomName = "Room1";
		var parent = GetParent();
		bool isFullyExamined = RoomExamineTracker.HasRoomBeenFullyExamined(roomName);
		bool hasRightParent = parent != null && parent.Name.ToString().EndsWith("Final");

		// In the blackout, this counter is not about the drawer at all.
		// Her father's route — cabinet, flashlight — starts above it,
		// at a cabinet Mara would swear this kitchen never had.
		var gsNow = GameState.Instance;
		if (gsNow != null && gsNow.HasFlag("blackout_remembered_cabinet") &&
			!gsNow.HasFlag("item_flashlight"))
		{
			AudioManager.Play(Sfx.Examine, -8f, 0.9f);
			if (!gsNow.HasFlag("blackout_cabinet_found"))
			{
				await Dialogue.ShowText(this,
					"I know this kitchen in the dark. Dad kept the flashlight in here somewhere.",
					5.5f, fontSize: 24);
				if (!GodotObject.IsInstanceValid(this))
					return;
				await Dialogue.ShowText(this,
					"The cabinet. Top shelf. That's where he always put it.",
					6.0f, fontSize: 24);
				if (!GodotObject.IsInstanceValid(this))
					return;
				gsNow.SetFlag("blackout_cabinet_found", save: false);
			}
			AudioManager.Play(Sfx.DrawerOpen, -7f, 0.8f);
			SceneManager.ChangeScene("res://scenes/world/kitchen_cabinet.tscn");
			return;
		}

		if (isFullyExamined && hasRightParent)
		{
			Logger.Debug("[Drawer Unlocked] Changing to puzzle scene!");
			Logger.Info("Current Corruption Count: " + Globals.Instance.CORRUPTION_COUNT);
			AudioManager.Play(Sfx.DoorUnlock, -5f);
			SceneManager.ChangeScene("res://scenes/world/room_1_puzzle.tscn");
			return;
		}

		// Locked used to mean *total silence*. Tell the player why, and how close they are.
		RoomExamineTracker.GetRoomProgress(roomName, out int done, out int total, out _);
		AudioManager.Play(Sfx.LockRattle, -7f);
		await Dialogue.ShowText(this,
			$"It won't open yet. I haven't looked at everything in this room. ({done}/{total})",
			3.5f, fontSize: 26);
	}
}