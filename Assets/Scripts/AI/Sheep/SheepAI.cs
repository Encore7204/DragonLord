using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum SheepBrain { NoAI, FleeOnly, FleeAndFlock, FullAI }
public enum SheepState { Graze, Alert, Flee, Dodge, Dead }

[RequireComponent(typeof(NavMeshAgent))]
public class SheepAI : MonoBehaviour, IDragonFireTarget
{
    private const float RepathInterval = 0.2f;

    private static readonly float[] SteerAngles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
    private static readonly Color CharredColour = new Color(0.15f, 0.12f, 0.1f);

    public static readonly List<SheepAI> All = new List<SheepAI>();
    public static int TotalBurned;
    public static int TotalEaten;
    public static int TotalDodges;

    public static event System.Action<SheepAI> SheepBurned;
    public static event System.Action<SheepAI, float> SheepEaten;

    [Header("Brain")]
    public SheepBrain brain = SheepBrain.FullAI;

    [Header("References")]
    public Transform dragon;
    public DragonFireBreath dragonFire;
    public Animator animator;
    [Tooltip("Centre of the grazing area. Defaults to the spawn position.")]
    public Transform homeArea;

    [Header("Grazing")]
    public float wanderRadius = 15f;
    public float grazeSpeed = 1.2f;
    public float minGrazeWait = 2f;
    public float maxGrazeWait = 5f;

    [Header("Detection")]
    public float alertRadius = 30f;
    public float safeRadius = 45f;
    public float alertTime = 0.4f;

    [Header("Fleeing")]
    public float fleeSpeed = 6f;
    public float fleeWeight = 2f;
    public float steerLookAhead = 8f;

    [Header("Flocking")]
    public float neighbourRadius = 6f;
    public float separationRadius = 2f;
    public float separationWeight = 1.5f;
    public float cohesionWeight = 0.6f;
    public float alignmentWeight = 0.5f;

    [Header("Fire Dodging")]
    public float dodgeSpeed = 9f;
    public float dodgeMargin = 4f;
    [Tooltip("Seconds ahead the sheep's position is predicted when checking the flame.")]
    public float predictTime = 0.5f;

    [Header("Debug")]
    public bool showStateLabel = true;

    [Header("Health and Food")]
    public float maxHealth = 30f;
    public float staminaWhenEaten = 40f;
    public float eatDistance = 6f;

    private NavMeshAgent agent;
    private DragonController dragonController;
    private Vector3 homePosition;
    private float stateTimer;
    private float repathTimer;
    private bool animatorHasSpeed;
    private GUIStyle labelStyle;

    public SheepState State { get; private set; }
    public float Health { get; private set; }

    private bool UsesFlocking => brain == SheepBrain.FleeAndFlock || brain == SheepBrain.FullAI;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        TotalBurned = 0;
        TotalEaten = 0;
        TotalDodges = 0;
        SheepBurned = null;
        SheepEaten = null;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        Health = maxHealth;
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        if (dragon == null)
        {
            DragonController found = FindFirstObjectByType<DragonController>();
            if (found != null)
                dragon = found.transform;
        }

        if (dragon != null)
        {
            dragonController = dragon.GetComponent<DragonController>();
            if (dragonFire == null)
                dragonFire = dragon.GetComponent<DragonFireBreath>();
        }

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float)
                    animatorHasSpeed = true;
            }
        }

        homePosition = homeArea != null ? homeArea.position : transform.position;
        EnterGraze();
    }

    private void Update()
    {
        if (State == SheepState.Dead)
        {
            TryToBeEaten();
            return;
        }

        if (animatorHasSpeed && agent.enabled)
            animator.SetFloat("Speed", agent.velocity.magnitude);

        if (brain == SheepBrain.NoAI || dragon == null)
        {
            UpdateGraze();
            return;
        }

        if (brain == SheepBrain.FullAI && InFireDanger(out Vector3 escapeDirection))
        {
            Dodge(escapeDirection);
            return;
        }

        float dragonDistance = FlatDistance(transform.position, dragon.position);

        switch (State)
        {
            case SheepState.Graze:
                UpdateGraze();
                if (dragonDistance < alertRadius)
                    EnterAlert();
                break;

            case SheepState.Alert:
                FaceTowards(dragon.position);
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                    EnterFlee();
                break;

            case SheepState.Flee:
                agent.speed = fleeSpeed;
                SteerTowards(ComputeFleeDirection());
                if (dragonDistance > safeRadius)
                    EnterGraze();
                break;

            case SheepState.Dodge:
                if (dragonDistance < safeRadius)
                    EnterFlee();
                else
                    EnterGraze();
                break;
        }
    }

    private void OnGUI()
    {
        if (!showStateLabel || !GameUI.HudVisible || Camera.main == null)
            return;

        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.6f);
        if (screen.z < 0f || screen.z > 80f)
            return;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 13 };

        if (DebugOverlay.ShowAILabels)
        {
            labelStyle.normal.textColor = StateColour(State);
            GUI.Label(new Rect(screen.x - 50f, Screen.height - screen.y - 10f, 100f, 20f), State.ToString().ToUpper(), labelStyle);
        }

        // Sheep only show a health bar once they have been hurt, to keep the flock uncluttered.
        if (State != SheepState.Dead && (Health < maxHealth || DebugOverlay.ShowAILabels))
            GuardAI.DrawHealthBar(screen, maxHealth > 0f ? Health / maxHealth : 0f, 40f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, alertRadius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, safeRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, neighbourRadius);
    }

    public void TakeFireDamage(float amount, Vector3 fireOrigin)
    {
        if (State == SheepState.Dead)
            return;

        Health -= amount;
        if (Health <= 0f)
            Die();
    }

    private void EnterGraze()
    {
        State = SheepState.Graze;
        stateTimer = Random.Range(minGrazeWait, maxGrazeWait);

        if (agent.enabled)
        {
            agent.speed = grazeSpeed;
            agent.ResetPath();
        }
    }

    private void EnterAlert()
    {
        State = SheepState.Alert;
        stateTimer = alertTime;
        agent.ResetPath();
    }

    private void EnterFlee()
    {
        State = SheepState.Flee;
        repathTimer = 0f;
    }

    private void Dodge(Vector3 escapeDirection)
    {
        if (State != SheepState.Dodge)
        {
            State = SheepState.Dodge;
            TotalDodges++;
            repathTimer = 0f;
        }

        agent.speed = dodgeSpeed;
        SteerTowards(escapeDirection);
    }

    private void UpdateGraze()
    {
        if (!agent.enabled)
            return;

        agent.speed = grazeSpeed;

        if (agent.pathPending || agent.remainingDistance > 0.5f)
            return;

        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f)
            return;

        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        if (NavMesh.SamplePosition(homePosition + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 3f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        stateTimer = Random.Range(minGrazeWait, maxGrazeWait);
    }

    private Vector3 ComputeFleeDirection()
    {
        Vector3 away = transform.position - dragon.position;
        away.y = 0f;

        Vector3 steering = away.normalized * fleeWeight;
        if (UsesFlocking)
            steering += ComputeFlocking();

        return steering;
    }

    private Vector3 ComputeFlocking()
    {
        Vector3 separation = Vector3.zero;
        Vector3 centre = Vector3.zero;
        Vector3 heading = Vector3.zero;
        int neighbours = 0;

        foreach (SheepAI other in All)
        {
            if (other == this || other.State == SheepState.Dead)
                continue;

            Vector3 offset = transform.position - other.transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;

            if (distance > neighbourRadius || distance < 0.001f)
                continue;

            neighbours++;
            centre += other.transform.position;

            if (other.agent != null && other.agent.enabled)
                heading += other.agent.velocity;

            if (distance < separationRadius)
                separation += offset / (distance * distance);
        }

        if (neighbours == 0)
            return Vector3.zero;

        Vector3 cohesion = centre / neighbours - transform.position;
        cohesion.y = 0f;
        heading.y = 0f;

        return separation.normalized * separationWeight
             + cohesion.normalized * cohesionWeight
             + heading.normalized * alignmentWeight;
    }

    // Converts a steering direction into a NavMesh destination, trying wider angles if the way is blocked.
    private void SteerTowards(Vector3 direction)
    {
        repathTimer -= Time.deltaTime;
        if (repathTimer > 0f || !agent.enabled)
            return;
        repathTimer = RepathInterval;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;
        direction.Normalize();

        foreach (float angle in SteerAngles)
        {
            Vector3 target = transform.position + Quaternion.Euler(0f, angle, 0f) * direction * steerLookAhead;

            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                && !NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private bool InFireDanger(out Vector3 escapeDirection)
    {
        escapeDirection = Vector3.zero;

        if (dragonFire == null || !dragonFire.IsBreathing)
            return false;

        Vector3 position = transform.position;
        Vector3 predicted = position + agent.velocity * predictTime;

        if (!dragonFire.IsPointInFire(position, dodgeMargin) && !dragonFire.IsPointInFire(predicted, dodgeMargin))
            return false;

        Vector3 start = dragonFire.FireOrigin;
        Vector3 fireDirection = dragonFire.FireDirection;
        Vector3 end = start + fireDirection * dragonFire.FireRange;

        escapeDirection = position - ClosestPointOnSegment(start, end, position);
        escapeDirection.y = 0f;

        if (escapeDirection.sqrMagnitude < 0.01f)
            escapeDirection = Vector3.Cross(Vector3.up, new Vector3(fireDirection.x, 0f, fireDirection.z));

        return true;
    }

    private void Die()
    {
        State = SheepState.Dead;
        TotalBurned++;

        if (agent.enabled)
        {
            agent.ResetPath();
            agent.enabled = false;
        }

        if (animatorHasSpeed)
            animator.SetFloat("Speed", 0f);

        if (animator != null && animator.HasState(0, Animator.StringToHash("Death")))
            animator.Play("Death");
        else
            transform.rotation *= Quaternion.Euler(0f, 0f, 90f);

        foreach (Renderer meshRenderer in GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in meshRenderer.materials)
            {
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", CharredColour);
                if (material.HasProperty("_Color")) material.SetColor("_Color", CharredColour);
            }
        }

        Debug.Log($"{name} was burned.");
        SheepBurned?.Invoke(this);
    }

    private void TryToBeEaten()
    {
        if (dragon == null || dragonFire == null)
            return;

        if (dragonController != null && (dragonController.IsFlying || !dragonController.IsMounted))
            return;

        if (FlatDistance(transform.position, dragon.position) > eatDistance)
            return;

        dragonFire.RestoreStamina(staminaWhenEaten);
        TotalEaten++;
        Debug.Log($"Dragon ate {name} (+{staminaWhenEaten} stamina).");
        SheepEaten?.Invoke(this, staminaWhenEaten);
        Destroy(gameObject);
    }

    private void FaceTowards(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 8f * Time.deltaTime);
    }

    private static Color StateColour(SheepState state)
    {
        switch (state)
        {
            case SheepState.Alert: return Color.yellow;
            case SheepState.Flee: return new Color(1f, 0.6f, 0.2f);
            case SheepState.Dodge: return Color.cyan;
            case SheepState.Dead: return Color.red;
            default: return Color.white;
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float t = Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f);
        return a + ab * Mathf.Clamp01(t);
    }
}