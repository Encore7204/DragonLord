using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum GuardBrain { DistanceOnly, Bayesian }
public enum GuardRole { Spearman, Crossbowman }
public enum GuardState { Patrol, Suspicious, Alert, TakeCover, Dead }

public class GuardAI : MonoBehaviour, IDragonFireTarget
{
    private const int ClueCount = 6;
    private const int ClueNear = 0;
    private const int ClueLow = 1;
    private const int ClueFire = 2;
    private const int ClueHit = 3;
    private const int ClueApproach = 4;
    private const int ClueAlarm = 5;

    private static readonly Color CharredColour = new Color(0.15f, 0.12f, 0.1f);
    private static readonly string[] CoverWords = { "crate", "barrel", "box", "cart", "wagon", "rock", "stone", "boulder", "cover" };

    // P(clue | attack), P(clue | no attack)
    private static readonly float[,] Likelihood =
    {
        { 0.95f, 0.20f }, // near
        { 0.80f, 0.30f }, // low
        { 0.50f, 0.03f }, // fire
        { 0.50f, 0.02f }, // hit
        { 0.60f, 0.25f }, // approach
        { 0.40f, 0.05f }  // alarm
    };

    public static readonly List<GuardAI> All = new List<GuardAI>();
    public static event System.Action<GuardAI> AlarmRaised;
    public static event System.Action<GuardAI> GuardKilled;

    private static List<Transform> sceneCover;

    [Header("Role")]
    public GuardRole role = GuardRole.Spearman;
    public GuardBrain brain = GuardBrain.Bayesian;

    [Header("Post")]
    public Transform post;
    public float postRadius = 45f;
    [Tooltip("0 = stand still.")]
    public float patrolRadius = 12f;

    [Header("Bayesian Brain")]
    [Range(0.01f, 0.5f)] public float basePrior = 0.05f;
    [Range(0.5f, 1f)] public float pStay = 0.95f;
    [Range(0f, 0.3f)] public float pStart = 0.03f;
    public float thinkInterval = 0.5f;
    public float suspiciousAt = 0.35f;
    public float alertAt = 0.7f;
    public float calmBelow = 0.45f;
    public float lowAltitude = 25f;
    public float clueMemory = 6f;

    [Header("Attack")]
    public GameObject projectilePrefab;
    public Transform throwPoint;
    public float attackRange = 25f;
    public float attackCooldown = 2.5f;
    public float damage = 8f;
    public float projectileSpeed = 40f;
    public float inaccuracy = 4f;

    [Header("Ammo")]
    public int maxSpears = 2;
    public float pickupTime = 1.5f;
    public float crossbowReloadTime = 3f;
    public float rackSearchRadius = 80f;

    [Header("Cover")]
    [Tooltip("Leave empty to find nearby crates, barrels, carts and rocks automatically.")]
    public Transform[] coverObjects;
    public float coverSearchRadius = 25f;

    [Header("Health")]
    public float health = 180f;

    [Header("Debug")]
    public bool showLabel = true;

    public readonly bool[] Clues = new bool[ClueCount];

    private NavMeshAgent agent;
    private Animator animator;
    private Transform dragon;
    private DragonController dragonController;
    private DragonFireBreath dragonFire;
    private CharacterController dragonBody;

    private Vector3 home;
    private Vector3 patrolTarget;
    private Vector3 lastDragonPos;
    private Vector3 dragonVelocity;

    private float thinkTimer;
    private float attackTimer;
    private float patrolWait;
    private float coverTimer;
    private float reloadTimer;
    private float pickupTimer;
    private float lastFireNearPost = -999f;
    private float lastPostHit = -999f;
    private float lastAlarmHeard = -999f;

    private Transform currentCover;
    private GuardSupplyPoint rack;
    private bool fetching;
    private GUIStyle labelStyle;

    public GuardState State { get; private set; } = GuardState.Patrol;
    public float Belief { get; private set; }
    public float AlertSince { get; private set; } = -1f;
    public float MaxHealth { get; private set; }
    public int Spears { get; private set; }
    public bool IsReloading => role == GuardRole.Crossbowman && reloadTimer > 0f;
    public bool IsFetchingSpears => fetching;

    private Vector3 PostPosition => post != null ? post.position : home;
    private bool CanMove => agent != null && agent.enabled && agent.isOnNavMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AlarmRaised = null;
        GuardKilled = null;
        All.Clear();
        sceneCover = null;
    }

    private void Awake()
    {
        MaxHealth = health;
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        home = transform.position;
        patrolTarget = home;
        Belief = basePrior;

        if (role == GuardRole.Crossbowman)
        {
            if (attackRange < 40f) attackRange = 70f;
            if (projectileSpeed < 50f) projectileSpeed = 60f;
        }

        if (GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.height = 2f;
            capsule.radius = 0.4f;
            capsule.center = Vector3.up;
        }
    }

    private void OnEnable()
    {
        All.Add(this);
        DragonFireBreath.FireStarted += OnFireStarted;
        SheepAI.SheepBurned += OnSheepBurned;
        FortGate.GateDamaged += OnGateDamaged;
        AlarmRaised += OnAlarm;
    }

    private void OnDisable()
    {
        All.Remove(this);
        DragonFireBreath.FireStarted -= OnFireStarted;
        SheepAI.SheepBurned -= OnSheepBurned;
        FortGate.GateDamaged -= OnGateDamaged;
        AlarmRaised -= OnAlarm;
    }

    private void Start()
    {
        dragonController = FindFirstObjectByType<DragonController>();
        if (dragonController != null)
        {
            dragon = dragonController.transform;
            dragonFire = dragon.GetComponent<DragonFireBreath>();
            dragonBody = dragon.GetComponent<CharacterController>();
            lastDragonPos = dragon.position;
        }

        if (post == null)
            post = transform;

        if (coverObjects == null || coverObjects.Length == 0)
            coverObjects = FindNearbyCover();

        Spears = maxSpears;
        attackTimer = Random.Range(0f, attackCooldown);
        thinkTimer = Random.Range(0f, thinkInterval);
    }

    private void Update()
    {
        if (State == GuardState.Dead || dragon == null)
            return;

        thinkTimer -= Time.deltaTime;
        if (thinkTimer <= 0f)
        {
            Think(thinkInterval - thinkTimer);
            thinkTimer = thinkInterval;
        }

        if (State != GuardState.TakeCover && IsInFire(3f))
            DecideState();

        attackTimer -= Time.deltaTime;
        if (reloadTimer > 0f)
            reloadTimer -= Time.deltaTime;

        bool needsSpears = role == GuardRole.Spearman && Spears < maxSpears
            && (Spears == 0 || State == GuardState.Patrol) && State != GuardState.TakeCover;

        if (needsSpears)
        {
            if (FetchSpears())
            {
                UpdateAnimator();
                return;
            }
        }
        else
        {
            fetching = false;
        }

        Act();
        UpdateAnimator();
    }

    private void OnGUI()
    {
        if (!showLabel || !GameUI.HudVisible || Camera.main == null)
            return;

        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.4f);
        if (screen.z < 0f || screen.z > 150f)
            return;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 13 };

        if (DebugOverlay.ShowAILabels)
        {
            labelStyle.normal.textColor = StateColour(State);
            GUI.Label(new Rect(screen.x - 70f, Screen.height - screen.y - 10f, 140f, 20f), LabelText(), labelStyle);
        }

        if (State != GuardState.Dead)
            DrawHealthBar(screen, MaxHealth > 0f ? health / MaxHealth : 0f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireSphere(post != null ? post.position : transform.position, postRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (coverObjects == null)
            return;

        Gizmos.color = Color.cyan;
        foreach (Transform cover in coverObjects)
        {
            if (cover != null)
                Gizmos.DrawLine(transform.position, cover.position);
        }
    }

    public void TakeFireDamage(float amount, Vector3 fireOrigin)
    {
        if (State == GuardState.Dead)
            return;

        health -= amount;
        if (health <= 0f)
            Die();
    }

    public static void DrawHealthBar(Vector3 screenPos, float fraction, float width = 60f)
    {
        float x = screenPos.x - width * 0.5f;
        float y = Screen.height - screenPos.y + 10f;
        fraction = Mathf.Clamp01(fraction);

        Color previous = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, width + 2f, 8f), Texture2D.whiteTexture);

        GUI.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.3f, 0.9f, 0.3f), fraction);
        GUI.DrawTexture(new Rect(x, y, width * fraction, 6f), Texture2D.whiteTexture);

        GUI.color = previous;
    }

    private void OnFireStarted(DragonFireBreath fire)
    {
        if (Flat(fire.FireOrigin, PostPosition) < postRadius + fire.MaxReach)
            lastFireNearPost = Time.time;
    }

    private void OnSheepBurned(SheepAI sheep)
    {
        if (role == GuardRole.Spearman && Flat(sheep.transform.position, PostPosition) < postRadius)
            lastPostHit = Time.time;
    }

    private void OnGateDamaged(FortGate gate, float amount)
    {
        if (role == GuardRole.Crossbowman && Flat(gate.transform.position, PostPosition) < postRadius)
            lastPostHit = Time.time;
    }

    private void OnAlarm(GuardAI other)
    {
        if (other != this && Vector3.Distance(other.transform.position, transform.position) < 80f)
            lastAlarmHeard = Time.time;
    }

    private void Think(float deltaTime)
    {
        dragonVelocity = (dragon.position - lastDragonPos) / Mathf.Max(0.01f, deltaTime);
        lastDragonPos = dragon.position;

        UpdateClues();

        Belief = brain == GuardBrain.Bayesian
            ? UpdateBelief(Belief)
            : (Clues[ClueNear] ? 1f : 0f);

        DecideState();
    }

    private void UpdateClues()
    {
        Vector3 centre = DragonCentre();
        float distanceToPost = Flat(centre, PostPosition);

        Vector3 toPost = PostPosition - centre;
        toPost.y = 0f;
        Vector3 flatVelocity = dragonVelocity;
        flatVelocity.y = 0f;

        Clues[ClueNear] = distanceToPost < postRadius;
        Clues[ClueLow] = !dragonController.IsFlying || HeightAboveGround(centre) < lowAltitude;
        Clues[ClueFire] = Time.time - lastFireNearPost < clueMemory;
        Clues[ClueHit] = Time.time - lastPostHit < clueMemory;
        Clues[ClueApproach] = distanceToPost < postRadius * 2.5f && toPost.sqrMagnitude > 1f
            && Vector3.Dot(flatVelocity, toPost.normalized) > 3f;
        Clues[ClueAlarm] = Time.time - lastAlarmHeard < clueMemory;
    }

    // Two-state Bayes filter: predict with the transition model, then apply each clue in log-odds.
    private float UpdateBelief(float belief)
    {
        float prior = Mathf.Clamp(belief * pStay + (1f - belief) * pStart, 0.001f, 0.999f);
        float logOdds = Mathf.Log(prior / (1f - prior));

        for (int i = 0; i < ClueCount; i++)
        {
            float pAttack = Likelihood[i, 0];
            float pCalm = Likelihood[i, 1];
            logOdds += Clues[i]
                ? Mathf.Log(pAttack / pCalm)
                : Mathf.Log((1f - pAttack) / (1f - pCalm));
        }

        return 1f / (1f + Mathf.Exp(-logOdds));
    }

    private void DecideState()
    {
        if (IsInFire(2f))
        {
            if (State != GuardState.TakeCover)
            {
                currentCover = PickCover();
                coverTimer = currentCover != null ? 3f : 1.5f;
            }
            SetState(GuardState.TakeCover);
            return;
        }

        if (State == GuardState.TakeCover && coverTimer > 0f)
            return;

        if (State == GuardState.Alert)
        {
            if (Belief < calmBelow)
                SetState(Belief >= suspiciousAt ? GuardState.Suspicious : GuardState.Patrol);
        }
        else if (Belief >= alertAt)
        {
            SetState(GuardState.Alert);
        }
        else
        {
            SetState(Belief >= suspiciousAt ? GuardState.Suspicious : GuardState.Patrol);
        }
    }

    private void SetState(GuardState newState)
    {
        if (newState == State)
            return;

        if (newState == GuardState.Alert)
        {
            AlertSince = Time.time;
            AlarmRaised?.Invoke(this);
        }

        State = newState;
    }

    private void Act()
    {
        switch (State)
        {
            case GuardState.Patrol:
                Patrol();
                break;
            case GuardState.Suspicious:
                Stop();
                FaceTowards(dragon.position);
                break;
            case GuardState.Alert:
                Attack();
                break;
            case GuardState.TakeCover:
                coverTimer -= Time.deltaTime;
                TakeCover();
                break;
        }
    }

    private void Patrol()
    {
        if (!CanMove || patrolRadius <= 0f)
        {
            Stop();
            return;
        }

        if (agent.pathPending || agent.remainingDistance >= 0.6f)
            return;

        patrolWait -= Time.deltaTime;
        if (patrolWait > 0f)
            return;

        Vector2 offset = Random.insideUnitCircle * patrolRadius;
        if (NavMesh.SamplePosition(home + new Vector3(offset.x, 0f, offset.y), out NavMeshHit hit, 4f, NavMesh.AllAreas))
            patrolTarget = hit.position;

        agent.speed = 1.6f;
        agent.SetDestination(patrolTarget);
        patrolWait = Random.Range(2f, 5f);
    }

    // Returns true while the guard is busy re-arming.
    private bool FetchSpears()
    {
        if (rack == null || !rack.isActiveAndEnabled)
            rack = GuardSupplyPoint.Nearest(transform.position, rackSearchRadius);

        if (rack == null || !CanMove)
        {
            pickupTimer += Time.deltaTime;
            if (pickupTimer >= pickupTime * 2f)
            {
                Spears = maxSpears;
                pickupTimer = 0f;
            }
            fetching = Spears < maxSpears;
            return fetching && Spears == 0;
        }

        fetching = true;

        if (Flat(transform.position, rack.transform.position) > rack.pickupRadius)
        {
            agent.speed = 4.5f;
            if (NavMesh.SamplePosition(rack.transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
            pickupTimer = 0f;
            return true;
        }

        Stop();
        FaceTowards(rack.transform.position);

        pickupTimer += Time.deltaTime;
        if (pickupTimer < pickupTime)
            return true;

        Spears = maxSpears;
        pickupTimer = 0f;
        fetching = false;
        return false;
    }

    private void Attack()
    {
        Vector3 target = DragonCentre();
        float distance = Vector3.Distance(transform.position, target);

        if (CanMove && role == GuardRole.Spearman)
            ApproachDragon(target, distance);

        FaceTowards(target);

        bool hasAmmo = role == GuardRole.Spearman ? Spears > 0 : reloadTimer <= 0f;
        if (!hasAmmo || distance > attackRange || attackTimer > 0f || !HasLineOfSight(target))
            return;

        Throw(target);
        attackTimer = attackCooldown * Random.Range(0.85f, 1.15f);

        if (role == GuardRole.Spearman)
            Spears--;
        else
            reloadTimer = crossbowReloadTime;
    }

    private void ApproachDragon(Vector3 target, float distance)
    {
        bool dragonOnGround = !dragonController.IsFlying;
        bool nearPost = Flat(target, PostPosition) < postRadius * 1.5f;

        if (distance <= attackRange * 0.8f || !dragonOnGround || !nearPost)
        {
            Stop();
            return;
        }

        Vector3 goal = target + (transform.position - target).normalized * attackRange * 0.6f;
        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 6f, NavMesh.AllAreas))
        {
            agent.speed = 4f;
            agent.SetDestination(hit.position);
        }
    }

    private void Throw(Vector3 target)
    {
        Vector3 origin = throwPoint != null
            ? throwPoint.position
            : transform.position + Vector3.up * 1.6f + transform.forward * 0.6f;

        float travelTime = Vector3.Distance(origin, target) / projectileSpeed;
        Vector3 leadPoint = target + dragonVelocity * travelTime;

        Vector3 direction = (leadPoint - origin).normalized;
        direction = Quaternion.Euler(Random.Range(-inaccuracy, inaccuracy), Random.Range(-inaccuracy, inaccuracy), 0f) * direction;

        GuardProjectile.Spawn(projectilePrefab, role == GuardRole.Spearman, origin, direction, projectileSpeed, damage, transform);

        if (animator != null && HasParameter("Attack"))
            animator.SetTrigger("Attack");
    }

    private void TakeCover()
    {
        if (!CanMove)
        {
            Stop();
            return;
        }

        if (currentCover != null && TryGetCoverSpot(currentCover, out Vector3 spot))
        {
            agent.speed = 7f;
            agent.SetDestination(spot);
            return;
        }

        Vector3 fireDirection = dragon.forward;
        fireDirection.y = 0f;

        Vector3 side = Vector3.Cross(Vector3.up, fireDirection).normalized;
        if (Vector3.Dot(transform.position - dragon.position, side) < 0f)
            side = -side;

        if (NavMesh.SamplePosition(transform.position + side * 6f, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            agent.speed = 7f;
            agent.SetDestination(hit.position);
        }
    }

    private void Die()
    {
        State = GuardState.Dead;
        Stop();

        if (animator != null && HasParameter("Speed"))
            animator.SetFloat("Speed", 0f);

        if (agent != null)
            agent.enabled = false;

        if (animator != null && HasParameter("Die"))
            animator.SetTrigger("Die");
        else
            transform.rotation *= Quaternion.Euler(90f, 0f, 0f);

        foreach (Renderer meshRenderer in GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in meshRenderer.materials)
            {
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", CharredColour);
                if (material.HasProperty("_Color")) material.SetColor("_Color", CharredColour);
            }
        }

        Debug.Log($"{name} ({role}) was burned.");
        GuardKilled?.Invoke(this);
    }

    private Transform[] FindNearbyCover()
    {
        if (sceneCover == null)
            sceneCover = CollectSceneCover();

        List<Transform> nearby = new List<Transform>();
        foreach (Transform cover in sceneCover)
        {
            if (cover != null && Vector3.Distance(cover.position, home) < coverSearchRadius + patrolRadius)
                nearby.Add(cover);
        }
        return nearby.ToArray();
    }

    private static List<Transform> CollectSceneCover()
    {
        List<Transform> found = new List<Transform>();

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.GetComponentInParent<GuardAI>() != null || t.GetComponentInParent<SheepAI>() != null)
                continue;

            bool isCover = IsCoverName(t.name)
                && t.GetComponentInChildren<Renderer>() != null
                && (t.parent == null || !IsCoverName(t.parent.name));

            if (isCover)
                found.Add(t);
        }

        return found;
    }

    private static bool IsCoverName(string objectName)
    {
        string lower = objectName.ToLowerInvariant();
        foreach (string word in CoverWords)
        {
            if (lower.Contains(word))
                return true;
        }
        return false;
    }

    private Transform PickCover()
    {
        if (!CanMove || coverObjects == null)
            return null;

        Transform best = null;
        float bestDistance = coverSearchRadius;

        foreach (Transform cover in coverObjects)
        {
            if (cover == null)
                continue;

            float distance = Vector3.Distance(transform.position, cover.position);
            if (distance < bestDistance && TryGetCoverSpot(cover, out _))
            {
                bestDistance = distance;
                best = cover;
            }
        }

        return best;
    }

    // The point just behind a cover object, on the side away from the dragon.
    private bool TryGetCoverSpot(Transform cover, out Vector3 spot)
    {
        Vector3 away = cover.position - dragon.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;

        Renderer coverRenderer = cover.GetComponentInChildren<Renderer>();
        float size = coverRenderer != null ? Mathf.Max(coverRenderer.bounds.extents.x, coverRenderer.bounds.extents.z) : 1f;

        Vector3 goal = cover.position + away.normalized * (size + 0.8f);
        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            spot = hit.position;
            return true;
        }

        spot = goal;
        return false;
    }

    private bool IsInFire(float margin)
    {
        return dragonFire != null && dragonFire.IsBreathing && dragonFire.IsPointInFire(transform.position, margin);
    }

    private void Stop()
    {
        if (CanMove && !agent.isStopped)
            agent.ResetPath();
    }

    private Vector3 DragonCentre()
    {
        return dragonBody != null ? dragonBody.bounds.center : dragon.position + Vector3.up * 2f;
    }

    private void FaceTowards(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
            return;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
    }

    private bool HasLineOfSight(Vector3 target)
    {
        Vector3 eye = transform.position + Vector3.up * 1.7f;
        Vector3 toTarget = target - eye;

        foreach (RaycastHit hit in Physics.RaycastAll(eye, toTarget.normalized, toTarget.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            bool ignored = hit.transform.IsChildOf(transform)
                || hit.collider.GetComponentInParent<DragonController>() != null
                || hit.collider.GetComponentInParent<GuardAI>() != null;

            if (!ignored)
                return false;
        }

        return true;
    }

    private void UpdateAnimator()
    {
        if (animator != null && HasParameter("Speed"))
            animator.SetFloat("Speed", CanMove ? agent.velocity.magnitude : 0f);
    }

    private bool HasParameter(string parameterName)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName)
                return true;
        }
        return false;
    }

    private string LabelText()
    {
        if (State == GuardState.Dead)
            return "DEAD";

        if (fetching)
            return $"GETTING SPEARS {Belief:0.00}";

        string text = $"{State.ToString().ToUpper()} {Belief:0.00}";
        if (IsReloading)
            return text + "  (reloading)";
        if (role == GuardRole.Spearman)
            return text + $"  [{Spears}]";
        return text;
    }

    private static Color StateColour(GuardState state)
    {
        switch (state)
        {
            case GuardState.Suspicious: return Color.yellow;
            case GuardState.Alert: return new Color(1f, 0.35f, 0.25f);
            case GuardState.TakeCover: return Color.cyan;
            case GuardState.Dead: return Color.gray;
            default: return Color.white;
        }
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static float HeightAboveGround(Vector3 point)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null)
            return point.y;

        return point.y - (terrain.transform.position.y + terrain.SampleHeight(point));
    }
}