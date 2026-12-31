using Godot;

/// <summary>
/// Where one person or thing stands in the hedge maze. Drag it on the
/// <see cref="MazeMap"/>; keep it on a path square. Do not change the id:
/// the maze looks things up by it.
/// </summary>
[Tool]
[GlobalClass]
public partial class MazeMarker : Node2D
{
    private string _markerId = string.Empty;
    private Texture2D _picture;

    [Export]
    public string MarkerId
    {
        get => _markerId;
        set { _markerId = value ?? string.Empty; QueueRedraw(); }
    }

    /// <summary>Only for the editor, to show who is standing here.</summary>
    [Export]
    public Texture2D Picture
    {
        get => _picture;
        set { _picture = value; QueueRedraw(); }
    }

    public override void _Draw()
    {
        if (!Engine.IsEditorHint())
            return;

        DrawCircle(Vector2.Zero, 9f, new Color(1f, 0.85f, 0.4f, 0.9f));
        if (_picture != null)
        {
            Vector2 size = _picture.GetSize();
            float scale = 44f / Mathf.Max(size.Y, 1f);
            DrawTextureRect(_picture, new Rect2(-size.X * scale * 0.5f, -44f, size.X * scale, 44f), false);
        }
        var font = ThemeDB.FallbackFont;
        if (font != null)
            DrawString(font, new Vector2(-24f, 22f), MarkerId, HorizontalAlignment.Left, -1, 11, Colors.White);
    }
}
