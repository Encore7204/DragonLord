#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class AddMapColliders
{
    private const string MenuPath = "Tools/Add Map Colliders To Selection";

    [MenuItem(MenuPath)]
    private static void AddColliders()
    {
        int meshCount = 0;
        int terrainCount = 0;

        Undo.SetCurrentGroupName("Add Map Colliders");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameObject root in Selection.gameObjects)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null)
                    continue;

                MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                meshCollider.sharedMesh = filter.sharedMesh;
                meshCount++;
            }

            foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                if (terrain.GetComponent<TerrainCollider>() != null)
                    continue;

                TerrainCollider terrainCollider = Undo.AddComponent<TerrainCollider>(terrain.gameObject);
                terrainCollider.terrainData = terrain.terrainData;
                terrainCount++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log($"Added {meshCount} mesh colliders and {terrainCount} terrain colliders.");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanAddColliders()
    {
        return Selection.gameObjects.Length > 0;
    }
}
#endif