using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class MapPolishTool : EditorWindow
{
    [System.Serializable]
    public class ProtectedZone
    {
        public Transform centre;
        public float radius = 40f;
    }

    private const string ScatterParentName = "MapPolish_Scatter";

    [SerializeField] private Terrain terrain;
    [SerializeField] private int seed = 1234;
    [SerializeField] private List<ProtectedZone> protectedZones = new List<ProtectedZone>();

    [SerializeField, Range(0.05f, 0.35f)] private float borderWidth = 0.18f;
    [SerializeField] private float mountainHeight = 120f;
    [SerializeField] private float noiseScale = 6f;
    [SerializeField, Range(0f, 1f)] private float ruggedness = 0.6f;

    [SerializeField] private int grassLayer = 0;
    [SerializeField] private int rockLayer = -1;
    [SerializeField] private int dirtLayer = -1;
    [SerializeField] private int peakLayer = -1;
    [SerializeField] private float rockSlopeStart = 28f;
    [SerializeField] private float rockSlopeFull = 42f;
    [SerializeField, Range(0f, 1f)] private float dirtPatchAmount = 0.25f;
    [SerializeField] private bool repaintInterior = false;

    [SerializeField] private List<GameObject> scatterPrefabs = new List<GameObject>();
    [SerializeField] private int scatterCount = 250;
    [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.3f);
    [SerializeField] private float maxScatterSlope = 30f;
    [SerializeField, Range(0f, 1f)] private float maxMountainCoverage = 0.55f;
    [SerializeField] private float sinkIntoGround = 0.2f;

    [SerializeField] private Material skybox;
    [SerializeField] private bool useFog = true;
    [SerializeField] private Color fogColour = new Color(0.78f, 0.74f, 0.68f);
    [SerializeField] private float fogStart = 150f;
    [SerializeField] private float fogEndMultiplier = 1.3f;
    [SerializeField] private bool postProcessing = true;

    private SerializedObject serializedWindow;
    private Vector2 scroll;

    [MenuItem("Tools/DragonLord/Map Polish Tool")]
    private static void Open()
    {
        GetWindow<MapPolishTool>("Map Polish");
    }

    private void OnEnable()
    {
        serializedWindow = new SerializedObject(this);
        if (terrain == null)
            terrain = Terrain.activeTerrain;
    }

    private void OnGUI()
    {
        serializedWindow.Update();
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("General", EditorStyles.boldLabel);
        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
        seed = EditorGUILayout.IntField("Random Seed", seed);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("protectedZones"), new GUIContent("Protected Zones"), true);

        if (terrain != null)
        {
            TerrainData data = terrain.terrainData;
            DrawBackupSection(data);
            DrawMountainSection(data);
            DrawPaintSection(data);
            DrawScatterSection(data);
            DrawAtmosphereSection(data);
        }
        else
        {
            EditorGUILayout.HelpBox("Assign a terrain.", MessageType.Warning);
        }

        EditorGUILayout.EndScrollView();
        serializedWindow.ApplyModifiedProperties();
    }

    private void DrawBackupSection(TerrainData data)
    {
        SectionHeader("Backup");
        if (GUILayout.Button("Backup TerrainData"))
            BackupTerrainData(data);
    }

    private void DrawMountainSection(TerrainData data)
    {
        SectionHeader("Mountain Ring");
        borderWidth = EditorGUILayout.Slider("Border Width", borderWidth, 0.05f, 0.35f);
        mountainHeight = EditorGUILayout.FloatField("Mountain Height (m)", mountainHeight);
        EditorGUILayout.LabelField($"Terrain height {data.size.y:0} m, size {data.size.x:0} x {data.size.z:0} m", EditorStyles.miniLabel);
        noiseScale = EditorGUILayout.Slider("Noise Scale", noiseScale, 1f, 20f);
        ruggedness = EditorGUILayout.Slider("Ruggedness", ruggedness, 0f, 1f);

        if (GUILayout.Button("Raise Mountain Ring"))
            RaiseMountains(data);
    }

    private void DrawPaintSection(TerrainData data)
    {
        SectionHeader("Auto Paint");
        string[] layerNames = LayerNames(data);
        grassLayer = LayerPopup("Grass", grassLayer, layerNames);
        rockLayer = LayerPopup("Rock", rockLayer, layerNames);
        dirtLayer = LayerPopup("Dirt", dirtLayer, layerNames);
        peakLayer = LayerPopup("Peaks", peakLayer, layerNames);
        rockSlopeStart = EditorGUILayout.Slider("Rock Starts (deg)", rockSlopeStart, 5f, 60f);
        rockSlopeFull = EditorGUILayout.Slider("Full Rock (deg)", rockSlopeFull, rockSlopeStart + 1f, 75f);
        dirtPatchAmount = EditorGUILayout.Slider("Dirt Patches", dirtPatchAmount, 0f, 1f);
        repaintInterior = EditorGUILayout.Toggle("Repaint Interior", repaintInterior);

        if (data.terrainLayers == null || data.terrainLayers.Length == 0)
            EditorGUILayout.HelpBox("The terrain has no terrain layers.", MessageType.Warning);
        else if (GUILayout.Button("Paint Terrain"))
            PaintTerrain(data);
    }

    private void DrawScatterSection(TerrainData data)
    {
        SectionHeader("Scatter");
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("scatterPrefabs"), new GUIContent("Prefabs"), true);
        scatterCount = EditorGUILayout.IntSlider("Count", scatterCount, 10, 2000);
        scaleRange = EditorGUILayout.Vector2Field("Scale Min/Max", scaleRange);
        maxScatterSlope = EditorGUILayout.Slider("Max Slope (deg)", maxScatterSlope, 5f, 60f);
        maxMountainCoverage = EditorGUILayout.Slider("Mountain Coverage", maxMountainCoverage, 0f, 1f);
        sinkIntoGround = EditorGUILayout.FloatField("Sink Into Ground (m)", sinkIntoGround);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Scatter")) Scatter(data);
            if (GUILayout.Button("Clear Scattered")) ClearScatter();
        }
    }

    private void DrawAtmosphereSection(TerrainData data)
    {
        SectionHeader("Atmosphere");
        skybox = (Material)EditorGUILayout.ObjectField("Skybox", skybox, typeof(Material), false);
        useFog = EditorGUILayout.Toggle("Distance Fog", useFog);

        if (useFog)
        {
            fogColour = EditorGUILayout.ColorField("Fog Colour", fogColour);
            fogStart = EditorGUILayout.FloatField("Fog Start (m)", fogStart);
            fogEndMultiplier = EditorGUILayout.Slider("Fog End (x terrain size)", fogEndMultiplier, 0.5f, 3f);
        }

        postProcessing = EditorGUILayout.Toggle("Post Processing", postProcessing);

        if (GUILayout.Button("Apply Atmosphere"))
            ApplyAtmosphere(data);
    }

    private static void SectionHeader(string title)
    {
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    private static string[] LayerNames(TerrainData data)
    {
        TerrainLayer[] layers = data.terrainLayers ?? new TerrainLayer[0];
        string[] names = new string[layers.Length + 1];
        names[0] = "(none)";

        for (int i = 0; i < layers.Length; i++)
            names[i + 1] = $"{i}: {(layers[i] != null ? layers[i].name : "missing")}";

        return names;
    }

    private static int LayerPopup(string label, int value, string[] names)
    {
        int shown = Mathf.Clamp(value + 1, 0, names.Length - 1);
        return EditorGUILayout.Popup(label, shown, names) - 1;
    }

    private static void BackupTerrainData(TerrainData data)
    {
        string path = AssetDatabase.GetAssetPath(data);
        if (string.IsNullOrEmpty(path))
        {
            EditorUtility.DisplayDialog("Backup", "The TerrainData is not saved as an asset yet.", "OK");
            return;
        }

        string directory = System.IO.Path.GetDirectoryName(path);
        string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
        string backupPath = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{fileName}_Backup_{System.DateTime.Now:MMdd_HHmm}.asset");

        if (!AssetDatabase.CopyAsset(path, backupPath))
        {
            Debug.LogError("Map Polish: backup failed.");
            return;
        }

        AssetDatabase.Refresh();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<TerrainData>(backupPath));
        Debug.Log($"Map Polish: backup saved to {backupPath}.");
    }

    private void RaiseMountains(TerrainData data)
    {
        Undo.RegisterCompleteObjectUndo(data, "Raise Mountain Ring");

        int resolution = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        float added = Mathf.Clamp(mountainHeight / data.size.y, 0f, 1f);
        float aspect = data.size.x / Mathf.Max(1f, data.size.z);

        for (int y = 0; y < resolution; y++)
        {
            float v = y / (float)(resolution - 1);
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (float)(resolution - 1);
                float ring = RingFactor(u, v);
                if (ring <= 0f)
                    continue;

                float nx = u * noiseScale * aspect;
                float ny = v * noiseScale;
                float shape = Mathf.Lerp(Fbm(nx, ny, 4), Ridged(nx * 1.7f, ny * 1.7f), ruggedness);
                float height = added * Mathf.Pow(ring, 1.4f) * (0.45f + 0.75f * shape);

                heights[y, x] = Mathf.Clamp01(heights[y, x] + height);
            }
        }

        data.SetHeights(0, 0, heights);
        terrain.Flush();
        EditorUtility.SetDirty(data);
        Debug.Log("Map Polish: mountain ring raised.");
    }

    private void PaintTerrain(TerrainData data)
    {
        int layerCount = data.alphamapLayers;
        if (grassLayer < 0 || grassLayer >= layerCount)
        {
            EditorUtility.DisplayDialog("Paint", "Choose a grass layer first.", "OK");
            return;
        }

        Undo.RegisterCompleteObjectUndo(data.alphamapTextures, "Paint Terrain");
        Undo.RegisterCompleteObjectUndo(data, "Paint Terrain");

        int width = data.alphamapWidth;
        int height = data.alphamapHeight;
        float[,,] map = data.GetAlphamaps(0, 0, width, height);
        float maxHeight = Mathf.Max(1f, data.size.y);
        float[] weights = new float[layerCount];

        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height;
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                if (InProtectedZone(NormalisedToWorld(data, u, v)))
                    continue;

                float ring = RingFactor(u, v);
                float steepness = data.GetSteepness(u, v);
                float terrainHeight = data.GetInterpolatedHeight(u, v);

                float rock = rockLayer >= 0 ? Mathf.InverseLerp(rockSlopeStart, rockSlopeFull, steepness) : 0f;
                float peak = peakLayer >= 0
                    ? Mathf.InverseLerp(0.55f, 0.85f, (terrainHeight / maxHeight) / Mathf.Max(0.01f, mountainHeight / maxHeight)) * ring
                    : 0f;

                float dirt = 0f;
                if (dirtLayer >= 0 && dirtPatchAmount > 0f)
                    dirt = Mathf.Clamp01((Fbm(u * 25f, v * 25f, 3) - (1f - dirtPatchAmount)) * 4f) * (1f - rock);

                System.Array.Clear(weights, 0, layerCount);

                if (repaintInterior || ring > 0.01f)
                {
                    weights[grassLayer] += Mathf.Max(0f, 1f - rock - dirt - peak);
                    if (rockLayer >= 0) weights[rockLayer] += rock;
                    if (dirtLayer >= 0) weights[dirtLayer] += dirt;
                    if (peakLayer >= 0) weights[peakLayer] += peak;
                }
                else
                {
                    if (rock <= 0f)
                        continue;

                    for (int layer = 0; layer < layerCount; layer++)
                        weights[layer] = map[y, x, layer] * (1f - rock);
                    weights[rockLayer] += rock;
                }

                float total = 0f;
                for (int layer = 0; layer < layerCount; layer++)
                    total += weights[layer];

                if (total <= 0f)
                    continue;

                for (int layer = 0; layer < layerCount; layer++)
                    map[y, x, layer] = weights[layer] / total;
            }
        }

        data.SetAlphamaps(0, 0, map);
        EditorUtility.SetDirty(data);
        Debug.Log("Map Polish: terrain painted.");
    }

    private void Scatter(TerrainData data)
    {
        List<GameObject> prefabs = scatterPrefabs.FindAll(p => p != null);
        if (prefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("Scatter", "Add at least one prefab.", "OK");
            return;
        }

        GameObject parent = GameObject.Find(ScatterParentName);
        if (parent == null)
        {
            parent = new GameObject(ScatterParentName);
            Undo.RegisterCreatedObjectUndo(parent, "Scatter");
        }

        System.Random rng = new System.Random(seed);
        int placed = 0;
        int attempts = 0;
        const float margin = 0.01f;

        while (placed < scatterCount && attempts < scatterCount * 30)
        {
            attempts++;
            float u = (float)rng.NextDouble();
            float v = (float)rng.NextDouble();

            if (u < margin || v < margin || u > 1f - margin || v > 1f - margin)
                continue;
            if (RingFactor(u, v) > maxMountainCoverage)
                continue;
            if (data.GetSteepness(u, v) > maxScatterSlope)
                continue;
            if (Fbm(u * 12f, v * 12f, 3) < 0.35f + 0.3f * (float)rng.NextDouble())
                continue;

            Vector3 position = NormalisedToWorld(data, u, v);
            if (InProtectedZone(position, 3f))
                continue;
            position.y = terrain.transform.position.y + data.GetInterpolatedHeight(u, v) - sinkIntoGround;

            GameObject prefab = prefabs[rng.Next(prefabs.Count)];
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            if (instance == null)
                instance = Instantiate(prefab, parent.transform);

            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            instance.transform.localScale = prefab.transform.localScale * Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());

            Undo.RegisterCreatedObjectUndo(instance, "Scatter");
            placed++;
        }

        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"Map Polish: scattered {placed} objects.");
    }

    private static void ClearScatter()
    {
        GameObject parent = GameObject.Find(ScatterParentName);
        if (parent != null)
            Undo.DestroyObjectImmediate(parent);
    }

    private void ApplyAtmosphere(TerrainData data)
    {
        if (skybox != null)
        {
            RenderSettings.skybox = skybox;
            DynamicGI.UpdateEnvironment();
        }

        RenderSettings.fog = useFog;
        if (useFog)
        {
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColour;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = Mathf.Max(fogStart + 50f, Mathf.Max(data.size.x, data.size.z) * fogEndMultiplier);
        }

        Camera camera = Camera.main;
        if (camera != null)
        {
            Undo.RecordObject(camera, "Atmosphere");
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, new Vector2(data.size.x, data.size.z).magnitude);

            UniversalAdditionalCameraData cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData != null)
            {
                Undo.RecordObject(cameraData, "Atmosphere");
                cameraData.renderPostProcessing = postProcessing;
            }
        }

        if (postProcessing)
            SetUpVolume();

        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log("Map Polish: atmosphere applied.");
    }

    private static void SetUpVolume()
    {
        Volume volume = null;
        foreach (Volume candidate in FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            if (candidate.isGlobal)
            {
                volume = candidate;
                break;
            }
        }

        if (volume == null)
        {
            GameObject volumeObject = new GameObject("Global Volume");
            Undo.RegisterCreatedObjectUndo(volumeObject, "Atmosphere");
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
        bloom.intensity.Override(0.6f);
        bloom.scatter.Override(0.7f);

        ColorAdjustments colour = GetOrAdd<ColorAdjustments>(profile);
        colour.postExposure.Override(0.15f);
        colour.contrast.Override(12f);
        colour.saturation.Override(10f);
        colour.colorFilter.Override(new Color(1f, 0.96f, 0.9f));

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.4f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T component))
            return component;

        component = profile.Add<T>(false);
        component.name = typeof(T).Name;

        if (EditorUtility.IsPersistent(profile))
        {
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        return component;
    }

    // 0 in the interior, rising smoothly to 1 at the terrain edge.
    private float RingFactor(float u, float v)
    {
        float distanceToEdge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        float t = 1f - Mathf.Clamp01(distanceToEdge / borderWidth);
        return t * t * (3f - 2f * t);
    }

    private float Fbm(float x, float y, int octaves)
    {
        float sum = 0f;
        float amplitude = 0.5f;
        float frequency = 1f;
        float total = 0f;

        for (int i = 0; i < octaves; i++)
        {
            sum += amplitude * Mathf.PerlinNoise(x * frequency + seed * 0.37f, y * frequency + seed * 0.71f);
            total += amplitude;
            amplitude *= 0.5f;
            frequency *= 2.03f;
        }

        return sum / total;
    }

    private float Ridged(float x, float y)
    {
        return 1f - Mathf.Abs(2f * Fbm(x, y, 5) - 1f);
    }

    private bool InProtectedZone(Vector3 worldPosition, float extra = 0f)
    {
        Vector2 point = new Vector2(worldPosition.x, worldPosition.z);

        foreach (ProtectedZone zone in protectedZones)
        {
            if (zone == null || zone.centre == null)
                continue;

            Vector2 centre = new Vector2(zone.centre.position.x, zone.centre.position.z);
            if (Vector2.Distance(point, centre) < zone.radius + extra)
                return true;
        }

        return false;
    }

    private Vector3 NormalisedToWorld(TerrainData data, float u, float v)
    {
        Vector3 origin = terrain.transform.position;
        return new Vector3(origin.x + u * data.size.x, 0f, origin.z + v * data.size.z);
    }
}