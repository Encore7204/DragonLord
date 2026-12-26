using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class DragonController : MonoBehaviour
{
    [Header("References")]
    public Animator dragonAnimator;
    public Transform playerCamera;
    public DragonCameraFollow dragonCamera;

    [Header("Ground Movement")]
    public float moveSpeed = 5.6f;
    public float turnSpeed = 90f;

    [Header("Flight Movement")]
    public float flightSpeed = 14f;
    public float flightAcceleration = 5f;
    public float flightDeceleration = 3f;
    public float climbSpeed = 4f;
    public float descentSpeed = 4f;
    public float flightRotationSmoothness = 5f;
    public float takeoffDuration = 1.5f;
    public float takeoffLiftSpeed = 2.5f;

    [Header("Flight Banking")]
    public float maxBankAngle = 35f;
    public float bankSmoothness = 3f;

    [Header("Flight Pitch")]
    public float maxPitchAngle = 25f;
    public float pitchSmoothness = 3f;

    [Header("Flight Aiming")]
    [Tooltip("Flight speed multiplier while breathing fire.")]
    public float breathingSpeedFactor = 0.45f;

    [Header("Flight Animation")]
    public float hoverAnimationThreshold = 0.2f;
    [Tooltip("Use the Hover animation when flying slowly. Off keeps FlyingFWD, which is steadier for aiming.")]
    public bool useHoverAnimation = false;
    [Tooltip("Apply root motion from the flight animations.")]
    public bool rootMotionWhileFlying = true;

    [Header("Landing")]
    [Tooltip("How quickly the dragon levels its wings and nose when landing.")]
    public float landingLevelSpeed = 4f;
    [Tooltip("Fastest descent, used when high above the ground (m/s).")]
    public float landingMaxDescentSpeed = 12f;
    [Tooltip("Slowest descent, used just before touchdown (m/s).")]
    public float landingMinDescentSpeed = 2.5f;
    [Tooltip("Below this height the dragon brakes its descent and forward glide.")]
    public float landingFlareHeight = 8f;
    [Tooltip("Highest forward speed kept while gliding down to land (m/s).")]
    public float landingGlideSpeed = 8f;
    [Tooltip("Animation played while descending. Hover reads as a natural landing approach.")]
    public string landingApproachAnimation = "Hover";
    [Tooltip("Play the model's Lands clip. Off = blend straight from hover into idle at touchdown, which looks smoother with this model.")]
    public bool useLandsAnimation = false;
    [Tooltip("Height above the ground at which the Lands animation starts (only when it is used).")]
    public float landsAnimationHeight = 2f;
    [Tooltip("Camera shake on touchdown, in metres.")]
    public float landingShakeStrength = 0.35f;
    public float landingShakeDuration = 0.45f;

    [Header("Ground Detection")]
    public LayerMask groundLayers = ~0;
    public float groundClearance = 1.5f;

    [Header("Gravity")]
    public float groundGravity = -20f;

    [Header("Animation Blending")]
    public float groundTransitionDuration = 0.7f;
    public float flightTransitionDuration = 1.0f;
    public float takeoffTransitionDuration = 0.25f;
    public float landingTransitionDuration = 0.5f;

    private static readonly string[] AnimationParameters =
    {
        "IdleSimple", "IdleAggressive", "IdleRestless", "Walk", "BattleStance", "Bite",
        "Drakaris", "FlyingFWD", "FlyingAttack", "Hover", "Lands", "TakeOff", "Die"
    };

    private CharacterController controller;
    private DragonFireBreath fireBreath;

    private bool isMounted;
    private bool isFlying;
    private bool isTakingOff;
    private bool isLanding;
    private bool isLandingAnimationPlaying;

    private float takeoffTimer;
    private float landingHeight;
    private float landingForwardSpeed;
    private bool landsAnimationStarted;
    private float verticalVelocity;

    private float currentFlightSpeed;
    private float currentBankAngle;
    private float currentPitchAngle;
    private float flightYaw;
    private bool flightYawInitialized;

    private string currentAnimation = "";
    private float animationLockTimer;
    private float nextIgnoreRefresh;

    public event System.Action Landed;

    public bool IsMounted => isMounted;
    public bool IsFlying => isFlying;

    private string HoverAnimation => useHoverAnimation ? "Hover" : "FlyingFWD";

    private void Start()
    {
        if (dragonAnimator == null)
            dragonAnimator = GetComponent<Animator>();

        controller = GetComponent<CharacterController>();
        fireBreath = GetComponent<DragonFireBreath>();
        IgnoreOwnColliders();

        if (Camera.main != null)
        {
            if (dragonCamera == null)
                dragonCamera = Camera.main.GetComponent<DragonCameraFollow>();
            if (playerCamera == null)
                playerCamera = Camera.main.transform;
        }
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        UpdateAnimationLock();

        if (Time.time >= nextIgnoreRefresh)
        {
            IgnoreOwnColliders();
            nextIgnoreRefresh = Time.time + 0.5f;
        }

        if (!isMounted)
        {
            if (!isFlying)
                ApplyGroundGravity();
            return;
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        if (!isFlying)
        {
            GroundMovement(horizontal, vertical);
            ApplyGroundGravity();

            if (GameSettings.KeyboardCommandsAllowed && Input.GetKeyDown(KeyCode.Space))
                StartTakeoff();
            return;
        }

        if (isTakingOff)
        {
            TakeoffMovement();
            return;
        }

        if (isLanding)
        {
            LandingMovement();
            return;
        }

        if (isLandingAnimationPlaying)
        {
            UpdateLandingAnimation();
            return;
        }

        FlightMovement(horizontal, vertical);

        if (GameSettings.KeyboardCommandsAllowed && Input.GetKeyDown(KeyCode.X))
            StartLanding();
    }

    // Root motion is routed through the CharacterController so collisions still apply.
    private void OnAnimatorMove()
    {
        if (dragonAnimator == null || !dragonAnimator.applyRootMotion)
            return;

        // Landing is driven by code; animation root motion would make the dragon drift.
        if (isLanding)
            return;

        bool cruising = isFlying && !isTakingOff;
        if (cruising && !rootMotionWhileFlying)
            return;

        Vector3 rootDelta = dragonAnimator.deltaPosition;
        if (cruising)
            rootDelta.y = 0f;

        MoveDragon(rootDelta);
        transform.rotation *= dragonAnimator.deltaRotation;
    }

    public void SetMounted(bool mounted)
    {
        isMounted = mounted;

        if (!mounted)
        {
            currentFlightSpeed = 0f;
            currentBankAngle = 0f;
            currentPitchAngle = 0f;
            flightYawInitialized = false;
        }
    }

    public void StartTakeoff()
    {
        if (!isMounted || isFlying)
            return;

        isFlying = true;
        isTakingOff = true;
        verticalVelocity = 0f;
        takeoffTimer = takeoffDuration;
        currentFlightSpeed = 0f;

        flightYaw = transform.eulerAngles.y;
        flightYawInitialized = true;
        currentBankAngle = 0f;
        currentPitchAngle = 0f;

        ResetAnimationParameters();

        if (dragonAnimator != null)
            dragonAnimator.CrossFadeInFixedTime("TakeOff", takeoffTransitionDuration, 0);

        currentAnimation = "TakeOff";
    }

    public void StartLanding()
    {
        if (!isMounted || !isFlying || isTakingOff || isLanding || isLandingAnimationPlaying)
            return;

        isLanding = true;
        landingForwardSpeed = Mathf.Min(currentFlightSpeed, landingGlideSpeed);
        currentFlightSpeed = 0f;
        currentBankAngle = 0f;
        currentPitchAngle = 0f;

        landsAnimationStarted = false;
        landingHeight = TryGetGroundHeight(out float ground) ? ground : 0f;

        bool hasApproachState = dragonAnimator != null
            && dragonAnimator.HasState(0, Animator.StringToHash(landingApproachAnimation));
        PlayAnimation(hasApproachState ? landingApproachAnimation : HoverAnimation);
    }

    public bool PlayOverrideAnimation(string stateName, float duration)
    {
        if (dragonAnimator == null || !dragonAnimator.HasState(0, Animator.StringToHash(stateName)))
            return false;

        ResetAnimationParameters();
        SetBoolIfExists(stateName, true);
        dragonAnimator.CrossFadeInFixedTime(stateName, 0.2f, 0);

        currentAnimation = stateName;
        animationLockTimer = duration;
        return true;
    }

    private void GroundMovement(float horizontal, float vertical)
    {
        LevelOut(landingLevelSpeed);

        bool isTurning = Mathf.Abs(horizontal) > 0.01f;
        bool isMoving = Mathf.Abs(vertical) > 0.01f;

        if (isTurning)
        {
            float turnAmount = horizontal * turnSpeed * Time.deltaTime;
            Quaternion targetRotation = transform.rotation * Quaternion.Euler(0f, turnAmount, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }

        if (isMoving)
            MoveDragon(transform.forward * vertical * moveSpeed * Time.deltaTime);

        PlayAnimation(isMoving || isTurning ? "Walk" : "IdleSimple");
    }

    private void TakeoffMovement()
    {
        MoveDragon(Vector3.up * takeoffLiftSpeed * Time.deltaTime);

        takeoffTimer -= Time.deltaTime;
        if (takeoffTimer > 0f)
            return;

        isTakingOff = false;
        PlayAnimation(HoverAnimation);
    }

    private void FlightMovement(float horizontal, float vertical)
    {
        bool movingForward = vertical > 0.01f || currentFlightSpeed > hoverAnimationThreshold;

        UpdateFlightRotation(horizontal, movingForward);
        UpdateFlightSpeed(vertical);

        // While aiming, the nose tilt is visual only; altitude stays on Space / Left Shift.
        Vector3 moveDirection = transform.forward;
        if (dragonCamera != null && dragonCamera.IsAiming)
        {
            moveDirection.y = 0f;
            if (moveDirection.sqrMagnitude > 0.0001f)
                moveDirection.Normalize();
        }

        MoveDragon(moveDirection * currentFlightSpeed * Time.deltaTime);

        if (!movingForward)
        {
            if (Input.GetKey(KeyCode.Space))
                MoveDragon(Vector3.up * climbSpeed * Time.deltaTime);
            else if (Input.GetKey(KeyCode.LeftShift))
                MoveDragon(Vector3.down * descentSpeed * Time.deltaTime);
        }

        KeepAboveGround();

        PlayAnimation(Mathf.Abs(currentFlightSpeed) > hoverAnimationThreshold ? "FlyingFWD" : HoverAnimation);
    }

    private void UpdateFlightRotation(float horizontal, bool movingForward)
    {
        if (!flightYawInitialized)
        {
            flightYaw = transform.eulerAngles.y;
            flightYawInitialized = true;
        }

        flightYaw += horizontal * turnSpeed * Time.deltaTime;
        currentBankAngle = Mathf.Lerp(currentBankAngle, -horizontal * maxBankAngle, bankSmoothness * Time.deltaTime);

        float targetPitch = 0f;
        if (movingForward)
        {
            if (Input.GetKey(KeyCode.Space))
                targetPitch = -maxPitchAngle;
            else if (Input.GetKey(KeyCode.LeftShift))
                targetPitch = maxPitchAngle;
        }
        currentPitchAngle = Mathf.Lerp(currentPitchAngle, targetPitch, pitchSmoothness * Time.deltaTime);

        Quaternion targetRotation = Quaternion.Euler(currentPitchAngle, flightYaw, currentBankAngle);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, flightRotationSmoothness * Time.deltaTime);
    }

    private void UpdateFlightSpeed(float vertical)
    {
        if (vertical > 0.01f)
            currentFlightSpeed = Mathf.MoveTowards(currentFlightSpeed, flightSpeed, flightAcceleration * Time.deltaTime);
        else if (vertical < -0.01f)
            currentFlightSpeed = Mathf.MoveTowards(currentFlightSpeed, 0f, flightDeceleration * 2f * Time.deltaTime);
        else
            currentFlightSpeed = Mathf.MoveTowards(currentFlightSpeed, 0f, flightDeceleration * Time.deltaTime);

        if (fireBreath != null && fireBreath.IsBreathing)
        {
            float strafeSpeed = Mathf.Min(currentFlightSpeed, flightSpeed * breathingSpeedFactor);
            currentFlightSpeed = Mathf.MoveTowards(currentFlightSpeed, strafeSpeed, flightDeceleration * 3f * Time.deltaTime);
        }
    }

    private void LandingMovement()
    {
        LevelOut(landingLevelSpeed);

        // The ground under a gliding dragon changes, so re-read it every frame.
        if (TryGetGroundHeight(out float ground))
            landingHeight = ground;

        float heightAbove = Mathf.Max(0f, transform.position.y - landingHeight);
        float flare = Mathf.Clamp01(heightAbove / landingFlareHeight);

        // Glide forward while high, then brake to a stop as the feet near the ground.
        landingForwardSpeed = Mathf.MoveTowards(landingForwardSpeed, 0f, flightDeceleration * Time.deltaTime);
        Vector3 forward = transform.forward;
        forward.y = 0f;
        MoveDragon(forward.normalized * landingForwardSpeed * flare * Time.deltaTime);

        // Drop quickly from height and ease in over the last few metres.
        float descentRate = Mathf.Lerp(landingMinDescentSpeed, landingMaxDescentSpeed, Mathf.Clamp01(heightAbove / (landingFlareHeight * 3f)));
        float currentY = transform.position.y;
        float newY = Mathf.MoveTowards(currentY, landingHeight, descentRate * Time.deltaTime);
        MoveDragon(Vector3.up * (newY - currentY));

        // Start the touchdown animation a little above the ground and keep descending through it,
        // so the dragon never hangs in the air waiting for the animation.
        if (useLandsAnimation && !landsAnimationStarted && heightAbove <= landsAnimationHeight)
        {
            landsAnimationStarted = true;
            PlayAnimation("Lands");
        }

        bool reachedGround = transform.position.y - landingHeight < 0.05f;
        bool blockedByGround = (controller.collisionFlags & CollisionFlags.Below) != 0;

        if (!reachedGround && !blockedByGround)
            return;

        isLanding = false;
        verticalVelocity = -2f;
        OnTouchdown();

        if (useLandsAnimation)
        {
            isLandingAnimationPlaying = true;
            if (!landsAnimationStarted)
            {
                landsAnimationStarted = true;
                PlayAnimation("Lands");
            }
        }
        else
        {
            CompleteLanding();
        }
    }

    private void UpdateLandingAnimation()
    {
        LevelOut(landingLevelSpeed);
        ApplyGroundGravity();

        if (dragonAnimator == null)
            return;

        AnimatorStateInfo state = dragonAnimator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName("Lands") || state.normalizedTime < 1f)
            return;

        isLandingAnimationPlaying = false;
        CompleteLanding();
    }

    private void OnTouchdown()
    {
        if (dragonCamera != null)
            dragonCamera.Shake(landingShakeStrength, landingShakeDuration);

        Landed?.Invoke();
    }

    private void CompleteLanding()
    {
        isFlying = false;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        currentFlightSpeed = 0f;
        currentBankAngle = 0f;
        currentPitchAngle = 0f;
        PlayAnimation("IdleSimple");
    }

    // Removes any bank or pitch left over from flight, keeping only the heading.
    private void LevelOut(float speed)
    {
        Quaternion level = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, level, 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    private void KeepAboveGround()
    {
        if (!TryGetGroundHeight(out float ground))
            return;

        float minimumHeight = ground + groundClearance;
        if (transform.position.y < minimumHeight)
            MoveDragon(Vector3.up * (minimumHeight - transform.position.y));
    }

    private bool TryGetGroundHeight(out float height)
    {
        height = 0f;
        float closest = float.MaxValue;
        bool found = false;

        RaycastHit[] hits = Physics.RaycastAll(
            transform.position + Vector3.up * 100f, Vector3.down, 300f, groundLayers, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform) || hit.distance >= closest)
                continue;

            closest = hit.distance;
            height = hit.point.y;
            found = true;
        }

        return found;
    }

    private void MoveDragon(Vector3 delta)
    {
        if (controller == null)
        {
            transform.position += delta;
            return;
        }

        if (!controller.enabled)
        {
            Debug.LogWarning("DragonController: CharacterController was disabled, re-enabling it.");
            controller.enabled = true;
        }

        controller.Move(delta);
    }

    private void ApplyGroundGravity()
    {
        if (controller == null || !controller.enabled)
            return;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += groundGravity * Time.deltaTime;
        controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
    }

    private void IgnoreOwnColliders()
    {
        if (controller == null)
            return;

        foreach (Collider col in GetComponentsInChildren<Collider>(true))
        {
            if (col != controller)
                Physics.IgnoreCollision(controller, col, true);
        }
    }

    private void UpdateAnimationLock()
    {
        if (animationLockTimer <= 0f)
            return;

        animationLockTimer -= Time.deltaTime;
        if (animationLockTimer <= 0f)
            currentAnimation = "";
    }

    private void PlayAnimation(string animationName)
    {
        if (dragonAnimator == null || animationLockTimer > 0f || currentAnimation == animationName)
            return;

        ResetAnimationParameters();
        SetBoolIfExists(animationName, true);
        dragonAnimator.CrossFadeInFixedTime(animationName, GetTransitionDuration(animationName), 0);
        currentAnimation = animationName;
    }

    private float GetTransitionDuration(string animationName)
    {
        switch (animationName)
        {
            case "Walk":
            case "IdleSimple":
                return groundTransitionDuration;
            case "Hover":
            case "FlyingFWD":
                return 0.6f;
            case "TakeOff":
                return takeoffTransitionDuration;
            case "Lands":
                return landingTransitionDuration;
            default:
                return 0.7f;
        }
    }

    private void ResetAnimationParameters()
    {
        foreach (string parameter in AnimationParameters)
            SetBoolIfExists(parameter, false);
    }

    private void SetBoolIfExists(string parameterName, bool value)
    {
        if (dragonAnimator == null)
            return;

        foreach (AnimatorControllerParameter parameter in dragonAnimator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == AnimatorControllerParameterType.Bool)
            {
                dragonAnimator.SetBool(parameterName, value);
                return;
            }
        }
    }
}