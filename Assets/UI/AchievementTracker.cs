using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Watches the game and unlocks achievements, and shows an "ACHIEVEMENT UNLOCKED" pop-up.
// Put this on the same object as GameUI in the game scene.
public class AchievementTracker : MonoBehaviour
{
    [Header("Targets")]
    [Tooltip("Height above the ground (metres) for 'Above the Clouds'. Lower it if your world is small.")]
    public float highAltitude = 50f;
    [Tooltip("Seconds of flight without any alarm for 'A Shadow in the Sky'.")]
    public float shadowSeconds = 45f;
    [Tooltip("Gate must fall within this many seconds for 'Swift as Caraxes'.")]
    public float swiftSeconds = 300f;
    public int sheepToBurn = 10;
    public int guardsToDefeat = 10;
    public int voiceCommandsNeeded = 25;

    [Header("Pop-up")]
    public float popupDuration = 4f;
    [Tooltip("Optional sound for an unlock.")]
    public AudioClip unlockSound;
    [Range(0f, 1f)] public float unlockVolume = 0.8f;

    private static readonly string[] FourWords = { "Dohaeris", "Soves", "Dracarys", "Lykiri" };

    private DragonController dragon;
    private DragonVoiceCommands voice;
    private AudioSource audioSource;

    private bool wasMounted;
    private bool wasFlying;
    private float playTime;
    private float flightWithoutAlarm;
    private float nextAltitudeCheck;
    private int lastVoiceCount;
    private int sheepBurned;
    private int guardsKilled;
    private readonly HashSet<string> wordsSpoken = new HashSet<string>();

    private RectTransform popup;
    private CanvasGroup popupGroup;
    private Text popupTitle;
    private Text popupDescription;
    private readonly Queue<Achievements.Definition> queue = new Queue<Achievements.Definition>();
    private bool showingPopup;

    private void Awake()
    {
        Achievements.UnlockedThisRun.Clear();
        BuildPopup();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.ignoreListenerPause = true;   // still audible on the end screen
        audioSource.spatialBlend = 0f;
    }

    private void OnEnable()
    {
        Achievements.Unlocked += OnUnlocked;
        DragonFireBreath.FireStarted += OnFireStarted;
        SheepAI.SheepBurned += OnSheepBurned;
        SheepAI.SheepEaten += OnSheepEaten;
        GuardAI.GuardKilled += OnGuardKilled;
        GuardAI.AlarmRaised += OnAlarmRaised;
        FortGate.GateDestroyed += OnGateDestroyed;
        DragonHealth.Died += OnDragonDied;
    }

    private void OnDisable()
    {
        Achievements.Unlocked -= OnUnlocked;
        DragonFireBreath.FireStarted -= OnFireStarted;
        SheepAI.SheepBurned -= OnSheepBurned;
        SheepAI.SheepEaten -= OnSheepEaten;
        GuardAI.GuardKilled -= OnGuardKilled;
        GuardAI.AlarmRaised -= OnAlarmRaised;
        FortGate.GateDestroyed -= OnGateDestroyed;
        DragonHealth.Died -= OnDragonDied;
        if (dragon != null) dragon.Landed -= OnLanded;
    }

    private void Start()
    {
        dragon = FindFirstObjectByType<DragonController>();
        voice = FindFirstObjectByType<DragonVoiceCommands>();

        if (dragon != null) dragon.Landed += OnLanded;
        if (voice != null) lastVoiceCount = voice.VoiceCommandCount;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        playTime += Time.deltaTime;

        if (dragon != null)
        {
            if (dragon.IsMounted && !wasMounted) Achievements.Unlock("dragonrider");
            if (dragon.IsFlying && !wasFlying) Achievements.Unlock("first_flight");
            wasMounted = dragon.IsMounted;
            wasFlying = dragon.IsFlying;

            if (dragon.IsFlying)
            {
                flightWithoutAlarm += Time.deltaTime;
                if (flightWithoutAlarm >= shadowSeconds) Achievements.Unlock("shadow");

                if (Time.time >= nextAltitudeCheck)
                {
                    nextAltitudeCheck = Time.time + 0.25f;
                    if (HeightAboveGround() >= highAltitude) Achievements.Unlock("high");
                }
            }
        }

        TrackVoice();
    }

    private void TrackVoice()
    {
        if (voice == null || voice.VoiceCommandCount == lastVoiceCount)
            return;

        int newCommands = voice.VoiceCommandCount - lastVoiceCount;
        lastVoiceCount = voice.VoiceCommandCount;

        if (!string.IsNullOrEmpty(voice.LastCommand))
            wordsSpoken.Add(voice.LastCommand);

        bool allFour = true;
        foreach (string word in FourWords)
            if (!wordsSpoken.Contains(word)) allFour = false;
        if (allFour) Achievements.Unlock("four_words");

        Achievements.VoiceCommandsSpoken += newCommands;
        if (Achievements.VoiceCommandsSpoken >= voiceCommandsNeeded) Achievements.Unlock("valyrian");
    }

    private float HeightAboveGround()
    {
        Vector3 origin = dragon.transform.position;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 1000f, ~0, QueryTriggerInteraction.Ignore);
        float closest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(dragon.transform)) continue;
            if (hit.distance < closest) closest = hit.distance;
        }
        return closest;   // MaxValue if nothing below = very high
    }

    // ---------- Game events ----------

    private void OnLanded() => Achievements.Unlock("landing");
    private void OnFireStarted(DragonFireBreath fire) => Achievements.Unlock("dracarys");
    private void OnSheepEaten(SheepAI sheep, float stamina) => Achievements.Unlock("first_meal");
    private void OnAlarmRaised(GuardAI guard) => flightWithoutAlarm = 0f;
    private void OnDragonDied(DragonHealth health) => Achievements.Unlock("dance");

    private void OnSheepBurned(SheepAI sheep)
    {
        sheepBurned++;
        if (sheepBurned >= sheepToBurn) Achievements.Unlock("shepherd");
    }

    private void OnGuardKilled(GuardAI guard)
    {
        guardsKilled++;
        if (guardsKilled >= guardsToDefeat) Achievements.Unlock("fire_blood");
    }

    private void OnGateDestroyed(FortGate gate)
    {
        Achievements.Unlock("harrenhal");
        if (playTime <= swiftSeconds) Achievements.Unlock("caraxes");
        if (GameSettings.Difficulty == GameDifficulty.Hard) Achievements.Unlock("conqueror");
    }

    // ---------- Pop-up ----------

    private void OnUnlocked(Achievements.Definition definition)
    {
        queue.Enqueue(definition);
        if (!showingPopup) StartCoroutine(ShowQueue());
    }

    private IEnumerator ShowQueue()
    {
        showingPopup = true;
        while (queue.Count > 0)
        {
            Achievements.Definition definition = queue.Dequeue();
            popupTitle.text = definition.title.ToUpperInvariant();
            popupDescription.text = definition.description;
            if (unlockSound != null) audioSource.PlayOneShot(unlockSound, unlockVolume);

            yield return Slide(640f, -30f, 0.35f);
            yield return new WaitForSecondsRealtime(popupDuration);
            yield return Slide(-30f, 640f, 0.3f);
        }
        showingPopup = false;
    }

    private IEnumerator Slide(float fromX, float toX, float duration)
    {
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            popup.anchoredPosition = new Vector2(Mathf.Lerp(fromX, toX, eased), -30f);
            popupGroup.alpha = fromX < toX ? 1f - eased : eased;
            yield return null;
        }
    }

    private void BuildPopup()
    {
        Canvas canvas = UIFactory.CreateCanvas("AchievementCanvas", transform, 150);

        popup = UIFactory.CreatePanelBox(canvas.transform, new Vector2(560f, 130f), UIFactory.Gold);
        popup.anchorMin = popup.anchorMax = new Vector2(1f, 1f);
        popup.pivot = new Vector2(1f, 1f);
        popup.anchoredPosition = new Vector2(640f, -30f);
        popupGroup = popup.gameObject.AddComponent<CanvasGroup>();
        popupGroup.alpha = 0f;
        popupGroup.blocksRaycasts = false;

        // Gold flame strip on the left
        RectTransform strip = UIFactory.CreateRect("Strip", popup);
        strip.anchorMin = new Vector2(0f, 0f);
        strip.anchorMax = new Vector2(0f, 1f);
        strip.pivot = new Vector2(0f, 0.5f);
        strip.sizeDelta = new Vector2(10f, 0f);
        strip.anchoredPosition = Vector2.zero;
        strip.gameObject.AddComponent<Image>().color = UIFactory.Ember;

        Vector2 c = UIFactory.Centre;
        UIFactory.MakeText(popup, "ACHIEVEMENT UNLOCKED", 20, UIFactory.Ember, TextAnchor.MiddleLeft, c,
            new Vector2(15f, 40f), new Vector2(500f, 30f), FontStyle.Bold);
        popupTitle = UIFactory.MakeText(popup, "", 34, UIFactory.Gold, TextAnchor.MiddleLeft, c,
            new Vector2(15f, 5f), new Vector2(500f, 44f), FontStyle.Bold);
        popupDescription = UIFactory.MakeText(popup, "", 21, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleLeft, c,
            new Vector2(15f, -38f), new Vector2(500f, 34f), FontStyle.Italic);
    }

    [ContextMenu("Reset all achievements")]
    private void ResetAchievements() => Achievements.ResetAll();
}
