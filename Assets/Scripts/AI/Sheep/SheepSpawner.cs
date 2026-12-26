using UnityEngine;
using UnityEngine.AI;

public class SheepSpawner : MonoBehaviour
{
    public SheepAI sheepPrefab;
    public int count = 12;
    public float spawnRadius = 10f;
    public SheepBrain brain = SheepBrain.FullAI;

    private void Start()
    {
        if (sheepPrefab == null)
        {
            Debug.LogError("SheepSpawner: no sheep prefab assigned.");
            return;
        }

        int spawned = 0;
        int attempts = count * 5;

        for (int i = 0; i < attempts && spawned < count; i++)
        {
            Vector2 offset = Random.insideUnitCircle * spawnRadius;
            Vector3 point = transform.position + new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                continue;

            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            SheepAI sheep = Instantiate(sheepPrefab, hit.position, rotation, transform);

            spawned++;
            sheep.name = $"Sheep_{spawned}";
            sheep.brain = brain;
            sheep.homeArea = transform;
        }

        if (spawned == 0)
            Debug.LogError("SheepSpawner: no NavMesh found near the spawner.");
        else
            Debug.Log($"SheepSpawner: spawned {spawned} sheep ({brain}).");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}