using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// The weather inside the paintings: leaves, dust, rain and fire.
///
/// Each used to be one small picture of many things, and its edges showed:
/// leaves cut in half, rain falling across the window frame, a fire with a
/// flat bottom. Here every leaf, drop, mote and flame cell is its own, so
/// there is no picture and no edge. Everything is drawn on the paintings'
/// own chunky pixels, in 1152×648 room coordinates.
/// </summary>
public partial class AmbientParticles : Control
{
    private sealed class Mote
    {
        public Vector2 Pos;
        public Vector2 Speed;
        public float Age, Life, Phase, Size;
        public int Kind;
    }

    /// <summary>One fire: a grid of heat that cools as it climbs.</summary>
    private sealed class Fire
    {
        public Vector2 Base;        // where the middle of its foot stands
        public int Columns, Rows;
        public float Slope;         // the hearth runs away from us
        public float[,] Heat;
        public bool[,] Hidden;      // the iron grate stands in front
    }

    private const float Cell = 4f;

    private static readonly Dictionary<string, Rect2[]> Panes = new()
    {
        ["room_5.tscn"] = [new(68, 46, 86, 318), new(178, 66, 62, 80), new(178, 156, 62, 186)],
        ["main_menu.tscn"] = [new(323, 73, 244, 337), new(587, 73, 330, 337)],
        ["apartment_now.tscn"] = [new(72, 58, 220, 160), new(70, 240, 232, 90)],
        ["intro_cinematic.tscn"] = [new(0, 0, 1152, 648)],
    };

    /// <summary>What stands in front of a window, as the line its top makes:
    /// the rain outside ends there instead of falling through it.</summary>
    private static readonly Dictionary<string, Vector2[]> Fronts = new()
    {
        // The books, the jar and the picture frame on the menu's desk.
        ["main_menu.tscn"] =
        [
            new(323, 500), new(474, 470), new(480, 418), new(600, 386), new(704, 412), new(716, 420),
            new(752, 424), new(758, 356), new(856, 352), new(862, 262), new(920, 264),
        ],
    };

    // Rain falls a little to the left, the way it does in the paintings.
    private const float Slant = -0.3f;

    private static float FrontAt(Vector2[] line, float x, float otherwise)
    {
        if (line == null)
            return otherwise;
        for (int i = 1; i < line.Length; i++)
            if (x <= line[i].X)
                return Mathf.Lerp(line[i - 1].Y, line[i].Y,
                    Mathf.Clamp((x - line[i - 1].X) / Mathf.Max(line[i].X - line[i - 1].X, 1f), 0f, 1f));
        return line[^1].Y;
    }

    private string _scene = string.Empty;
    private readonly List<Mote> _motes = new();
    private Fire _fire;
    private double _fireClock;
    private float _time;
    private readonly RandomNumberGenerator _rng = new();
    private readonly Texture2D[] _leaves = new Texture2D[5];
    private int _leafKinds;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        TextureFilter = TextureFilterEnum.Nearest;
        _rng.Randomize();
        for (int i = 0; i < _leaves.Length; i++)
        {
            string path = $"res://assets/images/ambient/leaf_{i}.png";
            if (ResourceLoader.Exists(path))
                _leaves[_leafKinds++] = GD.Load<Texture2D>(path);
        }
    }

    public void Enter(string sceneFile)
    {
        if (sceneFile == _scene)
            return;
        _scene = sceneFile ?? string.Empty;
        _motes.Clear();
        _fire = null;
        int count = _scene switch
        {
            "room_6.tscn" => 16,
            "bedroom_prologue.tscn" => 26,
            "room_3.tscn" => 30,
            "room_4.tscn" or "flashback_landing.tscn" => 26,
            "room_7.tscn" => 18,
            "room_5.tscn" => 44,
            "apartment_now.tscn" => 54,
            "main_menu.tscn" => 110,
            "intro_cinematic.tscn" => 190,
            _ => 0,
        };
        for (int i = 0; i < count; i++)
        {
            var mote = new Mote();
            Begin(mote);
            mote.Age = _rng.RandfRange(0f, mote.Life);
            mote.Pos += mote.Speed * mote.Age;
            _motes.Add(mote);
        }
        if (_scene == "room_2.tscn")
            _fire = Light(new Vector2(157, 556), 8, 30, -0.9f, "res://assets/images/rooms/sitting_room.png");
        else if (_scene == "difference_investigation.tscn")
            _fire = Light(new Vector2(166, 486), 20, 34, 0f, "res://assets/images/rooms/sitting_room_crumbling.png");
    }

    /// <summary>Where the dust hangs in each room: the light it turns in.</summary>
    private Rect2 DustPlace() => _scene switch
    {
        "bedroom_prologue.tscn" => new Rect2(330, 110, 330, 330),
        "room_3.tscn" => new Rect2(560, 110, 520, 360),
        "room_7.tscn" => new Rect2(240, 110, 520, 380),
        _ => new Rect2(290, 120, 580, 380),
    };

    private void Begin(Mote m)
    {
        m.Age = 0f;
        m.Phase = _rng.RandfRange(0f, Mathf.Tau);
        if (_scene == "room_6.tscn")
        {
            m.Kind = _rng.RandiRange(0, Math.Max(0, _leafKinds - 1));
            m.Pos = new Vector2(_rng.RandfRange(-40f, 1080f), _rng.RandfRange(60f, 260f));
            m.Speed = new Vector2(_rng.RandfRange(6f, 20f), _rng.RandfRange(26f, 46f));
            m.Life = _rng.RandfRange(7f, 10f);
            m.Size = _rng.Randf() < 0.65f ? 2f : 3f;
        }
        else if (Panes.TryGetValue(_scene, out var panes))
        {
            m.Kind = _rng.RandiRange(0, panes.Length - 1);
            // Most of it is far away and faint; a little of it is close.
            bool close = _rng.Randf() < 0.28f;
            m.Size = close ? _rng.RandfRange(20f, 32f) : _rng.RandfRange(8f, 16f);
            float fall = close ? _rng.RandfRange(620f, 720f) : _rng.RandfRange(420f, 520f);
            float lean = -Slant * panes[m.Kind].Size.Y;
            m.Pos = new Vector2(_rng.RandfRange(panes[m.Kind].Position.X, panes[m.Kind].End.X + lean),
                panes[m.Kind].Position.Y - m.Size - _rng.RandfRange(0f, 40f));
            m.Speed = new Vector2(Slant * fall, fall);
            m.Life = (panes[m.Kind].Size.Y + m.Size + 50f) / fall;
        }
        else
        {
            var place = DustPlace();
            m.Pos = place.Position + new Vector2(_rng.Randf(), _rng.Randf()) * place.Size;
            m.Speed = new Vector2(_rng.RandfRange(-5f, 5f), _rng.RandfRange(-5f, 3f));
            m.Life = _rng.RandfRange(5f, 10f);
            m.Size = _rng.Randf() < 0.7f ? 2f : 3f;
        }
    }

    private static Fire Light(Vector2 foot, int columns, int rows, float slope, string painting)
    {
        var fire = new Fire
        {
            Base = foot, Columns = columns, Rows = rows, Slope = slope,
            Heat = new float[columns, rows], Hidden = new bool[columns, rows],
        };
        // The painted grate is nearly black; the flames stay behind it.
        if (GD.Load<Texture2D>(painting)?.GetImage() is { } picture)
        {
            if (picture.IsCompressed())
                picture.Decompress();
            for (int x = 0; x < columns; x++)
                for (int y = 0; y < rows; y++)
                {
                    Vector2 at = CellAt(fire, x, y) + new Vector2(Cell, Cell) / 2f;
                    var p = picture.GetPixel(
                        Mathf.Clamp((int)(at.X / 1152f * picture.GetWidth()), 0, picture.GetWidth() - 1),
                        Mathf.Clamp((int)(at.Y / 648f * picture.GetHeight()), 0, picture.GetHeight() - 1));
                    fire.Hidden[x, y] = Mathf.Max(p.R, Mathf.Max(p.G, p.B)) < 0.3f;
                }
        }
        for (int i = 0; i < 40; i++)
            Burn(fire, new RandomNumberGenerator());
        return fire;
    }

    private static Vector2 CellAt(Fire f, int x, int y) =>
        f.Base + new Vector2((x - f.Columns / 2f) * Cell,
            Mathf.Round((x - f.Columns / 2f) * f.Slope) * Cell - (y + 1) * Cell);

    private static void Burn(Fire f, RandomNumberGenerator rng)
    {
        for (int y = f.Rows - 1; y > 0; y--)
            for (int x = 0; x < f.Columns; x++)
            {
                int from = Mathf.Clamp(x + rng.RandiRange(-1, 1), 0, f.Columns - 1);
                float side = Mathf.Abs((x + 0.5f) / f.Columns * 2f - 1f);
                f.Heat[x, y] = Mathf.Max(0f, f.Heat[from, y - 1] -
                    rng.RandfRange(0f, 2.1f / f.Rows) * (1f + 1.6f * side * side));
            }
        for (int x = 0; x < f.Columns; x++)
        {
            float side = Mathf.Abs((x + 0.5f) / f.Columns * 2f - 1f);
            f.Heat[x, 0] = Mathf.Clamp((1f - side * side) * rng.RandfRange(0.85f, 1.2f), 0f, 1f);
        }
    }

    public void Step(float delta, bool frozen)
    {
        if (!frozen)
        {
            _time += delta;
            foreach (var m in _motes)
            {
                m.Age += delta;
                m.Pos += m.Speed * delta;
                if (m.Age >= m.Life)
                    Begin(m);
            }
            if (_fire != null)
            {
                _fireClock += delta;
                if (_fireClock >= 0.075)
                {
                    _fireClock = 0;
                    Burn(_fire, _rng);
                }
            }
        }
        if (_motes.Count > 0 || _fire != null)
            QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 view = GetViewportRect().Size;
        DrawSetTransform(Vector2.Zero, 0f, new Vector2(view.X / 1152f, view.Y / 648f));
        if (_fire != null)
            DrawFire(_fire);

        Panes.TryGetValue(_scene, out var panes);
        foreach (var m in _motes)
        {
            // Everything arrives and leaves by fading, never by an edge.
            float life = m.Age / Mathf.Max(m.Life, 0.01f);
            float fade = Mathf.Clamp(Mathf.Min(life, 1f - life) * 6f, 0f, 1f);
            if (_scene == "room_6.tscn")
            {
                var leaf = _leafKinds == 0 ? null : _leaves[m.Kind];
                if (leaf == null)
                    continue;
                float sway = Mathf.Sin(_time * 1.6f + m.Phase);
                Vector2 size = leaf.GetSize() * m.Size;
                Vector2 at = (m.Pos + new Vector2(sway * 16f, Mathf.Abs(sway) * -5f)).Round();
                // It turns over as it swings: seen from the other side.
                if (Mathf.Cos(_time * 1.6f + m.Phase) < 0f)
                    size.X = -size.X;
                DrawTextureRect(leaf, new Rect2(at, size), false, new Color(1f, 0.94f, 0.86f, 0.9f * fade));
            }
            else if (panes != null)
            {
                // Each streak is a slanted line of small blocks, cut off at
                // the edge of the glass and by whatever stands before it.
                var pane = panes[m.Kind];
                Fronts.TryGetValue(_scene, out var front);
                var colour = new Color(0.74f, 0.83f, 0.94f, m.Size > 18f ? 0.3f : 0.17f);
                for (float d = 0f; d < m.Size; d += 4f)
                {
                    float x = Mathf.Round((m.Pos.X + d * Slant) / 2f) * 2f;
                    float y = Mathf.Round((m.Pos.Y + d) / 4f) * 4f;
                    if (x < pane.Position.X || x + 2f > pane.End.X || y < pane.Position.Y ||
                        y + 4f > Mathf.Min(pane.End.Y, FrontAt(front, x, pane.End.Y)))
                        continue;
                    DrawRect(new Rect2(x, y, 2f, 4f), colour, true);
                }
            }
            else
            {
                float twinkle = 0.6f + 0.4f * Mathf.Sin(_time * 1.4f + m.Phase);
                var colour = _scene == "flashback_landing.tscn"
                    ? new Color(0.78f, 0.84f, 1f) : new Color(1f, 0.95f, 0.82f);
                DrawRect(new Rect2(m.Pos.Round(), new Vector2(m.Size, m.Size)),
                    new Color(colour, 0.42f * twinkle * fade), true);
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawFire(Fire f)
    {
        for (int x = 0; x < f.Columns; x++)
            for (int y = 0; y < f.Rows; y++)
            {
                float heat = f.Heat[x, y];
                if (heat < 0.16f || f.Hidden[x, y])
                    continue;
                Color c = heat > 0.78f ? new Color(1f, 0.93f, 0.62f)
                    : heat > 0.6f ? new Color(1f, 0.78f, 0.3f)
                    : heat > 0.42f ? new Color(0.98f, 0.56f, 0.14f)
                    : heat > 0.28f ? new Color(0.86f, 0.34f, 0.08f, 0.8f)
                    : new Color(0.62f, 0.18f, 0.05f, 0.45f);
                DrawRect(new Rect2(CellAt(f, x, y), new Vector2(Cell, Cell)), c, true);
            }
    }
}
