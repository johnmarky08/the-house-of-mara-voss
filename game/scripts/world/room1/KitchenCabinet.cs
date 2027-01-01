using System.Threading.Tasks;
using Godot;

/// <summary>
/// The cabinet under the kitchen counter — the one this house never
/// showed Mara on the way in, because she never had to remember it
/// before the dark came back.
///
/// It only exists once the blackout has handed her the memory of it:
/// the DrawerExamine1 divert leads here during the power cut, and
/// the counter has simply... more cabinet than it had. Inside are
/// the things a father keeps for exactly this — candles, matches,
/// and on the top shelf, where his hand could find it blind, the
/// big torch. The batteries, in this house, were never once dead.
/// </summary>
public partial class KitchenCabinet : Node2D
{
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private const string PointerCursorPath = "res://assets/images/ui/cursor_pointer.png";
    private const string FlashlightIconPath = "res://assets/images/items/flashlight.png";
    private const string Room1ScenePath = "res://scenes/world/room_1.tscn";
    private const string FlashlightFlag = "item_flashlight";

    private Rect2 CabinetRect => this.Area("Cabinet", new Rect2(205, 140, 760, 408));
    private Rect2 FlashlightRect => this.Area("Flashlight", new Rect2(496, 172, 160, 114));
    private Rect2 LeaveRect => this.Area("Leave", new Rect2(16, 468, 216, 44));

    private FontFile _font;
    private const string ClosedPath = "res://assets/images/closeups/kitchen_cabinet_closed.png";
    private const string OpenPath = "res://assets/images/closeups/kitchen_cabinet_open.png";
    private Texture2D _flashlightTexture;
    private Texture2D _closedTexture;
    private Texture2D _openTexture;
    private Label _helpLabel;
    private Label _leaveLabel;

    private bool _busy;
    private bool _doorOpen;
    private float _doorSwing;
    private bool _cursorOwned;
    private bool _left;

    private bool FlashlightTaken => GameState.Instance?.HasFlag(FlashlightFlag) ?? false;

    public override void _Ready()
    {
        _font = GD.Load<FontFile>(FontPath);
        _flashlightTexture = GD.Load<Texture2D>(FlashlightIconPath);
        _closedTexture = this.TakeBackground(ClosedPath);
        _openTexture = GD.Load<Texture2D>(OpenPath);
        BuildLabels();
        QueueRedraw();
        _ = PlayIntroAsync();
    }

    private void BuildLabels()
    {
        MakeLabel("The Kitchen Cabinet",
            new Vector2(492, 22), new Vector2(426, 38), 29,
            new Color(0.96f, 0.9f, 0.76f, 0.97f));
        _helpLabel = MakeLabel("Click the doors to open the cabinet.",
            new Vector2(196, 565), new Vector2(760, 26), 20,
            new Color(0.9f, 0.86f, 0.76f, 0.94f));
        _leaveLabel = MakeLabel("Back to the Kitchen",
            LeaveRect.Position, LeaveRect.Size, 20,
            new Color(0.95f, 0.88f, 0.72f, 0.97f));
    }

    private Label MakeLabel(string text, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Size = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 100,
        };
        if (_font != null)
            label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(label);
        // Size again: until wrapping was on, Godot held the label at least as
        // wide as its unwrapped text, which pushed long lines off the picture.
        label.Size = size;
        return label;
    }

    private async Task PlayIntroAsync()
    {
        Dialogue.BeginInputBlock(this);
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!StillHere())
                return;

            if (FlashlightTaken)
            {
                _doorOpen = true;
                _doorSwing = 1f;
                if (_helpLabel != null)
                    _helpLabel.Text = "Candles and matches. The flashlight was here. You already have it.";
                await Say("Candles and matches. The flashlight was right there.");
                return;
            }

            await Say("This is the cabinet. Dad always kept the flashlight in here.");
            if (!StillHere())
                return;
            await Say("He could find it with one hand, in the dark, while Ida and I screamed at each other for fun. I can do it too.");
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private bool InputFree() =>
        !_busy && !_left && !GetTree().Paused && !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
        !(GameUI.Instance != null && GameUI.Instance.IsBlockingOverlayOpen());

    public override void _UnhandledInput(InputEvent @event)
    {
        // A click, or F: the house's hand, for the thing under the
        // cursor. Same reach, same rules, either way.
        bool clicked = @event is InputEventMouseButton mouseButton && mouseButton.Pressed &&
            mouseButton.ButtonIndex == MouseButton.Left;
        bool useKey = @event is InputEventKey keyEvent && keyEvent.Pressed &&
            !keyEvent.Echo && keyEvent.PhysicalKeycode == Key.F;
        if (!clicked && !useKey)
            return;
        if (!InputFree())
            return;

        Vector2 pos = GetGlobalMousePosition();

        if (LeaveRect.HasPoint(pos))
        {
            GetViewport().SetInputAsHandled();
            _ = LeaveAsync();
            return;
        }

        if (!_doorOpen && CabinetRect.HasPoint(pos))
        {
            GetViewport().SetInputAsHandled();
            _ = OpenCabinetAsync();
            return;
        }

        if (_doorOpen && !FlashlightTaken && FlashlightRect.HasPoint(pos))
        {
            GetViewport().SetInputAsHandled();
            _ = TakeFlashlightAsync();
        }
    }

    public override void _Process(double delta)
    {
        _doorSwing = Mathf.MoveToward(_doorSwing, _doorOpen ? 1f : 0f, (float)delta / 0.45f);
        UpdateCursor();
        QueueRedraw();
    }

    private async Task OpenCabinetAsync()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            AudioManager.Play(Sfx.DrawerOpen, -7f, 0.72f);
            _doorOpen = true;
            if (_helpLabel != null)
                _helpLabel.Text = FlashlightTaken
                    ? "Candles and matches."
                    : "Click the flashlight on the top shelf.";
            await WaitSeconds(0.5f);
            if (!StillHere())
                return;
            if (!FlashlightTaken)
            {
                await Say("Candles. Matches. Some string. And on the top shelf, there it is. Dad's big flashlight.");
            }
        }
        finally
        {
            _busy = false;
            if (StillHere())
                QueueRedraw();
        }
    }

    private async Task TakeFlashlightAsync()
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            var gs = GameState.Instance;
            if (gs == null || gs.HasFlag(FlashlightFlag))
                return;

            AudioManager.Play(Sfx.PhotoPickup, -9f, 0.85f);
            await Say("It's heavy. He scratched his name on the side. I used to hold it for him while he worked.");
            if (!StillHere())
                return;

            AudioManager.Play(Sfx.FlashlightClick, -5f);
            Hotspots.SpawnRipple(FlashlightRect.GetCenter(), new Color(1f, 0.92f, 0.6f));
            gs.SetFlag(FlashlightFlag, save: false);
            gs.UnlockClue("apartment_flashlight");
            await Say("Click. It works! Of course it does. Dad never let the battery run out.");
            if (!StillHere())
                return;

            gs.Toast("You got Dad's flashlight. Move the mouse to aim it. In the dark, Mara can only use things while it is on (L). Now go back to Mara's room.");
            gs.SaveGame("flashlight from kitchen cabinet");
            if (_helpLabel != null)
                _helpLabel.Text = "Good. Now I can see. Back to my room.";
        }
        finally
        {
            _busy = false;
            if (StillHere())
                QueueRedraw();
        }
    }

    private async Task LeaveAsync()
    {
        if (_busy || _left)
            return;
        _left = true;
        AudioManager.Play(Sfx.DrawerClose, -9f, 0.8f);
        await WaitSeconds(0.15f);
        if (!StillHere())
            return;
        SceneManager.ChangeScene(Room1ScenePath);
    }

    private void UpdateCursor()
    {
        Vector2 pos = GetGlobalMousePosition();
        bool over = InputFree() && (LeaveRect.HasPoint(pos) ||
            (!_doorOpen && CabinetRect.HasPoint(pos)) ||
            (_doorOpen && !FlashlightTaken && FlashlightRect.HasPoint(pos)));
        if (!InputFree())
            HoverFrame.Hide(this);
        else if (!_doorOpen && CabinetRect.HasPoint(pos))
            HoverFrame.Show(this, CabinetRect, "Cabinet");
        else if (_doorOpen && !FlashlightTaken && FlashlightRect.HasPoint(pos))
            HoverFrame.Show(this, FlashlightRect, "Flashlight");
        else
            HoverFrame.Hide(this);

        if (over && !_cursorOwned)
        {
            CursorHelper.BeginHover(this, PointerCursorPath);
            _cursorOwned = true;
        }
        else if (!over && _cursorOwned)
        {
            CursorHelper.EndHover(this);
            _cursorOwned = false;
        }
    }

    public override void _ExitTree()
    {
        if (_cursorOwned)
        {
            CursorHelper.EndHover(this);
            _cursorOwned = false;
        }
    }

    private async Task Say(string line)
    {
        await Dialogue.ShowText(this, line, 6f, fontSize: 23);
    }

    private async Task WaitSeconds(float seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);
    }

    private bool StillHere() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    // ------------------------------------------------------------ drawing

    public override void _Draw()
    {
        // One cabinet, painted twice: the doors a hand has not found yet, and
        // what they were keeping. Opening them is the first giving way to the
        // second.
        var screen = new Rect2(0, 0, 1152, 648);
        if (_doorSwing > 0.01f)
            DrawTextureRect(_openTexture, screen, false);
        if (_doorSwing < 0.99f)
            DrawTextureRect(_closedTexture, screen, false, new Color(1f, 1f, 1f, 1f - _doorSwing));

        if (_doorSwing > 0.05f && !FlashlightTaken)
            DrawTextureRect(_flashlightTexture, FlashlightRect, false, new Color(0.82f, 0.84f, 0.92f, _doorSwing));

        Vector2 mouse = GetGlobalMousePosition();
        if (InputFree())
        {
            var gold = new Color(1f, 0.86f, 0.52f, 0.55f);
            if (!_doorOpen && CabinetRect.HasPoint(mouse))
                DrawRect(CabinetRect, gold, false, 2f);
            else if (_doorOpen && !FlashlightTaken && FlashlightRect.HasPoint(mouse))
                DrawRect(FlashlightRect, gold, false, 2f);
        }
        DrawLeaveControl();
    }

    private void DrawLeaveControl()
    {
        bool hover = LeaveRect.HasPoint(GetGlobalMousePosition()) && InputFree();
        DrawRect(LeaveRect,
            hover ? new Color(0.2f, 0.14f, 0.07f, 0.92f) : new Color(0.05f, 0.04f, 0.03f, 0.84f),
            true);
        DrawRect(LeaveRect, new Color(0.78f, 0.63f, 0.36f, hover ? 0.95f : 0.6f), false, 1.5f);
        if (_leaveLabel != null)
            _leaveLabel.Modulate = hover ? new Color(1.08f, 1.02f, 0.88f) : Colors.White;
    }
}
