using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera")]
    public float distance = 4f;
    public float mouseSensitivity = 1.2f;
    public float minPitch = -15f;
    public float maxPitch = 55f;
    public float smoothSpeed = 12f;

    private float yaw;
    private float pitch = 10f;

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError("ThirdPersonCamera: no target assigned.");
            enabled = false;
            return;
        }

        yaw = target.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void LateUpdate()
    {
        if (target == null || Time.timeScale == 0f)
            return;

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity * GameSettings.MouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity * GameSettings.MouseSensitivity, minPitch, maxPitch);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPosition = target.position + rotation * new Vector3(0f, 0f, -distance);

        transform.position = Vector3.Lerp(transform.position, desiredPosition, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        transform.LookAt(target.position);
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}