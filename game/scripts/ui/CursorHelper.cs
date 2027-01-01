using Godot;
using System.Collections.Generic;

/// <summary>
/// The mouse cursor. Whatever the mouse is on asks for its picture with
/// BeginHover and lets go with EndHover; the pictures are resized once.
/// </summary>
public static class CursorHelper
{
    private const string DefaultPointerPath = "res://assets/images/ui/cursor_pointer.png";
    /// <summary>Everything that says the mouse is on it, oldest first. The
    /// newest one decides the picture; when it lets go, the one before it
    /// gets its own picture back instead of inheriting a stranger's.</summary>
    private static readonly List<(ulong Owner, string Path)> Hovers = new();
    private static readonly Dictionary<string, Texture2D> TextureCache = new();
    private static string _shown = string.Empty;

    /// <summary>One size for every cursor, whatever a room asks for, and
    /// the exact spot in the picture that does the pointing: the fingertip,
    /// the middle of the lens, the pupil. Without it the magnifying glass
    /// hung below and beside the thing it was looking at.</summary>
    private static (int Size, Vector2 Spot) Shape(string path) =>
        path.Contains("magnifier") ? (42, new Vector2(0.33f, 0.33f)) :
        path.Contains("cursor_eye") ? (42, new Vector2(0.5f, 0.5f)) :
        (36, new Vector2(0.07f, 0.04f));

    // Buttons ask Windows for its own pointing hand. The game's cursor
    // stands in for that one too, so it never blinks between two hands.
    private static readonly Input.CursorShape[] Shapes =
        { Input.CursorShape.Arrow, Input.CursorShape.PointingHand };

    /// <summary>No pointer at all, for a room that draws its own tool.</summary>
    public const string Nothing = "nothing";

    public static void ApplyCursor(string texturePath)
    {
        if (string.IsNullOrWhiteSpace(texturePath))
            return;

        var (size, spot) = Shape(texturePath);
        if (!TextureCache.TryGetValue(texturePath, out var cursor))
        {
            var texture = texturePath == Nothing ? null : ResourceLoader.Load<Texture2D>(texturePath);
            var picture = texturePath == Nothing
                ? Image.CreateEmpty(8, 8, false, Image.Format.Rgba8) : texture?.GetImage();
            if (picture == null)
                return;
            Vector2 native = picture.GetSize();
            float scale = size / Mathf.Max(native.X, native.Y);
            picture = (Image)picture.Duplicate();
            if (picture.IsCompressed())
                picture.Decompress();
            picture.Resize(Mathf.Max(1, Mathf.RoundToInt(native.X * scale)),
                Mathf.Max(1, Mathf.RoundToInt(native.Y * scale)), Image.Interpolation.Lanczos);
            cursor = ImageTexture.CreateFromImage(picture);
            TextureCache[texturePath] = cursor;
        }

        _shown = texturePath;
        foreach (var shape in Shapes)
            Input.SetCustomMouseCursor(cursor, shape, (cursor.GetSize() * spot).Round());
    }

    public static void BeginHover(GodotObject owner, string texturePath)
    {
        if (owner == null)
            return;

        ulong ownerId = owner.GetInstanceId();
        Hovers.RemoveAll(h => h.Owner == ownerId);
        Hovers.Add((ownerId, texturePath));
        Refresh();
    }

    public static void EndHover(GodotObject owner)
    {
        if (owner == null)
            return;

        ulong ownerId = owner.GetInstanceId();
        Hovers.RemoveAll(h => h.Owner == ownerId);
        Refresh();
    }

    public static void ApplyDefaultCursor()
    {
        Hovers.Clear();
        ApplyCursor(DefaultPointerPath);
    }

    /// <summary>Back to whatever the mouse is on, or the plain pointer.</summary>
    public static void ResetCursor() => Refresh();

    private static void Refresh()
    {
        // An armed Memory Verb owns the cursor until it is used or cancelled;
        // it calls ResetCursor when it lets go.
        if ((GameState.Instance?.ActiveVerb ?? MemoryVerb.None) != MemoryVerb.None)
            return;

        Hovers.RemoveAll(h => !GodotObject.IsInstanceIdValid(h.Owner));
        string path = Hovers.Count == 0 ? DefaultPointerPath : Hovers[^1].Path;
        if (_shown != path)
            ApplyCursor(path);
    }
}
