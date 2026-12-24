using System;
using System.Collections.Generic;
using System.IO;
using BedroomDoll.Interactions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;

namespace BedroomDoll.Editor
{
    public enum BlenderAssetPrefix
    {
        None = 0,
        Environment,
        GrappleAnchor,
        NoisyProp,
        Light,
        Item,
        Character
    }

    /// <summary>
    /// Shared path guards, naming prefix rules, import presets, and non-destructive
    /// hierarchy setup helpers for the Bedroom Doll Blender-to-Unity FBX pipeline.
    /// </summary>
    public static class BlenderPipelineRules
    {
        public const string ManagedModelsRoot = "Assets/_Project/Art/Models";
        public const string ManagedModelsRootWithSlash = ManagedModelsRoot + "/";
        public const string PrefabsRoot = "Assets/_Project/Prefabs";

        public const string EnvironmentPrefix = "ENV_";
        public const string GrappleAnchorPrefix = "ANCHOR_Grapple_";
        public const string NoisyPropPrefix = "PROP_Noisy_";
        public const string LightPrefix = "LIGHT_";
        public const string ItemPrefix = "ITEM_";
        public const string CharacterPrefix = "CHAR_";

        public const string ColliderProxyColPrefix = "COL_";
        public const string ColliderProxyUcxPrefix = "UCX_";

        private const string ItemTagName = "Item";
        private const string DefaultPointLightChildName = "Lamp_PointLight";

        // 10x scale warm cozy night-lamp defaults (soft enough to avoid blowing out lamp bases).
        private const float DefaultLampRange = 8f;
        private const float DefaultLampIntensity = 20f;
        private static readonly Color DefaultLampColor = new Color(1f, 0.84f, 0.56f);

        // Convex hull safety thresholds for PROP_Noisy_ meshes.
        private const int MinConvexVertexCount = 4;
        private const int MinConvexTriangleCount = 4;
        private const int PhysXConvexTriangleSoftLimit = 255;
        private const float MinConvexAxisThickness = 0.005f;
        private const float MinConvexBoundsVolume = 1e-5f;
        private const float MinFallbackBoxAxis = 0.05f;

        // Unity 6 non-obsolete static flags for ENV_ architecture/furniture.
        // NavigationStatic and OffMeshLinkGeneration are obsolete in AI Navigation 2.x;
        // NavMeshSurface bakes walkable surfaces directly from PhysicsColliders.
        public const StaticEditorFlags EnvironmentStaticFlags =
            StaticEditorFlags.ContributeGI
            | StaticEditorFlags.OccluderStatic
            | StaticEditorFlags.OccludeeStatic
            | StaticEditorFlags.BatchingStatic
            | StaticEditorFlags.ReflectionProbeStatic;

        public sealed class HierarchySetupReport
        {
            public int EnvironmentNodesConfigured;
            public int ColliderProxiesConfigured;
            public int GrappleAnchorsConfigured;
            public int NoisyPropsConfigured;
            public int LightsConfigured;
            public int ItemsConfigured;
            public int CharactersConfigured;
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Notes = new List<string>();
        }

        public static string NormalizeAssetPath(string assetPath)
        {
            return string.IsNullOrEmpty(assetPath) ? string.Empty : assetPath.Replace('\\', '/');
        }

        public static bool IsManagedModelFbxPath(string assetPath)
        {
            string normalized = NormalizeAssetPath(assetPath);
            return normalized.StartsWith(ManagedModelsRootWithSlash, StringComparison.OrdinalIgnoreCase)
                && normalized.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsInsideManagedModelsFolder(string assetPath)
        {
            string normalized = NormalizeAssetPath(assetPath);
            return string.Equals(normalized, ManagedModelsRoot, StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith(ManagedModelsRootWithSlash, StringComparison.OrdinalIgnoreCase);
        }

        public static BlenderAssetPrefix DetectPrefix(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return BlenderAssetPrefix.None;
            }

            if (objectName.StartsWith(EnvironmentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.Environment;
            }

            if (objectName.StartsWith(GrappleAnchorPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.GrappleAnchor;
            }

            if (objectName.StartsWith(NoisyPropPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.NoisyProp;
            }

            if (objectName.StartsWith(LightPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.Light;
            }

            if (objectName.StartsWith(ItemPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.Item;
            }

            if (objectName.StartsWith(CharacterPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BlenderAssetPrefix.Character;
            }

            return BlenderAssetPrefix.None;
        }

        public static bool IsColliderProxyName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            return objectName.StartsWith(ColliderProxyColPrefix, StringComparison.OrdinalIgnoreCase)
                || objectName.StartsWith(ColliderProxyUcxPrefix, StringComparison.OrdinalIgnoreCase);
        }

        public static string GetTargetPrefabPath(string fbxAssetPath)
        {
            string normalized = NormalizeAssetPath(fbxAssetPath);
            string fileName = Path.GetFileNameWithoutExtension(normalized);
            BlenderAssetPrefix prefix = DetectPrefix(fileName);

            string folder;
            switch (prefix)
            {
                case BlenderAssetPrefix.Environment:
                    folder = PrefabsRoot + "/Environment";
                    break;
                case BlenderAssetPrefix.NoisyProp:
                    folder = PrefabsRoot + "/Props";
                    break;
                case BlenderAssetPrefix.Light:
                    folder = PrefabsRoot + "/Lights";
                    break;
                case BlenderAssetPrefix.GrappleAnchor:
                    folder = PrefabsRoot + "/Anchors";
                    break;
                case BlenderAssetPrefix.Item:
                    folder = PrefabsRoot + "/Items";
                    break;
                case BlenderAssetPrefix.Character:
                    folder = PrefabsRoot + "/Characters";
                    break;
                default:
                {
                    // Unrecognized prefix: mirror relative subfolder beneath Prefabs/Misc/.
                    string relativeDir = string.Empty;
                    if (normalized.StartsWith(ManagedModelsRootWithSlash, StringComparison.OrdinalIgnoreCase))
                    {
                        string relativePath = normalized.Substring(ManagedModelsRootWithSlash.Length);
                        relativeDir = NormalizeAssetPath(Path.GetDirectoryName(relativePath));
                    }

                    folder = string.IsNullOrEmpty(relativeDir)
                        ? PrefabsRoot + "/Misc"
                        : $"{PrefabsRoot}/Misc/{relativeDir}";
                    break;
                }
            }

            return $"{folder}/{fileName}.prefab";
        }

        /// <summary>
        /// Applies safe Bedroom Doll 10x-scale import defaults to a ModelImporter under Assets/_Project/Art/Models/.
        /// </summary>
        public static void ApplyModelImportDefaults(ModelImporter importer, string assetPath)
        {
            if (importer == null || !IsManagedModelFbxPath(assetPath))
            {
                return;
            }

            // 10x scale authored directly in Blender with Apply Transform ON.
            importer.globalScale = 1.0f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;

            string fileName = Path.GetFileNameWithoutExtension(NormalizeAssetPath(assetPath));
            BlenderAssetPrefix prefix = DetectPrefix(fileName);

            switch (prefix)
            {
                case BlenderAssetPrefix.Environment:
                    importer.generateSecondaryUV = true;
                    importer.importAnimation = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    break;

                case BlenderAssetPrefix.GrappleAnchor:
                case BlenderAssetPrefix.NoisyProp:
                case BlenderAssetPrefix.Light:
                case BlenderAssetPrefix.Item:
                case BlenderAssetPrefix.Character:
                    importer.generateSecondaryUV = false;
                    importer.importAnimation = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    break;

                case BlenderAssetPrefix.None:
                    // Leave animation/rigging and secondary UV defaults untouched for unrecognized
                    // assets (such as future rigged characters or mixed assemblies).
                    break;
            }
        }

        /// <summary>
        /// Traverses a prefab hierarchy and applies prefix rules cleanly without bleeding
        /// parent ENV_ static flags or MeshColliders into differently prefixed child subtrees.
        /// </summary>
        public static HierarchySetupReport ApplyRulesToHierarchy(GameObject prefabRoot, bool isNewPrefab)
        {
            HierarchySetupReport report = new HierarchySetupReport();
            if (prefabRoot == null)
            {
                return report;
            }

            ProcessSubtree(prefabRoot.transform, isNewPrefab, report);
            return report;
        }

        public static void EnsureAssetFolder(string folderPath)
        {
            string normalized = NormalizeAssetPath(folderPath).TrimEnd('/');
            if (string.IsNullOrEmpty(normalized) || AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        public static bool HasProjectTag(string tagName)
        {
            if (string.IsNullOrEmpty(tagName))
            {
                return false;
            }

            string[] tags = InternalEditorUtility.tags;
            for (int i = 0; i < tags.Length; i++)
            {
                if (string.Equals(tags[i], tagName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ProcessSubtree(Transform node, bool isNewPrefab, HierarchySetupReport report)
        {
            if (node == null)
            {
                return;
            }

            if (IsColliderProxyName(node.name))
            {
                ConfigureColliderProxy(node.gameObject, convex: false, report);
                return;
            }

            BlenderAssetPrefix prefix = DetectPrefix(node.name);
            if (prefix == BlenderAssetPrefix.None)
            {
                for (int i = 0; i < node.childCount; i++)
                {
                    ProcessSubtree(node.GetChild(i), isNewPrefab, report);
                }

                return;
            }

            List<GameObject> ownedNodes = new List<GameObject>(8);
            List<Transform> nestedPrefixRoots = new List<Transform>(4);
            CollectOwnedSubtree(node, ownedNodes, nestedPrefixRoots);

            switch (prefix)
            {
                case BlenderAssetPrefix.Environment:
                    ConfigureEnvironmentSubtree(node, ownedNodes, report);
                    break;
                case BlenderAssetPrefix.GrappleAnchor:
                    ConfigureGrappleAnchorSubtree(node, ownedNodes, isNewPrefab, report);
                    break;
                case BlenderAssetPrefix.NoisyProp:
                    ConfigureNoisyPropSubtree(node, ownedNodes, report);
                    break;
                case BlenderAssetPrefix.Light:
                    ConfigureLightSubtree(node, ownedNodes, isNewPrefab, report);
                    break;
                case BlenderAssetPrefix.Item:
                    ConfigureItemSubtree(node, ownedNodes, isNewPrefab, report);
                    break;
                case BlenderAssetPrefix.Character:
                    ConfigureCharacterSubtree(node, ownedNodes, report);
                    break;
            }

            for (int i = 0; i < nestedPrefixRoots.Count; i++)
            {
                ProcessSubtree(nestedPrefixRoots[i], isNewPrefab, report);
            }
        }

        /// <summary>
        /// Collects all nodes owned by <paramref name="subtreeRoot"/> while stopping at any descendant
        /// that starts a different recognized prefix boundary (ENV_, ANCHOR_Grapple_, PROP_Noisy_, LIGHT_, ITEM_).
        /// COL_/UCX_ proxies remain owned by the current subtree so they can cover sibling/parent meshes.
        /// </summary>
        private static void CollectOwnedSubtree(
            Transform subtreeRoot,
            List<GameObject> ownedNodes,
            List<Transform> nestedPrefixRoots)
        {
            ownedNodes.Add(subtreeRoot.gameObject);

            for (int i = 0; i < subtreeRoot.childCount; i++)
            {
                CollectOwnedChildrenRecursive(subtreeRoot.GetChild(i), ownedNodes, nestedPrefixRoots);
            }
        }

        private static void CollectOwnedChildrenRecursive(
            Transform current,
            List<GameObject> ownedNodes,
            List<Transform> nestedPrefixRoots)
        {
            if (DetectPrefix(current.name) != BlenderAssetPrefix.None)
            {
                nestedPrefixRoots.Add(current);
                return;
            }

            ownedNodes.Add(current.gameObject);

            if (IsColliderProxyName(current.name))
            {
                // Still inspect children of a proxy in case a prefixed child was accidentally nested under it.
                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (DetectPrefix(child.name) != BlenderAssetPrefix.None)
                    {
                        nestedPrefixRoots.Add(child);
                    }
                }

                return;
            }

            for (int i = 0; i < current.childCount; i++)
            {
                CollectOwnedChildrenRecursive(current.GetChild(i), ownedNodes, nestedPrefixRoots);
            }
        }

        private static void ConfigureCharacterSubtree(
            Transform charRoot,
            List<GameObject> ownedNodes,
            HierarchySetupReport report)
        {
            report.CharactersConfigured++;

            // Character rigs (e.g., CHAR_PlayerDoll) are driven dynamically by CharacterController
            // + DollProceduralAnimator: never assign static flags or MeshColliders to character nodes.
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                Collider[] colliders = go.GetComponents<Collider>();
                for (int c = 0; c < colliders.Length; c++)
                {
                    UnityEngine.Object.DestroyImmediate(colliders[c]);
                }
            }
        }

        private static void ConfigureEnvironmentSubtree(
            Transform envRoot,
            List<GameObject> ownedNodes,
            HierarchySetupReport report)
        {
            report.EnvironmentNodesConfigured++;

            List<GameObject> proxyNodes = new List<GameObject>(4);
            List<GameObject> visualNodes = new List<GameObject>(ownedNodes.Count);

            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                if (IsColliderProxyName(go.name))
                {
                    proxyNodes.Add(go);
                }
                else
                {
                    visualNodes.Add(go);
                }
            }

            // Configure COL_/UCX_ proxies first: disable MeshRenderer, keep Collider enabled, keep non-static.
            for (int i = 0; i < proxyNodes.Count; i++)
            {
                ConfigureColliderProxy(proxyNodes[i], convex: false, report);
            }

            HashSet<GameObject> coveredVisuals = ResolveProxyCoveredVisuals(envRoot, visualNodes, proxyNodes);

            for (int i = 0; i < visualNodes.Count; i++)
            {
                GameObject go = visualNodes[i];

                // Apply Unity 6 static flags additively so existing custom flags are preserved.
                StaticEditorFlags existingFlags = GameObjectUtility.GetStaticEditorFlags(go);
                GameObjectUtility.SetStaticEditorFlags(go, existingFlags | EnvironmentStaticFlags);

                if (coveredVisuals.Contains(go))
                {
                    continue;
                }

                if (go.GetComponent<Collider>() != null)
                {
                    continue;
                }

                if (go.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null && HasAnyTriangles(mf.sharedMesh))
                {
                    MeshCollider meshCollider = go.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = mf.sharedMesh;
                    meshCollider.convex = false;
                }
            }

            if (proxyNodes.Count > 0 && coveredVisuals.Count > 0)
            {
                report.Notes.Add(
                    $"'{envRoot.name}': Applied {proxyNodes.Count} COL_/UCX_ collider proxy(s), skipping MeshCollider on {coveredVisuals.Count} covered visual mesh(es).");
            }
        }

        private static void ConfigureGrappleAnchorSubtree(
            Transform anchorRoot,
            List<GameObject> ownedNodes,
            bool isNewPrefab,
            HierarchySetupReport report)
        {
            report.GrappleAnchorsConfigured++;

            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                // Anchors must never carry blocking colliders (CharacterController, CinemachineDeoccluder, NavMesh).
                Collider[] colliders = go.GetComponents<Collider>();
                for (int c = 0; c < colliders.Length; c++)
                {
                    UnityEngine.Object.DestroyImmediate(colliders[c]);
                }
            }

            GameObject rootGo = anchorRoot.gameObject;
            if (!rootGo.TryGetComponent(out GrappleAnchor anchor))
            {
                anchor = rootGo.AddComponent<GrappleAnchor>();
            }

            SerializedObject anchorSo = new SerializedObject(anchor);
            bool modified = false;

            SerializedProperty attachPointProp = anchorSo.FindProperty("attachPoint");
            if (attachPointProp != null && attachPointProp.objectReferenceValue == null)
            {
                Transform attachChild = FindNamedChild(ownedNodes, anchorRoot, "AttachPoint", "Attach_Point");
                if (attachChild != null)
                {
                    attachPointProp.objectReferenceValue = attachChild;
                    modified = true;
                }
            }

            SerializedProperty idleVisualProp = anchorSo.FindProperty("idleVisual");
            if (idleVisualProp != null && idleVisualProp.objectReferenceValue == null)
            {
                Transform idleChild = FindNamedChild(ownedNodes, anchorRoot, "Marker_Idle", "IdleVisual", "_Idle");
                if (idleChild != null)
                {
                    idleVisualProp.objectReferenceValue = idleChild.gameObject;
                    modified = true;
                }
            }

            SerializedProperty targetedVisualProp = anchorSo.FindProperty("targetedVisual");
            if (targetedVisualProp != null && targetedVisualProp.objectReferenceValue == null)
            {
                Transform targetedChild = FindNamedChild(ownedNodes, anchorRoot, "Marker_Targeted", "TargetedVisual", "_Targeted");
                if (targetedChild != null)
                {
                    targetedVisualProp.objectReferenceValue = targetedChild.gameObject;
                    if (isNewPrefab)
                    {
                        targetedChild.gameObject.SetActive(false);
                    }

                    modified = true;
                }
            }

            SerializedProperty highlightRendererProp = anchorSo.FindProperty("highlightRenderer");
            bool hasTogglePair = (idleVisualProp != null && idleVisualProp.objectReferenceValue != null)
                || (targetedVisualProp != null && targetedVisualProp.objectReferenceValue != null);

            if (!hasTogglePair && highlightRendererProp != null && highlightRendererProp.objectReferenceValue == null)
            {
                Renderer hookRenderer = FindFirstOwnedRenderer(ownedNodes);
                if (hookRenderer != null)
                {
                    highlightRendererProp.objectReferenceValue = hookRenderer;
                    modified = true;
                }
            }

            if (modified)
            {
                anchorSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureNoisyPropSubtree(
            Transform propRoot,
            List<GameObject> ownedNodes,
            HierarchySetupReport report)
        {
            report.NoisyPropsConfigured++;

            GameObject rootGo = propRoot.gameObject;
            WarnIfNonUniformOrNegativeScale(propRoot, report);

            List<GameObject> proxyNodes = new List<GameObject>(2);
            List<GameObject> visualNodes = new List<GameObject>(ownedNodes.Count);

            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                if (IsColliderProxyName(go.name))
                {
                    proxyNodes.Add(go);
                }
                else
                {
                    visualNodes.Add(go);
                }
            }

            // Ensure Rigidbody with sensible 10x-scale defaults only when newly added.
            if (!rootGo.TryGetComponent(out Rigidbody rb))
            {
                rb = rootGo.AddComponent<Rigidbody>();
                rb.mass = 1.0f;
                rb.linearDamping = 0.2f;
                rb.angularDamping = 0.4f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }

            if (!rootGo.TryGetComponent(out NoisyProp _))
            {
                rootGo.AddComponent<NoisyProp>();
            }

            if (!rootGo.TryGetComponent(out NavMeshModifier navModifier))
            {
                navModifier = rootGo.AddComponent<NavMeshModifier>();
            }

            navModifier.ignoreFromBuild = true;
            navModifier.applyToChildren = true;

            // Configure any COL_/UCX_ proxies as convex colliders first.
            for (int i = 0; i < proxyNodes.Count; i++)
            {
                ConfigureColliderProxy(proxyNodes[i], convex: true, report);
            }

            // Verify any already-existing MeshColliders in the subtree are convex for dynamic Rigidbody compatibility.
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                Collider[] existingColliders = ownedNodes[i].GetComponents<Collider>();
                for (int c = 0; c < existingColliders.Length; c++)
                {
                    if (existingColliders[c] is MeshCollider existingMeshCol && !existingMeshCol.convex)
                    {
                        existingMeshCol.convex = true;
                    }
                }
            }

            // If the PROP_Noisy_ root itself already has a collider (e.g., designer-placed primitive on Safe Sync),
            // preserve it and skip adding extra per-mesh colliders.
            if (rootGo.GetComponent<Collider>() == null)
            {
                HashSet<GameObject> coveredVisuals = ResolveProxyCoveredVisuals(propRoot, visualNodes, proxyNodes);

                for (int i = 0; i < visualNodes.Count; i++)
                {
                    GameObject go = visualNodes[i];
                    if (coveredVisuals.Contains(go) || go.GetComponent<Collider>() != null)
                    {
                        continue;
                    }

                    if (!go.TryGetComponent(out MeshFilter mf))
                    {
                        continue;
                    }

                    AddConvexMeshOrFallbackBoxCollider(go, mf.sharedMesh, report);
                }
            }

            // Guarantee at least one collider exists in the PROP_Noisy_ subtree.
            bool hasAnyCollider = false;
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                if (ownedNodes[i].GetComponent<Collider>() != null)
                {
                    hasAnyCollider = true;
                    break;
                }
            }

            if (!hasAnyCollider)
            {
                BoxCollider fallbackBox = rootGo.AddComponent<BoxCollider>();
                fallbackBox.size = Vector3.one * 0.4f;
                report.Warnings.Add(
                    $"'{rootGo.name}' (PROP_Noisy_) had no mesh geometry; attached a 0.4u fallback BoxCollider.");
            }
        }

        private static void ConfigureLightSubtree(
            Transform lightRoot,
            List<GameObject> ownedNodes,
            bool isNewPrefab,
            HierarchySetupReport report)
        {
            report.LightsConfigured++;

            GameObject rootGo = lightRoot.gameObject;
            GameObjectUtility.SetStaticEditorFlags(rootGo, 0);

            if (!rootGo.TryGetComponent(out LampSwitchInteractable lampSwitch))
            {
                lampSwitch = rootGo.AddComponent<LampSwitchInteractable>();
            }

            List<GameObject> proxyNodes = new List<GameObject>(2);
            List<GameObject> visualNodes = new List<GameObject>(ownedNodes.Count);
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                if (IsColliderProxyName(go.name))
                {
                    proxyNodes.Add(go);
                }
                else
                {
                    visualNodes.Add(go);
                }
            }

            for (int i = 0; i < proxyNodes.Count; i++)
            {
                ConfigureColliderProxy(proxyNodes[i], convex: false, report);
            }

            Transform markerTransform = FindLightOriginMarker(ownedNodes, lightRoot);
            GameObject litVisualCandidate = FindLampVisualCandidate(ownedNodes, lightRoot, findUnlit: false);
            GameObject unlitVisualCandidate = FindLampVisualCandidate(ownedNodes, lightRoot, findUnlit: true);

            // Locate an existing child Light owned by this LIGHT_ subtree, or create a URP Realtime Point Light on first setup.
            Light targetLight = FindOwnedLight(ownedNodes);
            if (targetLight == null && isNewPrefab)
            {
                GameObject lightGo = new GameObject(DefaultPointLightChildName);
                lightGo.transform.SetParent(lightRoot, false);
                lightGo.transform.localPosition = ComputeDefaultLightLocalPosition(lightRoot, ownedNodes, markerTransform);
                lightGo.transform.localRotation = Quaternion.identity;
                lightGo.transform.localScale = Vector3.one;
                GameObjectUtility.SetStaticEditorFlags(lightGo, 0);

                targetLight = lightGo.AddComponent<Light>();
                targetLight.type = LightType.Point;
                targetLight.color = DefaultLampColor;
                targetLight.intensity = DefaultLampIntensity;
                targetLight.range = DefaultLampRange;
                targetLight.shadows = LightShadows.Soft;
                targetLight.lightmapBakeType = LightmapBakeType.Realtime;

                ownedNodes.Add(lightGo);
            }
            else if (targetLight != null)
            {
                GameObjectUtility.SetStaticEditorFlags(targetLight.gameObject, 0);
                if (targetLight.lightmapBakeType == LightmapBakeType.Baked)
                {
                    report.Warnings.Add(
                        $"'{rootGo.name}': Child Light '{targetLight.name}' is set to Baked and will not toggle dynamically with LampSwitchInteractable. Consider setting it to Realtime.");
                }
            }

            // Wire LampSwitchInteractable serialized fields non-destructively (only when currently unassigned).
            SerializedObject lampSo = new SerializedObject(lampSwitch);
            bool modified = false;

            SerializedProperty targetLightProp = lampSo.FindProperty("targetLight");
            if (targetLightProp != null && targetLightProp.objectReferenceValue == null && targetLight != null)
            {
                targetLightProp.objectReferenceValue = targetLight;
                modified = true;
            }

            SerializedProperty lightZoneOriginProp = lampSo.FindProperty("lightZoneOrigin");
            if (lightZoneOriginProp != null && lightZoneOriginProp.objectReferenceValue == null)
            {
                Transform origin = markerTransform != null
                    ? markerTransform
                    : (targetLight != null ? targetLight.transform : null);
                if (origin != null)
                {
                    lightZoneOriginProp.objectReferenceValue = origin;
                    modified = true;
                }
            }

            SerializedProperty startLitProp = lampSo.FindProperty("startLit");
            bool initialStartLit = startLitProp == null || startLitProp.boolValue;

            SerializedProperty litVisualProp = lampSo.FindProperty("litVisual");
            if (litVisualProp != null && litVisualProp.objectReferenceValue == null && litVisualCandidate != null)
            {
                litVisualProp.objectReferenceValue = litVisualCandidate;
                if (isNewPrefab)
                {
                    litVisualCandidate.SetActive(initialStartLit);
                }

                modified = true;
            }

            SerializedProperty unlitVisualProp = lampSo.FindProperty("unlitVisual");
            if (unlitVisualProp != null && unlitVisualProp.objectReferenceValue == null && unlitVisualCandidate != null)
            {
                unlitVisualProp.objectReferenceValue = unlitVisualCandidate;
                if (isNewPrefab)
                {
                    unlitVisualCandidate.SetActive(!initialStartLit);
                }

                modified = true;
            }

            SerializedProperty shadeRendererProp = lampSo.FindProperty("shadeRenderer");
            if (shadeRendererProp != null && shadeRendererProp.objectReferenceValue == null)
            {
                Renderer shadeCandidate = FindLampShadeRenderer(ownedNodes, lightRoot);
                if (shadeCandidate != null)
                {
                    shadeRendererProp.objectReferenceValue = shadeCandidate;
                    modified = true;
                }
            }

            if (modified)
            {
                lampSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Ensure toggled visuals and light children are never marked BatchingStatic / ContributeGI.
            GameObject activeLitVisual = litVisualProp != null ? litVisualProp.objectReferenceValue as GameObject : null;
            GameObject activeUnlitVisual = unlitVisualProp != null ? unlitVisualProp.objectReferenceValue as GameObject : null;
            Light activeTargetLight = targetLightProp != null ? targetLightProp.objectReferenceValue as Light : targetLight;

            ClearStaticFlagsRecursiveWithinOwned(activeLitVisual, ownedNodes);
            ClearStaticFlagsRecursiveWithinOwned(activeUnlitVisual, ownedNodes);
            if (activeTargetLight != null)
            {
                GameObjectUtility.SetStaticEditorFlags(activeTargetLight.gameObject, 0);
            }

            // Non-destructively disable shadow casting on lamp shade/bulb/glow child renderers on new prefabs
            // so the shade does not block its own realtime Point Light while solid base/stem parts still cast shadows.
            if (isNewPrefab)
            {
                DisableShadowCastingOnLampDiffusers(lightRoot, visualNodes);
            }

            // Ensure at least one collider exists so PlayerInteractor's OverlapSphere can detect IInteractable.
            EnsureLampInteractionCollider(
                lightRoot,
                visualNodes,
                proxyNodes,
                activeLitVisual,
                activeUnlitVisual,
                report);
        }

        private static void ConfigureItemSubtree(
            Transform itemRoot,
            List<GameObject> ownedNodes,
            bool isNewPrefab,
            HierarchySetupReport report)
        {
            report.ItemsConfigured++;

            for (int i = 0; i < ownedNodes.Count; i++)
            {
                // Collectible items will be picked up / disabled at runtime and should stay non-static.
                GameObjectUtility.SetStaticEditorFlags(ownedNodes[i], 0);
            }

            ConfigureItemNode(itemRoot.gameObject, isNewPrefab, report);
        }

        /// <summary>
        /// Placeholder hook for the upcoming scavenging/inventory sprint.
        /// Keeps ITEM_ prefabs Untagged unless an "Item" tag has already been created in TagManager.
        /// </summary>
        private static void ConfigureItemNode(GameObject itemNode, bool isNewPrefab, HierarchySetupReport report)
        {
            // Guard tag lookup via InternalEditorUtility.tags so we never throw or edit ProjectSettings/TagManager.asset.
            if (itemNode.CompareTag("Untagged") && HasProjectTag(ItemTagName))
            {
                itemNode.tag = ItemTagName;
            }
            else if (isNewPrefab && !HasProjectTag(ItemTagName))
            {
                report.Notes.Add(
                    $"'{itemNode.name}' (ITEM_) left Untagged (placeholder hook ready for the scavenging sprint; add an '{ItemTagName}' tag in Project Settings if desired).");
            }

            // TODO (Scavenging Sprint):
            // 1. Attach future ItemPickupInteractable (IInteractable) component on itemNode.
            // 2. Wire ItemData ScriptableObject asset reference (non-destructively when null).
            // 3. Ensure interaction collider / trigger volume for PlayerInteractor detection.
        }

        private static void ConfigureColliderProxy(GameObject proxyGo, bool convex, HierarchySetupReport report)
        {
            report.ColliderProxiesConfigured++;

            // Disabled COL_/UCX_ proxy meshes must never be marked ContributeGI or BatchingStatic.
            GameObjectUtility.SetStaticEditorFlags(proxyGo, 0);

            if (proxyGo.TryGetComponent(out MeshRenderer meshRenderer))
            {
                meshRenderer.enabled = false;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            Collider existingCollider = proxyGo.GetComponent<Collider>();
            if (existingCollider != null)
            {
                existingCollider.enabled = true;
                if (convex && existingCollider is MeshCollider existingMeshCol)
                {
                    existingMeshCol.convex = true;
                }

                return;
            }

            if (proxyGo.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            {
                if (convex)
                {
                    AddConvexMeshOrFallbackBoxCollider(proxyGo, mf.sharedMesh, report);
                }
                else if (HasAnyTriangles(mf.sharedMesh))
                {
                    MeshCollider meshCol = proxyGo.AddComponent<MeshCollider>();
                    meshCol.sharedMesh = mf.sharedMesh;
                    meshCol.convex = false;
                }
                else
                {
                    report.Warnings.Add(
                        $"Collider proxy '{proxyGo.name}' has an empty or non-triangle mesh; no MeshCollider was added.");
                }
            }
            else
            {
                report.Warnings.Add(
                    $"Collider proxy '{proxyGo.name}' has no MeshFilter/Mesh; add a primitive Collider or assign a mesh in Blender.");
            }
        }

        private static void AddConvexMeshOrFallbackBoxCollider(
            GameObject targetGo,
            Mesh mesh,
            HierarchySetupReport report)
        {
            if (CanBuildSafeConvexHull(mesh, out int triangleCount, out string failureReason))
            {
                if (triangleCount > PhysXConvexTriangleSoftLimit)
                {
                    report.Notes.Add(
                        $"'{targetGo.name}' has {triangleCount} triangles (>{PhysXConvexTriangleSoftLimit}); PhysX will simplify the convex hull. Consider a COL_/UCX_ proxy if tight collision is needed.");
                }

                try
                {
                    MeshCollider meshCollider = targetGo.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = mesh;
                    meshCollider.convex = true;
                    return;
                }
                catch (Exception ex)
                {
                    failureReason = $"MeshCollider convex setup failed ({ex.Message})";
                    if (targetGo.TryGetComponent(out MeshCollider failedCol))
                    {
                        UnityEngine.Object.DestroyImmediate(failedCol);
                    }
                }
            }

            BoxCollider box = targetGo.AddComponent<BoxCollider>();
            if (mesh != null && IsFiniteBounds(mesh.bounds))
            {
                box.center = mesh.bounds.center;
                Vector3 size = mesh.bounds.size;
                box.size = new Vector3(
                    Mathf.Max(MinFallbackBoxAxis, size.x),
                    Mathf.Max(MinFallbackBoxAxis, size.y),
                    Mathf.Max(MinFallbackBoxAxis, size.z));
            }
            else
            {
                box.size = Vector3.one * 0.4f;
            }

            report.Warnings.Add(
                $"'{targetGo.name}' (PROP_Noisy_) fell back to BoxCollider because convex MeshCollider pre-check failed: {failureReason}.");
        }

        /// <summary>
        /// Pre-checks a mesh before attaching a convex MeshCollider on a dynamic Rigidbody.
        /// Uses metadata (vertexCount, submesh index counts, bounds) that remain valid on imported FBX meshes
        /// without forcing runtime Read/Write memory duplication.
        /// </summary>
        private static bool CanBuildSafeConvexHull(Mesh mesh, out int triangleCount, out string failureReason)
        {
            triangleCount = 0;

            if (mesh == null)
            {
                failureReason = "mesh is null";
                return false;
            }

            if (mesh.vertexCount < MinConvexVertexCount)
            {
                failureReason = $"mesh has only {mesh.vertexCount} vertices (need at least {MinConvexVertexCount})";
                return false;
            }

            if (mesh.subMeshCount <= 0)
            {
                failureReason = "mesh has no submeshes";
                return false;
            }

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles)
                {
                    triangleCount += (int)(mesh.GetIndexCount(s) / 3u);
                }
            }

            if (triangleCount < MinConvexTriangleCount)
            {
                failureReason = $"mesh has only {triangleCount} triangles (need at least {MinConvexTriangleCount} for a 3D volume)";
                return false;
            }

            Bounds bounds = mesh.bounds;
            if (!IsFiniteBounds(bounds))
            {
                failureReason = "mesh bounds contain NaN or Infinity";
                return false;
            }

            Vector3 size = bounds.size;
            if (size.x < MinConvexAxisThickness
                || size.y < MinConvexAxisThickness
                || size.z < MinConvexAxisThickness)
            {
                failureReason = $"mesh has near-zero thickness ({size.x:F4} x {size.y:F4} x {size.z:F4})";
                return false;
            }

            float volume = size.x * size.y * size.z;
            if (volume < MinConvexBoundsVolume)
            {
                failureReason = $"mesh bounding volume is too small ({volume:E2})";
                return false;
            }

            if (mesh.isReadable)
            {
                Vector3[] vertices = mesh.vertices;
                if (vertices == null || vertices.Length < MinConvexVertexCount)
                {
                    failureReason = "readable mesh vertex array is empty or unreadable";
                    return false;
                }
            }

            failureReason = null;
            return true;
        }

        private static bool HasAnyTriangles(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount < 3 || mesh.subMeshCount <= 0)
            {
                return false;
            }

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles && mesh.GetIndexCount(s) >= 3u)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFiniteBounds(Bounds bounds)
        {
            return IsFiniteVector(bounds.center) && IsFiniteVector(bounds.size);
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private static HashSet<GameObject> ResolveProxyCoveredVisuals(
            Transform subtreeRoot,
            List<GameObject> visualNodes,
            List<GameObject> proxyNodes)
        {
            HashSet<GameObject> covered = new HashSet<GameObject>();
            if (proxyNodes.Count == 0 || visualNodes.Count == 0)
            {
                return covered;
            }

            string normalizedRootName = NormalizeObjectBaseName(subtreeRoot.name);

            for (int p = 0; p < proxyNodes.Count; p++)
            {
                GameObject proxy = proxyNodes[p];
                Transform proxyParent = proxy.transform.parent;

                // 1. Direct parent visual mesh: COL_/UCX_ child covers its parent mesh.
                if (proxyParent != null && !IsColliderProxyName(proxyParent.name))
                {
                    GameObject parentGo = proxyParent.gameObject;
                    if (parentGo.TryGetComponent(out MeshFilter _))
                    {
                        covered.Add(parentGo);
                    }
                }

                // 2. Sibling/subtree name match (e.g., COL_Wall_North -> Wall_North, UCX_Desk_01 -> Desk).
                string proxyBase = NormalizeProxyBaseName(proxy.name);
                bool matchedSpecificVisual = false;

                if (!string.IsNullOrEmpty(proxyBase))
                {
                    for (int v = 0; v < visualNodes.Count; v++)
                    {
                        GameObject visual = visualNodes[v];
                        string visualBase = NormalizeObjectBaseName(visual.name);
                        if (string.Equals(proxyBase, visualBase, StringComparison.OrdinalIgnoreCase))
                        {
                            covered.Add(visual);
                            matchedSpecificVisual = true;
                        }
                    }
                }

                // 3. Group-level proxy (matches subtree root name or generic "COL"/"UCX"/"Collider"):
                // covers all direct visual siblings under the same parent.
                bool isGroupProxy = !matchedSpecificVisual
                    && (string.IsNullOrEmpty(proxyBase)
                        || string.Equals(proxyBase, "Collider", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(proxyBase, normalizedRootName, StringComparison.OrdinalIgnoreCase));

                if (isGroupProxy && proxyParent != null)
                {
                    for (int v = 0; v < visualNodes.Count; v++)
                    {
                        GameObject visual = visualNodes[v];
                        if (visual.transform.parent == proxyParent)
                        {
                            covered.Add(visual);
                        }
                    }
                }
            }

            return covered;
        }

        private static string NormalizeProxyBaseName(string proxyName)
        {
            string stripped = proxyName;
            if (stripped.StartsWith(ColliderProxyColPrefix, StringComparison.OrdinalIgnoreCase))
            {
                stripped = stripped.Substring(ColliderProxyColPrefix.Length);
            }
            else if (stripped.StartsWith(ColliderProxyUcxPrefix, StringComparison.OrdinalIgnoreCase))
            {
                stripped = stripped.Substring(ColliderProxyUcxPrefix.Length);
            }

            return StripTrailingNumericSuffix(StripKnownPrefix(stripped));
        }

        private static string NormalizeObjectBaseName(string objectName)
        {
            return StripTrailingNumericSuffix(StripKnownPrefix(objectName));
        }

        private static string StripKnownPrefix(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            if (name.StartsWith(EnvironmentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(EnvironmentPrefix.Length);
            }

            if (name.StartsWith(NoisyPropPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(NoisyPropPrefix.Length);
            }

            if (name.StartsWith(LightPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(LightPrefix.Length);
            }

            if (name.StartsWith(GrappleAnchorPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(GrappleAnchorPrefix.Length);
            }

            if (name.StartsWith(ItemPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(ItemPrefix.Length);
            }

            return name;
        }

        private static string StripTrailingNumericSuffix(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string result = value.Trim();

            // Strip Blender duplicate suffix like ".001"
            int dotIndex = result.LastIndexOf('.');
            if (dotIndex > 0 && IsAllDigits(result, dotIndex + 1))
            {
                result = result.Substring(0, dotIndex);
            }

            // Strip trailing numeric index like "_01" or "_1"
            int underscoreIndex = result.LastIndexOf('_');
            if (underscoreIndex > 0 && IsAllDigits(result, underscoreIndex + 1))
            {
                result = result.Substring(0, underscoreIndex);
            }

            return result;
        }

        private static bool IsAllDigits(string text, int startIndex)
        {
            if (startIndex >= text.Length)
            {
                return false;
            }

            for (int i = startIndex; i < text.Length; i++)
            {
                if (!char.IsDigit(text[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static void EnsureLampInteractionCollider(
            Transform lightRoot,
            List<GameObject> visualNodes,
            List<GameObject> proxyNodes,
            GameObject litVisual,
            GameObject unlitVisual,
            HierarchySetupReport report)
        {
            for (int i = 0; i < proxyNodes.Count; i++)
            {
                if (proxyNodes[i].GetComponent<Collider>() != null)
                {
                    return;
                }
            }

            for (int i = 0; i < visualNodes.Count; i++)
            {
                if (visualNodes[i].GetComponent<Collider>() != null)
                {
                    return;
                }
            }

            HashSet<GameObject> coveredVisuals = ResolveProxyCoveredVisuals(lightRoot, visualNodes, proxyNodes);
            int addedCount = 0;

            // Attach colliders to immovable lamp body meshes (excluding toggled bulb/glow visuals).
            for (int i = 0; i < visualNodes.Count; i++)
            {
                GameObject go = visualNodes[i];
                if (coveredVisuals.Contains(go)
                    || IsSameOrChildOf(go.transform, litVisual != null ? litVisual.transform : null)
                    || IsSameOrChildOf(go.transform, unlitVisual != null ? unlitVisual.transform : null))
                {
                    continue;
                }

                if (go.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null && HasAnyTriangles(mf.sharedMesh))
                {
                    MeshCollider meshCol = go.AddComponent<MeshCollider>();
                    meshCol.sharedMesh = mf.sharedMesh;
                    meshCol.convex = false;
                    addedCount++;
                }
            }

            if (addedCount > 0)
            {
                return;
            }

            // Fallback BoxCollider fitted to visual bounds so PlayerInteractor's OverlapSphere can always detect the lamp.
            BoxCollider fallback = lightRoot.gameObject.AddComponent<BoxCollider>();
            if (TryComputeLocalVisualBounds(lightRoot, visualNodes, out Bounds localBounds))
            {
                fallback.center = localBounds.center;
                fallback.size = new Vector3(
                    Mathf.Max(0.25f, localBounds.size.x),
                    Mathf.Max(0.25f, localBounds.size.y),
                    Mathf.Max(0.25f, localBounds.size.z));
            }
            else
            {
                fallback.center = new Vector3(0f, 0.5f, 0f);
                fallback.size = new Vector3(0.8f, 1.0f, 0.8f);
            }

            report.Notes.Add(
                $"'{lightRoot.name}' (LIGHT_) added a fallback BoxCollider on root for PlayerInteractor detection.");
        }

        private static Light FindOwnedLight(List<GameObject> ownedNodes)
        {
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                if (ownedNodes[i].TryGetComponent(out Light light))
                {
                    return light;
                }
            }

            return null;
        }

        private static Transform FindLightOriginMarker(List<GameObject> ownedNodes, Transform lightRoot)
        {
            // Priority order: explicit LightOrigin, then Bulb, then Glow.
            Transform marker = FindNamedChild(ownedNodes, lightRoot, "LightOrigin", "Light_Origin");
            if (marker != null)
            {
                return marker;
            }

            marker = FindNamedChild(ownedNodes, lightRoot, "Bulb");
            if (marker != null)
            {
                return marker;
            }

            return FindNamedChild(ownedNodes, lightRoot, "Glow");
        }

        private static GameObject FindLampVisualCandidate(
            List<GameObject> ownedNodes,
            Transform lightRoot,
            bool findUnlit)
        {
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                if (go.transform == lightRoot || IsColliderProxyName(go.name))
                {
                    continue;
                }

                if (go.GetComponent<Light>() != null)
                {
                    continue;
                }

                // Only treat nodes with a Renderer (self or descendant) as switchable visuals,
                // never empty position markers.
                if (go.GetComponentInChildren<Renderer>(includeInactive: true) == null)
                {
                    continue;
                }

                string name = go.name;
                bool hasUnlit = ContainsDelimitedToken(name, "Unlit");
                if (findUnlit)
                {
                    if (hasUnlit)
                    {
                        return go;
                    }
                }
                else
                {
                    if (hasUnlit)
                    {
                        continue;
                    }

                    bool hasLitToken = ContainsDelimitedToken(name, "Lit")
                        || ContainsDelimitedToken(name, "Glow");
                    if (hasLitToken)
                    {
                        return go;
                    }
                }
            }

            return null;
        }

        private static Renderer FindLampShadeRenderer(List<GameObject> ownedNodes, Transform lightRoot)
        {
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                GameObject go = ownedNodes[i];
                if (go.transform == lightRoot || IsColliderProxyName(go.name))
                {
                    continue;
                }

                if (go.name.IndexOf("Shade", StringComparison.OrdinalIgnoreCase) >= 0
                    && go.TryGetComponent(out Renderer renderer))
                {
                    return renderer;
                }
            }

            return null;
        }

        private static bool IsLampDiffuserNodeName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            return objectName.IndexOf("Shade", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("Bulb", StringComparison.OrdinalIgnoreCase) >= 0
                || objectName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void DisableShadowCastingOnLampDiffusers(Transform lightRoot, List<GameObject> visualNodes)
        {
            for (int i = 0; i < visualNodes.Count; i++)
            {
                GameObject go = visualNodes[i];
                if (go.transform == lightRoot || !IsLampDiffuserNodeName(go.name))
                {
                    continue;
                }

                if (go.TryGetComponent(out Renderer renderer))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static bool ContainsDelimitedToken(string name, string token)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(token))
            {
                return false;
            }

            int start = 0;
            while (start <= name.Length - token.Length)
            {
                int index = name.IndexOf(token, start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    return false;
                }

                bool validBefore = index == 0
                    || !char.IsLetter(name[index - 1])
                    || (char.IsLower(name[index - 1]) && char.IsUpper(name[index]));

                int afterIndex = index + token.Length;
                bool validAfter = afterIndex >= name.Length
                    || !char.IsLetter(name[afterIndex])
                    || char.IsUpper(name[afterIndex]);

                if (validBefore && validAfter)
                {
                    return true;
                }

                start = index + 1;
            }

            return false;
        }

        private static Vector3 ComputeDefaultLightLocalPosition(
            Transform lightRoot,
            List<GameObject> ownedNodes,
            Transform markerTransform)
        {
            if (markerTransform != null)
            {
                return lightRoot.InverseTransformPoint(markerTransform.position);
            }

            if (TryComputeLocalVisualBounds(lightRoot, ownedNodes, out Bounds localBounds))
            {
                return localBounds.center;
            }

            return new Vector3(0f, 1.5f, 0f);
        }

        private static bool TryComputeLocalVisualBounds(
            Transform root,
            List<GameObject> nodes,
            out Bounds localBounds)
        {
            localBounds = default;
            bool hasBounds = false;
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;

            for (int i = 0; i < nodes.Count; i++)
            {
                GameObject go = nodes[i];
                if (IsColliderProxyName(go.name))
                {
                    continue;
                }

                if (!go.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null)
                {
                    continue;
                }

                Bounds meshBounds = mf.sharedMesh.bounds;
                if (!IsFiniteBounds(meshBounds))
                {
                    continue;
                }

                Matrix4x4 toRoot = worldToRoot * go.transform.localToWorldMatrix;
                Vector3 center = meshBounds.center;
                Vector3 ext = meshBounds.extents;

                for (int x = -1; x <= 1; x += 2)
                {
                    for (int y = -1; y <= 1; y += 2)
                    {
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 corner = toRoot.MultiplyPoint3x4(
                                center + new Vector3(ext.x * x, ext.y * y, ext.z * z));
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(corner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(corner);
                            }
                        }
                    }
                }
            }

            return hasBounds;
        }

        private static Transform FindNamedChild(
            List<GameObject> ownedNodes,
            Transform excludeRoot,
            params string[] tokens)
        {
            for (int t = 0; t < tokens.Length; t++)
            {
                string token = tokens[t];
                for (int i = 0; i < ownedNodes.Count; i++)
                {
                    Transform candidate = ownedNodes[i].transform;
                    if (candidate == excludeRoot || IsColliderProxyName(candidate.name))
                    {
                        continue;
                    }

                    if (candidate.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static Renderer FindFirstOwnedRenderer(List<GameObject> ownedNodes)
        {
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                if (IsColliderProxyName(ownedNodes[i].name))
                {
                    continue;
                }

                if (ownedNodes[i].TryGetComponent(out Renderer renderer))
                {
                    return renderer;
                }
            }

            return null;
        }

        private static void ClearStaticFlagsRecursiveWithinOwned(GameObject target, List<GameObject> ownedNodes)
        {
            if (target == null)
            {
                return;
            }

            Transform targetTransform = target.transform;
            for (int i = 0; i < ownedNodes.Count; i++)
            {
                if (IsSameOrChildOf(ownedNodes[i].transform, targetTransform))
                {
                    GameObjectUtility.SetStaticEditorFlags(ownedNodes[i], 0);
                }
            }
        }

        private static bool IsSameOrChildOf(Transform candidate, Transform ancestor)
        {
            return candidate != null && ancestor != null && (candidate == ancestor || candidate.IsChildOf(ancestor));
        }

        private static void WarnIfNonUniformOrNegativeScale(Transform target, HierarchySetupReport report)
        {
            Vector3 scale = target.lossyScale;
            if (scale.x < 0f || scale.y < 0f || scale.z < 0f)
            {
                report.Warnings.Add(
                    $"'{target.name}' has negative scale ({scale.x:F3}, {scale.y:F3}, {scale.z:F3}). Run Ctrl+A -> Apply Scale and recalculate normals in Blender.");
                return;
            }

            if (Mathf.Abs(scale.x - scale.y) > 0.002f || Mathf.Abs(scale.y - scale.z) > 0.002f)
            {
                report.Warnings.Add(
                    $"'{target.name}' (PROP_Noisy_) has non-uniform scale ({scale.x:F3}, {scale.y:F3}, {scale.z:F3}), which can distort Rigidbody physics/colliders. Apply Scale in Blender.");
            }
        }
    }
}
