using System;
using Godot;

/// <summary>
/// The gold box and the little name tag around whatever the mouse is on.
///
/// The painted rooms (MemoryRoomBase) draw their own; this is the same
/// thing for every room and close-up built another way, so the whole
/// house answers the mouse in one voice. One frame at a time: the last
/// owner to ask for it has it until it hides it or leaves.
/// </summary>
public partial class HoverFrame : Node2D
{
    private const string FontPath = "res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf";

    private static HoverFrame _current;
    private static ulong _owner;

    private Rect2 _rect;
    private Label _label;

    public static void Show(CanvasItem owner, Rect2 rect, string name = "")
    {
        if (owner == null || !owner.IsInsideTree())
            return;
        var home = SceneManager.Instance?.CurrentScene ?? owner;
        if (_current == null || !IsInstanceValid(_current) || _current.GetParent() != home)
        {
            if (_current != null && IsInstanceValid(_current))
                _current.QueueFree();
            _current = new HoverFrame { Name = "HoverFrame", ZIndex = 2500, TopLevel = true };
            home.AddChild(_current);
        }
        if (_owner == owner.GetInstanceId() && _current.Visible && _current._rect == rect && _current._label.Text == name)
            return;
        _owner = owner.GetInstanceId();
        _current.Place(rect, name);
    }

    public static void Hide(GodotObject owner)
    {
        if (owner == null || _owner != owner.GetInstanceId())
            return;
        _owner = 0;
        if (_current != null && IsInstanceValid(_current))
            _current.Visible = false;
    }

    public override void _Ready()
    {
        _label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _label.AddThemeFontOverride("font", GD.Load<FontFile>(FontPath));
        _label.AddThemeFontSizeOverride("font_size", 19);
        _label.AddThemeColorOverride("font_color", new Color(0.97f, 0.93f, 0.84f));
        var chip = new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.035f, 0.03f, 0.82f),
            BorderColor = new Color(0.78f, 0.66f, 0.46f, 0.45f),
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 4, ContentMarginBottom = 4,
        };
        chip.SetBorderWidthAll(1);
        chip.SetCornerRadiusAll(4);
        _label.AddThemeStyleboxOverride("normal", chip);
        AddChild(_label);
    }

    private void Place(Rect2 rect, string name)
    {
        // The whole box stays on the picture, however far the thing goes.
        _rect = rect.Intersection(new Rect2(3, 3, 1146, 642));
        _label.Text = name;
        _label.Visible = !string.IsNullOrEmpty(name);
        _label.Size = Vector2.Zero;
        Vector2 size = _label.GetCombinedMinimumSize();
        _label.Size = size;
        float x = Mathf.Clamp(_rect.GetCenter().X - size.X / 2f, 8f, 1144f - size.X);
        // Names at the top of a room drop below the HUD boxes in its corners.
        float hudBottom = x < 492f ? 108f : x + size.X > 920f ? 130f : 8f;
        float y = _rect.Position.Y - size.Y - 6f;
        if (y < hudBottom)
            y = Mathf.Max(hudBottom, _rect.Position.Y + 6f);
        _label.Position = new Vector2(x, Mathf.Min(y, 600f)).Round();
        Visible = true;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
            return;
        // Nothing is offered while Mara is speaking or the house is moving.
        if (!IsInstanceIdValid(_owner) || Dialogue.IsShowing || Dialogue.IsInputBlocked || SceneManager.IsChanging)
            Visible = false;
        else
            QueueRedraw();
    }

    public override void _Draw()
    {
        float alpha = Settings.ReduceMotionOrDefault()
            ? 0.72f
            : 0.62f + 0.22f * (float)Math.Sin(Time.GetTicksMsec() / 210.0);
        DrawRect(_rect, new Color(1f, 0.89f, 0.58f, 0.07f));
        DrawRect(_rect, new Color(1f, 0.89f, 0.58f, alpha), false, 2f);
    }
}
