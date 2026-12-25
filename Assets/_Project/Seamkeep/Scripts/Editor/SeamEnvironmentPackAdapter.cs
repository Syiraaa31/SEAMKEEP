using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using Seamkeep.CameraFX;
using Seamkeep.Core;
using Seamkeep.Gameplay;
using Seamkeep.Player;
using Seamkeep.UI;
using Seamkeep.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Seamkeep.Editor
{
    /// <summary>
    /// SEAMKEEP Phase 4R-1.5B / 4R-2 — Artist Asset Pack Adapter (Non-Destructive 10x Toy-Scale Pipeline).
    /// Adapts any unified 1:1 human-scale artist environment pack (FBX/prefab) for 14 cm doll scale:
    /// 1. Configures FBX Lightmap UVs + strict <= 1024px PBR texture & NormalMap imports.
    /// 2. Wraps placed room root in a 10x Toy-Scale container without mutating source FBX geometry.
    /// 3. Generates non-destructive Seamkeep/TactileEnvironment material variants under
    ///    Assets/_Project/Seamkeep/Art/Materials/AdaptedPacks/<PackName>/ preserving every artist map
    ///    (plus optional manifest tiling/emission & clean URP Lit Transparent window glass).
    /// 4. Fits tight enabled non-trigger colliders matching visible mesh bounds (<= 0.15 UU overhang,
    ///    rugs <= 0.20 UU tall) and tags walkable surfaces with SeamSurfaceTag for Foley audio.
    /// 5. Applies the verified LookDev_SoftSemiRealism Master Lighting recipe (1 Golden Afternoon mood),
    ///    bakes Mixed GI + Light/Reflection Probes, spawns authoritative 1/1 Player_SeamDoll + Camera + HUD,
    ///    and anchors all 8 canonical ERD socket prefabs directly onto real artist furniture bounds.
    /// </summary>
    [InitializeOnLoad]
    public sealed class SeamEnvironmentPackAdapter : EditorWindow
    {
        private const string MenuPath = "Tools/Seamkeep/Environment/Adapt Selected Room Pack to 10x";
        private const string IntegrateBedroomMenuPath = "Tools/Seamkeep/Environment/Integrate Unified Bedroom Pack (Phase 4R-2)";
        private const string CaptureBedroomRendersMenuPath = "Tools/Seamkeep/Environment/Capture Phase 4R-2 Bedroom Renders (PlayMode)";
        private const string CaptureBedroomSocketsMenuPath = "Tools/Seamkeep/Environment/Capture Phase 4R-2 Sockets Scene View (EditMode)";
        private const string CapturePhase4R25ShotsMenuPath = "Tools/Seamkeep/Environment/Capture Phase 4R-2.5 Two Quick Shots (PlayMode)";
        private const string CapturePhase4R27CloseupsMenuPath = "Tools/Seamkeep/Environment/Capture Phase 4R-2.7 Three Close-Ups (PlayMode)";
        private const string CapturePhase4R28CloseupsMenuPath = "Tools/Seamkeep/Environment/Capture Phase 4R-2.8 Three Close-Ups (PlayMode)";

        private const string AdaptedPacksBaseFolder = "Assets/_Project/Seamkeep/Art/Materials/AdaptedPacks";
        private const string DetailMapsFolder = "Assets/_Project/Seamkeep/Art/Environment/DetailMaps";
        private const string PrefabsSocketsFolder = "Assets/_Project/Seamkeep/Prefabs/Sockets";
        private const string TactileEnvShaderName = "Seamkeep/TactileEnvironment";
        private const string SoftCurtainShaderName = "Seamkeep/SoftCurtainWind";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        private const string PrefPhase4R25CapturePending = "Seamkeep_4R25_QuickCapturePending";
        private const string PrefPhase4R27CapturePending = "Seamkeep_4R27_CloseupsPending";
        private const string PrefPhase4R28CapturePending = "Seamkeep_4R28_CloseupsPending";
        private static bool _quick4R25Mode;
        private static bool _closeups4R27Mode;
        private static bool _closeups4R28Mode;

        public const string BedroomScenePath = "Assets/_Project/Seamkeep/Scenes/Seamkeep_Bedroom.unity";
        private const string BedroomPackFolder = "Assets/_Project/Seamkeep/Art/Environment/BedroomPack";
        private const string BedroomFbxPath = BedroomPackFolder + "/ENV_BedroomPack_Unified.fbx";
        private const string BedroomTexturesFolder = BedroomPackFolder + "/Textures";
        private const string BedroomManifestPath = BedroomPackFolder + "/bedroom_material_manifest.json";
        private const string SkyboxMaterialPath = "Assets/_Project/Seamkeep/Art/Lighting/HDRI/MAT_Skybox_SunlitSoft.mat";
        private const string BedroomLightingSettingsPath = "Assets/_Project/Seamkeep/Settings/Seamkeep_Bedroom_Lighting.asset";

        private const string PrefBedroomCapturePending = "Seamkeep_4R2_BedroomCapturePending";
        private static bool _bedCaptureActive;
        private static float _bedCaptureTimer;
        private static int _bedCaptureStep;
        private static int _bedCaptureWaitFrames;
        private static string _bedPovOutPath;

        private GameObject _selectedRoot;
        private string _packName = "BedroomPack";
        private float _scaleMultiplier = 10.0f;
        private bool _spawnCanonicalSockets = true;
        private bool _auditColliders = true;
        private string _lastSummary = string.Empty;
        private Vector2 _scrollPos;

        static SeamEnvironmentPackAdapter()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [Serializable]
        public sealed class PackAdaptationResult
        {
            public GameObject wrapperRoot;
            public int renderersProcessed;
            public int materialsAdapted;
            public int collidersFitted;
            public int surfaceTagsAttached;
            public int missingColliderCount;
            public int tallFloorPropColliderCount;
            public int nonConvexDynamicMeshCount;
            public int socketsSpawned;
            public List<string> colliderAuditFindings = new List<string>();
        }

        [MenuItem(MenuPath, false, 20)]
        public static void OpenAdapterWindow()
        {
            SeamEnvironmentPackAdapter win = GetWindow<SeamEnvironmentPackAdapter>("SEAMKEEP 10x Pack Adapter");
            win.minSize = new Vector2(460f, 380f);
            win.SyncSelection();
            win.Show();
        }

        private void OnSelectionChange()
        {
            SyncSelection();
            Repaint();
        }

        private void SyncSelection()
        {
            if (Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid())
            {
                _selectedRoot = Selection.activeGameObject;
                if (string.IsNullOrWhiteSpace(_packName) || _packName == "BedroomPack_Adapted")
                {
                    _packName = SanitizeFolderName(_selectedRoot.name);
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("SEAMKEEP — Non-Destructive 10x Room Pack Adapter", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Select a 1:1 human-scale artist room pack root in the Hierarchy. This tool wraps it at 10x Toy Scale, " +
                "generates non-destructive Seamkeep/TactileEnvironment material variants, fits/audits 14 cm colliders, " +
                "and spawns canonical ERD sockets.",
                MessageType.Info);

            EditorGUILayout.Space(6f);
            _selectedRoot = (GameObject)EditorGUILayout.ObjectField("Room Pack Root (Scene)", _selectedRoot, typeof(GameObject), allowSceneObjects: true);
            _packName = EditorGUILayout.TextField("Adapted Pack Folder Name", _packName);
            _scaleMultiplier = EditorGUILayout.FloatField("Toy-Scale Multiplier", _scaleMultiplier);
            _scaleMultiplier = Mathf.Clamp(_scaleMultiplier, 0.1f, 50f);
            _auditColliders = EditorGUILayout.Toggle("Run 14 cm Collider Audit", _auditColliders);
            _spawnCanonicalSockets = EditorGUILayout.Toggle("Spawn Canonical SEAMKEEP_ERD_Sockets", _spawnCanonicalSockets);

            EditorGUILayout.Space(10f);
            using (new EditorGUI.DisabledScope(_selectedRoot == null || !_selectedRoot.scene.IsValid()))
            {
                if (GUILayout.Button("Adapt Selected Room Pack to 10x", GUILayout.Height(34f)))
                {
                    PackAdaptationResult res = AdaptRoomPack(
                        _selectedRoot,
                        _packName,
                        _scaleMultiplier,
                        _spawnCanonicalSockets,
                        _auditColliders);
                    _lastSummary = FormatSummary(res);
                    Repaint();
                }
            }

            if (!string.IsNullOrEmpty(_lastSummary))
            {
                EditorGUILayout.Space(10f);
                EditorGUILayout.LabelField("Last Adaptation & Collider Audit Report", EditorStyles.boldLabel);
                _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
                EditorGUILayout.TextArea(_lastSummary, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
        }

        // =====================================================================
        // Phase 4R-2 — Non-Destructive Integration of Unified Artist Bedroom Pack
        // =====================================================================
        [MenuItem(IntegrateBedroomMenuPath, false, 21)]
        public static void IntegrateUnifiedBedroomPackScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[Seamkeep PackAdapter] Exit PlayMode before integrating Seamkeep_Bedroom.unity.");
                return;
            }

            EditorPrefs.SetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false);

            // 1. Configure FBX & Texture Importers strictly <= 1024px + NormalMaps + Lightmap UVs
            ConfigureArtistPackImports(BedroomFbxPath, BedroomTexturesFolder);

            GameObject packAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BedroomFbxPath);
            Material skyboxMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (packAsset == null || skyboxMat == null)
            {
                Debug.LogError($"[Seamkeep PackAdapter] Missing bedroom FBX ('{BedroomFbxPath}') or HDRI skybox ('{SkyboxMaterialPath}').");
                return;
            }

            // Ensure all 7 socket prefabs & LookDev profile/materials (including far-only DoF) exist cleanly
            SeamkeepLookDevSetup.BuildAllSocketPrefabs();
            SeamkeepLookDevSetup.UpgradeMaterialsAndPostProfile();

            // 2. Create clean scene Seamkeep_Bedroom.unity
            EnsureFolder("Assets/_Project/Seamkeep/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 3. Instantiate ONE unified artist bedroom pack & adapt to exact 10x Toy Scale
            GameObject packInstance = PrefabUtility.InstantiatePrefab(packAsset) as GameObject;
            if (packInstance == null)
            {
                Debug.LogError("[Seamkeep PackAdapter] Failed to instantiate ENV_BedroomPack_Unified prefab.");
                return;
            }
            PrefabUtility.UnpackPrefabInstance(packInstance, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            packInstance.name = "ENV_BedroomPack_Unified";
            packInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            packInstance.transform.localScale = Vector3.one;

            JObject manifest = LoadMaterialManifest(BedroomManifestPath);

            PackAdaptationResult adaptRes = AdaptRoomPack(
                packInstance,
                packName: "BedroomPack",
                scaleMultiplier: 10.0f,
                spawnCanonicalSockets: false,
                auditColliders: false,
                materialManifest: manifest,
                texturesFolder: BedroomTexturesFolder);

            GameObject wrapper = adaptRes.wrapperRoot;
            Physics.SyncTransforms();

            // 4. Calibrate floor strictly to Y = 0.000 and center the open striped play rug horizontally around (0, 0, 0)
            //    so both natural player spawn and SeamkeepMCPDiagnostics open runway sit cleanly on open sunlit floor!
            AlignBedroomFloorAndCenterRug(wrapper, packInstance);
            Physics.SyncTransforms();

            // 5. Ground Pillow_FloorStar to exact 0.000 UU, fit tight colliders & surfaces, wire Bulu (SeamLivingPlushNpc)
            VerifyAndGroundFloorPillows(packInstance);
            FitBedroomPackCollidersAndSurfaces(packInstance, adaptRes);
            WireBuluLivingPlush(packInstance);
            Physics.SyncTransforms();
            AuditPackColliders(packInstance, adaptRes);

            // 6. Measure real artist furniture bounds (in 10x Unity world units!) for lighting, probes & ERD sockets
            Dictionary<string, Bounds> meshBounds = CollectMeshWorldBounds(packInstance);
            AlignCurtainWindDirection(packInstance, meshBounds);
            LogKeyRoomDimensions(meshBounds);

            // 7. Apply verified LookDev_SoftSemiRealism Master Lighting (1 Golden Afternoon mood, shining through REAL window!)
            LightingSettings lightingSettings = EnsureBedroomLightingSettings();
            ConfigureBedroomMasterLighting(lightingSettings, skyboxMat, meshBounds);
            Volume globalVolume = SeamkeepLookDevSetup.SpawnAuthoritativeGlobalPostVolume();
            BuildBedroomProbesAndDust(meshBounds);

            // 8. Spawn strictly 1/1 Main Camera, 1/1 Player_SeamDoll (with SeamInteractionSensor & Foley), 1/1 CM_SeamkeepCamera
            Vector3 dollSpawn = ComputeSafeCenterFloorSpawn(meshBounds);
            Quaternion dollRot = ComputeSpawnFacingTowardWindowAndBed(dollSpawn, meshBounds);

            Vector3 camInitPos = dollSpawn - (dollRot * Vector3.forward) * 3.85f + Vector3.up * 1.90f;
            UnityEngine.Camera mainCam = SeamkeepLookDevSetup.SpawnAuthoritativeMainCamera(camInitPos, dollSpawn + Vector3.up * 1.10f);
            SeamkeepLookDevSetup.SpawnAuthoritativePlayerRig(
                dollSpawn,
                dollRot,
                mainCam.transform,
                globalVolume,
                out _,
                out SeamCameraRigController camRig);

            if (camRig != null)
            {
                // Start camera nicely framed behind doll looking toward the sunlit bed, cosmic wall & window
                SerializedObject rigSo = new SerializedObject(camRig);
                CinemachineOrbitalFollow orb = rigSo.FindProperty("orbitalFollow")?.objectReferenceValue as CinemachineOrbitalFollow;
                if (orb != null)
                {
                    orb.HorizontalAxis.Value = dollRot.eulerAngles.y;
                    EditorUtility.SetDirty(orb);
                }
            }

            // 9. Anchor all 8 canonical ERD Socket types (12 concrete bedroom.* instances) tightly to real artist furniture!
            adaptRes.socketsSpawned = WireCanonicalBedroomSocketsToFurniture(meshBounds);

            Physics.SyncTransforms();

            bool saved = EditorSceneManager.SaveScene(scene, BedroomScenePath);
            if (!saved)
            {
                Debug.LogError($"[Seamkeep PackAdapter] Failed to save '{BedroomScenePath}'.");
                return;
            }

            // 10. Bake Mixed GI + Interior Box-Projected Reflection Probe synchronously
            Lightmapping.lightingSettings = lightingSettings;
            bool baked = Lightmapping.Bake();
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, BedroomScenePath);

            Selection.activeGameObject = null;
            Debug.Log($"[Seamkeep PackAdapter] Integrated & baked '{BedroomScenePath}' (GI Bake={baked}, lightmaps={LightmapSettings.lightmaps.Length}) | {FormatSummary(adaptRes)}");
        }

        // =====================================================================
        // Public Non-Destructive Pack Adaptation API
        // =====================================================================
        public static PackAdaptationResult AdaptRoomPack(
            GameObject selectedRoot,
            string packName,
            float scaleMultiplier = 10.0f,
            bool spawnCanonicalSockets = true,
            bool auditColliders = true,
            JObject materialManifest = null,
            string texturesFolder = null)
        {
            PackAdaptationResult result = new PackAdaptationResult();

            if (selectedRoot == null || !selectedRoot.scene.IsValid())
            {
                Debug.LogError("[Seamkeep PackAdapter] Select a valid scene GameObject root before adapting.");
                return result;
            }

            Shader tactileShader = Shader.Find(TactileEnvShaderName);
            Shader curtainWindShader = Shader.Find(SoftCurtainShaderName);
            Shader urpLitShader = Shader.Find(UrpLitShaderName);
            if (tactileShader == null)
            {
                Debug.LogError($"[Seamkeep PackAdapter] Shader '{TactileEnvShaderName}' not found.");
                return result;
            }

            string cleanPackName = SanitizeFolderName(string.IsNullOrWhiteSpace(packName) ? selectedRoot.name : packName);
            string matFolder = $"{AdaptedPacksBaseFolder}/{cleanPackName}";
            EnsureFolder(matFolder);

            JObject manifestMats = materialManifest?["materials"] as JObject;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Adapt Room Pack '{cleanPackName}' to {scaleMultiplier}x");

            // 1. Non-destructive 10x Toy-Scale container wrapper
            GameObject wrapper;
            string expectedSuffix = $"_{Mathf.RoundToInt(scaleMultiplier)}x_ToyScale";
            if (selectedRoot.transform.parent != null && selectedRoot.transform.parent.name.EndsWith(expectedSuffix, StringComparison.Ordinal))
            {
                wrapper = selectedRoot.transform.parent.gameObject;
                Undo.RecordObject(wrapper.transform, "Update ToyScale Container");
                wrapper.transform.localScale = Vector3.one * scaleMultiplier;
                Undo.RecordObject(selectedRoot.transform, "Reset Pack Child LocalScale");
                selectedRoot.transform.localScale = Vector3.one;
            }
            else
            {
                wrapper = new GameObject($"{selectedRoot.name}{expectedSuffix}");
                Undo.RegisterCreatedObjectUndo(wrapper, "Create ToyScale Container");
                wrapper.transform.SetParent(selectedRoot.transform.parent, worldPositionStays: false);
                wrapper.transform.position = selectedRoot.transform.position;
                wrapper.transform.rotation = selectedRoot.transform.rotation;
                wrapper.transform.localScale = Vector3.one * scaleMultiplier;
                Undo.SetTransformParent(selectedRoot.transform, wrapper.transform, "Wrap Room Pack Root");
                selectedRoot.transform.localPosition = Vector3.zero;
                selectedRoot.transform.localRotation = Quaternion.identity;
                // Critical: Undo.SetTransformParent keeps world scale by setting localScale=1/scaleMultiplier;
                // reset child localScale to (1,1,1) so the wrapper truly applies exact 10x Toy Scale!
                selectedRoot.transform.localScale = Vector3.one;
            }

            result.wrapperRoot = wrapper;

            // 2. Non-destructive material variants mapped onto Seamkeep/TactileEnvironment (+ SoftCurtainWind + URP Lit Transparent Glass)
            EnsureDetailNormalMapImports();
            Dictionary<(Material, bool, bool), Material> adaptedCache = new Dictionary<(Material, bool, bool), Material>();
            Renderer[] renderers = selectedRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;

                bool isWindowGlassObj = rend.name.IndexOf("Window_Glass", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isCurtainObj = rend.name.StartsWith("Curtain_Window", StringComparison.OrdinalIgnoreCase);
                Material[] origMats = rend.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;

                bool anyChanged = false;
                Material[] newMats = new Material[origMats.Length];
                for (int m = 0; m < origMats.Length; m++)
                {
                    Material src = origMats[m];
                    if (src == null)
                    {
                        newMats[m] = null;
                        continue;
                    }

                    var cacheKey = (src, isWindowGlassObj, isCurtainObj);
                    if (!adaptedCache.TryGetValue(cacheKey, out Material variant))
                    {
                        JObject matSpec = manifestMats?[src.name] as JObject;
                        bool isGlass = isWindowGlassObj || (matSpec?["isGlass"]?.ToObject<bool>() ?? false);
                        if (isGlass && urpLitShader != null)
                        {
                            variant = CreateOrUpdateGlassMaterial(src, urpLitShader, matFolder);
                        }
                        else if (isCurtainObj && curtainWindShader != null)
                        {
                            variant = CreateOrUpdateCurtainWindMaterial(src, curtainWindShader, matFolder, matSpec, texturesFolder);
                        }
                        else
                        {
                            variant = CreateOrUpdateAdaptedMaterial(src, tactileShader, matFolder, matSpec, texturesFolder);
                        }
                        adaptedCache[cacheKey] = variant;
                        result.materialsAdapted++;
                    }

                    newMats[m] = variant;
                    if (variant != src) anyChanged = true;
                }

                if (anyChanged)
                {
                    Undo.RecordObject(rend, "Assign Adapted TactileEnvironment Materials");
                    rend.sharedMaterials = newMats;
                }

                // Mark opaque architectural & rigid furniture static for Baked Mixed GI + Reflection Probes;
                // thin wind-displaced cloth (Curtain_Window) MUST have StaticEditorFlags == 0 (no ContributeGI, no BatchingStatic),
                // lightmapIndex = -1, Cast Shadows = Off, Receive Shadows = Off so jagged stripes are 100% impossible!
                bool isPlushMesh = rend.name.StartsWith("Plush_", StringComparison.OrdinalIgnoreCase);

                if (isWindowGlassObj)
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    GameObjectUtility.SetStaticEditorFlags(rend.gameObject, 0);
                }
                else if (isCurtainObj)
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    rend.lightmapIndex = -1;
                    GameObjectUtility.SetStaticEditorFlags(rend.gameObject, 0);
                }
                else if (isPlushMesh)
                {
                    rend.shadowCastingMode = ShadowCastingMode.On;
                    rend.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(rend.gameObject, StaticEditorFlags.ReflectionProbeStatic);
                }
                else
                {
                    rend.shadowCastingMode = ShadowCastingMode.On;
                    rend.receiveShadows = true;
                    GameObjectUtility.SetStaticEditorFlags(
                        rend.gameObject,
                        StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                }

                result.renderersProcessed++;
            }

            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();

            if (auditColliders)
            {
                AuditPackColliders(selectedRoot, result);
            }

            if (spawnCanonicalSockets)
            {
                result.socketsSpawned = SpawnCanonicalBedroomSockets(wrapper.transform);
            }

            EditorSceneManager.MarkSceneDirty(selectedRoot.scene);
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = wrapper;

            Debug.Log($"[Seamkeep PackAdapter] {FormatSummary(result)}");
            return result;
        }

        // =====================================================================
        // Import Configuration (Strict <= 1024px + NormalMaps + Lightmap UVs)
        // =====================================================================
        private static void ConfigureArtistPackImports(string fbxPath, string texturesFolder)
        {
            if (AssetDatabase.IsValidFolder(texturesFolder))
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { texturesFolder });
                for (int i = 0; i < guids.Length; i++)
                {
                    string texPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                    TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                    if (ti == null) continue;

                    string fileName = Path.GetFileName(texPath);
                    bool isNormal = fileName.EndsWith("_N.png", StringComparison.OrdinalIgnoreCase);
                    bool isClamp = fileName.IndexOf("Ombre", StringComparison.OrdinalIgnoreCase) >= 0
                        || fileName.IndexOf("RocketDoodle", StringComparison.OrdinalIgnoreCase) >= 0
                        || fileName.IndexOf("Wall_", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool dirty = false;
                    TextureImporterType desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    if (ti.textureType != desiredType) { ti.textureType = desiredType; dirty = true; }
                    if (ti.sRGBTexture == isNormal) { ti.sRGBTexture = !isNormal; dirty = true; }
                    if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                    if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                    TextureWrapMode desiredWrap = isClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    if (ti.wrapMode != desiredWrap) { ti.wrapMode = desiredWrap; dirty = true; }
                    if (ti.anisoLevel < 4) { ti.anisoLevel = 4; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.Compressed)
                    {
                        ti.textureCompression = TextureImporterCompression.Compressed;
                        dirty = true;
                    }

                    if (dirty) ti.SaveAndReimport();
                }
            }

            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi != null)
            {
                bool dirty = false;
                if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
                if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; dirty = true; }
                if (mi.secondaryUVPackMargin < 8f) { mi.secondaryUVPackMargin = 8f; dirty = true; }
                if (mi.importCameras) { mi.importCameras = false; dirty = true; }
                if (mi.importLights) { mi.importLights = false; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.meshCompression != ModelImporterMeshCompression.Off) { mi.meshCompression = ModelImporterMeshCompression.Off; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }
        }

        private static Material CreateOrUpdateGlassMaterial(Material src, Shader urpLitShader, string matFolder)
        {
            string safeMatName = SanitizeFolderName(src.name);
            string variantPath = $"{matFolder}/MAT_Adapted_{safeMatName}.mat";
            Material dst = AssetDatabase.LoadAssetAtPath<Material>(variantPath);
            if (dst == null)
            {
                dst = new Material(urpLitShader);
                AssetDatabase.CreateAsset(dst, variantPath);
            }
            else if (dst.shader != urpLitShader)
            {
                dst.shader = urpLitShader;
            }

            dst.SetFloat("_Surface", 1f); // Transparent
            dst.SetFloat("_Blend", 0f);   // Alpha
            dst.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            dst.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            dst.SetFloat("_ZWrite", 0f);
            dst.SetFloat("_AlphaClip", 0f);
            dst.SetFloat("_Cull", 0f); // Double-sided subtle glass reflection
            dst.SetColor("_BaseColor", new Color(0.88f, 0.95f, 1.00f, 0.14f));
            dst.SetFloat("_Metallic", 0.0f);
            dst.SetFloat("_Smoothness", 0.94f);
            dst.SetFloat("_EnvironmentReflections", 1f);
            dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            dst.DisableKeyword("_ALPHATEST_ON");
            dst.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            dst.SetOverrideTag("RenderType", "Transparent");
            dst.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static Material CreateOrUpdateCurtainWindMaterial(
            Material src,
            Shader curtainWindShader,
            string matFolder,
            JObject matSpec,
            string texturesFolder)
        {
            string safeMatName = SanitizeFolderName(src.name);
            string variantPath = $"{matFolder}/MAT_Adapted_{safeMatName}.mat";
            Material dst = AssetDatabase.LoadAssetAtPath<Material>(variantPath);
            if (dst == null)
            {
                dst = new Material(curtainWindShader);
                AssetDatabase.CreateAsset(dst, variantPath);
            }
            else if (dst.shader != curtainWindShader)
            {
                dst.shader = curtainWindShader;
            }

            Texture baseMap = TryLoadManifestTex(matSpec, "baseMap", texturesFolder)
                ?? TryGetTex(src, "_BaseMap")
                ?? TryGetTex(src, "_MainTex");
            Color baseColor = Color.white;
            if (matSpec?["baseColorSrgb"] is JArray colArr && colArr.Count >= 3)
            {
                baseColor = new Color(colArr[0].ToObject<float>(), colArr[1].ToObject<float>(), colArr[2].ToObject<float>(), 1f);
            }

            dst.SetTexture("_BaseMap", baseMap);
            dst.SetColor("_BaseColor", baseColor);
            dst.SetFloat("_Smoothness", 0.14f);
            dst.SetColor("_TranslucencyTint", new Color(1.00f, 0.84f, 0.54f, 1.0f));
            dst.SetFloat("_TranslucencyStrength", 0.92f);
            dst.SetFloat("_WindAmplitude", 0.45f);
            dst.SetFloat("_WindSpeed", 1.15f);
            dst.SetFloat("_WindDirX", 1.0f);
            dst.SetFloat("_WindDirZ", 0.0f);

            Texture2D fabricDetail = LoadDetailNormalMap("T_Detail_WovenFabric_N.png");
            if (fabricDetail != null)
            {
                dst.SetTexture("_DetailNormalMap", fabricDetail);
                dst.SetFloat("_DetailTiling", 24.0f);
                dst.SetFloat("_DetailNormalScale", 0.65f);
                dst.SetFloat("_UseDetailNormal", 1.0f);
                dst.EnableKeyword("_DETAIL_NORMAL");
            }
            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static void EnsureDetailNormalMapImports()
        {
            if (!AssetDatabase.IsValidFolder(DetailMapsFolder)) return;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { DetailMapsFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string texPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (ti.maxTextureSize != 512) { ti.maxTextureSize = 512; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static Texture2D LoadDetailNormalMap(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{DetailMapsFolder}/{fileName}");
        }

        private static Material CreateOrUpdateAdaptedMaterial(
            Material src,
            Shader tactileShader,
            string matFolder,
            JObject matSpec = null,
            string texturesFolder = null)
        {
            string safeMatName = SanitizeFolderName(src.name);
            string variantPath = $"{matFolder}/MAT_Adapted_{safeMatName}.mat";

            Material dst = AssetDatabase.LoadAssetAtPath<Material>(variantPath);
            if (dst == null)
            {
                dst = new Material(tactileShader);
                AssetDatabase.CreateAsset(dst, variantPath);
            }
            else if (dst.shader != tactileShader)
            {
                dst.shader = tactileShader;
            }

            // Resolve BaseMap, Tiling & Color (Manifest overrides raw FBX defaults where Blender Mapping/ColorRamp existed!)
            Texture baseMap = TryLoadManifestTex(matSpec, "baseMap", texturesFolder)
                ?? TryGetTex(src, "_BaseMap")
                ?? TryGetTex(src, "_MainTex");

            Vector2 tiling = src.HasProperty("_BaseMap") ? src.GetTextureScale("_BaseMap")
                : (src.HasProperty("_MainTex") ? src.GetTextureScale("_MainTex") : Vector2.one);
            Vector2 offset = src.HasProperty("_BaseMap") ? src.GetTextureOffset("_BaseMap")
                : (src.HasProperty("_MainTex") ? src.GetTextureOffset("_MainTex") : Vector2.zero);
            if (matSpec?["tiling"] is JArray tileArr && tileArr.Count >= 2)
            {
                tiling = new Vector2(tileArr[0].ToObject<float>(), tileArr[1].ToObject<float>());
            }

            Color baseColor = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
            if (matSpec?["baseColorSrgb"] is JArray colArr && colArr.Count >= 3)
            {
                baseColor = new Color(colArr[0].ToObject<float>(), colArr[1].ToObject<float>(), colArr[2].ToObject<float>(), 1f);
            }

            dst.SetTexture("_BaseMap", baseMap);
            dst.SetTextureScale("_BaseMap", tiling);
            dst.SetTextureOffset("_BaseMap", offset);
            dst.SetColor("_BaseColor", baseColor);

            // Normal Map (balanced for crisp 14cm relief without dark decimated cloth creases!)
            Texture bumpMap = TryLoadManifestTex(matSpec, "normalMap", texturesFolder) ?? TryGetTex(src, "_BumpMap");
            float bumpScale = matSpec?["bumpScale"] != null
                ? Mathf.Clamp(matSpec["bumpScale"].ToObject<float>() * 1.35f, 0.35f, 0.72f)
                : (src.HasProperty("_BumpScale") ? Mathf.Clamp(src.GetFloat("_BumpScale") * 1.25f, 0.35f, 0.72f) : 0.48f);
            if (bumpMap != null)
            {
                dst.SetTexture("_BumpMap", bumpMap);
                dst.SetFloat("_BumpScale", bumpScale);
                dst.SetFloat("_UseNormalMap", 1f);
                dst.EnableKeyword("_NORMALMAP");
            }
            else
            {
                dst.SetTexture("_BumpMap", null);
                dst.SetFloat("_BumpScale", 0f);
                dst.SetFloat("_UseNormalMap", 0f);
                dst.DisableKeyword("_NORMALMAP");
            }

            // Metallic / Smoothness Map & Scalars
            Texture mgMap = TryGetTex(src, "_MetallicGlossMap");
            float metallic = matSpec?["metallic"] != null
                ? Mathf.Clamp01(matSpec["metallic"].ToObject<float>())
                : (src.HasProperty("_Metallic") ? Mathf.Clamp01(src.GetFloat("_Metallic")) : 0f);

            float smoothness;
            if (matSpec?["roughness"] != null)
            {
                smoothness = Mathf.Clamp01(1.0f - matSpec["roughness"].ToObject<float>());
            }
            else
            {
                smoothness = src.HasProperty("_Smoothness") ? Mathf.Clamp01(src.GetFloat("_Smoothness"))
                    : (src.HasProperty("_Glossiness") ? Mathf.Clamp01(src.GetFloat("_Glossiness")) : 0.38f);
            }

            if (mgMap != null)
            {
                dst.SetTexture("_MetallicGlossMap", mgMap);
                dst.SetFloat("_UseMetallicGlossMap", 1f);
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                dst.SetTexture("_MetallicGlossMap", null);
                dst.SetFloat("_UseMetallicGlossMap", 0f);
                dst.DisableKeyword("_METALLICSPECGLOSSMAP");
            }
            dst.SetFloat("_Metallic", metallic);
            dst.SetFloat("_Smoothness", smoothness);

            // Occlusion Map
            Texture occMap = TryGetTex(src, "_OcclusionMap");
            float occStrength = src.HasProperty("_OcclusionStrength") ? Mathf.Clamp01(src.GetFloat("_OcclusionStrength")) : 1f;
            if (occMap != null)
            {
                dst.SetTexture("_OcclusionMap", occMap);
                dst.SetFloat("_OcclusionStrength", occStrength);
                dst.SetFloat("_UseOcclusionMap", 1f);
                dst.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                dst.SetTexture("_OcclusionMap", null);
                dst.SetFloat("_OcclusionStrength", 1f);
                dst.SetFloat("_UseOcclusionMap", 0f);
                dst.DisableKeyword("_OCCLUSIONMAP");
            }

            // Emission (preserves glowing wall astronaut/stars/bed LED & ceiling downlights for Baked GI!)
            Color emission = Color.black;
            if (matSpec?["emissionColor"] is JArray emiArr && emiArr.Count >= 3)
            {
                float emiInt = matSpec["emissionIntensity"]?.ToObject<float>() ?? 1.0f;
                emission = new Color(
                    emiArr[0].ToObject<float>() * emiInt,
                    emiArr[1].ToObject<float>() * emiInt,
                    emiArr[2].ToObject<float>() * emiInt,
                    1f);
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            dst.SetColor("_EmissionColor", emission);

            // 14cm Miniature High-Frequency Micro-Detail Normal + Roughness Tiling (Fabric Weave / Wood Grain / Wall Plaster)
            string nLower = safeMatName.ToLowerInvariant();
            bool isFabric = (matSpec?["isPlushCloth"]?.ToObject<bool>() ?? false)
                || nLower.Contains("rug") || nLower.Contains("duvet") || nLower.Contains("pillow")
                || nLower.Contains("plush") || nLower.Contains("fabric") || nLower.Contains("mattress")
                || nLower.Contains("bunny") || nLower.Contains("curtain");
            bool isWallPlaster = nLower.Contains("wall") || nLower.Contains("ceiling") || nLower.Contains("plaster");
            bool isWood = !isWallPlaster && (string.Equals(matSpec?["surfaceKind"]?.ToString(), "Wood", StringComparison.OrdinalIgnoreCase)
                || nLower.Contains("wood") || nLower.Contains("oak") || nLower.Contains("beech")
                || nLower.Contains("floor") || nLower.Contains("furniture") || nLower.Contains("bed_frame")
                || nLower.Contains("bench") || nLower.Contains("cabinet") || nLower.Contains("wardrobe"));

            Texture2D detailNormal = null;
            float detailTiling = 20.0f;
            float detailScale = 0.65f;
            float detailRoughVar = 0.14f;
            bool isPaintedFurniture = nLower.Contains("cabinet") || nLower.Contains("wardrobe") || nLower.Contains("blue") && !isFabric;
            if (isFabric)
            {
                detailNormal = LoadDetailNormalMap("T_Detail_WovenFabric_N.png");
                detailTiling = nLower.Contains("rug") ? 26.0f : (nLower.Contains("plush") || nLower.Contains("bunny") ? 30.0f : 24.0f);
                detailScale = nLower.Contains("rug") ? 0.90f : 0.78f;
                detailRoughVar = 0.14f;
            }
            else if (isWood)
            {
                detailNormal = LoadDetailNormalMap("T_Detail_WoodGrain_N.png");
                detailTiling = nLower.Contains("floor") ? 18.0f : 22.0f;
                detailScale = isPaintedFurniture ? 0.32f : 0.62f;
                detailRoughVar = isPaintedFurniture ? 0.10f : 0.16f;
            }
            else if (isWallPlaster)
            {
                detailNormal = LoadDetailNormalMap("T_Detail_PlasterMatte_N.png");
                detailTiling = 18.0f;
                detailScale = 0.38f;
                detailRoughVar = 0.08f;
            }

            if (detailNormal != null)
            {
                dst.SetTexture("_DetailNormalMap", detailNormal);
                dst.SetFloat("_DetailTiling", detailTiling);
                dst.SetFloat("_DetailNormalScale", detailScale);
                dst.SetFloat("_DetailRoughnessVar", detailRoughVar);
                dst.SetFloat("_UseDetailNormal", 1.0f);
                dst.EnableKeyword("_DETAIL_NORMAL");
            }
            else
            {
                dst.SetTexture("_DetailNormalMap", null);
                dst.SetFloat("_UseDetailNormal", 0.0f);
                dst.DisableKeyword("_DETAIL_NORMAL");
            }

            // Subtle 14 cm doll-scale tactile macro/micro breakup (preserves artist UVs; silky satin on painted drawers/walls!)
            dst.SetFloat("_UseWorldSpaceUV", 0f);
            dst.DisableKeyword("_WORLD_SPACE_UV");
            dst.SetFloat("_MacroScale", isFabric ? 0.45f : 0.24f);
            dst.SetFloat("_MacroRoughnessVar", isFabric ? 0.055f : (isWood ? 0.085f : 0.045f));
            dst.SetFloat("_MacroAlbedoVar", isFabric ? 0.025f : (isWood ? 0.030f : 0.015f));
            dst.SetFloat("_MicroGrainScale", isFabric ? 34.0f : (isWood ? 24.0f : 30.0f));
            dst.SetFloat("_MicroNormalStrength", isFabric ? 0.068f : (isWood ? 0.032f : 0.016f));
            dst.SetColor("_AmbientBounceTint", isWood ? new Color(0.95f, 0.90f, 0.84f, 1f) : new Color(0.84f, 0.90f, 1.00f, 1f));
            dst.SetFloat("_AmbientBounceStrength", isFabric ? 0.24f : 0.20f);
            dst.SetFloat("_WarmHighlightBoost", isWood ? 0.24f : (isFabric ? 0.06f : 0.14f));

            EditorUtility.SetDirty(dst);
            return dst;
        }

        // =====================================================================
        // Bedroom 10x Grounding, Centering & Collider / SurfaceTag Fitting
        // =====================================================================
        private static void AlignBedroomFloorAndCenterRug(GameObject wrapper, GameObject packRoot)
        {
            Renderer floorRend = FindRendererByName(packRoot, "Floor_OakPlanks");
            Renderer rugRend = FindRendererByName(packRoot, "Rug_StripedCenter");

            float floorTopY = floorRend != null ? floorRend.bounds.max.y : 0f;
            Vector3 offset = new Vector3(0f, -floorTopY, 0f);

            if (rugRend != null)
            {
                // Center the open unobstructed half of the striped rug around (0, 0, 0)
                // (shifted slightly away from the floor cushions so (-2.5,0,-1.5)..(+3.5,0,-1.5) is wide-open!)
                Bounds rb = rugRend.bounds;
                Vector3 openCenter = rb.center;
                Renderer starPillow = FindRendererByName(packRoot, "Pillow_FloorStar");
                if (starPillow != null)
                {
                    Vector3 awayFromStar = HorizontalDir(starPillow.bounds.center, rb.center);
                    openCenter += awayFromStar * 1.5f;
                }
                offset.x = -openCenter.x;
                offset.z = -openCenter.z;
            }

            wrapper.transform.position += offset;
            Physics.SyncTransforms();

            if (floorRend != null)
            {
                Debug.Log($"[Seamkeep PackAdapter] Aligned Floor_OakPlanks top strictly to Y = {floorRend.bounds.max.y:F4}, size={floorRend.bounds.size:F2} (offset={offset:F3}).");
            }
        }

        private static void FitBedroomPackCollidersAndSurfaces(GameObject packRoot, PackAdaptationResult res)
        {
            MeshFilter[] filters = packRoot.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer rend = mf.GetComponent<Renderer>();
                if (rend == null || !rend.enabled) continue;

                // Remove any stale colliders before fitting exact ones
                Collider[] oldCols = mf.GetComponents<Collider>();
                for (int c = 0; c < oldCols.Length; c++)
                {
                    UnityEngine.Object.DestroyImmediate(oldCols[c]);
                }

                string n = mf.name;
                bool skipCollider = n.StartsWith("Decor_Wall", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Wall_WainscotLed", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Ceiling_Recessed", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Shelf_Recessed", StringComparison.OrdinalIgnoreCase);

                if (skipCollider) continue;

                if (string.Equals(n, "Floor_OakPlanks", StringComparison.OrdinalIgnoreCase))
                {
                    BoxCollider box = mf.gameObject.AddComponent<BoxCollider>();
                    Bounds lb = mf.sharedMesh.bounds;
                    box.center = lb.center;
                    box.size = lb.size;
                    AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Wood);
                    res.collidersFitted++;
                    res.surfaceTagsAttached++;
                }
                else if (string.Equals(n, "Rug_StripedCenter", StringComparison.OrdinalIgnoreCase))
                {
                    // Phase 4R-2.8 Root Fix: Rug_StripedCenter is rotated -90 X (Blender Z-up -> Unity Y-up),
                    // so local Z (NOT local Y!) is world height (~0.0129 * 10 = 0.1292 UU <= 0.20 UU).
                    // Use exact full local mesh bounds so the collider covers 100% of the rug footprint AND sits
                    // strictly flush with MeshRenderer.bounds.max.y (ZERO sinking boots!).
                    BoxCollider box = mf.gameObject.AddComponent<BoxCollider>();
                    Bounds lb = mf.sharedMesh.bounds;
                    box.center = lb.center;
                    box.size = lb.size;
                    AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Rug);
                    res.collidersFitted++;
                    res.surfaceTagsAttached++;
                }
                else if (string.Equals(n, "Wall_MainNorthEast", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Wall_EnclosureSouthWest", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Window_Frame", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Curtain_Window", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_FrameMain", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_Drawer_Ajar", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_Drawer_AjarTray", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_Hideout_CeilingSoffit", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_Duvet", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Bed_Mattress", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Bed_Pillow", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Pillow_Floor", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Plush_BlueBunny", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Stool_RoundBlue", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Shelf_OpenTower", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(n, "Wardrobe_SideNiche", StringComparison.OrdinalIgnoreCase))
                {
                    // Exact concave MeshCollider for walls with window cutout, ajar-drawer hideout tray, open shelves, curved pillows, duvet & plush!
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    res.collidersFitted++;

                    if (n.StartsWith("Bed_Duvet") || n.StartsWith("Bed_Mattress") || n.StartsWith("Bed_Pillow")
                        || n.StartsWith("Pillow_Floor") || n.StartsWith("Plush_") || n.StartsWith("Curtain_"))
                    {
                        AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Cloth);
                        res.surfaceTagsAttached++;
                    }
                    else if (n.StartsWith("Stool_") || n.StartsWith("Shelf_") || n.StartsWith("Wardrobe_")
                        || n.StartsWith("Bed_Drawer_") || n.StartsWith("Bed_Hideout"))
                    {
                        AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Wood);
                        res.surfaceTagsAttached++;
                    }
                }
                else
                {
                    // Tight exact-bounds BoxCollider for architectural trim, window sill, bench/desk, bed frame, books, boxes
                    BoxCollider box = mf.gameObject.AddComponent<BoxCollider>();
                    Bounds lb = mf.sharedMesh.bounds;
                    box.center = lb.center;
                    box.size = new Vector3(
                        Mathf.Max(lb.size.x, 0.004f),
                        Mathf.Max(lb.size.y, 0.004f),
                        Mathf.Max(lb.size.z, 0.004f));
                    res.collidersFitted++;

                    if (n.StartsWith("Prop_Book"))
                    {
                        AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Paper);
                        res.surfaceTagsAttached++;
                    }
                    else if (n.StartsWith("Bench_") || n.StartsWith("Window_Sill") || n.StartsWith("Bed_Frame")
                        || n.StartsWith("Bed_Hideout") || n.StartsWith("Wardrobe_") || n.StartsWith("Shelf_"))
                    {
                        AttachSurfaceTag(mf.gameObject, SeamSurfaceKind.Wood);
                        res.surfaceTagsAttached++;
                    }
                }
            }
        }

        private static void VerifyAndGroundFloorPillows(GameObject packRoot)
        {
            Renderer rugRend = FindRendererByName(packRoot, "Rug_StripedCenter");
            Renderer floorRend = FindRendererByName(packRoot, "Floor_OakPlanks");
            float floorY = floorRend != null ? floorRend.bounds.max.y : 0f;
            float rugTopY = rugRend != null ? rugRend.bounds.max.y : floorY;
            Bounds rugB = rugRend != null ? rugRend.bounds : new Bounds(Vector3.zero, Vector3.zero);

            string[] pillowNames = { "Pillow_FloorStar", "Pillow_Floor_01", "Pillow_Floor_02" };
            for (int i = 0; i < pillowNames.Length; i++)
            {
                Renderer r = FindRendererByName(packRoot, pillowNames[i]);
                if (r == null) continue;
                Bounds pb = r.bounds;
                bool overRug = rugRend != null
                    && pb.center.x >= rugB.min.x && pb.center.x <= rugB.max.x
                    && pb.center.z >= rugB.min.z && pb.center.z <= rugB.max.z;
                float supportY = overRug ? rugTopY : floorY;
                float gap = pb.min.y - supportY;
                if (Mathf.Abs(gap) > 0.001f)
                {
                    r.transform.position += new Vector3(0f, -gap, 0f);
                }
                Debug.Log($"[Seamkeep PackAdapter] Grounded {pillowNames[i]} flush to supportY={supportY:F3} (was gap={gap:F4} UU, now 0.000 UU).");
            }
        }

        private static void WireBuluLivingPlush(GameObject packRoot)
        {
            Renderer bodyRend = FindRendererByName(packRoot, "Plush_BlueBunny_Body");
            if (bodyRend == null) return;

            Bounds bodyB = bodyRend.bounds;
            GameObject buluPivot = new GameObject("Bulu_LivingPlush");
            buluPivot.transform.SetParent(packRoot.transform, worldPositionStays: false);
            buluPivot.transform.position = new Vector3(bodyB.center.x, bodyB.min.y, bodyB.center.z);
            buluPivot.transform.rotation = Quaternion.identity;

            Transform eyeL = null;
            Transform eyeR = null;
            List<Transform> plushParts = new List<Transform>();
            for (int i = 0; i < packRoot.transform.childCount; i++)
            {
                Transform c = packRoot.transform.GetChild(i);
                if (c != null && c.name.StartsWith("Plush_BlueBunny", StringComparison.OrdinalIgnoreCase))
                {
                    plushParts.Add(c);
                }
            }

            for (int i = 0; i < plushParts.Count; i++)
            {
                Transform part = plushParts[i];
                part.SetParent(buluPivot.transform, worldPositionStays: true);
                if (part.name.IndexOf("EyeL", StringComparison.OrdinalIgnoreCase) >= 0) eyeL = part;
                else if (part.name.IndexOf("EyeR", StringComparison.OrdinalIgnoreCase) >= 0) eyeR = part;
            }

            SeamLivingPlushNpc npc = buluPivot.AddComponent<SeamLivingPlushNpc>();
            npc.ConfigureSubParts(eyeL, eyeR);
            EditorUtility.SetDirty(npc);
            Debug.Log($"[Seamkeep PackAdapter] Wired SeamLivingPlushNpc on Bulu_LivingPlush ({plushParts.Count} parts, EyeL={eyeL != null}, EyeR={eyeR != null}).");
        }

        private static void AlignCurtainWindDirection(GameObject packRoot, Dictionary<string, Bounds> meshBounds)
        {
            Renderer curtainRend = FindRendererByName(packRoot, "Curtain_Window");
            if (curtainRend == null || curtainRend.sharedMaterial == null) return;
            Material mat = curtainRend.sharedMaterial;

            // Enforce ZERO static flags, lightmapIndex = -1, Cast/Receive Shadows Off
            curtainRend.shadowCastingMode = ShadowCastingMode.Off;
            curtainRend.receiveShadows = false;
            curtainRend.lightmapIndex = -1;
            GameObjectUtility.SetStaticEditorFlags(curtainRend.gameObject, 0);

            Bounds cb = curtainRend.bounds;
            if (mat.HasProperty("_PinTopY")) mat.SetFloat("_PinTopY", cb.max.y);
            if (mat.HasProperty("_PinBottomY")) mat.SetFloat("_PinBottomY", cb.min.y);
            if (mat.HasProperty("_WindAmplitude")) mat.SetFloat("_WindAmplitude", 0.45f);
            if (mat.HasProperty("_WindSpeed")) mat.SetFloat("_WindSpeed", 1.15f);

            if (mat.HasProperty("_WindDirX"))
            {
                Vector3 winCenter = meshBounds.TryGetValue("Window_Frame", out Bounds wb) ? wb.center : cb.center;
                Vector3 rugCenter = meshBounds.TryGetValue("Rug_StripedCenter", out Bounds rb) ? rb.center : Vector3.zero;
                Vector3 inward = HorizontalDir(winCenter, rugCenter);
                mat.SetFloat("_WindDirX", inward.x);
                mat.SetFloat("_WindDirZ", inward.z);
            }
            EditorUtility.SetDirty(mat);
        }

        private static void AttachSurfaceTag(GameObject go, SeamSurfaceKind kind)
        {
            SeamSurfaceTag tag = go.GetComponent<SeamSurfaceTag>() ?? go.AddComponent<SeamSurfaceTag>();
            SerializedObject so = new SerializedObject(tag);
            so.FindProperty("surfaceKind").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // Verified LookDev_SoftSemiRealism Master Lighting (1 Golden Afternoon Mood)
        // =====================================================================
        private static LightingSettings EnsureBedroomLightingSettings()
        {
            EnsureFolder("Assets/_Project/Seamkeep/Settings");
            LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(BedroomLightingSettingsPath);
            if (ls == null)
            {
                ls = new LightingSettings();
                AssetDatabase.CreateAsset(ls, BedroomLightingSettingsPath);
            }

            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.lightmapMaxSize = 1024;
            ls.lightmapResolution = 12f;
            ls.lightmapPadding = 6;
            ls.directSampleCount = 64;
            ls.indirectSampleCount = 256;
            ls.environmentSampleCount = 128;
            ls.maxBounces = 4;
            ls.ao = true;
            ls.aoMaxDistance = 0.75f;
            ls.aoExponentDirect = 0.22f;
            ls.aoExponentIndirect = 0.60f;
            ls.lightmapCompression = LightmapCompression.NormalQuality;
            EditorUtility.SetDirty(ls);
            return ls;
        }

        private static void ConfigureBedroomMasterLighting(
            LightingSettings lightingSettings,
            Material skyboxMat,
            Dictionary<string, Bounds> meshBounds)
        {
            Lightmapping.lightingSettings = lightingSettings;
            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            // Phase 4R-2.8 Dramatic Warm Sunlit Pool vs Cool-Slate Shadow Depth (0.34-0.40 range)
            RenderSettings.ambientIntensity = 0.36f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.85f;
            RenderSettings.reflectionBounces = 2;
            RenderSettings.fog = false;

            GameObject lightRoot = new GameObject("Bedroom_MasterLighting");

            // Compute exact window & rug centers for subtle bounce & hideout accent
            Vector3 winCenter = meshBounds.TryGetValue("Window_Frame", out Bounds wb) ? wb.center : new Vector3(-15.5f, 19f, -3.5f);
            Vector3 rugCenter = meshBounds.TryGetValue("Rug_StripedCenter", out Bounds rb)
                ? rb.center
                : Vector3.zero;
            Vector3 bedCenter = meshBounds.TryGetValue("Bed_Duvet", out Bounds bb)
                ? bb.center
                : new Vector3(0f, 5f, -15f);

            // 1 Directional Shadow Light ONLY (Strictly 1 dir + 0 local shadow casters!)
            // Angled directly through Window_Frame (Y=10..28 on -X wall) at pitch=45.5, yaw=94 so a bright,
            // crisp golden sunlit pool + window sill/mullion shadows cut dramatically across the oak planks, rug, doll & bed!
            GameObject sunGo = new GameObject("Sun_GoldenAfternoon_Key");
            sunGo.transform.SetParent(lightRoot.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(45.5f, 94.0f, 0.0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.000f, 0.906f, 0.737f); // Bright Warm Golden Afternoon Sunlight (#FFE7BC)
            sun.intensity = 4.45f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.shadowBias = 0.022f;
            sun.shadowNormalBias = 0.18f;
            RenderSettings.sun = sun;

            // Ultra-subtle Cool Indigo Sky Bounce near window (0.18 — never flattens shadows!)
            GameObject bounceGo = new GameObject("Fill_WindowSkyBounce_NoShadow");
            bounceGo.transform.SetParent(lightRoot.transform, false);
            Vector3 inwardFromWin = HorizontalDir(winCenter, rugCenter);
            bounceGo.transform.position = winCenter + inwardFromWin * 5.0f + Vector3.down * 3.0f;
            Light bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Point;
            bounce.lightmapBakeType = LightmapBakeType.Mixed;
            bounce.color = new Color(0.471f, 0.537f, 0.651f); // Cool Indigo Sky Shadow (#7889A6)
            bounce.intensity = 0.18f;
            bounce.range = 24.0f;
            bounce.shadows = LightShadows.None;

            // Warm Amber Sanctuary Glow inside the Ajar-Drawer "MARKAS RAHASIA" Hideout (0 extra shadow casters!)
            Vector3 drawerGlowPos;
            if (meshBounds.TryGetValue("Bed_Drawer_AjarTray", out Bounds trayB))
            {
                drawerGlowPos = new Vector3(trayB.center.x, trayB.min.y + 1.15f, trayB.center.z - 0.8f);
            }
            else
            {
                drawerGlowPos = new Vector3(bedCenter.x, 1.3f, bedCenter.z) + HorizontalDir(bedCenter, rugCenter) * 4.0f;
            }

            GameObject drawerGlowGo = new GameObject("Light_MarkasRahasia_AmberGlow");
            drawerGlowGo.transform.SetParent(lightRoot.transform, false);
            drawerGlowGo.transform.position = drawerGlowPos;
            Light drawerGlow = drawerGlowGo.AddComponent<Light>();
            drawerGlow.type = LightType.Point;
            drawerGlow.lightmapBakeType = LightmapBakeType.Mixed;
            drawerGlow.color = new Color(1.000f, 0.702f, 0.278f); // Cozy warm amber hideout lantern glow (#FFB347)
            drawerGlow.intensity = 2.45f;
            drawerGlow.range = 9.0f;
            drawerGlow.shadows = LightShadows.None;

            Debug.Log($"[Seamkeep PackAdapter] Applied Phase 4R-2.8 Dramatic Sunlit Pool Lighting (ambient=0.36, Sun=#FFE7BC @4.45 rot=(45.5,94,0) shadowStr=0.82, SkyFill=0.18, DrawerAmberGlow={drawerGlowPos:F1}).");
        }

        private static void BuildBedroomProbesAndDust(Dictionary<string, Bounds> meshBounds)
        {
            Bounds floorB = meshBounds.TryGetValue("Floor_OakPlanks", out Bounds fb)
                ? fb
                : new Bounds(Vector3.zero, new Vector3(40f, 0.2f, 40f));
            Bounds ceilB = meshBounds.TryGetValue("Ceiling_Main", out Bounds cb)
                ? cb
                : new Bounds(new Vector3(floorB.center.x, 28f, floorB.center.z), new Vector3(40f, 0.5f, 40f));

            float minX = floorB.min.x + 2.2f;
            float maxX = floorB.max.x - 2.2f;
            float minZ = floorB.min.z + 2.2f;
            float maxZ = floorB.max.z - 2.2f;
            float ceilY = Mathf.Max(20f, ceilB.min.y);

            GameObject probesRoot = new GameObject("Bedroom_Probes");

            // Dense 3D LightProbeGroup across Y = 0.7, 2.5, 5.5, 11.0 so SK_SeamDoll always catches warm bounce & highlights!
            GameObject lpgGo = new GameObject("Bedroom_LightProbeGroup");
            lpgGo.transform.SetParent(probesRoot.transform, false);
            LightProbeGroup lpg = lpgGo.AddComponent<LightProbeGroup>();
            List<Vector3> pts = new List<Vector3>();
            float[] ys = { 0.7f, 2.5f, 5.5f, 11.0f };
            const int nx = 7;
            const int nz = 7;
            for (int yi = 0; yi < ys.Length; yi++)
            {
                for (int zi = 0; zi < nz; zi++)
                {
                    float z = Mathf.Lerp(minZ, maxZ, zi / (float)(nz - 1));
                    for (int xi = 0; xi < nx; xi++)
                    {
                        float x = Mathf.Lerp(minX, maxX, xi / (float)(nx - 1));
                        pts.Add(new Vector3(x, ys[yi], z));
                    }
                }
            }
            lpg.probePositions = pts.ToArray();

            // 1 Interior Box-Projected ReflectionProbe spanning exact bedroom interior
            GameObject rpGo = new GameObject("Bedroom_ReflectionProbe");
            rpGo.transform.SetParent(probesRoot.transform, false);
            rpGo.transform.position = new Vector3(floorB.center.x, ceilY * 0.45f, floorB.center.z);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.boxProjection = true;
            rp.size = new Vector3(floorB.size.x + 1.0f, ceilY + 1.0f, floorB.size.z + 1.0f);
            rp.resolution = 256;
            rp.hdr = true;
            rp.intensity = 1.0f;
            rp.clearFlags = ReflectionProbeClearFlags.Skybox;

            // Sunlit floating dust motes streaming inside the window sunbeam!
            Vector3 dustCenter = meshBounds.TryGetValue("Rug_StripedCenter", out Bounds rb)
                ? new Vector3(rb.center.x + 2.0f, 5.0f, rb.center.z + 1.5f)
                : new Vector3(2.0f, 5.0f, 1.5f);
            SeamkeepLookDevSetup.SpawnAuthoritativeDustMotes(dustCenter, new Vector3(16f, 8f, 14f));
        }

        // =====================================================================
        // Anchor All 8 Canonical ERD Socket Types (12 bedroom.* Instances) to Real Furniture!
        // =====================================================================
        private static int WireCanonicalBedroomSocketsToFurniture(Dictionary<string, Bounds> b)
        {
            GameObject existing = GameObject.Find("SEAMKEEP_ERD_Sockets");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            GameObject root = new GameObject("SEAMKEEP_ERD_Sockets");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            Bounds floorB = GetBoundsOrDefault(b, "Floor_OakPlanks", new Bounds(Vector3.zero, new Vector3(40f, 0.2f, 40f)));
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.1f, 14f)));
            Bounds bedFrameB = GetBoundsOrDefault(b, "Bed_FrameMain", new Bounds(new Vector3(0f, 1.7f, 12f), new Vector3(18f, 3.5f, 10f)));
            Bounds bunnyB = GetBoundsOrDefault(b, "Plush_BlueBunny_Body", new Bounds(new Vector3(-7f, 2.5f, 8f), new Vector3(4f, 5f, 4f)));
            Bounds curtainB = GetBoundsOrDefault(b, "Curtain_Window", new Bounds(new Vector3(14f, 18f, 6f), new Vector3(2.5f, 17f, 9f)));
            Bounds rodB = GetBoundsOrDefault(b, "Curtain_Rod", new Bounds(new Vector3(14f, 26.8f, 0f), new Vector3(0.4f, 0.4f, 24f)));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(14f, 9.8f, 0f), new Vector3(3f, 0.5f, 24f)));
            Bounds benchB = GetBoundsOrDefault(b, "Bench_KidsDesk", new Bounds(new Vector3(10f, 2.0f, -10f), new Vector3(6.5f, 4.1f, 12f)));
            Bounds shelfB = GetBoundsOrDefault(b, "Shelf_OpenTower", new Bounds(new Vector3(-12f, 14f, -4f), new Vector3(5f, 28f, 3f)));
            Bounds wardrobeB = GetBoundsOrDefault(b, "Wardrobe_RocketPanel", new Bounds(new Vector3(-12f, 14f, 2f), new Vector3(5f, 28f, 12f)));
            Bounds upperBridgeB = GetBoundsOrDefault(b, "Wardrobe_UpperBridge", new Bounds(new Vector3(-12f, 26f, 12f), new Vector3(5f, 4f, 9f)));
            Bounds stoolB = GetBoundsOrDefault(b, "Stool_RoundBlue", new Bounds(new Vector3(-11f, 2.1f, -14f), new Vector3(5f, 4.2f, 5f)));

            // Compute inward direction from bed/window/wall toward open rug center cleanly (works for any FBX axis mapping!)
            Vector3 rugCenter = new Vector3(rugB.center.x, 0f, rugB.center.z);
            Vector3 fromBedToRug = HorizontalDir(bedFrameB.center, rugCenter);
            Vector3 fromWinToRug = HorizontalDir(sillB.center, rugCenter);
            Vector3 fromWardrobeToRug = HorizontalDir(wardrobeB.center, rugCenter);

            int spawned = 0;

            // 1. PF_Socket_StitchPoint (2)
            //    a) bedroom.stitch.fort_flap — cozy bedside/under-bed drawer & bunny fabric corner (floor-reachable!)
            Vector3 fortFlapPos = new Vector3(
                Mathf.Lerp(bunnyB.center.x, bedFrameB.center.x, 0.35f),
                0.05f,
                Mathf.Lerp(bunnyB.center.z, bedFrameB.center.z, 0.35f)) + fromBedToRug * 3.8f;
            fortFlapPos = ClampInsideFloor(fortFlapPos, floorB, 2.2f);
            SpawnSocket(root.transform, "PF_Socket_StitchPoint", "Socket_Stitch_FortFlap", "bedroom.stitch.fort_flap",
                fortFlapPos, Quaternion.LookRotation(fromBedToRug, Vector3.up), ref spawned);

            //    b) bedroom.stitch.curtain_hem — bottom hem of the sunlit window curtain above sill
            Vector3 curtainHemPos = new Vector3(curtainB.center.x, curtainB.min.y + 0.35f, curtainB.center.z) + fromWinToRug * 0.45f;
            SpawnSocket(root.transform, "PF_Socket_StitchPoint", "Socket_Stitch_CurtainHem", "bedroom.stitch.curtain_hem",
                curtainHemPos, Quaternion.LookRotation(fromWinToRug, Vector3.up), ref spawned);

            // 2. PF_Socket_QuietPerch (2)
            //    a) bedroom.quiet.window_sill — seated right on top of the real wooden window sill looking out!
            Vector3 sillSeatPos = new Vector3(sillB.center.x, sillB.max.y + 0.02f, sillB.center.z - 2.0f) + fromWinToRug * 0.35f;
            GameObject sillPerch = SpawnSocket(root.transform, "PF_Socket_QuietPerch", "Socket_Quiet_WindowSill", "bedroom.quiet.window_sill",
                sillSeatPos, Quaternion.LookRotation(-fromWinToRug, Vector3.up), ref spawned);
            ConfigureQuietPerchFraming(sillPerch, fromWinToRug * 3.2f + Vector3.up * 1.4f, "audio.quiet.afternoon_breeze");

            //    b) bedroom.quiet.fort_corner — cozy ground-level nook beside plush bunny & striped rug (triggers HUD live!)
            Vector3 fortCornerPos = new Vector3(bunnyB.center.x, 0.08f, bunnyB.center.z) + fromWardrobeToRug * 2.6f + fromBedToRug * 2.2f;
            fortCornerPos = ClampInsideFloor(fortCornerPos, floorB, 2.5f);
            GameObject fortPerch = SpawnSocket(root.transform, "PF_Socket_QuietPerch", "Socket_Quiet_FortCorner", "bedroom.quiet.fort_corner",
                fortCornerPos, Quaternion.LookRotation((rugCenter - fortCornerPos).normalized, Vector3.up), ref spawned);
            ConfigureQuietPerchFraming(fortPerch, new Vector3(1.4f, 1.3f, -3.0f), "audio.quiet.underbed_cozy");

            // 4. PF_Socket_Workshop (1) — clean wooden desk/bench top right by the sunlit window!
            Vector3 deskTopPos = new Vector3(benchB.center.x, benchB.max.y + 0.02f, benchB.center.z);
            SpawnSocket(root.transform, "PF_Socket_Workshop", "Socket_Workshop_Desk", "bedroom.workshop.desk",
                deskTopPos, Quaternion.LookRotation(fromWinToRug, Vector3.up), ref spawned);

            // 5. PF_Socket_LivingBase (1) — Ajar-Drawer "MARKAS RAHASIA" Hideout Living Base sanctuary!
            Vector3 basePos;
            if (b.TryGetValue("Bed_Drawer_AjarTray", out Bounds ajarTrayB))
            {
                basePos = new Vector3(ajarTrayB.center.x, ajarTrayB.min.y + 0.12f, ajarTrayB.center.z);
            }
            else
            {
                basePos = new Vector3(bedFrameB.center.x, 0.02f, bedFrameB.center.z) + fromBedToRug * (Mathf.Max(bedFrameB.extents.x, bedFrameB.extents.z) * 0.72f + 1.8f);
                basePos = ClampInsideFloor(basePos, floorB, 3.0f);
            }
            GameObject baseSocketGo = SpawnSocket(root.transform, "PF_Socket_LivingBase", "Socket_LivingBase_UnderBed", "bedroom.livingbase.underbed",
                basePos, Quaternion.LookRotation(fromBedToRug, Vector3.up), ref spawned);
            if (baseSocketGo != null && baseSocketGo.GetComponent<SeamBaseBuildZone>() == null)
            {
                baseSocketGo.AddComponent<SeamBaseBuildZone>();
            }

            // 6. PF_Socket_Sidequest (1) — open floor pocket near rocket wardrobe & blue stool!
            Vector3 sidequestPos = new Vector3(
                Mathf.Lerp(stoolB.center.x, wardrobeB.center.x, 0.35f),
                0.02f,
                Mathf.Lerp(stoolB.center.z, wardrobeB.center.z, 0.45f)) + fromWardrobeToRug * 4.2f;
            sidequestPos = ClampInsideFloor(sidequestPos, floorB, 2.8f);
            SpawnSocket(root.transform, "PF_Socket_Sidequest", "Socket_Sidequest_BrokenToy", "bedroom.sidequest.broken_toy",
                sidequestPos, Quaternion.LookRotation(fromWardrobeToRug, Vector3.up), ref spawned);

            // 7. PF_Socket_ZoneExit (2)
            //    a) bedroom.exit.south_door — flush against south room perimeter (opposite bed wall!)
            Vector3 southExitDir = fromBedToRug;
            Vector3 southDoorPos = new Vector3(
                floorB.center.x + southExitDir.x * (floorB.extents.x - 1.2f),
                0.02f,
                floorB.center.z + southExitDir.z * (floorB.extents.z - 1.2f));
            SpawnSocket(root.transform, "PF_Socket_ZoneExit", "Socket_Exit_SouthDoor", "bedroom.exit.south_door",
                southDoorPos, Quaternion.LookRotation(southExitDir, Vector3.up), ref spawned);

            //    b) bedroom.exit.air_vent — upper wall / high wardrobe exit
            Vector3 airVentPos = new Vector3(upperBridgeB.center.x, Mathf.Min(23.2f, upperBridgeB.min.y - 0.4f), upperBridgeB.center.z) + fromWardrobeToRug * (upperBridgeB.extents.x + 0.6f);
            GameObject airVent = SpawnSocket(root.transform, "PF_Socket_ZoneExit", "Socket_Exit_AirVent", "bedroom.exit.air_vent",
                airVentPos, Quaternion.LookRotation(-fromWardrobeToRug, Vector3.up), ref spawned);
            if (airVent != null)
            {
                SeamZoneExitSocket exitComp = airVent.GetComponent<SeamZoneExitSocket>();
                if (exitComp != null)
                {
                    SerializedObject so = new SerializedObject(exitComp);
                    so.FindProperty("targetHouseZoneId").stringValue = "zone.attic";
                    so.FindProperty("targetEntrySocketId").stringValue = "attic.entry.bedroom_vent";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 7. PF_Socket_PlayArena (1) — open center striped rug (Base Expansion + Squad Rally)!
            Vector3 arenaPos = new Vector3(rugB.center.x, rugB.max.y + 0.01f, rugB.center.z);
            GameObject arenaGo = SpawnSocket(root.transform, "PF_Socket_PlayArena", "Socket_Rally_CenterRug", "bedroom.rally.center_rug",
                arenaPos, Quaternion.identity, ref spawned);
            if (arenaGo != null)
            {
                SeamPlayArenaSocket arenaComp = arenaGo.GetComponent<SeamPlayArenaSocket>();
                if (arenaComp != null)
                {
                    SerializedObject so = new SerializedObject(arenaComp);
                    so.FindProperty("arenaRole").enumValueIndex = (int)SeamRallyArenaRole.BaseExpansionAndRally;
                    so.FindProperty("arenaBoundsSize").vector3Value = new Vector3(
                        Mathf.Clamp(rugB.size.x, 10f, 22f),
                        5.0f,
                        Mathf.Clamp(rugB.size.z, 10f, 18f));
                    so.FindProperty("maxRallySquadCapacity").intValue = 8;
                    so.FindProperty("allowFreeformBaseExpansion").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            return spawned;
        }

        private static GameObject SpawnSocket(
            Transform parent,
            string prefabName,
            string instanceName,
            string socketId,
            Vector3 worldPos,
            Quaternion worldRot,
            ref int counter)
        {
            string prefabPath = $"{PrefabsSocketsFolder}/{prefabName}.prefab";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null)
            {
                Debug.LogWarning($"[Seamkeep PackAdapter] Missing socket prefab: '{prefabPath}'");
                return null;
            }

            GameObject inst = PrefabUtility.InstantiatePrefab(asset) as GameObject;
            if (inst == null) return null;
            inst.name = instanceName;
            inst.transform.SetParent(parent, worldPositionStays: false);
            inst.transform.SetPositionAndRotation(worldPos, worldRot);

            SeamWorldSocketBase sock = inst.GetComponent<SeamWorldSocketBase>();
            if (sock != null)
            {
                SerializedObject so = new SerializedObject(sock);
                so.FindProperty("socketId").stringValue = socketId;
                so.FindProperty("houseZoneId").stringValue = "zone.bedroom";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            counter++;
            return inst;
        }

        private static void ConfigureQuietPerchFraming(GameObject perchGo, Vector3 camLocalOffset, string cueId)
        {
            if (perchGo == null) return;
            SeamQuietPerchSocket perch = perchGo.GetComponent<SeamQuietPerchSocket>();
            if (perch == null) return;
            Transform seat = perchGo.transform.Find("SeatAnchor") ?? perchGo.transform;
            Transform camFrame = perchGo.transform.Find("CameraFramingAnchor");
            if (camFrame != null)
            {
                camFrame.position = seat.position + camLocalOffset;
                camFrame.LookAt(seat.position + Vector3.up * 0.55f, Vector3.up);
            }
            perch.SetChildAnchors(seat, camFrame, cueId);
            EditorUtility.SetDirty(perch);
        }

        // =====================================================================
        // Phase 4R-2 Live PlayMode + Scene View Visual Verification Renders
        // =====================================================================
        [MenuItem(CaptureBedroomRendersMenuPath, false, 22)]
        public static void StartPhase4R2PlayModeCaptures()
        {
            if (EditorSceneManager.GetActiveScene().path != BedroomScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), BedroomScenePath)))
                {
                    Debug.LogError($"[Seamkeep PackAdapter] Scene '{BedroomScenePath}' not found.");
                    return;
                }
                EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefBedroomCapturePending, true);
            if (EditorApplication.isPlaying) BeginBedroomCapture();
            else EditorApplication.isPlaying = true;
        }

        [MenuItem(CapturePhase4R25ShotsMenuPath, false, 24)]
        public static void StartPhase4R25QuickCaptures()
        {
            if (EditorSceneManager.GetActiveScene().path != BedroomScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), BedroomScenePath)))
                {
                    Debug.LogError($"[Seamkeep PackAdapter] Scene '{BedroomScenePath}' not found.");
                    return;
                }
                EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefPhase4R25CapturePending, true);
            if (EditorApplication.isPlaying) BeginPhase4R25QuickCapture();
            else EditorApplication.isPlaying = true;
        }

        [MenuItem(CapturePhase4R27CloseupsMenuPath, false, 25)]
        public static void StartPhase4R27CloseupsCapture()
        {
            if (EditorSceneManager.GetActiveScene().path != BedroomScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), BedroomScenePath)))
                {
                    Debug.LogError($"[Seamkeep PackAdapter] Scene '{BedroomScenePath}' not found.");
                    return;
                }
                EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefPhase4R27CapturePending, true);
            if (EditorApplication.isPlaying) BeginPhase4R27CloseupsCapture();
            else EditorApplication.isPlaying = true;
        }

        [MenuItem(CapturePhase4R28CloseupsMenuPath, false, 26)]
        public static void StartPhase4R28CloseupsCapture()
        {
            if (EditorSceneManager.GetActiveScene().path != BedroomScenePath)
            {
                if (!File.Exists(Path.Combine(GetProjectRoot(), BedroomScenePath)))
                {
                    Debug.LogError($"[Seamkeep PackAdapter] Scene '{BedroomScenePath}' not found.");
                    return;
                }
                EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(PrefPhase4R28CapturePending, true);
            if (EditorApplication.isPlaying) BeginPhase4R28CloseupsCapture();
            else EditorApplication.isPlaying = true;
        }

        [MenuItem(CaptureBedroomSocketsMenuPath, false, 23)]
        public static void CapturePhase4R2SocketsSceneView()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Seamkeep PackAdapter] Exit PlayMode before capturing Scene View sockets render.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().path != BedroomScenePath)
            {
                EditorSceneManager.OpenScene(BedroomScenePath, OpenSceneMode.Single);
            }

            EditorPrefs.SetBool(SeamWorldSocketBase.ShowAllLabelsPrefKey, false);
            Selection.activeGameObject = null;

            // Render directly via an offscreen Scene-View Camera + temporary non-saved gizmo marker spheres
            // (100% deterministic in background — NEVER reads foreground desktop windows via ReadScreenPixel!)
            GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
            Dictionary<string, Bounds> b = packRoot != null ? CollectMeshWorldBounds(packRoot) : new Dictionary<string, Bounds>();
            Bounds floorB = GetBoundsOrDefault(b, "Floor_OakPlanks", new Bounds(Vector3.zero, new Vector3(40f, 0.2f, 40f)));
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.1f, 14f)));
            Bounds bedB = GetBoundsOrDefault(b, "Bed_Duvet", new Bounds(new Vector3(0f, 5f, 12f), new Vector3(16f, 4f, 12f)));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(14f, 10f, 0f), new Vector3(3f, 0.5f, 24f)));

            Vector3 fromBed = HorizontalDir(bedB.center, rugB.center);
            Vector3 fromWin = HorizontalDir(sillB.center, rugB.center);

            List<GameObject> tempMarkers = new List<GameObject>();
            List<Material> tempMats = new List<Material>();
            GameObject camGo = new GameObject("__Seamkeep_SocketsOverviewCam");
            camGo.hideFlags = HideFlags.DontSave;

            try
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                SeamWorldSocketBase[] sockets = UnityEngine.Object.FindObjectsByType<SeamWorldSocketBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < sockets.Length; i++)
                {
                    SeamWorldSocketBase sock = sockets[i];
                    if (sock == null) continue;

                    Color col = ResolveSocketMarkerColor(sock);
                    GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.hideFlags = HideFlags.DontSave;
                    Collider sc = sphere.GetComponent<Collider>();
                    if (sc != null) UnityEngine.Object.DestroyImmediate(sc);
                    sphere.transform.position = sock.transform.position + Vector3.up * 0.35f;
                    sphere.transform.localScale = Vector3.one * 0.85f;
                    if (unlitShader != null)
                    {
                        Material m = new Material(unlitShader);
                        m.hideFlags = HideFlags.DontSave;
                        m.SetColor("_BaseColor", col);
                        sphere.GetComponent<Renderer>().sharedMaterial = m;
                        tempMats.Add(m);
                    }
                    Renderer r = sphere.GetComponent<Renderer>();
                    if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
                    tempMarkers.Add(sphere);

                    // Vertical grounding stem down to floor/anchor
                    GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stem.hideFlags = HideFlags.DontSave;
                    Collider stc = stem.GetComponent<Collider>();
                    if (stc != null) UnityEngine.Object.DestroyImmediate(stc);
                    stem.transform.position = sock.transform.position + Vector3.up * 0.175f;
                    stem.transform.localScale = new Vector3(0.14f, 0.22f, 0.14f);
                    if (tempMats.Count > 0) stem.GetComponent<Renderer>().sharedMaterial = tempMats[tempMats.Count - 1];
                    Renderer sr = stem.GetComponent<Renderer>();
                    if (sr != null) sr.shadowCastingMode = ShadowCastingMode.Off;
                    tempMarkers.Add(stem);
                }

                UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
                capCam.enabled = false;
                capCam.cameraType = CameraType.Game;
                capCam.clearFlags = CameraClearFlags.Skybox;
                capCam.cullingMask = ~0;
                capCam.nearClipPlane = 0.08f;
                capCam.farClipPlane = 200f;
                capCam.allowHDR = true;
                capCam.allowMSAA = false;

                UniversalAdditionalCameraData camData = capCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderShadows = true;
                    camData.renderPostProcessing = true;
                    camData.volumeLayerMask = ~0;
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                }

                Vector3 camPos = ClampInsideFloor(rugB.center + fromBed * 16.5f + fromWin * 14.5f, floorB, 1.8f);
                camPos.y = 19.5f;
                Vector3 lookTarget = Vector3.Lerp(rugB.center, bedB.center, 0.28f);
                lookTarget.y = 5.5f;

                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);
                string outPath = Path.Combine(qaDir, "phase4r2_sockets_scene_view.png");

                // Frame SceneView cleanly too for when the user returns to Unity Editor!
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null)
                {
                    sv.drawGizmos = true;
                    sv.sceneLighting = true;
                    sv.LookAtDirect(lookTarget, Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up), 24.0f);
                    sv.Repaint();
                }

                RenderCameraToPng(capCam, camPos, lookTarget, 58f, 1600, 900, outPath, null);
                Debug.Log($"[Seamkeep PackAdapter] Captured clean Scene View sockets render ({sockets.Length} markers, 1600x900): '{outPath}'.");
            }
            finally
            {
                for (int i = 0; i < tempMarkers.Count; i++)
                {
                    if (tempMarkers[i] != null) UnityEngine.Object.DestroyImmediate(tempMarkers[i]);
                }
                for (int i = 0; i < tempMats.Count; i++)
                {
                    if (tempMats[i] != null) UnityEngine.Object.DestroyImmediate(tempMats[i]);
                }
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static Color ResolveSocketMarkerColor(SeamWorldSocketBase sock)
        {
            if (sock is SeamStitchSocket) return new Color(0.98f, 0.76f, 0.22f, 1f);      // Gold
            if (sock is SeamQuietPerchSocket) return new Color(0.45f, 0.78f, 1.00f, 1f);  // Sky Blue
            if (sock is SeamWorkshopSocket) return new Color(0.32f, 0.84f, 0.56f, 1f);    // Emerald
            if (sock is SeamLivingBaseSocket) return new Color(0.96f, 0.58f, 0.76f, 1f);  // Warm Rose
            if (sock is SeamSidequestSocket) return new Color(0.76f, 0.56f, 0.98f, 1f);   // Lavender
            if (sock is SeamZoneExitSocket) return new Color(0.26f, 0.88f, 0.94f, 1f);    // Cyan
            return new Color(0.92f, 0.82f, 0.36f, 1f);                                    // Rally Amber
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (EditorPrefs.GetBool(PrefPhase4R28CapturePending, false))
                {
                    EditorPrefs.DeleteKey(PrefPhase4R28CapturePending);
                    BeginPhase4R28CloseupsCapture();
                }
                else if (EditorPrefs.GetBool(PrefPhase4R27CapturePending, false))
                {
                    EditorPrefs.DeleteKey(PrefPhase4R27CapturePending);
                    BeginPhase4R27CloseupsCapture();
                }
                else if (EditorPrefs.GetBool(PrefPhase4R25CapturePending, false))
                {
                    EditorPrefs.DeleteKey(PrefPhase4R25CapturePending);
                    BeginPhase4R25QuickCapture();
                }
                else if (EditorPrefs.GetBool(PrefBedroomCapturePending, false))
                {
                    EditorPrefs.DeleteKey(PrefBedroomCapturePending);
                    BeginBedroomCapture();
                }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                _bedCaptureActive = false;
                _quick4R25Mode = false;
                _closeups4R27Mode = false;
                _closeups4R28Mode = false;
                EditorApplication.update -= TickBedroomCapture;
            }
        }

        private static void BeginPhase4R28CloseupsCapture()
        {
            _closeups4R28Mode = true;
            _closeups4R27Mode = false;
            _quick4R25Mode = false;
            _bedCaptureActive = true;
            _bedCaptureTimer = 0f;
            _bedCaptureStep = 0;
            _bedCaptureWaitFrames = 0;
            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            Application.runInBackground = true;
            EditorApplication.update += TickBedroomCapture;
        }

        private static void BeginPhase4R27CloseupsCapture()
        {
            _closeups4R27Mode = true;
            _quick4R25Mode = false;
            _bedCaptureActive = true;
            _bedCaptureTimer = 0f;
            _bedCaptureStep = 0;
            _bedCaptureWaitFrames = 0;
            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            Application.runInBackground = true;
            EditorApplication.update += TickBedroomCapture;
        }

        private static void BeginPhase4R25QuickCapture()
        {
            _quick4R25Mode = true;
            _bedCaptureActive = true;
            _bedCaptureTimer = 0f;
            _bedCaptureStep = 0;
            _bedCaptureWaitFrames = 0;
            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            _bedPovOutPath = Path.Combine(qaDir, "phase4r25_doll.png");
            if (File.Exists(_bedPovOutPath)) File.Delete(_bedPovOutPath);
            Application.runInBackground = true;
            EditorApplication.update += TickBedroomCapture;
        }

        private static void BeginBedroomCapture()
        {
            _quick4R25Mode = false;
            _bedCaptureActive = true;
            _bedCaptureTimer = 0f;
            _bedCaptureStep = 0;
            _bedCaptureWaitFrames = 0;
            string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
            Directory.CreateDirectory(qaDir);
            _bedPovOutPath = Path.Combine(qaDir, "phase4r2_doll_scale_pov.png");
            if (File.Exists(_bedPovOutPath)) File.Delete(_bedPovOutPath);
            Application.runInBackground = true;
            EditorApplication.update += TickBedroomCapture;
        }

        private static void TickBedroomCapture()
        {
            if (!_bedCaptureActive || !EditorApplication.isPlaying) return;
            _bedCaptureTimer += Mathf.Min(Time.deltaTime, 0.05f);

            if (_closeups4R28Mode)
            {
                TickPhase4R28CloseupsCapture();
                return;
            }

            if (_closeups4R27Mode)
            {
                TickPhase4R27CloseupsCapture();
                return;
            }

            // Step 0: Wait 0.45s so Idle animation & dust motes settle, then capture Overview + Material/Window Light
            //         and move doll near bedroom.quiet.fort_corner to prove live Diegetic HUD trigger!
            if (_bedCaptureStep == 0 && _bedCaptureTimer >= 0.45f)
            {
                CaptureBedroomOverviewAndMaterialShots();

                SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
                SeamCameraRigController camRig = UnityEngine.Object.FindFirstObjectByType<SeamCameraRigController>();
                SeamInteractionSensor sensor = UnityEngine.Object.FindFirstObjectByType<SeamInteractionSensor>();
                SeamHudController hud = SeamHudController.EnsureCreated();

                // Walk doll right beside bedroom.stitch.fort_flap (or bedroom.quiet.fort_corner) to verify live cream-paper HUD prompt!
                SeamWorldSocketBase targetSocket = FindSocketById("bedroom.quiet.fort_corner")
                    ?? FindSocketById("bedroom.stitch.fort_flap");

                if (doll != null && targetSocket != null)
                {
                    Vector3 sp = targetSocket.transform.position;
                    Vector3 toCenter = HorizontalDir(sp, Vector3.zero);
                    Vector3 dollSpot = new Vector3(sp.x + toCenter.x * 0.85f, 0.12f, sp.z + toCenter.z * 0.85f);
                    // Frame SK_SeamDoll at 14 cm scale with giant plush bunny, bed, cosmic wall & live diegetic HUD!
                    GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
                    Dictionary<string, Bounds> b = packRoot != null ? CollectMeshWorldBounds(packRoot) : null;
                    Vector3 heroLook = b != null && b.TryGetValue("Bed_Duvet", out Bounds bedB)
                        ? Vector3.Lerp(sp, bedB.center, 0.52f)
                        : sp;
                    Quaternion lookHero = Quaternion.LookRotation(HorizontalDir(dollSpot, heroLook), Vector3.up);
                    doll.TeleportTo(dollSpot, lookHero);
                    if (camRig != null) camRig.SetOrbitalYaw(lookHero.eulerAngles.y - 10f);
                    Physics.SyncTransforms();

                    if (sensor != null) sensor.ForceRefreshFocus();
                    if (hud != null)
                    {
                        hud.SetControlsHintVisible(true);
                        hud.SnapVisualStateNow();
                        Canvas.ForceUpdateCanvases();
                    }
                }

                _bedCaptureStep = 1;
                _bedCaptureWaitFrames = 0;
                return;
            }

            if (_bedCaptureStep == 1)
            {
                _bedCaptureWaitFrames++;
                if (_bedCaptureWaitFrames >= 5)
                {
                    SeamHudController hud = SeamHudController.Instance;
                    SeamInteractionSensor sensor = UnityEngine.Object.FindFirstObjectByType<SeamInteractionSensor>();
                    if (sensor != null) sensor.ForceRefreshFocus();
                    if (hud != null)
                    {
                        hud.SnapVisualStateNow();
                        Canvas.ForceUpdateCanvases();
                        Debug.Log($"[Seamkeep PackAdapter] Live Bedroom HUD Verification: PromptVisible={hud.IsInteractionPromptVisible}, ControlsVisible={hud.IsControlsHintVisible}");
                    }

                    // Render Main Camera + live Diegetic Canvas directly to 1600x900 PNG (works cleanly in background!)
                    CaptureMainCameraWithLiveHud(_bedPovOutPath, 1600, 900);
                    _bedCaptureStep = 2;
                    _bedCaptureWaitFrames = 0;
                }
                return;
            }

            if (_bedCaptureStep == 2)
            {
                Debug.Log($"[Seamkeep PackAdapter] Captured Phase 4R-2 live Doll Scale POV + Diegetic HUD: '{_bedPovOutPath}' (exists={File.Exists(_bedPovOutPath)}).");
                _bedCaptureActive = false;
                EditorApplication.update -= TickBedroomCapture;
                EditorApplication.isPlaying = false;
            }
        }

        private static void CaptureMainCameraWithLiveHud(string outPath, int w, int h)
        {
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null) return;

            SeamHudController hud = SeamHudController.Instance;
            Canvas hudCanvas = hud != null ? hud.GetComponent<Canvas>() : null;
            RenderMode prevMode = hudCanvas != null ? hudCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
            UnityEngine.Camera prevWorldCam = hudCanvas != null ? hudCanvas.worldCamera : null;
            float prevPlaneDist = hudCanvas != null ? hudCanvas.planeDistance : 100f;

            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = mainCam.targetTexture;

            try
            {
                rt.Create();
                if (hudCanvas != null)
                {
                    hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    hudCanvas.worldCamera = mainCam;
                    hudCanvas.planeDistance = Mathf.Max(mainCam.nearClipPlane + 0.15f, 0.25f);
                    Canvas.ForceUpdateCanvases();
                }

                mainCam.targetTexture = rt;
                mainCam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
            }
            finally
            {
                mainCam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (hudCanvas != null)
                {
                    hudCanvas.renderMode = prevMode;
                    hudCanvas.worldCamera = prevWorldCam;
                    hudCanvas.planeDistance = prevPlaneDist;
                    Canvas.ForceUpdateCanvases();
                }
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void CaptureBedroomOverviewAndMaterialShots()
        {
            GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
            if (packRoot == null) return;

            Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
            Bounds floorB = GetBoundsOrDefault(b, "Floor_OakPlanks", new Bounds(Vector3.zero, new Vector3(40f, 0.2f, 40f)));
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.1f, 14f)));
            Bounds bedB = GetBoundsOrDefault(b, "Bed_Duvet", new Bounds(new Vector3(0f, 5f, 12f), new Vector3(16f, 4f, 12f)));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(14f, 10f, 0f), new Vector3(3f, 0.5f, 24f)));

            Vector3 fromBed = HorizontalDir(bedB.center, rugB.center);
            Vector3 fromWin = HorizontalDir(sillB.center, rugB.center);

            SeamDynamicDofFocus dynamicDof = UnityEngine.Object.FindFirstObjectByType<SeamDynamicDofFocus>();
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();

            GameObject camGo = new GameObject("__Seamkeep_BedroomCaptureCam");
            camGo.hideFlags = HideFlags.DontSave;
            UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
            capCam.enabled = false;
            capCam.cameraType = CameraType.Game;
            capCam.clearFlags = CameraClearFlags.Skybox;
            capCam.cullingMask = ~0;
            capCam.nearClipPlane = 0.08f;
            capCam.farClipPlane = 200f;
            capCam.allowHDR = true;
            capCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = capCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            try
            {
                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);

                // Shot 1: Wide Bedroom Overview from opposite corner showing bed, ajar drawer hideout, cosmic astronaut wall, sunlit window,
                // striped rug, oak floor, shelves, plush bunny, wooden bench & SK_SeamDoll!
                Vector3 overviewPos = ClampInsideFloor(
                    rugB.center + fromBed * 14.5f + fromWin * 11.5f,
                    floorB,
                    2.6f);
                overviewPos.y = 11.5f;
                Vector3 overviewLook = Vector3.Lerp(bedB.center, sillB.center, 0.25f);
                overviewLook.y = 7.6f;

                if (_quick4R25Mode)
                {
                    RenderCameraToPng(capCam, overviewPos, overviewLook, 54f, 1600, 900, Path.Combine(qaDir, "phase4r25_room.png"), dynamicDof);
                    Debug.Log("[Seamkeep PackAdapter] Captured phase4r25_room.png.");
                }
                else
                {
                    RenderCameraToPng(capCam, overviewPos, overviewLook, 54f, 1600, 900, Path.Combine(qaDir, "phase4r2_room_overview.png"), dynamicDof);

                    // Shot 2: Material & Window Light Close-Up showing sunlit oak planks, woven rug/pillows,
                    // real window light cutting into cool shadows, and SK_SeamDoll catching warm sunlit rim!
                    Vector3 dp = doll != null ? doll.transform.position : rugB.center;
                    Vector3 matPos = ClampInsideFloor(dp + fromWin * 4.2f + fromBed * 3.2f, floorB, 2.2f);
                    matPos.y = 2.6f;
                    Vector3 matLook = Vector3.Lerp(dp + Vector3.up * 0.9f, new Vector3(bedB.center.x, 4.5f, bedB.center.z), 0.40f);
                    RenderCameraToPng(capCam, matPos, matLook, 44f, 1600, 900, Path.Combine(qaDir, "phase4r2_material_window_light.png"), dynamicDof);

                    Debug.Log("[Seamkeep PackAdapter] Captured phase4r2_room_overview.png & phase4r2_material_window_light.png.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void TickPhase4R28CloseupsCapture()
        {
            // Step 0: Let doll stand squarely on sunlit Rug_StripedCenter and settle IK, then capture rug boots + clean curtain
            if (_bedCaptureStep == 0 && _bedCaptureTimer >= 0.45f)
            {
                GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
                SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
                if (packRoot != null && doll != null)
                {
                    Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
                    Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.15f, 14f)));
                    Vector3 rugSpot = new Vector3(-2.0f, rugB.max.y + 0.03f, -2.5f);
                    doll.TeleportTo(rugSpot, Quaternion.Euler(0f, 145f, 0f));
                    Physics.SyncTransforms();
                }
                _bedCaptureStep = 1;
                _bedCaptureWaitFrames = 0;
                return;
            }

            if (_bedCaptureStep == 1)
            {
                _bedCaptureWaitFrames++;
                if (_bedCaptureWaitFrames >= 12)
                {
                    CapturePhase4R28RugAndCurtain();

                    // Now position doll cleanly inside the walk-in drawer entrance for Shot 3
                    GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
                    SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
                    if (packRoot != null && doll != null)
                    {
                        Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
                        if (b.TryGetValue("Bed_Drawer_AjarTray", out Bounds trayB))
                        {
                            float floorY = trayB.min.y + 0.18f;
                            if (Physics.Raycast(new Vector3(trayB.center.x, trayB.max.y + 0.5f, trayB.center.z + 2.0f), Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                floorY = hit.point.y;
                            }
                            doll.TeleportTo(new Vector3(trayB.center.x, floorY + 0.03f, trayB.center.z + 2.2f), Quaternion.Euler(0f, 25f, 0f));
                            Physics.SyncTransforms();
                        }
                    }
                    _bedCaptureStep = 2;
                    _bedCaptureWaitFrames = 0;
                }
                return;
            }

            if (_bedCaptureStep == 2)
            {
                _bedCaptureWaitFrames++;
                if (_bedCaptureWaitFrames >= 12)
                {
                    CapturePhase4R28DrawerAndLighting();
                    _bedCaptureActive = false;
                    _closeups4R28Mode = false;
                    EditorApplication.update -= TickBedroomCapture;
                    EditorApplication.isPlaying = false;
                }
            }
        }

        private static void CapturePhase4R28RugAndCurtain()
        {
            GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
            if (packRoot == null) return;

            Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.15f, 14f)));
            Bounds curtainB = GetBoundsOrDefault(b, "Curtain_Window", new Bounds(new Vector3(-14f, 19f, -11f), new Vector3(2.5f, 17f, 9.7f)));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(-14.6f, 9.75f, -3.5f), new Vector3(3f, 0.5f, 24f)));

            Vector3 fromWin = HorizontalDir(sillB.center, rugB.center);
            SeamDynamicDofFocus dynamicDof = UnityEngine.Object.FindFirstObjectByType<SeamDynamicDofFocus>();
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();

            GameObject camGo = new GameObject("__Seamkeep_4R28_Cam1");
            camGo.hideFlags = HideFlags.DontSave;
            UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
            ConfigureCaptureCamera(capCam);

            try
            {
                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);

                // Shot 1: Ultra-close-up of SK_SeamDoll boots standing 100% flush on woven striped rug + sunlit weave detail + SSAO shadow
                Vector3 dp = doll != null ? doll.transform.position : new Vector3(-2.0f, rugB.max.y, -2.5f);
                Vector3 look1 = new Vector3(dp.x, dp.y + 0.42f, dp.z);
                Vector3 pos1 = look1 + new Vector3(1.55f, 0.48f, -1.75f);
                RenderCameraToPng(capCam, pos1, look1, 38f, 1600, 900, Path.Combine(qaDir, "phase4r28_rug_boots.png"), dynamicDof);

                // Shot 2: Close-up of Curtain_Window showing silky smooth sunlit blue-ombre linen (ZERO stripes!) + gentle wind wave + sill clearance
                Vector3 look2 = new Vector3(curtainB.center.x, sillB.max.y + 3.2f, curtainB.center.z);
                Vector3 pos2 = look2 + fromWin * 9.0f + Vector3.up * 0.6f + Vector3.Cross(Vector3.up, fromWin) * 2.5f;
                RenderCameraToPng(capCam, pos2, look2, 46f, 1600, 900, Path.Combine(qaDir, "phase4r28_curtain_clean.png"), dynamicDof);

                Debug.Log("[Seamkeep PackAdapter] Captured phase4r28_rug_boots.png & phase4r28_curtain_clean.png.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void CapturePhase4R28DrawerAndLighting()
        {
            GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
            if (packRoot == null) return;

            Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
            Bounds trayB = GetBoundsOrDefault(b, "Bed_Drawer_AjarTray", new Bounds(new Vector3(-8f, 1f, -12f), new Vector3(9.5f, 1.5f, 9f)));
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(21f, 0.15f, 16f)));
            SeamDynamicDofFocus dynamicDof = UnityEngine.Object.FindFirstObjectByType<SeamDynamicDofFocus>();
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();

            GameObject camGo = new GameObject("__Seamkeep_4R28_Cam2");
            camGo.hideFlags = HideFlags.DontSave;
            UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
            ConfigureCaptureCamera(capCam);

            try
            {
                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);

                // Shot 3: Dramatic sunlit pool across oak planks/rug, SSAO contact shadows, open walk-in "MARKAS RAHASIA" drawer doorway & doll standing inside!
                Vector3 dollPos = doll != null ? doll.transform.position : trayB.center;
                Vector3 look3 = Vector3.Lerp(dollPos + Vector3.up * 0.9f, new Vector3(rugB.center.x - 1.5f, 0.8f, rugB.center.z - 2.0f), 0.35f);
                Vector3 pos3 = new Vector3(2.8f, 4.4f, 4.2f);
                RenderCameraToPng(capCam, pos3, look3, 48f, 1600, 900, Path.Combine(qaDir, "phase4r28_drawer_lighting.png"), dynamicDof);

                Debug.Log("[Seamkeep PackAdapter] Captured phase4r28_drawer_lighting.png.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void ConfigureCaptureCamera(UnityEngine.Camera capCam)
        {
            capCam.enabled = false;
            capCam.cameraType = CameraType.Game;
            capCam.clearFlags = CameraClearFlags.Skybox;
            capCam.cullingMask = ~0;
            capCam.nearClipPlane = 0.05f;
            capCam.farClipPlane = 200f;
            capCam.allowHDR = true;
            capCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = capCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }
        }

        private static void TickPhase4R27CloseupsCapture()
        {
            // Step 0: Wait 0.35s, then place Player_SeamDoll squarely inside Bed_Drawer_AjarTray and let IK settle
            if (_bedCaptureStep == 0 && _bedCaptureTimer >= 0.35f)
            {
                GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
                SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();
                if (packRoot != null && doll != null)
                {
                    Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
                    if (b.TryGetValue("Bed_Drawer_AjarTray", out Bounds trayB))
                    {
                        Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, Vector3.one));
                        Vector3 faceOut = HorizontalDir(trayB.center, rugB.center);
                        float floorY = trayB.min.y + 0.22f;
                        if (Physics.Raycast(new Vector3(trayB.center.x, trayB.max.y + 0.6f, trayB.center.z), Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            floorY = hit.point.y;
                        }
                        // Position doll right inside the flat ajar drawer tray facing outward toward the room!
                        Vector3 insidePos = new Vector3(trayB.center.x, floorY + 0.02f, trayB.center.z) - faceOut * 0.45f;
                        doll.TeleportTo(insidePos, Quaternion.LookRotation(faceOut, Vector3.up));
                        Physics.SyncTransforms();
                    }
                }
                _bedCaptureStep = 1;
                _bedCaptureWaitFrames = 0;
                return;
            }

            if (_bedCaptureStep == 1)
            {
                _bedCaptureWaitFrames++;
                if (_bedCaptureWaitFrames >= 12)
                {
                    CapturePhase4R27ThreeCloseups();
                    _bedCaptureActive = false;
                    _closeups4R27Mode = false;
                    EditorApplication.update -= TickBedroomCapture;
                    EditorApplication.isPlaying = false;
                }
            }
        }

        private static void CapturePhase4R27ThreeCloseups()
        {
            GameObject packRoot = GameObject.Find("ENV_BedroomPack_Unified");
            if (packRoot == null) return;

            Dictionary<string, Bounds> b = CollectMeshWorldBounds(packRoot);
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.1f, 14f)));
            Bounds curtainB = GetBoundsOrDefault(b, "Curtain_Window", new Bounds(new Vector3(14f, 18f, 6f), new Vector3(2.5f, 17f, 9f)));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(14f, 10f, 0f), new Vector3(3f, 0.5f, 24f)));
            Bounds drawerB = GetBoundsOrDefault(b, "Bed_Drawer_Ajar", new Bounds(new Vector3(5f, 1f, 4f), new Vector3(9f, 1.5f, 0.6f)));
            Bounds trayB = GetBoundsOrDefault(b, "Bed_Drawer_AjarTray", new Bounds(new Vector3(5f, 1f, 8f), new Vector3(9f, 1.5f, 9f)));
            Bounds pillow1B = GetBoundsOrDefault(b, "Pillow_Floor_01", new Bounds(new Vector3(5f, 1f, 0f), new Vector3(6f, 2f, 6f)));

            Vector3 fromWin = HorizontalDir(sillB.center, rugB.center);
            Vector3 fromDrawerOut = HorizontalDir(trayB.center, rugB.center);
            Vector3 drawerSide = Vector3.Cross(Vector3.up, fromDrawerOut).normalized;

            SeamDynamicDofFocus dynamicDof = UnityEngine.Object.FindFirstObjectByType<SeamDynamicDofFocus>();
            SeamDollController doll = UnityEngine.Object.FindFirstObjectByType<SeamDollController>();

            GameObject camGo = new GameObject("__Seamkeep_4R27_CloseupsCam");
            camGo.hideFlags = HideFlags.DontSave;
            UnityEngine.Camera capCam = camGo.AddComponent<UnityEngine.Camera>();
            capCam.enabled = false;
            capCam.cameraType = CameraType.Game;
            capCam.clearFlags = CameraClearFlags.Skybox;
            capCam.cullingMask = ~0;
            capCam.nearClipPlane = 0.05f;
            capCam.farClipPlane = 200f;
            capCam.allowHDR = true;
            capCam.allowMSAA = false;

            UniversalAdditionalCameraData camData = capCam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderShadows = true;
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
            }

            try
            {
                string qaDir = Path.Combine(GetProjectRoot(), "QA_Reports");
                Directory.CreateDirectory(qaDir);

                // Close-Up 1: Blue curtain folds & wooden window sill (proving ZERO jagged shadow acne & clean hem clearance!)
                Vector3 c1Look = new Vector3(curtainB.center.x, sillB.max.y + 2.2f, curtainB.center.z);
                Vector3 c1Pos = c1Look + fromWin * 7.8f + Vector3.up * 0.9f + Vector3.Cross(Vector3.up, fromWin) * 2.2f;
                RenderCameraToPng(capCam, c1Pos, c1Look, 44f, 1600, 900, Path.Combine(qaDir, "phase4r27_curtain_sill.png"), dynamicDof);

                // Close-Up 2: Ajar drawer corner, floor pillows & duvet edge (proving ZERO pillow intersection & clean duvet!)
                Vector3 c2Look = Vector3.Lerp(drawerB.center, pillow1B.center, 0.35f) + Vector3.up * 1.1f;
                Vector3 c2Pos = drawerB.center + fromDrawerOut * 8.2f + drawerSide * 4.8f + Vector3.up * 4.2f;
                RenderCameraToPng(capCam, c2Pos, c2Look, 46f, 1600, 900, Path.Combine(qaDir, "phase4r27_drawer_pillow.png"), dynamicDof);

                // Close-Up 3: Doll standing inside "MARKAS RAHASIA" ajar drawer tray (proving flat floor, flush boots & solid wooden ceiling!)
                Vector3 dollPos = doll != null ? doll.transform.position : trayB.center;
                Vector3 c3Look = new Vector3(dollPos.x, dollPos.y + 1.05f, dollPos.z);
                Vector3 c3Pos = dollPos + fromDrawerOut * 4.6f + drawerSide * 1.4f + Vector3.up * 1.45f;
                RenderCameraToPng(capCam, c3Pos, c3Look, 48f, 1600, 900, Path.Combine(qaDir, "phase4r27_drawer_inside.png"), dynamicDof);

                Debug.Log("[Seamkeep PackAdapter] Captured Phase 4R-2.7 3 Close-Up Proofs: phase4r27_curtain_sill.png, phase4r27_drawer_pillow.png, phase4r27_drawer_inside.png.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void RenderCameraToPng(
            UnityEngine.Camera cam,
            Vector3 pos,
            Vector3 lookAt,
            float fov,
            int w,
            int h,
            string outPath,
            SeamDynamicDofFocus dynamicDof)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt.Create();
                cam.fieldOfView = fov;
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt, Vector3.up);
                if (dynamicDof != null) dynamicDof.SnapFocusNow(cam);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                cam.targetTexture = null;
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prev;
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // =====================================================================
        // Collider Audit & Geometry Utilities
        // =====================================================================
        private static void AuditPackColliders(GameObject root, PackAdaptationResult res)
        {
            MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer rend = mf.GetComponent<Renderer>();
                if (rend == null || !rend.enabled) continue;

                string n = mf.name;
                if (n.StartsWith("Decor_Wall", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Wall_WainscotLed", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Ceiling_Recessed", StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Shelf_Recessed", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Collider col = mf.GetComponent<Collider>() ?? mf.GetComponentInParent<Collider>();
                if (col == null)
                {
                    res.missingColliderCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Missing Collider] '{mf.name}' (bounds={rend.bounds.size:F2})");
                    }
                    continue;
                }

                Bounds cb = col.bounds.size.sqrMagnitude > 1e-5f ? col.bounds : rend.bounds;
                bool nearFloor = cb.min.y <= 0.12f && cb.max.y > 0.25f && cb.size.y > 0.25f && cb.size.y <= 0.85f;
                bool looksLikeFloorProp = mf.name.IndexOf("rug", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("carpet", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("mat", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("cable", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.name.IndexOf("paper", StringComparison.OrdinalIgnoreCase) >= 0;
                if (nearFloor && looksLikeFloorProp)
                {
                    res.tallFloorPropColliderCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Tall Floor Prop > 0.25 UU] '{mf.name}' height={cb.size.y:F2} UU");
                    }
                }
            }

            MeshCollider[] meshColliders = root.GetComponentsInChildren<MeshCollider>(includeInactive: true);
            for (int i = 0; i < meshColliders.Length; i++)
            {
                MeshCollider mc = meshColliders[i];
                if (mc == null || mc.convex) continue;
                Rigidbody rb = mc.GetComponentInParent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    res.nonConvexDynamicMeshCount++;
                    if (res.colliderAuditFindings.Count < 40)
                    {
                        res.colliderAuditFindings.Add($"[Non-Convex Dynamic MeshCollider] '{mc.name}' has dynamic Rigidbody '{rb.name}'");
                    }
                }
            }
        }

        private static int SpawnCanonicalBedroomSockets(Transform parent)
        {
            Transform existingGroup = parent.Find("SEAMKEEP_ERD_Sockets");
            GameObject socketsRoot = existingGroup != null ? existingGroup.gameObject : new GameObject("SEAMKEEP_ERD_Sockets");
            if (existingGroup == null)
            {
                Undo.RegisterCreatedObjectUndo(socketsRoot, "Create SEAMKEEP_ERD_Sockets");
                socketsRoot.transform.SetParent(parent, worldPositionStays: false);
                Vector3 parentScale = parent.lossyScale;
                socketsRoot.transform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 1e-4f ? 1f / parentScale.x : 1f,
                    Mathf.Abs(parentScale.y) > 1e-4f ? 1f / parentScale.y : 1f,
                    Mathf.Abs(parentScale.z) > 1e-4f ? 1f / parentScale.z : 1f);
            }

            (string prefabName, string socketId, Vector3 worldOffset)[] canonicalSpecs =
            {
                ("PF_Socket_StitchPoint",  "bedroom.stitch.fort_flap",    new Vector3(-4.0f, 0.0f,  0.0f)),
                ("PF_Socket_QuietPerch",   "bedroom.quiet.window_sill",   new Vector3(-4.0f, 1.8f,  5.0f)),
                ("PF_Socket_Workshop",     "bedroom.workshop.desk",       new Vector3( 0.0f, 0.0f,  5.0f)),
                ("PF_Socket_LivingBase",   "bedroom.livingbase.underbed", new Vector3( 4.0f, 0.0f,  0.0f)),
                ("PF_Socket_Sidequest",    "bedroom.sidequest.broken_toy",new Vector3( 4.0f, 0.0f,  4.0f)),
                ("PF_Socket_ZoneExit",     "bedroom.exit.south_door",     new Vector3( 0.0f, 0.0f, -5.0f)),
                ("PF_Socket_PlayArena",    "bedroom.rally.center_rug",    new Vector3( 0.0f, 0.0f,  0.0f)),
            };

            int spawned = 0;
            for (int i = 0; i < canonicalSpecs.Length; i++)
            {
                if (socketsRoot.transform.Find(canonicalSpecs[i].prefabName) != null) continue;
                SpawnSocket(socketsRoot.transform, canonicalSpecs[i].prefabName, canonicalSpecs[i].prefabName,
                    canonicalSpecs[i].socketId, parent.position + canonicalSpecs[i].worldOffset, Quaternion.identity, ref spawned);
            }

            return spawned;
        }

        private static Vector3 ComputeSafeCenterFloorSpawn(Dictionary<string, Bounds> b)
        {
            Bounds rugB = GetBoundsOrDefault(b, "Rug_StripedCenter", new Bounds(Vector3.zero, new Vector3(18f, 0.15f, 14f)));
            // Open sunlit center-left of striped rug (flush with visual rug top + CharacterController skinWidth 0.03 UU!)
            Vector3 candidate = new Vector3(rugB.center.x - 1.8f, rugB.max.y + 0.03f, rugB.center.z - 2.0f);
            if (Physics.Raycast(new Vector3(candidate.x, 4.0f, candidate.z), Vector3.down, out RaycastHit hit, 5.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                candidate.y = Mathf.Max(hit.point.y, rugB.max.y) + 0.03f;
            }
            return candidate;
        }

        private static Quaternion ComputeSpawnFacingTowardWindowAndBed(Vector3 spawnPos, Dictionary<string, Bounds> b)
        {
            Bounds bedB = GetBoundsOrDefault(b, "Bed_Duvet", new Bounds(new Vector3(0f, 5f, 12f), Vector3.one));
            Bounds sillB = GetBoundsOrDefault(b, "Window_Sill", new Bounds(new Vector3(14f, 10f, 0f), Vector3.one));
            Vector3 target = Vector3.Lerp(bedB.center, sillB.center, 0.30f);
            Vector3 dir = HorizontalDir(spawnPos, target);
            return Quaternion.LookRotation(dir, Vector3.up);
        }

        private static Dictionary<string, Bounds> CollectMeshWorldBounds(GameObject root)
        {
            Dictionary<string, Bounds> map = new Dictionary<string, Bounds>(StringComparer.OrdinalIgnoreCase);
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(includeInactive: false);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null && !map.ContainsKey(rends[i].name))
                {
                    map[rends[i].name] = rends[i].bounds;
                }
            }
            return map;
        }

        private static void LogKeyRoomDimensions(Dictionary<string, Bounds> b)
        {
            string[] keys =
            {
                "Floor_OakPlanks", "Rug_StripedCenter", "Bed_Mattress", "Bed_Duvet",
                "Bench_KidsDesk", "Window_Frame", "Window_Sill", "Pillow_FloorStar", "Stool_RoundBlue"
            };
            StringBuilder sb = new StringBuilder("[Seamkeep PackAdapter] 10x Unity World Bounds:\n");
            for (int i = 0; i < keys.Length; i++)
            {
                if (b.TryGetValue(keys[i], out Bounds bb))
                {
                    sb.AppendLine($"  {keys[i],-20}: min=({bb.min.x:F2},{bb.min.y:F2},{bb.min.z:F2}) max=({bb.max.x:F2},{bb.max.y:F2},{bb.max.z:F2}) sz=({bb.size.x:F2},{bb.size.y:F2},{bb.size.z:F2})");
                }
            }
            Debug.Log(sb.ToString());
        }

        private static Bounds GetBoundsOrDefault(Dictionary<string, Bounds> b, string name, Bounds fallback)
        {
            return b != null && b.TryGetValue(name, out Bounds found) ? found : fallback;
        }

        private static Renderer FindRendererByName(GameObject root, string targetName)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(includeInactive: false);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null && string.Equals(rends[i].name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return rends[i];
                }
            }
            return null;
        }

        private static SeamWorldSocketBase FindSocketById(string id)
        {
            SeamWorldSocketBase[] all = UnityEngine.Object.FindObjectsByType<SeamWorldSocketBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].SocketId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            return null;
        }

        private static Vector3 HorizontalDir(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-5f ? d.normalized : Vector3.forward;
        }

        private static Vector3 ClampInsideFloor(Vector3 pos, Bounds floorB, float margin)
        {
            return new Vector3(
                Mathf.Clamp(pos.x, floorB.min.x + margin, floorB.max.x - margin),
                pos.y,
                Mathf.Clamp(pos.z, floorB.min.z + margin, floorB.max.z - margin));
        }

        private static JObject LoadMaterialManifest(string unityPath)
        {
            string full = Path.Combine(GetProjectRoot(), unityPath);
            if (!File.Exists(full)) return null;
            try
            {
                return JObject.Parse(File.ReadAllText(full));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Seamkeep PackAdapter] Failed parsing manifest '{unityPath}': {ex.Message}");
                return null;
            }
        }

        private static Texture TryLoadManifestTex(JObject matSpec, string fieldName, string texturesFolder)
        {
            if (matSpec == null || string.IsNullOrEmpty(texturesFolder)) return null;
            string texFile = matSpec[fieldName]?.ToString();
            if (string.IsNullOrEmpty(texFile)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{texturesFolder}/{texFile}");
        }

        private static Texture TryGetTex(Material mat, string propName)
        {
            return mat != null && mat.HasProperty(propName) ? mat.GetTexture(propName) : null;
        }

        private static string SanitizeFolderName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "AdaptedPack";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == ' ' || Array.IndexOf(invalid, c) >= 0) sb.Append('_');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static void EnsureFolder(string unityFolderPath)
        {
            if (AssetDatabase.IsValidFolder(unityFolderPath)) return;
            string[] parts = unityFolderPath.Split('/');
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

        private static string GetProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static string FormatSummary(PackAdaptationResult res)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Wrapper: {(res.wrapperRoot != null ? res.wrapperRoot.name : "<none>")}");
            sb.AppendLine($"Renderers Updated: {res.renderersProcessed} | Adapted Materials: {res.materialsAdapted} | Colliders Fitted: {res.collidersFitted} | SurfaceTags: {res.surfaceTagsAttached}");
            sb.AppendLine($"Canonical ERD Sockets Spawned: {res.socketsSpawned}");
            sb.AppendLine($"Collider Audit: Missing={res.missingColliderCount}, TallFloorProps(>0.25 UU)={res.tallFloorPropColliderCount}, NonConvexDynamic={res.nonConvexDynamicMeshCount}");
            for (int i = 0; i < res.colliderAuditFindings.Count; i++)
            {
                sb.AppendLine("  - " + res.colliderAuditFindings[i]);
            }
            return sb.ToString();
        }
    }
}
