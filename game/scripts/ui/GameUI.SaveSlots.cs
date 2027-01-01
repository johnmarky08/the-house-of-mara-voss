using System;
using Godot;

/// <summary>
/// The page with the six saved games. The pause menu opens it to save or load
/// a game, the main menu to load one. Slot 1 is also where the autosave goes.
/// </summary>
public partial class GameUI
{
    public enum SlotMode { Load, Save }

    private Control _slotPanel;
    private Label _slotTitle;
    private Label _slotNote;
    private GridContainer _slotGrid;
    private SlotMode _slotMode;
    private bool _openedSlotsFromPause;

    private void BuildSlotPanel()
    {
        _slotPanel = new Control { Visible = false, Name = "SaveSlots" };
        _slotPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _slotPanel.AddChild(DimBackdrop());

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        RegisterMenuCenter(center);
        _slotPanel.AddChild(center);

        var panel = MakePanel();
        center.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);

        _slotTitle = MakeLabel(string.Empty, 32);
        _slotTitle.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(_slotTitle);
        _slotNote = MakeLabel(string.Empty, 20, new Color(0.85f, 0.8f, 0.7f, 0.9f));
        _slotNote.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(_slotNote);

        _slotGrid = new GridContainer { Columns = 2 };
        _slotGrid.AddThemeConstantOverride("h_separation", 14);
        _slotGrid.AddThemeConstantOverride("v_separation", 14);
        column.AddChild(_slotGrid);

        var close = MakeButton("Close");
        close.Pressed += CloseSlots;
        column.AddChild(close);
        AddChild(_slotPanel);
    }

    public void OpenSlots(SlotMode mode)
    {
        _slotMode = mode;
        _openedSlotsFromPause = _pausePanel.Visible;
        _pausePanel.Visible = false;
        (_slotTitle.Text, _slotNote.Text) = mode == SlotMode.Load
            ? ("Load Game", "Choose the game you want to go on with.")
            : ("Save Game", Settings.AutoSaveOrDefault()
                ? "Choose a slot. The autosave always uses Slot 1."
                : "Choose a slot. Autosave is off.");
        FillSlots();
        _slotPanel.Visible = true;
        AudioManager.Play(Sfx.PageTurn, -8f);
    }

    private void CloseSlots()
    {
        _slotPanel.Visible = false;
        if (_openedSlotsFromPause)
            _pausePanel.Visible = true;
        AudioManager.Play(Sfx.UiBack, -6f);
    }

    private void FillSlots()
    {
        foreach (Node old in _slotGrid.GetChildren())
        {
            _slotGrid.RemoveChild(old);
            old.QueueFree();
        }
        for (int slot = 1; slot <= SaveSlots.Count; slot++)
            _slotGrid.AddChild(MakeSlotCard(slot));
    }

    private Control MakeSlotCard(int slot)
    {
        var info = SaveSlots.Read(slot);
        bool used = SaveSlots.Exists(slot);
        var card = MakeButton(string.Empty);
        card.Name = $"Slot{slot}";
        card.CustomMinimumSize = new Vector2(520, 132);
        card.Disabled = _slotMode == SlotMode.Load && info == null;
        var edge = new StyleBoxFlat
        {
            BgColor = new Color(0.1f, 0.09f, 0.08f, 0.7f),
            BorderColor = new Color(0.72f, 0.62f, 0.45f, 0.35f),
        };
        edge.SetBorderWidthAll(2); // one pixel can vanish when the page is scaled
        card.AddThemeStyleboxOverride("normal", edge);
        card.AddThemeStyleboxOverride("disabled", edge);
        card.Pressed += () => ChooseSlot(slot, used);

        var picture = new TextureRect
        {
            // First: until it may shrink, a picture refuses to be small.
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = info == null ? null : GD.Load<Texture2D>(SlotPicture(info.Scene)),
            Position = new Vector2(12, 12),
            Size = new Vector2(192, 108),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        card.AddChild(picture);

        bool auto = info?.Autosave ?? (slot == SaveSlots.AutoSlot && !used && Settings.AutoSaveOrDefault());
        AddSlotLine(card, auto ? $"Slot {slot}  ·  Autosave" : $"Slot {slot}", 10, 18,
            auto ? new Color(0.98f, 0.82f, 0.46f) : new Color(0.82f, 0.72f, 0.54f));
        if (info != null)
        {
            AddSlotLine(card, SlotPlace(info.Scene), 31, 25, new Color(0.96f, 0.92f, 0.84f));
            AddSlotLine(card, $"Fragments {info.Fragments}/{GameState.MaxShards}  ·  {SlotTime(info.PlayTime)}", 66, 19, new Color(0.88f, 0.84f, 0.76f));
            AddSlotLine(card, SlotDate(info.SavedAt), 92, 17, new Color(0.75f, 0.7f, 0.62f));
        }
        else
            AddSlotLine(card, used ? "This Save Can't Be Read" : "Empty", 46, 25, new Color(0.62f, 0.58f, 0.52f));

        if (used)
        {
            var delete = MakeButton("Delete", 17);
            delete.Name = "Delete";
            delete.Position = new Vector2(438, 90);
            delete.Size = new Vector2(72, 32);
            delete.Pressed += () => ShowConfirm($"Delete the saved game in Slot {slot}?", () =>
            {
                SaveSlots.Delete(slot);
                FillSlots();
            }, "Yes, Delete", "Cancel");
            card.AddChild(delete);
        }
        return card;
    }

    private void AddSlotLine(Control card, string text, float y, int size, Color color)
    {
        var line = MakeLabel(text, size, color);
        line.Position = new Vector2(220, y);
        line.MouseFilter = Control.MouseFilterEnum.Ignore;
        card.AddChild(line);
    }

    private void ChooseSlot(int slot, bool used)
    {
        bool autosaves = Settings.AutoSaveOrDefault();
        if (_slotMode == SlotMode.Load)
        {
            if (_context != UiContext.Game)
                LoadSlot(slot);
            else
                ShowConfirm($"Load Slot {slot}? " + (autosaves && slot != SaveSlots.AutoSlot
                        ? "The autosave in Slot 1 will then follow that game. To keep this one, save it in another slot first."
                        : "Anything since your last save will be lost."),
                    () => LoadSlot(slot), "Load", "Cancel");
            return;
        }

        if (slot == SaveSlots.AutoSlot && autosaves)
            ShowConfirm("Save in Slot 1? The next autosave will replace it. To keep it, choose another slot, or switch off Autosave in Settings.",
                () => SaveToSlot(slot), "Save Here", "Cancel");
        else if (used)
            ShowConfirm($"Save over the game in Slot {slot}?", () => SaveToSlot(slot), "Yes, Save Here", "Cancel");
        else
            SaveToSlot(slot);
    }

    private void SaveToSlot(int slot)
    {
        bool saved = GameState.Instance?.SaveToSlot(slot) == true;
        AudioManager.Play(saved ? Sfx.ShardPlace : Sfx.Denied, -8f);
        _slotNote.Text = saved ? $"Saved in Slot {slot}." : $"Slot {slot} could not be saved.";
        FillSlots();
    }

    /// <summary>Goes on with the game saved in this slot, from anywhere.</summary>
    public void LoadSlot(int slot)
    {
        if (GameState.Instance is not { } gs)
            return;
        MemoryVerbSystem.Cancel(silent: true);
        Dialogue.CancelAll();
        ForgetHeldMoments();
        if (!gs.PrepareContinue(slot))
        {
            _slotNote.Text = $"Slot {slot} could not be loaded.";
            return;
        }
        EnterRun();
    }

    private void EnterRun()
    {
        ResumeGame();
        AudioManager.Instance?.StopMusic(0.5f);
        GetTree().ChangeSceneToFile(GameManagerScenePath);
    }

    // ------------------------------------------------------------- the words

    private static string SlotPlace(string scene)
    {
        foreach (var (label, path) in DeveloperLocations)
            if (path == scene)
            {
                int colon = label.IndexOf(": ", StringComparison.Ordinal);
                return colon > 0 ? label[(colon + 2)..] : label.Replace(" (Start)", string.Empty);
            }
        return "The House";
    }

    /// <summary>The paintings of rooms 1 to 4 have no furniture in them (the
    /// game adds it), so those rooms have a small picture of their own.</summary>
    private static string SlotPicture(string scene)
    {
        string file = SceneFileName(scene);
        string picture = file switch
        {
            "room_1.tscn" or "room_1_puzzle.tscn" or "kitchen_cabinet.tscn" => "ui/slots/kitchen",
            "room_2.tscn" or "room_2_puzzle.tscn" or "difference_investigation.tscn" or "journey_to_room_2.tscn" => "ui/slots/sitting_room",
            "room_3.tscn" or "jar_closeup.tscn" or "journey_to_room_3.tscn" => "ui/slots/idas_room",
            "room_4.tscn" or "Room_4_puzzle.tscn" or "flashback_landing.tscn" or "journey_to_room_4.tscn" => "ui/slots/hallway",
            "room_5.tscn" or "lockpick_puzzle.tscn" => "rooms/maras_bedroom",
            "vent_crawl.tscn" => "rooms/vent",
            "basement.tscn" or "breaker_box.tscn" => "rooms/basement",
            "apartment_now.tscn" => "rooms/apartment_now",
            "room_6.tscn" => "rooms/garden",
            "room_7.tscn" => "rooms/last_room",
            "bridge_repair.tscn" or "journey_to_hedge_maze.tscn" => "journeys/empty_road",
            "hedge_maze.tscn" => "ui/slots/hedge_maze",
            _ => "rooms/childhood_bedroom",
        };
        return $"res://assets/images/{picture}.png";
    }

    private static string SlotTime(double seconds)
    {
        int minutes = (int)(seconds / 60);
        return minutes < 60 ? $"Played {minutes} min" : $"Played {minutes / 60} h {minutes % 60:00} min";
    }

    private static string SlotDate(string savedAt) =>
        DateTime.TryParse(savedAt, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var when)
            ? when.ToString("d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            : string.Empty;
}
