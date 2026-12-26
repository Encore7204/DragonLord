using UnityEngine;

[DefaultExecutionOrder(100)]
public class DragonAim : MonoBehaviour
{
    [Header("References")]
    public DragonController dragonController;
    public DragonFireBreath dragonFire;
    [Tooltip("Leave empty to use the main camera.")]
    public Camera aimCamera;

    [Header("Bones")]
    [Tooltip("Neck bones ordered from the body to the head.")]
    public Transform[] neckBones;
    public Transform headBone;

    [Header("Aiming")]
    public int toggleMouseButton = 0;
    public float maxNeckAngle = 70f;
    public float maxNeckAngleFlying = 85f;
    public float neckFollowSpeed = 10f;
    public float blendSpeed = 5f;
    public float maxAimDistance = 300f;

    [Header("Crosshair")]
    public float crosshairSize = 12f;
    public float crosshairThickness = 2f;
    public float crosshairGap = 4f;
    public Color crosshairColour = Color.white;
    public Color inRangeColour = new Color(1f, 0.5f, 0.1f);

    private static readonly Vector3[] CandidateAxes =
    {
        Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.right, Vector3.left
    };

    private Vector3 headLocalForward = Vector3.forward;
    private bool headAxisReady;
    private float aimWeight;
    private Vector3 smoothedAimPoint;
    private Texture2D pixel;

    public bool IsAiming { get; private set; }
    public Vector3 AimPoint { get; private set; }
    public Vector3 RawAimPoint { get; private set; }
    public bool AimHitSurface { get; private set; }
    public bool TargetInRange { get; private set; }

    private bool IsFlying => dragonController != null && dragonController.IsFlying;

    private void Start()
    {
        if (dragonController == null)
            dragonController = GetComponent<DragonController>();
        if (dragonFire == null)
            dragonFire = GetComponent<DragonFireBreath>();

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        smoothedAimPoint = transform.position + transform.forward * 20f;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        bool mounted = dragonController == null || dragonController.IsMounted;

        if (dragonController != null && dragonController.dragonCamera != null)
            dragonController.dragonCamera.SetAimFlying(dragonController.IsFlying);

        if (!mounted)
            SetAiming(false);
        else if (Input.GetMouseButtonDown(toggleMouseButton))
            SetAiming(!IsAiming);

        if (!IsAiming)
        {
            TargetInRange = false;
            return;
        }

        Vector3 target = ComputeAimPoint();
        RawAimPoint = target;
        smoothedAimPoint = Vector3.Lerp(smoothedAimPoint, target, 1f - Mathf.Exp(-neckFollowSpeed * Time.deltaTime));
        AimPoint = smoothedAimPoint;

        if (dragonFire != null)
            TargetInRange = AimHitSurface && Vector3.Distance(dragonFire.FireOrigin, target) <= dragonFire.MaxReach;
    }

    private void LateUpdate()
    {
        // The snout axis is measured once from the standing pose and reused in flight.
        if (!headAxisReady && headBone != null && aimWeight <= 0.001f && !IsFlying)
            CalibrateHeadAxis();

        aimWeight = Mathf.MoveTowards(aimWeight, IsAiming ? 1f : 0f, blendSpeed * Time.deltaTime);

        if (aimWeight <= 0.001f || headBone == null || neckBones == null || neckBones.Length == 0)
            return;

        Vector3 headForward = GetHeadForward();
        Vector3 toTarget = (smoothedAimPoint - headBone.position).normalized;
        if (headForward.sqrMagnitude < 0.0001f || toTarget.sqrMagnitude < 0.0001f)
            return;

        Vector3 bodyForward = transform.forward;
        float limit = IsFlying ? maxNeckAngleFlying : maxNeckAngle;
        float angleFromBody = Vector3.Angle(bodyForward, toTarget);
        if (angleFromBody > limit)
            toTarget = Vector3.Slerp(bodyForward, toTarget, limit / angleFromBody).normalized;

        Quaternion fullTurn = Quaternion.FromToRotation(headForward, toTarget);
        Quaternion perBone = Quaternion.Slerp(Quaternion.identity, fullTurn, aimWeight / neckBones.Length);

        foreach (Transform bone in neckBones)
        {
            if (bone != null)
                bone.rotation = perBone * bone.rotation;
        }
    }

    private void OnGUI()
    {
        if (!IsAiming || pixel == null || !GameUI.HudVisible)
            return;

        Color previous = GUI.color;
        GUI.color = TargetInRange ? inRangeColour : crosshairColour;

        float cx = Screen.width / 2f;
        float cy = Screen.height / 2f;
        float s = crosshairSize;
        float t = crosshairThickness;
        float g = crosshairGap;

        GUI.DrawTexture(new Rect(cx - g - s, cy - t / 2f, s, t), pixel);
        GUI.DrawTexture(new Rect(cx + g, cy - t / 2f, s, t), pixel);
        GUI.DrawTexture(new Rect(cx - t / 2f, cy - g - s, t, s), pixel);
        GUI.DrawTexture(new Rect(cx - t / 2f, cy + g, t, s), pixel);
        GUI.DrawTexture(new Rect(cx - t / 2f, cy - t / 2f, t, t), pixel);

        GUI.color = previous;
    }

    private void SetAiming(bool value)
    {
        if (value == IsAiming)
            return;

        IsAiming = value;

        DragonCameraFollow cameraFollow = dragonController != null ? dragonController.dragonCamera : null;
        if (cameraFollow != null)
            cameraFollow.SetAiming(value);

        if (!value)
            return;

        if (!IsFlying && aimWeight < 0.01f)
            CalibrateHeadAxis();

        smoothedAimPoint = ComputeAimPoint();
    }

    // Picks the head bone's local axis that points most closely along the dragon's forward direction.
    private void CalibrateHeadAxis()
    {
        if (headBone == null)
            return;

        float best = -2f;
        foreach (Vector3 axis in CandidateAxes)
        {
            float alignment = Vector3.Dot(headBone.TransformDirection(axis), transform.forward);
            if (alignment > best)
            {
                best = alignment;
                headLocalForward = axis;
            }
        }

        headAxisReady = true;
    }

    private Vector3 GetHeadForward()
    {
        if (headAxisReady)
            return headBone.TransformDirection(headLocalForward).normalized;

        if (dragonFire != null && dragonFire.mouthPoint != null)
        {
            Vector3 direction = dragonFire.mouthPoint.position - headBone.position;
            if (direction.sqrMagnitude > 0.0001f)
                return direction.normalized;
        }

        return headBone.forward;
    }

    private Vector3 ComputeAimPoint()
    {
        Camera cam = aimCamera != null ? aimCamera : Camera.main;
        if (cam == null)
            return transform.position + transform.forward * 20f;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 point = ray.GetPoint(100f);
        float closest = float.MaxValue;
        AimHitSurface = false;

        foreach (RaycastHit hit in Physics.RaycastAll(ray, maxAimDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.distance >= closest)
                continue;

            closest = hit.distance;
            point = hit.point;
            AimHitSurface = true;
        }

        return point;
    }
}