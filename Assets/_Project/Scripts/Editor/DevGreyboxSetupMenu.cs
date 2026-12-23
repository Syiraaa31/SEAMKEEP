using BedroomDoll.Interactions;
using BedroomDoll.Player;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Idempotent Editor menu helper that builds the 10x-scale greybox floor, climbable blocks,
    /// 1.05-unit crouch overhang, 1.4-unit cloth-doll rig, and Cinemachine 3.1.8 third-person camera
    /// inside the active scene using Unity Editor APIs and Undo.
    /// </summary>
    public static class DevGreyboxSetupMenu
    {
        private const string ExpectedSceneName = "Dev_Greybox";
        private const string EnvironmentRootName = "Greybox_Environment";
        private const string PlayerRootName = "Player_Doll";
        private const string CameraRigName = "CM_ThirdPersonCamera";

        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string ConfigFolderPath = "Assets/_Project/ScriptableObjects";
        private const string ConfigAssetPath = ConfigFolderPath + "/DefaultDollMovementConfig.asset";
        private const string SwingConfigAssetPath = ConfigFolderPath + "/DefaultDollSwingConfig.asset";
        private const string MaterialsFolderPath = "Assets/_Project/Art/Materials";

        [MenuItem("Tools/Bedroom Doll/Setup Dev Greybox Prototype")]
        public static void SetupDevGreyboxPrototype()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("No valid active scene is open.");
                return;
            }

            if (activeScene.name != ExpectedSceneName)
            {
                bool proceed = EditorUtility.DisplayDialog(
                    "Setup Dev Greybox Prototype",
                    $"The active scene is '{activeScene.name}' instead of '{ExpectedSceneName}'.\n\n" +
                    "Do you want to build/replace the greybox prototype in the active scene anyway?",
                    "Proceed",
                    "Cancel");

                if (!proceed)
                {
                    return;
                }
            }

            InputActionAsset inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
            {
                Debug.LogError($"Could not find InputActionAsset at '{InputActionsPath}'.");
                return;
            }

            InputActionReference lookActionRef = FindInputActionReference(InputActionsPath, "Player", "Look");
            if (lookActionRef == null)
            {
                Debug.LogWarning($"Could not locate Player/Look InputActionReference inside '{InputActionsPath}'.");
            }

            DollMovementConfig config = GetOrCreateMovementConfig();
            DollSwingConfig swingConfig = GetOrCreateSwingConfig();

            Material floorMat = GetOrCreateUrpMaterial("Mat_Greybox_Floor", new Color(0.24f, 0.25f, 0.28f));
            Material blockMat = GetOrCreateUrpMaterial("Mat_Greybox_Block", new Color(0.55f, 0.50f, 0.44f));
            Material overhangMat = GetOrCreateUrpMaterial("Mat_Greybox_Overhang", new Color(0.42f, 0.49f, 0.56f));
            Material shelfMat = GetOrCreateUrpMaterial("Mat_Greybox_Shelf", new Color(0.58f, 0.39f, 0.28f));
            Material dollMat = GetOrCreateUrpMaterial("Mat_Greybox_Doll", new Color(0.86f, 0.78f, 0.68f));
            Material visorMat = GetOrCreateUrpMaterial("Mat_Greybox_Visor", new Color(0.18f, 0.22f, 0.28f));
            Material anchorIdleMat = GetOrCreateUrpMaterial("Mat_Greybox_AnchorIdle", new Color(0.76f, 0.58f, 0.28f));
            Material anchorTargetedMat = GetOrCreateUrpUnlitMaterial("Mat_Greybox_AnchorTargeted", new Color(0.20f, 0.95f, 0.92f));
            Material threadMat = GetOrCreateUrpUnlitMaterial("Mat_Greybox_Thread", new Color(0.95f, 0.92f, 0.84f));

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup Dev Greybox Prototype");
            int undoGroup = Undo.GetCurrentGroup();

            DestroyExistingRootsByName(activeScene, EnvironmentRootName);
            DestroyExistingRootsByName(activeScene, PlayerRootName);
            DestroyExistingRootsByName(activeScene, CameraRigName);

            Camera mainCamera = EnsureMainCameraWithBrain();
            BuildGreyboxEnvironment(floorMat, blockMat, overhangMat, shelfMat, anchorIdleMat, anchorTargetedMat);

            GameObject playerRoot = BuildPlayerDoll(
                config,
                swingConfig,
                inputActions,
                dollMat,
                visorMat,
                threadMat,
                mainCamera.transform,
                out Transform cameraTarget,
                out DollInputReader inputReader);

            CinemachineInputAxisController axisController = BuildCinemachineRig(cameraTarget, lookActionRef);
            WireCameraInputController(inputReader, axisController);

            EditorSceneManager.MarkSceneDirty(activeScene);
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = playerRoot;

            Debug.Log(
                "Dev Greybox Prototype setup complete. Press Play, click Game View to lock cursor, " +
                "and test WASD / Shift (Sprint) / C (Toggle Crouch) / Space (Jump & Mid-Swing Vault) / " +
                "Hold Right Mouse (Thread Swing) / Esc (Unlock Cursor).",
                playerRoot);
        }

        private static void DestroyExistingRootsByName(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == rootName)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
            }
        }

        private static Camera EnsureMainCameraWithBrain()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                mainCam = Object.FindFirstObjectByType<Camera>();
            }

            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
            }

            if (mainCam.GetComponent<CinemachineBrain>() == null)
            {
                Undo.AddComponent<CinemachineBrain>(mainCam.gameObject);
            }

            return mainCam;
        }

        private static GameObject BuildGreyboxEnvironment(
            Material floorMat,
            Material blockMat,
            Material overhangMat,
            Material shelfMat,
            Material anchorIdleMat,
            Material anchorTargetedMat)
        {
            GameObject envRoot = new GameObject(EnvironmentRootName);

            // Floor: 40x40 top surface at Y = 0
            CreateBox("Floor", envRoot.transform, new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), floorMat);

            // Step-up curb (0.30u) to verify CharacterController stepOffset (0.35u)
            CreateBox("StepUp_030", envRoot.transform, new Vector3(-4f, 0.15f, 5f), new Vector3(3f, 0.30f, 3f), blockMat);

            // Climbable / jumpable progression blocks (0.9u, 1.5u, 2.1u)
            CreateBox("Block_090", envRoot.transform, new Vector3(0f, 0.45f, 6f), new Vector3(2.8f, 0.9f, 2.8f), blockMat);
            CreateBox("Block_150", envRoot.transform, new Vector3(3.2f, 0.75f, 6f), new Vector3(2.8f, 1.5f, 2.8f), blockMat);
            CreateBox("Block_210", envRoot.transform, new Vector3(6.4f, 1.05f, 6f), new Vector3(2.8f, 2.1f, 2.8f), blockMat);

            // Gap platforms to verify coyote time + jump buffering
            CreateBox("Gap_Platform_A", envRoot.transform, new Vector3(6.4f, 0.75f, 11.2f), new Vector3(3.0f, 1.5f, 3.0f), blockMat);
            CreateBox("Gap_Platform_B", envRoot.transform, new Vector3(6.4f, 0.75f, 16.8f), new Vector3(3.5f, 1.5f, 3.5f), blockMat);

            // Low overhang tunnel with exact 1.05u clearance (standing doll = 1.4u, crouched = 0.85u)
            GameObject overhangGroup = new GameObject("Crouch_Overhang_105");
            overhangGroup.transform.SetParent(envRoot.transform, false);
            CreateBox("Pillar_Left", overhangGroup.transform, new Vector3(-6.5f, 1.025f, 10f), new Vector3(0.8f, 2.05f, 4.5f), overhangMat);
            CreateBox("Pillar_Right", overhangGroup.transform, new Vector3(-2.5f, 1.025f, 10f), new Vector3(0.8f, 2.05f, 4.5f), overhangMat);
            CreateBox("Overhang_Roof", overhangGroup.transform, new Vector3(-4.5f, 1.55f, 10f), new Vector3(4.8f, 1.0f, 4.5f), overhangMat);

            // Back wall to verify CinemachineDeoccluder obstacle avoidance
            CreateBox("Deoccluder_TestWall", envRoot.transform, new Vector3(0f, 2.5f, -6f), new Vector3(8f, 5f, 0.6f), overhangMat);

            // Thread-swinging playground along the open left corridor (X = -13)
            GameObject swingCourse = new GameObject("Swing_Course");
            swingCourse.transform.SetParent(envRoot.transform, false);

            CreateBox(
                "Swing_Start_Platform",
                swingCourse.transform,
                new Vector3(-13.0f, 0.75f, -15.5f),
                new Vector3(4.0f, 1.5f, 4.0f),
                blockMat);

            // High shelf (top Y = 4.2u): unreachable by normal 2.3u jump, reachable via swing-release Space vault
            CreateBox(
                "High_Shelf_Platform",
                swingCourse.transform,
                new Vector3(-13.0f, 4.0f, 17.8f),
                new Vector3(5.0f, 0.4f, 3.6f),
                shelfMat);
            CreateBox(
                "High_Shelf_BackWall",
                swingCourse.transform,
                new Vector3(-13.0f, 4.0f, 19.8f),
                new Vector3(6.0f, 8.0f, 0.4f),
                overhangMat);
            CreateBox(
                "Shelf_Bracket_L",
                swingCourse.transform,
                new Vector3(-15.0f, 3.4f, 19.0f),
                new Vector3(0.3f, 0.8f, 1.4f),
                overhangMat);
            CreateBox(
                "Shelf_Bracket_R",
                swingCourse.transform,
                new Vector3(-11.0f, 3.4f, 19.0f),
                new Vector3(0.3f, 0.8f, 1.4f),
                overhangMat);

            // 4 elevated anchors spaced for continuous back-to-back swinging across the room
            CreateGrappleAnchor("ANCHOR_Grapple_01", swingCourse.transform, new Vector3(-13.0f, 9.0f, -10.0f), anchorIdleMat, anchorTargetedMat);
            CreateGrappleAnchor("ANCHOR_Grapple_02", swingCourse.transform, new Vector3(-13.0f, 9.0f, -2.0f), anchorIdleMat, anchorTargetedMat);
            CreateGrappleAnchor("ANCHOR_Grapple_03", swingCourse.transform, new Vector3(-13.0f, 9.0f, 6.0f), anchorIdleMat, anchorTargetedMat);
            CreateGrappleAnchor("ANCHOR_Grapple_04", swingCourse.transform, new Vector3(-13.0f, 10.2f, 12.0f), anchorIdleMat, anchorTargetedMat);

            Undo.RegisterCreatedObjectUndo(envRoot, "Create Greybox Environment");
            return envRoot;
        }

        private static GameObject BuildPlayerDoll(
            DollMovementConfig config,
            DollSwingConfig swingConfig,
            InputActionAsset inputActions,
            Material dollMat,
            Material visorMat,
            Material threadMat,
            Transform mainCameraTransform,
            out Transform cameraTarget,
            out DollInputReader inputReader)
        {
            GameObject playerRoot = new GameObject(PlayerRootName);
            playerRoot.tag = "Player";
            playerRoot.transform.position = Vector3.zero;
            playerRoot.transform.rotation = Quaternion.identity;

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.height = config.StandingHeight;
            cc.radius = config.ControllerRadius;
            cc.center = new Vector3(0f, config.StandingHeight * 0.5f, 0f);
            cc.skinWidth = config.SkinWidth;
            cc.stepOffset = config.StepOffset;
            cc.slopeLimit = config.SlopeLimit;

            // Visual pivot at local Y = 0 so vertical scaling keeps feet planted on the floor
            GameObject visualPivot = new GameObject("Visual");
            visualPivot.transform.SetParent(playerRoot.transform, false);
            visualPivot.transform.localPosition = Vector3.zero;
            visualPivot.transform.localScale = Vector3.one;

            GameObject bodyCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyCapsule.name = "BodyCapsule";
            Object.DestroyImmediate(bodyCapsule.GetComponent<Collider>());
            bodyCapsule.transform.SetParent(visualPivot.transform, false);
            bodyCapsule.transform.localPosition = new Vector3(0f, config.StandingHeight * 0.5f, 0f);
            float diameter = config.ControllerRadius * 2f;
            bodyCapsule.transform.localScale = new Vector3(diameter, config.StandingHeight * 0.5f, diameter);
            ApplyMaterial(bodyCapsule, dollMat);

            GameObject facingIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facingIndicator.name = "FacingIndicator";
            Object.DestroyImmediate(facingIndicator.GetComponent<Collider>());
            facingIndicator.transform.SetParent(visualPivot.transform, false);
            facingIndicator.transform.localPosition = new Vector3(0f, config.StandingHeight * 0.76f, config.ControllerRadius * 0.85f);
            facingIndicator.transform.localScale = new Vector3(0.26f, 0.14f, 0.18f);
            ApplyMaterial(facingIndicator, visorMat);

            GameObject camTargetGo = new GameObject("CameraTarget");
            camTargetGo.transform.SetParent(playerRoot.transform, false);
            camTargetGo.transform.localPosition = new Vector3(0f, config.StandingCameraTargetHeight, 0f);
            camTargetGo.transform.localScale = Vector3.one;
            cameraTarget = camTargetGo.transform;

            GameObject threadOriginGo = new GameObject("ThreadOrigin");
            threadOriginGo.transform.SetParent(playerRoot.transform, false);
            threadOriginGo.transform.localPosition = new Vector3(0.18f, 0.95f, 0.24f);
            threadOriginGo.transform.localScale = Vector3.one;

            LineRenderer threadLine = threadOriginGo.AddComponent<LineRenderer>();
            threadLine.useWorldSpace = true;
            threadLine.positionCount = 12;
            threadLine.startWidth = 0.045f;
            threadLine.endWidth = 0.03f;
            threadLine.numCapVertices = 4;
            threadLine.numCornerVertices = 4;
            threadLine.shadowCastingMode = ShadowCastingMode.Off;
            threadLine.receiveShadows = false;
            if (threadMat != null)
            {
                threadLine.sharedMaterial = threadMat;
            }
            threadLine.enabled = false;

            inputReader = playerRoot.AddComponent<DollInputReader>();
            SerializedObject inputSo = new SerializedObject(inputReader);
            inputSo.FindProperty("inputActions").objectReferenceValue = inputActions;
            inputSo.FindProperty("crouchToggle").boolValue = true;
            inputSo.FindProperty("lockCursorOnPlay").boolValue = true;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            DollMotor motor = playerRoot.AddComponent<DollMotor>();
            DollSwingController swingController = playerRoot.AddComponent<DollSwingController>();
            DollThreadVisual threadVisual = playerRoot.AddComponent<DollThreadVisual>();

            SerializedObject swingSo = new SerializedObject(swingController);
            swingSo.FindProperty("config").objectReferenceValue = swingConfig;
            swingSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            swingSo.FindProperty("motor").objectReferenceValue = motor;
            swingSo.FindProperty("cameraTransform").objectReferenceValue = mainCameraTransform;
            swingSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject motorSo = new SerializedObject(motor);
            motorSo.FindProperty("config").objectReferenceValue = config;
            motorSo.FindProperty("inputReader").objectReferenceValue = inputReader;
            motorSo.FindProperty("swingController").objectReferenceValue = swingController;
            motorSo.FindProperty("visualRoot").objectReferenceValue = visualPivot.transform;
            motorSo.FindProperty("cameraTarget").objectReferenceValue = cameraTarget;
            motorSo.FindProperty("cameraTransform").objectReferenceValue = mainCameraTransform;
            motorSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject threadVisualSo = new SerializedObject(threadVisual);
            threadVisualSo.FindProperty("swingController").objectReferenceValue = swingController;
            threadVisualSo.FindProperty("threadOrigin").objectReferenceValue = threadOriginGo.transform;
            threadVisualSo.FindProperty("lineRenderer").objectReferenceValue = threadLine;
            threadVisualSo.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(playerRoot, "Create Player Doll");
            return playerRoot;
        }

        private static CinemachineInputAxisController BuildCinemachineRig(
            Transform cameraTarget,
            InputActionReference lookActionRef)
        {
            GameObject rigGo = new GameObject(CameraRigName);
            rigGo.transform.position = new Vector3(0f, 2.2f, -4.2f);

            CinemachineCamera vcam = rigGo.AddComponent<CinemachineCamera>();
            vcam.Target = new CameraTarget
            {
                TrackingTarget = cameraTarget,
                LookAtTarget = cameraTarget,
                CustomLookAtTarget = false
            };
            vcam.Lens = LensSettings.Default;
            vcam.Lens.FieldOfView = 58f;
            vcam.Lens.NearClipPlane = 0.1f;
            vcam.Lens.FarClipPlane = 500f;

            CinemachineOrbitalFollow orbital = rigGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.TargetOffset = Vector3.zero;
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = 4.2f;
            orbital.TrackerSettings = new TrackerSettings
            {
                BindingMode = BindingMode.WorldSpace,
                PositionDamping = new Vector3(0.08f, 0.12f, 0.08f),
                AngularDampingMode = AngularDampingMode.Euler,
                RotationDamping = Vector3.zero,
                QuaternionDamping = 0f
            };
            orbital.HorizontalAxis = new InputAxis
            {
                Value = 0f,
                Center = 0f,
                Range = new Vector2(-180f, 180f),
                Wrap = true,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.VerticalAxis = new InputAxis
            {
                Value = 18f,
                Center = 18f,
                Range = new Vector2(-20f, 65f),
                Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };
            orbital.RadialAxis = new InputAxis
            {
                Value = 1f,
                Center = 1f,
                Range = new Vector2(1f, 1f),
                Wrap = false,
                Recentering = new InputAxis.RecenteringSettings { Enabled = false, Wait = 1f, Time = 2f }
            };

            CinemachineRotationComposer composer = rigGo.AddComponent<CinemachineRotationComposer>();
            composer.CenterOnActivate = true;
            composer.TargetOffset = Vector3.zero;
            composer.Damping = new Vector2(0.08f, 0.08f);
            composer.Composition = ScreenComposerSettings.Default;

            CinemachineDeoccluder deoccluder = rigGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~0;
            deoccluder.IgnoreTag = "Player";
            deoccluder.TransparentLayers = 0;
            deoccluder.MinimumDistanceFromTarget = 0.4f;
            deoccluder.AvoidObstacles = new CinemachineDeoccluder.ObstacleAvoidance
            {
                Enabled = true,
                DistanceLimit = 0f,
                MinimumOcclusionTime = 0f,
                CameraRadius = 0.25f,
                UseFollowTarget = new CinemachineDeoccluder.ObstacleAvoidance.FollowTargetSettings
                {
                    Enabled = false,
                    YOffset = 0f
                },
                Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                MaximumEffort = 4,
                SmoothingTime = 0f,
                Damping = 0.35f,
                DampingWhenOccluded = 0.15f
            };
            deoccluder.ShotQualityEvaluation.Enabled = false;

            CinemachineInputAxisController axisController = rigGo.AddComponent<CinemachineInputAxisController>();
            axisController.PlayerIndex = -1;
            axisController.AutoEnableInputs = true;
            axisController.ScanRecursively = false;
            axisController.SynchronizeControllers();

            for (int i = 0; i < axisController.Controllers.Count; i++)
            {
                CinemachineInputAxisController.Controller ctrl = axisController.Controllers[i];
                if (ctrl.Name == "Look Orbit X")
                {
                    ctrl.Enabled = true;
                    ctrl.Input.InputAction = lookActionRef;
                    ctrl.Input.Gain = 1f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.02f, DecelTime = 0.04f };
                }
                else if (ctrl.Name == "Look Orbit Y")
                {
                    ctrl.Enabled = true;
                    ctrl.Input.InputAction = lookActionRef;
                    ctrl.Input.Gain = -1f;
                    ctrl.Input.CancelDeltaTime = false;
                    ctrl.Driver = new DefaultInputAxisDriver { AccelTime = 0.02f, DecelTime = 0.04f };
                }
                else
                {
                    ctrl.Enabled = false;
                    ctrl.Input.InputAction = null;
                }
            }

            EditorUtility.SetDirty(axisController);
            EditorUtility.SetDirty(rigGo);
            Undo.RegisterCreatedObjectUndo(rigGo, "Create Cinemachine Third-Person Rig");
            return axisController;
        }

        private static void WireCameraInputController(
            DollInputReader inputReader,
            CinemachineInputAxisController axisController)
        {
            SerializedObject inputSo = new SerializedObject(inputReader);
            inputSo.FindProperty("cameraInputController").objectReferenceValue = axisController;
            inputSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(inputReader);
        }

        private static DollMovementConfig GetOrCreateMovementConfig()
        {
            DollMovementConfig existing = AssetDatabase.LoadAssetAtPath<DollMovementConfig>(ConfigAssetPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureAssetFolder(ConfigFolderPath);

            DollMovementConfig created = ScriptableObject.CreateInstance<DollMovementConfig>();
            AssetDatabase.CreateAsset(created, ConfigAssetPath);
            AssetDatabase.SaveAssets();
            return created;
        }

        private static DollSwingConfig GetOrCreateSwingConfig()
        {
            DollSwingConfig existing = AssetDatabase.LoadAssetAtPath<DollSwingConfig>(SwingConfigAssetPath);
            if (existing != null)
            {
                return existing;
            }

            EnsureAssetFolder(ConfigFolderPath);

            DollSwingConfig created = ScriptableObject.CreateInstance<DollSwingConfig>();
            AssetDatabase.CreateAsset(created, SwingConfigAssetPath);
            AssetDatabase.SaveAssets();
            return created;
        }

        private static Material GetOrCreateUrpMaterial(string assetName, Color baseColor)
        {
            string matPath = $"{MaterialsFolderPath}/{assetName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                return existing;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                return null;
            }

            EnsureAssetFolder(MaterialsFolderPath);

            Material mat = new Material(urpLit);
            mat.SetColor("_BaseColor", baseColor);
            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreateUrpUnlitMaterial(string assetName, Color baseColor)
        {
            string matPath = $"{MaterialsFolderPath}/{assetName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                return existing;
            }

            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit == null)
            {
                urpUnlit = Shader.Find("Sprites/Default");
            }

            if (urpUnlit == null)
            {
                return null;
            }

            EnsureAssetFolder(MaterialsFolderPath);

            Material mat = new Material(urpUnlit);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }

            AssetDatabase.CreateAsset(mat, matPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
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

        private static InputActionReference FindInputActionReference(
            string assetPath,
            string mapName,
            string actionName)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is InputActionReference actionRef
                    && actionRef.action != null
                    && actionRef.action.actionMap != null
                    && actionRef.action.actionMap.name == mapName
                    && actionRef.action.name == actionName)
                {
                    return actionRef;
                }
            }

            return null;
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.transform.localScale = localScale;
            ApplyMaterial(box, material);
            return box;
        }

        private static GrappleAnchor CreateGrappleAnchor(
            string name,
            Transform parent,
            Vector3 localPosition,
            Material idleMaterial,
            Material targetedMaterial)
        {
            GameObject anchorGo = new GameObject(name);
            anchorGo.transform.SetParent(parent, false);
            anchorGo.transform.localPosition = localPosition;
            anchorGo.transform.localScale = Vector3.one;

            GameObject idleMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            idleMarker.name = "Marker_Idle";
            Object.DestroyImmediate(idleMarker.GetComponent<Collider>());
            idleMarker.transform.SetParent(anchorGo.transform, false);
            idleMarker.transform.localPosition = Vector3.zero;
            idleMarker.transform.localScale = Vector3.one * 0.38f;
            ApplyMaterial(idleMarker, idleMaterial);

            GameObject targetedMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            targetedMarker.name = "Marker_Targeted";
            Object.DestroyImmediate(targetedMarker.GetComponent<Collider>());
            targetedMarker.transform.SetParent(anchorGo.transform, false);
            targetedMarker.transform.localPosition = Vector3.zero;
            targetedMarker.transform.localScale = Vector3.one * 0.62f;
            ApplyMaterial(targetedMarker, targetedMaterial);
            targetedMarker.SetActive(false);

            GrappleAnchor anchor = anchorGo.AddComponent<GrappleAnchor>();
            SerializedObject anchorSo = new SerializedObject(anchor);
            anchorSo.FindProperty("idleVisual").objectReferenceValue = idleMarker;
            anchorSo.FindProperty("targetedVisual").objectReferenceValue = targetedMarker;
            anchorSo.ApplyModifiedPropertiesWithoutUndo();

            return anchor;
        }

        private static void ApplyMaterial(GameObject target, Material material)
        {
            if (material != null && target.TryGetComponent(out Renderer renderer))
            {
                renderer.sharedMaterial = material;
            }
        }
    }
}
