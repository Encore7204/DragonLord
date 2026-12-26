using System.Collections.Generic;
using UnityEngine;

// The list of achievements and which ones the player has earned.
// Earned achievements are saved in PlayerPrefs, so they stay unlocked between games.
public static class Achievements
{
    public class Definition
    {
        public readonly string id;
        public readonly string title;
        public readonly string description;

        public Definition(string id, string title, string description)
        {
            this.id = id;
            this.title = title;
            this.description = description;
        }
    }

    // Order here = order in the achievements list.
    public static readonly Definition[] All =
    {
        // Learning to ride
        new Definition("dragonrider",  "Dragonrider",                "Claim your dragon. Dohaeris."),
        new Definition("first_flight", "Soves!",                     "Take to the skies for the first time."),
        new Definition("dracarys",     "Dracarys",                   "Breathe fire for the first time."),
        new Definition("landing",      "Return to Dragonstone",      "Bring your dragon safely back to the ground."),
        new Definition("four_words",   "Master of the Four Words",   "Speak all four High Valyrian commands in one game."),
        new Definition("valyrian",     "Tongue of Old Valyria",      "Speak 25 commands with your voice."),

        // The hunt
        new Definition("first_meal",   "Fire Must Be Fed",           "Eat your first sheep."),
        new Definition("shepherd",     "Bane of the Shepherds",      "Burn 10 sheep in one game."),
        new Definition("high",         "Above the Clouds",           "Soar high above the land."),
        new Definition("shadow",       "A Shadow in the Sky",        "Fly for 45 seconds without a single alarm being raised."),

        // The siege
        new Definition("fire_blood",   "Fire and Blood",             "Defeat 10 guards in one game."),
        new Definition("harrenhal",    "Harrenhal Burns",            "Burn down the fort gate."),
        new Definition("caraxes",      "Swift as Caraxes",           "Burn down the gate in under 5 minutes."),
        new Definition("conqueror",    "Aegon's Conquest",           "Burn down the gate on Hard."),
        new Definition("dance",        "The Dance of the Dragons",   "Fall in battle. Every dragon does, in the end."),
    };

    // Fired when an achievement is unlocked for the first time.
    public static event System.Action<Definition> Unlocked;

    // Achievements earned during the current game (shown on the end screen).
    public static readonly List<Definition> UnlockedThisRun = new List<Definition>();

    private const string Prefix = "achievement.";
    private const string VoiceCountKey = "achievement.stat.voiceCommands";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Unlocked = null;
        UnlockedThisRun.Clear();
    }

    public static bool IsUnlocked(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static int UnlockedCount
    {
        get
        {
            int count = 0;
            foreach (Definition definition in All)
                if (IsUnlocked(definition.id)) count++;
            return count;
        }
    }

    public static Definition Find(string id)
    {
        foreach (Definition definition in All)
            if (definition.id == id) return definition;
        return null;
    }

    // Returns true only the first time.
    public static bool Unlock(string id)
    {
        Definition definition = Find(id);
        if (definition == null)
        {
            Debug.LogWarning($"Unknown achievement id '{id}'");
            return false;
        }

        if (IsUnlocked(id))
            return false;

        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        UnlockedThisRun.Add(definition);
        Unlocked?.Invoke(definition);
        return true;
    }

    // Lifetime count of voice commands (for "Tongue of Old Valyria").
    public static int VoiceCommandsSpoken
    {
        get => PlayerPrefs.GetInt(VoiceCountKey, 0);
        set => PlayerPrefs.SetInt(VoiceCountKey, value);
    }

    public static void ResetAll()
    {
        foreach (Definition definition in All)
            PlayerPrefs.DeleteKey(Prefix + definition.id);
        PlayerPrefs.DeleteKey(VoiceCountKey);
        PlayerPrefs.Save();
        UnlockedThisRun.Clear();
        Debug.Log("All achievements reset.");
    }
}
