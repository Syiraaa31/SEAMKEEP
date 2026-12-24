using System;
using System.IO;
using Seamkeep.Core;
using UnityEditor;
using UnityEngine;

namespace Seamkeep.Editor
{
    /// <summary>
    /// Phase 4B-2.5a Asset Importer & Runtime Config Utility:
    /// - Configures all BedroomV4 Graphics & CC0 textures cleanly (maxTextureSize <= 1024, sRGB/linear/Normal/Alpha)
    /// - Configures all normalized BedroomV4 CC0 FBXs cleanly (10x scale baked, Lightmap UV2 ON, no embedded anims/cams/lights)
    /// - Ensures Resources/SeamkeepFrameRateConfig_Default.asset exists with MatchMonitor (Hz-sync) default
    /// </summary>
    public static class SeamkeepBedroomV4AssetImporter
    {
        public const string MenuPath = "Tools/Seamkeep/Phase 4B-2.5a - Configure BedroomV4 Assets";

        private const string TexturesRoot = "Assets/_Project/Seamkeep/Art/Textures/BedroomV4";
        private const string ModelsRoot = "Assets/_Project/Seamkeep/Art/Models/BedroomV4/CC0";
        private const string ResourcesFolder = "Assets/_Project/Seamkeep/Resources";
        private const string FrameRateAssetPath = ResourcesFolder + "/SeamkeepFrameRateConfig_Default.asset";

        [MenuItem(MenuPath, false, 23)]
        public static void ConfigureBedroomV4Assets()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureFrameRateConfigAsset();

            int texCount = 0;
            int maxPx = 0;
            int fbxCount = 0;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string texFullRoot = Path.Combine(projectRoot, TexturesRoot);
            if (Directory.Exists(texFullRoot))
            {
                string[] pngs = Directory.GetFiles(texFullRoot, "*.png", SearchOption.AllDirectories);
                for (int i = 0; i < pngs.Length; i++)
                {
                    string rel = GetAssetRelativePath(projectRoot, pngs[i]);
                    string name = Path.GetFileName(pngs[i]);
                    bool isNormal = name.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                    bool isMask = name.EndsWith("_MaskURP.png", StringComparison.OrdinalIgnoreCase);
                    bool isAlphaTransparent = name.IndexOf("stickers_glow", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("sunbeam_soft", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("dust_mote", StringComparison.OrdinalIgnoreCase) >= 0;

                    ConfigureTexture(rel, isNormal, isMask, isAlphaTransparent, maxSize: 1024);
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(rel);
                    if (tex != null)
                    {
                        texCount++;
                        int dim = Mathf.Max(tex.width, tex.height);
                        if (dim > maxPx) maxPx = dim;
                    }
                }
            }

            string fbxFullRoot = Path.Combine(projectRoot, ModelsRoot);
            if (Directory.Exists(fbxFullRoot))
            {
                string[] fbxs = Directory.GetFiles(fbxFullRoot, "*.fbx", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < fbxs.Length; i++)
                {
                    string rel = GetAssetRelativePath(projectRoot, fbxs[i]);
                    ConfigureFbx(rel);
                    fbxCount++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[BedroomV4 Asset Importer] Configured {texCount} texture(s) (max={maxPx}px <= 1024px), " +
                $"{fbxCount} CC0 FBX(s), and '{FrameRateAssetPath}' (MatchMonitor Hz-sync).");
        }

        private static void EnsureFrameRateConfigAsset()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Seamkeep", "Resources");
            }

            SeamkeepFrameRateConfig cfg = AssetDatabase.LoadAssetAtPath<SeamkeepFrameRateConfig>(FrameRateAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SeamkeepFrameRateConfig>();
                AssetDatabase.CreateAsset(cfg, FrameRateAssetPath);
                EditorUtility.SetDirty(cfg);
            }
        }

        private static void ConfigureTexture(
            string assetPath,
            bool isNormal,
            bool isLinearMask,
            bool alphaIsTransparency,
            int maxSize)
        {
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;

            bool changed = false;
            TextureImporterType wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType)
            {
                imp.textureType = wantType;
                changed = true;
            }

            if (!isNormal)
            {
                bool wantSrgb = !isLinearMask;
                if (imp.sRGBTexture != wantSrgb)
                {
                    imp.sRGBTexture = wantSrgb;
                    changed = true;
                }

                if (isLinearMask || alphaIsTransparency)
                {
                    if (imp.alphaSource != TextureImporterAlphaSource.FromInput)
                    {
                        imp.alphaSource = TextureImporterAlphaSource.FromInput;
                        changed = true;
                    }
                }

                if (imp.alphaIsTransparency != alphaIsTransparency)
                {
                    imp.alphaIsTransparency = alphaIsTransparency;
                    changed = true;
                }
            }

            if (imp.maxTextureSize != maxSize)
            {
                imp.maxTextureSize = maxSize;
                changed = true;
            }

            TextureImporterPlatformSettings defPlat = imp.GetDefaultPlatformTextureSettings();
            if (defPlat.maxTextureSize != maxSize)
            {
                defPlat.maxTextureSize = maxSize;
                imp.SetPlatformTextureSettings(defPlat);
                changed = true;
            }

            TextureImporterPlatformSettings winPlat = imp.GetPlatformTextureSettings("Standalone");
            if (winPlat.overridden && winPlat.maxTextureSize > maxSize)
            {
                winPlat.maxTextureSize = maxSize;
                imp.SetPlatformTextureSettings(winPlat);
                changed = true;
            }

            if (!isLinearMask && imp.anisoLevel < 8)
            {
                imp.anisoLevel = 8;
                changed = true;
            }

            if (changed)
            {
                imp.SaveAndReimport();
            }
        }

        private static void ConfigureFbx(string assetPath)
        {
            ModelImporter imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (imp == null) return;

            bool changed = false;
            if (Mathf.Abs(imp.globalScale - 1.0f) > 0.0001f) { imp.globalScale = 1.0f; changed = true; }
            if (!imp.useFileScale) { imp.useFileScale = true; changed = true; }
            if (imp.importAnimation) { imp.importAnimation = false; changed = true; }
            if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; changed = true; }
            if (imp.importCameras) { imp.importCameras = false; changed = true; }
            if (imp.importLights) { imp.importLights = false; changed = true; }
            if (!imp.generateSecondaryUV) { imp.generateSecondaryUV = true; changed = true; }
            if (imp.addCollider) { imp.addCollider = false; changed = true; }

            if (changed)
            {
                imp.SaveAndReimport();
            }
        }

        private static string GetAssetRelativePath(string projectRoot, string fullPath)
        {
            string rel = fullPath.Substring(projectRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return rel.Replace('\\', '/');
        }
    }
}
