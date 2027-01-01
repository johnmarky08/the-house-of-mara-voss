using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Room 4 close-up — the hallway door's three ordinary keys.
///
/// Room 4 proper teaches Echo by turning ten photographs into a sentence.
/// This door is deliberately not another pattern to knock back at the
/// house. Its three brass plates are labels for three physical keyholes:
/// the copper bridge key from the kitchen drawer, the little door key
/// from behind the sitting-room photograph, and the circle key from the
/// last preserve jar. Mara carries all three here and puts them in by
/// hand — and any hole will take any key. The holes do not judge; the
/// door does, and only when all three stand in it. A mixed-up door
/// simply refuses, Mara wonders aloud if she mixed them up, and a
/// click lifts a placed key back out to try again. Even a true set
/// will not open until the hallway sentence is whole.
/// </summary>
public partial class Room4Puzzle : MemoryRoomBase
{
    private const string Room5ScenePath = "res://scenes/world/room_5.tscn";
    private const string SentenceFlag = "room4_sentence_complete";
    private const string OpenedFlag = "room4_door_opened";

    private const string BridgeKeyFlag = "item_hall_key_bridge";
    private const string DoorKeyFlag = "item_hall_key_door";
    private const string CircleKeyFlag = "item_hall_key_circle";
    private const string BridgeInsertedFlag = "room4_key_bridge_inserted";
    private const string DoorInsertedFlag = "room4_key_door_inserted";
    private const string CircleInsertedFlag = "room4_key_circle_inserted";

    private const string BridgeKeyIconPath = "res://assets/images/items/bridge_key.png";
    private const string DoorKeyIconPath = "res://assets/images/items/door_key.png";
    private const string CircleKeyIconPath = "res://assets/images/items/circle_key.png";

    // DoorCloseup.png is a 1122x1402 portrait. This 1122x631 band has the
    // same 16:9 proportions as the room viewport and contains the three
    // brass plates plus the three keyholes without squashing the door.
    private static readonly Rect2 DoorSourceRect = new(0, 410, 1122, 631);

    private Texture2D _doorTexture;
    private Texture2D _bridgeKeyTexture;
    private Texture2D _doorKeyTexture;
    private Texture2D _circleKeyTexture;
    private Label _statusLabel;
    private Label _trayLabel;
    private bool _opened;

    /// <summary>One carried key resting on the ledge, waiting for a hand.
    /// The door is worked the way doors are: pick the key up, carry it
    /// to a hole, turn it. Any hole takes any key — a true key turns
    /// its full, easy turn, a borrowed bed only turns partway.</summary>
    private sealed class TrayKey
    {
        public string ShortId;
        public string KeyholeId;
        public string KeyFlag;
        public string InsertedFlag;
        public string ShortName;
        public Texture2D Texture;
        public Rect2 TrayRect;
    }

    private static readonly Rect2 TrayRect = new(78, 196, 144, 320);
    private readonly List<TrayKey> _trayKeys = new();
    private TrayKey _dragKey;
    private Vector2 _dragPosition;
    private TrayKey _turningKey;
    private string _turningHoleId;
    private float _turnProgress;
    private bool _turnSoundPlayed;
    private int _mixedUpCount;
    private bool _removedOnce;

    protected override string RoomName => "Room4";
    protected override string BackgroundPath => "res://assets/images/closeups/hallway_door.png";

    protected override IEnumerable<Hotspot> BuildHotspots()
    {
        // Coordinates map the DoorSourceRect crop above onto 1152x648.
        // The door body comes first, so the six brass pieces below win
        // any overlap; once unlocked, a click anywhere opens it.
        yield return new Hotspot("HallwayDoor", string.Empty,
            new Rect2(276, 88, 602, 490), new Vector2(588, 325),
            Sfx.DoorOpen, 0.9f, PointerCursorPath, false);
        yield return new Hotspot("BridgePlate", "Picture of a Bridge",
            new Rect2(286, 99, 175, 231), new Vector2(382, 212),
            Sfx.DoorOpen, 0.9f, PointerCursorPath, false);
        yield return new Hotspot("DoorPlate", "Picture of a Door",
            new Rect2(489, 99, 175, 231), new Vector2(578, 212),
            Sfx.DoorOpen, 1f, PointerCursorPath, false);
        yield return new Hotspot("CirclePlate", "Picture of a Circle",
            new Rect2(692, 99, 177, 231), new Vector2(780, 212),
            Sfx.DoorOpen, 1.1f, PointerCursorPath, false);
        yield return new Hotspot("LeftKeyhole", "Left Keyhole",
            new Rect2(322, 371, 112, 197), new Vector2(377, 465),
            Sfx.LockRattle, 0.9f, PointerCursorPath, false);
        yield return new Hotspot("CenterKeyhole", "Middle Keyhole",
            new Rect2(519, 371, 115, 197), new Vector2(575, 465),
            Sfx.LockRattle, 1f, PointerCursorPath, false);
        yield return new Hotspot("RightKeyhole", "Right Keyhole",
            new Rect2(720, 371, 114, 197), new Vector2(775, 465),
            Sfx.LockRattle, 1.1f, PointerCursorPath, false);
    }

    protected override void OnRoomReady()
    {
        _doorTexture = BackgroundTexture;
        _bridgeKeyTexture = GD.Load<Texture2D>(BridgeKeyIconPath);
        _doorKeyTexture = GD.Load<Texture2D>(DoorKeyIconPath);
        _circleKeyTexture = GD.Load<Texture2D>(CircleKeyIconPath);

        // The authored scene still carries its old full-door Sprite2D.
        // The root draws the correctly cropped door so inserted keys sit
        // above the artwork instead of underneath that sprite.
        GetNodeOrNull<CanvasItem>("DoorCloseup2")?.Hide();

        _opened = GameState.Instance?.HasFlag(OpenedFlag) ?? false;

        _statusLabel = CreateLabel(string.Empty,
            new Vector2(492, 26), 21,
            new Color(1f, 0.9f, 0.62f, 0.92f), new Vector2(426, 62));
        _trayLabel = CreateLabel("Mara's Keys",
            new Vector2(78, 164), 18,
            new Color(1f, 0.9f, 0.62f, 0.85f), new Vector2(144, 28));
        RefreshTray();
        UpdateStatusLabel();

        if (!_opened)
        {
            _ = PlayStoryLessonOnceAsync("story_lesson_room4_door_keys",
                "Three keyholes, with a little picture over each one. I have some keys in my bag.");
        }
    }

    /// <summary>Rebuild the ledge: every carried key whose hole is still
    /// empty, in bridge–door–circle order, on its own peg.</summary>
    private void RefreshTray()
    {
        _trayKeys.Clear();
        var gs = GameState.Instance;
        if (gs == null || _opened)
        {
            if (_trayLabel != null)
                _trayLabel.Visible = false;
            return;
        }

        void AddIfCarried(string shortId, string keyholeId, string keyFlag, string insertedFlag,
            string shortName, Texture2D texture)
        {
            if (!gs.HasFlag(keyFlag) || gs.HasFlag(insertedFlag))
                return;
            float cy = 258f + _trayKeys.Count * 96f;
            _trayKeys.Add(new TrayKey
            {
                ShortId = shortId,
                KeyholeId = keyholeId,
                KeyFlag = keyFlag,
                InsertedFlag = insertedFlag,
                ShortName = shortName,
                Texture = texture,
                TrayRect = new Rect2(150f - 42f, cy - 42f, 84f, 84f),
            });
        }

        AddIfCarried("bridge", "LeftKeyhole", BridgeKeyFlag, BridgeInsertedFlag, "copper bridge key", _bridgeKeyTexture);
        AddIfCarried("door", "CenterKeyhole", DoorKeyFlag, DoorInsertedFlag, "little door key", _doorKeyTexture);
        AddIfCarried("circle", "RightKeyhole", CircleKeyFlag, CircleInsertedFlag, "circle key", _circleKeyTexture);

        if (_trayLabel != null)
            _trayLabel.Visible = _trayKeys.Count > 0;
    }

    private TrayKey TrayKeyAt(Vector2 position)
    {
        foreach (var key in _trayKeys)
        {
            if (key.TrayRect.HasPoint(position))
                return key;
        }
        return null;
    }

    private bool HandsFree() =>
        !Busy && !_opened && _turningKey == null &&
        !Dialogue.IsShowing && !Dialogue.IsInputBlocked &&
        !GetTree().Paused && !SceneManager.IsChanging;

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            Vector2 pos = GetGlobalMousePosition();
            if (mouse.Pressed && _dragKey == null && HandsFree() &&
                !(GameUI.Instance != null && GameUI.Instance.IsPointOverInteractiveHud(pos)))
            {
                var key = TrayKeyAt(pos);
                if (key != null)
                {
                    _dragKey = key;
                    _dragPosition = pos;
                    AudioManager.Play(Sfx.KeyType, -12f, 1.12f);
                    GetTree().Root.SetInputAsHandled();
                    QueueRedraw();
                    return;
                }
            }
            else if (!mouse.Pressed && _dragKey != null)
            {
                FinishDrag(pos);
                GetTree().Root.SetInputAsHandled();
                return;
            }
        }

        base._Input(@event);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_dragKey != null)
        {
            _dragPosition = GetGlobalMousePosition();
            QueueRedraw();
        }

        if (_turningKey != null)
        {
            _turnProgress = Mathf.MoveToward(_turnProgress, 1f, (float)delta / 0.8f);
            if (!_turnSoundPlayed && _turnProgress > 0.5f)
            {
                _turnSoundPlayed = true;
                var hotspot = GetHotspot(_turningHoleId);
                bool home = _turningKey.KeyholeId == _turningHoleId;
                if (home)
                    AudioManager.Play(Sfx.LockOpen, -7f, hotspot?.SfxPitch ?? 1f);
                else
                {
                    // A borrowed bed sounds like one, if she listens.
                    AudioManager.Play(Sfx.LockRattle, -9f, (hotspot?.SfxPitch ?? 1f) * 0.82f);
                    AudioManager.Play(Sfx.KeyType, -12f, 0.8f);
                }
            }
            QueueRedraw();
            if (_turnProgress >= 1f)
            {
                var done = _turningKey;
                string hole = _turningHoleId;
                _turningKey = null;
                _turningHoleId = null;
                _ = FinishInsertAsync(done, hole);
            }
        }
    }

    private void FinishDrag(Vector2 pos)
    {
        var key = _dragKey;
        _dragKey = null;
        if (key == null)
            return;

        string[] keyholeIds = ["LeftKeyhole", "CenterKeyhole", "RightKeyhole"];
        foreach (var id in keyholeIds)
        {
            var hotspot = GetHotspot(id);
            if (hotspot == null || !hotspot.Rect.Grow(12f).HasPoint(pos))
                continue;

            if (KeyInHole(id) != null)
            {
                AudioManager.Play(Sfx.LockRattle, -11f, 0.9f);
                GameState.Instance?.Toast("There is already a key in that hole. Click it to take it out.");
                QueueRedraw();
                return;
            }

            // Any hole takes any key. The door is the judge, later.
            BeginInsert(key, hotspot);
            return;
        }

        // Let go anywhere else and the key simply goes back on its peg.
        AudioManager.Play(Sfx.KeyType, -13f, 0.9f);
        QueueRedraw();
    }

    private void BeginInsert(TrayKey key, Hotspot hotspot)
    {
        Busy = true;
        _turningKey = key;
        _turningHoleId = hotspot.Id;
        _turnProgress = 0f;
        _turnSoundPlayed = false;
        AudioManager.Play(Sfx.KeyType, -8f, hotspot.SfxPitch);
        QueueRedraw();
    }

    /// <summary>A placed key can always be lifted back out. Mixing
    /// them up is information, not a dead end.</summary>
    private async Task RemoveKeyAsync(Hotspot hotspot, string shortId)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            var gs = GameState.Instance;
            var key = TrayKeyFor(shortId);
            if (gs == null || key == null)
                return;

            AudioManager.Play(Sfx.KeyType, -9f, 0.85f);
            AudioManager.Play(Sfx.LockRattle, -12f, 0.9f);
            gs.ClearFlag(HoleFlag(hotspot.Id, shortId), save: false);
            gs.ClearFlag(key.InsertedFlag, save: false);
            gs.SaveGame("hallway key lifted out");
            RefreshTray();
            UpdateStatusLabel();
            QueueRedraw();

            if (!_removedOnce)
            {
                _removedOnce = true;
                await Say("I can take it out again. The pictures show where each key goes: bridge, door, circle.", 4.2f, 23);
            }
            else
            {
                gs.Toast($"You took out the {key.ShortName}.");
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    /// <summary>Empty hole, nothing on the ledge, but this hole's own
    /// key exists — standing in somebody else's bed.</summary>
    private async Task WrongBedHintAsync(Hotspot hotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.LockRattle, -10f, hotspot.SfxPitch);
            await Say("This hole is empty. The right key is in one of the other holes. Click it to take it out.", 4.2f, 23);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    /// <summary>Three keys in, sentence whole, and the door says
    /// nothing at all. It takes Mara a moment to say it herself.</summary>
    private async Task SayMixedUpAsync()
    {
        AudioManager.Play(Sfx.LockRattle, -6f, 0.8f);
        AudioManager.Play(Sfx.DoorOpen, -11f, 0.7f);
        if (_mixedUpCount == 0)
        {
            await SaySequence(
                "All three keys are in, but the door won't open.",
                "I must have mixed them up. The pictures show where they go: bridge, door, circle.");
            GameState.Instance?.Toast("Click a key to take it out. Then put it under the right picture.");
        }
        else
        {
            await Say("It still won't open. At least one key is in the wrong hole.", 3.6f, 23);
        }
        _mixedUpCount++;
    }

    public override void _Draw()
    {
        var screen = new Rect2(Vector2.Zero, new Vector2(1152, 648));
        if (_doorTexture != null)
            DrawTextureRectRegion(_doorTexture, screen, DoorSourceRect, Colors.White);
        else
            DrawRect(screen, new Color(0.03f, 0.025f, 0.02f));

        // This room replaces the base _Draw to crop the portrait door;
        // keep the ordinary hover outline the base would have drawn.
        DrawHoveredHotspotOutline();
        DrawInsertedKey("LeftKeyhole");
        DrawInsertedKey("CenterKeyhole");
        DrawInsertedKey("RightKeyhole");
        DrawTurningKey();
        DrawTray();
        DrawDraggedKey();
    }

    private void DrawTray()
    {
        if (_trayKeys.Count == 0 || _opened)
            return;

        // A plain wooden ledge on the wall beside the door, with a peg
        // for every key still in Mara's hand.
        DrawRect(TrayRect, new Color(0.09f, 0.065f, 0.045f, 0.92f), true);
        DrawRect(TrayRect, new Color(0.62f, 0.48f, 0.3f, 0.85f), false, 2f);
        DrawRect(new Rect2(TrayRect.Position + new Vector2(8, 8), TrayRect.Size - new Vector2(16, 16)),
            new Color(0.4f, 0.3f, 0.18f, 0.4f), false, 1f);

        foreach (var key in _trayKeys)
        {
            var center = key.TrayRect.GetCenter();
            DrawCircle(center + new Vector2(0, -34), 4f, new Color(0.72f, 0.58f, 0.34f, 0.9f));
            if (key == _dragKey || key == _turningKey)
                continue;
            bool hover = HandsFree() && key.TrayRect.HasPoint(GetGlobalMousePosition());
            if (hover)
                DrawArc(center, 50f, 0f, Mathf.Tau, 40,
                    new Color(1f, 0.86f, 0.52f, 0.75f), 2f, true);
            if (key.Texture != null)
                DrawTextureRect(key.Texture, key.TrayRect, false);
            else
                DrawCircle(center, 9f, new Color(1f, 0.88f, 0.52f, 0.9f));
        }
    }

    private void DrawDraggedKey()
    {
        if (_dragKey == null || _dragKey.Texture == null)
            return;
        var rect = new Rect2(_dragPosition - new Vector2(46, 46), new Vector2(92, 92));
        DrawCircle(_dragPosition + new Vector2(4, 10), 40f, new Color(0, 0, 0, 0.3f));
        DrawTextureRect(_dragKey.Texture, rect, false);

        // The hole it is hovering over, agreed or not, answers quietly.
        string[] keyholeIds = ["LeftKeyhole", "CenterKeyhole", "RightKeyhole"];
        foreach (var id in keyholeIds)
        {
            var hotspot = GetHotspot(id);
            if (hotspot != null && hotspot.Rect.Grow(12f).HasPoint(_dragPosition) &&
                KeyInHole(id) == null)
            {
                DrawArc(hotspot.Center, 56f, 0f, Mathf.Tau, 48,
                    new Color(1f, 0.88f, 0.52f, 0.65f), 2.5f, true);
            }
        }
    }

    private void DrawTurningKey()
    {
        if (_turningKey == null || _turningKey.Texture == null)
            return;
        var hotspot = GetHotspot(_turningHoleId ?? _turningKey.KeyholeId);
        if (hotspot == null)
            return;

        // The whole small ceremony of a key: it goes in sideways, her
        // wrist rolls, and the bow comes level as the lock lets go —
        // or stops partway, in a borrowed bed, and stays a little crooked.
        bool home = _turningKey.KeyholeId == hotspot.Id;
        float eased = 1f - Mathf.Pow(1f - Mathf.Clamp(_turnProgress, 0f, 1f), 3f);
        float angle = Mathf.Lerp(-1.25f, home ? 0f : -0.55f, eased);
        DrawSetTransform(hotspot.Center, angle, Vector2.One);
        DrawTextureRect(_turningKey.Texture, new Rect2(-46, -46, 92, 92), false);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawInsertedKey(string hotspotId)
    {
        string shortId = KeyInHole(hotspotId);
        if (shortId == null)
            return;
        if (_turningKey != null && _turningHoleId == hotspotId)
            return; // mid-turn; DrawTurningKey has it
        var hotspot = GetHotspot(hotspotId);
        if (hotspot == null)
            return;

        var gold = new Color(1f, 0.88f, 0.52f, 0.9f);
        DrawArc(hotspot.Center, 48f, 0f, Mathf.Tau, 48, gold, 2.2f, true);
        DrawArc(hotspot.Center, 40f, 0f, Mathf.Tau, 40,
            new Color(1f, 0.88f, 0.52f, 0.24f), 1.2f, true);

        var texture = TextureForKey(shortId);
        bool home = HomeKeyholeFor(shortId) == hotspotId;
        if (texture != null)
        {
            if (home)
            {
                var rect = new Rect2(hotspot.Center - new Vector2(46, 46), new Vector2(92, 92));
                DrawTextureRect(texture, rect, false);
            }
            else
            {
                // It stands a little crooked, the way it stopped turning.
                DrawSetTransform(hotspot.Center, -0.55f, Vector2.One);
                DrawTextureRect(texture, new Rect2(-46, -46, 92, 92), false);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }
        else
        {
            DrawCircle(hotspot.Center, 8f, gold);
        }
    }

    protected override void OnHotspotClicked(Hotspot hotspot)
    {
        if (hotspot == null || Busy)
            return;

        if (_opened)
        {
            _ = ProceedThroughDoorAsync();
            return;
        }

        if (IsKeyhole(hotspot.Id))
        {
            // Putting a physical key in a physical hole is ordinary-hand
            // work. It stays available even if a Memory Verb happens to
            // be armed, rather than making the player put the verb down
            // before the bag is allowed to matter.
            string standing = KeyInHole(hotspot.Id);
            if (standing != null)
                _ = RemoveKeyAsync(hotspot, standing);
            else if (_trayKeys.Count > 0)
                _ = DragHintAsync(hotspot);
            else if (HasKeyFor(hotspot.Id))
                _ = WrongBedHintAsync(hotspot);
            else
                _ = MissingKeyAsync(hotspot);
            return;
        }

        var activeVerb = MemoryVerbSystem.Active;
        if (activeVerb != MemoryVerb.None)
        {
            _ = WrongVerbAsync(activeVerb);
            return;
        }

        if (hotspot.Id == "HallwayDoor")
        {
            if (AllPlacedRight() && SentenceIsComplete())
                _ = CompleteDoorAsync();
            else
                _ = LockedDoorAsync();
        }
        else
        {
            _ = ExamineDoorPartAsync(hotspot);
        }
    }

    private bool SentenceIsComplete()
    {
        var gs = GameState.Instance;
        return gs != null && (gs.HasFlag(SentenceFlag) || gs.IsShardRecovered(3));
    }

    private static bool IsKeyhole(string id) =>
        id is "LeftKeyhole" or "CenterKeyhole" or "RightKeyhole";

    private static string KeyFlagFor(string keyholeId) => keyholeId switch
    {
        "LeftKeyhole" => BridgeKeyFlag,
        "CenterKeyhole" => DoorKeyFlag,
        "RightKeyhole" => CircleKeyFlag,
        _ => string.Empty,
    };

    private bool HasKeyFor(string keyholeId)
    {
        var gs = GameState.Instance;
        string flag = KeyFlagFor(keyholeId);
        return gs != null && !string.IsNullOrEmpty(flag) && gs.HasFlag(flag);
    }

    private bool IsInserted(string insertedFlag)
    {
        if (_opened)
            return true;
        var gs = GameState.Instance;
        return gs != null && !string.IsNullOrEmpty(insertedFlag) && gs.HasFlag(insertedFlag);
    }

    private int InsertedCount()
    {
        int count = 0;
        if (IsInserted(BridgeInsertedFlag)) count++;
        if (IsInserted(DoorInsertedFlag)) count++;
        if (IsInserted(CircleInsertedFlag)) count++;
        return count;
    }

    private bool AllKeysInserted() => InsertedCount() >= 3;

    // ------------------------------------------------------ placements

    private static string HoleWord(string keyholeId) => keyholeId switch
    {
        "LeftKeyhole" => "left",
        "CenterKeyhole" => "center",
        "RightKeyhole" => "right",
        _ => string.Empty,
    };

    private static string HomeKeyholeFor(string shortId) => shortId switch
    {
        "bridge" => "LeftKeyhole",
        "door" => "CenterKeyhole",
        "circle" => "RightKeyhole",
        _ => string.Empty,
    };

    private static string HoleFlag(string keyholeId, string shortId) =>
        $"room4_hole_{HoleWord(keyholeId)}_{shortId}";

    /// <summary>Which key (by short id) stands in a hole, or null.
    /// Once the door has opened, every hole holds its true key.</summary>
    private string KeyInHole(string keyholeId)
    {
        if (_opened)
        {
            return keyholeId switch
            {
                "LeftKeyhole" => "bridge",
                "CenterKeyhole" => "door",
                "RightKeyhole" => "circle",
                _ => null,
            };
        }
        var gs = GameState.Instance;
        if (gs == null)
            return null;
        foreach (string shortId in new[] { "bridge", "door", "circle" })
        {
            if (gs.HasFlag(HoleFlag(keyholeId, shortId)))
                return shortId;
        }
        return null;
    }

    private int PlacedCount()
    {
        int n = 0;
        if (KeyInHole("LeftKeyhole") != null) n++;
        if (KeyInHole("CenterKeyhole") != null) n++;
        if (KeyInHole("RightKeyhole") != null) n++;
        return n;
    }

    private bool AllPlacedRight() =>
        _opened ||
        (KeyInHole("LeftKeyhole") == "bridge" &&
         KeyInHole("CenterKeyhole") == "door" &&
         KeyInHole("RightKeyhole") == "circle");

    private Texture2D TextureForKey(string shortId) => shortId switch
    {
        "bridge" => _bridgeKeyTexture,
        "door" => _doorKeyTexture,
        "circle" => _circleKeyTexture,
        _ => null,
    };

    private TrayKey TrayKeyFor(string shortId)
    {
        // A placed key is not on the ledge; rebuild its handle from the
        // flags so the turn/removal code speaks one language.
        return shortId switch
        {
            "bridge" => new TrayKey { ShortId = "bridge", KeyholeId = "LeftKeyhole", KeyFlag = BridgeKeyFlag, InsertedFlag = BridgeInsertedFlag, ShortName = "copper bridge key", Texture = _bridgeKeyTexture },
            "door" => new TrayKey { ShortId = "door", KeyholeId = "CenterKeyhole", KeyFlag = DoorKeyFlag, InsertedFlag = DoorInsertedFlag, ShortName = "little door key", Texture = _doorKeyTexture },
            "circle" => new TrayKey { ShortId = "circle", KeyholeId = "RightKeyhole", KeyFlag = CircleKeyFlag, InsertedFlag = CircleInsertedFlag, ShortName = "circle key", Texture = _circleKeyTexture },
            _ => null,
        };
    }

    /// <summary>Clicked an empty hole while carrying keys: the door is
    /// not worked by clicking any more. Say so once, plainly.</summary>
    private async Task DragHintAsync(Hotspot hotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.LockRattle, -10f, hotspot.SfxPitch);
            await Say("I need to put the keys in one at a time. The picture above each hole shows which one goes there.", 4.2f, 23);
            GameState.Instance?.Toast("Drag a key from the left into a keyhole. Click a key in a hole to take it out.");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    /// <summary>The turn has finished on screen; now the placement is real.</summary>
    private async Task FinishInsertAsync(TrayKey key, string holeId)
    {
        bool finishDoor = false;
        bool judgeNow = false;
        try
        {
            var gs = GameState.Instance;
            var hotspot = GetHotspot(holeId);
            if (gs == null || hotspot == null)
                return;

            bool home = key.KeyholeId == holeId;
            RecordExamine(hotspot);
            gs.SetFlag(HoleFlag(holeId, key.ShortId), save: false);
            gs.SetFlag(key.InsertedFlag);
            Hotspots.SpawnRipple(hotspot.Center, new Color(1f, 0.88f, 0.55f));
            RefreshTray();
            UpdateStatusLabel();
            QueueRedraw();

            await Say(home ? InsertLine(holeId) : WrongBedLine(key.ShortId), 4.5f, 23);
            if (!GodotObject.IsInstanceValid(this))
                return;

            if (PlacedCount() >= 3)
            {
                if (!SentenceIsComplete())
                {
                    await Say("All three keys are in, but it still won't open. I think I need to finish the sentence in the hallway first.", 5f, 23);
                }
                else if (AllPlacedRight())
                {
                    finishDoor = true;
                }
                else
                {
                    judgeNow = true;
                }
            }
            else
            {
                gs.Toast($"A key is in ({PlacedCount()}/3). Click it if you want to take it out.");
            }

            if (judgeNow && GodotObject.IsInstanceValid(this))
                await SayMixedUpAsync();
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }

        if (finishDoor && GodotObject.IsInstanceValid(this))
            await CompleteDoorAsync();
    }

    private static string InsertLine(string id) => id switch
    {
        "LeftKeyhole" => "The bridge key fits. It turns with a click.",
        "CenterKeyhole" => "The little door key fits. It turns with a click.",
        "RightKeyhole" => "The circle key fits. It turns with a click.",
        _ => "The key turns.",
    };

    private static string WrongBedLine(string shortId) => shortId switch
    {
        "bridge" => "The bridge key goes in, but it only turns halfway. That's not right.",
        "door" => "The little door key goes in, but it only turns halfway. That's not right.",
        "circle" => "The circle key goes in, but it only turns halfway. That's not right.",
        _ => "The key goes in, but it only turns halfway.",
    };

    private async Task MissingKeyAsync(Hotspot hotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            RecordExamine(hotspot);
            AudioManager.Play(Sfx.LockRattle, -8f, 0.82f);
            AudioManager.Play(Sfx.Denied, -11f, 0.9f);
            await SaySequence(MissingLines(hotspot.Id));
            GameState.Instance?.Toast("You don't have that key yet. Press H to find out where it is.");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    private static string[] MissingLines(string id) => id switch
    {
        "LeftKeyhole" =>
        [
            "The left keyhole, under the bridge. It's empty.",
            "This one needs the copper key. It was in the kitchen cabinet, next to the brass key. I can go back for it.",
        ],
        "CenterKeyhole" =>
        [
            "The middle keyhole, under the little door. It's empty.",
            "This one needs the little door key. Dad taped it behind the photograph from the sitting room. I can go back for it.",
        ],
        "RightKeyhole" =>
        [
            "The right keyhole, under the circle. It's empty.",
            "This one needs the circle key. It's in the last jar in Ida's room, under the name tape. I can go back for it.",
        ],
        _ => ["Empty."],
    };

    private async Task ExamineDoorPartAsync(Hotspot hotspot)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            bool first = RecordExamine(hotspot);
            AudioManager.PlayVaried(hotspot.SfxId, -6f, hotspot.SfxPitch, 0.04f);
            if (first)
            {
                await SaySequence(FirstLines(hotspot.Id));
            }
            else
            {
                GameState.Instance?.RegisterRepeatExaminePenalty();
                await Say(RepeatLine(hotspot.Id), 3.5f, 23);
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
            {
                Busy = false;
                QueueRedraw();
            }
        }
    }

    private string[] FirstLines(string id)
    {
        if (IsKeyhole(id) && KeyInHole(id) is string standing)
        {
            bool home = HomeKeyholeFor(standing) == id;
            return standing switch
            {
                "bridge" => [home
                    ? "The bridge key is in the right hole."
                    : "The bridge key is in the wrong hole."],
                "door" => [home
                    ? "The little door key is in the right hole."
                    : "The little door key is in the wrong hole."],
                "circle" => [home
                    ? "The circle key is in the right hole."
                    : "The circle key is in the wrong hole."],
                _ => ["The key is still in the hole."],
            };
        }

        return id switch
        {
            "BridgePlate" =>
            [
                "A picture of a bridge, made of brass.",
                "There's a keyhole right under it. The key should match the picture.",
            ],
            "LeftKeyhole" =>
            [
                "The keyhole under the bridge.",
                "I need a key that looks like a bridge.",
            ],
            "DoorPlate" =>
            [
                "A picture of a little door, made of brass.",
                "There's a keyhole right under it.",
            ],
            "CenterKeyhole" =>
            [
                "The keyhole under the little door.",
                "I need a key that looks like a door.",
            ],
            "CirclePlate" =>
            [
                "A plain brass circle.",
                "There's a keyhole right under it.",
            ],
            "RightKeyhole" =>
            [
                "The keyhole under the circle.",
                "I need a key with a circle on it.",
            ],
            _ => ["It's cold."],
        };
    }

    private static string RepeatLine(string id) => id switch
    {
        "BridgePlate" => "A bridge.",
        "LeftKeyhole" => "A keyhole.",
        "DoorPlate" => "A little door.",
        "CenterKeyhole" => "A keyhole.",
        "CirclePlate" => "A circle.",
        "RightKeyhole" => "A keyhole.",
        _ => "It's cold.",
    };

    private async Task WrongVerbAsync(MemoryVerb verb)
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.Denied, -9f, 0.92f);
            string line = verb switch
            {
                MemoryVerb.Echo => "Echo doesn't help here. This door just needs three keys.",
                MemoryVerb.Anchor => "Anchor doesn't help here. This door just needs three keys.",
                MemoryVerb.Trace => "Trace doesn't help here. This door just needs three keys.",
                MemoryVerb.Release => "Release doesn't help here. This door just needs three keys.",
                _ => "That doesn't help here. This door just needs three keys.",
            };
            await Say(line, 4f, 23);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task LockedDoorAsync()
    {
        if (Busy)
            return;
        Busy = true;
        try
        {
            AudioManager.Play(Sfx.LockRattle, -7f, 0.82f);
            if (PlacedCount() >= 3 && SentenceIsComplete() && !AllPlacedRight())
            {
                await SayMixedUpAsync();
            }
            else if (AllKeysInserted())
            {
                await SaySequence(
                    "All three keys turn halfway, and then they stop.",
                    "I have to finish the sentence in the hallway first.");
            }
            else if (!SentenceIsComplete())
            {
                await SaySequence(
                    "It's locked.",
                    $"I need to finish the sentence in the hallway, and I need {3 - PlacedCount()} more keys in the holes.");
            }
            else
            {
                await SaySequence(
                    "The sentence is finished, but the keyholes are empty.",
                    "I need three keys. Some may be in my bag already.");
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task CompleteDoorAsync()
    {
        if (Busy || _opened || !AllPlacedRight() || !SentenceIsComplete())
            return;
        Busy = true;
        try
        {
            _opened = true;
            GameState.Instance?.SetFlag(OpenedFlag);
            MemoryVerbSystem.Cancel(silent: true);

            AudioManager.Play(Sfx.DoorUnlock, -5f);
            AudioManager.Play(Sfx.PuzzleSolve, -8f, 1.06f);
            UpdateStatusLabel();
            QueueRedraw();

            await SaySequence(
                "Bridge, little door, circle. I found all of them.",
                "The last one turns, and all three locks open together. That's my bedroom behind the door.");

            GameState.Instance?.Toast("All three keys are in. Click the door to open it.");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(this))
                Busy = false;
        }
    }

    private async Task ProceedThroughDoorAsync()
    {
        if (Busy)
            return;
        Busy = true;
        AudioManager.Play(Sfx.DoorOpen, -6f, 0.98f);
        await WaitSeconds(0.2f);
        SceneManager.ChangeScene(Room5ScenePath);
        Busy = false;
    }

    private void UpdateStatusLabel()
    {
        if (_statusLabel == null)
            return;

        if (_opened)
        {
            _statusLabel.Text = "All Three Keys Are In: Click the Door";
            return;
        }

        int inserted = PlacedCount();
        if (inserted >= 3)
        {
            _statusLabel.Text = !SentenceIsComplete()
                ? "All Three Keys Are In: First Finish the Sentence in the Hallway"
                : AllPlacedRight()
                    ? "All Three Keys Are In: Click the Door"
                    : "One of the Keys Is in the Wrong Hole. Click It to Take It Out.";
            return;
        }

        int carried = 0;
        var gs = GameState.Instance;
        if (gs != null)
        {
            if (gs.HasFlag(BridgeKeyFlag)) carried++;
            if (gs.HasFlag(DoorKeyFlag)) carried++;
            if (gs.HasFlag(CircleKeyFlag)) carried++;
        }
        _statusLabel.Text = carried > inserted
            ? $"Keys In: {inserted} of 3  ·  Drag a Key Into a Keyhole"
            : $"Keys In: {inserted} of 3  ·  You Still Have to Find the Rest";
    }
}
