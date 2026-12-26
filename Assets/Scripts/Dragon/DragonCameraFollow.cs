using UnityEngine;

public class DragonCameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera Position")]
    public float distance = 10f;
    public float height = 4f;
    public float lookHeight = 1.5f;

    [Header("Mouse Control")]
    public float mouseSensitivity = 0.25f;
    public float horizontalLimit = 160f;
    public float minPitch = -30f;
    public float maxPitch = 60f;

    [Header("Smoothing")]
    public float followSmoothTime = 0.12f;
    public float rotationSpeed = 8f;

    [Header("Aim Mode")]
    [Tooltip("Over-the-shoulder offset on the ground (x = side, y = up, z = back).")]
    public Vector3 aimOffset = new Vector3(2.5f, 5f, -9f);
    [Tooltip("Over-the-shoulder offset while flying.")]
    public Vector3 aimOffsetFlying = new Vector3(4f, 12f, -16f);
    public float aimFieldOfView = 50f;
    public float aimMouseSensitivity = 0.15f;
    [Tooltip("Maximum aim angle left/right of the dragon's heading.")]
    public float aimYawLimit = 60f;
    public float aimMinPitch = -35f;
    public float aimMaxPitch = 30f;
    public float aimMaxPitchFlying = 75f;
    public float aimBlendSpeed = 6f;

    [Header("Speed Effect")]
    public float extraDistance = 2f;
    public float extraHeight = 0.4f;
    public float extraFieldOfView = 10f;
    public float speedEffectSmoothTime = 0.8f;

    private Camera attachedCamera;
    private float normalFieldOfView;
    private bool cameraActive;

    private float yawOffset;
    private float pitch = 15f;
    private Vector3 velocity;

    private bool aiming;
    private bool aimFlying;
    private bool wasAimFlying;
    private float aimYaw;
    private float aimPitch;
    private float aimBlend;
    private float groundAimLocalYaw;
    private Vector3 currentAimOffset;

    private float speedEffect;
    private float speedEffectVelocity;
    private float targetSpeedEffect;

    private Transform dragonRoot;

    private float shakeStrength;
    private float shakeDuration;
    private float shakeTimeLeft;
    private Vector3 shakeOffset;

    public bool IsAiming => aiming;
    public float AimYaw => aimYaw;
    public float AimPitch => aimPitch;
    public float Yaw => target != null ? target.eulerAngles.y + yawOffset : yawOffset;

    private float BodyYaw
    {
        get
        {
            if (dragonRoot == null && target != null)
            {
                DragonController dragon = target.GetComponentInParent<DragonController>();
                dragonRoot = dragon != null ? dragon.transform : target;
            }
            return dragonRoot != null ? dragonRoot.eulerAngles.y : 0f;
        }
    }

    private void Awake()
    {
        attachedCamera = GetComponent<Camera>();
        if (attachedCamera != null)
            normalFieldOfView = attachedCamera.fieldOfView;
    }

    private void LateUpdate()
    {
        if (!cameraActive || target == null || Time.timeScale == 0f)
            return;

        aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, aimBlendSpeed * Time.deltaTime);

        if (aiming)
        {
            if (aimFlying)
                UpdateFlightAim();
            else
                UpdateGroundAim();

            wasAimFlying = aimFlying;
        }
        else
        {
            yawOffset = Mathf.Clamp(yawOffset + Input.GetAxis("Mouse X") * mouseSensitivity * GameSettings.MouseSensitivity, -horizontalLimit, horizontalLimit);
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity * GameSettings.MouseSensitivity, minPitch, maxPitch);
        }

        UpdateCameraPosition(false);
    }

    public void Activate(Transform cameraTarget)
    {
        if (cameraTarget == null)
            return;

        target = cameraTarget;
        yawOffset = 0f;
        pitch = 15f;
        velocity = Vector3.zero;
        speedEffect = 0f;
        targetSpeedEffect = 0f;
        speedEffectVelocity = 0f;
        cameraActive = true;
        enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        UpdateCameraPosition(true);
    }

    public void Deactivate()
    {
        cameraActive = false;
        target = null;
        targetSpeedEffect = 0f;
        speedEffect = 0f;
        speedEffectVelocity = 0f;

        if (attachedCamera != null)
            attachedCamera.fieldOfView = normalFieldOfView;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void SetAiming(bool value)
    {
        if (value == aiming || target == null)
            return;

        if (value)
        {
            currentAimOffset = aimFlying ? aimOffsetFlying : aimOffset;
            wasAimFlying = aimFlying;

            if (aimFlying)
            {
                aimYaw = target.eulerAngles.y;
                aimPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, transform.eulerAngles.x), aimMinPitch, aimMaxPitchFlying);
            }
            else
            {
                groundAimLocalYaw = 0f;
                aimYaw = BodyYaw;
                aimPitch = Mathf.Clamp(0f, aimMinPitch, aimMaxPitch);
            }
        }
        else
        {
            yawOffset = Mathf.Clamp(Mathf.DeltaAngle(target.eulerAngles.y, aimYaw), -horizontalLimit, horizontalLimit);
        }

        aiming = value;
    }

    public void SetAimFlying(bool flying)
    {
        aimFlying = flying;
    }

    // Short, decaying shake, e.g. when the dragon touches down.
    public void Shake(float strength, float duration)
    {
        shakeStrength = strength;
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeTimeLeft = shakeDuration;
    }

    public void SetFlightSpeed(float normalizedSpeed)
    {
        targetSpeedEffect = Mathf.Clamp01(normalizedSpeed);
    }

    public void AddYaw(float amount)
    {
        yawOffset = Mathf.Clamp(yawOffset + amount, -horizontalLimit, horizontalLimit);
    }

    private void UpdateFlightAim()
    {
        aimYaw += Input.GetAxis("Mouse X") * aimMouseSensitivity * GameSettings.MouseSensitivity * 10f;
        aimPitch -= Input.GetAxis("Mouse Y") * aimMouseSensitivity * GameSettings.MouseSensitivity * 10f;
        aimPitch = Mathf.Clamp(aimPitch, aimMinPitch, aimMaxPitchFlying);

        float relativeYaw = Mathf.Clamp(Mathf.DeltaAngle(target.eulerAngles.y, aimYaw), -aimYawLimit, aimYawLimit);
        aimYaw = target.eulerAngles.y + relativeYaw;
    }

    // On the ground the mouse only moves the neck; the body is turned with the keyboard.
    private void UpdateGroundAim()
    {
        if (wasAimFlying)
            groundAimLocalYaw = Mathf.Clamp(Mathf.DeltaAngle(BodyYaw, aimYaw), -aimYawLimit, aimYawLimit);

        groundAimLocalYaw += Input.GetAxis("Mouse X") * aimMouseSensitivity * GameSettings.MouseSensitivity * 10f;
        groundAimLocalYaw = Mathf.Clamp(groundAimLocalYaw, -aimYawLimit, aimYawLimit);

        aimPitch -= Input.GetAxis("Mouse Y") * aimMouseSensitivity * GameSettings.MouseSensitivity * 10f;
        aimPitch = Mathf.Clamp(aimPitch, aimMinPitch, aimMaxPitch);

        aimYaw = BodyYaw + groundAimLocalYaw;
    }

    private void UpdateCameraPosition(bool instant)
    {
        transform.position -= shakeOffset;
        shakeOffset = Vector3.zero;

        speedEffect = Mathf.SmoothDamp(speedEffect, targetSpeedEffect, ref speedEffectVelocity, speedEffectSmoothTime);

        float currentDistance = distance + extraDistance * speedEffect;
        float currentHeight = height + extraHeight * speedEffect;

        Quaternion orbitRotation = Quaternion.Euler(pitch, target.eulerAngles.y + yawOffset, 0f);
        Vector3 desiredPosition = target.position + Vector3.up * currentHeight + orbitRotation * Vector3.back * currentDistance;

        Vector3 wantedAimOffset = aimFlying ? aimOffsetFlying : aimOffset;
        currentAimOffset = instant
            ? wantedAimOffset
            : Vector3.Lerp(currentAimOffset, wantedAimOffset, 1f - Mathf.Exp(-3f * Time.deltaTime));

        Quaternion aimRotation = Quaternion.Euler(aimPitch, aimYaw, 0f);
        Vector3 aimPosition = aimFlying
            ? target.position + aimRotation * currentAimOffset
            : target.position + Quaternion.Euler(0f, aimYaw, 0f) * currentAimOffset;

        if (aimBlend > 0f)
            desiredPosition = Vector3.Lerp(desiredPosition, aimPosition, aimBlend);

        transform.position = instant
            ? desiredPosition
            : Vector3.SmoothDamp(transform.position, desiredPosition, ref velocity, followSmoothTime);

        Vector3 lookDirection = target.position + Vector3.up * lookHeight - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(lookDirection);
            if (aimBlend > 0f)
                desiredRotation = Quaternion.Slerp(desiredRotation, aimRotation, aimBlend);

            transform.rotation = instant
                ? desiredRotation
                : Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime));
        }

        if (attachedCamera != null)
        {
            float desiredFieldOfView = Mathf.Lerp(normalFieldOfView + extraFieldOfView * speedEffect, aimFieldOfView, aimBlend);
            attachedCamera.fieldOfView = Mathf.Lerp(attachedCamera.fieldOfView, desiredFieldOfView, 1f - Mathf.Exp(-3f * Time.deltaTime));
        }

        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
            float t = Time.time * 30f;
            Vector3 noise = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * 2f;
            noise.y -= fade * 0.6f; // a downward dip sells the weight of the landing
            shakeOffset = transform.rotation * noise * shakeStrength * fade * fade;
            transform.position += shakeOffset;
        }
    }
}