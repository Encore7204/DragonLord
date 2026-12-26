using UnityEngine;

// Scales the scene's tuned values by the chosen difficulty before other scripts read them.
// Normal leaves the scene exactly as it is set up in the Inspector.
[DefaultExecutionOrder(-100)]
public class DifficultyApplier : MonoBehaviour
{
    [System.Serializable]
    public class Profile
    {
        [Tooltip("Multiplies the dragon's health.")]
        public float dragonHealth = 1f;
        [Tooltip("Multiplies spear and bolt damage.")]
        public float guardDamage = 1f;
        [Tooltip("Multiplies how long guards wait between decisions (higher = slower to react).")]
        public float guardThinkInterval = 1f;
        [Tooltip("Multiplies the guards' aiming error (higher = less accurate).")]
        public float guardInaccuracy = 1f;
        [Tooltip("Multiplies the stamina cost of each breath of fire.")]
        public float staminaPerBreath = 1f;
        [Tooltip("Multiplies the fort gate's health.")]
        public float gateHealth = 1f;
        public SheepBrain sheepBrain = SheepBrain.FullAI;
    }

    public Profile easy = new Profile
    {
        dragonHealth = 1.5f, guardDamage = 0.6f, guardThinkInterval = 1.6f, guardInaccuracy = 2f,
        staminaPerBreath = 0.6f, gateHealth = 0.67f, sheepBrain = SheepBrain.FleeAndFlock
    };

    public Profile normal = new Profile();

    public Profile hard = new Profile
    {
        dragonHealth = 0.75f, guardDamage = 1.5f, guardThinkInterval = 0.6f, guardInaccuracy = 0.5f,
        staminaPerBreath = 1.2f, gateHealth = 1.5f, sheepBrain = SheepBrain.FullAI
    };

    public static GameDifficulty Current { get; private set; }

    private void Awake()
    {
        Current = GameSettings.Difficulty;
        Apply(ProfileFor(Current));
    }

    private Profile ProfileFor(GameDifficulty difficulty)
    {
        switch (difficulty)
        {
            case GameDifficulty.Easy: return easy;
            case GameDifficulty.Hard: return hard;
            default: return normal;
        }
    }

    private static void Apply(Profile profile)
    {
        DragonHealth dragonHealth = FindFirstObjectByType<DragonHealth>();
        if (dragonHealth != null)
            dragonHealth.maxHealth *= profile.dragonHealth;

        DragonFireBreath fire = FindFirstObjectByType<DragonFireBreath>();
        if (fire != null)
            fire.staminaCostPerBreath *= profile.staminaPerBreath;

        foreach (FortGate gate in FindObjectsByType<FortGate>(FindObjectsSortMode.None))
            gate.maxHealth *= profile.gateHealth;

        foreach (GuardAI guard in FindObjectsByType<GuardAI>(FindObjectsSortMode.None))
        {
            guard.damage *= profile.guardDamage;
            guard.thinkInterval *= profile.guardThinkInterval;
            guard.inaccuracy *= profile.guardInaccuracy;
        }

        foreach (SheepSpawner spawner in FindObjectsByType<SheepSpawner>(FindObjectsSortMode.None))
            spawner.brain = profile.sheepBrain;
    }
}
