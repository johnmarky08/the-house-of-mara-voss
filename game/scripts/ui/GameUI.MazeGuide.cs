using Godot;

/// <summary>
/// The card with the maze's controls. Walking is different in there, so it
/// opens by itself the first time a game reaches the maze, before Mara takes
/// a step. Holding Tab shows the same card for as long as it is held, and the
/// pause menu can open it again.
/// </summary>
public partial class GameUI
{
    public const string MazeGuideSeenFlag = "maze_guide_seen";

    private static readonly (string[] Keys, string Does)[] MazeControls =
    [
        (["W", "S"], "Walk Forward and Back"),
        (["A", "D"], "Step Left and Right"),
        (["←", "→"], "Turn Left and Right"),
        (["↑", "↓"], "Look Up and Down"),
        (["Shift"], "Run (Hold)"),
        (["Space"], "Jump"),
        (["C"], "Crouch"),
        (["Caps Lock"], "Look Behind You (Hold)"),
        (["Mouse"], "Aim the Flashlight"),
        (["L"], "Flashlight On or Off"),
        (["F"], "Use What You Point At"),
        (["V"], "Open the Powers Bar"),
        (["H"], "Get a Hint"),
        (["Tab"], "Show These Keys Again (Hold)"),
    ];

    private Control _mazeGuide;
    private Button _mazeGuideStart;
    private Label _mazeGuideHeldNote;
    private bool _mazeGuideHeld;
    private ulong _mazeGuideOpenedAt;

    private void BuildMazeGuide()
    {
        _mazeGuide = new Control { Visible = false, Name = "MazeGuide" };
        _mazeGuide.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _mazeGuide.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _mazeGuide.AddChild(center);
        var panel = MakePanel();
        center.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 14);
        panel.AddChild(column);

        var title = MakeLabel("How to Move in the Maze", 34);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(title);
        column.AddChild(new HSeparator());

        // Read down, not across: walking on the left, hands on the right.
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 44);
        grid.AddThemeConstantOverride("v_separation", 10);
        column.AddChild(grid);
        int rows = (MazeControls.Length + 1) / 2;
        for (int row = 0; row < rows; row++)
            for (int side = 0; side < 2; side++)
                if (row + side * rows < MazeControls.Length)
                    grid.AddChild(MazeControlRow(MazeControls[row + side * rows]));

        column.AddChild(new HSeparator());
        var light = MakeLabel("Mara can only use things, and talk to people, when there is light.\nThe flashlight recharges by itself while it is off.", 23, new Color(1f, 0.88f, 0.6f));
        light.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(light);

        _mazeGuideStart = MakeButton("Start Walking", 26);
        _mazeGuideStart.Pressed += CloseMazeGuide;
        column.AddChild(_mazeGuideStart);
        // The same height as the button, so the card does not change size.
        _mazeGuideHeldNote = MakeLabel("Let Go of Tab to Close", 26);
        _mazeGuideHeldNote.HorizontalAlignment = HorizontalAlignment.Center;
        _mazeGuideHeldNote.VerticalAlignment = VerticalAlignment.Center;
        _mazeGuideHeldNote.CustomMinimumSize = new Vector2(0, _mazeGuideStart.GetCombinedMinimumSize().Y);
        column.AddChild(_mazeGuideHeldNote);
        AddChild(_mazeGuide);
    }

    private Control MazeControlRow((string[] Keys, string Does) control)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        row.AddThemeConstantOverride("separation", 8);
        var keys = new HBoxContainer { CustomMinimumSize = new Vector2(122, 0), Alignment = BoxContainer.AlignmentMode.End };
        keys.AddThemeConstantOverride("separation", 6);
        foreach (string key in control.Keys)
            keys.AddChild(TutorialChip(key, new Color(0.86f, 0.72f, 0.46f, 0.9f), new Color(0.2f, 0.17f, 0.12f, 0.95f), 22));
        row.AddChild(keys);
        var does = MakeLabel("  " + control.Does, 23);
        does.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(does);
        return row;
    }

    /// <summary>HedgeMaze calls this when Mara is ready to walk.</summary>
    public void ShowMazeGuideOnce()
    {
        var gs = GameState.Instance;
        if (gs == null || gs.HasFlag(MazeGuideSeenFlag) || _context != UiContext.Game || AnyPanelOpen())
            return;
        gs.SetFlag(MazeGuideSeenFlag);
        OpenMazeGuide();
    }

    /// <summary>Tab in the maze: the card stays up while the key is down.</summary>
    private void UpdateHeldMazeGuide(bool canShow)
    {
        bool tab = Input.IsActionPressed(InputSetup.RevealObjective);
        if (_mazeGuideHeld)
        {
            if (tab && _context == UiContext.Game)
                return;
            _mazeGuideHeld = false;
            _mazeGuide.Visible = false;
        }
        else if (tab && canShow && !_hudTourShowing && SceneManager.Instance?.CurrentScene is HedgeMaze)
        {
            _mazeGuideHeld = true;
            ShowMazeCard(held: true);
        }
    }

    private void ShowMazeCard(bool held)
    {
        _mazeGuideStart.Visible = !held;
        _mazeGuideHeldNote.Visible = held;
        _mazeGuide.Visible = true;
    }

    private void OpenMazeGuide()
    {
        _mazeGuideOpenedAt = Time.GetTicksMsec();
        ShowMazeCard(held: false);
        GetTree().Paused = true;
        AudioManager.Play(Sfx.PageTurn, -7f);
    }

    private void CloseMazeGuide()
    {
        // The click that ended the last line must not also close this.
        if (!_mazeGuide.Visible || Time.GetTicksMsec() - _mazeGuideOpenedAt < 400)
            return;
        _mazeGuideHeld = false;
        _mazeGuide.Visible = false;
        GetTree().Paused = false;
        AudioManager.Play(Sfx.UiBack, -6f);
    }
}
