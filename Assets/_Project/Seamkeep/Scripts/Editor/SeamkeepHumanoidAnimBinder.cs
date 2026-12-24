using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Seamkeep.Editor
{
    /// <summary>
    /// Sprint 1.9 — Automated Unity Humanoid Rig, CC0 Animation Importer & Foot-IK AnimatorController Binder.
    /// - Configures SK_SeamDoll.fbx as ModelImporterAnimationType.Human (CreateFromThisModel)
    ///   and hard-asserts avatar.isValid && avatar.isHuman.
    /// - Configures all 13 CC0 Humanoid clips in Assets/_Project/Seamkeep/Art/Animations/CC0_Humanoid/
    ///   as Humanoid with Bake Into Pose on Root Rotation, Root Position Y (Feet for grounded, Original
    ///   for airborne/climb), and Root Position XZ (zero root-motion drift).
    /// - Generates AC_SeamDoll.controller with Foot IK (state.iKOnFeet = true) on all grounded states
    ///   and speed multipliers calibrated to Walk = 2.40, Run = 4.65, CrouchWalk = 1.60, Push = 1.75.
    /// </summary>
    public static class SeamkeepHumanoidAnimBinder
    {
        public const string Cc0AnimFolder = "Assets/_Project/Seamkeep/Art/Animations/CC0_Humanoid";
        public const string Cc0SourceAvatarPath = Cc0AnimFolder + "/CC0_SourceAvatar.fbx";

        public readonly struct HumanoidClipSpec
        {
            public readonly string ClipName;
            public readonly bool Looping;
            public readonly bool BakeFeetY;
            public readonly float PlaybackSpeed;

            public HumanoidClipSpec(string clipName, bool looping, bool bakeFeetY, float playbackSpeed)
            {
                ClipName = clipName;
                Looping = looping;
                BakeFeetY = bakeFeetY;
                PlaybackSpeed = playbackSpeed;
            }

            public string AssetPath => $"{Cc0AnimFolder}/{ClipName}.fbx";
        }

        public static readonly HumanoidClipSpec[] ClipSpecs =
        {
            new HumanoidClipSpec("Anim_Idle",         looping: true,  bakeFeetY: true,  playbackSpeed: 1.00f),
            new HumanoidClipSpec("Anim_Walk",         looping: true,  bakeFeetY: true,  playbackSpeed: 3.00f),
            new HumanoidClipSpec("Anim_Run",          looping: true,  bakeFeetY: true,  playbackSpeed: 2.20f),
            new HumanoidClipSpec("Anim_CrouchIdle",   looping: true,  bakeFeetY: true,  playbackSpeed: 1.00f),
            new HumanoidClipSpec("Anim_CrouchWalk",   looping: true,  bakeFeetY: true,  playbackSpeed: 3.40f),
            new HumanoidClipSpec("Anim_JumpStart",    looping: false, bakeFeetY: false, playbackSpeed: 1.70f),
            new HumanoidClipSpec("Anim_Fall",         looping: true,  bakeFeetY: false, playbackSpeed: 1.00f),
            new HumanoidClipSpec("Anim_LandSettle",   looping: false, bakeFeetY: true,  playbackSpeed: 1.85f),
            new HumanoidClipSpec("Anim_Push",         looping: true,  bakeFeetY: true,  playbackSpeed: 3.20f),
            new HumanoidClipSpec("Anim_LedgeClimb",   looping: false, bakeFeetY: false, playbackSpeed: 3.30f),
            new HumanoidClipSpec("Anim_BrakeStop",    looping: false, bakeFeetY: true,  playbackSpeed: 2.20f),
            new HumanoidClipSpec("Anim_Idle_BoredA",  looping: false, bakeFeetY: true,  playbackSpeed: 1.00f),
            new HumanoidClipSpec("Anim_Idle_BoredB",  looping: false, bakeFeetY: true,  playbackSpeed: 1.40f),
        };

        public static readonly string[] GroundedFootIkStates =
        {
            "Locomotion",
            "CrouchLocomotion",
            "Push",
            "LandSettle",
            "BrakeStop",
            "IdleBoredA",
            "IdleBoredB",
        };

        /// <summary>
        /// Configures SK_SeamDoll.fbx as Unity Humanoid T-Pose, remaps its 9 matte URP materials,
        /// and hard-asserts a valid Humanoid Avatar.
        /// </summary>
        public static Avatar ConfigureDollHumanoidFbx(string dollFbxPath, string dollMaterialsFolder, IReadOnlyList<string> materialNames)
        {
            ModelImporter importer = AssetImporter.GetAtPath(dollFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[Seamkeep Humanoid] SK_SeamDoll.fbx not found at '{dollFbxPath}'. Run build_seamdoll_rigged.py first.");
                return null;
            }

            importer.globalScale = 1.0f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.humanDescription = CreateAutoMapHumanDescription();

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            if (materialNames != null)
            {
                for (int i = 0; i < materialNames.Count; i++)
                {
                    string matName = materialNames[i];
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{dollMaterialsFolder}/{matName}.mat");
                    if (mat != null)
                    {
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
                    }
                }
            }

            importer.SaveAndReimport();

            Avatar avatar = LoadAvatarFromAsset(dollFbxPath);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError(
                    $"[Seamkeep Humanoid] HARD ASSERT FAILED on '{dollFbxPath}': " +
                    $"avatar={(avatar != null ? avatar.name : "null")}, isValid={(avatar != null && avatar.isValid)}, isHuman={(avatar != null && avatar.isHuman)}");
                return null;
            }

            return avatar;
        }

        /// <summary>
        /// Configures the pure REST T-Pose CC0_SourceAvatar.fbx (0.00 deg rest yaw/roll, UpperChest mapped)
        /// so all 13 CC0 clips share one clean Avatar via CopyFromOther — completely eliminating Frame-0
        /// rest-pose subtraction twist!
        /// </summary>
        public static Avatar ConfigureCc0SourceAvatar()
        {
            ModelImporter importer = AssetImporter.GetAtPath(Cc0SourceAvatarPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[Seamkeep Humanoid] Missing pure T-Pose source avatar FBX at '{Cc0SourceAvatarPath}'. Run convert_cc0_anims_to_fbx.py first.");
                return null;
            }

            importer.globalScale = 1.0f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.humanDescription = CreateAutoMapHumanDescription();
            importer.SaveAndReimport();

            EnsureUpperChestAndCleanEyeMapping(importer);
            importer.SaveAndReimport();

            Avatar avatar = LoadAvatarFromAsset(Cc0SourceAvatarPath);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError(
                    $"[Seamkeep Humanoid] HARD ASSERT FAILED on CC0_SourceAvatar '{Cc0SourceAvatarPath}': " +
                    $"avatar={(avatar != null ? avatar.name : "null")}, isValid={(avatar != null && avatar.isValid)}, isHuman={(avatar != null && avatar.isHuman)}");
                return null;
            }

            return avatar;
        }

        /// <summary>
        /// Configures all 13 individual CC0 Humanoid clip FBXs to share the pure REST T-Pose
        /// CC0_SourceAvatar (CopyFromOther), keeping our Blender-zeroed 0.0 deg straight orientation
        /// (Bake Into Pose -> Original) and Feet/Original Y grounding with zero root drift.
        /// </summary>
        public static Dictionary<string, AnimationClip> ConfigureAndLoadCc0HumanoidClips()
        {
            Dictionary<string, AnimationClip> result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            Avatar cc0SourceAvatar = ConfigureCc0SourceAvatar();
            if (cc0SourceAvatar == null)
            {
                return result;
            }

            for (int i = 0; i < ClipSpecs.Length; i++)
            {
                HumanoidClipSpec spec = ClipSpecs[i];
                string path = spec.AssetPath;
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogError($"[Seamkeep Humanoid] Missing CC0 Humanoid clip FBX: '{path}'. Run Tools/Python/fetch_cc0_animations.py first.");
                    continue;
                }

                importer.globalScale = 1.0f;
                importer.useFileScale = true;
                importer.bakeAxisConversion = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.addCollider = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;

                // Share the pure REST T-Pose CC0_SourceAvatar so Unity NEVER treats Frame 0 of Run/Walk as T-Pose!
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = cc0SourceAvatar;
                importer.importAnimation = true;
                importer.resampleCurves = true;
                importer.animationCompression = ModelImporterAnimationCompression.Optimal;

                ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
                if (defaults == null || defaults.Length == 0)
                {
                    importer.SaveAndReimport();
                    defaults = importer.defaultClipAnimations;
                }

                if (defaults != null && defaults.Length > 0)
                {
                    ModelImporterClipAnimation clip = defaults[0];
                    clip.name = spec.ClipName;
                    clip.loopTime = spec.Looping;
                    clip.loopPose = spec.Looping;

                    // All clips are already mathematically zeroed to 0.0 deg straight (+Z) in Blender,
                    // so Bake Into Pose -> Original preserves exact 0.0 deg without Body-Orientation heuristic skew!
                    clip.lockRootRotation = true;
                    clip.keepOriginalOrientation = true;
                    clip.rotationOffset = 0f;

                    clip.lockRootHeightY = true;
                    clip.keepOriginalPositionY = !spec.BakeFeetY;
                    clip.heightFromFeet = spec.BakeFeetY;

                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalPositionXZ = true;

                    importer.clipAnimations = new[] { clip };
                }

                importer.SaveAndReimport();

                AnimationClip loaded = LoadPrimaryClipFromFbx(path);
                if (loaded != null)
                {
                    result[spec.ClipName] = loaded;
                }
                else
                {
                    Debug.LogError($"[Seamkeep Humanoid] Failed to load AnimationClip sub-asset from '{path}'.");
                }
            }

            return result;
        }

        /// <summary>
        /// Generates AC_SeamDoll.controller with Humanoid BlendTrees, calibrated speed multipliers,
        /// and Foot IK (state.iKOnFeet = true) enabled on all grounded states.
        /// </summary>
        public static AnimatorController BuildHumanoidAnimatorController(
            string controllerPath,
            Dictionary<string, AnimationClip> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
            {
                AssetDatabase.DeleteAsset(controllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);

            // Enable Base Layer IK Pass so OnAnimatorIK fires for Hand Surface IK & Foot-Plant Stabilization!
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // 1. Standing 1D Locomotion BlendTree (Idle 0.00 / Walk 2.10 / Run 4.65) + Foot IK ON
            AnimatorState locomotionState = sm.AddState("Locomotion", new Vector3(260f, 120f, 0f));
            locomotionState.iKOnFeet = true;
            sm.defaultState = locomotionState;

            BlendTree locoTree = new BlendTree
            {
                name = "LocomotionBlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locoTree, controller);
            AddBlendChild(locoTree, clips, "Anim_Idle", 0.00f, GetSpecSpeed("Anim_Idle"));
            AddBlendChild(locoTree, clips, "Anim_Walk", 2.10f, GetSpecSpeed("Anim_Walk"));
            AddBlendChild(locoTree, clips, "Anim_Run",  4.65f, GetSpecSpeed("Anim_Run"));
            locomotionState.motion = locoTree;

            // 2. Grounded Crouch 1D BlendTree (CrouchIdle 0.00 / CrouchWalk 1.25) + Foot IK ON
            AnimatorState crouchLocoState = sm.AddState("CrouchLocomotion", new Vector3(260f, 340f, 0f));
            crouchLocoState.iKOnFeet = true;

            BlendTree crouchTree = new BlendTree
            {
                name = "CrouchLocomotionBlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(crouchTree, controller);
            AddBlendChild(crouchTree, clips, "Anim_CrouchIdle", 0.00f, GetSpecSpeed("Anim_CrouchIdle"));
            AddBlendChild(crouchTree, clips, "Anim_CrouchWalk", 1.25f, GetSpecSpeed("Anim_CrouchWalk"));
            crouchLocoState.motion = crouchTree;

            // 3. Grounded Action / Push / Bored-Idle States (Foot IK ON)
            AnimatorState brakeState  = AddClipState(sm, "BrakeStop",  clips, "Anim_BrakeStop",   new Vector3(260f, 240f, 0f), GetSpecSpeed("Anim_BrakeStop"),  ikOnFeet: true);
            AnimatorState landState   = AddClipState(sm, "LandSettle", clips, "Anim_LandSettle",  new Vector3(540f, 240f, 0f), GetSpecSpeed("Anim_LandSettle"), ikOnFeet: true);
            AddClipState(sm, "Push", clips, "Anim_Push", new Vector3(260f, -100f, 0f), GetSpecSpeed("Anim_Push"), ikOnFeet: true);
            AnimatorState boredAState = AddClipState(sm, "IdleBoredA", clips, "Anim_Idle_BoredA", new Vector3(-20f, 60f, 0f),  GetSpecSpeed("Anim_Idle_BoredA"), ikOnFeet: true);
            AnimatorState boredBState = AddClipState(sm, "IdleBoredB", clips, "Anim_Idle_BoredB", new Vector3(-20f, 160f, 0f), GetSpecSpeed("Anim_Idle_BoredB"), ikOnFeet: true);

            // 4. Airborne & LedgeClimb States (Foot IK OFF so airborne/mantle feet stay free!)
            AnimatorState jumpState   = AddClipState(sm, "JumpStart",  clips, "Anim_JumpStart",   new Vector3(540f, 40f, 0f),  GetSpecSpeed("Anim_JumpStart"),  ikOnFeet: false);
            AnimatorState fallState   = AddClipState(sm, "Fall",       clips, "Anim_Fall",        new Vector3(540f, 140f, 0f), GetSpecSpeed("Anim_Fall"),       ikOnFeet: false);
            AnimatorState ledgeState  = AddClipState(sm, "LedgeClimb", clips, "Anim_LedgeClimb",  new Vector3(260f, 0f, 0f),   GetSpecSpeed("Anim_LedgeClimb"), ikOnFeet: false);

            AddExitTransition(jumpState,   fallState,       exitTime: 0.85f, duration: 0.14f);
            AddExitTransition(brakeState,  locomotionState, exitTime: 0.78f, duration: 0.22f);
            AddExitTransition(landState,   locomotionState, exitTime: 0.78f, duration: 0.22f);
            AddExitTransition(ledgeState,  locomotionState, exitTime: 0.90f, duration: 0.16f);
            AddExitTransition(boredAState, locomotionState, exitTime: 0.82f, duration: 0.28f);
            AddExitTransition(boredBState, locomotionState, exitTime: 0.82f, duration: 0.28f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        public static Avatar LoadAvatarFromAsset(string assetPath)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Avatar av)
                {
                    return av;
                }
            }

            return null;
        }

        public static AnimationClip LoadPrimaryClipFromFbx(string assetPath)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    return clip;
                }
            }

            return null;
        }

        public static Dictionary<string, AnimationClip> LoadAllCc0Clips()
        {
            Dictionary<string, AnimationClip> map = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            for (int i = 0; i < ClipSpecs.Length; i++)
            {
                AnimationClip clip = LoadPrimaryClipFromFbx(ClipSpecs[i].AssetPath);
                if (clip != null)
                {
                    map[ClipSpecs[i].ClipName] = clip;
                }
            }

            return map;
        }

        private static void EnsureUpperChestAndCleanEyeMapping(ModelImporter importer)
        {
            HumanDescription hd = importer.humanDescription;
            if (hd.human == null || hd.human.Length == 0 || hd.skeleton == null || hd.skeleton.Length == 0)
            {
                return;
            }

            bool hasUpperChestSkeleton = false;
            for (int i = 0; i < hd.skeleton.Length; i++)
            {
                if (string.Equals(hd.skeleton[i].name, "UpperChest", StringComparison.Ordinal))
                {
                    hasUpperChestSkeleton = true;
                    break;
                }
            }

            List<HumanBone> cleaned = new List<HumanBone>(hd.human.Length + 1);
            bool hasUpperChestMapped = false;
            bool changed = false;

            for (int i = 0; i < hd.human.Length; i++)
            {
                HumanBone hb = hd.human[i];
                if (string.Equals(hb.humanName, "LeftEye", StringComparison.Ordinal)
                    || string.Equals(hb.humanName, "RightEye", StringComparison.Ordinal))
                {
                    changed = true;
                    continue;
                }

                if (string.Equals(hb.humanName, "UpperChest", StringComparison.Ordinal))
                {
                    hasUpperChestMapped = true;
                }

                cleaned.Add(hb);
            }

            if (hasUpperChestSkeleton && !hasUpperChestMapped)
            {
                cleaned.Add(new HumanBone
                {
                    humanName = "UpperChest",
                    boneName = "UpperChest",
                    limit = new HumanLimit { useDefaultValues = true }
                });
                changed = true;
            }

            if (changed)
            {
                hd.human = cleaned.ToArray();
                importer.humanDescription = hd;
            }
        }

        private static HumanDescription CreateAutoMapHumanDescription()
        {
            return new HumanDescription
            {
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0.0f,
                hasTranslationDoF = false
            };
        }

        private static float GetSpecSpeed(string clipName)
        {
            for (int i = 0; i < ClipSpecs.Length; i++)
            {
                if (string.Equals(ClipSpecs[i].ClipName, clipName, StringComparison.Ordinal))
                {
                    return ClipSpecs[i].PlaybackSpeed;
                }
            }

            return 1.0f;
        }

        private static void AddBlendChild(
            BlendTree tree,
            Dictionary<string, AnimationClip> clips,
            string clipName,
            float threshold,
            float timeScale)
        {
            if (clips.TryGetValue(clipName, out AnimationClip clip) && clip != null)
            {
                tree.AddChild(clip, threshold);
                ChildMotion[] children = tree.children;
                if (children.Length > 0)
                {
                    children[children.Length - 1].timeScale = timeScale;
                    tree.children = children;
                }
            }
            else
            {
                Debug.LogError($"[Seamkeep Humanoid] Missing AnimationClip '{clipName}' for BlendTree '{tree.name}'.");
            }
        }

        private static AnimatorState AddClipState(
            AnimatorStateMachine sm,
            string stateName,
            Dictionary<string, AnimationClip> clips,
            string clipName,
            Vector3 pos,
            float speed,
            bool ikOnFeet)
        {
            AnimatorState state = sm.AddState(stateName, pos);
            state.speed = speed;
            state.iKOnFeet = ikOnFeet;
            if (clips.TryGetValue(clipName, out AnimationClip clip) && clip != null)
            {
                state.motion = clip;
            }
            else
            {
                Debug.LogError($"[Seamkeep Humanoid] Missing AnimationClip '{clipName}' for state '{stateName}'.");
            }

            return state;
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.hasFixedDuration = true;
            tr.duration = duration;
        }
    }
}
