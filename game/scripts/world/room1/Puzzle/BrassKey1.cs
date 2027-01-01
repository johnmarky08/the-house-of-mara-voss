using Godot;

/// <summary>
/// What the kitchen drawer was keeping, in the close-up, each thing in
/// its own place and taken by its own hand:
///
///   • the brass key — shard 0, the morning itself;
///   • beside it, a smaller copper key gone green at the edges, its bow
///     cut like a little bridge — the first of the hallway door's three
///     ordinary keys.
///
/// (Mum's bent hairpin is not here. It sleeps where it always slept:
/// the little drawer of the nightstand in the very first room.)
///
/// The brass key alone is enough to go on. The copper one is simply
/// there, visible, takeable or leavable — and if Mara leaves it, the
/// house will ask once, on her way out, whether she meant to. Whatever
/// she skips stays in the drawer, and a sealed kitchen still lets her
/// come back for it: finished rooms go quiet, but untaken things stay
/// takeable. Collection is idempotent and goes through GameState so
/// the journal, HUD, held moments and autosave happen exactly once.
/// </summary>
public partial class BrassKey1 : Area2D
{
	private const string FragmentText =
		"Every morning started here. Ida was always up first, always loud, " +
		"always herself. You could set your clock by her. You only notice that kind of thing once it is gone.";

	private const string CopperKeyIconPath = "res://assets/images/items/bridge_key.png";
	private string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";

	// Local-space shapes, in this Area2D's own scaled coordinates. The
	// authored brass shape is 142.5x44 under a (1.54, 1.49) shape scale.
	// The copper key lies up beside the brass one — nudged up and twice
	// as far left from where it first slept — close enough to read as
	// its neighbour in the drawer. (Its rect now kisses the brass rect's
	// lower edge; the copper click is tested first, so a click in the
	// shared sliver takes the smaller key — harmless, and then it is gone.)
	private static readonly Rect2 BrassRect = new(23 - 110, -6 - 33, 220, 66);
	private static readonly Rect2 CopperRect = new(22 - 60, 41 - 38, 120, 76);

	private bool _collecting;
	private Sprite2D _copperSprite;
	private CollisionShape2D _copperShape;
	// The brass key itself is authored in the scene (a Sprite2D and
	// its shape under this Area2D). Nothing in the scene knows it
	// has been taken — this script has to put it away.
	private Sprite2D _brassSprite;
	private CollisionShape2D _brassShape;

	public override void _Ready()
	{
		InputPickable = true;
		_brassSprite = GetNodeOrNull<Sprite2D>("BrassKey2");
		_brassShape = GetNodeOrNull<CollisionShape2D>("CollisionShape2D");
		BuildDrawerExtras();

		// However she came by the morning, the drawer does not get
		// to keep a ghost of it: taken means gone, on every visit.
		if (GameState.Instance?.IsShardRecovered(0) == true)
			HideTaken(_brassSprite, _brassShape);
	}

	/// <summary>The copper key was never in the authored scene, so it is
	/// laid in the drawer from code — present exactly while Mara has
	/// not yet taken it, gone for good once she has.</summary>
	private void BuildDrawerExtras()
	{
		var gs = GameState.Instance;

		if (gs?.HasFlag("item_hall_key_bridge") != true)
		{
			_copperSprite = new Sprite2D
			{
				Name = "CopperKeySprite",
				Texture = GD.Load<Texture2D>(CopperKeyIconPath),
				Position = CopperRect.GetCenter(),
				Scale = new Vector2(0.25f, 0.25f),
				TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			};
			AddChild(_copperSprite);
			_copperShape = new CollisionShape2D
			{
				Name = "CopperKeyShape",
				Position = CopperRect.GetCenter(),
				Shape = new RectangleShape2D { Size = CopperRect.Size },
			};
			AddChild(_copperShape);
		}

	}

	/// <summary>Asked by Room1Puzzle's hover cursor: is the hand over one
	/// of the smaller takeable still lying in the drawer?</summary>
	public bool IsOverTakeableItem(Vector2 globalPosition)
	{
		Vector2 local = ToLocal(globalPosition);
		return _copperSprite != null && _copperSprite.Visible && CopperRect.HasPoint(local);
	}

	public override void _Process(double delta)
	{
		Vector2 mouse = GetGlobalMousePosition();
		Vector2 local = ToLocal(mouse);
		bool free = IsVisibleInTree() && !_collecting && !Dialogue.IsInputBlocked &&
			GameUI.Instance?.IsPointOverInteractiveHud(mouse) != true;
		if (free && IsOverTakeableItem(mouse))
			HoverFrame.Show(this, GlobalTransform * CopperRect, "Copper Key");
		else if (free && _brassSprite?.Visible == true && BrassRect.HasPoint(local))
			HoverFrame.Show(this, GlobalTransform * BrassRect, "Brass Key");
		else
			HoverFrame.Hide(this);
	}

	public override async void _InputEvent(Viewport viewport, InputEvent @event, int shapeIdx)
	{
		if (!Visible || _collecting || Dialogue.IsInputBlocked)
			return;

		if (@event is not InputEventMouseButton mouseEvent)
			return;

		if (!mouseEvent.Pressed || mouseEvent.ButtonIndex != MouseButton.Left)
			return;

		Vector2 local = ToLocal(GetGlobalMousePosition());

		// The smaller thing first: taking it is its own small moment
		// and never moves Mara anywhere.
		if (_copperSprite != null && _copperSprite.Visible && CopperRect.HasPoint(local))
		{
			_collecting = true;
			try { await TakeCopperKeyAsync(); }
			finally { _collecting = false; }
			return;
		}
		if (!BrassRect.HasPoint(local))
			return;

		var gs = GameState.Instance;
		// A sealed kitchen refuses ordinary traffic — but while the
		// drawer still keeps something untaken, the brass key stays
		// takeable, and the way out still asks the look-around question.
		if (gs?.IsRoomSealed("Room1") == true &&
			gs?.RoomHasUnclaimedPracticalItem("Room1") != true)
		{
			gs.NotifySealedInteraction();
			return;
		}

		// Once the morning is hers, this corner of the drawer is
		// simply empty — no ghost-key left lying in it to click.
		if (gs?.IsShardRecovered(0) == true)
			return;

		_collecting = true;
		bool firstTime = gs != null
			? !gs.IsShardRecovered(0)
			: !Globals.SHARDS_COLLECTED[0];

		// Keep the key uncollected and visible through its spoken memory.
		// The fragment/held moment starts only after the dialogue ends.
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

		if (firstTime)
		{
			await Dialogue.ShowText(this, "Every morning started in this kitchen. Ida was always up first. She was always loud.", 6.0f, FontPath, 26);
			await Dialogue.ShowText(this, "You could set your clock by her. When she was here, you were never alone.", 6.0f, FontPath, 24);
			await Dialogue.ShowText(this, "You only notice that kind of thing once it's gone.", 4.0f, FontPath, 30);
		}
		else
		{
			// Passing through again on a later visit — keep it brief.
			await Dialogue.ShowText(this, "\"You only notice that kind of thing once it's gone.\"", 2.5f, FontPath, 26);
		}

		if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
			return;

		if (firstTime)
		{
			if (gs != null)
				firstTime = gs.CollectShard(0, FragmentText);
			else
				Globals.SHARDS_COLLECTED[0] = true;
			if (firstTime)
				HideTaken(_brassSprite, _brassShape);
		}

		// The fragment opens the way on; it does not take it for her.
		// Leaving is the Leave button's work (top right of the screen),
		// and the first-departure walk — and the once-only question
		// about anything left sleeping in this drawer — wait there.
		_collecting = false;
		if (firstTime)
			gs?.Toast("You can leave now. Click the button at the bottom right. You can always come back.");
	}

	private async System.Threading.Tasks.Task TakeCopperKeyAsync()
	{
		var gs = GameState.Instance;
		if (gs == null || gs.HasFlag("item_hall_key_bridge"))
			return;

		AudioManager.Play(Sfx.KeyType, -9f, 0.95f);
		await Dialogue.ShowText(this, "There's another key next to it. A small copper one. The top looks like a little bridge.", 6.0f, FontPath, 24);
		if (!GodotObject.IsInstanceValid(this))
			return;
		await Dialogue.ShowText(this, "This one isn't a memory. It's a real key. It must open something.", 5.0f, FontPath, 24);
		if (!GodotObject.IsInstanceValid(this))
			return;

		gs.SetFlag("item_hall_key_bridge", save: false);
		gs.UnlockClue("hall_key_bridge");
		gs.Toast("You got the Copper Bridge Key. It is in your bag (B).");
		HideTaken(_copperSprite, _copperShape);
	}

	private static void HideTaken(Sprite2D sprite, CollisionShape2D shape)
	{
		if (sprite != null)
			sprite.Visible = false;
		// _InputEvent arrives from physics picking; shape state changes
		// must wait for the deferred call.
		if (shape != null)
			shape.SetDeferred("disabled", true);
	}
}
