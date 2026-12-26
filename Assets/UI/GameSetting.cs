using UnityEngine;

public enum GameDifficulty { Easy, Normal, Hard }

// Player settings shared by the menu, audio and cameras, saved between sessions.
public static class GameSettings
{
    private const string MasterKey = "settings.masterVolume";
    private const string MusicKey = "settings.musicVolume";
    private const string SensitivityKey = "settings.mouseSensitivity";
    private const string DifficultyKey = "settings.difficulty";

    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;

    private static bool loaded;
    private static float masterVolume = 1f;
    private static float musicVolume = 1f;
    private static float mouseSensitivity = 1f;
    private static GameDifficulty difficulty = GameDifficulty.Normal;

    public static event System.Action Changed;

    public static float MasterVolume { get { Load(); return masterVolume; } }
    public static float MusicVolume { get { Load(); return musicVolume; } }
    public static float MouseSensitivity { get { Load(); return mouseSensitivity; } }
    public static GameDifficulty Difficulty { get { Load(); return difficulty; } }

    // Keyboard shortcuts for the spoken commands (E, Space, F, X) are an Easy-mode aid.
    // They also stay on if speech recognition is unavailable, so the game is always playable.
    public static bool KeyboardCommandsAllowed =>
        Difficulty == GameDifficulty.Easy || !DragonVoiceCommands.VoiceAvailable;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        Changed = null;
    }

    public static void Load()
    {
        if (loaded)
            return;

        loaded = true;
        masterVolume = PlayerPrefs.GetFloat(MasterKey, 1f);
        musicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);
        mouseSensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
        difficulty = (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)GameDifficulty.Normal), 0, 2);
        AudioListener.volume = masterVolume;
    }

    public static void SetMasterVolume(float value)
    {
        Load();
        masterVolume = Mathf.Clamp01(value);
        AudioListener.volume = masterVolume;
        Save(MasterKey, masterVolume);
    }

    public static void SetMusicVolume(float value)
    {
        Load();
        musicVolume = Mathf.Clamp01(value);
        Save(MusicKey, musicVolume);
    }

    public static void SetMouseSensitivity(float value)
    {
        Load();
        mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        Save(SensitivityKey, mouseSensitivity);
    }

    public static void SetDifficulty(GameDifficulty value)
    {
        Load();
        difficulty = value;
        PlayerPrefs.SetInt(DifficultyKey, (int)value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private static void Save(string key, float value)
    {
        PlayerPrefs.SetFloat(key, value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}