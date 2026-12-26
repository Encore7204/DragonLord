using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float sprintSpeed = 8f;
    public float rotationSpeed = 10f;

    [Header("Camera")]
    public Transform cameraTransform;

    [Header("Jump and Gravity")]
    public float jumpHeight = 2f;
    public float gravity = -20f;

    [Header("Stamina")]
    public float maxStamina = 100f;
    public float staminaDrainRate = 20f;
    public float staminaRecoveryRate = 15f;

    [Header("Animation")]
    public Animator animator;

    private CharacterController controller;
    private float verticalVelocity;

    public float CurrentStamina { get; private set; }

    private void Start()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        CurrentStamina = maxStamina;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        Vector3 movement = GetCameraRelativeInput();
        bool isMoving = movement.sqrMagnitude > 0.01f;

        if (isMoving)
        {
            Quaternion targetRotation = Quaternion.LookRotation(movement);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        UpdateVerticalVelocity();

        bool isSprinting = Input.GetKey(KeyCode.LeftShift) && isMoving && CurrentStamina > 0f;
        UpdateStamina(isSprinting);

        if (animator != null)
            animator.SetFloat("Speed", isMoving ? (isSprinting ? 2f : 1f) : 0f);

        float speed = isSprinting ? sprintSpeed : moveSpeed;
        Vector3 velocity = movement * speed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private Vector3 GetCameraRelativeInput()
    {
        Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 movement = forward * Input.GetAxis("Vertical") + right * Input.GetAxis("Horizontal");
        return Vector3.ClampMagnitude(movement, 1f);
    }

    private void UpdateVerticalVelocity()
    {
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (controller.isGrounded && Input.GetKeyDown(KeyCode.Space))
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            if (animator != null)
                animator.SetTrigger("Jump");
        }

        verticalVelocity += gravity * Time.deltaTime;
    }

    private void UpdateStamina(bool isSprinting)
    {
        float change = isSprinting ? -staminaDrainRate : staminaRecoveryRate;
        CurrentStamina = Mathf.Clamp(CurrentStamina + change * Time.deltaTime, 0f, maxStamina);
    }
}