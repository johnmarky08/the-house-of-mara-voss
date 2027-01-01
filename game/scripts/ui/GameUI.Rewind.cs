using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// What a retry after the Hollow Ending looks like: the cracks close, the
/// places Mara came through go by backwards in black and white, and she is
/// back at an earlier moment. GameState decides how far.
/// </summary>
public partial class GameUI
{
    private TextureRect _rewindPicture;
    private Label _rewindLabel;

    private const string GreyShader = """
        shader_type canvas_item;
        uniform float tear = 0.0;
        void fragment() {
            vec2 uv = UV;
            float band = floor(uv.y * 54.0);
            uv.x += (fract(sin(band * 91.7 + floor(TIME * 14.0) * 13.1) * 4375.5) - 0.5) * tear;
            float grey = dot(texture(TEXTURE, uv).rgb, vec3(0.3, 0.59, 0.11));
            COLOR = vec4(vec3(grey * (0.9 - 0.12 * mod(band, 2.0))), COLOR.a);
        }
        """;

    private void BuildRewind()
    {
        _rewindPicture = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = new Shader { Code = GreyShader } },
            Visible = false,
        };
        _rewindPicture.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _shatterRoot.AddChild(_rewindPicture);
        // Over the black, under the cracks and the words.
        _shatterRoot.MoveChild(_rewindPicture, _shatterBlack.GetIndex() + 1);

        _rewindLabel = MakeLabel(string.Empty, 34, new Color(0.96f, 0.96f, 0.96f));
        _rewindLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _rewindLabel.AnchorRight = 1f;
        _rewindLabel.AnchorTop = _rewindLabel.AnchorBottom = 1f;
        _rewindLabel.OffsetTop = -130;
        _rewindLabel.OffsetBottom = -80;
        _rewindLabel.AddThemeConstantOverride("outline_size", 10);
        _rewindLabel.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.9f));
        _rewindLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _shatterRoot.AddChild(_rewindLabel);
    }

    private static string RewindWords(int retries) => retries switch
    {
        1 => "The memory goes back a little...",
        2 => "The memory goes back further...",
        _ => "The memory goes back further still...",
    };

    private async Task PlayRewindAsync(List<string> places)
    {
        bool calm = Settings.ReduceMotionOrDefault();
        _rewindLabel.Text = "<<  " + RewindWords(GameState.Instance?.Retries ?? 1);
        var grey = (ShaderMaterial)_rewindPicture.Material;
        grey.SetShaderParameter("tear", calm ? 0f : 0.05f);

        // At least two pictures, and never longer than about three seconds.
        float each = Mathf.Clamp(2.6f / Mathf.Max(places.Count, 1), 0.28f, 0.9f);
        float cracks = _shatterCracks?.Fracture ?? 0f;
        for (int i = 0; i < places.Count; i++)
        {
            _rewindPicture.Texture = GD.Load<Texture2D>(SlotPicture(places[i]));
            _rewindPicture.Visible = true;
            _shatterCracks?.SetFracture(cracks * (1f - (i + 1f) / places.Count));
            AudioManager.Play(Sfx.PageTurn, -9f, 1.35f - 0.5f * i / places.Count);
            AudioManager.Play(Sfx.ClockTick, -6f, 0.7f);
            await ShatterTimer(each);
        }
        _rewindPicture.Visible = false;
        _rewindLabel.Text = string.Empty;
    }

    /// <summary>Opens the place the run went back to, behind the black.</summary>
    private async Task OpenRewoundScene(string scene)
    {
        Dialogue.CancelAll();
        ForgetHeldMoments();
        Dialogue.EndPanic();
        SceneManager.ChangeSceneDirect(scene);
        for (int i = 0; i < 600 && SceneManager.IsChanging; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
