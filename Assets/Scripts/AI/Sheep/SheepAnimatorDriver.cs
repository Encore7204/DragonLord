using UnityEngine;
using UnityEngine.AI;

public class SheepAnimatorDriver : MonoBehaviour
{
    private const float CrossFadeTime = 0.2f;

    public Animator animator;

    [Header("Animator States")]
    public string idleState = "idle";
    public string walkState = "walk_forward";
    public string trotState = "trot_forward";
    public string runState = "run_forward";

    [Header("Speed Thresholds (m/s)")]
    public float walkAbove = 0.2f;
    public float trotAbove = 2.5f;
    public float runAbove = 4.5f;
    [Tooltip("Scale playback speed with movement speed.")]
    public bool matchPlaybackSpeed = true;

    private NavMeshAgent agent;
    private SheepAI sheep;
    private string currentState;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        sheep = GetComponent<SheepAI>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator != null)
            animator.applyRootMotion = false;
    }

    private void Update()
    {
        if (animator == null || !animator.enabled)
            return;

        if (sheep != null && sheep.State == SheepState.Dead)
        {
            animator.speed = 0f;
            animator.enabled = false;
            return;
        }

        float speed = agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
        string wanted = StateForSpeed(speed);

        // The pack's own transitions drift between states, so the wanted state is re-applied when needed.
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (wanted != currentState || (!info.IsName(wanted) && !animator.IsInTransition(0)))
        {
            animator.CrossFadeInFixedTime(wanted, CrossFadeTime, 0);
            currentState = wanted;
        }

        if (matchPlaybackSpeed)
        {
            float referenceSpeed = ReferenceSpeed(wanted);
            animator.speed = referenceSpeed > 0f ? Mathf.Clamp(speed / referenceSpeed, 0.6f, 1.6f) : 1f;
        }
    }

    private string StateForSpeed(float speed)
    {
        if (speed > runAbove) return runState;
        if (speed > trotAbove) return trotState;
        if (speed > walkAbove) return walkState;
        return idleState;
    }

    private float ReferenceSpeed(string state)
    {
        if (state == runState) return 6f;
        if (state == trotState) return 3.5f;
        if (state == walkState) return 1.5f;
        return 0f;
    }
}