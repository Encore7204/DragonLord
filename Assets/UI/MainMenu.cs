using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Title screen: play, difficulty, settings and quit. Put on an empty object in the MainMenu scene.
public class MainMenu : MonoBehaviour
{
    [Header("Scenes")]
    public string gameScene = "SampleScene";

    [Header("Look")]
    public string gameTitle = "DRAGONLORD";
    public string subtitle = "Command your dragon in High Valyrian";
    [Tooltip("Optional background image, e.g. a screenshot of the game. Leave empty for a plain background.")]
    public Sprite background;
    public string credits = "Made by Mann Mistry";
    public string version = "v1.0";

    [Header("Audio")]
    public AudioClip menuMusic;
    [Range(0f, 1f)] public float musicVolume = 0.5f;

    private static readonly string[] DifficultyNames = { "EASY", "NORMAL", "HARD" };
    private static readonly string[] DifficultyDescriptions =
    {
        "First flight. A hardier dragon, drowsy guards and sheep that never see the fire coming.\nKeyboard shortcuts work alongside your voice, and you can read the AI's thoughts (F3).",
        "The true test of a Dragonlord. The town is watchful and the flock is wary.\nYour voice is your only command.",
        "Dracarys or die. A fragile dragon, sharp-eyed crossbowmen and a gate built to last.\nThe flock sees your fire coming. Your voice is your only command."
    };

    private readonly Image[] difficultyButtons = new Image[3];
    private Text difficultyDescription;
    private GameObject settingsPanel;
    private GameObject achievementsPanel;
    private AudioSource musicSource;

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameSettings.Load();
        BuildMenu();
        PlayMusic();
        GameSettings.Changed += ApplyMusicVolume;
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= ApplyMusicVolume;
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (settingsPanel.activeSelf) CloseSettings();
        else if (achievementsPanel.activeSelf) CloseAchievements();
    }

    public void Play()
    {
        SceneManager.LoadScene(gameScene);
    }

    public void OpenSettings()
    {
        settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
    }

    public void OpenAchievements()
    {
        achievementsPanel.SetActive(true);
    }

    public void CloseAchievements()
    {
        achievementsPanel.SetActive(false);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SelectDifficulty(GameDifficulty difficulty)
    {
        GameSettings.SetDifficulty(difficulty);
        RefreshDifficulty();
    }

    private void RefreshDifficulty()
    {
        int selected = (int)GameSettings.Difficulty;
        for (int i = 0; i < difficultyButtons.Length; i++)
            difficultyButtons[i].color = i == selected ? UIFactory.Gold : UIFactory.Stone;

        difficultyDescription.text = DifficultyDescriptions[selected];
    }

    private void BuildMenu()
    {
        Transform canvas = UIFactory.CreateCanvas("MainMenuCanvas", transform, 0).transform;
        Vector2 centre = UIFactory.Centre;

        RectTransform backdrop = UIFactory.CreateFullScreenRect("Background", canvas);
        Image backdropImage = backdrop.gameObject.AddComponent<Image>();
        if (background != null)
        {
            backdropImage.sprite = background;
            backdropImage.preserveAspect = false;
            Image shade = UIFactory.CreateFullScreenRect("Shade", backdrop).gameObject.AddComponent<Image>();
            shade.color = new Color(0.03f, 0.02f, 0.02f, 0.6f);
        }
        else
        {
            backdropImage.color = new Color(0.06f, 0.04f, 0.03f);
        }

        UIFactory.MakeText(canvas, gameTitle, 140, UIFactory.Gold, TextAnchor.MiddleCenter, centre, new Vector2(0f, 330f), new Vector2(1600f, 170f), FontStyle.Bold);
        UIFactory.MakeText(canvas, subtitle, 34, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, centre, new Vector2(0f, 230f), new Vector2(1600f, 50f), FontStyle.Italic);

        UIFactory.MakeButton(canvas, "PLAY", new Vector2(0f, 110f), UIFactory.Gold, Play);

        UIFactory.MakeText(canvas, "DIFFICULTY", 28, UIFactory.Gold, TextAnchor.MiddleCenter, centre, new Vector2(0f, 20f), new Vector2(600f, 40f), FontStyle.Bold);
        for (int i = 0; i < 3; i++)
        {
            GameDifficulty difficulty = (GameDifficulty)i;
            Image button = UIFactory.MakeButton(canvas, DifficultyNames[i], new Vector2((i - 1) * 200f, -40f), UIFactory.Stone, () => SelectDifficulty(difficulty));
            button.rectTransform.sizeDelta = new Vector2(180f, 60f);
            Text label = button.GetComponentInChildren<Text>();
            label.rectTransform.sizeDelta = new Vector2(180f, 60f);
            label.fontSize = 26;
            difficultyButtons[i] = button;
        }

        difficultyDescription = UIFactory.MakeText(canvas, "", 22, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperCenter, centre, new Vector2(0f, -130f), new Vector2(900f, 70f), FontStyle.Normal);

        UIFactory.MakeButton(canvas, "ACHIEVEMENTS", new Vector2(0f, -230f), UIFactory.Ember, OpenAchievements).GetComponentInChildren<Text>().fontSize = 27;
        UIFactory.MakeButton(canvas, "SETTINGS", new Vector2(0f, -320f), UIFactory.Ember, OpenSettings);
        UIFactory.MakeButton(canvas, "QUIT", new Vector2(0f, -410f), UIFactory.Stone, Quit);

        UIFactory.MakeText(canvas, $"{credits}   ·   {version}", 20, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1200f, 30f), FontStyle.Normal);

        settingsPanel = UIFactory.BuildSettingsPanel(canvas, CloseSettings);
        achievementsPanel = AchievementListView.Build(canvas, CloseAchievements);
        RefreshDifficulty();
    }

    private void PlayMusic()
    {
        if (menuMusic == null)
            return;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.clip = menuMusic;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        ApplyMusicVolume();
        musicSource.Play();
    }

    private void ApplyMusicVolume()
    {
        if (musicSource != null)
            musicSource.volume = musicVolume * GameSettings.MusicVolume;
    }
}