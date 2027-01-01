using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

/// <summary>
/// Base class for every clickable examine layer.
/// Left-click cycles Examine1 → Examine2 → … and plays the layer's dialogue.
/// The last layer is the truth of the thing. Looking again at a layer that has
/// been seen already wears the memory down.
/// </summary>
public partial class ExamineHandler : TileMapLayer
{
    [Export(PropertyHint.MultilineText)] public string ExamineText = "";
    [Export] public float DialogueDuration = 3f;
    [Export(PropertyHint.MultilineText)] public string DialogueDurationText = "";
    [Export] public int DialogueFontSize = 32;
    [ExportCategory("Hover Cursor")]
    [Export(PropertyHint.File, "*.png,*.webp,*.jpg")] public string UnlockedCursorTexturePath = "res://assets/images/ui/cursor_magnifier.png";
    [Export(PropertyHint.File, "*.png,*.webp,*.jpg")] public string LockedCursorTexturePath = "res://assets/images/ui/cursor_magnifier_locked.png";
    [Export] public bool HoverEnabled = true;
    [ExportCategory("Audio")]
    [Export] public string ExamineSfxId = Sfx.Examine;

    private bool _isHovering = false;
    private string _roomNameCache;
    private string _currentHoverCursorTexturePath = string.Empty;
    private Rect2I _usedRect;
    private bool _hasUsedRect;
    private int _cachedTrackerVersion = -1;
    private bool _cachedRoomReady;
    private static ulong _lastHoverTickMsec;

    // Painted things overlap: the letter lies on the desk, a chair stands in
    // front of the shelf. Only the front one may answer the mouse, both to
    // the hover and to the click, or two of them fight over the cursor.
    private static readonly List<ExamineHandler> Live = new();
    private static ulong _frontFrame = ulong.MaxValue;
    private static ExamineHandler _front;
    private static Vector2 _frontAt;

    private bool ShownNow => Modulate.A > 0.5f || (GetParent()?.Name.ToString().EndsWith("Final") ?? false);

    /// <summary>The one examine layer the mouse is really on, or null.</summary>
    protected ExamineHandler UnderMouse()
    {
        ulong frame = Engine.GetProcessFrames();
        Vector2 mouse = GetGlobalMousePosition();
        if (_frontFrame == frame && _frontAt == mouse && (_front == null || IsInstanceValid(_front)))
            return _front;
        _frontFrame = frame;
        _frontAt = mouse;
        _front = null;
        foreach (var layer in Live)
        {
            if (!IsInstanceValid(layer) || !layer.IsInsideTree() || layer.IsQueuedForDeletion() ||
                !layer.HoverEnabled || !layer.ShownNow || !layer.MouseOnTile(out _))
                continue;
            if (_front == null || layer.IsGreaterThan(_front))
                _front = layer;
        }
        if (_front != null && GameUI.Instance?.IsPointOverInteractiveHud(mouse) == true)
            _front = null;
        return _front;
    }

    /// <summary>What to call this thing on its name tag.</summary>
    private string TagName()
    {
        string room = _roomNameCache ??= RoomExamineTracker.ResolveRoomName(this);
        return (GetParent()?.Name.ToString()) switch
        {
            "CupExclude" => "Left Cup",
            "Cup2" => "Right Cup",
            "Toast" => "Toast",
            "Window" => "Window",
            "Note" => room == "Room3" ? "Note on the Board" : "Note on the Fridge",
            "Clock" => "Clock",
            "Calendar" => "Calendar",
            "Drawing" => "Drawing",
            "DrawerFinal" => "Locked Cabinet",
            "Bookshelf" => "Bookshelf",
            "Phone" => "Telephone",
            "Painting" => "Drawing",
            "LeftChair" => "Green Chair",
            "RightChair" => "Brown Chair",
            "TableFinal" => "Desk Drawer",
            "Letter" => "Letter",
            "Globe" => "Globe",
            "Bag" => "School Bag",
            "Bed" => "Bed",
            "JarsFinal" => "Jars",
            _ => string.Empty,
        };
    }

    private Rect2 _artRect;

    /// <summary>The painted part of this layer, in screen coordinates. Tiles
    /// are padded with nothing, so the picture itself is measured, once.</summary>
    private Rect2 FrameRect()
    {
        if (_artRect.Size == Vector2.Zero)
            _artRect = MeasureArt();
        return (GlobalTransform * _artRect).Grow(5f);
    }

    private Rect2 MeasureArt()
    {
        Vector2 tile = TileSet?.TileSize ?? new Vector2I(16, 16);
        var pictures = new Dictionary<int, (TileSetAtlasSource Source, Image Image)>();
        Rect2? all = null;
        foreach (Vector2I cell in GetUsedCells())
        {
            int id = GetCellSourceId(cell);
            if (!pictures.TryGetValue(id, out var atlas))
            {
                var source = TileSet?.GetSource(id) as TileSetAtlasSource;
                var image = source?.Texture?.GetImage();
                if (image?.IsCompressed() == true)
                    image.Decompress();
                pictures[id] = atlas = (source, image);
            }
            var part = new Rect2(MapToLocal(cell) - tile / 2f, tile);
            if (atlas.Image != null)
            {
                Rect2I region = atlas.Source.GetTileTextureRegion(GetCellAtlasCoords(cell));
                Rect2I solid = atlas.Image.GetRegion(region).GetUsedRect();
                if (solid.Size.X == 0 || solid.Size.Y == 0)
                    continue;
                part = new Rect2(part.Position + (Vector2)solid.Position * tile / region.Size,
                    (Vector2)solid.Size * tile / region.Size);
            }
            all = all?.Merge(part) ?? part;
        }
        return all ?? new Rect2(MapToLocal(_usedRect.Position) - tile / 2f, (Vector2)_usedRect.Size * tile);
    }


    public override void _Ready()
    {
        SetProcess(true);
        SetProcessInput(true);
        Live.Add(this);

        // Cache the tile bounds once: the per-frame hover test then only pays
        // for a rect check on the ~one layer actually under the mouse.
        _usedRect = GetUsedRect();
        _hasUsedRect = _usedRect.Size.X > 0 && _usedRect.Size.Y > 0;

        var (offset, strength) = ShadowFor(GetParent()?.Name.ToString());
        if (strength > 0f)
            ExamineHelper.CastShadow(this, offset, strength);
        RestoreExaminedState();
    }

    /// <summary>Things on a wall throw a small shadow down and to the side;
    /// things on a table or the floor, a flatter one underneath.</summary>
    private static (Vector2 Offset, float Strength) ShadowFor(string thing) => thing switch
    {
        "Clock" or "Calendar" or "Drawing" or "Note" or "Phone" or "Painting" => (new Vector2(5, 7), 0.5f),
        "DrawerFinal" => (new Vector2(7, 12), 0.45f),
        "CupExclude" or "Cup2" or "Toast" or "Letter" or "Globe" => (new Vector2(6, 5), 0.5f),
        "Bag" => (new Vector2(9, 5), 0.5f),
        "Bed" => (new Vector2(-8, 9), 0.4f),
        _ => (Vector2.Zero, 0f),
    };

    /// <summary>
    /// Rooms can be left and re-entered now (step-back navigation, Continue):
    /// rebuild this object's examine layers from the tracker so re-entering
    /// doesn't reset objects to their first layer — which would look wrong
    /// and let the corruption-free first look be repeated forever. Runs once
    /// per object: the first sibling layer to ready up does it for all.
    /// </summary>
    private void RestoreExaminedState()
    {
        var parent = GetParent();
        if (parent == null)
            return;

        string objectName = parent.Name.ToString();
        if (objectName.EndsWith("Final"))
            return;

        if (parent.HasMeta("examine_restored"))
            return;
        parent.SetMeta("examine_restored", true);

        string roomName = RoomExamineTracker.ResolveRoomName(this);
        var clicked = RoomExamineTracker.GetClickedLayers(roomName, objectName);

        if (clicked == null || clicked.Count == 0)
            return;

        ExamineHelper.RestoreLayers(this, clicked);
    }

    public override void _ExitTree()
    {
        Live.Remove(this);
        if (_front == this)
            _front = null;
        // Always clean up cursor on removal, regardless of any state flags.
        if (_isHovering)
        {
            CursorHelper.EndHover(this);
            HoverFrame.Hide(this);
            _isHovering = false;
            _currentHoverCursorTexturePath = string.Empty;
        }
    }

    private bool MouseOnTile(out Vector2I cell)
    {
        Vector2 localMouse = ToLocal(GetGlobalMousePosition());
        cell = LocalToMap(localMouse);
        if (_hasUsedRect && !_usedRect.HasPoint(cell))
            return false;
        return GetCellSourceId(cell) != -1;
    }

    /// <summary>What this object sounds like when examined. An explicit
    /// per-scene ExamineSfxId wins; otherwise the object name picks a fitting
    /// sound/pitch from the pack, so a clock ticks and paper rustles.</summary>
    private (string id, float pitch) ResolveExamineSound()
    {
        if (!string.IsNullOrWhiteSpace(ExamineSfxId) && ExamineSfxId != Sfx.Examine)
            return (ExamineSfxId, 1f);

        string obj = GetParent()?.Name.ToString() ?? string.Empty;
        return obj switch
        {
            "Clock" => (Sfx.ClockTick, 1f),
            "Calendar" or "Note" or "Letter" or "Drawing" or "Bookshelf" => (Sfx.PageTurn, 1f),
            "Cup" or "Cup2" or "CupExclude" => (Sfx.DialTick, 1.7f), // ceramic tick
            "Toast" => (Sfx.Examine, 1.1f),
            "Window" => (Sfx.Examine, 1.2f),
            "Phone" => (Sfx.KeyType, 0.85f),                          // mechanical click
            "Globe" => (Sfx.Examine, 0.8f),                           // heavy wood
            "Painting" => (Sfx.Examine, 0.95f),
            "LeftChair" or "RightChair" => (Sfx.Examine, 0.85f),
            "Jars" => (Sfx.WordChime, 1.3f),                          // glass
            "Bag" => (Sfx.PageTurn, 0.75f),                           // soft rustle
            "Bed" => (Sfx.Examine, 0.7f),                             // muffled cloth
            _ => (Sfx.Examine, 1f),
        };
    }

    /// <summary>Faint paper-brush tick on hover-enter, throttled so sweeping
    /// the mouse across a crowded shelf doesn't machine-gun.</summary>
    private static void PlayHoverTick()
    {
        ulong now = Time.GetTicksMsec();
        if (now - _lastHoverTickMsec < 90)
            return;
        _lastHoverTickMsec = now;
        AudioManager.Play(Sfx.UiHover, -12f);
    }

    public override void _Input(InputEvent @event)
    {
        if (Dialogue.IsInputBlocked)
            return;

        // F is the house's hand: the same reach as a click, for
        // whatever the cursor is on. Clicking still works — this is
        // the keyboard's way in, not a replacement for the mouse.
        bool useKey = @event is InputEventKey keyEvent && keyEvent.Pressed &&
            !keyEvent.Echo && keyEvent.PhysicalKeycode == Key.F;
        bool useClick = @event is InputEventMouseButton mouseEvent && mouseEvent.Pressed &&
            mouseEvent.ButtonIndex == MouseButton.Left;
        if (!useKey && !useClick)
            return;

        // One painted-over pickup outranks every examine tile under
        // it: the sitting room's little door key, while it waits on
        // the table. Let its click pass untouched — claiming it here
        // (and marking it handled) is what made the key unclickable.
        if (this is not Room2 && Room2.ShouldYieldToDoorKey(GetGlobalMousePosition()))
            return;

        if (UnderMouse() != this)
            return;

        if (GameState.Instance?.BlockedByDark() == true)
        {
            GetTree().Root.SetInputAsHandled();
            return;
        }

        // A finished room, revisited from further on, has gone quiet.
        if (GameState.Instance?.IsRoomSealed(_roomNameCache ??= RoomExamineTracker.ResolveRoomName(this)) == true)
        {
            GameState.Instance.NotifySealedInteraction();
            GetTree().Root.SetInputAsHandled();
            return;
        }

        var (sfxId, sfxPitch) = ResolveExamineSound();
        AudioManager.PlayVaried(sfxId, -3f, sfxPitch, 0.05f);
        Hotspots.SpawnRipple(GetGlobalMousePosition());

        // Looking again is free while there is something new to see. Staring at
        // what she has already seen wears the memory down.
        if (SeenBefore)
            GameState.Instance?.RegisterRepeatExaminePenalty();
        ExamineHelper.CycleExamine(this);
        RoomExamineTracker.OnExamineClicked(this);
        OnExamineClicked();
        CheckRoomCompletion();

        var dialogueSegments = GetDialogueSegments();
        var dialogueDurations = GetDialogueDurations();
        _ = ShowDialogueSequenceAsync(dialogueSegments, dialogueDurations);

        GetTree().Root.SetInputAsHandled();
    }

    private List<string> GetDialogueSegments()
    {
        var segments = new List<string>();

        if (string.IsNullOrWhiteSpace(ExamineText))
            return segments;

        var pipeSplit = ExamineText.Split('|');
        foreach (var part in pipeSplit)
        {
            var lineSplit = part.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            foreach (var line in lineSplit)
            {
                var segment = line.Trim();
                if (!string.IsNullOrWhiteSpace(segment))
                    segments.Add(segment);
            }
        }

        return segments;
    }

    private List<float> GetDialogueDurations()
    {
        var durations = new List<float>();

        if (!string.IsNullOrWhiteSpace(DialogueDurationText))
        {
            var pipeSplit = DialogueDurationText.Split('|');
            foreach (var part in pipeSplit)
            {
                var lineSplit = part.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                foreach (var line in lineSplit)
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed))
                        continue;

                    if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) ||
                        float.TryParse(trimmed, out val))
                    {
                        durations.Add(val);
                    }
                }
            }
        }

        if (durations.Count == 0)
            durations.Add(DialogueDuration);

        return durations;
    }

    private async Task ShowDialogueSequenceAsync(List<string> segments, List<float> durations)
    {
        Dialogue.BeginInputBlock(this);

        // When input is blocked the cursor must be cleared immediately —
        // _Process will not run its EndHover path while blocked.
        if (_isHovering)
        {
            CursorHelper.EndHover(this);
            HoverFrame.Hide(this);
            _isHovering = false;
            _currentHoverCursorTexturePath = string.Empty;
        }

        try
        {
            for (int i = 0; i < segments.Count; i++)
            {
                var text = segments[i];
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                float duration = durations[Math.Min(i, durations.Count - 1)];
                await Dialogue.ShowText(this, text, duration, fontSize: DialogueFontSize);
            }
        }
        finally
        {
            Dialogue.EndInputBlock(this);
        }
    }

    private string ObjectName => GetParent()?.Name.ToString();
    private bool SeenBefore => RoomExamineTracker.WasLayerClicked(
        _roomNameCache ??= RoomExamineTracker.ResolveRoomName(this), ObjectName, Name.ToString());

    /// <summary>Its name, and a word when Mara has looked at it but has not
    /// seen all of it yet.</summary>
    private string HoverName()
    {
        string tag = TagName();
        bool more = tag.Length > 0 && !SeenBefore &&
            RoomExamineTracker.GetClickedLayers(_roomNameCache ??= RoomExamineTracker.ResolveRoomName(this), ObjectName) != null;
        return more ? $"{tag} (Look Again)" : tag;
    }

    private void CheckRoomCompletion()
    {
        string roomName = RoomExamineTracker.ResolveRoomName(this);
        if (RoomExamineTracker.HasRoomBeenFullyExamined(roomName))
            GameState.Instance?.MarkRoomCompleted(roomName);
    }

    protected virtual void OnExamineClicked()
    {
    }

    /// <summary>Whether Mara can find this in a dark room without a light.</summary>
    protected virtual bool FoundByTouch => false;

    public override void _Process(double delta)
    {
        // While input is blocked (dialogue playing), forcibly end any hover so
        // the cursor doesn't stay stuck as a magnifying glass during dialogue.
        // Sealed rooms offer no hover either: nothing here answers anymore.
        // The waiting little door key owns its own pointer hover, so the
        // examine tiles underneath it keep their magnifier sheathed too.
        bool yieldHoverToDoorKey = this is not Room2 &&
            Room2.ShouldYieldToDoorKey(GetGlobalMousePosition());
        if (Dialogue.IsInputBlocked || !HoverEnabled || yieldHoverToDoorKey
            || GameState.Instance?.IsRoomSealed(_roomNameCache ??= RoomExamineTracker.ResolveRoomName(this)) == true
            || (!FoundByTouch && GameState.Instance?.TooDarkToSee == true))
        {
            if (_isHovering)
            {
                CursorHelper.EndHover(this);
                HoverFrame.Hide(this);
                _isHovering = false;
                _currentHoverCursorTexturePath = string.Empty;
            }
            return;
        }

        bool hasTile = UnderMouse() == this;

        if (hasTile)
        {
            HoverFrame.Show(this, FrameRect(), HoverName());

            // Determine which cursor to show.
            string desiredCursor = UnlockedCursorTexturePath;

            var parent = GetParent();
            bool isFinal = parent != null && parent.Name.ToString().EndsWith("Final");
            if (isFinal)
            {
                // Recompute the expensive room check only when progress changed.
                if (_cachedTrackerVersion != RoomExamineTracker.Version)
                {
                    _cachedTrackerVersion = RoomExamineTracker.Version;
                    _cachedRoomReady = RoomExamineTracker.HasRoomBeenFullyExamined(
                        RoomExamineTracker.ResolveRoomName(this));
                }
                desiredCursor = _cachedRoomReady ? UnlockedCursorTexturePath : LockedCursorTexturePath;
            }

            // Only call BeginHover when we first enter or when the cursor type changes.
            if (!_isHovering || _currentHoverCursorTexturePath != desiredCursor)
            {
                bool entering = !_isHovering;
                CursorHelper.BeginHover(this, desiredCursor);
                if (entering)
                    PlayHoverTick();
                _currentHoverCursorTexturePath = desiredCursor;
                _isHovering = true;
            }
        }
        else
        {
            if (_isHovering)
            {
                CursorHelper.EndHover(this);
                HoverFrame.Hide(this);
                _isHovering = false;
                _currentHoverCursorTexturePath = string.Empty;
            }
        }
    }
}
