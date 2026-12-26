using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.VFX;

public interface IDragonFireTarget
{
    void TakeFireDamage(float amount, Vector3 fireOrigin);
}

public class DragonFireBreath : MonoBehaviour
{
    private const float DamageTick = 0.2f;

    public static event System.Action<DragonFireBreath> FireStarted;

    [Header("References")]
    public DragonController dragonController;
    [Tooltip("Empty transform at the dragon's mouth, parented to the head bone.")]
    public Transform mouthPoint;
    public ParticleSystem fireEffect;
    [Tooltip("Used instead of the particle effect when assigned.")]
    public VisualEffect fireVFX;

    [Header("Fire")]
    public float breathDuration = 3.5f;
    public float cooldown = 0.5f;
    public float range = 30f;
    public float radius = 3f;
    public float flyingRange = 60f;
    public float flyingRadius = 5f;
    [Tooltip("Maximum flame length when aiming at a surface.")]
    public float maxAimedRange = 90f;
    public float downwardAngle = 15f;
    public float damagePerSecond = 40f;
    public LayerMask hitLayers = ~0;

    [Header("Stamina")]
    public float maxStamina = 100f;
    public float staminaCostPerBreath = 25f;
    public float passiveRegenPerSecond = 1f;
    public Image staminaFill;
    public Slider staminaSlider;

    [Header("Animation")]
    public string groundAttackState = "Drakaris";
    public string flyingAttackState = "FlyingAttack";
    public bool playAttackAnimationWhileFlying = false;
    public bool playGroundAnimationWhileAiming = false;

    [Header("Input")]
    public KeyCode fallbackKey = KeyCode.F;
    public bool requireMounted = true;

    [Header("Events")]
    public UnityEvent onBreathStarted;
    public UnityEvent onNotEnoughStamina;

    private readonly HashSet<IDragonFireTarget> hitThisTick = new HashSet<IDragonFireTarget>();
    private DragonAim aim;
    private float breathTimer;
    private float cooldownTimer;
    private float damageTickTimer;

    public float CurrentStamina { get; private set; }
    public int BreathCount { get; private set; }
    public float StaminaPercent => maxStamina > 0f ? CurrentStamina / maxStamina : 0f;
    public bool IsBreathing => breathTimer > 0f;
    public bool IsFlying => dragonController != null && dragonController.IsFlying;
    public Vector3 FireOrigin => mouthPoint != null ? mouthPoint.position : transform.position;
    public float FireRadius => IsFlying ? flyingRadius : radius;
    public float MaxReach => IsAimingAtCrosshair ? maxAimedRange : (IsFlying ? flyingRange : range);

    public Vector3 FireDirection
    {
        get
        {
            if (IsAimingAtCrosshair)
            {
                Vector3 toAim = aim.RawAimPoint - FireOrigin;
                if (toAim.sqrMagnitude > 0.01f)
                    return toAim.normalized;
            }
            return Quaternion.AngleAxis(downwardAngle, transform.right) * transform.forward;
        }
    }

    public float FireRange
    {
        get
        {
            if (IsAimingAtCrosshair && aim.AimHitSurface)
            {
                float toTarget = Vector3.Distance(FireOrigin, aim.RawAimPoint) + 2f;
                return Mathf.Min(Mathf.Max(toTarget, 5f), maxAimedRange);
            }
            return IsFlying ? flyingRange : range;
        }
    }

    private bool IsAimingAtCrosshair => aim != null && aim.IsAiming;

    private void Start()
    {
        if (dragonController == null)
            dragonController = GetComponent<DragonController>();

        aim = GetComponent<DragonAim>();

        if (mouthPoint == null)
            Debug.LogWarning("DragonFireBreath: no mouth point assigned, using the dragon's position.");

        if (fireVFX != null)
            fireVFX.Stop();
        else if (fireEffect == null)
            fireEffect = CreateDefaultFireEffect();

        if (fireEffect != null)
        {
            ParticleSystem.MainModule main = fireEffect.main;
            main.loop = true;
            main.playOnAwake = false;
            fireEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        CurrentStamina = maxStamina;
        UpdateStaminaUI();
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;

        if (fallbackKey != KeyCode.None && Time.timeScale > 0f && GameSettings.KeyboardCommandsAllowed && Input.GetKeyDown(fallbackKey))
            BreatheFire();

        if (IsBreathing)
            UpdateBreath();
        else if (CurrentStamina < maxStamina)
            RestoreStamina(passiveRegenPerSecond * Time.deltaTime);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 start = FireOrigin;
        Vector3 end = start + FireDirection * FireRange;

        Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f);
        Gizmos.DrawWireSphere(start, FireRadius);
        Gizmos.DrawWireSphere(end, FireRadius);
        Gizmos.DrawLine(start, end);
    }

    public void BreatheFire()
    {
        if (IsBreathing || cooldownTimer > 0f)
            return;

        if (requireMounted && dragonController != null && !dragonController.IsMounted)
            return;

        if (CurrentStamina < staminaCostPerBreath)
        {
            Debug.Log($"Not enough stamina to breathe fire ({CurrentStamina:0}/{staminaCostPerBreath:0}).");
            onNotEnoughStamina?.Invoke();
            return;
        }

        CurrentStamina -= staminaCostPerBreath;
        UpdateStaminaUI();

        breathTimer = breathDuration;
        damageTickTimer = 0f;
        BreathCount++;

        PlayAttackAnimation();
        AlignEffects();

        if (fireVFX != null)
            fireVFX.Play();
        else if (fireEffect != null)
            fireEffect.Play(true);

        onBreathStarted?.Invoke();
        FireStarted?.Invoke(this);
    }

    public void RestoreStamina(float amount)
    {
        CurrentStamina = Mathf.Clamp(CurrentStamina + amount, 0f, maxStamina);
        UpdateStaminaUI();
    }

    public bool IsPointInFire(Vector3 point, float extraMargin = 0f)
    {
        Vector3 start = FireOrigin;
        Vector3 end = start + FireDirection * FireRange;
        Vector3 closest = ClosestPointOnSegment(start, end, point);
        return Vector3.Distance(point, closest) <= FireRadius + extraMargin;
    }

    private void UpdateBreath()
    {
        breathTimer -= Time.deltaTime;
        AlignEffects();

        damageTickTimer -= Time.deltaTime;
        if (damageTickTimer <= 0f)
        {
            ApplyFireDamage(damagePerSecond * DamageTick);
            damageTickTimer = DamageTick;
        }

        if (breathTimer <= 0f)
            StopFire();
    }

    private void PlayAttackAnimation()
    {
        if (dragonController == null)
            return;

        bool flying = dragonController.IsFlying;
        string state = flying ? flyingAttackState : groundAttackState;

        bool skip = string.IsNullOrEmpty(state)
            || (flying && !playAttackAnimationWhileFlying)
            || (!flying && IsAimingAtCrosshair && !playGroundAnimationWhileAiming);

        if (!skip && !dragonController.PlayOverrideAnimation(state, breathDuration))
            Debug.LogWarning($"DragonFireBreath: animator state '{state}' not found.");
    }

    private void StopFire()
    {
        breathTimer = 0f;
        cooldownTimer = cooldown;

        if (fireVFX != null)
            fireVFX.Stop();
        else if (fireEffect != null)
            fireEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void AlignEffects()
    {
        Quaternion rotation = Quaternion.LookRotation(FireDirection);

        if (fireVFX != null)
        {
            fireVFX.transform.SetPositionAndRotation(FireOrigin, rotation);
            return;
        }

        if (fireEffect == null)
            return;

        fireEffect.transform.SetPositionAndRotation(FireOrigin, rotation);

        ParticleSystem.MainModule main = fireEffect.main;
        main.startSpeed = FireRange / Mathf.Max(main.startLifetime.constant, 0.1f);

        ParticleSystem.ShapeModule shape = fireEffect.shape;
        shape.angle = Mathf.Atan2(FireRadius, FireRange) * Mathf.Rad2Deg;
    }

    private void ApplyFireDamage(float amount)
    {
        Vector3 start = FireOrigin;
        Vector3 end = start + FireDirection * FireRange;

        Collider[] hits = Physics.OverlapCapsule(start, end, FireRadius, hitLayers, QueryTriggerInteraction.Collide);
        hitThisTick.Clear();

        foreach (Collider hit in hits)
        {
            if (hit.transform.IsChildOf(transform))
                continue;

            IDragonFireTarget target = hit.GetComponentInParent<IDragonFireTarget>();
            if (target != null && hitThisTick.Add(target))
                target.TakeFireDamage(amount, start);
        }
    }

    private void UpdateStaminaUI()
    {
        if (staminaFill != null)
            staminaFill.fillAmount = StaminaPercent;
        if (staminaSlider != null)
            staminaSlider.value = StaminaPercent;
    }

    private static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float t = Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f);
        return a + ab * Mathf.Clamp01(t);
    }

    private ParticleSystem CreateDefaultFireEffect()
    {
        const float lifetime = 0.7f;

        GameObject effectObject = new GameObject("FireBreathFX");
        effectObject.transform.SetParent(transform, false);

        ParticleSystem ps = effectObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = breathDuration;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = lifetime;
        main.startSpeed = range / lifetime;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.45f, 0.1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1500;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 350f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Mathf.Atan2(radius, range) * Mathf.Rad2Deg;
        shape.radius = 0.2f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f),
                new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.35f),
                new GradientColorKey(new Color(0.25f, 0.2f, 0.2f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0.7f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });

        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = gradient;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.5f));

        ParticleSystemRenderer psRenderer = effectObject.GetComponent<ParticleSystemRenderer>();
        psRenderer.material = CreateParticleMaterial();
        psRenderer.renderMode = ParticleSystemRenderMode.Billboard;

        return ps;
    }

    private static Material CreateParticleMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        Material material = new Material(shader) { mainTexture = CreateSoftCircleTexture() };

        if (material.HasProperty("_BaseMap"))
            material.SetTexture("_BaseMap", material.mainTexture);

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        return material;
    }

    private static Texture2D CreateSoftCircleTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float centre = (size - 1) / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(centre, centre)) / centre;
                float alpha = Mathf.Clamp01(1f - d);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
        }

        texture.Apply();
        return texture;
    }
}