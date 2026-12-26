using System.Collections.Generic;
using UnityEngine;

public class GuardSupplyPoint : MonoBehaviour
{
    private static readonly Color WoodColour = new Color(0.45f, 0.3f, 0.15f);
    private static readonly Color SpearColour = new Color(0.5f, 0.35f, 0.2f);

    public static readonly List<GuardSupplyPoint> All = new List<GuardSupplyPoint>();

    [Tooltip("How close a guard must be to pick up spears.")]
    public float pickupRadius = 2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        if (GetComponentInChildren<Renderer>() == null)
            BuildPlaceholderRack();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.6f, 0.4f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2f);
    }

    public static GuardSupplyPoint Nearest(Vector3 position, float maxDistance)
    {
        GuardSupplyPoint nearest = null;
        float nearestDistance = maxDistance;

        foreach (GuardSupplyPoint point in All)
        {
            if (point == null)
                continue;

            float distance = Vector3.Distance(position, point.transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = point;
            }
        }

        return nearest;
    }

    private void BuildPlaceholderRack()
    {
        Vector3 postScale = new Vector3(0.12f, 1.2f, 0.12f);

        AddPart(PrimitiveType.Cube, new Vector3(-0.8f, 0.6f, 0f), postScale, Quaternion.identity, WoodColour);
        AddPart(PrimitiveType.Cube, new Vector3(0.8f, 0.6f, 0f), postScale, Quaternion.identity, WoodColour);
        AddPart(PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), new Vector3(1.8f, 0.1f, 0.1f), Quaternion.identity, WoodColour);

        for (int i = 0; i < 4; i++)
        {
            Vector3 position = new Vector3(-0.6f + i * 0.4f, 1.05f, 0.15f);
            AddPart(PrimitiveType.Cylinder, position, new Vector3(0.06f, 1.1f, 0.06f), Quaternion.Euler(-12f, 0f, 0f), SpearColour);
        }
    }

    private void AddPart(PrimitiveType type, Vector3 localPosition, Vector3 scale, Quaternion rotation, Color colour)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Destroy(part.GetComponent<Collider>());

        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = rotation;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().material.color = colour;
    }
}