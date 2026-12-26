using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class EnvironmentGenerator : EditorWindow
{
    private enum PropKind { Tree, Bush, Rock }

    [System.Serializable]
    public class ClearZone
    {
        public Transform centre;
        public float radius = 40f;
    }

    private const string RootName = "Environment (Generated)";
    private const string GeneratedFolder = "Assets/Environment/Generated";
    private const string UndoName = "Generate Environment";

    private static readonly string[] TreeWords = { "tree", "pine", "oak", "birch", "fir", "spruce", "willow", "maple", "palm", "cedar" };
    private static readonly string[] RockWords = { "rock", "stone", "boulder", "cliff", "pebble" };
    private static readonly string[] BushWords = { "bush", "shrub", "fern", "plant", "flower", "grass_clump", "hedge" };
    private static readonly string[] SkipWords =
    {
        "house", "wall", "fence", "building", "roof", "door", "window", "castle", "tower", "fort", "path", "road",
        "bridge", "sign", "cart", "barrel", "crate", "particle", "vfx", "fx_", "leaf", "leaves", "branch", "trunk_",
        "stump", "log", "dragon", "sheep", "knight"
    };
    private static readonly string[] ClearZoneNames = { "Town", "SheepGazingArea", "Fort", "SheepSpawner", "RedDragon1.1", "Player" };

    [SerializeField] private Terrain terrain;
    [SerializeField] private int seed = 7;

    [SerializeField] private List<GameObject> trees = new List<GameObject>();
    [SerializeField] private List<GameObject> rocks = new List<GameObject>();
    [SerializeField] private List<GameObject> bushes = new List<GameObject>();
    [SerializeField] private List<ClearZone> clearZones = new List<ClearZone>();

    [SerializeField, Range(0f, 1f)] private float forestCoverage = 0.45f;
    [SerializeField] private float treesPerHectare = 60f;
    [SerializeField] private float rocksPerHectare = 6f;
    [SerializeField] private float bushesPerHectare = 25f;
    [SerializeField] private Vector2 treeScale = new Vector2(0.85f, 1.35f);
    [SerializeField] private float treeSpacing = 4.5f;
    [SerializeField] private bool addCollidersIfMissing = true;

    [SerializeField] private bool grass = true;
    [SerializeField, Range(0f, 1f)] private float grassDensity = 0.6f;
    [SerializeField] private bool flowers = true;

    [SerializeField] private bool atmosphere = true;
    [SerializeField] private Material skybox;

    private SerializedObject serializedWindow;
    private Vector2 scroll;

    [MenuItem("Tools/DragonLord/Environment Generator")]
    private static void Open()
    {
        GetWindow<EnvironmentGenerator>("Environment");
    }

    private void OnEnable()
    {
        serializedWindow = new SerializedObject(this);

        if (terrain == null) terrain = Terrain.activeTerrain;
        if (trees.Count == 0 && rocks.Count == 0 && bushes.Count == 0) FindPrefabs();
        if (clearZones.Count == 0) FindClearZones();
        if (skybox == null) skybox = FindSkybox();
    }

    private void OnGUI()
    {
        serializedWindow.Update();
        scroll = EditorGUILayout.BeginScrollView(scroll);

        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);

        if (terrain != null)
            DrawSettings();
        else
            EditorGUILayout.HelpBox("Assign a terrain.", MessageType.Warning);

        EditorGUILayout.EndScrollView();
        serializedWindow.ApplyModifiedProperties();
    }

    private void DrawSettings()
    {
        GUI.backgroundColor = new Color(1f, 0.6f, 0.25f);
        if (GUILayout.Button("Generate Environment", GUILayout.Height(40)))
            GenerateAll();
        GUI.backgroundColor = Color.white;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("New Layout"))
            {
                seed = Random.Range(1, 99999);
                GenerateAll();
            }

            if (GUILayout.Button("Clear Environment"))
                ClearAll();
        }

        SectionHeader("Prefabs");
        if (GUILayout.Button("Rescan Project"))
            FindPrefabs();
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("trees"), true);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("rocks"), true);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("bushes"), true);

        SectionHeader("Clear Zones");
        if (GUILayout.Button("Detect Zones"))
            FindClearZones();
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("clearZones"), true);

        SectionHeader("Look");
        seed = EditorGUILayout.IntField("Seed", seed);
        forestCoverage = EditorGUILayout.Slider("Forest Coverage", forestCoverage, 0f, 1f);
        treesPerHectare = EditorGUILayout.Slider("Trees per Hectare", treesPerHectare, 5f, 200f);
        bushesPerHectare = EditorGUILayout.Slider("Bushes per Hectare", bushesPerHectare, 0f, 100f);
        rocksPerHectare = EditorGUILayout.Slider("Rocks per Hectare", rocksPerHectare, 0f, 40f);
        treeScale = EditorGUILayout.Vector2Field("Tree Scale Min/Max", treeScale);
        treeSpacing = EditorGUILayout.Slider("Min Tree Spacing", treeSpacing, 1.5f, 15f);
        addCollidersIfMissing = EditorGUILayout.Toggle("Add Colliders", addCollidersIfMissing);

        grass = EditorGUILayout.Toggle("Grass", grass);
        if (grass)
            grassDensity = EditorGUILayout.Slider("Grass Density", grassDensity, 0.1f, 1f);

        flowers = EditorGUILayout.Toggle("Wildflowers", flowers);
        atmosphere = EditorGUILayout.Toggle("Sky, Sun, Fog, Post FX", atmosphere);
        if (atmosphere)
            skybox = (Material)EditorGUILayout.ObjectField("Skybox", skybox, typeof(Material), false);
    }

    private static void SectionHeader(string title)
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    private void FindPrefabs()
    {
        trees.Clear();
        rocks.Clear();
        bushes.Clear();

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string assetName = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

            if (path.ToLowerInvariant().Contains("/editor/") || SkipWords.Any(assetName.Contains))
                continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponentInChildren<Renderer>() == null)
                continue;
            if (prefab.GetComponentInChildren<Camera>() != null || prefab.GetComponentInChildren<MonoBehaviour>() != null)
                continue;

            if (TreeWords.Any(assetName.Contains) && trees.Count < 14)
                trees.Add(prefab);
            else if (RockWords.Any(assetName.Contains) && rocks.Count < 10)
                rocks.Add(prefab);
            else if (BushWords.Any(assetName.Contains) && bushes.Count < 10)
                bushes.Add(prefab);
        }

        Debug.Log($"Environment: found {trees.Count} trees, {rocks.Count} rocks, {bushes.Count} bushes.");
    }

    private void FindClearZones()
    {
        clearZones.Clear();

        foreach (string zoneName in ClearZoneNames)
        {
            GameObject zoneObject = GameObject.Find(zoneName);
            if (zoneObject == null)
                continue;

            bool usesBounds = zoneName != "RedDragon1.1" && zoneName != "Player";
            Renderer[] renderers = zoneObject.GetComponentsInChildren<Renderer>();

            float radius;
            if (usesBounds && renderers.Length > 0)
                radius = RadiusCoveringRenderers(zoneObject.transform, renderers);
            else
                radius = zoneName == "SheepSpawner" ? 45f : 15f;

            clearZones.Add(new ClearZone { centre = zoneObject.transform, radius = radius });
        }

        Debug.Log($"Environment: keeping {clearZones.Count} areas clear ({string.Join(", ", clearZones.Select(z => z.centre.name))}).");
    }

    private static float RadiusCoveringRenderers(Transform pivot, Renderer[] renderers)
    {
        Bounds bounds = EncapsulateAll(renderers);
        Vector3 offset = bounds.center - pivot.position;
        offset.y = 0f;

        float radius = offset.magnitude + Mathf.Max(bounds.extents.x, bounds.extents.z) + 12f;
        return Mathf.Min(radius, 250f);
    }

    private static Material FindSkybox()
    {
        Material best = null;
        int bestScore = -1;

        foreach (string guid in AssetDatabase.FindAssets("t:Material"))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material == null || material.shader == null || !material.shader.name.ToLowerInvariant().Contains("skybox"))
                continue;

            string lower = material.name.ToLowerInvariant();
            int score = 1;
            if (lower.Contains("cloud")) score += 4;
            if (lower.Contains("day")) score += 3;
            if (lower.Contains("sunset") || lower.Contains("evening")) score += 2;
            if (lower.Contains("night") || lower.Contains("space") || lower.Contains("dark")) score -= 3;

            if (score > bestScore)
            {
                bestScore = score;
                best = material;
            }
        }

        return best;
    }

    private void GenerateAll()
    {
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);

        ClearObjects();

        TerrainData data = terrain.terrainData;
        System.Random rng = new System.Random(seed);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, UndoName);
        Transform treeParent = CreateChild(root, "Trees");
        Transform rockParent = CreateChild(root, "Rocks");
        Transform bushParent = CreateChild(root, "Bushes");

        float hectares = data.size.x * data.size.z / 10000f;
        SpatialHash occupied = new SpatialHash(treeSpacing);
        int treeCount = 0;
        int bushCount = 0;
        int rockCount = 0;

        try
        {
            EditorUtility.DisplayProgressBar("Environment", "Planting forests...", 0.1f);
            int treeTarget = Mathf.RoundToInt(hectares * treesPerHectare * Mathf.Max(0.05f, forestCoverage));
            treeCount = Place(trees, treeParent, treeTarget, rng, occupied, treeScale, treeSpacing, 32f, PropKind.Tree);

            EditorUtility.DisplayProgressBar("Environment", "Bushes...", 0.35f);
            int bushTarget = Mathf.RoundToInt(hectares * bushesPerHectare);
            bushCount = Place(bushes, bushParent, bushTarget, rng, occupied, new Vector2(0.7f, 1.3f), 1.5f, 35f, PropKind.Bush);

            EditorUtility.DisplayProgressBar("Environment", "Rocks...", 0.5f);
            int rockTarget = Mathf.RoundToInt(hectares * rocksPerHectare);
            rockCount = Place(rocks, rockParent, rockTarget, rng, occupied, new Vector2(0.6f, 2.2f), 3f, 60f, PropKind.Rock);

            EditorUtility.DisplayProgressBar("Environment", "Grass and flowers...", 0.7f);
            if (grass || flowers)
                PaintDetails(data, rng);

            if (atmosphere)
            {
                EditorUtility.DisplayProgressBar("Environment", "Sky and light...", 0.9f);
                ApplyAtmosphere(data);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);

        Debug.Log($"Environment: placed {treeCount} trees, {bushCount} bushes, {rockCount} rocks.");
        if (treeCount == 0 && trees.Count == 0)
            Debug.LogWarning("Environment: no tree prefabs assigned.");
    }

    private static Transform CreateChild(GameObject parent, string childName)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(parent.transform, false);
        return child.transform;
    }

    private int Place(List<GameObject> prefabs, Transform parent, int target, System.Random rng, SpatialHash occupied,
                      Vector2 scaleRange, float spacing, float maxSlope, PropKind kind)
    {
        prefabs = prefabs.Where(p => p != null).ToList();
        if (prefabs.Count == 0 || target <= 0)
            return 0;

        TerrainData data = terrain.terrainData;
        int placed = 0;
        int attempts = 0;
        int maxAttempts = target * 40;

        while (placed < target && attempts++ < maxAttempts)
        {
            float u = (float)rng.NextDouble();
            float v = (float)rng.NextDouble();
            if (u < 0.01f || v < 0.01f || u > 0.99f || v > 0.99f)
                continue;

            Vector3 world = NormalisedToWorld(data, u, v);
            float slope = data.GetSteepness(u, v);
            if (slope > maxSlope)
                continue;

            if (InClearZone(world, kind == PropKind.Tree ? 6f : 2f))
                continue;

            if (rng.NextDouble() > SpawnChance(kind, u, v, slope, maxSlope))
                continue;

            float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());
            float minDistance = kind == PropKind.Tree ? spacing * scale : spacing;
            Vector2 flat = new Vector2(world.x, world.z);
            if (!occupied.IsFree(flat, minDistance))
                continue;

            GameObject prefab = prefabs[rng.Next(prefabs.Count)];
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (instance == null)
                instance = Instantiate(prefab, parent);

            float sink = kind == PropKind.Rock ? 0.3f * scale : 0.15f;
            world.y = terrain.transform.position.y + terrain.SampleHeight(world) - sink;
            instance.transform.position = world;
            instance.transform.rotation = RandomRotation(kind, data, u, v, rng);
            instance.transform.localScale = prefab.transform.localScale * scale;

            if (kind != PropKind.Bush)
            {
                GameObjectUtility.SetStaticEditorFlags(instance,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                if (addCollidersIfMissing && instance.GetComponentInChildren<Collider>() == null)
                    AddCollider(instance, kind);
            }

            occupied.Add(flat);
            placed++;
        }

        return placed;
    }

    private float SpawnChance(PropKind kind, float u, float v, float slope, float maxSlope)
    {
        float forest = ForestMask(u, v);
        float edge = EdgeFactor(u, v);

        switch (kind)
        {
            case PropKind.Tree:
                float chance = forest > 0f ? 0.25f + 0.75f * forest : 0.02f;
                return Mathf.Max(chance, edge * 0.7f * (1f - slope / maxSlope));

            case PropKind.Bush:
                float rim = 1f - Mathf.Abs(forest - 0.15f) * 4f;
                return Mathf.Clamp01(rim) * 0.8f + 0.1f;

            default:
                return 0.08f + Mathf.InverseLerp(10f, 45f, slope) * 0.7f + edge * 0.4f;
        }
    }

    private static Quaternion RandomRotation(PropKind kind, TerrainData data, float u, float v, System.Random rng)
    {
        Quaternion yaw = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
        if (kind != PropKind.Rock)
            return yaw;

        Quaternion alignToGround = Quaternion.FromToRotation(Vector3.up, data.GetInterpolatedNormal(u, v));
        Quaternion tilt = Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, 0f, (float)rng.NextDouble() * 20f - 10f);
        return alignToGround * yaw * tilt;
    }

    private static void AddCollider(GameObject instance, PropKind kind)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds bounds = EncapsulateAll(renderers);
        float scale = Mathf.Max(0.0001f, instance.transform.lossyScale.x);

        if (kind == PropKind.Tree)
        {
            CapsuleCollider trunk = instance.AddComponent<CapsuleCollider>();
            float height = bounds.size.y;
            trunk.radius = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.08f, 0.25f, 1.2f) / scale;
            trunk.height = height * 0.6f / scale;
            trunk.center = new Vector3(0f, height * 0.3f / scale, 0f);
        }
        else
        {
            BoxCollider box = instance.AddComponent<BoxCollider>();
            box.center = instance.transform.InverseTransformPoint(bounds.center);
            box.size = bounds.size * 0.8f / scale;
        }
    }

    private void PaintDetails(TerrainData data, System.Random rng)
    {
        Undo.RegisterCompleteObjectUndo(data, UndoName);

        List<DetailPrototype> prototypes = new List<DetailPrototype>();
        int grassIndex = -1;
        int flowerIndex = -1;

        if (grass)
        {
            grassIndex = prototypes.Count;
            prototypes.Add(CreateDetail(GetOrMakeTexture("Grass_Blades", MakeGrassTexture),
                new Color(0.62f, 0.78f, 0.36f), new Color(0.82f, 0.76f, 0.42f), 0.7f, 1.3f, 0.45f, 0.95f, 0.4f));
        }

        if (flowers)
        {
            flowerIndex = prototypes.Count;
            prototypes.Add(CreateDetail(GetOrMakeTexture("Wildflowers", MakeFlowerTexture),
                Color.white, new Color(1f, 0.92f, 0.85f), 0.5f, 0.9f, 0.35f, 0.7f, 0.6f));
        }

        data.detailPrototypes = prototypes.ToArray();
        data.RefreshPrototypes();

        int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(Mathf.Max(data.size.x, data.size.z) / 1.5f)), 256, 1024);
        data.SetDetailResolution(resolution, 32);

        int grassLayer = FindGrassLayer(data);
        float[,,] alphamaps = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);

        int[,] grassMap = new int[resolution, resolution];
        int[,] flowerMap = new int[resolution, resolution];

        for (int y = 0; y < resolution; y++)
        {
            float v = (y + 0.5f) / resolution;
            for (int x = 0; x < resolution; x++)
            {
                float u = (x + 0.5f) / resolution;
                float slope = data.GetSteepness(u, v);
                if (slope > 30f)
                    continue;

                float grassWeight = 1f;
                if (grassLayer >= 0)
                {
                    int ax = Mathf.Clamp((int)(u * data.alphamapWidth), 0, data.alphamapWidth - 1);
                    int ay = Mathf.Clamp((int)(v * data.alphamapHeight), 0, data.alphamapHeight - 1);
                    grassWeight = alphamaps[ay, ax, grassLayer];
                }
                if (grassWeight < 0.5f)
                    continue;

                float zoneFactor = InClearZone(NormalisedToWorld(data, u, v), 0f) ? 0.35f : 1f;
                float slopeFade = 1f - slope / 30f;

                if (grassIndex >= 0)
                {
                    float patch = Fbm(u * 18f, v * 18f, 3, 11);
                    grassMap[y, x] = Mathf.RoundToInt(Mathf.Lerp(1f, 7f, patch) * grassDensity * slopeFade * zoneFactor * grassWeight);
                }

                if (flowerIndex >= 0 && zoneFactor > 0.5f && Fbm(u * 40f, v * 40f, 2, 23) > 0.62f)
                    flowerMap[y, x] = rng.NextDouble() < 0.6 ? 1 : 2;
            }
        }

        if (grassIndex >= 0) data.SetDetailLayer(0, 0, grassIndex, grassMap);
        if (flowerIndex >= 0) data.SetDetailLayer(0, 0, flowerIndex, flowerMap);

        data.wavingGrassStrength = 0.35f;
        data.wavingGrassAmount = 0.35f;
        data.wavingGrassSpeed = 0.45f;
        data.wavingGrassTint = new Color(0.85f, 0.9f, 0.7f);

        Undo.RecordObject(terrain, UndoName);
        terrain.drawTreesAndFoliage = true;
        terrain.detailObjectDistance = 150f;
        terrain.detailObjectDensity = 1f;
        EditorUtility.SetDirty(data);
    }

    private static DetailPrototype CreateDetail(Texture2D texture, Color healthy, Color dry,
                                                float minWidth, float maxWidth, float minHeight, float maxHeight, float noiseSpread)
    {
        return new DetailPrototype
        {
            prototypeTexture = texture,
            renderMode = DetailRenderMode.Grass,
            healthyColor = healthy,
            dryColor = dry,
            minWidth = minWidth,
            maxWidth = maxWidth,
            minHeight = minHeight,
            maxHeight = maxHeight,
            noiseSpread = noiseSpread,
            usePrototypeMesh = false
        };
    }

    private static int FindGrassLayer(TerrainData data)
    {
        if (data.alphamapLayers == 0)
            return -1;

        TerrainLayer[] layers = data.terrainLayers;
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] != null && layers[i].name.ToLowerInvariant().Contains("grass"))
                return i;
        }

        float[,,] alphamaps = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        float[] coverage = new float[data.alphamapLayers];

        for (int y = 0; y < data.alphamapHeight; y += 4)
        {
            for (int x = 0; x < data.alphamapWidth; x += 4)
            {
                for (int layer = 0; layer < coverage.Length; layer++)
                    coverage[layer] += alphamaps[y, x, layer];
            }
        }

        int best = 0;
        for (int layer = 1; layer < coverage.Length; layer++)
        {
            if (coverage[layer] > coverage[best])
                best = layer;
        }
        return best;
    }

    private static Texture2D GetOrMakeTexture(string textureName, System.Func<Texture2D> create)
    {
        string path = $"{GeneratedFolder}/{textureName}.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;

        if (!AssetDatabase.IsValidFolder("Assets/Environment")) AssetDatabase.CreateFolder("Assets", "Environment");
        if (!AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.CreateFolder("Assets/Environment", "Generated");

        Texture2D texture = create();
        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D NewClearTexture(int width, int height)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(new Color[width * height]);
        return texture;
    }

    private static Texture2D MakeGrassTexture()
    {
        const int size = 128;
        Texture2D texture = NewClearTexture(size, size);
        System.Random random = new System.Random(3);
        Color dark = new Color(0.32f, 0.5f, 0.16f);
        Color light = new Color(0.72f, 0.86f, 0.42f);

        for (int blade = 0; blade < 34; blade++)
        {
            float baseX = 6 + (float)random.NextDouble() * (size - 12);
            float height = size * (0.45f + 0.55f * (float)random.NextDouble());
            float lean = ((float)random.NextDouble() - 0.5f) * 28f;
            float width = 2.2f + (float)random.NextDouble() * 2.2f;

            for (int y = 0; y < height; y++)
            {
                float t = y / height;
                float centreX = baseX + lean * t * t;
                float halfWidth = width * (1f - t) * 0.5f + 0.4f;
                Color colour = Color.Lerp(dark, light, t);
                colour.a = 1f;

                for (int x = Mathf.FloorToInt(centreX - halfWidth); x <= Mathf.CeilToInt(centreX + halfWidth); x++)
                {
                    if (x < 0 || x >= size)
                        continue;

                    float coverage = Mathf.Clamp01(halfWidth - Mathf.Abs(x - centreX) + 0.5f);
                    texture.SetPixel(x, y, Color.Lerp(texture.GetPixel(x, y), colour, coverage));
                }
            }
        }

        texture.Apply();
        return texture;
    }

    private static Texture2D MakeFlowerTexture()
    {
        const int size = 128;
        Texture2D texture = NewClearTexture(size, size);
        System.Random random = new System.Random(5);
        Color stem = new Color(0.35f, 0.55f, 0.2f, 1f);
        Color centre = new Color(1f, 0.85f, 0.2f, 1f);
        Color[] petals =
        {
            new Color(1f, 0.95f, 0.85f), new Color(1f, 0.82f, 0.25f), new Color(0.75f, 0.55f, 0.95f), new Color(1f, 0.45f, 0.35f)
        };

        for (int flower = 0; flower < 9; flower++)
        {
            int x0 = 10 + random.Next(size - 20);
            int top = (int)(size * (0.4f + 0.5f * (float)random.NextDouble()));

            for (int y = 0; y < top; y++)
            {
                texture.SetPixel(x0, y, stem);
                texture.SetPixel(x0 + 1, y, stem);
            }

            Color petal = petals[random.Next(petals.Length)];
            petal.a = 1f;
            int radius = 4 + random.Next(3);

            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    int px = x0 + dx;
                    int py = top + dy;

                    if (distance > radius || px < 0 || px >= size || py < 0 || py >= size)
                        continue;

                    texture.SetPixel(px, py, distance < 1.6f ? centre : petal);
                }
            }
        }

        texture.Apply();
        return texture;
    }

    private void ApplyAtmosphere(TerrainData data)
    {
        if (skybox != null)
            RenderSettings.skybox = skybox;

        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.1f;

        float mapSize = Mathf.Max(data.size.x, data.size.z);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.8f, 0.78f, 0.72f);
        RenderSettings.fogStartDistance = mapSize * 0.25f;
        RenderSettings.fogEndDistance = mapSize * 1.4f;

        ConfigureSun();
        ConfigureCamera(data);
        SetUpVolume();
        DynamicGI.UpdateEnvironment();
    }

    private static void ConfigureSun()
    {
        Light sun = RenderSettings.sun;
        if (sun == null)
            sun = FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);

        if (sun == null)
            return;

        Undo.RecordObject(sun, UndoName);
        Undo.RecordObject(sun.transform, UndoName);
        sun.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
        sun.color = new Color(1f, 0.9f, 0.76f);
        sun.intensity = 1.5f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        RenderSettings.sun = sun;
    }

    private static void ConfigureCamera(TerrainData data)
    {
        Camera camera = Camera.main;
        if (camera == null)
            return;

        Undo.RecordObject(camera, UndoName);
        camera.farClipPlane = Mathf.Max(camera.farClipPlane, new Vector2(data.size.x, data.size.z).magnitude * 1.2f);

        UniversalAdditionalCameraData cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData != null)
        {
            Undo.RecordObject(cameraData, UndoName);
            cameraData.renderPostProcessing = true;
        }
    }

    private static void SetUpVolume()
    {
        Volume volume = FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
        if (volume == null)
        {
            GameObject volumeObject = new GameObject("Global Volume");
            Undo.RegisterCreatedObjectUndo(volumeObject, UndoName);
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
        }

        VolumeProfile profile = volume.sharedProfile;
        if (profile == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                AssetDatabase.CreateFolder("Assets", "Settings");

            profile = CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/Settings/DragonLord_VolumeProfile.asset");
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
        }

        GetOrAdd<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);

        Bloom bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(1f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.7f);

        ColorAdjustments colour = GetOrAdd<ColorAdjustments>(profile);
        colour.postExposure.Override(0.2f);
        colour.contrast.Override(14f);
        colour.saturation.Override(12f);
        colour.colorFilter.Override(new Color(1f, 0.96f, 0.9f));

        ShadowsMidtonesHighlights grading = GetOrAdd<ShadowsMidtonesHighlights>(profile);
        grading.shadows.Override(new Vector4(0.95f, 0.98f, 1.08f, 0f));
        grading.highlights.Override(new Vector4(1.06f, 1.0f, 0.92f, 0f));

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.4f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T component))
        {
            component.active = true;
            return component;
        }

        component = profile.Add<T>(false);
        component.name = typeof(T).Name;

        if (EditorUtility.IsPersistent(profile))
        {
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        return component;
    }

    private void ClearAll()
    {
        ClearObjects();

        if (terrain == null)
            return;

        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Clear Environment");
        terrain.terrainData.detailPrototypes = new DetailPrototype[0];
        terrain.terrainData.RefreshPrototypes();
    }

    private static void ClearObjects()
    {
        GameObject root = GameObject.Find(RootName);
        if (root != null)
            Undo.DestroyObjectImmediate(root);
    }

    private Vector3 NormalisedToWorld(TerrainData data, float u, float v)
    {
        Vector3 origin = terrain.transform.position;
        return new Vector3(origin.x + u * data.size.x, origin.y, origin.z + v * data.size.z);
    }

    private bool InClearZone(Vector3 world, float padding)
    {
        foreach (ClearZone zone in clearZones)
        {
            if (zone == null || zone.centre == null)
                continue;

            float dx = world.x - zone.centre.position.x;
            float dz = world.z - zone.centre.position.z;
            float radius = zone.radius + padding;

            if (dx * dx + dz * dz < radius * radius)
                return true;
        }
        return false;
    }

    private float ForestMask(float u, float v)
    {
        float noise = Fbm(u * 5f, v * 5f, 4, 0);
        float threshold = Mathf.Lerp(0.72f, 0.3f, forestCoverage);
        return Mathf.Clamp01((noise - threshold) / 0.12f);
    }

    private static float EdgeFactor(float u, float v)
    {
        float distanceToEdge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        return 1f - Mathf.Clamp01(distanceToEdge / 0.15f);
    }

    private float Fbm(float x, float y, int octaves, int salt)
    {
        float offsetX = (seed * 0.731f + salt * 17.3f) % 1000f;
        float offsetY = (seed * 0.377f + salt * 9.1f) % 1000f;

        float sum = 0f;
        float amplitude = 0.5f;
        float frequency = 1f;
        float total = 0f;

        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude * Mathf.PerlinNoise(x * frequency + offsetX, y * frequency + offsetY);
            total += amplitude;
            amplitude *= 0.5f;
            frequency *= 2.03f;
        }

        return sum / total;
    }

    private static Bounds EncapsulateAll(Renderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    private class SpatialHash
    {
        private readonly float cellSize;
        private readonly Dictionary<Vector2Int, List<Vector2>> cells = new Dictionary<Vector2Int, List<Vector2>>();

        public SpatialHash(float cellSize)
        {
            this.cellSize = Mathf.Max(0.5f, cellSize);
        }

        public bool IsFree(Vector2 point, float minDistance)
        {
            Vector2Int key = Key(point);
            int reach = Mathf.CeilToInt(minDistance / cellSize);
            float minDistanceSqr = minDistance * minDistance;

            for (int dx = -reach; dx <= reach; dx++)
            {
                for (int dy = -reach; dy <= reach; dy++)
                {
                    if (!cells.TryGetValue(new Vector2Int(key.x + dx, key.y + dy), out List<Vector2> list))
                        continue;

                    foreach (Vector2 other in list)
                    {
                        if ((other - point).sqrMagnitude < minDistanceSqr)
                            return false;
                    }
                }
            }

            return true;
        }

        public void Add(Vector2 point)
        {
            Vector2Int key = Key(point);
            if (!cells.TryGetValue(key, out List<Vector2> list))
            {
                list = new List<Vector2>();
                cells[key] = list;
            }
            list.Add(point);
        }

        private Vector2Int Key(Vector2 point)
        {
            return new Vector2Int(Mathf.FloorToInt(point.x / cellSize), Mathf.FloorToInt(point.y / cellSize));
        }
    }
}