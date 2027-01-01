using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Layer bookkeeping for looking at things: what is seen first, what is seen
/// on looking again, and the truth of it, which is always the last layer.
/// </summary>
public static class ExamineHelper
{
    // -------------------------------------------------------------------------
    // EXAMINE CYCLING
    // Examines are named Examine1, Examine2, Examine3, ...
    // Each click advances to the next. At the last one, stay there on repeat clicks.
    // Earlier layers are freed once we advance past them.
    // -------------------------------------------------------------------------
    public static void CycleExamine(TileMapLayer clicked)
    {
        if (clicked == null)
            return;

        // Collect all sibling Examine layers (same parent), sorted by number.
        var parent = clicked.GetParent();
        if (parent == null)
            return;

        var examineLayers = GetSortedExamineLayers(parent);
        if (examineLayers.Count == 0)
            return;

        // Find which layer is currently visible.
        int currentIndex = FindVisibleIndex(examineLayers);

        if (currentIndex == -1)
        {
            // Nothing visible yet — show the first one.
            ShowLayer(examineLayers[0]);
            return;
        }

        int lastIndex = examineLayers.Count - 1;

        if (currentIndex >= lastIndex)
        {
            // Already at the last examine — stay here, do nothing more.
            return;
        }

        // Advance to next. The old look melts into the new one.
        FadeAway(examineLayers[currentIndex]);
        HideLayer(examineLayers[currentIndex]);
        ShowLayer(examineLayers[currentIndex + 1]);

        // Free all layers before the one we just showed so memory is cleaned up.
        FreeLayersBefore(examineLayers, currentIndex + 1);
    }

    /// <summary>
    /// Re-entered rooms: rebuild an object's layer state from the tracker's
    /// record of clicked layers so it looks (and corrupts) exactly as it did
    /// when the player left. Clicking layer N shows N+1, so the visible layer
    /// is one past the deepest click, capped at the last layer; earlier
    /// layers are freed just like CycleExamine leaves them.
    /// </summary>
    public static void RestoreLayers(TileMapLayer anyLayer, IReadOnlyCollection<string> clickedLayerNames)
    {
        if (anyLayer == null || clickedLayerNames == null || clickedLayerNames.Count == 0)
            return;

        var parent = anyLayer.GetParent();
        if (parent == null)
            return;

        var layers = GetSortedExamineLayers(parent);
        if (layers.Count == 0)
            return;

        int deepestClicked = 0;
        foreach (var name in clickedLayerNames)
            deepestClicked = System.Math.Max(deepestClicked, ExtractExamineNumber(name));
        if (deepestClicked <= 0)
            return;

        int visibleIndex = System.Math.Min(deepestClicked, layers.Count - 1);
        for (int i = 0; i < layers.Count; i++)
        {
            if (i == visibleIndex)
                ShowLayer(layers[i]);
            else
                HideLayer(layers[i]);
        }
        FreeLayersBefore(layers, visibleIndex);
    }

    // -------------------------------------------------------------------------
    // HELPERS
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns all TileMapLayer children of <paramref name="parent"/> whose names
    /// start with "Examine", sorted by their trailing number.
    /// </summary>
    private static List<TileMapLayer> GetSortedExamineLayers(Node parent)
    {
        return parent.GetChildren()
            .OfType<TileMapLayer>()
            .Where(t => t.Name.ToString().StartsWith("Examine"))
            .OrderBy(t => ExtractExamineNumber(t.Name.ToString()))
            .ToList();
    }

    /// <summary>Leave a picture of this layer standing where it was, and
    /// let it fade, so an examined thing changes instead of being swapped.
    /// The copy has no script: it cannot be clicked or examined.</summary>
    private static void FadeAway(TileMapLayer layer)
    {
        if (layer?.GetParent() is not { } parent || !layer.IsInsideTree())
            return;
        var ghost = Picture(layer);
        ghost.Name = "Fading";
        ghost.ZIndex = layer.ZIndex + 1;
        parent.AddChild(ghost);
        var tween = ghost.CreateTween();
        tween.TweenProperty(ghost, "modulate:a", 0f, Settings.ReduceMotionOrDefault() ? 0.15f : 0.6f);
        tween.TweenCallback(Callable.From(ghost.QueueFree));
    }

    private static TileMapLayer Picture(TileMapLayer layer) => new()
    {
        TileSet = layer.TileSet,
        TileMapData = layer.TileMapData,
        Position = layer.Position,
        Scale = layer.Scale,
        TextureFilter = layer.TextureFilter,
    };

    /// <summary>A soft shadow under a painted thing, so it sits in the room
    /// instead of on top of it. It is a child of the layer, so it comes and
    /// goes with it. The offset is in screen pixels.</summary>
    public static void CastShadow(TileMapLayer layer, Vector2 offset, float strength)
    {
        if (layer == null || layer.GetUsedRect().Size == Vector2I.Zero)
            return;
        Vector2 scale = layer.GlobalTransform.Scale;
        for (int i = 1; i <= 2; i++)
        {
            var shadow = Picture(layer);
            shadow.Name = $"Shadow{i}";
            shadow.Scale = Vector2.One;
            shadow.Position = offset * (i / 2f) / scale;
            shadow.ShowBehindParent = true;
            shadow.SelfModulate = new Color(0.06f, 0.03f, 0.02f, strength * 0.55f);
            layer.AddChild(shadow);
        }
    }

    private static int FindVisibleIndex(List<TileMapLayer> layers)
    {
        for (int i = 0; i < layers.Count; i++)
        {
            if (IsVisible(layers[i]))
                return i;
        }
        return -1;
    }

    public static void ShowLayer(TileMapLayer layer)
    {
        if (layer == null)
            return;

        SetAlpha(layer, 1.0f);

        // The last look at the toast: the table is set for one person, and the
        // second cup was never there.
        if (layer.Name.ToString() == "Examine4" &&
            layer.GetParent()?.Name.ToString() == "Toast")
        {
            var cup2 = SceneManager.Instance?.CurrentScene?.GetNodeOrNull<TileMapLayer>("Objects/Cup2");
            cup2?.QueueFree();

            // The kitchen cannot be finished without the second cup. If it
            // vanishes before Mara ever looked at it, seeing the table truly
            // has to count as facing it, or the room can never be completed.
            if (cup2 != null && RoomExamineTracker.GetClickedLayers("Room1", "Cup2") == null)
            {
                RoomExamineTracker.RecordExamine("Room1", "Cup2");
                if (RoomExamineTracker.HasRoomBeenFullyExamined("Room1"))
                    GameState.Instance?.MarkRoomCompleted("Room1");
            }
        }
    }

    public static void HideLayer(TileMapLayer layer)
    {
        if (layer == null)
            return;

        SetAlpha(layer, 0.0f);
    }

    private static void SetAlpha(CanvasItem item, float alpha)
    {
        var mod = item.Modulate;
        mod.A = alpha;
        item.Modulate = mod;

        var selfMod = item.SelfModulate;
        selfMod.A = alpha;
        item.SelfModulate = selfMod;
    }

    private static bool IsVisible(CanvasItem item)
    {
        // Consider visible when both Modulate and SelfModulate alpha are fully opaque.
        return item.Modulate.A >= 0.9f && item.SelfModulate.A >= 0.9f;
    }

    /// <summary>
    /// Extracts the trailing integer from an "ExamineN" layer name.
    /// </summary>
    public static int ExtractExamineNumber(string layerName)
    {
        const string prefix = "Examine";
        if (layerName.StartsWith(prefix) &&
            int.TryParse(layerName.Substring(prefix.Length), out int number))
            return number;
        return 0;
    }

    /// <summary>
    /// Frees layers at indices 0..(keepFromIndex - 1).
    /// </summary>
    private static void FreeLayersBefore(List<TileMapLayer> layers, int keepFromIndex)
    {
        for (int i = 0; i < keepFromIndex; i++)
            FreeExamineLayer(layers[i]);
    }

    private static void FreeExamineLayer(TileMapLayer layer)
    {
        if (layer == null || !GodotObject.IsInstanceValid(layer))
            return;

        // Disable all processing on ExamineHandler subclasses before freeing
        // so their _ExitTree cursor cleanup runs correctly.
        if (layer is ExamineHandler handler)
        {
            handler.HoverEnabled = false;
            handler.SetProcessInput(false);
            handler.SetProcess(false);
        }

        layer.QueueFree();
    }
}
