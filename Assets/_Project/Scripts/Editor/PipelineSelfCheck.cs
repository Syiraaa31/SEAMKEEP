using System;
using System.Collections.Generic;
using System.IO;
using BedroomDoll.AI;
using BedroomDoll.Interactions;
using BedroomDoll.Player;
using BedroomDoll.Systems;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Isolated PreviewScene & Bedroom scene self-QA audit + URP screenshot capture tool.
    /// Produces structured JSON reports and PNG captures in QA_Reports/ without dirtying active scenes.
    /// </summary>
    public static class PipelineSelfCheck
    {
        private const string SmokeTestMenuPath = "Tools/Bedroom Doll/QA/Run SmokeTest Self-Check & Capture";
        private const string BedroomQaMenuPath = "Tools/Bedroom Doll/QA/Run Bedroom Blockout Self-Check & Capture";

        private const string SmokeTestModelsFolder = "Assets/_Project/Art/Models/SmokeTest";
        private const string BedroomModelsFolder = "Assets/_Project/Art/Models/Bedroom";
        private const string PlayerDollFbxPath = "Assets/_Project/Art/Models/Characters/CHAR_PlayerDoll.fbx";
        private const string BedroomScenePath = "Assets/_Project/Scenes/Bedroom_Blockout.unity";
        private const string BedroomNavMeshAssetPath = "Assets/_Project/Scenes/Bedroom_Blockout_NavMesh.asset";
        private const string DevGreyboxScenePath = "Assets/_Project/Scenes/Dev_Greybox.unity";
        private const string DevGreyboxNavMeshPath = "Assets/_Project/Scenes/Dev_Greybox_NavMesh.asset";

        private const string DefaultReportsFolderName = "QA_Reports";
        private const string SmokeTestReportFileName = "unity_pipeline_report.json";
        private const string BedroomReportFileName = "unity_bedroom_report.json";
        private const int DefaultSnapshotResolution = 768;
        private const int SceneCaptureWidth = 1280;
        private const int SceneCaptureHeight = 720;

        // List dependent Prefab Variants BEFORE their parent FBX folder so AssetDatabase.DeleteAsset
        // never triggers transient "Missing Prefab Variant parent" errors during cleanup.
        public static readonly string[] LegacySmokeTestPaths =
        {
            "Assets/_Project/Prefabs/Environment/ENV_TestBed.prefab",
            "Assets/_Project/Prefabs/Props/PROP_Noisy_TestCan.prefab",
            "Assets/_Project/Prefabs/Lights/LIGHT_TestLamp.prefab",
            "Assets/_Project/Art/Models/SmokeTest"
        };

        [Serializable]
        public sealed class AssertionRecord
        {
            public string id;
            public string target;
            public bool passed;
            public string severity; // "Pass", "Warning", "Fail"
            public string expected;
            public string actual;
            public string notes;
        }

        [Serializable]
        public sealed class LampShadowDiagnostics
        {
            public bool evaluated;
            public string lightName;
            public Vector3 lightLocalPosition;
            public Vector3 lightWorldPosition;
            public string lightType;
            public string bakeType;
            public string shadowMode;
            public bool anyLampRendererCastsShadows;
            public bool diffuserShadowCastingOff;
            public bool baseStemCastsShadows;
            public float horizontalBlockedPercent;
            public float upwardBlockedPercent;
            public float downwardBlockedPercent;
            public bool blocksOwnPointLightShadow;
            public string shadowTestPngPath;
            public string summary;
        }

        [Serializable]
        public sealed class PrefabAuditRecord
        {
            public string fbxAssetPath;
            public string prefabAssetPath;
            public string prefabName;
            public string prefabAssetType;
            public Vector3 rootLocalPosition;
            public Vector3 rootLocalEulerAngles;
            public Vector3 rootLocalScale;
            public Vector3 boundsMin;
            public Vector3 boundsMax;
            public Vector3 boundsSize;
            public int missingScriptCount;
            public string staticFlags;
            public string snapshotPngPath;
            public LampShadowDiagnostics lampShadowDiagnostics;
            public List<string> hierarchySummary = new List<string>();
        }

        [Serializable]
        public sealed class SceneCaptureRecord
        {
            public string name;
            public string pngPath;
            public Vector3 cameraPosition;
            public Vector3 lookTarget;
            public bool captured;
        }

        [Serializable]
        public sealed class BatchQaReport
        {
            public string reportKind;
            public string timestampUtc;
            public string unityVersion;
            public bool overallPassed;
            public int totalAssertions;
            public int passedAssertions;
            public int failedAssertions;
            public int warningAssertions;
            public int totalMissingScripts;
            public List<string> consoleErrors = new List<string>();
            public List<string> consoleWarnings = new List<string>();
            public List<PrefabAuditRecord> prefabs = new List<PrefabAuditRecord>();
            public List<SceneCaptureRecord> sceneCaptures = new List<SceneCaptureRecord>();
            public List<AssertionRecord> assertions = new List<AssertionRecord>();
        }

        [MenuItem(SmokeTestMenuPath, false, 200)]
        public static void RunSmokeTestSelfCheckAndCapture()
        {
            List<string> smokeFbxPaths = FindFbxAssetsInFolder(SmokeTestModelsFolder);
            if (!AssetDatabase.IsValidFolder(SmokeTestModelsFolder) || smokeFbxPaths.Count == 0)
            {
                Debug.Log(
                    "[PipelineSelfCheck] Legacy SmokeTest assets are already cleaned up; skipping SmokeTest check. " +
                    "Use 'Tools > Bedroom Doll > QA > Run Bedroom Blockout Self-Check & Capture' for Phase 3B.");
                return;
            }

            string projectRoot = GetProjectRootPath();
            string reportsDir = Path.Combine(projectRoot, DefaultReportsFolderName);
            string reportPath = Path.Combine(reportsDir, SmokeTestReportFileName);

            BatchQaReport report = RunBatchSelfCheckAndCapture(
                smokeFbxPaths,
                reportPath,
                reportsDir,
                runSmokeTestAssertions: true,
                buildOrSyncFirst: true);

            LogFinalReportSummary("SmokeTest Self-Check", report, reportPath);
        }

        [MenuItem(BedroomQaMenuPath, false, 201)]
        public static void RunBedroomBlockoutSelfCheckMenu()
        {
            RunBedroomBlockoutSelfCheckAndCapture(
                priorConsoleErrors: null,
                priorConsoleWarnings: null,
                buildOrSyncPrefabsFirst: false);
        }

        /// <summary>
        /// Full Phase 3B Bedroom Blockout QA: verifies SmokeTest cleanup, audits all 16 Bedroom Prefab Variants
        /// in an isolated PreviewScene (including lamp dark-room shadow tests), audits Bedroom_Blockout.unity
        /// (NavMesh, under-bed clearance, patrol connectivity, 10 GrappleAnchors, Player_Doll safe spawn),
        /// captures 3 night interior PNGs, and writes QA_Reports/unity_bedroom_report.json.
        /// </summary>
        public static BatchQaReport RunBedroomBlockoutSelfCheckAndCapture(
            IReadOnlyList<string> priorConsoleErrors = null,
            IReadOnlyList<string> priorConsoleWarnings = null,
            bool buildOrSyncPrefabsFirst = false)
        {
            string projectRoot = GetProjectRootPath();
            string reportsDir = Path.Combine(projectRoot, DefaultReportsFolderName);
            string reportPath = Path.Combine(reportsDir, BedroomReportFileName);
            Directory.CreateDirectory(reportsDir);

            BatchQaReport report = new BatchQaReport
            {
                reportKind = "BedroomShowcasePhase4A",
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion
            };

            if (priorConsoleErrors != null)
            {
                for (int i = 0; i < priorConsoleErrors.Count; i++)
                {
                    report.consoleErrors.Add(priorConsoleErrors[i]);
                }
            }

            if (priorConsoleWarnings != null)
            {
                for (int i = 0; i < priorConsoleWarnings.Count; i++)
                {
                    report.consoleWarnings.Add(priorConsoleWarnings[i]);
                }
            }

            List<string> capturedErrors = new List<string>();
            List<string> capturedWarnings = new List<string>();

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    capturedErrors.Add($"[{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    capturedWarnings.Add($"[Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleLog;
            try
            {
                // 1. Verify SmokeTest legacy assets were cleanly removed via AssetDatabase.
                VerifySmokeTestCleanup(report);

                // 2. Verify Dev_Greybox sandbox remains untouched.
                VerifyDevGreyboxIntact(report);

                // 3. Audit all 16 Bedroom Prefab Variants inside an isolated PreviewScene.
                List<string> bedroomFbxPaths = FindFbxAssetsInFolder(BedroomModelsFolder);
                AddAssertion(
                    report,
                    "bedroom_fbx_count",
                    "Prefabs",
                    bedroomFbxPaths.Count == 16,
                    "16 modular Bedroom FBX files in Assets/_Project/Art/Models/Bedroom",
                    $"{bedroomFbxPaths.Count} FBX file(s) found",
                    string.Empty);

                if (bedroomFbxPaths.Count > 0)
                {
                    if (buildOrSyncPrefabsFirst)
                    {
                        InvokeBlenderFbxPrefabMenuBuildOrSync(bedroomFbxPaths, report);
                    }

                    AuditBedroomPrefabsInPreviewScene(bedroomFbxPaths, reportsDir, report);
                }

                // 3b. Audit hero stylized CHAR_PlayerDoll Prefab Variant (bounds, 0 colliders, 0 static flags, clean joint axes).
                AuditPlayerDollPrefabInPreviewScene(report);

                // 4. Audit assembled cozy Bedroom_Blockout.unity scene, performance budgets & capture 5 HDR look-dev PNGs.
                AuditAndCaptureBedroomScene(reportsDir, report);
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
            }

            report.consoleErrors.AddRange(capturedErrors);
            report.consoleWarnings.AddRange(capturedWarnings);

            AddAssertion(
                report,
                "zero_missing_scripts",
                "General",
                report.totalMissingScripts == 0,
                "0 missing scripts across all Bedroom prefabs and scene objects",
                $"{report.totalMissingScripts} missing script(s)",
                string.Empty);

            AddAssertion(
                report,
                "zero_console_errors_and_warnings",
                "General",
                report.consoleErrors.Count == 0 && report.consoleWarnings.Count == 0,
                "0 Console errors and 0 Console warnings during build & QA",
                $"{report.consoleErrors.Count} error(s), {report.consoleWarnings.Count} warning(s)",
                report.consoleErrors.Count > 0
                    ? string.Join(" | ", report.consoleErrors)
                    : (report.consoleWarnings.Count > 0 ? string.Join(" | ", report.consoleWarnings) : string.Empty));

            FinalizeReportCounts(report);

            string json = JsonUtility.ToJson(report, prettyPrint: true);
            File.WriteAllText(reportPath, json);

            LogFinalReportSummary("Bedroom Blockout Self-Check", report, reportPath);
            return report;
        }

        /// <summary>
        /// Reusable entry point for asset batches in an isolated PreviewScene.
        /// </summary>
        public static BatchQaReport RunBatchSelfCheckAndCapture(
            IReadOnlyList<string> fbxAssetPaths,
            string reportOutputPath,
            string screenshotOutputDirectory,
            bool runSmokeTestAssertions = false,
            bool buildOrSyncFirst = true,
            int snapshotResolution = DefaultSnapshotResolution)
        {
            Directory.CreateDirectory(screenshotOutputDirectory);
            string reportDir = Path.GetDirectoryName(reportOutputPath);
            if (!string.IsNullOrEmpty(reportDir))
            {
                Directory.CreateDirectory(reportDir);
            }

            BatchQaReport report = new BatchQaReport
            {
                reportKind = runSmokeTestAssertions ? "SmokeTest" : "AssetBatch",
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion
            };

            List<string> capturedErrors = new List<string>();
            List<string> capturedWarnings = new List<string>();

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    capturedErrors.Add($"[{type}] {condition}");
                }
                else if (type == LogType.Warning)
                {
                    capturedWarnings.Add($"[Warning] {condition}");
                }
            }

            Application.logMessageReceived += HandleLog;
            try
            {
                if (fbxAssetPaths == null || fbxAssetPaths.Count == 0)
                {
                    AddAssertion(
                        report,
                        "fbx_inputs_present",
                        "Batch",
                        false,
                        "At least 1 managed .fbx asset",
                        "0 .fbx assets found",
                        string.Empty);
                }
                else
                {
                    if (buildOrSyncFirst)
                    {
                        InvokeBlenderFbxPrefabMenuBuildOrSync(fbxAssetPaths, report);
                    }

                    AuditPrefabsInPreviewScene(
                        fbxAssetPaths,
                        screenshotOutputDirectory,
                        runSmokeTestAssertions,
                        snapshotResolution,
                        report);
                }
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
            }

            report.consoleErrors.AddRange(capturedErrors);
            report.consoleWarnings.AddRange(capturedWarnings);

            AddAssertion(
                report,
                "zero_missing_scripts",
                "General",
                report.totalMissingScripts == 0,
                "0 missing scripts across all prefabs",
                $"{report.totalMissingScripts} missing script(s)",
                string.Empty);

            AddAssertion(
                report,
                "zero_console_errors",
                "General",
                report.consoleErrors.Count == 0,
                "0 Console errors during self-check",
                $"{report.consoleErrors.Count} error(s), {report.consoleWarnings.Count} warning(s)",
                report.consoleErrors.Count > 0 ? string.Join(" | ", report.consoleErrors) : string.Empty);

            FinalizeReportCounts(report);

            string json = JsonUtility.ToJson(report, prettyPrint: true);
            File.WriteAllText(reportOutputPath, json);
            return report;
        }

        /// <summary>
        /// Reusable standalone 3/4 prefab snapshot helper running strictly inside an isolated PreviewScene.
        /// </summary>
        public static bool CapturePrefabSnapshot(
            GameObject prefabAsset,
            string outputPngPath,
            int resolution = DefaultSnapshotResolution,
            bool shadowTestMode = false,
            bool showGameplayMarkers = true)
        {
            if (prefabAsset == null)
            {
                return false;
            }

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject instance = null;
            try
            {
                instance = PrefabUtility.InstantiatePrefab(prefabAsset, previewScene) as GameObject;
                if (instance == null)
                {
                    return false;
                }

                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();

                return CaptureInstanceInPreviewScene(
                    previewScene,
                    instance,
                    outputPngPath,
                    resolution,
                    shadowTestMode,
                    showGameplayMarkers);
            }
            finally
            {
                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        // =========================================================================
        // Phase 3B Bedroom Prefab & Scene Audits
        // =========================================================================

        private static void VerifySmokeTestCleanup(BatchQaReport report)
        {
            List<string> remaining = new List<string>();
            for (int i = 0; i < LegacySmokeTestPaths.Length; i++)
            {
                string path = LegacySmokeTestPaths[i];
                bool exists = AssetDatabase.IsValidFolder(path)
                    || AssetDatabase.LoadMainAssetAtPath(path) != null;
                if (exists)
                {
                    remaining.Add(path);
                }
            }

            AddAssertion(
                report,
                "smoketest_cleanup_complete",
                "Cleanup",
                remaining.Count == 0,
                "All 4 legacy SmokeTest asset paths removed via AssetDatabase",
                remaining.Count == 0 ? "0 SmokeTest paths remaining" : $"Still present: {string.Join(", ", remaining)}",
                string.Empty);
        }

        private static void VerifyDevGreyboxIntact(BatchQaReport report)
        {
            bool sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(DevGreyboxScenePath) != null;
            bool navExists = AssetDatabase.LoadAssetAtPath<NavMeshData>(DevGreyboxNavMeshPath) != null;
            AddAssertion(
                report,
                "dev_greybox_intact",
                "Safety",
                sceneExists && navExists,
                "Dev_Greybox.unity and Dev_Greybox_NavMesh.asset remain intact",
                $"scene={sceneExists}, navMesh={navExists}",
                string.Empty);
        }

        private static void AuditBedroomPrefabsInPreviewScene(
            IReadOnlyList<string> fbxAssetPaths,
            string reportsDir,
            BatchQaReport report)
        {
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                for (int i = 0; i < fbxAssetPaths.Count; i++)
                {
                    string fbxPath = BlenderPipelineRules.NormalizeAssetPath(fbxAssetPaths[i]);
                    string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPath);
                    string prefabName = Path.GetFileNameWithoutExtension(prefabPath);

                    GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefabAsset == null)
                    {
                        AddAssertion(
                            report,
                            $"prefab_exists_{prefabName}",
                            prefabName,
                            false,
                            $"Prefab Variant at '{prefabPath}'",
                            "Missing prefab asset",
                            string.Empty);
                        continue;
                    }

                    PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(prefabAsset);
                    AddAssertion(
                        report,
                        $"prefab_is_variant_{prefabName}",
                        prefabName,
                        assetType == PrefabAssetType.Variant,
                        "PrefabAssetType.Variant",
                        assetType.ToString(),
                        prefabPath);

                    GameObject instance = null;
                    try
                    {
                        instance = PrefabUtility.InstantiatePrefab(prefabAsset, previewScene) as GameObject;
                        if (instance == null)
                        {
                            AddAssertion(
                                report,
                                $"prefab_instantiate_{prefabName}",
                                prefabName,
                                false,
                                "Prefab instantiates cleanly in PreviewScene",
                                "InstantiatePrefab returned null",
                                string.Empty);
                            continue;
                        }

                        instance.transform.position = Vector3.zero;
                        instance.transform.rotation = Quaternion.identity;
                        Physics.SyncTransforms();

                        PrefabAuditRecord record = BuildBasePrefabAuditRecord(fbxPath, prefabPath, prefabAsset, instance);
                        report.totalMissingScripts += record.missingScriptCount;

                        bool rotOk = Quaternion.Angle(instance.transform.localRotation, Quaternion.identity) <= 0.1f;
                        bool scaleOk = (instance.transform.localScale - Vector3.one).magnitude <= 0.005f;
                        AddAssertion(
                            report,
                            $"root_transform_{prefabName}",
                            prefabName,
                            rotOk && scaleOk,
                            "root rot (0,0,0), scale (1,1,1)",
                            $"rot={FormatVec(record.rootLocalEulerAngles)}, scale={FormatVec(record.rootLocalScale)}",
                            string.Empty);

                        BlenderAssetPrefix prefix = BlenderPipelineRules.DetectPrefix(prefabName);
                        switch (prefix)
                        {
                            case BlenderAssetPrefix.Environment:
                                VerifyBedroomEnvironmentPrefab(prefabName, instance, report);
                                break;
                            case BlenderAssetPrefix.NoisyProp:
                                VerifyBedroomNoisyPropPrefab(prefabName, instance, report);
                                break;
                            case BlenderAssetPrefix.Light:
                                VerifyBedroomLightPrefab(prefabName, instance, record, reportsDir, previewScene, report);
                                break;
                            case BlenderAssetPrefix.Item:
                                VerifyBedroomItemPrefab(prefabName, instance, report);
                                break;
                        }

                        // Verify any nested ANCHOR_Grapple_ children inside this prefab.
                        VerifyNestedGrappleAnchorsInPrefab(prefabName, instance, report);

                        report.prefabs.Add(record);
                    }
                    finally
                    {
                        if (instance != null)
                        {
                            UnityEngine.Object.DestroyImmediate(instance);
                        }
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static void VerifyBedroomEnvironmentPrefab(string prefabName, GameObject envRoot, BatchQaReport report)
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(envRoot);
            bool hasAllEnvStatic = (flags & BlenderPipelineRules.EnvironmentStaticFlags) == BlenderPipelineRules.EnvironmentStaticFlags;
            AddAssertion(
                report,
                $"env_static_flags_{prefabName}",
                prefabName,
                hasAllEnvStatic,
                BlenderPipelineRules.EnvironmentStaticFlags.ToString(),
                flags.ToString(),
                string.Empty);

            Collider[] colliders = envRoot.GetComponentsInChildren<Collider>(includeInactive: false);
            AddAssertion(
                report,
                $"env_has_collider_{prefabName}",
                prefabName,
                colliders.Length > 0,
                "At least 1 enabled Collider (MeshCollider or COL_ proxy)",
                $"{colliders.Length} collider(s)",
                string.Empty);

            // Check COL_/UCX_ proxies have disabled MeshRenderer, enabled Collider, and non-static flags.
            Transform[] all = envRoot.GetComponentsInChildren<Transform>(includeInactive: true);
            int proxyCount = 0;
            List<string> badProxies = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                GameObject go = all[i].gameObject;
                if (!BlenderPipelineRules.IsColliderProxyName(go.name))
                {
                    continue;
                }

                proxyCount++;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                Collider col = go.GetComponent<Collider>();
                StaticEditorFlags proxyFlags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((mr != null && mr.enabled) || col == null || !col.enabled || proxyFlags != 0)
                {
                    badProxies.Add(go.name);
                }
            }

            if (proxyCount > 0)
            {
                AddAssertion(
                    report,
                    $"env_col_proxies_clean_{prefabName}",
                    prefabName,
                    badProxies.Count == 0,
                    $"All {proxyCount} COL_/UCX_ proxy(s) hidden renderer, enabled collider, static=0",
                    badProxies.Count == 0 ? $"{proxyCount}/{proxyCount} clean" : $"Issues on: {string.Join(", ", badProxies)}",
                    string.Empty);
            }
        }

        private static void VerifyNestedGrappleAnchorsInPrefab(string prefabName, GameObject root, BatchQaReport report)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (BlenderPipelineRules.DetectPrefix(t.name) != BlenderAssetPrefix.GrappleAnchor)
                {
                    continue;
                }

                GrappleAnchor comp = t.GetComponent<GrappleAnchor>();
                Collider[] cols = t.GetComponentsInChildren<Collider>(includeInactive: true);
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                bool ok = comp != null && cols.Length == 0 && flags == 0;

                AddAssertion(
                    report,
                    $"anchor_valid_{prefabName}_{t.name}",
                    $"{prefabName}/{t.name}",
                    ok,
                    "GrappleAnchor attached, 0 colliders, static=0",
                    $"hasComp={comp != null}, colliders={cols.Length}, static={(int)flags}, localPos={FormatVec(t.localPosition)}",
                    string.Empty);
            }
        }

        private static void VerifyBedroomNoisyPropPrefab(string prefabName, GameObject propRoot, BatchQaReport report)
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(propRoot);
            Rigidbody rb = propRoot.GetComponent<Rigidbody>();
            NoisyProp noisy = propRoot.GetComponent<NoisyProp>();
            NavMeshModifier navMod = propRoot.GetComponent<NavMeshModifier>();
            MeshCollider meshCol = propRoot.GetComponentInChildren<MeshCollider>(includeInactive: true);
            BoxCollider boxCol = propRoot.GetComponentInChildren<BoxCollider>(includeInactive: true);

            bool componentsOk = flags == 0 && rb != null && noisy != null && navMod != null && navMod.ignoreFromBuild;
            AddAssertion(
                report,
                $"prop_components_{prefabName}",
                prefabName,
                componentsOk,
                "non-static, Rigidbody, NoisyProp, NavMeshModifier(ignoreFromBuild=true)",
                $"static={(int)flags}, rb={rb != null}, noisy={noisy != null}, navIgnore={(navMod != null && navMod.ignoreFromBuild)}",
                string.Empty);

            bool convexOk = meshCol != null && meshCol.convex && meshCol.sharedMesh != null && boxCol == null;
            string colActual = meshCol != null
                ? $"MeshCollider(convex={meshCol.convex}, mesh={(meshCol.sharedMesh != null ? meshCol.sharedMesh.name : "null")})"
                : "No MeshCollider";
            if (boxCol != null)
            {
                colActual += " + FALLBACK BoxCollider DETECTED!";
            }

            AddAssertion(
                report,
                $"prop_convex_mesh_collider_{prefabName}",
                prefabName,
                convexOk,
                "Convex MeshCollider (no BoxCollider fallback)",
                colActual,
                boxCol != null ? "Fell back to BoxCollider; inspect mesh topology." : string.Empty);
        }

        private static void VerifyBedroomLightPrefab(
            string prefabName,
            GameObject lampRoot,
            PrefabAuditRecord record,
            string reportsDir,
            Scene previewScene,
            BatchQaReport report)
        {
            LampSwitchInteractable lampSwitch = lampRoot.GetComponent<LampSwitchInteractable>();
            Light childLight = lampRoot.GetComponentInChildren<Light>(includeInactive: true);
            Collider[] cols = lampRoot.GetComponentsInChildren<Collider>(includeInactive: false);

            bool baseOk = lampSwitch != null
                && childLight != null
                && childLight.lightmapBakeType == LightmapBakeType.Realtime
                && cols.Length > 0;

            AddAssertion(
                report,
                $"light_core_setup_{prefabName}",
                prefabName,
                baseOk,
                "LampSwitchInteractable, Realtime child Light, interaction Collider",
                $"switch={lampSwitch != null}, light={(childLight != null ? childLight.lightmapBakeType.ToString() : "null")}, colliders={cols.Length}",
                string.Empty);

            // Check diffuser (Shade/Bulb/Glow) ShadowCastingMode.Off and solid base/stem ShadowCastingMode.On.
            Renderer[] renderers = lampRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
            int diffuserCount = 0;
            List<string> badDiffusers = new List<string>();
            bool rootCastsShadows = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (BlenderPipelineRules.IsColliderProxyName(r.name))
                {
                    continue;
                }

                if (r.transform == lampRoot.transform)
                {
                    rootCastsShadows = r.shadowCastingMode != ShadowCastingMode.Off;
                    continue;
                }

                string n = r.name;
                bool isDiffuser = n.IndexOf("Shade", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isDiffuser)
                {
                    diffuserCount++;
                    if (r.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        badDiffusers.Add($"{n}({r.shadowCastingMode})");
                    }
                }
            }

            bool shadowSplitOk = diffuserCount > 0 && badDiffusers.Count == 0 && rootCastsShadows;
            AddAssertion(
                report,
                $"light_diffuser_shadow_split_{prefabName}",
                prefabName,
                shadowSplitOk,
                "Shade/Bulb/Glow child renderers ShadowCastingMode.Off; Base/Stem root casts shadows ON",
                $"diffusers={diffuserCount}, badDiffusers={badDiffusers.Count}, baseRootCastsShadows={rootCastsShadows}",
                badDiffusers.Count > 0 ? $"Diffusers still casting shadows: {string.Join(", ", badDiffusers)}" : string.Empty);

            EvaluateLampShadowBlockage(prefabName, lampRoot, record, reportsDir, DefaultSnapshotResolution, previewScene, report);
            if (record.lampShadowDiagnostics != null)
            {
                record.lampShadowDiagnostics.diffuserShadowCastingOff = diffuserCount > 0 && badDiffusers.Count == 0;
                record.lampShadowDiagnostics.baseStemCastsShadows = rootCastsShadows;
            }
        }

        private static void VerifyBedroomItemPrefab(string prefabName, GameObject itemRoot, BatchQaReport report)
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(itemRoot);
            Renderer r = itemRoot.GetComponentInChildren<Renderer>(includeInactive: false);
            AddAssertion(
                report,
                $"item_setup_{prefabName}",
                prefabName,
                flags == 0 && r != null,
                "non-static with active Renderer",
                $"static={(int)flags}, hasRenderer={r != null}",
                string.Empty);
        }

        private static void AuditPlayerDollPrefabInPreviewScene(BatchQaReport report)
        {
            string dollPrefabPath = BlenderPipelineRules.GetTargetPrefabPath(PlayerDollFbxPath);
            GameObject dollPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(dollPrefabPath);
            if (dollPrefab == null)
            {
                AddAssertion(
                    report,
                    "doll_prefab_exists",
                    "CHAR_PlayerDoll",
                    false,
                    $"CHAR_PlayerDoll Prefab Variant at '{dollPrefabPath}'",
                    "Missing prefab asset",
                    string.Empty);
                return;
            }

            PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(dollPrefab);
            AddAssertion(
                report,
                "doll_prefab_is_variant",
                "CHAR_PlayerDoll",
                assetType == PrefabAssetType.Variant,
                "PrefabAssetType.Variant",
                assetType.ToString(),
                dollPrefabPath);

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            GameObject instance = null;
            try
            {
                instance = PrefabUtility.InstantiatePrefab(dollPrefab, previewScene) as GameObject;
                if (instance == null)
                {
                    AddAssertion(report, "doll_prefab_instantiate", "CHAR_PlayerDoll", false, "Instantiates cleanly", "null", string.Empty);
                    return;
                }

                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                Physics.SyncTransforms();

                PrefabAuditRecord record = BuildBasePrefabAuditRecord(PlayerDollFbxPath, dollPrefabPath, dollPrefab, instance);
                report.totalMissingScripts += record.missingScriptCount;

                // Height ~1.40 UU, feet bottom flush at Y = 0.00.
                bool heightOk = Mathf.Abs(record.boundsSize.y - 1.40f) <= 0.04f && Mathf.Abs(record.boundsMin.y) <= 0.025f;
                AddAssertion(
                    report,
                    "doll_bounds_height_and_grounding",
                    "CHAR_PlayerDoll",
                    heightOk,
                    "height 1.40u (±0.04), feet bottom Y = 0.00 (±0.025)",
                    $"size={FormatVec(record.boundsSize)}, minY={record.boundsMin.y:F4}, maxY={record.boundsMax.y:F4}",
                    string.Empty);

                // Zero static flags and zero colliders anywhere inside CHAR_PlayerDoll.
                Transform[] allNodes = instance.GetComponentsInChildren<Transform>(includeInactive: true);
                int colliderCount = 0;
                int staticNodeCount = 0;
                for (int i = 0; i < allNodes.Length; i++)
                {
                    colliderCount += allNodes[i].GetComponents<Collider>().Length;
                    if (GameObjectUtility.GetStaticEditorFlags(allNodes[i].gameObject) != 0)
                    {
                        staticNodeCount++;
                    }
                }

                AddAssertion(
                    report,
                    "doll_no_static_no_colliders",
                    "CHAR_PlayerDoll",
                    colliderCount == 0 && staticNodeCount == 0,
                    "0 Colliders and 0 static-flagged nodes inside CHAR_PlayerDoll",
                    $"colliders={colliderCount}, staticNodes={staticNodeCount}",
                    string.Empty);

                // Verify all 15 child articulated joints exist with clean (0,0,0) localRotation and (1,1,1) localScale.
                string[] expectedJoints =
                {
                    "Hips",
                    "UpperLeg_L", "LowerLeg_L",
                    "UpperLeg_R", "LowerLeg_R",
                    "Torso",
                    "Head", "BeaniePomPom",
                    "UpperArm_L", "LowerArm_L",
                    "UpperArm_R", "LowerArm_R",
                    "ScarfTail_01", "ScarfTail_02",
                    "ThreadSpoolAnchor"
                };
                List<string> missingJoints = new List<string>();
                List<string> badAxisJoints = new List<string>();

                for (int j = 0; j < expectedJoints.Length; j++)
                {
                    Transform joint = FindChildByNameRecursive(instance.transform, expectedJoints[j]);
                    if (joint == null)
                    {
                        missingJoints.Add(expectedJoints[j]);
                        continue;
                    }

                    bool rotClean = Quaternion.Angle(joint.localRotation, Quaternion.identity) <= 0.1f;
                    bool scaleClean = (joint.localScale - Vector3.one).magnitude <= 0.005f;
                    if (!rotClean || !scaleClean)
                    {
                        badAxisJoints.Add($"{expectedJoints[j]}(rot={FormatVec(joint.localEulerAngles)},scl={FormatVec(joint.localScale)})");
                    }
                }

                AddAssertion(
                    report,
                    "doll_articulated_joints_clean",
                    "CHAR_PlayerDoll",
                    missingJoints.Count == 0 && badAxisJoints.Count == 0,
                    $"All {expectedJoints.Length} 2-bone articulated joints present with localRot=(0,0,0) and localScale=(1,1,1)",
                    missingJoints.Count == 0 && badAxisJoints.Count == 0
                        ? $"{expectedJoints.Length}/{expectedJoints.Length} clean true-joint pivots"
                        : $"missing=[{string.Join(", ", missingJoints)}], badAxes=[{string.Join(", ", badAxisJoints)}]",
                    string.Empty);

                report.prefabs.Add(record);
            }
            finally
            {
                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static void AuditAndCaptureBedroomScene(string reportsDir, BatchQaReport report)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.Equals(
                    BlenderPipelineRules.NormalizeAssetPath(activeScene.path),
                    BedroomScenePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BedroomScenePath) == null)
                {
                    AddAssertion(
                        report,
                        "bedroom_scene_exists",
                        "Scene",
                        false,
                        $"Scene saved at '{BedroomScenePath}'",
                        "Scene asset not found",
                        "Run 'Tools > Bedroom Doll > Phase 4A - Rebuild Cozy Bedroom & Run QA' first.");
                    return;
                }

                activeScene = EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            AddAssertion(
                report,
                "bedroom_scene_loaded",
                "Scene",
                activeScene.IsValid() && string.Equals(
                    BlenderPipelineRules.NormalizeAssetPath(activeScene.path),
                    BedroomScenePath,
                    StringComparison.OrdinalIgnoreCase),
                BedroomScenePath,
                activeScene.path,
                string.Empty);

            int sceneMissingScripts = 0;
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                sceneMissingScripts += CountMissingScriptsRecursive(roots[i]);
            }

            report.totalMissingScripts += sceneMissingScripts;
            AddAssertion(
                report,
                "scene_zero_missing_scripts",
                "Scene",
                sceneMissingScripts == 0,
                "0 missing scripts in Bedroom_Blockout.unity",
                $"{sceneMissingScripts} missing script(s)",
                string.Empty);

            Physics.SyncTransforms();

            // 1. Verify NavMeshSurface points to Bedroom_Blockout_NavMesh.asset & under-bed clearance holds.
            NavMeshSurface surface = UnityEngine.Object.FindFirstObjectByType<NavMeshSurface>();
            string navMeshPath = surface != null && surface.navMeshData != null
                ? BlenderPipelineRules.NormalizeAssetPath(AssetDatabase.GetAssetPath(surface.navMeshData))
                : string.Empty;
            AddAssertion(
                report,
                "scene_navmesh_asset_wired",
                "NavMesh",
                surface != null && string.Equals(navMeshPath, BedroomNavMeshAssetPath, StringComparison.OrdinalIgnoreCase),
                BedroomNavMeshAssetPath,
                surface == null ? "No NavMeshSurface" : (string.IsNullOrEmpty(navMeshPath) ? "<null or unpersisted NavMeshData>" : navMeshPath),
                string.Empty);

            Vector3 underBedCenter = new Vector3(-9.5f, 0.0f, -4.5f);
            bool hasUnderBedNav = NavMesh.SamplePosition(underBedCenter, out NavMeshHit underBedHit, 1.5f, NavMesh.AllAreas);
            AddAssertion(
                report,
                "scene_under_bed_no_navmesh",
                "NavMesh",
                !hasUnderBedNav,
                "NO NavMesh under ENV_Bed 1.25u center (-9.5, 0, -4.5) within 1.5u radius",
                hasUnderBedNav ? $"UNEXPECTED NavMesh hit at {FormatVec(underBedHit.position)} (dist={underBedHit.distance:F2})" : "Clear (no NavMesh under bed)",
                string.Empty);

            Vector3 openFloorCenter = new Vector3(7.0f, 0.0f, -5.0f);
            bool hasOpenFloorNav = NavMesh.SamplePosition(openFloorCenter, out NavMeshHit floorHit, 1.0f, NavMesh.AllAreas);
            AddAssertion(
                report,
                "scene_open_floor_has_navmesh",
                "NavMesh",
                hasOpenFloorNav,
                "NavMesh exists on open bedroom floor (7.0, 0, -5.0)",
                hasOpenFloorNav ? $"NavMesh hit at {FormatVec(floorHit.position)} (dist={floorHit.distance:F3})" : "No NavMesh on open floor!",
                string.Empty);

            // 2. Verify all 10 GrappleAnchor instances are present & active.
            GrappleAnchor[] sceneAnchors = UnityEngine.Object.FindObjectsByType<GrappleAnchor>(FindObjectsSortMode.None);
            List<string> anchorNames = new List<string>(sceneAnchors.Length);
            int activeAnchorCount = 0;
            for (int i = 0; i < sceneAnchors.Length; i++)
            {
                if (sceneAnchors[i].isActiveAndEnabled)
                {
                    activeAnchorCount++;
                }

                anchorNames.Add($"{sceneAnchors[i].name}@{FormatVec(sceneAnchors[i].AttachPosition)}");
            }

            anchorNames.Sort(StringComparer.OrdinalIgnoreCase);
            AddAssertion(
                report,
                "scene_ten_grapple_anchors",
                "GrappleAnchors",
                sceneAnchors.Length == 10 && activeAnchorCount == 10,
                "10 active GrappleAnchor instances in Bedroom_Blockout.unity",
                $"{activeAnchorCount}/{sceneAnchors.Length} active",
                string.Join("; ", anchorNames));

            // 3. Verify Player_Doll spawn, stylized CHAR_PlayerDoll mount, and practical lamps.
            VerifyPlayerSpawnAndLamps(activeScene, report);

            // 4. Verify horror ShadowEntityAI / ChildSleepSystem removed and cozy systems present.
            ShadowEntityAI horrorEntity = UnityEngine.Object.FindFirstObjectByType<ShadowEntityAI>();
            ChildSleepSystem sleepSystem = UnityEngine.Object.FindFirstObjectByType<ChildSleepSystem>();
            RoomMoodController moodController = UnityEngine.Object.FindFirstObjectByType<RoomMoodController>();
            DebugHudOverlay debugHud = UnityEngine.Object.FindFirstObjectByType<DebugHudOverlay>();

            AddAssertion(
                report,
                "scene_cozy_no_horror_entity",
                "Systems",
                horrorEntity == null && sleepSystem == null,
                "Horror ShadowEntityAI and ChildSleepSystem removed from cozy Bedroom_Blockout.unity",
                $"shadowEntity={(horrorEntity != null ? horrorEntity.name : "none")}, sleepSystem={(sleepSystem != null ? sleepSystem.name : "none")}",
                string.Empty);

            AddAssertion(
                report,
                "scene_cozy_systems_present",
                "Systems",
                moodController != null && debugHud != null,
                "RoomMoodController and DebugHudOverlay present",
                $"roomMoodController={moodController != null}, debugHud={debugHud != null}",
                string.Empty);

            // 5. Verify URP HDR, Post-Processing, SSAO, SRP Batcher, Global Volume, and <= 4 shadow lights budget across all 3 moods.
            VerifyUrpAndPerformanceBudgets(activeScene, moodController, report);

            // 6. Verify ALL required serialized references (no None configs/joints/targets).
            VerifyBedroomSerializedReferences(activeScene, report);

            // 6b. Automated Crouch Foot-Grounding Audit (0% floor clipping across full crouch, mid-crouch & crouch-walk).
            AuditPlayerDollCrouchGrounding(activeScene, report);

            // 6c. Automated PBR Micro-Detail Normal & Matte Roughness Calibration Audit.
            VerifyPbrDetailNormalsAndMatteCalibration(report);

            // 7. Capture 7 high-res (1280x720) HDR + Post-Processing + SMAA High Unity look-dev & QA PNGs.
            CaptureBedroomLookDevViews(activeScene, moodController, reportsDir, report);
        }

        private static void VerifyUrpAndPerformanceBudgets(
            Scene scene,
            RoomMoodController moodController,
            BatchQaReport report)
        {
            UniversalRenderPipelineAsset rpAsset = UniversalRenderPipeline.asset
                ?? (GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset);

            bool srpBatcherOn = rpAsset != null && rpAsset.useSRPBatcher;
            bool hdrOn = rpAsset != null && rpAsset.supportsHDR;

            AddAssertion(
                report,
                "perf_urp_srp_batcher_and_hdr",
                "Performance",
                srpBatcherOn && hdrOn,
                "Active URP Asset has SRP Batcher ON and HDR ON",
                rpAsset != null ? $"useSRPBatcher={srpBatcherOn}, supportsHDR={hdrOn}, shadowDist={rpAsset.shadowDistance:F0}" : "URP asset is null",
                string.Empty);

            // Verify SSAO Renderer Feature active on active URP Renderer.
            bool ssaoActive = false;
            if (rpAsset != null)
            {
                SerializedObject rpSo = new SerializedObject(rpAsset);
                SerializedProperty listProp = rpSo.FindProperty("m_RendererDataList");
                if (listProp != null && listProp.isArray && listProp.arraySize > 0)
                {
                    ScriptableRendererData rendererData = listProp.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData;
                    if (rendererData != null)
                    {
                        for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
                        {
                            ScriptableRendererFeature f = rendererData.rendererFeatures[i];
                            if (f != null && f.GetType().Name.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                ssaoActive = f.isActive;
                                break;
                            }
                        }
                    }
                }
            }

            AddAssertion(
                report,
                "lookdev_ssao_active",
                "LookDev",
                ssaoActive,
                "ScreenSpaceAmbientOcclusion Renderer Feature active on URP Renderer",
                $"ssaoActive={ssaoActive}",
                string.Empty);

            // Verify Main Camera HDR + Post-Processing + SMAA High + Volume Layer Mask.
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            UniversalAdditionalCameraData camData = mainCam != null ? mainCam.GetUniversalAdditionalCameraData() : null;
            bool camPostOk = mainCam != null
                && mainCam.allowHDR
                && camData != null
                && camData.renderPostProcessing
                && (camData.volumeLayerMask & 1) != 0
                && camData.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing
                && camData.antialiasingQuality == AntialiasingQuality.High;

            AddAssertion(
                report,
                "lookdev_main_camera_post_and_smaa",
                "LookDev",
                camPostOk,
                "Main Camera: allowHDR=true, renderPostProcessing=true, SMAA High, volumeLayerMask includes Default",
                camData != null
                    ? $"hdr={mainCam.allowHDR}, post={camData.renderPostProcessing}, aa={camData.antialiasing}/{camData.antialiasingQuality}, volMask={camData.volumeLayerMask.value}"
                    : "Main Camera or UniversalAdditionalCameraData missing",
                string.Empty);

            // Verify Global Volume + Bedroom_PostProcessProfile overrides (ACES, Bloom, ColorAdjustments, Vignette, far-only Gaussian DoF).
            Volume globalVol = UnityEngine.Object.FindFirstObjectByType<Volume>();
            VolumeProfile prof = globalVol != null ? globalVol.sharedProfile : null;
            bool hasAces = prof != null && prof.TryGet(out Tonemapping tm) && tm.active && tm.mode.overrideState && tm.mode.value == TonemappingMode.ACES;
            bool hasBloom = prof != null && prof.TryGet(out Bloom bl) && bl.active && bl.intensity.overrideState && bl.intensity.value > 0f;
            bool hasColor = prof != null && prof.TryGet(out ColorAdjustments ca) && ca.active;
            bool hasVignette = prof != null && prof.TryGet(out Vignette vig) && vig.active;
            bool hasSafeDof = prof != null
                && prof.TryGet(out DepthOfField dof)
                && dof.active
                && dof.mode.value == DepthOfFieldMode.Gaussian
                && dof.gaussianStart.value >= 28f
                && dof.gaussianMaxRadius.value <= 0.6f;

            AddAssertion(
                report,
                "lookdev_global_volume_profile",
                "LookDev",
                globalVol != null && globalVol.isGlobal && hasAces && hasBloom && hasColor && hasVignette && hasSafeDof,
                "Global Volume with ACES, Bloom, ColorAdjustments, Vignette, Gaussian DoF (Start>=28, MaxRadius<=0.6)",
                prof != null
                    ? $"profile={prof.name}, aces={hasAces}, bloom={hasBloom}, color={hasColor}, vig={hasVignette}, safeDof={hasSafeDof}"
                    : "Missing Global Volume or sharedProfile",
                string.Empty);

            // Verify <= 4 realtime shadow-casting lights budget across ALL 3 lighting moods!
            int maxShadowLights = 0;
            List<string> perMoodCounts = new List<string>(3);
            RoomMood[] moods = { RoomMood.MorningSunbeam, RoomMood.GoldenHourSunset, RoomMood.CozyStarlightNight };

            if (moodController != null)
            {
                for (int m = 0; m < moods.Length; m++)
                {
                    moodController.ApplyMoodImmediate(moods[m]);
                    int activeShadowLights = CountActiveRealtimeShadowLights();
                    if (activeShadowLights > maxShadowLights)
                    {
                        maxShadowLights = activeShadowLights;
                    }

                    perMoodCounts.Add($"{moods[m]}={activeShadowLights}");
                }

                moodController.ApplyMoodImmediate(RoomMood.MorningSunbeam);
            }
            else
            {
                maxShadowLights = CountActiveRealtimeShadowLights();
                perMoodCounts.Add($"Current={maxShadowLights}");
            }

            AddAssertion(
                report,
                "perf_realtime_shadow_light_budget",
                "Performance",
                maxShadowLights <= 4 && maxShadowLights >= 1,
                "1..4 active realtime shadow-casting lights across all 3 moods (RTX 2050 60 FPS budget)",
                $"max={maxShadowLights} ({string.Join(", ", perMoodCounts)})",
                string.Empty);
        }

        private static int CountActiveRealtimeShadowLights()
        {
            Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l != null
                    && l.isActiveAndEnabled
                    && l.shadows != LightShadows.None
                    && l.lightmapBakeType != LightmapBakeType.Baked)
                {
                    count++;
                }
            }

            return count;
        }

        private static void VerifyPlayerSpawnAndLamps(Scene scene, BatchQaReport report)
        {
            GameObject playerGo = FindRootObjectByName(scene, "Player_Doll");
            bool hasDollChar = playerGo != null && FindChildByNameRecursive(playerGo.transform, "CHAR_PlayerDoll") != null;
            bool hasOldCapsule = playerGo != null && FindChildByNameRecursive(playerGo.transform, "BodyCapsule") != null;

            AddAssertion(
                report,
                "scene_player_present",
                "Player_Doll",
                playerGo != null
                && playerGo.GetComponent<DollMotor>() != null
                && playerGo.GetComponent<DollSwingController>() != null
                && playerGo.GetComponent<DollProceduralAnimator>() != null
                && hasDollChar
                && !hasOldCapsule,
                "Player_Doll with DollMotor, DollSwingController, DollProceduralAnimator, CHAR_PlayerDoll (no old capsule)",
                playerGo != null
                    ? $"pos={FormatVec(playerGo.transform.position)}, hasChar={hasDollChar}, oldCapsule={hasOldCapsule}"
                    : "Missing",
                string.Empty);

            LampSwitchInteractable[] lamps = UnityEngine.Object.FindObjectsByType<LampSwitchInteractable>(FindObjectsSortMode.None);
            LampSwitchInteractable deskLamp = null;
            LampSwitchInteractable nightstandLamp = null;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i].name.IndexOf("DeskLamp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    deskLamp = lamps[i];
                }
                else if (lamps[i].name.IndexOf("NightstandLamp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    nightstandLamp = lamps[i];
                }
            }

            bool deskStartLit = ReadSerializedBool(deskLamp, "startLit", fallback: false);
            bool nightstandStartLit = ReadSerializedBool(nightstandLamp, "startLit", fallback: true);
            Light deskLight = deskLamp != null ? deskLamp.GetComponentInChildren<Light>(true) : null;
            Light nightstandLight = nightstandLamp != null ? nightstandLamp.GetComponentInChildren<Light>(true) : null;

            AddAssertion(
                report,
                "scene_lamps_configured",
                "Lights",
                deskLamp != null && nightstandLamp != null
                && deskStartLit && !nightstandStartLit
                && deskLight != null && deskLight.range >= 10.5f
                && nightstandLight != null && nightstandLight.range >= 12.5f,
                "LIGHT_DeskLamp (startLit=true, range>=10.5) & LIGHT_NightstandLamp (startLit=false, range>=12.5)",
                $"Desk=(lit:{deskStartLit}, range:{(deskLight != null ? deskLight.range : 0f):F1}, int:{(deskLight != null ? deskLight.intensity : 0f):F1}), " +
                $"Nightstand=(lit:{nightstandStartLit}, range:{(nightstandLight != null ? nightstandLight.range : 0f):F1}, int:{(nightstandLight != null ? nightstandLight.intensity : 0f):F1})",
                string.Empty);

            if (playerGo != null)
            {
                CharacterController cc = playerGo.GetComponent<CharacterController>();
                float radius = cc != null ? cc.radius : 0.32f;
                float height = cc != null ? cc.height : 1.4f;
                Vector3 basePos = playerGo.transform.position;
                Vector3 p0 = basePos + Vector3.up * (radius + 0.04f);
                Vector3 p1 = basePos + Vector3.up * Mathf.Max(radius + 0.05f, height - radius - 0.04f);

                Collider[] overlaps = Physics.OverlapCapsule(p0, p1, Mathf.Max(0.1f, radius - 0.03f), ~0, QueryTriggerInteraction.Ignore);
                List<string> clippingHits = new List<string>();
                for (int i = 0; i < overlaps.Length; i++)
                {
                    if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(playerGo.transform))
                    {
                        clippingHits.Add(overlaps[i].name);
                    }
                }

                bool hasFloorSupport = Physics.Raycast(
                    basePos + Vector3.up * 0.25f,
                    Vector3.down,
                    out RaycastHit supportHit,
                    0.5f,
                    ~0,
                    QueryTriggerInteraction.Ignore);

                AddAssertion(
                    report,
                    "scene_player_spawn_no_clipping",
                    "Player_Doll",
                    clippingHits.Count == 0 && hasFloorSupport,
                    "Zero capsule clipping and solid ENV_Desk support directly under feet",
                    $"clippingCount={clippingHits.Count}, support={(hasFloorSupport ? $"{supportHit.collider.name} at Y={supportHit.point.y:F3}" : "NONE")}",
                    clippingHits.Count > 0 ? $"Overlapping: {string.Join(", ", clippingHits)}" : string.Empty);
            }
        }

        private static void VerifyBedroomSerializedReferences(Scene scene, BatchQaReport report)
        {
            // 1. Player_Doll serialized wiring (including DollProceduralAnimator & ThreadSpoolAnchor!)
            GameObject playerGo = FindRootObjectByName(scene, "Player_Doll");
            if (playerGo != null)
            {
                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_motor",
                    "Player_Doll/DollMotor",
                    playerGo.GetComponent<DollMotor>(),
                    "config", "inputReader", "swingController", "visualRoot", "cameraTarget", "cameraTransform");

                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_input",
                    "Player_Doll/DollInputReader",
                    playerGo.GetComponent<DollInputReader>(),
                    "inputActions", "cameraInputController");

                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_swing",
                    "Player_Doll/DollSwingController",
                    playerGo.GetComponent<DollSwingController>(),
                    "config", "inputReader", "motor", "cameraTransform");

                DollThreadVisual threadVisual = playerGo.GetComponent<DollThreadVisual>();
                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_thread",
                    "Player_Doll/DollThreadVisual",
                    threadVisual,
                    "swingController", "threadOrigin", "lineRenderer");

                if (threadVisual != null)
                {
                    SerializedObject tvSo = new SerializedObject(threadVisual);
                    Transform originT = tvSo.FindProperty("threadOrigin")?.objectReferenceValue as Transform;
                    AddAssertion(
                        report,
                        "wired_thread_spool_anchor",
                        "Player_Doll/DollThreadVisual",
                        originT != null && string.Equals(originT.name, "ThreadSpoolAnchor", StringComparison.Ordinal),
                        "DollThreadVisual.threadOrigin wired to CHAR_PlayerDoll's ThreadSpoolAnchor",
                        originT != null ? originT.name : "null",
                        string.Empty);
                }

                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_interactor",
                    "Player_Doll/PlayerInteractor",
                    playerGo.GetComponent<PlayerInteractor>(),
                    "inputReader");

                AssertNonNullSerializedFields(
                    report,
                    "wired_player_doll_animator",
                    "Player_Doll/DollProceduralAnimator",
                    playerGo.GetComponent<DollProceduralAnimator>(),
                    "motor", "swingController", "playerInteractor", "visualRoot",
                    "hips", "torso", "head", "beaniePomPom",
                    "upperArmL", "lowerArmL", "upperArmR", "lowerArmR",
                    "upperLegL", "lowerLegL", "upperLegR", "lowerLegR",
                    "scarfTail01", "scarfTail02");
            }

            // 2. CM_ThirdPersonCamera serialized wiring
            GameObject camRigGo = FindRootObjectByName(scene, "CM_ThirdPersonCamera");
            CinemachineCamera vcam = camRigGo != null ? camRigGo.GetComponent<CinemachineCamera>() : null;
            CinemachineInputAxisController axisCtrl = camRigGo != null ? camRigGo.GetComponent<CinemachineInputAxisController>() : null;
            bool vcamTargetsOk = vcam != null && vcam.Target.TrackingTarget != null && vcam.Target.LookAtTarget != null;

            bool lookXOk = false;
            bool lookYOk = false;
            if (axisCtrl != null && axisCtrl.Controllers != null)
            {
                for (int i = 0; i < axisCtrl.Controllers.Count; i++)
                {
                    CinemachineInputAxisController.Controller ctrl = axisCtrl.Controllers[i];
                    if (ctrl.Name == "Look Orbit X" && ctrl.Enabled && ctrl.Input.InputAction != null)
                    {
                        lookXOk = true;
                    }
                    else if (ctrl.Name == "Look Orbit Y" && ctrl.Enabled && ctrl.Input.InputAction != null)
                    {
                        lookYOk = true;
                    }
                }
            }

            AddAssertion(
                report,
                "wired_cm_third_person_camera",
                "CM_ThirdPersonCamera",
                vcamTargetsOk && lookXOk && lookYOk,
                "CinemachineCamera TrackingTarget/LookAtTarget assigned; Look Orbit X & Y enabled with InputAction",
                $"vcamTargetsOk={vcamTargetsOk}, lookX={lookXOk}, lookY={lookYOk}",
                string.Empty);

            // 3. GameSystems: RoomMoodController + Cozy DebugHudOverlay
            GameObject systemsGo = FindRootObjectByName(scene, "GameSystems");
            RoomMoodController moodCtrl = systemsGo != null ? systemsGo.GetComponent<RoomMoodController>() : null;
            AssertNonNullSerializedFields(
                report,
                "wired_room_mood_controller",
                "GameSystems/RoomMoodController",
                moodCtrl,
                "mainDirectionalLight", "deskLamp", "nightstandLamp",
                "skyBackdropRenderer", "skyMorningTexture", "skyGoldenTexture", "skyNightTexture",
                "sunbeamPivot", "dustMotes", "dustMotesRenderer");

            AssertNonEmptyObjectReferenceArray(
                report,
                "wired_room_mood_sunbeams",
                "GameSystems/RoomMoodController",
                moodCtrl,
                "sunbeamRenderers",
                minCount: 2);

            AssertNonNullSerializedFields(
                report,
                "wired_game_systems_hud",
                "GameSystems/DebugHudOverlay",
                systemsGo != null ? systemsGo.GetComponent<DebugHudOverlay>() : null,
                "roomMoodController", "swingController", "playerInteractor", "playerTransform");

            // 4. Practical Lamps serialized wiring
            LampSwitchInteractable[] lamps = UnityEngine.Object.FindObjectsByType<LampSwitchInteractable>(FindObjectsSortMode.None);
            for (int i = 0; i < lamps.Length; i++)
            {
                AssertNonNullSerializedFields(
                    report,
                    $"wired_lamp_{lamps[i].name}",
                    $"{lamps[i].name}/LampSwitchInteractable",
                    lamps[i],
                    "targetLight", "lightZoneOrigin", "litVisual", "unlitVisual",
                    "shadeRenderer", "shadeLitMaterial", "shadeUnlitMaterial");
            }
        }

        private static void AssertNonNullSerializedFields(
            BatchQaReport report,
            string assertionId,
            string targetLabel,
            UnityEngine.Object component,
            params string[] propertyNames)
        {
            if (component == null)
            {
                AddAssertion(
                    report,
                    assertionId,
                    targetLabel,
                    false,
                    $"Component present with non-null [{string.Join(", ", propertyNames)}]",
                    "Component is missing/null",
                    string.Empty);
                return;
            }

            SerializedObject so = new SerializedObject(component);
            List<string> missingProps = new List<string>();
            List<string> nullFields = new List<string>();

            for (int i = 0; i < propertyNames.Length; i++)
            {
                string propName = propertyNames[i];
                SerializedProperty prop = so.FindProperty(propName);
                if (prop == null)
                {
                    missingProps.Add(propName);
                }
                else if (prop.propertyType != SerializedPropertyType.ObjectReference || prop.objectReferenceValue == null)
                {
                    nullFields.Add(propName);
                }
            }

            bool ok = missingProps.Count == 0 && nullFields.Count == 0;
            string actual = ok
                ? $"All {propertyNames.Length} field(s) non-null"
                : $"missingProps=[{string.Join(", ", missingProps)}], nullFields=[{string.Join(", ", nullFields)}]";

            AddAssertion(
                report,
                assertionId,
                targetLabel,
                ok,
                $"Non-null serialized references: [{string.Join(", ", propertyNames)}]",
                actual,
                string.Empty);
        }

        private static void AssertNonEmptyObjectReferenceArray(
            BatchQaReport report,
            string assertionId,
            string targetLabel,
            UnityEngine.Object component,
            string arrayPropertyName,
            int minCount)
        {
            if (component == null)
            {
                AddAssertion(
                    report,
                    assertionId,
                    targetLabel,
                    false,
                    $"Array '{arrayPropertyName}' with >= {minCount} non-null elements",
                    "Component is missing/null",
                    string.Empty);
                return;
            }

            SerializedObject so = new SerializedObject(component);
            SerializedProperty arr = so.FindProperty(arrayPropertyName);
            if (arr == null || !arr.isArray)
            {
                AddAssertion(
                    report,
                    assertionId,
                    targetLabel,
                    false,
                    $"Array '{arrayPropertyName}' with >= {minCount} non-null elements",
                    arr == null ? "Property not found" : "Property is not an array",
                    string.Empty);
                return;
            }

            int nullCount = 0;
            for (int i = 0; i < arr.arraySize; i++)
            {
                SerializedProperty elem = arr.GetArrayElementAtIndex(i);
                if (elem.propertyType != SerializedPropertyType.ObjectReference || elem.objectReferenceValue == null)
                {
                    nullCount++;
                }
            }

            bool ok = arr.arraySize >= minCount && nullCount == 0;
            AddAssertion(
                report,
                assertionId,
                targetLabel,
                ok,
                $"Array '{arrayPropertyName}' size >= {minCount} with 0 null elements",
                $"size={arr.arraySize}, nullElements={nullCount}",
                string.Empty);
        }

        private static void AuditPlayerDollCrouchGrounding(Scene scene, BatchQaReport report)
        {
            GameObject playerGo = FindRootObjectByName(scene, "Player_Doll");
            DollProceduralAnimator animator = playerGo != null ? playerGo.GetComponent<DollProceduralAnimator>() : null;
            if (playerGo == null || animator == null)
            {
                AddAssertion(
                    report,
                    "doll_crouch_foot_grounding",
                    "CHAR_PlayerDoll",
                    false,
                    "Player_Doll with DollProceduralAnimator evaluated in full crouch with shoe soles Y >= -0.02",
                    "Player_Doll or DollProceduralAnimator missing",
                    string.Empty);
                return;
            }

            Transform lowerLegL = FindChildByNameRecursive(playerGo.transform, "LowerLeg_L");
            Transform lowerLegR = FindChildByNameRecursive(playerGo.transform, "LowerLeg_R");
            Transform pomPom = FindChildByNameRecursive(playerGo.transform, "BeaniePomPom");

            if (lowerLegL == null || lowerLegR == null)
            {
                AddAssertion(
                    report,
                    "doll_crouch_foot_grounding",
                    "CHAR_PlayerDoll",
                    false,
                    "LowerLeg_L and LowerLeg_R transforms present for crouch foot-grounding check",
                    $"lowerLegL={lowerLegL != null}, lowerLegR={lowerLegR != null}",
                    string.Empty);
                return;
            }

            float rootY = playerGo.transform.position.y;
            float worstMinY = float.PositiveInfinity;
            float fullCrouchLeftY = 0f;
            float fullCrouchRightY = 0f;
            float fullCrouchTopY = 0f;

            try
            {
                // 1. Evaluate static crouch states (standing, mid-crouch 50%, full crouch 100%)
                float[] staticCrouches = { 0.0f, 0.5f, 1.0f };
                for (int i = 0; i < staticCrouches.Length; i++)
                {
                    animator.ApplyStaticPoseForAudit(staticCrouches[i], 0f, 0f);
                    float leftMin = ComputeMeshMinYRelativeToFloor(lowerLegL, rootY);
                    float rightMin = ComputeMeshMinYRelativeToFloor(lowerLegR, rootY);
                    worstMinY = Mathf.Min(worstMinY, Mathf.Min(leftMin, rightMin));

                    if (i == staticCrouches.Length - 1)
                    {
                        fullCrouchLeftY = leftMin;
                        fullCrouchRightY = rightMin;
                        fullCrouchTopY = pomPom != null
                            ? ComputeMeshMaxYRelativeToFloor(pomPom, rootY)
                            : ComputeVisualBounds(playerGo).max.y - rootY;
                    }
                }

                // 2. Evaluate 4 crouch-walk stride phases to confirm sneaky walking never dips soles below Y = 0
                for (int p = 0; p < 4; p++)
                {
                    float phase = p * (Mathf.PI * 0.5f);
                    animator.ApplyStaticPoseForAudit(1.0f, phase, 1.0f);
                    float leftMin = ComputeMeshMinYRelativeToFloor(lowerLegL, rootY);
                    float rightMin = ComputeMeshMinYRelativeToFloor(lowerLegR, rootY);
                    worstMinY = Mathf.Min(worstMinY, Mathf.Min(leftMin, rightMin));
                }
            }
            finally
            {
                animator.ResetToRestPose();
            }

            bool noClipping = worstMinY >= -0.02f;
            bool flushStatic = fullCrouchLeftY >= -0.02f && fullCrouchLeftY <= 0.035f
                && fullCrouchRightY >= -0.02f && fullCrouchRightY <= 0.035f;
            bool fitsUnderBed = fullCrouchTopY > 0.5f && fullCrouchTopY <= 1.22f;

            AddAssertion(
                report,
                "doll_crouch_foot_grounding",
                "CHAR_PlayerDoll",
                noClipping && flushStatic && fitsUnderBed,
                "All crouch & crouch-walk shoe sole Y >= -0.02 (flush [-0.02..+0.035]) and crouched top Y <= 1.22u",
                $"fullCrouch(L={fullCrouchLeftY:F4}, R={fullCrouchRightY:F4}), worstMinY={worstMinY:F4}, crouchedTopY={fullCrouchTopY:F3}",
                string.Empty);
        }

        private static float ComputeMeshMinYRelativeToFloor(Transform node, float floorWorldY)
        {
            MeshFilter mf = node.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
            {
                Renderer r = node.GetComponent<Renderer>();
                return r != null ? (r.bounds.min.y - floorWorldY) : 0f;
            }

            Vector3[] verts = mf.sharedMesh.vertices;
            Matrix4x4 l2w = node.localToWorldMatrix;
            float minY = float.PositiveInfinity;
            for (int i = 0; i < verts.Length; i++)
            {
                float wy = l2w.MultiplyPoint3x4(verts[i]).y;
                if (wy < minY)
                {
                    minY = wy;
                }
            }

            return float.IsPositiveInfinity(minY) ? 0f : (minY - floorWorldY);
        }

        private static float ComputeMeshMaxYRelativeToFloor(Transform node, float floorWorldY)
        {
            MeshFilter mf = node.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
            {
                Renderer r = node.GetComponent<Renderer>();
                return r != null ? (r.bounds.max.y - floorWorldY) : 0f;
            }

            Vector3[] verts = mf.sharedMesh.vertices;
            Matrix4x4 l2w = node.localToWorldMatrix;
            float maxY = float.NegativeInfinity;
            for (int i = 0; i < verts.Length; i++)
            {
                float wy = l2w.MultiplyPoint3x4(verts[i]).y;
                if (wy > maxY)
                {
                    maxY = wy;
                }
            }

            return float.IsNegativeInfinity(maxY) ? 0f : (maxY - floorWorldY);
        }

        private static void VerifyPbrDetailNormalsAndMatteCalibration(BatchQaReport report)
        {
            Texture2D woodDetail = AssetDatabase.LoadAssetAtPath<Texture2D>(BedroomLookDevAssetGenerator.DetailWoodNormalAssetPath);
            Texture2D fabricDetail = AssetDatabase.LoadAssetAtPath<Texture2D>(BedroomLookDevAssetGenerator.DetailFabricNormalAssetPath);

            string[] requiredDetailMats =
            {
                BedroomLookDevAssetGenerator.BedroomMaterialsFolder + "/Mat_Floor_Wood.mat",
                BedroomLookDevAssetGenerator.BedroomMaterialsFolder + "/Mat_Wood_Warm.mat",
                BedroomLookDevAssetGenerator.BedroomMaterialsFolder + "/Mat_Fabric_Blanket.mat",
                BedroomLookDevAssetGenerator.BedroomMaterialsFolder + "/Mat_Fabric_Rug.mat",
                BedroomLookDevAssetGenerator.DollMaterialsFolder + "/Mat_Doll_ClothLinen.mat"
            };

            List<string> missingDetail = new List<string>();
            for (int i = 0; i < requiredDetailMats.Length; i++)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(requiredDetailMats[i]);
                if (mat == null
                    || !mat.IsKeywordEnabled("_DETAIL_MULX2")
                    || mat.GetTexture("_DetailNormalMap") == null)
                {
                    missingDetail.Add(Path.GetFileNameWithoutExtension(requiredDetailMats[i]));
                }
            }

            bool ok = woodDetail != null && fabricDetail != null && missingDetail.Count == 0;
            AddAssertion(
                report,
                "lookdev_pbr_detail_normals_wired",
                "LookDev",
                ok,
                "512x512 wood & fabric detail normals exist and are wired via _DETAIL_MULX2 on floor/wood/bedding/rug/doll",
                ok
                    ? $"WoodDetail={woodDetail.width}px, FabricDetail={fabricDetail.width}px, {requiredDetailMats.Length}/{requiredDetailMats.Length} materials wired"
                    : $"woodDetail={woodDetail != null}, fabricDetail={fabricDetail != null}, missing=[{string.Join(", ", missingDetail)}]",
                string.Empty);
        }

        private static void CaptureBedroomLookDevViews(
            Scene scene,
            RoomMoodController moodController,
            string reportsDir,
            BatchQaReport report)
        {
            GameObject playerGo = FindRootObjectByName(scene, "Player_Doll");
            DollProceduralAnimator animator = playerGo != null ? playerGo.GetComponent<DollProceduralAnimator>() : null;
            Vector3 dollPos = playerGo != null ? playerGo.transform.position : BedroomBlockoutSceneMenu.PlayerSpawnPosition;
            Vector3 dollForward = playerGo != null ? playerGo.transform.forward : Quaternion.Euler(0f, BedroomBlockoutSceneMenu.PlayerSpawnYawDegrees, 0f) * Vector3.forward;
            Vector3 dollRight = playerGo != null ? playerGo.transform.right : Quaternion.Euler(0f, BedroomBlockoutSceneMenu.PlayerSpawnYawDegrees, 0f) * Vector3.right;

            Vector3 dollCamPos = dollPos + dollForward * 2.10f + dollRight * 0.90f + Vector3.up * 1.02f;
            Vector3 dollLookTarget = dollPos + Vector3.up * 0.72f;

            // Sunlit open oak-floor staging spot for the low-angle crouched foot-grounding QA shot.
            Vector3 crouchFloorPos = new Vector3(5.2f, 0.0f, 8.2f);
            Quaternion crouchFloorRot = Quaternion.Euler(0f, -140f, 0f);
            Vector3 crouchFwd = crouchFloorRot * Vector3.forward;
            Vector3 crouchRight = crouchFloorRot * Vector3.right;
            Vector3 crouchCamPos = crouchFloorPos + crouchRight * 1.48f + crouchFwd * 0.96f + Vector3.up * 0.56f;
            Vector3 crouchLookTarget = crouchFloorPos + Vector3.up * 0.44f;

            var specs = new[]
            {
                (
                    name: "unity_Doll_Closeup",
                    mood: RoomMood.MorningSunbeam,
                    pos: dollCamPos,
                    target: dollLookTarget,
                    fov: 38f,
                    disableDof: true,
                    crouchFloorShowcase: false
                ),
                (
                    name: "unity_Doll_Crouch_Check",
                    mood: RoomMood.MorningSunbeam,
                    pos: crouchCamPos,
                    target: crouchLookTarget,
                    fov: 34f,
                    disableDof: true,
                    crouchFloorShowcase: true
                ),
                (
                    name: "unity_Floor_Material_Closeup",
                    mood: RoomMood.GoldenHourSunset,
                    pos: new Vector3(4.6f, 1.65f, 4.4f),
                    target: new Vector3(-1.4f, 2.20f, 0.0f),
                    fov: 44f,
                    disableDof: true,
                    crouchFloorShowcase: false
                ),
                (
                    name: "unity_Bedroom_Morning_Hero",
                    mood: RoomMood.MorningSunbeam,
                    pos: new Vector3(16.4f, 8.6f, -20.6f),
                    target: new Vector3(-6.2f, 5.8f, 9.6f),
                    fov: 56f,
                    disableDof: false,
                    crouchFloorShowcase: false
                ),
                (
                    name: "unity_Bedroom_Golden_Hero",
                    mood: RoomMood.GoldenHourSunset,
                    pos: new Vector3(16.4f, 8.6f, -20.6f),
                    target: new Vector3(-6.2f, 5.8f, 9.6f),
                    fov: 56f,
                    disableDof: false,
                    crouchFloorShowcase: false
                ),
                (
                    name: "unity_Bedroom_Night_Hero",
                    mood: RoomMood.CozyStarlightNight,
                    pos: new Vector3(16.4f, 8.6f, -20.6f),
                    target: new Vector3(-6.2f, 5.8f, 9.6f),
                    fov: 56f,
                    disableDof: false,
                    crouchFloorShowcase: false
                ),
                (
                    name: "unity_Bedroom_WindowView",
                    mood: RoomMood.MorningSunbeam,
                    pos: new Vector3(-1.4f, 8.8f, 8.4f),
                    target: new Vector3(-3.8f, 9.4f, 24.8f),
                    fov: 54f,
                    disableDof: false,
                    crouchFloorShowcase: false
                )
            };

            Volume globalVol = UnityEngine.Object.FindFirstObjectByType<Volume>();
            DepthOfField dofOverride = null;
            bool originalDofActive = true;
            if (globalVol != null && globalVol.sharedProfile != null && globalVol.sharedProfile.TryGet(out DepthOfField foundDof))
            {
                dofOverride = foundDof;
                originalDofActive = foundDof.active;
            }

            ParticleSystem dustPs = null;
            GameObject atmoRoot = FindRootObjectByName(scene, "Bedroom_Atmosphere");
            if (atmoRoot != null)
            {
                dustPs = atmoRoot.GetComponentInChildren<ParticleSystem>(includeInactive: true);
            }

            Vector3 savedPlayerPos = playerGo != null ? playerGo.transform.position : Vector3.zero;
            Quaternion savedPlayerRot = playerGo != null ? playerGo.transform.rotation : Quaternion.identity;

            try
            {
                for (int i = 0; i < specs.Length; i++)
                {
                    var spec = specs[i];
                    if (moodController != null)
                    {
                        moodController.ApplyMoodImmediate(spec.mood);
                    }

                    if (dustPs != null && !Application.isPlaying)
                    {
                        dustPs.Simulate(4.2f, withChildren: true, restart: true, fixedTimeStep: false);
                    }

                    if (dofOverride != null)
                    {
                        dofOverride.active = spec.disableDof ? false : originalDofActive;
                    }

                    if (spec.crouchFloorShowcase && playerGo != null && animator != null)
                    {
                        playerGo.transform.SetPositionAndRotation(crouchFloorPos, crouchFloorRot);
                        animator.ApplyStaticPoseForAudit(1.0f, 0f, 0f);
                        Physics.SyncTransforms();
                    }

                    string outPath = Path.Combine(reportsDir, $"{spec.name}.png");
                    bool ok = CaptureSceneCameraSnapshot(
                        scene,
                        spec.pos,
                        spec.target,
                        spec.fov,
                        SceneCaptureWidth,
                        SceneCaptureHeight,
                        outPath);

                    if (spec.crouchFloorShowcase && playerGo != null && animator != null)
                    {
                        animator.ResetToRestPose();
                        playerGo.transform.SetPositionAndRotation(savedPlayerPos, savedPlayerRot);
                        Physics.SyncTransforms();
                    }

                    report.sceneCaptures.Add(new SceneCaptureRecord
                    {
                        name = spec.name,
                        pngPath = ok ? outPath : string.Empty,
                        cameraPosition = spec.pos,
                        lookTarget = spec.target,
                        captured = ok
                    });

                    AddAssertion(
                        report,
                        $"scene_capture_{spec.name}",
                        "Captures",
                        ok && File.Exists(outPath),
                        $"PNG written to {spec.name}.png ({SceneCaptureWidth}x{SceneCaptureHeight} HDR + PostProcess + SMAA High)",
                        ok ? outPath : "Capture failed",
                        string.Empty);
                }
            }
            finally
            {
                if (playerGo != null && animator != null)
                {
                    animator.ResetToRestPose();
                    playerGo.transform.SetPositionAndRotation(savedPlayerPos, savedPlayerRot);
                    Physics.SyncTransforms();
                }

                if (dofOverride != null)
                {
                    dofOverride.active = originalDofActive;
                }

                if (moodController != null)
                {
                    moodController.ApplyMoodImmediate(RoomMood.MorningSunbeam);
                }
            }
        }

        private static bool CaptureSceneCameraSnapshot(
            Scene scene,
            Vector3 cameraPos,
            Vector3 lookTarget,
            float fovDeg,
            int width,
            int height,
            string outputPngPath)
        {
            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture previousActiveRt = RenderTexture.active;

            try
            {
                camGo = new GameObject("__QA_SceneCaptureCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                SceneManager.MoveGameObjectToScene(camGo, scene);
                camGo.transform.position = cameraPos;
                camGo.transform.LookAt(lookTarget, Vector3.up);

                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.cameraType = CameraType.Game;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.18f, 0.26f, 1f);
                cam.cullingMask = ~0;
                cam.fieldOfView = fovDeg;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 240f;
                cam.allowHDR = true;
                cam.allowMSAA = false;

                UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderShadows = true;
                    camData.renderPostProcessing = true;
                    camData.volumeLayerMask = ~0;
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                }

                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                cam.targetTexture = null;

                string outDir = Path.GetDirectoryName(outputPngPath);
                if (!string.IsNullOrEmpty(outDir))
                {
                    Directory.CreateDirectory(outDir);
                }

                File.WriteAllBytes(outputPngPath, tex.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PipelineSelfCheck] Scene capture failed for '{outputPngPath}': {ex}");
                return false;
            }
            finally
            {
                RenderTexture.active = previousActiveRt;

                if (tex != null)
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                if (camGo != null)
                {
                    UnityEngine.Object.DestroyImmediate(camGo);
                }
            }
        }

        // =========================================================================
        // Shared PreviewScene Audit & Capture Helpers
        // =========================================================================

        private static void InvokeBlenderFbxPrefabMenuBuildOrSync(
            IReadOnlyList<string> fbxAssetPaths,
            BatchQaReport report)
        {
            UnityEngine.Object[] previousSelection = Selection.objects;
            try
            {
                List<UnityEngine.Object> fbxObjects = new List<UnityEngine.Object>(fbxAssetPaths.Count);
                for (int i = 0; i < fbxAssetPaths.Count; i++)
                {
                    string normalized = BlenderPipelineRules.NormalizeAssetPath(fbxAssetPaths[i]);
                    UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(normalized);
                    if (mainAsset != null)
                    {
                        fbxObjects.Add(mainAsset);
                    }
                    else
                    {
                        Debug.LogError($"[PipelineSelfCheck] Could not load FBX asset at '{normalized}'.");
                    }
                }

                Selection.objects = fbxObjects.ToArray();
                bool validated = BlenderFbxPrefabMenu.ValidateBuildOrSyncSelectedFromTools();
                AddAssertion(
                    report,
                    "prefab_menu_selection_valid",
                    "Pipeline",
                    validated,
                    "BlenderFbxPrefabMenu validates selected FBX assets",
                    validated ? $"Validated {fbxObjects.Count} FBX asset(s)" : "Validation returned false",
                    string.Empty);

                if (validated)
                {
                    BlenderFbxPrefabMenu.BuildOrSyncSelectedFromTools();
                }
            }
            finally
            {
                Selection.objects = previousSelection;
            }
        }

        private static void AuditPrefabsInPreviewScene(
            IReadOnlyList<string> fbxAssetPaths,
            string screenshotOutputDirectory,
            bool runSmokeTestAssertions,
            int snapshotResolution,
            BatchQaReport report)
        {
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                for (int i = 0; i < fbxAssetPaths.Count; i++)
                {
                    string fbxPath = BlenderPipelineRules.NormalizeAssetPath(fbxAssetPaths[i]);
                    string prefabPath = BlenderPipelineRules.GetTargetPrefabPath(fbxPath);
                    string prefabName = Path.GetFileNameWithoutExtension(prefabPath);

                    GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefabAsset == null)
                    {
                        AddAssertion(
                            report,
                            $"prefab_exists_{prefabName}",
                            prefabName,
                            false,
                            $"Prefab Variant created at '{prefabPath}'",
                            "Missing prefab asset",
                            "Check Console for BlenderFbxPrefabMenu errors.");
                        continue;
                    }

                    PrefabAssetType assetType = PrefabUtility.GetPrefabAssetType(prefabAsset);
                    AddAssertion(
                        report,
                        $"prefab_is_variant_{prefabName}",
                        prefabName,
                        assetType == PrefabAssetType.Variant,
                        "PrefabAssetType.Variant",
                        assetType.ToString(),
                        prefabPath);

                    GameObject instance = null;
                    try
                    {
                        instance = PrefabUtility.InstantiatePrefab(prefabAsset, previewScene) as GameObject;
                        if (instance == null)
                        {
                            AddAssertion(
                                report,
                                $"prefab_instantiate_{prefabName}",
                                prefabName,
                                false,
                                "Prefab instantiates cleanly in PreviewScene",
                                "InstantiatePrefab returned null",
                                string.Empty);
                            continue;
                        }

                        instance.transform.position = Vector3.zero;
                        instance.transform.rotation = Quaternion.identity;
                        Physics.SyncTransforms();

                        PrefabAuditRecord record = BuildBasePrefabAuditRecord(fbxPath, prefabPath, prefabAsset, instance);
                        report.totalMissingScripts += record.missingScriptCount;

                        bool rotOk = Quaternion.Angle(instance.transform.localRotation, Quaternion.identity) <= 0.1f;
                        bool scaleOk = (instance.transform.localScale - Vector3.one).magnitude <= 0.005f;
                        AddAssertion(
                            report,
                            $"root_transform_{prefabName}",
                            prefabName,
                            rotOk && scaleOk,
                            "root rot (0,0,0), scale (1,1,1)",
                            $"rot={FormatVec(record.rootLocalEulerAngles)}, scale={FormatVec(record.rootLocalScale)}",
                            string.Empty);

                        if (runSmokeTestAssertions)
                        {
                            RunSmokeTestSpecificAssertions(prefabName, instance, record, screenshotOutputDirectory, snapshotResolution, previewScene, report);
                        }
                        else if (BlenderPipelineRules.DetectPrefix(prefabName) == BlenderAssetPrefix.Light)
                        {
                            EvaluateLampShadowBlockage(prefabName, instance, record, screenshotOutputDirectory, snapshotResolution, previewScene, report);
                        }

                        string snapshotPath = Path.Combine(screenshotOutputDirectory, $"unity_{prefabName}.png");
                        bool captured = CaptureInstanceInPreviewScene(
                            previewScene,
                            instance,
                            snapshotPath,
                            snapshotResolution,
                            shadowTestMode: false,
                            showGameplayMarkers: true);
                        record.snapshotPngPath = captured ? snapshotPath : string.Empty;

                        AddAssertion(
                            report,
                            $"snapshot_captured_{prefabName}",
                            prefabName,
                            captured && File.Exists(snapshotPath),
                            $"PNG written to unity_{prefabName}.png",
                            captured ? snapshotPath : "Capture failed",
                            string.Empty);

                        report.prefabs.Add(record);
                    }
                    finally
                    {
                        if (instance != null)
                        {
                            UnityEngine.Object.DestroyImmediate(instance);
                        }
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static PrefabAuditRecord BuildBasePrefabAuditRecord(
            string fbxPath,
            string prefabPath,
            GameObject prefabAsset,
            GameObject instance)
        {
            Bounds visualBounds = ComputeVisualBounds(instance);
            int missingScripts = CountMissingScriptsRecursive(instance);

            PrefabAuditRecord record = new PrefabAuditRecord
            {
                fbxAssetPath = fbxPath,
                prefabAssetPath = prefabPath,
                prefabName = instance.name,
                prefabAssetType = PrefabUtility.GetPrefabAssetType(prefabAsset).ToString(),
                rootLocalPosition = instance.transform.localPosition,
                rootLocalEulerAngles = instance.transform.localEulerAngles,
                rootLocalScale = instance.transform.localScale,
                boundsMin = visualBounds.min,
                boundsMax = visualBounds.max,
                boundsSize = visualBounds.size,
                missingScriptCount = missingScripts,
                staticFlags = GameObjectUtility.GetStaticEditorFlags(instance).ToString()
            };

            CollectHierarchySummary(instance.transform, 0, record.hierarchySummary);
            return record;
        }

        private static void RunSmokeTestSpecificAssertions(
            string prefabName,
            GameObject instance,
            PrefabAuditRecord record,
            string screenshotDir,
            int resolution,
            Scene previewScene,
            BatchQaReport report)
        {
            if (string.Equals(prefabName, "ENV_TestBed", StringComparison.OrdinalIgnoreCase))
            {
                VerifySmokeTestBed(instance, record, report);
            }
            else if (string.Equals(prefabName, "PROP_Noisy_TestCan", StringComparison.OrdinalIgnoreCase))
            {
                VerifyBedroomNoisyPropPrefab(prefabName, instance, report);
            }
            else if (string.Equals(prefabName, "LIGHT_TestLamp", StringComparison.OrdinalIgnoreCase))
            {
                EvaluateLampShadowBlockage(prefabName, instance, record, screenshotDir, resolution, previewScene, report);
            }
        }

        private static void VerifySmokeTestBed(GameObject bedRoot, PrefabAuditRecord record, BatchQaReport report)
        {
            Vector3 size = record.boundsSize;
            AddAssertion(
                report,
                "bed_bounds_dimensions",
                "ENV_TestBed",
                Mathf.Abs(size.x - 14f) <= 0.25f
                && Mathf.Abs(size.y - 5.2f) <= 0.25f
                && Mathf.Abs(size.z - 20f) <= 0.25f,
                "width ~14.0, height ~5.2, length ~20.0 (tol 0.25)",
                $"width={size.x:F3}, height={size.y:F3}, length={size.z:F3}",
                string.Empty);

            Collider[] bedColliders = bedRoot.GetComponentsInChildren<Collider>(includeInactive: false);
            float clearance = MeasureUnderBedClearance(bedColliders, record.boundsMin, record.boundsSize, out string clearanceDetail);
            AddAssertion(
                report,
                "bed_under_clearance",
                "ENV_TestBed",
                !float.IsNaN(clearance) && Mathf.Abs(clearance - 1.2f) <= 0.15f,
                "under-bed clearance ~1.20 (tol 0.15)",
                float.IsNaN(clearance) ? "No upward hit detected" : $"{clearance:F3}u",
                clearanceDetail);
        }

        private static void EvaluateLampShadowBlockage(
            string prefabName,
            GameObject lampRoot,
            PrefabAuditRecord record,
            string screenshotDir,
            int resolution,
            Scene previewScene,
            BatchQaReport report)
        {
            Light childLight = lampRoot.GetComponentInChildren<Light>(includeInactive: true);
            if (childLight == null)
            {
                return;
            }

            // Ensure lamp light and lit visuals (including backlit shade material) are active on this
            // temporary PreviewScene instance during dark-room shadow test capture.
            LampSwitchInteractable lampSwitch = lampRoot.GetComponent<LampSwitchInteractable>();
            bool prevLightEnabled = childLight.enabled;
            if (lampSwitch != null)
            {
                lampSwitch.SetLit(true);
            }
            else
            {
                childLight.enabled = true;
            }

            Renderer[] renderers = lampRoot.GetComponentsInChildren<Renderer>(includeInactive: false);
            bool anyCastsShadows = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].enabled && renderers[i].shadowCastingMode != ShadowCastingMode.Off)
                {
                    anyCastsShadows = true;
                    break;
                }
            }

            Collider[] lampColliders = lampRoot.GetComponentsInChildren<Collider>(includeInactive: false);
            Vector3 lightPos = childLight.transform.position;

            float horizBlocked = SampleLampOcclusionPercent(lightPos, lampColliders, elevationDeg: 0f, sampleCount: 16);
            float upBlocked = SampleLampOcclusionPercent(lightPos, lampColliders, elevationDeg: 30f, sampleCount: 8);
            float downBlocked = SampleLampOcclusionPercent(lightPos, lampColliders, elevationDeg: -35f, sampleCount: 8);

            bool shadowsEnabled = childLight.shadows != LightShadows.None;
            bool blocksOwnShadow = childLight.type == LightType.Point
                && shadowsEnabled
                && anyCastsShadows
                && horizBlocked >= 50f;

            string shadowPngPath = Path.Combine(screenshotDir, $"unity_{prefabName}_ShadowTest.png");
            bool capturedShadowTest = CaptureInstanceInPreviewScene(
                previewScene,
                lampRoot,
                shadowPngPath,
                resolution,
                shadowTestMode: true,
                showGameplayMarkers: false);

            childLight.enabled = prevLightEnabled;

            string summary = blocksOwnShadow
                ? $"BLOCKED: Point Light at {FormatVec(lightPos)} casts {childLight.shadows} shadows inside shadow-casting lamp geometry " +
                  $"(horizontal={horizBlocked:F0}%, upward={upBlocked:F0}%, downward={downBlocked:F0}% blocked)."
                : $"Clear (shadows={childLight.shadows}, castsShadows={anyCastsShadows}, " +
                  $"horizontal={horizBlocked:F0}%, upward={upBlocked:F0}%, downward={downBlocked:F0}%).";

            record.lampShadowDiagnostics = new LampShadowDiagnostics
            {
                evaluated = true,
                lightName = childLight.name,
                lightLocalPosition = lampRoot.transform.InverseTransformPoint(lightPos),
                lightWorldPosition = lightPos,
                lightType = childLight.type.ToString(),
                bakeType = childLight.lightmapBakeType.ToString(),
                shadowMode = childLight.shadows.ToString(),
                anyLampRendererCastsShadows = anyCastsShadows,
                horizontalBlockedPercent = horizBlocked,
                upwardBlockedPercent = upBlocked,
                downwardBlockedPercent = downBlocked,
                blocksOwnPointLightShadow = blocksOwnShadow,
                shadowTestPngPath = capturedShadowTest ? shadowPngPath : string.Empty,
                summary = summary
            };

            AddAssertion(
                report,
                $"lamp_shade_shadow_blockage_{prefabName}",
                prefabName,
                !blocksOwnShadow,
                "Lamp shade does not block its own Point Light shadows (horizontal blockage < 50%)",
                $"horizontalBlocked={horizBlocked:F0}%, upwardBlocked={upBlocked:F0}%, downwardBlocked={downBlocked:F0}%, lightShadows={childLight.shadows}",
                summary);

            AddAssertion(
                report,
                $"lamp_shadow_test_png_{prefabName}",
                prefabName,
                capturedShadowTest && File.Exists(shadowPngPath),
                $"PNG written to unity_{prefabName}_ShadowTest.png",
                capturedShadowTest ? shadowPngPath : "Capture failed",
                string.Empty);
        }

        private static float SampleLampOcclusionPercent(
            Vector3 lightPos,
            Collider[] lampColliders,
            float elevationDeg,
            int sampleCount)
        {
            if (lampColliders == null || lampColliders.Length == 0 || sampleCount <= 0)
            {
                return 0f;
            }

            int blocked = 0;
            float elevRad = elevationDeg * Mathf.Deg2Rad;
            float cosElev = Mathf.Cos(elevRad);
            float sinElev = Mathf.Sin(elevRad);
            const float probeDist = 2.5f;

            for (int i = 0; i < sampleCount; i++)
            {
                float angle = (Mathf.PI * 2f * i) / sampleCount;
                Vector3 dir = new Vector3(Mathf.Cos(angle) * cosElev, sinElev, Mathf.Sin(angle) * cosElev).normalized;

                bool hitAny = false;
                for (int c = 0; c < lampColliders.Length; c++)
                {
                    Collider col = lampColliders[c];
                    if (col == null || !col.enabled)
                    {
                        continue;
                    }

                    Renderer r = col.GetComponent<Renderer>();
                    if (r != null && r.shadowCastingMode == ShadowCastingMode.Off)
                    {
                        continue;
                    }

                    Ray outwardRay = new Ray(lightPos + dir * 0.01f, dir);
                    Ray inwardRay = new Ray(lightPos + dir * probeDist, -dir);
                    if (col.Raycast(outwardRay, out RaycastHit outHit, probeDist) && outHit.distance < probeDist - 0.05f)
                    {
                        hitAny = true;
                        break;
                    }

                    if (col.Raycast(inwardRay, out RaycastHit inHit, probeDist - 0.02f) && inHit.distance < probeDist - 0.05f)
                    {
                        hitAny = true;
                        break;
                    }
                }

                if (hitAny)
                {
                    blocked++;
                }
            }

            return (100f * blocked) / sampleCount;
        }

        private static float MeasureUnderBedClearance(
            Collider[] colliders,
            Vector3 boundsMin,
            Vector3 boundsSize,
            out string detail)
        {
            if (colliders == null || colliders.Length == 0)
            {
                detail = "No colliders found.";
                return float.NaN;
            }

            float centerX = boundsMin.x + boundsSize.x * 0.5f;
            float centerZ = boundsMin.z + boundsSize.z * 0.5f;
            Vector2[] sampleOffsets =
            {
                new Vector2(0f, 0f),
                new Vector2(-2f, -3f),
                new Vector2(2f, -3f),
                new Vector2(-2f, 3f),
                new Vector2(2f, 3f)
            };

            List<float> hits = new List<float>(sampleOffsets.Length);
            float rayStartY = boundsMin.y + 0.05f;
            float maxDist = Mathf.Max(boundsSize.y + 1f, 10f);

            for (int s = 0; s < sampleOffsets.Length; s++)
            {
                Vector3 origin = new Vector3(centerX + sampleOffsets[s].x, rayStartY, centerZ + sampleOffsets[s].y);
                Ray upRay = new Ray(origin, Vector3.up);
                float nearestY = float.PositiveInfinity;

                for (int c = 0; c < colliders.Length; c++)
                {
                    if (colliders[c] != null && colliders[c].enabled && colliders[c].Raycast(upRay, out RaycastHit hit, maxDist))
                    {
                        if (hit.point.y < nearestY)
                        {
                            nearestY = hit.point.y;
                        }
                    }
                }

                if (!float.IsPositiveInfinity(nearestY))
                {
                    hits.Add(nearestY - boundsMin.y);
                }
            }

            if (hits.Count == 0)
            {
                detail = "Upward raycasts missed all colliders.";
                return float.NaN;
            }

            float sum = 0f;
            for (int i = 0; i < hits.Count; i++)
            {
                sum += hits[i];
            }

            float avg = sum / hits.Count;
            detail = $"{hits.Count}/{sampleOffsets.Length} central upward raycasts hit underside (avg={avg:F3}).";
            return avg;
        }

        private static bool CaptureInstanceInPreviewScene(
            Scene previewScene,
            GameObject targetInstance,
            string outputPngPath,
            int resolution,
            bool shadowTestMode,
            bool showGameplayMarkers)
        {
            List<GameObject> tempGos = new List<GameObject>(8);
            List<Material> tempMats = new List<Material>(4);
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture previousActiveRt = RenderTexture.active;

            try
            {
                Bounds bounds = ComputeVisualBounds(targetInstance, includeGameplayMarkers: showGameplayMarkers);
                float maxDim = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.5f);
                float diag = Mathf.Max(bounds.size.magnitude, 0.5f);

                Material floorMat = CreateTempUrpLitMaterial(
                    shadowTestMode ? new Color(0.32f, 0.30f, 0.28f, 1f) : new Color(0.22f, 0.24f, 0.28f, 1f),
                    smoothness: shadowTestMode ? 0.12f : 0.2f);
                tempMats.Add(floorMat);

                float floorSize = shadowTestMode ? Mathf.Max(16f, maxDim * 5f) : Mathf.Max(4f, maxDim * 2.4f);
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "__QA_PreviewFloor";
                UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
                SceneManager.MoveGameObjectToScene(floor, previewScene);
                floor.transform.position = new Vector3(bounds.center.x, -0.05f, bounds.center.z);
                floor.transform.localScale = new Vector3(floorSize, 0.1f, floorSize);
                floor.GetComponent<Renderer>().sharedMaterial = floorMat;
                tempGos.Add(floor);

                if (shadowTestMode)
                {
                    Material wallMat = CreateTempUrpLitMaterial(new Color(0.38f, 0.38f, 0.42f, 1f), smoothness: 0.08f);
                    tempMats.Add(wallMat);

                    float wallDist = Mathf.Max(3.4f, maxDim * 1.25f);
                    float wallH = Mathf.Max(7.0f, maxDim * 2.2f);
                    float wallW = wallDist * 2.6f;

                    GameObject backWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    backWall.name = "__QA_ShadowWall_Back";
                    UnityEngine.Object.DestroyImmediate(backWall.GetComponent<Collider>());
                    SceneManager.MoveGameObjectToScene(backWall, previewScene);
                    backWall.transform.position = new Vector3(bounds.center.x, wallH * 0.5f, bounds.center.z + wallDist);
                    backWall.transform.localScale = new Vector3(wallW, wallH, 0.1f);
                    backWall.GetComponent<Renderer>().sharedMaterial = wallMat;
                    tempGos.Add(backWall);

                    GameObject sideWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sideWall.name = "__QA_ShadowWall_Side";
                    UnityEngine.Object.DestroyImmediate(sideWall.GetComponent<Collider>());
                    SceneManager.MoveGameObjectToScene(sideWall, previewScene);
                    sideWall.transform.position = new Vector3(bounds.center.x - wallDist, wallH * 0.5f, bounds.center.z);
                    sideWall.transform.localScale = new Vector3(0.1f, wallH, wallW);
                    sideWall.GetComponent<Renderer>().sharedMaterial = wallMat;
                    tempGos.Add(sideWall);
                }
                else
                {
                    tempGos.Add(CreatePreviewDirectionalLight(
                        previewScene, "__QA_KeyLight", Quaternion.Euler(42f, -35f, 0f),
                        new Color(1.0f, 0.97f, 0.92f), 1.55f, LightShadows.Soft));
                    tempGos.Add(CreatePreviewDirectionalLight(
                        previewScene, "__QA_FillLight", Quaternion.Euler(22f, 135f, 0f),
                        new Color(0.72f, 0.82f, 0.96f), 0.65f, LightShadows.None));
                    tempGos.Add(CreatePreviewDirectionalLight(
                        previewScene, "__QA_RimLight", Quaternion.Euler(15f, -150f, 0f),
                        new Color(0.95f, 0.92f, 0.85f), 0.45f, LightShadows.None));
                }

                if (showGameplayMarkers && !shadowTestMode)
                {
                    Material anchorMat = CreateTempUrpUnlitMaterial(new Color(0.15f, 0.95f, 0.95f, 1f));
                    Material lightMarkerMat = CreateTempUrpUnlitMaterial(new Color(1.0f, 0.86f, 0.22f, 1f));
                    tempMats.Add(anchorMat);
                    tempMats.Add(lightMarkerMat);

                    float markerDia = Mathf.Clamp(diag * 0.045f, 0.14f, 0.75f);
                    GrappleAnchor[] anchors = targetInstance.GetComponentsInChildren<GrappleAnchor>(includeInactive: true);
                    for (int a = 0; a < anchors.Length; a++)
                    {
                        tempGos.Add(CreateMarkerSphere(previewScene, $"__QA_AnchorMarker_{a}", anchors[a].AttachPosition, markerDia, anchorMat));
                    }

                    Light[] lights = targetInstance.GetComponentsInChildren<Light>(includeInactive: true);
                    for (int l = 0; l < lights.Length; l++)
                    {
                        tempGos.Add(CreateMarkerSphere(previewScene, $"__QA_LightMarker_{l}", lights[l].transform.position, markerDia * 0.65f, lightMarkerMat));
                    }
                }

                GameObject camGo = new GameObject("__QA_PreviewCamera");
                SceneManager.MoveGameObjectToScene(camGo, previewScene);
                tempGos.Add(camGo);

                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = previewScene;
                cam.cameraType = CameraType.Game;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = shadowTestMode
                    ? new Color(0.03f, 0.04f, 0.07f, 1f)
                    : new Color(0.13f, 0.15f, 0.19f, 1f);
                cam.cullingMask = ~0;
                cam.fieldOfView = shadowTestMode ? 44f : 36f;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderShadows = true;
                    camData.renderPostProcessing = false;
                    camData.volumeLayerMask = 0;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }

                Bounds frameBounds = shadowTestMode
                    ? new Bounds(new Vector3(bounds.center.x, bounds.size.y * 0.55f, bounds.center.z), bounds.size * 2.2f)
                    : bounds;

                Vector3 viewDir = shadowTestMode
                    ? new Vector3(0.85f, 0.58f, -1.0f).normalized
                    : new Vector3(0.82f, 0.56f, -1.0f).normalized;

                float dist = ComputeCameraDistanceToFitBounds(frameBounds, viewDir, cam.fieldOfView, margin: 1.24f);
                cam.transform.position = frameBounds.center + viewDir * dist;
                cam.transform.LookAt(frameBounds.center, Vector3.up);
                cam.nearClipPlane = Mathf.Max(0.02f, dist * 0.01f);
                cam.farClipPlane = Mathf.Max(200f, dist * 12f);

                rt = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, mipChain: false, linear: false);
                tex.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                tex.Apply();
                cam.targetTexture = null;

                string outDir = Path.GetDirectoryName(outputPngPath);
                if (!string.IsNullOrEmpty(outDir))
                {
                    Directory.CreateDirectory(outDir);
                }

                File.WriteAllBytes(outputPngPath, tex.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PipelineSelfCheck] Snapshot capture failed for '{outputPngPath}': {ex}");
                return false;
            }
            finally
            {
                RenderTexture.active = previousActiveRt;

                if (tex != null)
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                for (int i = 0; i < tempGos.Count; i++)
                {
                    if (tempGos[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(tempGos[i]);
                    }
                }

                for (int i = 0; i < tempMats.Count; i++)
                {
                    if (tempMats[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(tempMats[i]);
                    }
                }
            }
        }

        private static GameObject CreatePreviewDirectionalLight(
            Scene previewScene,
            string name,
            Quaternion rotation,
            Color color,
            float intensity,
            LightShadows shadows)
        {
            GameObject go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, previewScene);
            go.transform.rotation = rotation;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            light.shadowStrength = 0.72f;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return go;
        }

        private static GameObject CreateMarkerSphere(
            Scene previewScene,
            string name,
            Vector3 worldPos,
            float diameter,
            Material material)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            SceneManager.MoveGameObjectToScene(sphere, previewScene);
            sphere.transform.position = worldPos;
            sphere.transform.localScale = Vector3.one * diameter;
            Renderer r = sphere.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return sphere;
        }

        private static Material CreateTempUrpLitMaterial(Color baseColor, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            return mat;
        }

        private static Material CreateTempUrpUnlitMaterial(Color baseColor)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }

            return mat;
        }

        private static float ComputeCameraDistanceToFitBounds(Bounds bounds, Vector3 viewDir, float verticalFovDeg, float margin)
        {
            Vector3 fwd = (-viewDir).normalized;
            Vector3 right = Vector3.Cross(fwd, Vector3.up);
            if (right.sqrMagnitude < 1e-6f)
            {
                right = Vector3.right;
            }
            else
            {
                right.Normalize();
            }

            Vector3 up = Vector3.Cross(right, fwd).normalized;
            float tanHalf = Mathf.Tan(verticalFovDeg * 0.5f * Mathf.Deg2Rad);

            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            float required = 0.8f;

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iy = -1; iy <= 1; iy += 2)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        Vector3 corner = c + new Vector3(e.x * ix, e.y * iy, e.z * iz);
                        Vector3 rel = corner - c;
                        float projX = Mathf.Abs(Vector3.Dot(rel, right));
                        float projY = Mathf.Abs(Vector3.Dot(rel, up));
                        float alongView = Vector3.Dot(rel, viewDir);
                        float reqX = alongView + (projX * margin) / tanHalf;
                        float reqY = alongView + (projY * margin) / tanHalf;
                        required = Mathf.Max(required, reqX, reqY);
                    }
                }
            }

            return required;
        }

        private static Bounds ComputeVisualBounds(GameObject root, bool includeGameplayMarkers = false)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(includeInactive: false);
            bool hasBounds = false;
            Bounds total = new Bounds(root.transform.position, Vector3.zero);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || BlenderPipelineRules.IsColliderProxyName(r.name))
                {
                    continue;
                }

                if (!hasBounds)
                {
                    total = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    total.Encapsulate(r.bounds);
                }
            }

            if (includeGameplayMarkers)
            {
                GrappleAnchor[] anchors = root.GetComponentsInChildren<GrappleAnchor>(includeInactive: true);
                for (int a = 0; a < anchors.Length; a++)
                {
                    Vector3 p = anchors[a].AttachPosition;
                    if (!hasBounds)
                    {
                        total = new Bounds(p, Vector3.one * 0.5f);
                        hasBounds = true;
                    }
                    else
                    {
                        total.Encapsulate(p + Vector3.one * 0.35f);
                        total.Encapsulate(p - Vector3.one * 0.35f);
                    }
                }
            }

            return hasBounds ? total : new Bounds(root.transform.position, Vector3.one);
        }

        private static int CountMissingScriptsRecursive(GameObject root)
        {
            int count = 0;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < transforms.Length; i++)
            {
                count += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transforms[i].gameObject);
            }

            return count;
        }

        private static void CollectHierarchySummary(Transform node, int depth, List<string> lines)
        {
            string indent = new string(' ', depth * 2);
            Component[] comps = node.GetComponents<Component>();
            List<string> compNames = new List<string>(comps.Length);
            for (int i = 0; i < comps.Length; i++)
            {
                compNames.Add(comps[i] != null ? comps[i].GetType().Name : "<MISSING>");
            }

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(node.gameObject);
            lines.Add(
                $"{indent}{node.name} | localPos={FormatVec(node.localPosition)} | localRot={FormatVec(node.localEulerAngles)} | " +
                $"localScale={FormatVec(node.localScale)} | static={(int)flags} | [{string.Join(", ", compNames)}]");

            for (int i = 0; i < node.childCount; i++)
            {
                CollectHierarchySummary(node.GetChild(i), depth + 1, lines);
            }
        }

        private static GameObject FindRootObjectByName(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(roots[i].name, rootName, StringComparison.Ordinal))
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static Transform FindChildByNameRecursive(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] all = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static bool ReadSerializedBool(UnityEngine.Object target, string propertyName, bool fallback)
        {
            if (target == null)
            {
                return fallback;
            }

            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            return prop != null ? prop.boolValue : fallback;
        }

        public static List<string> FindFbxAssetsInFolder(string assetFolder)
        {
            List<string> results = new List<string>();
            if (!AssetDatabase.IsValidFolder(assetFolder))
            {
                return results;
            }

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { assetFolder });
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = BlenderPipelineRules.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (BlenderPipelineRules.IsManagedModelFbxPath(path) && seen.Add(path))
                {
                    results.Add(path);
                }
            }

            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        private static void AddAssertion(
            BatchQaReport report,
            string id,
            string target,
            bool passed,
            string expected,
            string actual,
            string notes,
            bool warningOnly = false)
        {
            string severity = passed ? "Pass" : (warningOnly ? "Warning" : "Fail");
            report.assertions.Add(new AssertionRecord
            {
                id = id,
                target = target,
                passed = passed,
                severity = severity,
                expected = expected,
                actual = actual,
                notes = notes ?? string.Empty
            });
        }

        private static void FinalizeReportCounts(BatchQaReport report)
        {
            int passed = 0;
            int failed = 0;
            int warnings = 0;

            for (int i = 0; i < report.assertions.Count; i++)
            {
                AssertionRecord a = report.assertions[i];
                if (a.passed)
                {
                    passed++;
                }
                else if (string.Equals(a.severity, "Warning", StringComparison.OrdinalIgnoreCase))
                {
                    warnings++;
                }
                else
                {
                    failed++;
                }
            }

            report.totalAssertions = report.assertions.Count;
            report.passedAssertions = passed;
            report.failedAssertions = failed;
            report.warningAssertions = warnings;
            report.overallPassed = failed == 0 && report.consoleErrors.Count == 0 && report.totalMissingScripts == 0;
        }

        private static void LogFinalReportSummary(string label, BatchQaReport report, string reportPath)
        {
            string summaryMsg =
                $"[PipelineSelfCheck] Completed {label}: " +
                $"{(report.overallPassed ? "PASS" : "FAIL")} " +
                $"({report.passedAssertions}/{report.totalAssertions} passed, " +
                $"{report.failedAssertions} failed, {report.warningAssertions} warnings, " +
                $"{report.consoleErrors.Count} console errors, {report.consoleWarnings.Count} console warnings). " +
                $"Report: '{reportPath}'.";

            if (report.overallPassed)
            {
                Debug.Log(summaryMsg);
            }
            else
            {
                Debug.LogWarning(summaryMsg);
            }
        }

        private static string GetProjectRootPath()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        private static string FormatVec(Vector3 v)
        {
            return $"({v.x:F3}, {v.y:F3}, {v.z:F3})";
        }
    }
}
