using UnityEngine;

public class GuardProjectile : MonoBehaviour
{
    private const float FlightLifetime = 5f;
    private const float StuckLifetime = 3f;
    private const float HitRadius = 0.25f;

    private Vector3 direction;
    private float speed;
    private float damage;
    private float lifetime;
    private string source;
    private Transform shooterRoot;
    private bool stuck;

    public static GuardProjectile Spawn(GameObject prefab, bool isSpear, Vector3 position, Vector3 direction,
                                        float speed, float damage, Transform shooter)
    {
        GameObject projectileObject = prefab != null
            ? Instantiate(prefab, position, Quaternion.LookRotation(direction))
            : CreatePlaceholder(isSpear, position, direction);

        GuardProjectile projectile = projectileObject.AddComponent<GuardProjectile>();
        projectile.direction = direction.normalized;
        projectile.speed = speed;
        projectile.damage = damage;
        projectile.shooterRoot = shooter;
        projectile.lifetime = FlightLifetime;
        projectile.source = isSpear ? "spear" : "crossbow bolt";
        return projectile;
    }

    private static GameObject CreatePlaceholder(bool isSpear, Vector3 position, Vector3 direction)
    {
        float length = isSpear ? 2.2f : 0.8f;
        float width = isSpear ? 0.07f : 0.05f;

        GameObject holder = new GameObject(isSpear ? "Spear" : "Bolt");
        holder.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));

        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(shaft.GetComponent<Collider>());
        shaft.transform.localScale = new Vector3(width, length * 0.5f, width);
        shaft.GetComponent<Renderer>().material.color = isSpear ? new Color(0.45f, 0.3f, 0.15f) : new Color(0.2f, 0.18f, 0.16f);
        shaft.transform.SetParent(holder.transform, false);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        return holder;
    }

    private void Update()
    {
        lifetime -= Time.deltaTime;
        if (lifetime <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (stuck)
            return;

        float step = speed * Time.deltaTime;

        if (!Physics.SphereCast(transform.position, HitRadius, direction, out RaycastHit hit, step, ~0, QueryTriggerInteraction.Ignore)
            || (shooterRoot != null && hit.transform.IsChildOf(shooterRoot)))
        {
            transform.position += direction * step;
            return;
        }

        DragonHealth dragonHealth = hit.collider.GetComponentInParent<DragonHealth>();
        if (dragonHealth != null)
        {
            dragonHealth.TakeDamage(damage, source);
            Destroy(gameObject);
            return;
        }

        transform.position = hit.point;
        transform.SetParent(hit.transform, true);
        stuck = true;
        lifetime = StuckLifetime;
    }
}