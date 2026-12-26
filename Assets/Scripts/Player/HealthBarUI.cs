using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    [Tooltip("Shows the dragon's health. Found automatically if empty.")]
    public DragonHealth dragonHealth;
    [Tooltip("Used only when no DragonHealth exists in the scene.")]
    public PlayerHealth playerHealth;
    public Image healthFill;

    [Header("Label")]
    public TMP_Text label;
    public string labelPrefix = "HEALTH";

    private void Start()
    {
        if (dragonHealth == null)
            dragonHealth = FindFirstObjectByType<DragonHealth>();

      
    }

    private void Update()
    {
        if (healthFill == null)
            return;

        float current;
        float max;

        if (dragonHealth != null)
        {
            current = dragonHealth.CurrentHealth;
            max = dragonHealth.maxHealth;
        }
        else if (playerHealth != null)
        {
            current = playerHealth.CurrentHealth;
            max = playerHealth.maxHealth;
        }
        else
        {
            return;
        }

        healthFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;

        if (label != null)
            label.text = $"{labelPrefix} {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
    }
}