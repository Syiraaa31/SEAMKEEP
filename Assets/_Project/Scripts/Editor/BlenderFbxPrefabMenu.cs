using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Explicit Editor menu commands to convert or idempotently sync Blender FBX assets under
    /// Assets/_Project/Art/Models/ into ready-to-place Prefab Variants under Assets/_Project/Prefabs/.
    /// </summary>
    public static class BlenderFbxPrefabMenu
    {
        private const string ToolsMenuRoot = "Tools/Bedroom Doll/Blender Pipeline/";
        private const string AssetsMenuRoot = "Assets/Bedroom Doll/";

        private enum PrefabBuildOutcome
        {
            Created,
            Synced,
            Rebuilt,
            Skipped
        }

        [MenuItem(ToolsMenuRoot + "Build or Sync Selected FBX Prefab(s)", false, 100)]
        public static void BuildOrSyncSelectedFromTools()
        {
            ProcessSelectedFbxAssets(forceRebuild: false);
        }

        [MenuItem(ToolsMenuRoot + "Build or Sync Selected FBX Prefab(s)", true, 100)]
        public static bool ValidateBuildOrSyncSelectedFromTools()
        {
            return HasSelectedManagedFbxAssets();
        }

        [MenuItem(ToolsMenuRoot + "Build or Sync All FBX Prefabs", false, 101)]
        public static void BuildOrSyncAllManagedFbxAssets()
        {
            List<string> fbxPaths = FindAllManagedFbxPaths();
            if (fbxPaths.Count == 0)
            {
                Debug.Log(
                    $"[Blender Pipeline] No .fbx files found under '{BlenderPipelineRules.ManagedModelsRoot}'.");
                return;
            }

            ProcessFbxList(fbxPaths, forceRebuild: false);
        }

        [MenuItem(ToolsMenuRoot + "Rebuild Selected Prefab(s) Fresh...", false, 120)]
        public static void RebuildSelectedFreshFromTools()
        {
            ProcessSelectedFbxAssets(forceRebuild: true);
        }

        [MenuItem(ToolsMenuRoot + "Rebuild Selected Prefab(s) Fresh...", true, 120)]
        public static bool ValidateRebuildSelectedFreshFromTools()
        {
            return HasSelectedManagedFbxAssets();
        }

        [MenuItem(ToolsMenuRoot + "Reapply Import Defaults to Selected FBX(es)", false, 140)]
        public static void ReapplyImportDefaultsFromTools()
        {
            ReapplyImportDefaultsForSelection();
        }

        [MenuItem(ToolsMenuRoot + "Reapply Import Defaults to Selected FBX(es)", true, 140)]
        public static bool ValidateReapplyImportDefaultsFromTools()
        {
            return HasSelectedManagedFbxAssets();
        }

        [MenuItem(AssetsMenuRoot + "Build or Sync Prefab(s) from FBX", false, 2000)]
        public static void BuildOrSyncSelectedFromContext()
        {
            ProcessSelectedFbxAssets(forceRebuild: false);
        }

        [MenuItem(AssetsMenuRoot + "Build or Sync Prefab(s) from FBX", true, 2000)]
        public static bool ValidateBuildOrSyncSelectedFromContext()
        {
            return HasSelectedManagedFbxAssets();
        }

        [MenuItem(AssetsMenuRoot + "Rebuild Prefab(s) Fresh from FBX...", false, 2001)]
        public static void RebuildSelectedFreshFromContext()
        {
            ProcessSelectedFbxAssets(forceRebuild: true);
        }

        [MenuItem(AssetsMenuRoot + "Rebuild Prefab(s) Fresh from FBX...", true, 2001)]
        public static bool ValidateRebuildSelectedFreshFromContext()
        {
            return HasSelectedManagedFbxAssets();
        }

        [MenuItem(AssetsMenuRoot + "Reapply Blender Import Defaults", false, 2002)]
        public static void ReapplyImportDefaultsFromContext()
        {
            ReapplyImportDefaultsForSelection();
        }

        [MenuItem(AssetsMenuRoot + "Reapply Blender Import Defaults", true, 2002)]
        public static bool ValidateReapplyImportDefaultsFromContext()
        {
            return HasSelectedManagedFbxAssets();
        }

        private static void ProcessSelectedFbxAssets(bool forceRebuild)
        {
            List<string> fbxPaths = CollectSelectedManagedFbxPaths();
            if (fbxPaths.Count == 0)
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] Select one or more .fbx files (or folders) inside '{BlenderPipelineRules.ManagedModelsRoot}'.");
                return;
            }

            if (forceRebuild)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Rebuild Prefab(s) Fresh",
                    $"Rebuild {fbxPaths.Count} prefab(s) from scratch?\n\n" +
                    "Any custom Inspector overrides or manually added child objects on existing matching prefabs will be reset.",
                    "Rebuild Fresh",
                    "Cancel");

                if (!confirmed)
                {
                    return;
                }
            }

            ProcessFbxList(fbxPaths, forceRebuild);
        }

        private static void ProcessFbxList(List<string> fbxPaths, bool forceRebuild)
        {
            int createdCount = 0;
            int syncedCount = 0;
            int rebuiltCount = 0;
            int skippedCount = 0;
            GameObject lastTouchedPrefab = null;

            try
            {
                for (int i = 0; i < fbxPaths.Count; i++)
                {
                    string fbxPath = fbxPaths[i];
                    EditorUtility.DisplayProgressBar(
                        "Blender FBX Prefab Pipeline",
                        $"Processing {Path.GetFileName(fbxPath)} ({i + 1}/{fbxPaths.Count})...",
                        (float)(i + 1) / fbxPaths.Count);

                    PrefabBuildOutcome outcome = BuildOrSyncSingleFbx(fbxPath, forceRebuild, out GameObject prefabAsset);
                    if (prefabAsset != null)
                    {
                        lastTouchedPrefab = prefabAsset;
                    }

                    switch (outcome)
                    {
                        case PrefabBuildOutcome.Created:
                            createdCount++;
                            break;
                        case PrefabBuildOutcome.Synced:
                            syncedCount++;
                            break;
                        case PrefabBuildOutcome.Rebuilt:
                            rebuiltCount++;
                            break;
                        default:
                            skippedCount++;
                            break;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }

            if (fbxPaths.Count == 1 && lastTouchedPrefab != null)
            {
                EditorGUIUtility.PingObject(lastTouchedPrefab);
            }

            Debug.Log(
                $"[Blender Pipeline] Finished processing {fbxPaths.Count} FBX asset(s): " +
                $"{createdCount} created, {syncedCount} synced, {rebuiltCount} rebuilt, {skippedCount} skipped.",
                lastTouchedPrefab);
        }

        private static PrefabBuildOutcome BuildOrSyncSingleFbx(
            string fbxPath,
            bool forceRebuild,
            out GameObject resultPrefab)
        {
            resultPrefab = null;

            if (!BlenderPipelineRules.IsManagedModelFbxPath(fbxPath))
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] Skipped '{fbxPath}' because it is outside '{BlenderPipelineRules.ManagedModelsRoot}'.");
                return PrefabBuildOutcome.Skipped;
            }

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[Blender Pipeline] Could not load FBX model asset at '{fbxPath}'.");
                return PrefabBuildOutcome.Skipped;
            }

            string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPath);
            string prefabFolder = BlenderPipelineRules.NormalizeAssetPath(Path.GetDirectoryName(prefabPath));
            BlenderPipelineRules.EnsureAssetFolder(prefabFolder);

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existingPrefab != null)
            {
                if (!IsPrefabLinkedToFbx(existingPrefab, fbxAsset, fbxPath, out string conflictingSourcePath))
                {
                    Debug.LogError(
                        $"[Blender Pipeline] Skipped '{fbxPath}': target prefab '{prefabPath}' already exists " +
                        $"and is not a Prefab Variant of this FBX ({conflictingSourcePath}). " +
                        "Rename one of the FBX files to avoid a prefab path collision.",
                        existingPrefab);
                    return PrefabBuildOutcome.Skipped;
                }

                if (!forceRebuild)
                {
                    BlenderPipelineRules.HierarchySetupReport syncReport;
                    using (var editScope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
                    {
                        syncReport = BlenderPipelineRules.ApplyRulesToHierarchy(
                            editScope.prefabContentsRoot,
                            isNewPrefab: false);
                    }

                    resultPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    LogReport(fbxPath, prefabPath, "Synced", syncReport, resultPrefab);
                    return PrefabBuildOutcome.Synced;
                }
            }

            // Stage creation inside an isolated preview scene so the active scene stays completely clean.
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject stagedInstance = null;
            try
            {
                stagedInstance = PrefabUtility.InstantiatePrefab(fbxAsset, previewScene) as GameObject;
                if (stagedInstance == null)
                {
                    Debug.LogError($"[Blender Pipeline] Failed to instantiate FBX '{fbxPath}' for prefab creation.");
                    return PrefabBuildOutcome.Skipped;
                }

                stagedInstance.name = Path.GetFileNameWithoutExtension(prefabPath);
                BlenderPipelineRules.HierarchySetupReport createReport = BlenderPipelineRules.ApplyRulesToHierarchy(
                    stagedInstance,
                    isNewPrefab: true);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(stagedInstance, prefabPath, out bool savedOk);
                if (!savedOk || savedPrefab == null)
                {
                    Debug.LogError($"[Blender Pipeline] Failed to save Prefab Variant at '{prefabPath}'.");
                    return PrefabBuildOutcome.Skipped;
                }

                resultPrefab = savedPrefab;
                string verb = existingPrefab != null ? "Rebuilt" : "Created";
                LogReport(fbxPath, prefabPath, verb, createReport, resultPrefab);
                return existingPrefab != null ? PrefabBuildOutcome.Rebuilt : PrefabBuildOutcome.Created;
            }
            finally
            {
                if (stagedInstance != null)
                {
                    UnityEngine.Object.DestroyImmediate(stagedInstance);
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static bool IsPrefabLinkedToFbx(
            GameObject existingPrefab,
            GameObject expectedFbxAsset,
            string expectedFbxPath,
            out string conflictDescription)
        {
            PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(existingPrefab);
            if (assetType != PrefabAssetType.Variant)
            {
                conflictDescription = $"existing asset type is {assetType}";
                return false;
            }

            GameObject originalSource = PrefabUtility.GetCorrespondingObjectFromOriginalSource(existingPrefab);
            string existingSourcePath = originalSource != null
                ? BlenderPipelineRules.NormalizeAssetPath(AssetDatabase.GetAssetPath(originalSource))
                : string.Empty;

            if (originalSource == expectedFbxAsset
                || string.Equals(
                    existingSourcePath,
                    BlenderPipelineRules.NormalizeAssetPath(expectedFbxPath),
                    StringComparison.OrdinalIgnoreCase))
            {
                conflictDescription = null;
                return true;
            }

            conflictDescription = string.IsNullOrEmpty(existingSourcePath)
                ? "source FBX is <missing source>"
                : $"source FBX is '{existingSourcePath}'";
            return false;
        }

        private static void ReapplyImportDefaultsForSelection()
        {
            List<string> fbxPaths = CollectSelectedManagedFbxPaths();
            if (fbxPaths.Count == 0)
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] Select one or more .fbx files (or folders) inside '{BlenderPipelineRules.ManagedModelsRoot}'.");
                return;
            }

            int reimportedCount = 0;
            try
            {
                for (int i = 0; i < fbxPaths.Count; i++)
                {
                    string path = fbxPaths[i];
                    EditorUtility.DisplayProgressBar(
                        "Reapplying Blender Import Defaults",
                        $"Reimporting {Path.GetFileName(path)} ({i + 1}/{fbxPaths.Count})...",
                        (float)(i + 1) / fbxPaths.Count);

                    if (AssetImporter.GetAtPath(path) is ModelImporter importer)
                    {
                        BlenderPipelineRules.ApplyModelImportDefaults(importer, path);
                        importer.SaveAndReimport();
                        reimportedCount++;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[Blender Pipeline] Reapplied import defaults to {reimportedCount} FBX asset(s).");
        }

        private static bool HasSelectedManagedFbxAssets()
        {
            return CollectSelectedManagedFbxPaths().Count > 0;
        }

        private static List<string> CollectSelectedManagedFbxPaths()
        {
            List<string> results = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string[] selectedGuids = Selection.assetGUIDs;
            if (selectedGuids == null || selectedGuids.Length == 0)
            {
                return results;
            }

            for (int i = 0; i < selectedGuids.Length; i++)
            {
                string path = BlenderPipelineRules.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(selectedGuids[i]));
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                if (BlenderPipelineRules.IsManagedModelFbxPath(path))
                {
                    if (seen.Add(path))
                    {
                        results.Add(path);
                    }

                    continue;
                }

                if (AssetDatabase.IsValidFolder(path) && BlenderPipelineRules.IsInsideManagedModelsFolder(path))
                {
                    string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { path });
                    for (int m = 0; m < modelGuids.Length; m++)
                    {
                        string modelPath = BlenderPipelineRules.NormalizeAssetPath(
                            AssetDatabase.GUIDToAssetPath(modelGuids[m]));
                        if (BlenderPipelineRules.IsManagedModelFbxPath(modelPath) && seen.Add(modelPath))
                        {
                            results.Add(modelPath);
                        }
                    }
                }
            }

            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        private static List<string> FindAllManagedFbxPaths()
        {
            List<string> results = new List<string>();
            if (!AssetDatabase.IsValidFolder(BlenderPipelineRules.ManagedModelsRoot))
            {
                return results;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { BlenderPipelineRules.ManagedModelsRoot });
            for (int i = 0; i < modelGuids.Length; i++)
            {
                string path = BlenderPipelineRules.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(modelGuids[i]));
                if (BlenderPipelineRules.IsManagedModelFbxPath(path) && seen.Add(path))
                {
                    results.Add(path);
                }
            }

            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        private static void LogReport(
            string fbxPath,
            string prefabPath,
            string actionVerb,
            BlenderPipelineRules.HierarchySetupReport report,
            GameObject contextPrefab)
        {
            for (int i = 0; i < report.Warnings.Count; i++)
            {
                Debug.LogWarning($"[Blender Pipeline] ({Path.GetFileName(fbxPath)}) {report.Warnings[i]}", contextPrefab);
            }

            for (int i = 0; i < report.Notes.Count; i++)
            {
                Debug.Log($"[Blender Pipeline] ({Path.GetFileName(fbxPath)}) {report.Notes[i]}", contextPrefab);
            }

            Debug.Log(
                $"[Blender Pipeline] {actionVerb} '{prefabPath}' from '{fbxPath}' " +
                $"(ENV:{report.EnvironmentNodesConfigured}, COL/UCX:{report.ColliderProxiesConfigured}, " +
                $"ANCHOR:{report.GrappleAnchorsConfigured}, PROP:{report.NoisyPropsConfigured}, " +
                $"LIGHT:{report.LightsConfigured}, ITEM:{report.ItemsConfigured}).",
                contextPrefab);
        }
    }
}
