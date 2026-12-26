// Put this file inside a folder named "Editor" (e.g. Assets/Editor/AssetUsageReport.cs).
// Menu: Tools > DragonLord > Asset Usage Report
// Lists every asset your built scenes actually use, grouped by the folder (asset pack) it came from,
// shows packs you don't use at all, and points to licence/readme files inside each pack.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class AssetUsageReport
{
    // 1 = group by the first folder under Assets (Assets/<Pack>/...).
    // Set to 2 if your packs live inside a container folder (Assets/ThirdParty/<Pack>/...).
    const int GroupDepth = 1;

    static readonly string[] LicenceHints = { "licen", "eula", "readme", "terms", "copyright", "credits" };

    [MenuItem("Tools/DragonLord/Asset Usage Report")]
    public static void Run()
    {
        // 1. Roots = enabled scenes in Build Settings + everything inside any Resources folder
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
        if (scenes.Count == 0)
        {
            EditorUtility.DisplayDialog("Asset Usage Report",
                "No scenes are enabled in File > Build Profiles (Scene List). Add MainMenu and your game scene first.", "OK");
            return;
        }

        var allFiles = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p))
            .ToList();

        var roots = new List<string>(scenes);
        roots.AddRange(allFiles.Where(p => p.Contains("/Resources/")));

        // 2. Everything those roots depend on (recursively)
        var used = new HashSet<string>(
            AssetDatabase.GetDependencies(roots.ToArray(), true)
                .Where(p => p.StartsWith("Assets/")));

        // 3. Group by pack folder
        var groups = allFiles
            .GroupBy(GroupKey)
            .OrderByDescending(g => g.Count(used.Contains))
            .ThenBy(g => g.Key);

        var sb = new StringBuilder();
        sb.AppendLine("DRAGONLORD - ASSET USAGE REPORT");
        sb.AppendLine("Generated: " + System.DateTime.Now);
        sb.AppendLine("Scenes scanned: " + string.Join(", ", scenes));
        sb.AppendLine();
        sb.AppendLine("SUMMARY (used files / total files in folder)");
        sb.AppendLine(new string('-', 60));

        var unusedPacks = new List<string>();
        foreach (var g in groups)
        {
            int u = g.Count(used.Contains);
            sb.AppendLine($"{(u > 0 ? "USED  " : "unused")}  {u,5} / {g.Count(),-5}  {g.Key}");
            if (u == 0) unusedPacks.Add(g.Key);
        }

        sb.AppendLine();
        sb.AppendLine("DETAILS - files actually used, per folder");
        sb.AppendLine(new string('=', 60));
        foreach (var g in groups)
        {
            var usedHere = g.Where(used.Contains).OrderBy(p => p).ToList();
            if (usedHere.Count == 0) continue;

            sb.AppendLine();
            sb.AppendLine($"## {g.Key}   ({usedHere.Count} used)");

            var licences = g.Where(p => LicenceHints.Any(h => Path.GetFileName(p).ToLowerInvariant().Contains(h)))
                            .ToList();
            if (licences.Count > 0)
                sb.AppendLine("   Licence/readme files to check: " + string.Join(", ", licences));
            else
                sb.AppendLine("   (no licence/readme file found in this folder - check where you downloaded it)");

            foreach (var byType in usedHere.GroupBy(TypeLabel).OrderBy(t => t.Key))
            {
                sb.AppendLine($"   [{byType.Key}]");
                foreach (var p in byType) sb.AppendLine("      " + p);
            }
        }

        sb.AppendLine();
        sb.AppendLine("FOLDERS WITH NOTHING USED (candidates to delete - back up first!)");
        sb.AppendLine(new string('-', 60));
        foreach (var p in unusedPacks) sb.AppendLine("   " + p);
        sb.AppendLine();
        sb.AppendLine("Note: assets loaded only by name at runtime from outside a Resources folder");
        sb.AppendLine("(rare) or used only by editor tools won't appear as used. Test the game after deleting anything.");

        string outPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AssetUsageReport.txt");
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log($"Asset Usage Report written to {outPath}  ({used.Count} used files, {unusedPacks.Count} unused folders)");
        EditorUtility.RevealInFinder(outPath);
    }

    static string GroupKey(string path)
    {
        var parts = path.Split('/');           // "Assets", "Pack", ..., "file"
        if (parts.Length <= 2) return "Assets (root files)";
        int depth = Mathf.Min(GroupDepth, parts.Length - 2);
        return string.Join("/", parts.Skip(1).Take(depth));
    }

    static string TypeLabel(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".fbx": case ".obj": case ".blend": return "Models";
            case ".png": case ".jpg": case ".jpeg": case ".tga": case ".psd": case ".tif": case ".exr": case ".hdr": return "Textures";
            case ".mat": return "Materials";
            case ".wav": case ".mp3": case ".ogg": return "Audio";
            case ".anim": case ".controller": case ".overridecontroller": return "Animation";
            case ".prefab": return "Prefabs";
            case ".cs": return "Scripts";
            case ".shader": case ".shadergraph": case ".hlsl": return "Shaders";
            case ".unity": return "Scenes";
            case ".ttf": case ".otf": return "Fonts";
            default: return "Other";
        }
    }
}
