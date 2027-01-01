using System.Collections.Generic;
using Godot;

public partial class MainMenu : Control
{
	[Export(PropertyHint.File, "*.tscn")]
	public string StartScenePath { get; set; } = "res://scenes/managers/game_manager.tscn";

	[Export]
	public NodePath StartButtonPath { get; set; } = "Center/MarginContainer/VBox/StartButton";

	[Export]
	public NodePath ContinueButtonPath { get; set; } = "SubViewportContainer/SubViewport/Center/MarginContainer/VBox/ContinueButton";

	[Export]
	public NodePath FullStoryButtonPath { get; set; } = "Center/MarginContainer/VBox/FullStoryButton";

	[Export]
	public NodePath AboutButtonPath { get; set; } = "Center/MarginContainer/VBox/AboutButton";

	[Export]
	public NodePath QuitButtonPath { get; set; } = "Center/MarginContainer/VBox/QuitButton";

	[Export]
	public NodePath FullStoryModalPath { get; set; } = "SubViewportContainer/SubViewport/FullStoryModal";

	[Export]
	public NodePath AboutModalPath { get; set; } = "SubViewportContainer/SubViewport/AboutModal";

	[ExportGroup("Full Story")]
	[Export]
	public string FullStoryTitle { get; set; } = "The Story";

	[ExportGroup("About")]
	[Export]
	public string AboutTitle { get; set; } = "About";

	[Export(PropertyHint.MultilineText)]
	public string AboutBody { get; set; } = "";

	private BaseButton _startButton;
	private BaseButton _continueButton;
	private BaseButton _loadButton;
	private BaseButton _fullStoryButton;
	private BaseButton _aboutButton;
	private BaseButton _howToPlayButton;
	private BaseButton _settingsButton;
	private BaseButton _quitButton;
	private InfoModal _fullStoryModal;
	private InfoModal _aboutModal;
	private TextureRect _menuBackground;
	private AmbientParticles _menuRain;
	private TextureRect _menuSteam;
	private readonly RandomNumberGenerator _flickerRng = new();
	private double _flickerCountdown = 9.5;
	private double _flickerPhaseTimer;
	private int _flickerPulsesRemaining;
	private bool _flickerDim;
	private float _flickerBrightness = 1f;
	private readonly Texture2D[] _menuSteamTextures = new Texture2D[3];
	private double _menuFxTime;
	private static readonly int[] MenuFxPingPong = { 0, 1, 2, 1 };

	private const string MenuColumn = "SubViewportContainer/SubViewport/Center/MarginContainer/VBox/";

	public override void _Ready()
	{
		// However the game got back here, no line follows it to the menu.
		Dialogue.CancelAll();

		_startButton = ResolveButton(StartButtonPath, "StartButton",
			"Center/MarginContainer/VBox/StartButton",
			"Center/VBox/StartButton");
		_continueButton = ResolveButton(ContinueButtonPath, "ContinueButton",
			"SubViewportContainer/SubViewport/Center/MarginContainer/VBox/ContinueButton");
		_fullStoryButton = ResolveButton(FullStoryButtonPath, "FullStoryButton",
			"Center/MarginContainer/VBox/FullStoryButton",
			"Center/VBox/FullStoryButton");
		_aboutButton = ResolveButton(AboutButtonPath, "AboutButton",
			"Center/MarginContainer/VBox/AboutButton",
			"Center/VBox/AboutButton");
		_quitButton = ResolveButton(QuitButtonPath, "QuitButton",
			"Center/MarginContainer/VBox/QuitButton",
			"Center/VBox/QuitButton");

		_howToPlayButton = ResolveButton(MenuColumn + "HowToPlayButton", "HowToPlayButton");
		_settingsButton = ResolveButton(MenuColumn + "SettingsButton", "SettingsButton");

		_fullStoryModal = GetNodeOrNull<InfoModal>(FullStoryModalPath);
		if (_fullStoryModal == null)
			Logger.Error("MainMenu could not find FullStoryModal at: ", FullStoryModalPath);

		_aboutModal = GetNodeOrNull<InfoModal>(AboutModalPath);
		if (_aboutModal == null)
			Logger.Error("MainMenu could not find AboutModal at: ", AboutModalPath);

		if (_startButton == null)
			Logger.Error("MainMenu could not find StartButton at Center/VBox/StartButton.");
		else
			_startButton.Pressed += OnStartPressed;

		if (_continueButton == null)
			Logger.Error("MainMenu could not find ContinueButton.");
		else
		{
			_continueButton.Pressed += OnContinuePressed;
		}
		_loadButton = ResolveButton(MenuColumn + "LoadButton", "LoadButton");
		if (_loadButton != null)
			_loadButton.Pressed += () => GameUI.Instance?.OpenSlots(GameUI.SlotMode.Load);
		ShowSavedGameButtons();
		SaveSlots.Changed += ShowSavedGameButtons;

		if (_fullStoryButton == null)
			Logger.Error("MainMenu could not find FullStoryButton at Center/VBox/FullStoryButton.");
		else
			_fullStoryButton.Pressed += OnFullStoryPressed;

		if (_aboutButton == null)
			Logger.Error("MainMenu could not find AboutButton at Center/VBox/AboutButton.");
		else
			_aboutButton.Pressed += OnAboutPressed;

		// Both open panels that belong to GameUI, shared with the pause menu.
		if (_howToPlayButton != null)
			_howToPlayButton.Pressed += () => GameUI.Instance?.OpenTutorial();
		if (_settingsButton != null)
			_settingsButton.Pressed += () => GameUI.Instance?.OnSettingsButtonPressed();

		if (_quitButton == null)
			Logger.Error("MainMenu could not find QuitButton at Center/VBox/QuitButton.");
		else
			_quitButton.Pressed += OnQuitPressed;

		foreach (var b in new[] { _startButton, _continueButton, _loadButton, _fullStoryButton, _howToPlayButton,
			_settingsButton, _aboutButton, _quitButton })
		{
			TightenMenuButton(b);
			HookButtonSounds(b);
			LightWhenChosen(b);
		}
		_flickerRng.Randomize();
		_flickerCountdown = _flickerRng.RandfRange(7.5f, 14f);
		BuildMenuAtmosphere();

		// Nothing is chosen until the player chooses it: no word is lit when
		// the menu opens. The first arrow key lights one (see _Input).

		// Music is owned by AudioManager now (buses, volume settings, looping,
		// crossfades) instead of a throwaway per-scene player.
		AudioManager.Instance?.StopAmbience();
		AudioManager.Instance?.PlayMusic(AudioManager.MusicMenu, -7f, 1.4f);
	}

	public override void _ExitTree() => SaveSlots.Changed -= ShowSavedGameButtons;

	/// <summary>Continue and Load Game are only there when something is saved.</summary>
	private void ShowSavedGameButtons()
	{
		bool saved = SaveSlots.AnySaved;
		if (_continueButton != null)
			_continueButton.Visible = saved;
		if (_loadButton != null)
			_loadButton.Visible = saved;
	}

	public override void _Process(double delta)
	{
		ApplyMenuUiScale();
		if (_menuRain == null || _menuSteam == null)
		{
			UpdateMalfunctionFlicker(delta);
			return;
		}

		if (!Settings.ReduceMotionOrDefault())
			_menuFxTime += delta;

		_menuRain.Step((float)delta, Settings.ReduceMotionOrDefault());

		int steamFrame = MenuFxPingPong[(int)((_menuFxTime + 0.37) * 4.0) % MenuFxPingPong.Length];
		Texture2D steamTexture = _menuSteamTextures[steamFrame];
		if (steamTexture != null)
			_menuSteam.Texture = steamTexture;

		float steamAlpha = 0.52f + 0.08f * Mathf.Sin((float)_menuFxTime * 1.3f);
		_menuSteam.Modulate = new Color(1f, 1f, 1f, steamAlpha);
		UpdateMalfunctionFlicker(delta);
	}

	/// <summary>Rare, brief, uneven dips in the room behind the menu;
	/// the buttons stay steady so the effect reads as a failing lamp.</summary>
	private void UpdateMalfunctionFlicker(double delta)
	{
		if (_menuBackground == null)
			return;

		if (Settings.ReduceMotionOrDefault())
		{
			_flickerPulsesRemaining = 0;
			_flickerDim = false;
			_flickerBrightness = 1f;
			ApplyMenuLightLevel();
			return;
		}

		if (_flickerPulsesRemaining <= 0)
		{
			_flickerCountdown -= delta;
			if (_flickerCountdown <= 0d)
			{
				_flickerPulsesRemaining = _flickerRng.RandiRange(2, 3);
				_flickerPhaseTimer = 0d;
				_flickerCountdown = _flickerRng.RandfRange(8f, 16f);
			}
		}

		if (_flickerPulsesRemaining > 0)
		{
			_flickerPhaseTimer -= delta;
			if (_flickerPhaseTimer <= 0d)
			{
				if (_flickerDim)
				{
					_flickerBrightness = 1f;
					_flickerDim = false;
					_flickerPulsesRemaining--;
					_flickerPhaseTimer = _flickerRng.RandfRange(0.045f, 0.11f);
				}
				else
				{
					_flickerBrightness = _flickerRng.RandfRange(0.42f, 0.72f);
					_flickerDim = true;
					_flickerPhaseTimer = _flickerRng.RandfRange(0.035f, 0.08f);
				}
			}
		}
		ApplyMenuLightLevel();
	}

	private void ApplyMenuLightLevel()
	{
		_menuBackground.Modulate = new Color(_flickerBrightness, _flickerBrightness,
			_flickerBrightness, 1f);
		if (_menuRain != null)
			_menuRain.Modulate = new Color(_flickerBrightness, _flickerBrightness, _flickerBrightness);
		SetAtmosphereBrightness(_menuSteam);
	}

	private void SetAtmosphereBrightness(TextureRect element)
	{
		if (element == null)
			return;
		Color current = element.Modulate;
		element.Modulate = new Color(_flickerBrightness, _flickerBrightness,
			_flickerBrightness, current.A);
	}

	private void ApplyMenuUiScale()
	{
		ApplyCenteredScale(_fullStoryModal?.GetNodeOrNull<Control>("Panel"));
		ApplyCenteredScale(_aboutModal?.GetNodeOrNull<Control>("Panel"));
	}

	private static void ApplyCenteredScale(Control control)
	{
		if (control == null || control.Size.X <= 0f || control.Size.Y <= 0f)
			return;
		control.PivotOffset = control.Size * 0.5f;
		control.Scale = new Vector2(0.92f, 0.92f);
	}

	private void BuildMenuAtmosphere()
	{
		for (int i = 0; i < 3; i++)
		{
			_menuSteamTextures[i] = GD.Load<Texture2D>($"res://assets/images/ambient/steam_{i}.png");
		}

		var background = GetNodeOrNull<TextureRect>("SubViewportContainer/SubViewport/Background");
		_menuBackground = background;
		Node parent = background?.GetParent();
		if (background == null || parent == null)
		{
			Logger.Warning("[MainMenu] Background not found; menu rain/steam skipped.");
			return;
		}

		int insertIndex = background.GetIndex() + 1;
		// Window glass measured from the 1677x938 source and mapped into the
		// 1152x648 menu viewport. Rain stops above the desk/books.
		_menuRain = new AmbientParticles { Name = "MenuRain" };
		parent.AddChild(_menuRain);
		parent.MoveChild(_menuRain, insertIndex++);
		_menuRain.Enter("main_menu.tscn");
		// Coffee surface maps to about (979,448) in the menu viewport.
		// Keep the plume's base at that surface (268 + 180 = 448), but let
		// it reach noticeably higher than the first, shorter placement.
		_menuSteam = MakeMenuFxRect(parent, insertIndex, "MenuSteam", _menuSteamTextures[0],
			new Rect2(955f, 268f, 63f, 180f), new Color(1f, 1f, 1f, 0.52f));
	}

	private static TextureRect MakeMenuFxRect(Node parent, int insertIndex, string name,
		Texture2D texture, Rect2 rect, Color modulate)
	{
		var fx = new TextureRect
		{
			Name = name,
			Texture = texture,
			Position = rect.Position,
			Size = rect.Size,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale,
			TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			Modulate = modulate,
		};
		parent.AddChild(fx);
		parent.MoveChild(fx, Mathf.Clamp(insertIndex, 0, parent.GetChildCount() - 1));
		return fx;
	}

	private static void TightenMenuButton(BaseButton button)
	{
		// The scene's buttons previously used horizontal Expand/Fill inside
		// the menu column, so hover fired far beyond the painted button.
		// Keep their original left-side placement, but use the *resting*
		// label as the hitbox: the hover art is wider because a key appears
		// beside the words, and that not-yet-visible key must not be
		// hoverable empty space. Keep (top-left) preserves the labels' left
		// edge and lets the wider hover/pressed art extend to the right.
		if (button is not TextureButton textureButton)
			return;

		textureButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
		textureButton.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
		// IgnoreTextureSize stops the wider hover texture from enlarging
		// the control's own minimum size; CustomMinimumSize below supplies
		// the resting label's exact bounds instead.
		textureButton.IgnoreTextureSize = true;
		textureButton.StretchMode = TextureButton.StretchModeEnum.Keep;

		Vector2 minSize = textureButton.TextureNormal?.GetSize() ?? Vector2.Zero;
		if (minSize != Vector2.Zero)
			textureButton.CustomMinimumSize = minSize;
	}

	/// <summary>One key, on one word: the mouse and the arrow keys move the
	/// same highlight.</summary>
	private static void LightWhenChosen(BaseButton button)
	{
		if (button is not TextureButton word)
			return;
		var resting = word.TextureNormal;
		word.FocusEntered += () => word.TextureNormal = word.TextureHover;
		word.FocusExited += () => word.TextureNormal = resting;
		word.MouseEntered += () => word.GrabFocus();
		word.MouseExited += () => word.ReleaseFocus();
	}

	/// <summary>Arrow keys and Tab need a word to start from.</summary>
	public override void _Input(InputEvent @event)
	{
		if (_startButton == null || GetTree().Paused ||
			_startButton.GetViewport().GuiGetFocusOwner() != null ||
			GameUI.Instance?.IsBlockingOverlayOpen() == true ||
			_fullStoryModal?.Visible == true || _aboutModal?.Visible == true)
			return;
		if (!@event.IsActionPressed("ui_down") && !@event.IsActionPressed("ui_up") &&
			!@event.IsActionPressed("ui_focus_next"))
			return;
		(_continueButton?.Visible == true ? _continueButton : _startButton).GrabFocus();
		GetViewport().SetInputAsHandled();
	}

	private static void HookButtonSounds(BaseButton button)
	{
		if (button == null)
			return;
		button.MouseEntered += () => AudioManager.Play(Sfx.UiHover, -8f);
		button.Pressed += () => AudioManager.Play(Sfx.UiClick, -4f);
	}


	private void OnFullStoryPressed()
	{
		if (_fullStoryModal == null)
			return;

		// The journal's pages live in code so the story told here is the
		// story the finished game tells — room for room, scene for scene —
		// and every page carries the picture of the place it is about.
		_fullStoryModal.OpenBook(FullStoryTitle, BuildFullStoryPages());
	}

	private void OnAboutPressed()
	{
		if (_aboutModal == null)
			return;

		_aboutModal.OpenBook(AboutTitle, BuildAboutPages());
	}

	private static List<InfoModal.BookPage> BuildFullStoryPages()
	{
		return new List<InfoModal.BookPage>
		{
			new InfoModal.BookPage("Every Night", "Mara Voss is thirty-four, and she has not slept well in months.\n\nEvery night she dreams of the house she grew up in. It is warm, and everything is just how she left it. Well, almost everything.", "res://assets/images/rooms/main_menu.png"),
			new InfoModal.BookPage("Six Fragments", "Six pieces of one day are hidden in the house. Find them, and put them in the right order.\n\nLook closely. The house does not want you to notice some things.", "res://assets/images/ui/slots/kitchen.png"),
		};
	}

	/// <summary>The About text stays the exported document; it is simply
	/// bound into the same journal — short standing lines become page
	/// headings, paragraphs are gathered a page at a time, and each page
	/// is pictured with a scene its words are nearest to.</summary>
	private List<InfoModal.BookPage> BuildAboutPages()
	{
		string[] artCycle =
		{
			"res://assets/images/rooms/main_menu.png",
			"res://assets/images/ui/slots/kitchen.png",
			"res://assets/images/rooms/maras_bedroom.png",
			"res://assets/images/rooms/garden.png",
			"res://assets/images/rooms/apartment_now.png",
			"res://assets/images/rooms/last_room.png",
		};

		var pages = new List<InfoModal.BookPage>();
		string heading = string.Empty;
		string body = string.Empty;

		void Flush()
		{
			if (body.Trim().Length == 0 && heading.Length == 0)
				return;
			string text = body.Trim();
			string lower = text.ToLowerInvariant();
			string art = artCycle[pages.Count % artCycle.Length];
			if (lower.Contains("corrupt"))
				art = "res://assets/images/rooms/maras_bedroom.png";
			else if (lower.Contains("verb") || lower.Contains("echo")
				|| lower.Contains("anchor") || lower.Contains("release"))
				art = "res://assets/images/rooms/last_room.png";
			pages.Add(new InfoModal.BookPage(heading, text, art));
			heading = string.Empty;
			body = string.Empty;
		}

		foreach (var raw in (AboutBody ?? string.Empty)
			.Split(new[] { "\n\n" }, System.StringSplitOptions.None))
		{
			string para = raw.Trim();
			if (para.Length == 0)
				continue;
			bool isHeading = !para.Contains("\n") && para.Length <= 42
				&& !para.EndsWith(".") && !para.EndsWith(":");
			if (isHeading)
			{
				Flush();
				heading = para;
				continue;
			}
			if (body.Length > 0 && body.Length + para.Length > 230)
				Flush();
			body = body.Length == 0 ? para : body + "\n\n" + para;
		}
		Flush();

		if (pages.Count == 0)
			pages.Add(new InfoModal.BookPage(string.Empty, AboutBody ?? string.Empty, artCycle[0]));
		return pages;
	}

	private BaseButton ResolveButton(NodePath configuredPath, string logicalName, params string[] fallbackPaths)
	{
		BaseButton button = null;

		if (configuredPath != null && !configuredPath.IsEmpty)
			button = GetNodeOrNull<BaseButton>(configuredPath);

		if (button != null)
			return button;

		foreach (var fallback in fallbackPaths)
		{
			button = GetNodeOrNull<BaseButton>(fallback);
			if (button != null)
				return button;
		}

		Logger.Error("MainMenu could not find ", logicalName, ". Tried: ", configuredPath, " and fallbacks.");
		return null;
	}

	private void OnStartPressed()
	{
		if (string.IsNullOrWhiteSpace(StartScenePath))
		{
			Logger.Error("MainMenu StartScenePath is empty.");
			return;
		}

		// A new game takes over the autosave. Saves made by hand are safe.
		if (SaveSlots.Exists(SaveSlots.AutoSlot) && Settings.AutoSaveOrDefault() && GameUI.Instance != null)
		{
			GameUI.Instance.ShowConfirm(
				"Start a new game? It will replace the game in Slot 1, where the autosave goes.",
				StartNewGame,
				"Yes, Start",
				"Cancel");
			return;
		}

		StartNewGame();
	}

	private void StartNewGame()
	{
		Logger.Info("Starting new game; changing scene to: ", StartScenePath);
		GameState.Instance?.NewGame();
		AudioManager.Instance?.StopMusic(0.5f);
		LeaveMenu();
	}

	/// <summary>Continue goes on with whichever game was saved last.</summary>
	private void OnContinuePressed()
	{
		if (GameState.Instance?.PrepareContinue(SaveSlots.Latest) != true)
		{
			Logger.Warning("Continue requested but the save could not be loaded; showing the slots instead.");
			GameUI.Instance?.OpenSlots(GameUI.SlotMode.Load);
			return;
		}

		Logger.Info("Continuing preserved memory; changing scene to: ", StartScenePath);
		AudioManager.Instance?.StopMusic(0.5f);
		LeaveMenu();
	}

	/// <summary>Once the key or click that asked for it is done with: the menu
	/// must not go while it is still being handled inside it.</summary>
	private void LeaveMenu() =>
		GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, StartScenePath);

	private void OnQuitPressed()
	{
		if (GameUI.Instance != null)
		{
			GameUI.Instance.ShowConfirm(
				"Are you sure you want to quit?",
				QuitGame,
				"Exit",
				"Stay");
			return;
		}

		// The confirmation UI is an autoload in normal play. Keep the
		// quit action safe if the menu is ever run on its own in-editor.
		var confirmation = new ConfirmationDialog
		{
			Title = "Quit Game",
			DialogText = "Are you sure you want to quit?",
		};
		confirmation.Confirmed += QuitGame;
		AddChild(confirmation);
		confirmation.PopupCentered();
	}

	private void QuitGame()
	{
		Logger.Info("Quitting game from main menu.");
		Settings.Instance?.Save();
		// Let go of everything already dropped before the engine shuts down
		// underneath it; otherwise closing can, rarely, end in a crash.
		System.GC.Collect();
		System.GC.WaitForPendingFinalizers();
		GetTree().Quit();
	}
}
