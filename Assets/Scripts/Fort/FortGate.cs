using UnityEngine;
using UnityEngine.Events;

public class FortGate : MonoBehaviour, IDragonFireTarget
{
    private static readonly Color ScorchedColour = new Color(0.12f, 0.08f, 0.06f);

    public static event System.Action<FortGate, float> GateDamaged;
    public static event System.Action<FortGate> GateDestroyed;

    public float maxHealth = 300f;
    public float fireDamageMultiplier = 1f;
    public bool showHealthLabel = true;
    public UnityEvent onDestroyed;

    private Renderer[] renderers;
    private Color[] originalColours;
    private GUIStyle labelStyle;

    public float CurrentHealth { get; private set; }
    public float LastDamagedTime { get; private set; } = -999f;
    public bool IsDestroyed => CurrentHealth <= 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        GateDamaged = null;
        GateDestroyed = null;
    }

    private void Awake()
    {
        CurrentHealth = maxHealth;
        renderers = GetComponentsInChildren<Renderer>();
        originalColours = new Color[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            Material shared = renderers[i].sharedMaterial;
            originalColours[i] = shared != null && shared.HasProperty("_BaseColor") ? shared.GetColor("_BaseColor") : Color.white;
        }
    }

    private void OnGUI()
    {
        if (!showHealthLabel || IsDestroyed || !GameUI.HudVisible || Camera.main == null)
            return;

        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 4f);
        if (screen.z < 0f || screen.z > 250f)
            return;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold };

        // Other OnGUI scripts can leave a tint behind, so reset it every frame.
        GUI.color = Color.white;
        GUI.contentColor = Color.white;

        Rect rect = new Rect(screen.x - 80f, Screen.height - screen.y - 12f, 160f, 24f);
        string text = $"GATE {CurrentHealth:0}/{maxHealth:0}";

        labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, labelStyle);

        labelStyle.normal.textColor = Color.white;
        GUI.Label(rect, text, labelStyle);
    }

    public void TakeFireDamage(float amount, Vector3 fireOrigin)
    {
        if (IsDestroyed)
            return;

        float damage = amount * fireDamageMultiplier;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
        LastDamagedTime = Time.time;
        GateDamaged?.Invoke(this, damage);

        ApplyScorch(1f - CurrentHealth / maxHealth);

        if (IsDestroyed)
            DestroyGate();
    }

    private void ApplyScorch(float amount)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            foreach (Material material in renderers[i].materials)
            {
                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", Color.Lerp(originalColours[i], ScorchedColour, amount));
            }
        }
    }

    private void DestroyGate()
    {
        Debug.Log("The fort gate has been destroyed.");

        foreach (Renderer gateRenderer in renderers)
            gateRenderer.enabled = false;

        foreach (Collider gateCollider in GetComponentsInChildren<Collider>())
            gateCollider.enabled = false;

        GateDestroyed?.Invoke(this);
        onDestroyed?.Invoke();
    }
} 