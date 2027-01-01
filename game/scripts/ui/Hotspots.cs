using System.Collections.Generic;
using Godot;

/// <summary>
/// A soft pulsing ring drawn over an interactive hotspot.
/// Two flavours: a looping pulse (authored hints) and a one-shot
/// expanding ripple (examine click feedback). Drawn with _Draw so it needs
/// no textures and works in any room's SubViewport coordinate space.
/// </summary>
public partial class HotspotMarker : Node2D
{
    public bool OneShot;
    public float Lifetime = 0.55f;
    public Color RingColor = new(1f, 0.92f, 0.75f, 0.9f);

    private double _time;

    public override void _Ready()
    {
        ZIndex = 4000;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (OneShot && _time >= Lifetime)
        {
            QueueFree();
            return;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool reduce = Settings.ReduceMotionOrDefault();

        if (OneShot)
        {
            float t = Mathf.Clamp((float)(_time / Lifetime), 0f, 1f);
            float radius = Mathf.Lerp(6f, 34f, 1f - (1f - t) * (1f - t));
            var c = RingColor;
            c.A *= 1f - t;
            DrawArc(Vector2.Zero, radius, 0, Mathf.Tau, 40, c, 2.0f, true);
            DrawArc(Vector2.Zero, radius * 0.62f, 0, Mathf.Tau, 32, c, 1.2f, true);
            return;
        }

        float pulse = reduce ? 0f : (float)System.Math.Sin(_time * 3.2) * 3.5f;
        float r = 17f + pulse;
        DrawArc(Vector2.Zero, r, 0, Mathf.Tau, 40, RingColor, 2.0f, true);
        var inner = RingColor;
        inner.A *= 0.45f;
        DrawArc(Vector2.Zero, r * 0.55f, 0, Mathf.Tau, 28, inner, 1.2f, true);
        DrawCircle(Vector2.Zero, 2.2f, RingColor);
    }
}

/// <summary>
/// Finds still-interactive examine hotspots in the current room and marks
/// them, but only when the player asks: hold Tab, or a level-3 hint (H). Markers are parented to the room scene itself so they
/// share its SubViewport coordinates — no viewport mapping maths needed.
/// </summary>
public static class Hotspots
{
    private static readonly List<HotspotMarker> ActiveMarkers = new();
    private static Node _markerScene;


    /// <summary>Mark only the named object; callers may also include hidden targets.</summary>
    public static void RevealObject(string objectName, float seconds = 3.5f, bool includeHidden = false)
    {
        var scene = SceneManager.Instance?.CurrentScene;
        if (scene == null || string.IsNullOrEmpty(objectName))
            return;
        _markerScene = scene;

        foreach (var (node, memoryObject) in FindMemoryTargets(scene))
        {
            if (memoryObject != objectName)
                continue;
            var memoryMarker = SpawnMarker(scene, node.GlobalPosition, oneShot: false, temporarySeconds: seconds);
            if (memoryMarker != null)
                return;
        }

        ExamineHandler hiddenFallback = null;
        foreach (var layer in FindExamineLayers(scene))
        {
            if (layer.GetParent()?.Name.ToString() != objectName)
                continue;
            if (IsLayerActive(layer))
            {
                var marker = SpawnMarker(scene, LayerCenter(layer), oneShot: false, temporarySeconds: seconds);
                if (marker != null)
                    return;
            }
            else if (includeHidden)
            {
                hiddenFallback ??= layer;
            }
        }

        if (hiddenFallback != null)
            SpawnMarker(scene, LayerCenter(hiddenFallback), oneShot: false, temporarySeconds: seconds);
    }

    /// <summary>Mark an authored target directly, even while its sprite is hidden.</summary>
    public static void RevealNode(Node2D target, float seconds = 0f)
    {
        var scene = SceneManager.Instance?.CurrentScene;
        if (scene == null || target == null || !GodotObject.IsInstanceValid(target))
            return;
        _markerScene = scene;
        SpawnMarker(scene, target.GlobalPosition, oneShot: false, temporarySeconds: seconds);
    }

    /// <summary>Mark a fixed screen-space target in the current scene.</summary>
    public static void RevealPosition(Vector2 globalPosition, float seconds = 0f)
    {
        var scene = SceneManager.Instance?.CurrentScene;
        if (scene == null)
            return;
        _markerScene = scene;
        SpawnMarker(scene, globalPosition, oneShot: false, temporarySeconds: seconds);
    }

    /// <summary>One-shot ripple at an arbitrary position (examine click feedback).</summary>
    public static void SpawnRipple(Vector2 globalPosition, Color? color = null)
    {
        var scene = SceneManager.Instance?.CurrentScene;
        if (scene == null)
            return;

        var marker = SpawnMarker(scene, globalPosition, oneShot: true, track: false);
        if (marker != null && color.HasValue)
            marker.RingColor = color.Value;
    }

    public static void HideAll()
    {
        foreach (var marker in ActiveMarkers)
        {
            if (GodotObject.IsInstanceValid(marker))
                marker.QueueFree();
        }
        ActiveMarkers.Clear();
        _markerScene = null;
    }

    /// <summary>Drop markers whose room has been unloaded.</summary>
    public static void ValidateScene()
    {
        if (_markerScene != null && !GodotObject.IsInstanceValid(_markerScene))
            HideAll();
        else if (_markerScene != null && _markerScene != SceneManager.Instance?.CurrentScene)
            HideAll();
    }

    // ------------------------------------------------------------------ helpers

    private static HotspotMarker SpawnMarker(Node scene, Vector2 globalPos, bool oneShot,
        bool track = true, float temporarySeconds = 0f)
    {
        var marker = new HotspotMarker { OneShot = oneShot };
        scene.AddChild(marker);
        marker.GlobalPosition = globalPos;

        if (!oneShot && track)
            ActiveMarkers.Add(marker);

        if (!oneShot && temporarySeconds > 0f)
        {
            var captured = marker;
            scene.GetTree().CreateTimer(temporarySeconds).Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(captured))
                {
                    ActiveMarkers.Remove(captured);
                    captured.QueueFree();
                }
            };
        }

        return marker;
    }

    private static bool IsLayerActive(TileMapLayer layer)
    {
        // Visibility in this project is driven by Modulate/SelfModulate alpha
        // (see ExamineHelper.SetAlpha), plus the plain Visible flag.
        return layer.Visible && layer.Modulate.A > 0.5f && layer.SelfModulate.A > 0.5f;
    }

    private static Vector2 LayerCenter(TileMapLayer layer)
    {
        Rect2I used = layer.GetUsedRect();
        if (used.Size.X <= 0 || used.Size.Y <= 0)
            return layer.GlobalPosition;

        // The median painted cell, not the middle of the bounding box: one
        // stray tile far from the object must not drag its marker away.
        var xs = new List<int>();
        var ys = new List<int>();
        foreach (Vector2I cell in layer.GetUsedCells())
        {
            xs.Add(cell.X);
            ys.Add(cell.Y);
        }
        xs.Sort();
        ys.Sort();
        var centerCell = new Vector2I(xs[xs.Count / 2], ys[ys.Count / 2]);
        return layer.ToGlobal(layer.MapToLocal(centerCell));
    }

    private static IEnumerable<(Node2D Node, string ObjectName)> FindMemoryTargets(Node root)
    {
        var stack = new Stack<Node>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is Node2D node2d && node.HasMeta("memory_object"))
                yield return (node2d, node.GetMeta("memory_object").AsString());
            foreach (var child in node.GetChildren())
                stack.Push(child);
        }
    }

    private static IEnumerable<ExamineHandler> FindExamineLayers(Node root)
    {
        var stack = new Stack<Node>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is ExamineHandler handler)
                yield return handler;
            foreach (var child in node.GetChildren())
                stack.Push(child);
        }
    }
}
