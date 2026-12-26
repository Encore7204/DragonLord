using System.Collections.Generic;
using UnityEngine;

// Makes the dragon's body colliders (the ones on the bones: body, neck, head...) block the dragon too.
// The Character Controller only blocks with its one capsule. This script checks every frame whether
// any of the bone colliders is inside a wall, house, tree or rock, and pushes the dragon back out.
//
// Put on RedDragon1.1 (same object as the Character Controller). Nothing to set up:
// it finds every collider under the dragon automatically.
[DefaultExecutionOrder(200)] // after movement, animation and the neck aim
[RequireComponent(typeof(CharacterController))]
public class DragonBodyCollision : MonoBehaviour
{
    [Tooltip("Fastest the dragon can be pushed out of something, in metres per frame.")]
    public float maxPushPerFrame = 1f;
    [Tooltip("Ignore the ground (the Character Controller already handles it).")]
    public bool ignoreTerrain = true;
    [Tooltip("Ignore sheep and guards, so the dragon can walk among them.")]
    public bool ignoreCreatures = true;

    CharacterController controller;
    readonly List<Collider> parts = new List<Collider>();
    readonly Collider[] hits = new Collider[32];
    Transform rider;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            if (c != controller && !c.isTrigger)
                parts.Add(c);

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null) rider = player.transform;

        Debug.Log($"DragonBodyCollision: using {parts.Count} body colliders.");
    }

    void LateUpdate()
    {
        if (controller == null || !controller.enabled) return;

        Vector3 push = Vector3.zero;

        foreach (Collider part in parts)
        {
            if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;

            Bounds b = part.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < n; i++)
            {
                Collider other = hits[i];
                if (other == null || other == controller) continue;
                if (other.transform.IsChildOf(transform)) continue;                   // the dragon itself
                if (rider != null && other.transform.IsChildOf(rider)) continue;      // the rider
                if (ignoreTerrain && other is TerrainCollider) continue;
                if (ignoreCreatures && (other.GetComponentInParent<SheepAI>() != null ||
                                        other.GetComponentInParent<GuardAI>() != null)) continue;

                if (Physics.ComputePenetration(
                        part, part.transform.position, part.transform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 direction, out float distance))
                {
                    Vector3 p = direction * distance;
                    // keep the biggest push on each axis (several parts in the same wall don't add up)
                    push.x = Mathf.Abs(p.x) > Mathf.Abs(push.x) ? p.x : push.x;
                    push.y = Mathf.Abs(p.y) > Mathf.Abs(push.y) ? p.y : push.y;
                    push.z = Mathf.Abs(p.z) > Mathf.Abs(push.z) ? p.z : push.z;
                }
            }
        }

        push.y = Mathf.Max(0f, push.y); // never push the dragon down into the ground

        if (push.sqrMagnitude > 0.00001f)
            controller.Move(Vector3.ClampMagnitude(push, maxPushPerFrame));
    }
}
