using System;
using Godot;
using System.Threading.Tasks;

/// <summary>
/// Opening title sequence. Skippable with any click / Space / Enter / Esc
/// (after a short grace period), with a visible Skip button in the corner.
/// It ends on the title: the house at night, and its six windows lighting up
/// one after the other, one for each fragment.
/// Music goes through AudioManager so it crossfades into the menu theme
/// instead of hard-cutting between two throwaway players.
/// </summary>
public partial class IntroCinematic : Control
{
	private const float BaseViewportWidth = 1152f;
	private const float BaseViewportHeight = 648f;
	private const int BaseIntroFontSize = 36;
	private const float BaseIntroMinimumWidth = 900f;
	private const string MainMenuScenePath = "res://scenes/ui/main_menu.tscn";

	private ColorRect _blackBg;
	private Label _introText;
	private Control _title;
	private TextureRect _titleWords;
	private AmbientParticles _titleRain;
	private readonly TextureRect[] _windows = new TextureRect[6];

	// Where the six windows are in title_house_*.png, in the order they light:
	// downstairs, upstairs, and the little one in the roof last.
	private static readonly Rect2[] WindowRects =
	[
		new(441, 507, 42, 54), new(684, 507, 42, 54), new(441, 402, 42, 51),
		new(684, 402, 42, 51), new(558, 402, 42, 54), new(561, 315, 36, 39),
	];
	private Button _skipButton;

	private bool _finished;
	private ulong _startedMsec;

	public override void _Ready()
	{
		_blackBg = GetNode<ColorRect>("BlackBG");
		_introText = GetNode<Label>("IntroText");

		AudioManager.Instance?.StopAmbience();
		// 70% linear gain for the opening cutscene's background score.
		AudioManager.Instance?.PlayMusic(AudioManager.MusicIntro, Mathf.LinearToDb(0.7f), 1.6f);

		ConfigureFullscreenRect(_blackBg, new Color(0, 0, 0, 1), 0);
		_introText.ZIndex = 1;
		GetViewport().SizeChanged += ApplyTypographyScale;

		_introText.Modulate = new Color(1, 1, 1, 0);
		BuildTitle();

		BuildSkipButton();
		ApplyTypographyScale();
		_startedMsec = Time.GetTicksMsec();

		_ = RunSequence();
	}

	public override void _ExitTree()
	{
		if (GetViewport() != null)
		{
			GetViewport().SizeChanged -= ApplyTypographyScale;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (_finished)
			return;

		// Grace period so the click that launched the game can't skip the intro.
		if (Time.GetTicksMsec() - _startedMsec < 900)
			return;

		bool skip = (@event is InputEventMouseButton mb && mb.Pressed)
					|| (@event is InputEventKey key && key.Pressed && !key.Echo &&
						key.Keycode is Key.Space or Key.Enter or Key.Escape or Key.KpEnter);

		if (skip)
			Finish();
	}

	public override void _Process(double delta)
	{
		if (_title?.Visible == true)
			_titleRain?.Step((float)delta, Settings.ReduceMotionOrDefault());
		if (_skipButton == null || _finished)
			return;

		// The Skip button drifts in after a couple of seconds, then breathes.
		ulong elapsed = Time.GetTicksMsec() - _startedMsec;
		float target = elapsed > 2200
			? (Settings.ReduceMotionOrDefault() ? 0.9f : 0.8f + 0.15f * (float)Math.Sin(Time.GetTicksMsec() / 600.0))
			: 0f;
		var m = _skipButton.Modulate;
		m.A = Mathf.MoveToward(m.A, target, (float)delta * 0.6f);
		_skipButton.Modulate = m;
	}

	private void BuildSkipButton()
	{
		_skipButton = new Button
		{
			Name = "SkipButton",
			Text = "Skip",
			ZIndex = 4,
			AnchorLeft = 1,
			AnchorTop = 1,
			AnchorRight = 1,
			AnchorBottom = 1,
			OffsetLeft = -176,
			OffsetTop = -66,
			OffsetRight = -30,
			OffsetBottom = -22,
			FocusMode = FocusModeEnum.None,
			Modulate = new Color(1, 1, 1, 0),
		};
		var font = GD.Load<FontFile>("res://assets/fonts/CormorantGaramond-VariableFont_wght.ttf");
		if (font != null)
			_skipButton.AddThemeFontOverride("font", font);
		_skipButton.AddThemeFontSizeOverride("font_size", 22);
		_skipButton.AddThemeColorOverride("font_color", new Color(0.92f, 0.88f, 0.8f));
		_skipButton.AddThemeColorOverride("font_hover_color", new Color(1f, 0.97f, 0.9f));

		var normal = new StyleBoxFlat
		{
			BgColor = new Color(0.08f, 0.07f, 0.06f, 0.55f),
			BorderColor = new Color(0.85f, 0.8f, 0.7f, 0.4f),
		};
		normal.SetBorderWidthAll(1);
		normal.SetCornerRadiusAll(4);
		normal.SetContentMarginAll(8);
		var hover = new StyleBoxFlat
		{
			BgColor = new Color(0.85f, 0.78f, 0.62f, 0.22f),
			BorderColor = new Color(0.92f, 0.87f, 0.76f, 0.75f),
		};
		hover.SetBorderWidthAll(1);
		hover.SetCornerRadiusAll(4);
		hover.SetContentMarginAll(8);
		_skipButton.AddThemeStyleboxOverride("normal", normal);
		_skipButton.AddThemeStyleboxOverride("hover", hover);
		_skipButton.AddThemeStyleboxOverride("pressed", hover);
		_skipButton.AddThemeStyleboxOverride("focus", hover);

		_skipButton.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -10f);
		_skipButton.Pressed += () =>
		{
			AudioManager.Play(Sfx.UiClick, -6f);
			Finish();
		};
		AddChild(_skipButton);
	}

	private async Task RunSequence()
	{
		try
		{
			await Wait(2.0f);
			if (_finished) return;

			await ShowLine("Memory is not a recording.", 1.2f, 2.0f, 1.0f);
			if (_finished) return;

			await ShowLine("It is a story we tell ourselves about the things that hurt.", 1.6f, 2.0f, 1.0f);
			if (_finished) return;

			await ShowLine("Every night, Mara Voss goes home in her dreams.", 1.4f, 2.2f, 1.0f);
			if (_finished) return;

			await ShowLine("Home is a warm old house in a town called Eldfen. She grew up there.", 1.4f, 2.2f, 1.0f);
			if (_finished) return;

			await ShowLine("It has seven rooms. Each one holds a piece of something that happened.", 1.4f, 2.2f, 1.0f);
			if (_finished) return;

			await ShowLine("Some of what they show you is true. Some of it is only nicer than the truth.", 1.4f, 2.0f, 1.0f);
			if (_finished) return;

			await ShowLine("You are not Mara Voss.", 1.0f, 1.0f, 0.8f);
			if (_finished) return;

			await ShowLine("You are the part of her that knows something is wrong.", 1.4f, 1.0f, 1.0f);
			if (_finished) return;

			await ShowTitle();
			if (_finished) return;

			Finish();
		}
		catch (Exception)
		{
			// Scene was freed mid-sequence (skip). Nothing to clean up.
		}
	}

	private void BuildTitle()
	{
		_title = new Control { Name = "Title", Visible = false, ZIndex = 2, MouseFilter = MouseFilterEnum.Ignore };
		_title.SetAnchorsPreset(LayoutPreset.FullRect);
		_title.Modulate = new Color(1, 1, 1, 0);
		AddChild(_title);

		_title.AddChild(Picture("res://assets/images/rooms/title_house_dark.png", new Rect2(0, 0, 1152, 648)));
		var lit = GD.Load<Texture2D>("res://assets/images/rooms/title_house_lit.png");
		var glow = GD.Load<Texture2D>("res://assets/images/ambient/glow.png");
		for (int i = 0; i < WindowRects.Length; i++)
		{
			Rect2 pane = WindowRects[i].Grow(6f);
			var window = Picture(null, pane);
			window.Texture = new AtlasTexture { Atlas = lit, Region = pane };
			window.Modulate = new Color(1, 1, 1, 0);
			var halo = Picture(null, new Rect2(-54, -54, pane.Size.X + 108, pane.Size.Y + 108));
			halo.Texture = glow;
			halo.Modulate = new Color(1f, 0.76f, 0.36f, 0.3f);
			window.AddChild(halo);
			_title.AddChild(window);
			_windows[i] = window;
		}
		_titleRain = new AmbientParticles { Name = "TitleRain" };
		_title.AddChild(_titleRain);
		_titleRain.Enter("intro_cinematic.tscn");

		_titleWords = Picture("res://assets/images/ui/title_words.png", new Rect2(273, 12, 606, 189));
		_titleWords.Modulate = new Color(1, 1, 1, 0);
		_title.AddChild(_titleWords);
	}

	private static TextureRect Picture(string path, Rect2 place) => new()
	{
		Texture = path == null ? null : GD.Load<Texture2D>(path),
		Position = place.Position,
		Size = place.Size,
		ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
		StretchMode = TextureRect.StretchModeEnum.Scale,
		TextureFilter = TextureFilterEnum.Nearest,
		MouseFilter = MouseFilterEnum.Ignore,
	};

	/// <summary>The dark house first, then a light in every window, then its name.</summary>
	private async Task ShowTitle()
	{
		_title.Visible = true;
		await FadeAlpha(_title, 1f, 1.4f);
		for (int i = 0; i < _windows.Length; i++)
		{
			if (_finished) return;
			if (i == _windows.Length - 1)
			{
				await Wait(0.35f);
				if (_finished) return;
				_ = FadeAlpha(_titleWords, 1f, 1.1f);
			}
			AudioManager.Play(Sfx.WordChime, -14f, 0.7f + i * 0.09f);
			await FadeAlpha(_windows[i], 1f, 0.34f);
		}
		await Wait(3.2f);
		if (_finished) return;

		// Every light goes out again, except the one in the roof.
		for (int i = 0; i < _windows.Length - 1; i++)
			_ = FadeAlpha(_windows[i], 0f, 0.5f);
		await Wait(1.1f);
		await FadeAlpha(_title, 0f, 1f);
	}

	private void Finish()
	{
		if (_finished)
			return;
		_finished = true;

		// Hand off to the Main Menu; AudioManager crossfades the score.
		GetTree().ChangeSceneToFile(MainMenuScenePath);
	}

	private static void ConfigureFullscreenRect(ColorRect rect, Color color, int zIndex)
	{
		rect.SetAnchorsPreset(LayoutPreset.FullRect);
		rect.OffsetLeft = 0;
		rect.OffsetTop = 0;
		rect.OffsetRight = 0;
		rect.OffsetBottom = 0;
		rect.Color = color;
		rect.ZIndex = zIndex;
		// Never swallow clicks: the any-input skip (and the button) must see them.
		rect.MouseFilter = MouseFilterEnum.Ignore;
	}

	private void ApplyTypographyScale()
	{
		var viewportSize = GetViewportRect().Size;
		if (viewportSize.X <= 0 || viewportSize.Y <= 0)
			return;

		var scaleX = viewportSize.X / BaseViewportWidth;
		var scaleY = viewportSize.Y / BaseViewportHeight;
		var scale = Mathf.Clamp(Mathf.Min(scaleX, scaleY), 0.75f, 1.75f);

		_introText.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(BaseIntroFontSize * scale));
		_introText.CustomMinimumSize = new Vector2(BaseIntroMinimumWidth * scale, _introText.CustomMinimumSize.Y);
	}

	private async Task ShowLine(string text, float fadeInDuration, float holdDuration, float fadeOutDuration)
	{
		_introText.Text = text;
		await FadeAlpha(_introText, 1.0f, fadeInDuration);
		await Wait(holdDuration);
		await FadeAlpha(_introText, 0.0f, fadeOutDuration);
	}

	private async Task FadeAlpha(CanvasItem item, float targetAlpha, float duration)
	{
		if (_finished)
			return;
		var tween = CreateTween();
		tween.TweenProperty(item, "modulate:a", targetAlpha, duration);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	private async Task Wait(float seconds)
	{
		if (_finished)
			return;
		await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
	}
}
