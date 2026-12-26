using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StaminaBarUI : MonoBehaviour
{
    [Header("Source (set one)")]
    public PlayerMovement playerMovement;
    [Tooltip("Set this instead to show the dragon's fire stamina.")]
    public DragonFireBreath dragonFire;

    [Header("Bar")]
    public Image staminaFill;

    [Header("Label")]
    public TMP_Text label;
    public string labelPrefix = "STAMINA";

    private void Update()
    {
        if (staminaFill == null)
            return;

        float current;
        float max;

        if (dragonFire != null)
        {
            current = dragonFire.CurrentStamina;
            max = dragonFire.maxStamina;
        }
        else if (playerMovement != null)
        {
            current = playerMovement.CurrentStamina;
            max = playerMovement.maxStamina;
        }
        else
        {
            return;
        }

        staminaFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;

        if (label != null)
            label.text = $"{labelPrefix} {Mathf.FloorToInt(current)}/{Mathf.FloorToInt(max)}";
    }
}