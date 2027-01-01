using Godot;
using System;
using System.Threading.Tasks;

/// <summary>
/// Bottom-of-screen dialogue box with a typewriter effect: a walnut frame like
/// the ones in the hallway, with a brass name plate when someone else speaks.
///
/// Interaction model (reworked):
///  * Click / Space / Enter once → complete the current line instantly.
///  * Click again → advance. Auto-advance is opt-in via Settings
///    (the legacy per-line `durationInSeconds` becomes the auto-advance hold).
///  * SkipDialogue action (End) → fast-forwards the whole sequence.
///  * Typewriter blips every few characters; at high corruption the text
///    itself occasionally glitches before settling.
///  * Every line is written to the Memory Journal (GameState echoes), so
///    text from freed examine layers can be re-read (press J).
///
/// Calls serialize: a second ShowText waits for the first to finish
/// instead of stacking boxes.
/// </summary>
public partial class Dialogue : Control
{
    private static int _inputBlockCount = 0;

    // --- sequencing / input state (static: Dialogue instances are ephemeral) ---
    private static int _activeCount;
    private static readonly System.Collections.Generic.Dictionary<string, FontFile> _fonts = new();
    private static FontFile FontAt(string path) =>
        _fonts.TryGetValue(path, out var font) ? font : _fonts[path] = GD.Load<FontFile>(path);
    // Kept once loaded. Loading them again for every line can meet the old
    // copy just as it is being cleaned up.
    private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _art = new();
    private static Texture2D ArtOf(string name) =>
        _art.TryGetValue(name, out var art)
            ? art
            : _art[name] = GD.Load<Texture2D>($"res://assets/images/ui/{name}.png");
    private static bool _advanceRequested;
    private static ulong _chainSkipUntilMsec;
    private static ulong _lineStartedMsec;
    private static bool _mouseReleasedSinceLineStart;

    public NinePatchRect _backgroundRect;
    public Label _dialogueLabel;
    private ColorRect _inputBlocker;
    private Label _advanceIndicator;
    private string _fullText;
    private static readonly Color TextColor = new(0.95f, 0.9f, 0.8f);
    private string _fontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";
    private int _fontSize = 32;
    private bool _typingDone;
    private Theme _labelTheme;
    private NinePatchRect _namePlate;
    private TextureRect _advanceArrow;

    // Raised when the player leaves for the main menu: every line on screen,
    // and every line still queued behind it, belongs to the room she left.
    private static int _generation;
    private static CanvasLayer _currentLayer;

    /// <summary>Drop whatever is being said and whatever was about to be.</summary>
    public static void CancelAll()
    {
        _generation++;
        _advanceRequested = false;
        _chainSkipUntilMsec = 0;
        EndPanic();
        // Hidden, not freed: whoever is waiting for the line must still get
        // its answer. ShowText frees it as soon as it notices.
        if (_currentLayer != null && GodotObject.IsInstanceValid(_currentLayer))
            _currentLayer.Visible = false;
        _currentLayer = null;
        _activeCount = 0;
        _inputBlockCount = 0;
        _blocksByOwner.Clear();
    }

    public static bool IsInputBlocked => _inputBlockCount > 0;
    public static bool IsShowing => _activeCount > 0;

    private static readonly System.Collections.Generic.Dictionary<Node, int> _blocksByOwner = new();

    /// <summary>Hold the player's input until the matching End.
    ///
    /// A room passes itself as the owner. If it is left halfway through a
    /// scene, whatever that scene was waiting for never comes back, and its
    /// End would never run: the block goes with the room instead.</summary>
    public static void BeginInputBlock(Node owner = null)
    {
        // Already left: there is no room here to hold still.
        if (owner != null && (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree()))
            return;
        _inputBlockCount++;
        if (owner == null)
            return;
        if (_blocksByOwner.TryGetValue(owner, out int held))
        {
            _blocksByOwner[owner] = held + 1;
            return;
        }
        _blocksByOwner[owner] = 1;
        owner.TreeExited += () =>
        {
            if (_blocksByOwner.Remove(owner, out int left))
                _inputBlockCount = Math.Max(0, _inputBlockCount - left);
        };
    }

    public static void EndInputBlock(Node owner = null)
    {
        if (owner != null)
        {
            if (!_blocksByOwner.TryGetValue(owner, out int held))
                return; // it already went, with the room
            if (held > 0)
                _blocksByOwner[owner] = held - 1;
            else
                return;
        }
        if (_inputBlockCount > 0)
            _inputBlockCount--;
    }

    // -------------------------------------------------------- weather
    // Sometimes the house's weather gets its hands on the words
    // themselves. A gust sets a deadline; until it passes, the whole
    // speech plate shivers and drifts, as if the line were being
    // spoken into a wind. Static, because Dialogue instances are
    // ephemeral: a line that begins mid-gust shivers too.

    private static ulong _gustUntilMsec;
    private static float _gustStrength;

    public static void Gust(float seconds, float strength = 1f)
    {
        if (Settings.ReduceMotionOrDefault())
            return;
        _gustUntilMsec = Time.GetTicksMsec() +
            (ulong)Mathf.RoundToInt(seconds * 1000f);
        _gustStrength = Mathf.Max(_gustStrength, strength);
    }

    // Panic gets into the words differently from weather: not a
    // passing lean, but a rapid, uneven tremor that stays with
    // every line until the moment that caused it is over. The
    // owner must end it; LockpickPuzzle also ends it on _ExitTree
    // so the state can never leak into an unrelated conversation.
    private static bool _panicActive;
    private static float _panicStrength;

    public static void BeginPanic(float strength = 1f)
    {
        _panicActive = true;
        _panicStrength = Mathf.Clamp(
            Mathf.Max(_panicStrength, strength), 0.1f, 2.2f);
    }

    public static void EndPanic()
    {
        _panicActive = false;
        _panicStrength = 0f;
    }

    // ------------------------------------------------------------ input hooks

    /// <summary>Called by GameUI's root-level _Input (always reachable, unlike
    /// input inside the dialogue's own SubViewport).</summary>
    public static void NotifyAdvancePressed()
    {
        if (!IsShowing)
            return;

        // Ignore the very click that opened the line (same input event) and
        // require the mouse to have been released at least once since.
        if (Time.GetTicksMsec() - _lineStartedMsec < 220)
            return;
        if (!_mouseReleasedSinceLineStart && Input.IsMouseButtonPressed(MouseButton.Left))
            return;

        _advanceRequested = true;
    }

    public static void NotifySkipPressed()
    {
        if (!IsShowing)
            return;

        _advanceRequested = true;
        _chainSkipUntilMsec = Time.GetTicksMsec() + 1500;
    }

    /// <summary>The skip key was let go: the line on screen is the last one
    /// skipped, and the next one is spoken normally.</summary>
    public static void EndSkip() => _chainSkipUntilMsec = 0;

    private static bool ChainSkipActive => Time.GetTicksMsec() < _chainSkipUntilMsec;

    public override void _Input(InputEvent @event)
    {
        // Best-effort path when events do reach this SubViewport;
        // GameUI.NotifyAdvancePressed is the guaranteed one.
        if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
            NotifyAdvancePressed();
        else if (@event.IsActionPressed(InputSetup.AdvanceDialogue))
            NotifyAdvancePressed();
        else if (@event.IsActionPressed(InputSetup.SkipDialogue))
            NotifySkipPressed();
    }

    public override void _Process(double delta)
    {
        if (!Input.IsMouseButtonPressed(MouseButton.Left))
            _mouseReleasedSinceLineStart = true;

        // Wind and panic both get their hands on the words. A
        // gust is a fast shiver over a slower lean, settling as
        // its deadline dies. Panic is quicker, less even, and
        // does not politely expire in the middle of a line: it
        // trembles until its owner says the moment is over.
        ulong nowMsec = Time.GetTicksMsec();
        double t = nowMsec / 1000.0;
        Vector2 weatherOffset = Vector2.Zero;
        if (nowMsec < _gustUntilMsec)
        {
            float remain = (float)(_gustUntilMsec - nowMsec) / 1000f;
            float amp = Mathf.Min(1f, remain / 0.9f) * 8f * _gustStrength;
            weatherOffset += new Vector2(
                (float)(Math.Sin(t * 23.0) * amp + Math.Sin(t * 6.7) * amp * 1.7f),
                (float)(Math.Sin(t * 31.0 + 1.3) * amp * 0.45f));
        }
        else
        {
            _gustStrength = 0f;
        }

        if (_panicActive && !Settings.ReduceMotionOrDefault())
        {
            float amp = 6.5f * _panicStrength;
            weatherOffset += new Vector2(
                (float)((Math.Sin(t * 41.0) +
                    0.6 * Math.Sin(t * 67.0 + 1.9) +
                    0.35 * Math.Sin(t * 97.0)) * amp * 0.62),
                (float)((Math.Sin(t * 53.0 + 0.7) +
                    0.55 * Math.Cos(t * 79.0 + 2.1)) * amp * 0.5));
        }
        Position = weatherOffset;

        if (_advanceIndicator != null)
        {
            _advanceIndicator.Visible = _typingDone;
            if (_typingDone)
            {
                float a = Settings.ReduceMotionOrDefault()
                    ? 0.75f
                    : 0.68f + 0.2f * (float)Math.Sin(Time.GetTicksMsec() / 280.0);
                var m = _advanceIndicator.Modulate;
                m.A = a;
                _advanceIndicator.Modulate = m;
                // The arrow nods, a whole block at a time.
                _advanceArrow.Visible = true;
                _advanceArrow.Modulate = new Color(1, 1, 1, _advanceIndicator.SelfModulate.A);
                float nod = Settings.ReduceMotionOrDefault() || nowMsec / 450 % 2 == 0 ? 0f : Block;
                _advanceArrow.OffsetTop = _advanceIndicator.OffsetBottom - ArrowHeight - Block + nod;
                _advanceArrow.OffsetBottom = _advanceArrow.OffsetTop + ArrowHeight;
            }
        }
    }

    // ------------------------------------------------------------- construction

    // The frame is drawn in pieces by tools/build_dialogue_box.py: corners stay
    // as they are and edges repeat, so it is never stretched. All of it sits
    // on the art's 3-pixel grid, so sizes here are whole blocks.
    private const float Block = 3f;
    private const int BoxCorner = 42;
    private const int PlateCorner = 15;
    private const float PlateHeight = 36f;
    private const float ArrowHeight = 18f;
    private const float WidestBox = 1056f;
    private const float NarrowestBox = 420f;
    private const float EasyLine = 720f; // longer than this, and a line is split
    private const float BoxBottom = -66f;
    private const float TextSide = 42f; // from the box's edge to the words
    private const float TextTop = 23f;
    private const float TextBottom = 21f;
    private const float AdvanceRowHeight = 27f;

    private static NinePatchRect Framed(string name, int corner)
    {
        var patch = new NinePatchRect
        {
            Texture = ArtOf(name),
            TextureFilter = TextureFilterEnum.Nearest,
            AxisStretchHorizontal = NinePatchRect.AxisStretchMode.Tile,
            AxisStretchVertical = NinePatchRect.AxisStretchMode.Tile,
            PatchMarginLeft = corner,
            PatchMarginTop = corner,
            PatchMarginRight = corner,
            PatchMarginBottom = corner,
            AnchorLeft = 0.5f,
            AnchorTop = 1,
            AnchorRight = 0.5f,
            AnchorBottom = 1,
            Modulate = new Color(1, 1, 1, 0),
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Pausable,
        };
        return patch;
    }

    public void Initialize()
    {
        Name = "DialogueUI";
        // Pausable so the pause menu truly freezes mid-line; GameUI (Always)
        // owns all input while paused.
        ProcessMode = ProcessModeEnum.Pausable;
        ZIndex = 100;
        Visible = true;
        SetAnchorsPreset(LayoutPreset.FullRect);

        _inputBlocker = new ColorRect
        {
            Name = "InputBlocker",
            Color = new Color(0, 0, 0, 0),
            MouseFilter = MouseFilterEnum.Stop,
            ProcessMode = ProcessModeEnum.Pausable,
        };
        _inputBlocker.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_inputBlocker);

        _backgroundRect = Framed("dialogue_box", BoxCorner);
        _backgroundRect.Name = "Background";
        _backgroundRect.OffsetBottom = BoxBottom;
        AddChild(_backgroundRect);

        _dialogueLabel = new Label
        {
            Name = "DialogueText",
            AnchorLeft = 0.5f,
            AnchorTop = 1,
            AnchorRight = 0.5f,
            AnchorBottom = 1,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            Modulate = new Color(1, 1, 1, 0),
            ProcessMode = ProcessModeEnum.Pausable,
        };
        AddChild(_dialogueLabel);

        _advanceIndicator = new Label
        {
            Name = "AdvanceIndicator",
            Text = "Click to continue   ·   Hold Ctrl to skip",
            AnchorLeft = 0.5f,
            AnchorTop = 1,
            AnchorRight = 0.5f,
            AnchorBottom = 1,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Modulate = new Color(1, 1, 1, 0),
            Visible = false,
            ProcessMode = ProcessModeEnum.Pausable,
        };
        AddChild(_advanceIndicator);

        _advanceArrow = new TextureRect
        {
            Name = "AdvanceArrow",
            Texture = ArtOf("dialogue_arrow"),
            TextureFilter = TextureFilterEnum.Nearest,
            AnchorLeft = 0.5f,
            AnchorTop = 1,
            AnchorRight = 0.5f,
            AnchorBottom = 1,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_advanceArrow);

        var font = FontAt(_fontPath);
        _labelTheme = new Theme();
        var theme = _labelTheme;
        if (font != null)
            theme.SetFont("font", "Label", font);
        theme.SetFontSize("font_size", "Label", _fontSize);
        theme.SetColor("font_color", "Label", TextColor);
        _dialogueLabel.Theme = theme;

        var indicatorTheme = new Theme();
        if (font != null)
            indicatorTheme.SetFont("font", "Label", font);
        indicatorTheme.SetFontSize("font_size", "Label", 17);
        indicatorTheme.SetColor("font_color", "Label", new Color(0.82f, 0.7f, 0.5f));
        _advanceIndicator.Theme = indicatorTheme;
    }

    public override void _Ready() { }

    // ---------------------------------------------------------------- playback

    public static async Task ShowText(
        Node caller,
        string text,
        float durationInSeconds,
        string fontPath = null,
        int? fontSize = null,
        bool forceAboveUi = false,
        string speaker = null)
    {
        // A room can be left between two of its lines: it is then still valid
        // for a moment but out of the tree, and has nothing more to say.
        if (caller == null || !GodotObject.IsInstanceValid(caller) || !caller.IsInsideTree() ||
            string.IsNullOrWhiteSpace(text))
            return;

        var tree = caller.GetTree();
        var root = tree.Root;

        // Serialize: wait for any line already on screen (prevents stacked
        // boxes when several handlers fire from the same click).
        int generation = _generation;
        while (_activeCount > 0)
        {
            if (!GodotObject.IsInstanceValid(caller))
                return;
            await root.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (generation != _generation)
                return;
        }

        _activeCount++;
        BeginInputBlock();

        var dialogueProcessMode = forceAboveUi
            ? ProcessModeEnum.Always
            : ProcessModeEnum.Pausable;
        var container = new SubViewportContainer
        {
            Name = "DialogueContainer",
            Stretch = true,
            ProcessMode = dialogueProcessMode,
        };
        container.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var subViewport = new SubViewport
        {
            Name = "DialogueViewport",
            Size = new Vector2I(1152, 648),
            TransparentBg = true,
        };
        subViewport.SetSize2DOverride(new Vector2I(1152, 648));
        subViewport.SetSize2DOverrideStretch(true);
        container.AddChild(subViewport);

        var dialogue = new Dialogue
        {
            _fullText = text
        };

        if (fontPath != null) dialogue._fontPath = fontPath;
        if (fontSize.HasValue) dialogue._fontSize = fontSize.Value;

        dialogue.Initialize();
        dialogue.NameSpeaker(speaker);
        subViewport.AddChild(dialogue);
        // Ordinary speech uses canvas layer 2: above the room and below
        // GameUI (90). A blocked-action line may opt above the UI so it can
        // still be read when the player tries the action from a paused menu.
        var layer = new CanvasLayer
        {
            Name = "DialogueLayer",
            Layer = forceAboveUi ? 100 : 2,
            ProcessMode = dialogueProcessMode,
        };
        layer.AddChild(container);
        root.AddChild(layer);
        _currentLayer = layer;

        _lineStartedMsec = Time.GetTicksMsec();
        _mouseReleasedSinceLineStart = false;
        _advanceRequested = false;
        bool chainSkipped = ChainSkipActive;
        if (chainSkipped)
            _chainSkipUntilMsec = Time.GetTicksMsec() + 1500; // keep the chain alive

        GameState.Instance?.LogEcho(text);

        try
        {
            await dialogue.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            dialogue.FitBoxToText();
            await dialogue.PlayFadeInAnimation(chainSkipped ? 0f : 0.3f);
            await dialogue.PlayTypewriterAnimation(chainSkipped);
            await dialogue.WaitForAdvance(durationInSeconds, chainSkipped);
            await dialogue.PlayFadeOutAnimation(chainSkipped || ChainSkipActive ? 0f : 0.22f);
        }
        catch (Exception e)
        {
            Logger.Error("[ Dialogue.ShowText ] Exception: " + e.Message);
        }
        finally
        {
            // CancelAll has already cleared the counts for an older run.
            layer.QueueFree();
            if (generation == _generation)
            {
                _currentLayer = null;
                _activeCount = Math.Max(0, _activeCount - 1);
                EndInputBlock();
            }
        }
    }

    /// <summary>Who is talking, when it is not Mara herself: a brass plate on
    /// the frame's upper left edge, like the ones under the hallway pictures.</summary>
    private void NameSpeaker(string speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
            return;
        const int size = 22;
        var font = FontAt(_fontPath);
        var label = new Label
        {
            Text = speaker,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.SetAnchorsPreset(LayoutPreset.FullRect);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(0.11f, 0.06f, 0.03f));
        float words = 200f;
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
            words = font.GetStringSize(speaker, HorizontalAlignment.Left, -1, size).X;
        }
        _namePlate = Framed("dialogue_name_plate", PlateCorner);
        _namePlate.Name = "NamePlate";
        _namePlate.PatchMarginTop = _namePlate.PatchMarginBottom = (int)PlateHeight / 2;
        _namePlate.OffsetRight = WholeBlocks(words + 42f); // FitBoxToText moves it into place
        _namePlate.AddChild(label);
        AddChild(_namePlate);
    }

    private static float WholeBlocks(float length) => Mathf.Ceil(length / Block) * Block;

    /// <summary>The narrowest width, in even steps, that still holds the line
    /// in as few rows as an easy reading width would: rows come out even,
    /// with no single word left over.</summary>
    private float EvenWidth(Font font, int size, float widest)
    {
        float Rows(float width) => font.GetMultilineStringSize(
            _fullText, HorizontalAlignment.Center, width, size).Y;

        float oneRow = font.GetStringSize(_fullText, HorizontalAlignment.Left, -1, size).X;
        if (oneRow <= EasyLine && !_fullText.Contains('\n'))
            return oneRow + 2f;
        float width = EasyLine;
        // More than three rows: a wide box reads better than a tall one.
        if (Rows(width) > font.GetHeight(size) * 3.5f)
            width = widest;
        float rows = Rows(width);
        while (width > 400f && Rows(width - 12f) <= rows)
            width -= 12f;
        return width;
    }

    /// <summary>
    /// Sizes the box to the line it is about to say, both ways. The wrapped
    /// text is measured with the real font first; the box stays centred and
    /// grows upward from its bottom edge, and the font steps down only when
    /// the box would otherwise grow taller than it should ever be. The words
    /// get a shade more room than was measured, so a row never breaks early.
    /// </summary>
    private void FitBoxToText()
    {
        if (_backgroundRect == null || _dialogueLabel == null)
            return;

        const float spare = 12f;
        const float widestText = WidestBox - TextSide * 2f - spare;
        const float minHeight = 96f;
        const float maxHeight = 264f;
        const float around = TextTop + AdvanceRowHeight + TextBottom;

        int size = _fontSize;
        float textWidth = widestText;
        float textHeight = 0f;
        var font = FontAt(_fontPath);
        if (font != null)
        {
            while (true)
            {
                textWidth = EvenWidth(font, size, widestText);
                textHeight = font.GetMultilineStringSize(
                    _fullText, HorizontalAlignment.Center, textWidth, size).Y;
                if (textHeight + around <= maxHeight || size <= 18)
                    break;
                size -= 2;
            }
        }

        // Whole blocks on each side of the middle keep it on the art's grid.
        float half = WholeBlocks(Mathf.Clamp(
            textWidth + spare + TextSide * 2f, NarrowestBox, WidestBox) / 2f);
        if (_namePlate != null)
            half = Mathf.Max(half, WholeBlocks((_namePlate.OffsetRight + 48f) / 2f));
        _backgroundRect.OffsetLeft = -half;
        _backgroundRect.OffsetRight = half;
        _dialogueLabel.OffsetLeft = TextSide - half;
        _dialogueLabel.OffsetRight = half - TextSide;
        _advanceIndicator.OffsetLeft = TextSide - half;
        _advanceIndicator.OffsetRight = half - TextSide - 18f;
        _advanceArrow.OffsetLeft = half - TextSide - 9f;
        _advanceArrow.OffsetRight = half - TextSide + 12f;
        if (_namePlate != null)
        {
            _namePlate.OffsetRight += 24f - half;
            _namePlate.OffsetLeft = 24f - half;
        }

        float top = BoxBottom - Mathf.Clamp(WholeBlocks(textHeight + around), minHeight, maxHeight);
        _backgroundRect.OffsetTop = top;
        _advanceIndicator.OffsetBottom = BoxBottom - TextBottom;
        _advanceIndicator.OffsetTop = _advanceIndicator.OffsetBottom - AdvanceRowHeight;
        _dialogueLabel.OffsetTop = top + TextTop;
        _dialogueLabel.OffsetBottom = _advanceIndicator.OffsetTop;
        if (_namePlate != null)
        {
            _namePlate.OffsetTop = top - 21f;
            _namePlate.OffsetBottom = _namePlate.OffsetTop + PlateHeight;
        }
        if (_labelTheme != null && size != _fontSize)
            _labelTheme.SetFontSize("font_size", "Label", size);
    }

    private async Task NextFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        while (GetTree().Paused && !Cancelled)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private readonly int _bornIn = _generation;
    private bool Cancelled => _bornIn != _generation;

    private async Task PlayFadeInAnimation(float duration)
    {
        if (duration <= 0f)
        {
            _backgroundRect.Modulate = _dialogueLabel.Modulate = Colors.White;
            if (_namePlate != null)
                _namePlate.Modulate = Colors.White;
            return;
        }
        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(_backgroundRect, "modulate:a", 1.0f, duration);
        tween.TweenProperty(_dialogueLabel, "modulate:a", 1.0f, duration);
        if (_namePlate != null)
            tween.TweenProperty(_namePlate, "modulate:a", 1.0f, duration);
        await ToSignal(tween, Tween.SignalName.Finished);
    }

    private async Task PlayTypewriterAnimation(bool instant)
    {
        // The whole line is laid out first and then shown letter by letter, so
        // the words stay where they are written.
        _dialogueLabel.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping;
        _dialogueLabel.Text = _fullText;
        _dialogueLabel.VisibleCharacters = 0;
        _dialogueLabel.Visible = true;
        _dialogueLabel.SelfModulate = new Color(1, 1, 1, 1);
        _typingDone = false;

        float cps = Settings.TextSpeedOrDefault();
        if (instant || cps <= 0f)
        {
            _dialogueLabel.VisibleCharacters = -1;
            _typingDone = true;
            _advanceRequested = false;
            return;
        }

        double secondsPerChar = 1.0 / cps;
        double accumulator = 0;
        ulong lastMsec = Time.GetTicksMsec();
        int shown = 0;
        int blipCounter = 0;

        float glitchChance = 0f;
        var tier = GameState.Instance?.CurrentTier ?? CorruptionTier.Calm;
        if (tier >= CorruptionTier.Fractured && Settings.CorruptionIntensityOrDefault() > 0f)
            glitchChance = tier == CorruptionTier.Shattered ? 0.06f : 0.03f;
        const string glitchChars = "#%&@$?!";

        while (shown < _fullText.Length && !Cancelled)
        {
            if (_advanceRequested)
            {
                // First click: complete the line (don't advance yet).
                _advanceRequested = false;
                break;
            }

            await NextFrame();
            if (!GodotObject.IsInstanceValid(this))
                return;

            ulong now = Time.GetTicksMsec();
            accumulator += (now - lastMsec) / 1000.0;
            lastMsec = now;

            while (accumulator >= secondsPerChar && shown < _fullText.Length)
            {
                accumulator -= secondsPerChar;
                char c = _fullText[shown];

                if (glitchChance > 0f && !char.IsWhiteSpace(c) && GD.Randf() < glitchChance)
                {
                    // The memory writes it wrong for a beat, then corrects itself.
                    char wrong = glitchChars[(int)(GD.Randi() % glitchChars.Length)];
                    _dialogueLabel.Text = _fullText[..shown] + wrong + _fullText[(shown + 1)..];
                    _dialogueLabel.VisibleCharacters = shown + 1;
                    await NextFrame();
                    if (!GodotObject.IsInstanceValid(this))
                        return;
                    _dialogueLabel.Text = _fullText;
                }

                shown++;
                _dialogueLabel.VisibleCharacters = shown;

                if (!char.IsWhiteSpace(c) && ++blipCounter >= 3)
                {
                    blipCounter = 0;
                    AudioManager.PlayVaried(Sfx.DialogueBlip, -12f, 1f, 0.05f);
                }
            }
        }

        _dialogueLabel.VisibleCharacters = -1;
        _typingDone = true;
    }

    private async Task WaitForAdvance(float legacyHoldSeconds, bool chainSkipped)
    {
        if (chainSkipped)
        {
            await NextFrame();
            return;
        }

        bool auto = Settings.AutoAdvanceOrDefault();
        double hold = auto
            ? Mathf.Clamp(Mathf.Max(legacyHoldSeconds, 0.9f + _fullText.Length * 0.028f), 1.2f, legacyHoldSeconds + 3f)
            : double.PositiveInfinity;

        double waited = 0;
        ulong lastMsec = Time.GetTicksMsec();
        bool playedAdvanceCue = false;

        while (!_advanceRequested && waited < hold && !Cancelled)
        {
            await NextFrame();
            if (!GodotObject.IsInstanceValid(this))
                return;

            ulong now = Time.GetTicksMsec();
            waited += (now - lastMsec) / 1000.0;
            lastMsec = now;
        }

        if (_advanceRequested && !playedAdvanceCue && !Cancelled)
            AudioManager.Play(Sfx.DialogueAdvance, -9f);

        _advanceRequested = false;
    }

    private async Task PlayFadeOutAnimation(float duration)
    {
        if (!GodotObject.IsInstanceValid(this) || _backgroundRect == null || Cancelled || duration <= 0f)
            return;

        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(_backgroundRect, "modulate:a", 0.0f, duration);
        tween.TweenProperty(_dialogueLabel, "modulate:a", 0.0f, duration);
        if (_namePlate != null)
            tween.TweenProperty(_namePlate, "modulate:a", 0.0f, duration);
        tween.TweenProperty(_advanceIndicator, "self_modulate:a", 0.0f, duration);
        await ToSignal(tween, Tween.SignalName.Finished);
    }
}
