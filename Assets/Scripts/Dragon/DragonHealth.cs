using UnityEngine;
using UnityEngine.Events;

public class DragonHealth : MonoBehaviour
{
    public float maxHealth = 100f;
    public float healPerSheepEaten = 15f;

    [Header("Health Bar")]
    public bool showHealthBar = true;
    public Vector2 barSize = new Vector2(260f, 14f);
    public float barBottomOffset = 70f;

    public UnityEvent onDied;

    public static event System.Action<DragonHealth, float, string> Damaged;
    public static event System.Action<DragonHealth> Died;

    private static readonly Color BarColour = new Color(0.85f, 0.15f, 0.12f);
    private static readonly Color BackgroundColour = new Color(0f, 0f, 0f, 0.6f);

    private float flashTimer;
    private GUIStyle labelStyle;

    public float CurrentHealth { get; private set; }
    public float HealthPercent => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;
    public bool IsDead => CurrentHealth <= 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Damaged = null;
        Died = null;
    }

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    private void OnEnable()
    {
        SheepAI.SheepEaten += OnSheepEaten;
    }

    private void OnDisable()
    {
        SheepAI.SheepEaten -= OnSheepEaten;
    }

    private void Update()
    {
        if (flashTimer > 0f)
            flashTimer -= Time.deltaTime;
    }

   

        

    public void TakeDamage(float amount, string source)
    {
        if (IsDead || amount <= 0f)
            return;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        flashTimer = 0.25f;
        Damaged?.Invoke(this, amount, source);

        if (IsDead)
        {
            Debug.Log("The dragon has fallen.");
            Died?.Invoke(this);
            onDied?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (!IsDead)
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
    }

    private void OnSheepEaten(SheepAI sheep, float stamina)
    {
        Heal(healPerSheepEaten);
    }
}