using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameUI : MonoBehaviour
{
    private const int MaxNotifications = 4;
    private const float NotificationLifetime = 3.2f;
    private const float NotificationFadeStart = 2.5f;

    private static readonly Color Gold = UIFactory.Gold;
    private static readonly Color Good = new Color(0.45f, 1f, 0.45f);
    private static readonly Color Bad = new Color(1f, 0.4f, 0.3f);
    private static readonly Color Warn = new Color(1f, 0.65f, 0.2f);
    private static readonly Color Ember = UIFactory.Ember;
    private static readonly Color Blood = UIFactory.Blood;
    private static readonly Vector2 Centre = UIFactory.Centre;

    [Header("Welcome Screen")]
    public bool showWelcomeOnStart = true;
    public string gameTitle = "DRAGONLORD";
    public string subtitle = "Command your dragon in High Valyrian";
    public KeyCode helpKey = KeyCode.H;
    public KeyCode pauseKey = KeyCode.Escape;

    [Header("Scenes")]
    public string mainMenuScene = "MainMenu";

    [Header("End Screens")]
    public float endScreenDelay = 1.5f;
    public bool showWinScreen = true;

    [Header("References")]
    public DragonController dragon;
    public DragonFireBreath fire;
    public DragonVoiceCommands voice;
    public DragonMount mount;

    private class Notification
    {
        public Text text;
        public float createdAt;
    }

    private readonly List<Notification> notifications = new List<Notification>();

    // False while the welcome or end screen is up. IMGUI overlays (labels, crosshair) draw on top
    // of every canvas, so they check this to stay out of the way.
    public static bool HudVisible { get; private set; } = true;

    private GameObject welcomePanel;
    private RectTransform notificationRoot;
    private Text voiceText;
    private Text hintText;

    private GameObject pausePanel;
    private GameObject settingsPanel;
    private GameObject achievementsPanel;
    private Text endAchievements;
    private GameObject endPanel;
    private RectTransform endBox;
    private Image endTint;
    private Image endDivider;
    private Image retryButton;
    private Outline endFrame;
    private Text endTitle;
    private Text endSubtitle;
    private Text endStats;

    private bool welcomeOpen;
    private bool paused;
    private bool gameOver;
    private float previousTimeScale = 1f;
    private float lastVoiceTime = -1f;
    private float voiceShownAt = -100f;
    private float startTime;

    private int sheepEaten;
    private int sheepBurned;
    private int guardsKilled;

    private void Awake()
    {
        HudVisible = true;
        GameSettings.Load();
        BuildCanvas();
    }

    private void OnEnable()
    {
        SheepAI.SheepBurned += OnSheepBurned;
        SheepAI.SheepEaten += OnSheepEaten;
        DragonHealth.Died += OnDragonDied;
        FortGate.GateDestroyed += OnGateDestroyed;
        GuardAI.GuardKilled += OnGuardKilled;
    }

    private void OnDisable()
    {
        SheepAI.SheepBurned -= OnSheepBurned;
        SheepAI.SheepEaten -= OnSheepEaten;
        DragonHealth.Died -= OnDragonDied;
        FortGate.GateDestroyed -= OnGateDestroyed;
        GuardAI.GuardKilled -= OnGuardKilled;
    }

    private void Start()
    {
        if (dragon == null) dragon = FindFirstObjectByType<DragonController>();
        if (fire == null) fire = FindFirstObjectByType<DragonFireBreath>();
        if (voice == null) voice = FindFirstObjectByType<DragonVoiceCommands>();
        if (mount == null) mount = FindFirstObjectByType<DragonMount>();

        startTime = Time.time;

        if (fire != null)
            fire.onNotEnoughStamina.AddListener(() => Notify("Not enough stamina!  Burn a sheep and land beside it to eat.", Warn));

        if (showWelcomeOnStart)
            OpenWelcome();
        else
            welcomePanel.SetActive(false);
    }

    private void Update()
    {
        if (gameOver)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (welcomeOpen)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                CloseWelcome();
            return;
        }

        if (Input.GetKeyDown(pauseKey))
        {
            if (settingsPanel.activeSelf) CloseSettings();
            else if (achievementsPanel.activeSelf) CloseAchievements();
            else if (paused) Resume();
            else Pause();
            return;
        }

        if (paused)
            return;

        if (Input.GetKeyDown(helpKey))
        {
            OpenWelcome();
            return;
        }

        UpdateVoiceFeedback();
        UpdateHint();
        UpdateNotifications();
    }

    public void Notify(string message, Color colour)
    {
        Text text = UIFactory.MakeText(notificationRoot, message, 30, colour, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400f, 44f), FontStyle.Bold);

        notifications.Insert(0, new Notification { text = text, createdAt = Time.unscaledTime });

        if (notifications.Count > MaxNotifications)
            RemoveNotification(notifications.Count - 1);
    }

    public void Pause()
    {
        if (paused || gameOver || welcomeOpen)
            return;

        paused = true;
        pausePanel.SetActive(true);
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        HudVisible = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        if (!paused)
            return;

        paused = false;
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        achievementsPanel.SetActive(false);
        Time.timeScale = previousTimeScale;
        AudioListener.pause = false;
        HudVisible = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OpenSettings()
    {
        settingsPanel.SetActive(true);
        pausePanel.SetActive(false);
    }

    public void CloseSettings()
    {
        settingsPanel.SetActive(false);
        pausePanel.SetActive(paused);
    }

    public void OpenAchievements()
    {
        achievementsPanel.SetActive(true);
        pausePanel.SetActive(false);
    }

    public void CloseAchievements()
    {
        achievementsPanel.SetActive(false);
        pausePanel.SetActive(paused);
    }

    public void LoadMainMenu()
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuScene);
    }

    public void RestartGame()
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OpenWelcome()
    {
        welcomePanel.SetActive(true);
        welcomeOpen = true;
        HudVisible = false;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void CloseWelcome()
    {
        welcomePanel.SetActive(false);
        welcomeOpen = false;
        HudVisible = true;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UpdateVoiceFeedback()
    {
        if (voice != null && voice.LastCommandTime > 0f && voice.LastCommandTime != lastVoiceTime)
        {
            lastVoiceTime = voice.LastCommandTime;
            voiceText.text = voice.LastCommand.ToUpper() + "!";
            voiceShownAt = Time.unscaledTime;
        }

        float age = Time.unscaledTime - voiceShownAt;
        float alpha = age < 1f ? 1f : Mathf.Clamp01(1f - (age - 1f) / 0.6f);
        float scale = age < 0.15f ? Mathf.Lerp(1.4f, 1f, age / 0.15f) : 1f;

        Color colour = voiceText.color;
        colour.a = alpha;
        voiceText.color = colour;
        voiceText.rectTransform.localScale = Vector3.one * scale;
    }

    private void UpdateHint()
    {
        bool mounted = dragon != null && dragon.IsMounted;
        bool flying = dragon != null && dragon.IsFlying;
        string hint;

        if (!mounted)
        {
            bool nearDragon = mount != null && mount.player != null
                && Vector3.Distance(mount.player.transform.position, mount.transform.position) <= mount.mountDistance;

            hint = nearDragon
                ? $"Say <color=#FFB84D><b>DOHAERIS</b></color>{Key("E")} to mount the dragon"
                : "Walk to the dragon to mount it";
        }
        else if (!flying)
        {
            hint = $"Say <color=#FFB84D><b>SOVES</b></color>{Key("Space")} to fly   •   <color=#FFB84D><b>DRACARYS</b></color>{Key("F")} to breathe fire   •   Left-click to aim";
        }
        else
        {
            hint = $"Say <color=#FFB84D><b>LYKIRI</b></color>{Key("X")} to land   •   <color=#FFB84D><b>DRACARYS</b></color>{Key("F")} to breathe fire   •   Left-click to aim";
        }

        if (mounted && fire != null && fire.StaminaPercent < 0.25f)
            hint += "\n<color=#FF7755>Low stamina: burn a sheep, then land next to it to eat</color>";

        if (hintText.text != hint)
            hintText.text = hint;
    }

    // Shows the shortcut key next to a voice command when keyboard shortcuts are allowed (Easy mode).
    private static string Key(string key)
    {
        return GameSettings.KeyboardCommandsAllowed ? $" <color=#BBBBBB>({key})</color>" : "";
    }

    // The welcome screen is built before speech starts, so it only checks the difficulty.
    private static string WelcomeKey(string key)
    {
        return GameSettings.Difficulty == GameDifficulty.Easy ? $" <color=#BBBBBB>({key})</color>" : "";
    }

    private void UpdateNotifications()
    {
        for (int i = notifications.Count - 1; i >= 0; i--)
        {
            Notification notification = notifications[i];
            float age = Time.unscaledTime - notification.createdAt;

            if (age > NotificationLifetime)
            {
                RemoveNotification(i);
                continue;
            }

            Color colour = notification.text.color;
            colour.a = age < NotificationFadeStart ? 1f : Mathf.Clamp01(1f - (age - NotificationFadeStart) / 0.7f);
            notification.text.color = colour;

            RectTransform rect = notification.text.rectTransform;
            Vector2 target = new Vector2(0f, -40f - i * 46f);
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
    }

    private void RemoveNotification(int index)
    {
        Destroy(notifications[index].text.gameObject);
        notifications.RemoveAt(index);
    }

    private void OnSheepBurned(SheepAI sheep)
    {
        sheepBurned++;
        Notify("Sheep burned!  Land next to it to eat.", Bad);
    }

    private void OnSheepEaten(SheepAI sheep, float staminaGained)
    {
        sheepEaten++;
        Notify($"+{staminaGained:0} STAMINA   (sheep eaten)", Good);
    }

    private void OnGuardKilled(GuardAI guard)
    {
        guardsKilled++;
    }

    private void OnDragonDied(DragonHealth health)
    {
        if (!gameOver)
            StartCoroutine(ShowEndScreen(false));
    }

    private void OnGateDestroyed(FortGate gate)
    {
        if (!gameOver && showWinScreen)
            StartCoroutine(ShowEndScreen(true));
    }

    private IEnumerator ShowEndScreen(bool won)
    {
        gameOver = true;
        float survived = Time.time - startTime;

        yield return new WaitForSecondsRealtime(endScreenDelay);

        if (welcomePanel != null)
            welcomePanel.SetActive(false);
        welcomeOpen = false;
        HudVisible = false;
        hintText.gameObject.SetActive(false);
        voiceText.gameObject.SetActive(false);
        notificationRoot.gameObject.SetActive(false);
        Time.timeScale = 0f;

        Color accent = won ? Gold : Ember;
        endTitle.text = won ? "VICTORY" : "YOU HAVE FALLEN";
        endTitle.color = won ? Gold : Blood;
        endSubtitle.text = won ? "The fort gate lies in ashes." : "The dragon has been brought down.";
        endFrame.effectColor = accent;
        endDivider.color = accent;
        retryButton.color = accent;

        int minutes = Mathf.FloorToInt(survived / 60f);
        int seconds = Mathf.FloorToInt(survived % 60f);
        endStats.text =
            $"Time survived:   <b>{minutes}:{seconds:00}</b>\n" +
            $"Sheep eaten:   <b>{sheepEaten}</b>\n" +
            $"Sheep burned:   <b>{sheepBurned}</b>\n" +
            $"Guards defeated:   <b>{guardsKilled}</b>";

        endAchievements.text = AchievementSummary();

        endPanel.SetActive(true);
        CanvasGroup group = endBox.GetComponent<CanvasGroup>();

        for (float t = 0f; t < 1f;)
        {
            t += Time.unscaledDeltaTime / 0.6f;
            float eased = Mathf.SmoothStep(0f, 1f, t);
            endTint.color = new Color(0.05f, 0.02f, 0.01f, 0.75f * eased);
            group.alpha = eased;
            endBox.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, eased);
            yield return null;
        }
    }

    private static string AchievementSummary()
    {
        string total = $"\n<size=20><color=#FFFFFF99>{Achievements.UnlockedCount} / {Achievements.All.Length} unlocked in total</color></size>";
        if (Achievements.UnlockedThisRun.Count == 0)
            return "<i>No new achievements this time.</i>" + total;

        List<string> names = new List<string>();
        foreach (Achievements.Definition definition in Achievements.UnlockedThisRun)
            names.Add($"<b><color=#FFB84D>{definition.title}</color></b>");
        return string.Join("   •   ", names) + total;
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = UIFactory.CreateCanvas("GameUICanvas", transform, 100).gameObject;

        notificationRoot = UIFactory.CreateRect("Notifications", canvasObject.transform);
        notificationRoot.anchorMin = notificationRoot.anchorMax = new Vector2(0.5f, 1f);
        notificationRoot.pivot = new Vector2(0.5f, 1f);
        notificationRoot.anchoredPosition = Vector2.zero;
        notificationRoot.sizeDelta = new Vector2(1400f, 300f);

        voiceText = UIFactory.MakeText(canvasObject.transform, "", 64, Gold, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(900f, 90f), FontStyle.Bold);

        hintText = UIFactory.MakeText(canvasObject.transform, "", 24, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1500f, 70f), FontStyle.Normal);

        BuildWelcomePanel(canvasObject.transform);
        BuildPausePanel(canvasObject.transform);
        BuildEndPanel(canvasObject.transform);
    }

    private void BuildWelcomePanel(Transform parent)
    {
        RectTransform panel = UIFactory.CreateFullScreenRect("WelcomePanel", parent);
        welcomePanel = panel.gameObject;
        welcomePanel.AddComponent<Image>().color = new Color(0.04f, 0.03f, 0.03f, 0.88f);

        UIFactory.MakeText(panel, gameTitle, 96, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 380f), new Vector2(1600f, 120f), FontStyle.Bold);
        UIFactory.MakeText(panel, subtitle, 30, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, Centre, new Vector2(0f, 300f), new Vector2(1600f, 50f), FontStyle.Italic);

        UIFactory.MakeText(panel, "VOICE COMMANDS", 32, Gold, TextAnchor.MiddleLeft, Centre, new Vector2(-350f, 200f), new Vector2(620f, 50f), FontStyle.Bold);
        UIFactory.MakeText(panel,
            $"<b><color=#FFB84D>DOHAERIS</color></b>{WelcomeKey("E")}   mount the dragon\n" +
            $"<b><color=#FFB84D>SOVES</color></b>{WelcomeKey("Space")}   take off and fly\n" +
            $"<b><color=#FFB84D>DRACARYS</color></b>{WelcomeKey("F")}   breathe fire\n" +
            $"<b><color=#FFB84D>LYKIRI</color></b>{WelcomeKey("X")}   land",
            28, Color.white, TextAnchor.UpperLeft, Centre, new Vector2(-350f, 60f), new Vector2(620f, 220f), FontStyle.Normal);

        UIFactory.MakeText(panel, "CONTROLS", 32, Gold, TextAnchor.MiddleLeft, Centre, new Vector2(350f, 200f), new Vector2(620f, 50f), FontStyle.Bold);
        UIFactory.MakeText(panel,
            "<b>W A S D</b>   walk / fly and turn\n" +
            "<b>Space / Left Shift</b>   climb / descend\n" +
            "<b>Left click</b>   aim mode on / off\n" +
            "<b>Mouse</b>   look and aim the fire\n" +
            "<b>Esc</b>   pause menu      <b>F3</b>   show what the AI is thinking",
            28, Color.white, TextAnchor.UpperLeft, Centre, new Vector2(350f, 60f), new Vector2(620f, 220f), FontStyle.Normal);

        UIFactory.MakeText(panel, "YOUR GOAL", 32, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -130f), new Vector2(1600f, 50f), FontStyle.Bold);
        UIFactory.MakeText(panel,
            "Breathing fire uses your dragon's stamina. Burn sheep, then land next to them to eat and recover.\n" +
            "The sheep will flee and dodge your fire, so aim carefully. Then burn the fort's gate.",
            26, new Color(1f, 1f, 1f, 0.9f), TextAnchor.UpperCenter, Centre, new Vector2(0f, -215f), new Vector2(1500f, 100f), FontStyle.Normal);

        UIFactory.MakeText(panel, "Press  ENTER  to begin        •        Press  H  any time to see this again",
            28, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -380f), new Vector2(1600f, 50f), FontStyle.Bold);
    }

    private void BuildPausePanel(Transform parent)
    {
        RectTransform panel = UIFactory.CreateFullScreenRect("PausePanel", parent);
        pausePanel = panel.gameObject;
        pausePanel.AddComponent<Image>().color = UIFactory.TintColour;

        RectTransform box = UIFactory.CreatePanelBox(panel, new Vector2(520f, 740f), Gold);
        UIFactory.MakeText(box, "PAUSED", 72, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 290f), new Vector2(500f, 100f), FontStyle.Bold);

        UIFactory.MakeButton(box, "RESUME", new Vector2(0f, 180f), Gold, Resume);
        UIFactory.MakeButton(box, "RESTART", new Vector2(0f, 90f), Ember, RestartGame);
        UIFactory.MakeButton(box, "ACHIEVEMENTS", new Vector2(0f, 0f), Ember, OpenAchievements).GetComponentInChildren<Text>().fontSize = 27;
        UIFactory.MakeButton(box, "SETTINGS", new Vector2(0f, -90f), Ember, OpenSettings);
        UIFactory.MakeButton(box, "MAIN MENU", new Vector2(0f, -180f), UIFactory.Stone, LoadMainMenu);
        UIFactory.MakeButton(box, "QUIT", new Vector2(0f, -270f), UIFactory.Stone, QuitGame);

        settingsPanel = UIFactory.BuildSettingsPanel(parent, CloseSettings);
        achievementsPanel = AchievementListView.Build(parent, CloseAchievements);
        pausePanel.SetActive(false);
    }

    private void BuildEndPanel(Transform parent)
    {
        RectTransform panel = UIFactory.CreateFullScreenRect("EndPanel", parent);
        endPanel = panel.gameObject;
        endTint = endPanel.AddComponent<Image>();
        endTint.color = new Color(0.05f, 0.02f, 0.01f, 0f);

        endBox = UIFactory.CreateRect("Box", panel);
        endBox.anchorMin = endBox.anchorMax = Centre;
        endBox.sizeDelta = new Vector2(820f, 800f);
        endBox.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.06f, 0.05f, 0.94f);
        endFrame = endBox.gameObject.AddComponent<Outline>();
        endFrame.effectDistance = new Vector2(4f, -4f);
        endBox.gameObject.AddComponent<CanvasGroup>();

        endTitle = UIFactory.MakeText(endBox, "", 84, Blood, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 300f), new Vector2(760f, 110f), FontStyle.Bold);
        endSubtitle = UIFactory.MakeText(endBox, "", 30, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, Centre, new Vector2(0f, 225f), new Vector2(760f, 50f), FontStyle.Italic);

        RectTransform divider = UIFactory.CreateRect("Divider", endBox);
        divider.anchorMin = divider.anchorMax = Centre;
        divider.anchoredPosition = new Vector2(0f, 185f);
        divider.sizeDelta = new Vector2(580f, 3f);
        endDivider = divider.gameObject.AddComponent<Image>();

        endStats = UIFactory.MakeText(endBox, "", 30, Color.white, TextAnchor.UpperCenter, Centre, new Vector2(0f, 75f), new Vector2(600f, 190f), FontStyle.Normal);

        UIFactory.MakeText(endBox, "ACHIEVEMENTS EARNED", 26, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -70f), new Vector2(760f, 40f), FontStyle.Bold);
        endAchievements = UIFactory.MakeText(endBox, "", 24, Color.white, TextAnchor.UpperCenter, Centre, new Vector2(0f, -160f), new Vector2(740f, 130f), FontStyle.Normal);

        retryButton = UIFactory.MakeButton(endBox, "TRY AGAIN", new Vector2(-155f, -320f), Ember, RestartGame);
        UIFactory.MakeButton(endBox, "MAIN MENU", new Vector2(155f, -320f), UIFactory.Stone, LoadMainMenu);

        endPanel.SetActive(false);
    }

}