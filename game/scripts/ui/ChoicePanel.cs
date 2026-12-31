using System;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// A short question with a few answers, over the room. Answers can be
/// clicked or picked with the number keys. The room holds still meanwhile.
/// </summary>
public partial class ChoicePanel : CanvasLayer
{
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";

    public const int Abandoned = -1;
    public const int TimeRanOut = -2;

    /// <summary>The maze hides the mouse; it needs it back while this is up.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>What is being asked, for tests and hints.</summary>
    public static ChoicePanel Current { get; private set; }

    public string[] Options { get; private set; } = Array.Empty<string>();
    private int _answer = Abandoned;
    private bool _answered;
    private Key _hotkey = Key.None;

    public static Task<int> Ask(Node caller, string prompt, params string[] options) =>
        AskCore(caller, prompt, options, Key.None, 0f, null);

    /// <summary>One way of remembering, offered by name and by its key.</summary>
    public static async Task<bool> OfferVerb(Node caller, string prompt, string label, Key key) =>
        await AskCore(caller, prompt, new[] { label }, key, 0f, null) == 0;

    /// <summary>Answers that are all ways out. Leaving them alone for the
    /// whole time returns <see cref="TimeRanOut"/>.</summary>
    public static Task<int> AskWhileStaying(Node caller, string prompt, string[] options,
        float seconds, Action<float> onProgress) =>
        AskCore(caller, prompt, options, Key.None, seconds, onProgress);

    private static async Task<int> AskCore(Node caller, string prompt, string[] options,
        Key hotkey, float seconds, Action<float> onProgress)
    {
        if (caller == null || !GodotObject.IsInstanceValid(caller) || !caller.IsInsideTree())
            return Abandoned;

        var panel = new ChoicePanel
        {
            Name = "ChoicePanel",
            Layer = 3,
            Options = options,
            _hotkey = hotkey,
            ProcessMode = ProcessModeEnum.Pausable,
        };
        panel.Build(prompt);
        caller.GetTree().Root.AddChild(panel);
        IsOpen = true;
        Current = panel;
        Dialogue.BeginInputBlock();
        try
        {
            float passed = 0f;
            var tree = caller.GetTree();
            while (!panel._answered)
            {
                await panel.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                if (!GodotObject.IsInstanceValid(caller) || !caller.IsInsideTree())
                    return Abandoned;
                if (seconds <= 0f || tree.Paused)
                    continue;
                passed += (float)panel.GetProcessDeltaTime();
                onProgress?.Invoke(Mathf.Clamp(passed / seconds, 0f, 1f));
                if (passed >= seconds)
                    return TimeRanOut;
            }
            return panel._answer;
        }
        finally
        {
            IsOpen = false;
            Current = null;
            Dialogue.EndInputBlock();
            panel.QueueFree();
        }
    }

    private void Build(string prompt)
    {
        var font = GD.Load<FontFile>(FontPath);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        column.AnchorLeft = column.AnchorRight = 0.5f;
        column.AnchorTop = column.AnchorBottom = 1f;
        column.OffsetLeft = -330f;
        column.OffsetRight = 330f;
        column.OffsetTop = -330f;
        column.OffsetBottom = -72f;
        column.AddThemeConstantOverride("separation", 8);
        AddChild(column);

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            var label = new Label
            {
                Text = prompt,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.Word,
                CustomMinimumSize = new Vector2(660f, 0f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            Style(label, font, 23, new Color(0.97f, 0.9f, 0.74f));
            label.AddThemeConstantOverride("outline_size", 8);
            label.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.03f, 0.03f, 0.9f));
            column.AddChild(label);
        }

        for (int i = 0; i < Options.Length; i++)
        {
            int index = i;
            var button = new Button
            {
                Text = Options.Length > 1 ? $"{i + 1}.  {Options[i]}" : Options[i],
                CustomMinimumSize = new Vector2(660f, 44f),
                FocusMode = Control.FocusModeEnum.None,
                AutowrapMode = TextServer.AutowrapMode.Word,
            };
            Style(button, font, 22, new Color(0.95f, 0.9f, 0.8f));
            button.AddThemeColorOverride("font_hover_color", new Color(1f, 0.95f, 0.78f));
            button.AddThemeStyleboxOverride("normal", Plate(new Color(0.06f, 0.045f, 0.045f, 0.88f), 0.5f));
            button.AddThemeStyleboxOverride("hover", Plate(new Color(0.24f, 0.13f, 0.16f, 0.94f), 0.95f));
            button.AddThemeStyleboxOverride("pressed", Plate(new Color(0.32f, 0.16f, 0.2f, 0.96f), 1f));
            button.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -12f);
            button.Pressed += () => Answer(index);
            column.AddChild(button);
        }
    }

    private static void Style(Control control, Font font, int size, Color colour)
    {
        if (font != null)
            control.AddThemeFontOverride("font", font);
        control.AddThemeFontSizeOverride("font_size", size);
        control.AddThemeColorOverride("font_color", colour);
    }

    private static StyleBoxFlat Plate(Color fill, float edge)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = new Color(0.78f, 0.63f, 0.42f, edge) };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(4);
        box.SetContentMarginAll(8);
        return box;
    }

    public void Answer(int index)
    {
        if (_answered || index < 0 || index >= Options.Length)
            return;
        AudioManager.Play(Sfx.UiClick, -8f);
        _answer = index;
        _answered = true;
    }

    public override void _Input(InputEvent @event)
    {
        if (_answered || GetTree().Paused || @event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        int number = (int)key.PhysicalKeycode - (int)Key.Key1;
        if (_hotkey != Key.None && key.PhysicalKeycode == _hotkey)
            Answer(0);
        else if (Options.Length > 1 && number >= 0 && number < Options.Length)
            Answer(number);
        else
            return;
        GetViewport().SetInputAsHandled();
    }
}
