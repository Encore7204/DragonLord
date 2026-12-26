using UnityEngine;

public class DragonMount : MonoBehaviour
{
    [Header("References")]
    public Transform mountPoint;
    public GameObject player;
    public PlayerMovement playerMovement;
    public CharacterController playerController;
    public Animator playerAnimator;
    public DragonController dragonController;

    [Header("Cameras")]
    public DragonCameraFollow cameraFollow;
    public Transform dragonCameraTarget;
    public ThirdPersonCamera playerThirdPersonCamera;

    [Header("Interaction")]
    public KeyCode mountKey = KeyCode.E;
    public float mountDistance = 6f;

    private bool isMounted;

    public bool IsMounted => isMounted;

    private void Start()
    {
        if (dragonController == null)
            dragonController = GetComponent<DragonController>();

        if (player == null)
            return;

        if (playerMovement == null || !playerMovement.transform.IsChildOf(player.transform))
            playerMovement = player.GetComponent<PlayerMovement>();

        if (playerController == null || !playerController.transform.IsChildOf(player.transform))
            playerController = player.GetComponent<CharacterController>();

        if (playerAnimator == null)
            playerAnimator = player.GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (!isMounted && Time.timeScale > 0f && GameSettings.KeyboardCommandsAllowed && Input.GetKeyDown(mountKey))
            TryMount();
    }

    public void TryMount()
    {
        if (isMounted || player == null || mountPoint == null)
            return;

        float distance = Vector3.Distance(player.transform.position, transform.position);
        if (distance > mountDistance)
        {
            Debug.Log($"Too far from the dragon to mount ({distance:0.0} m, need {mountDistance} m).");
            return;
        }

        Mount();
    }

    private void Mount()
    {
        isMounted = true;

        if (playerMovement != null)
            playerMovement.enabled = false;

        if (playerController != null)
            playerController.enabled = false;

        if (playerAnimator != null)
        {
            playerAnimator.applyRootMotion = false;
            playerAnimator.SetFloat("Speed", 0f);
            playerAnimator.ResetTrigger("Jump");
        }

        player.transform.SetParent(mountPoint);
        player.transform.localPosition = Vector3.zero;
        player.transform.localRotation = Quaternion.identity;

        if (dragonController != null)
            dragonController.SetMounted(true);
        else
            Debug.LogError("DragonMount: no DragonController assigned.");

        if (playerThirdPersonCamera != null)
            playerThirdPersonCamera.enabled = false;

        if (cameraFollow != null && dragonCameraTarget != null)
            cameraFollow.Activate(dragonCameraTarget);
        else
            Debug.LogError("DragonMount: dragon camera or camera target not assigned.");
    }
}