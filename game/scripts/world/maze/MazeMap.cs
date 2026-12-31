using System;
using Godot;

/// <summary>
/// The hedge maze's plan, kept in its scene so it can be seen and changed in
/// the editor. One character is one square:
///
///   #  hedge                    S  where Mara wakes
///   T  a tree-shaped topiary    B  the opening back to the bridge
///   .  path                     X  the opening to the last room
///   g  grass    w  flowers      C  the garden lockbox
///
/// Everything standing in the maze is a <see cref="MazeMarker"/> child.
/// </summary>
[Tool]
[GlobalClass]
public partial class MazeMap : Node2D
{
    /// <summary>Editor size of one square. The game only uses squares.</summary>
    public const float CellPixels = 34f;

    private string _plan = string.Empty;
    private string[] _rows = Array.Empty<string>();

    [Export(PropertyHint.MultilineText)]
    public string Plan
    {
        get => _plan;
        set
        {
            _plan = value ?? string.Empty;
            _rows = _plan.Replace("\r", string.Empty)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            QueueRedraw();
        }
    }

    public string[] Rows => _rows;

    /// <summary>A marker's place in maze squares, or the fallback.</summary>
    public Vector2 Spot(string id, Vector2 fallback)
    {
        foreach (var child in GetChildren())
        {
            if (child is MazeMarker marker && marker.MarkerId == id)
                return marker.Position / CellPixels;
        }
        return fallback;
    }

    public override void _Ready()
    {
        // Seen from above in the editor, from inside in the game.
        if (!Engine.IsEditorHint())
            Visible = false;
    }

    public override void _Draw()
    {
        if (!Engine.IsEditorHint())
            return;

        for (int y = 0; y < _rows.Length; y++)
        {
            for (int x = 0; x < _rows[y].Length; x++)
            {
                char tile = _rows[y][x];
                Color colour = tile switch
                {
                    '#' => new Color(0.13f, 0.30f, 0.17f),
                    'T' => new Color(0.20f, 0.46f, 0.24f),
                    'S' => new Color(0.86f, 0.70f, 0.32f),
                    'B' => new Color(0.42f, 0.55f, 0.72f),
                    'X' => new Color(0.78f, 0.36f, 0.34f),
                    'w' => new Color(0.52f, 0.47f, 0.62f),
                    'g' => new Color(0.40f, 0.52f, 0.34f),
                    _ => new Color(0.56f, 0.52f, 0.42f),
                };
                var cell = new Rect2(x * CellPixels, y * CellPixels, CellPixels, CellPixels);
                DrawRect(cell, colour, true);
                DrawRect(cell, new Color(0f, 0f, 0f, 0.22f), false, 1f);
            }
        }
    }
}
