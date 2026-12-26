using UnityEngine;

public class GameAudio : MonoBehaviour
{
    private const float AlarmCooldown = 3f;
    private const float HurtCooldown = 0.4f;
    private const float GateHitCooldown = 0.8f;
    private const float EndStingDelay = 1.5f;

    [Header("Background")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.35f;
    public AudioClip ambience;
    [Range(0f, 1f)] public float ambienceVolume = 0.5f;

    [Header("Dragon")]
    public AudioClip fireBreath;
    public AudioClip roar;
    public AudioClip wingFlaps;
    public AudioClip dragonHurt;
    public AudioClip dragonDeath;
    public AudioClip eat;
    [Tooltip("Heavy thump when the dragon touches down.")]
    public AudioClip landThump;

    [Header("Sheep")]
    public AudioClip[] sheepBleats;

    [Header("Guards")]
    public AudioClip guardAlarm;
    public AudioClip guardDeath;
    public AudioClip gateHit;
    public AudioClip gateDestroyed;

    [Header("End Screens")]
    public AudioClip winSting;
    public AudioClip loseSting;

    [Header("Volumes")]
    [Range(0f, 1f)] public float effectsVolume = 0.9f;
    [Tooltip("Maximum distance at which world sounds are audible.")]
    public float worldSoundRange = 120f;

    private DragonController dragon;
    private DragonFireBreath fire;
    private DragonVoiceCommands voice;

    private AudioSource musicSource;
    private AudioSource ambienceSource;
    private AudioSource effectsSource;
    private AudioSource fireSource;
    private AudioSource wingSource;

    private float lastVoiceTime = -1f;
    private float lastGateHitSound = -10f;
    private float lastHurtSound = -10f;
    private float lastAlarmSound = -10f;

    private void Awake()
    {
        musicSource = CreateSource("Music", music, true, musicVolume);
        ambienceSource = CreateSource("Ambience", ambience, true, ambienceVolume);
        ApplyBackgroundVolume();
        GameSettings.Changed += ApplyBackgroundVolume;
        effectsSource = CreateSource("Effects", null, false, effectsVolume);
    }

    private void OnEnable()
    {
        SheepAI.SheepBurned += OnSheepBurned;
        SheepAI.SheepEaten += OnSheepEaten;
        GuardAI.GuardKilled += OnGuardKilled;
        GuardAI.AlarmRaised += OnAlarm;
        DragonHealth.Damaged += OnDragonDamaged;
        DragonHealth.Died += OnDragonDied;
        FortGate.GateDamaged += OnGateDamaged;
        FortGate.GateDestroyed += OnGateDestroyed;
    }

    private void OnDisable()
    {
        SheepAI.SheepBurned -= OnSheepBurned;
        SheepAI.SheepEaten -= OnSheepEaten;
        GuardAI.GuardKilled -= OnGuardKilled;
        GuardAI.AlarmRaised -= OnAlarm;
        DragonHealth.Damaged -= OnDragonDamaged;
        DragonHealth.Died -= OnDragonDied;
        FortGate.GateDamaged -= OnGateDamaged;
        FortGate.GateDestroyed -= OnGateDestroyed;
    }

    private void Start()
    {
        dragon = FindFirstObjectByType<DragonController>();
        fire = FindFirstObjectByType<DragonFireBreath>();
        voice = FindFirstObjectByType<DragonVoiceCommands>();

        if (dragon != null)
        {
            fireSource = CreateSource("FireLoop", fireBreath, true, effectsVolume, dragon.transform);
            wingSource = CreateSource("WingLoop", wingFlaps, true, effectsVolume * 0.6f, dragon.transform);
            dragon.Landed += OnDragonLanded;
        }

        if (musicSource.clip != null) musicSource.Play();
        if (ambienceSource.clip != null) ambienceSource.Play();
    }

    private void Update()
    {
        if (fire != null)
            SetLoopPlaying(fireSource, fire.IsBreathing);

        if (dragon != null)
            SetLoopPlaying(wingSource, dragon.IsFlying && Time.timeScale > 0f);

        if (voice != null && voice.LastCommandTime > 0f && voice.LastCommandTime != lastVoiceTime)
        {
            lastVoiceTime = voice.LastCommandTime;
            Play(roar, 0.8f);
        }
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= ApplyBackgroundVolume;

        if (dragon != null)
            dragon.Landed -= OnDragonLanded;
    }

    // The Music slider scales both the music and the ambience loops.
    private void ApplyBackgroundVolume()
    {
        musicSource.volume = musicVolume * GameSettings.MusicVolume;
        ambienceSource.volume = ambienceVolume * GameSettings.MusicVolume;
    }

    private void OnDragonLanded()
    {
        Play(landThump);
    }

    private void OnSheepBurned(SheepAI sheep)
    {
        if (sheepBleats != null && sheepBleats.Length > 0)
            PlayAt(sheepBleats[Random.Range(0, sheepBleats.Length)], sheep.transform.position);
    }

    private void OnSheepEaten(SheepAI sheep, float stamina)
    {
        Play(eat);
    }

    private void OnGuardKilled(GuardAI guard)
    {
        PlayAt(guardDeath, guard.transform.position);
    }

    private void OnAlarm(GuardAI guard)
    {
        if (Time.time - lastAlarmSound < AlarmCooldown)
            return;

        lastAlarmSound = Time.time;
        PlayAt(guardAlarm, guard.transform.position);
    }

    private void OnDragonDamaged(DragonHealth health, float amount, string source)
    {
        if (Time.time - lastHurtSound < HurtCooldown)
            return;

        lastHurtSound = Time.time;
        Play(dragonHurt, 0.8f);
    }

    private void OnDragonDied(DragonHealth health)
    {
        Play(dragonDeath);
        musicSource.Stop();
        Invoke(nameof(PlayLoseSting), EndStingDelay);
    }

    private void OnGateDamaged(FortGate gate, float damage)
    {
        if (Time.time - lastGateHitSound < GateHitCooldown)
            return;

        lastGateHitSound = Time.time;
        PlayAt(gateHit, gate.transform.position);
    }

    private void OnGateDestroyed(FortGate gate)
    {
        PlayAt(gateDestroyed, gate.transform.position);
        musicSource.Stop();
        Invoke(nameof(PlayWinSting), EndStingDelay);
    }

    private void PlayWinSting()
    {
        PlayUnscaled(winSting);
    }

    private void PlayLoseSting()
    {
        PlayUnscaled(loseSting);
    }

    private static void SetLoopPlaying(AudioSource source, bool shouldPlay)
    {
        if (source == null || source.clip == null)
            return;

        if (shouldPlay && !source.isPlaying)
            source.Play();
        else if (!shouldPlay && source.isPlaying)
            source.Stop();
    }

    private void Play(AudioClip clip, float volume = 1f)
    {
        if (clip != null)
            effectsSource.PlayOneShot(clip, volume);
    }

    private void PlayUnscaled(AudioClip clip)
    {
        if (clip == null)
            return;

        effectsSource.ignoreListenerPause = true;
        effectsSource.PlayOneShot(clip);
    }

    private void PlayAt(AudioClip clip, Vector3 position)
    {
        if (clip == null)
            return;

        GameObject soundObject = new GameObject("Sound_" + clip.name);
        soundObject.transform.position = position;

        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = effectsVolume;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 5f;
        source.maxDistance = worldSoundRange;
        source.Play();

        Destroy(soundObject, clip.length + 0.1f);
    }

    private AudioSource CreateSource(string sourceName, AudioClip clip, bool loop, float volume, Transform parent = null)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(parent != null ? parent : transform, false);

        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.volume = volume;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }
}