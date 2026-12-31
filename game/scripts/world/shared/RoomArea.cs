using Godot;

/// <summary>
/// One clickable or drawn area of a painted room, placed in the scene so it
/// can be seen and moved in the editor. The room's script looks areas up by
/// <see cref="AreaId"/> and falls back to its built-in numbers when a scene
/// has none, so deleting one never breaks a room.
///
/// The node's position is the area's top-left corner. It draws its outline
/// in the editor only; the running game never shows it.
/// </summary>
[Tool]
[GlobalClass]
public partial class RoomArea : Node2D
{
    private string _areaId = string.Empty;
    private Vector2 _size = new(100f, 100f);

    [Export]
    public string AreaId
    {
        get => _areaId;
        set { _areaId = value ?? string.Empty; QueueRedraw(); }
    }

    [Export]
    public Vector2 Size
    {
        get => _size;
        set { _size = value; QueueRedraw(); }
    }

    /// <summary>Shown to the player when hovered. Empty keeps the script's name.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    public Rect2 Area => new(Position, Size);

    public override void _Draw()
    {
        if (!Engine.IsEditorHint())
            return;

        // A steady colour per id, so neighbouring areas are easy to tell apart.
        float hue = (Mathf.Abs(AreaId.GetHashCode()) % 360) / 360f;
        var colour = Color.FromHsv(hue, 0.6f, 1f);
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, new Color(colour, 0.16f), true);
        DrawRect(rect, new Color(colour, 0.95f), false, 2f);

        var font = ThemeDB.FallbackFont;
        if (font != null)
        {
            DrawString(font, new Vector2(5f, 17f), AreaId, HorizontalAlignment.Left,
                -1, 14, new Color(0f, 0f, 0f, 0.9f));
            DrawString(font, new Vector2(4f, 16f), AreaId, HorizontalAlignment.Left, -1, 14, colour);
        }
    }
}
