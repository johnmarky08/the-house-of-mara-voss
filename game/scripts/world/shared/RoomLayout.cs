using Godot;

/// <summary>
/// Reads what a painted room's scene says about its own layout: the
/// <c>Background</c> picture and the <see cref="RoomArea"/> nodes under
/// <c>Areas</c>. Every lookup takes the script's own value as a fallback.
/// </summary>
public static class RoomLayout
{
    /// <summary>The rectangle of the nth area with this id, in scene order
    /// (one object may be painted in several places).</summary>
    public static Rect2 Area(this Node room, string id, Rect2 fallback, int index = 0) =>
        FindArea(room, id, index)?.Area ?? fallback;

    public static RoomArea FindArea(Node room, string id, int index = 0)
    {
        var areas = room?.GetNodeOrNull("Areas");
        if (areas == null)
            return null;

        int count = areas.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (areas.GetChild(i) is RoomArea area && area.AreaId == id && index-- == 0)
                return area;
        }
        return null;
    }

    /// <summary>The scene's own Background picture. The room scripts paint it
    /// themselves (tinted, lit or shaken), so the node is hidden once the
    /// game runs: it is there to be seen and swapped in the editor.</summary>
    public static Texture2D TakeBackground(this Node room, string fallbackPath)
    {
        var node = room.GetNodeOrNull<Sprite2D>("Background");
        if (node != null)
            node.Visible = false;
        return node?.Texture ?? GD.Load<Texture2D>(fallbackPath);
    }
}
