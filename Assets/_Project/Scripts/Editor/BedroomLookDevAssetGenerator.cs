using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Phase 4A.5 Tactile PBR Look-Dev Asset Generator (strictly Unity Editor C# APIs — zero raw YAML edits):
    /// 1. Configures active URP Pipeline Asset (HDR + HDR Color Grading, SRP Batcher ON, clean Soft Shadows)
    ///    and URP Renderer SSAO Feature (downsampled 10x-scale soft crevice tuning for RTX 2050 60 FPS).
    /// 2. Creates/updates Assets/_Project/Settings/Bedroom_PostProcessProfile.asset (ACES, warm Bloom,
    ///    cozy Color Adjustments, soft Vignette, subtle far-only Gaussian DoF).
    /// 3. Procedurally synthesizes 1024x1024 seamless multi-octave matte PBR texture sets (Albedo + NormalMap +
    ///    physically calibrated _MetallicGlossMap with RGB=0 for all dielectrics) plus 2 shared 512x512 URP
    ///    Micro-Detail Normal Maps (Tex_Detail_WoodPores_Normal.png & Tex_Detail_FabricWeave_Normal.png).
    /// 4. Supports automatic drop-in CC0 PBR overrides under Assets/_Project/Art/Textures/CC0_Override/<MaterialKey>/
    ///    (albedo.png, normal.png, mask.png).
    /// 5. Creates/updates all URP Lit bedroom, doll, and atmosphere materials with 10x-scale UV tiling & micro-detail.
    /// </summary>
    public static class BedroomLookDevAssetGenerator
    {
        public const string TexturesFolder = "Assets/_Project/Art/Textures/Bedroom";
        public const string Cc0OverrideRootFolder = "Assets/_Project/Art/Textures/CC0_Override";
        public const string BedroomMaterialsFolder = "Assets/_Project/Art/Materials/Bedroom";
        public const string DollMaterialsFolder = "Assets/_Project/Art/Materials/Characters";
        public const string SettingsFolder = "Assets/_Project/Settings";
        public const string PostProcessProfilePath = SettingsFolder + "/Bedroom_PostProcessProfile.asset";
        public const string FallbackPcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        public const string FallbackPcRendererPath = "Assets/Settings/PC_Renderer.asset";

        public const string DetailWoodNormalName = "Tex_Detail_WoodPores_Normal";
        public const string DetailFabricNormalName = "Tex_Detail_FabricWeave_Normal";
        public const string DetailWoodNormalAssetPath = TexturesFolder + "/" + DetailWoodNormalName + ".png";
        public const string DetailFabricNormalAssetPath = TexturesFolder + "/" + DetailFabricNormalName + ".png";

        private const int PrimaryPbrResolution = 1024;
        private const int MetalPbrResolution = 512;
        private const int DetailNormalResolution = 512;

        public sealed class LookDevAssets
        {
            public VolumeProfile PostProcessProfile;
            public Dictionary<string, Material> BedroomMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, Material> DollMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            public Texture2D DetailWoodNormal;
            public Texture2D DetailFabricNormal;
            public Material SunbeamMaterial;
            public Material DustMoteMaterial;
            public Material SkyBackdropMaterial;
            public Texture2D SkyMorningTexture;
            public Texture2D SkyGoldenTexture;
            public Texture2D SkyNightTexture;
            public Material[] WallDrawingMaterials = Array.Empty<Material>();
            public Material PaperPinMaterial;
            public Material GrappleThreadMaterial;
        }

        private readonly struct PbrTextureSet
        {
            public readonly Texture2D Albedo;
            public readonly Texture2D Normal;
            public readonly Texture2D Mask;
            public readonly bool AlbedoFromCc0Override;

            public PbrTextureSet(Texture2D albedo, Texture2D normal, Texture2D mask, bool albedoFromCc0Override = false)
            {
                Albedo = albedo;
                Normal = normal;
                Mask = mask;
                AlbedoFromCc0Override = albedoFromCc0Override;
            }
        }

        private readonly struct DetailNormalConfig
        {
            public readonly Texture2D NormalMap;
            public readonly float Scale;
            public readonly Vector2 Tiling;

            public DetailNormalConfig(Texture2D normalMap, float scale, Vector2 tiling)
            {
                NormalMap = normalMap;
                Scale = scale;
                Tiling = tiling;
            }
        }

        private enum TextureImportKind
        {
            TileableAlbedo,
            TileableNormal,
            TileableMask,
            DetailNormal,
            ClampColor,
            ClampTransparent
        }

        [MenuItem("Tools/Bedroom Doll/Look-Dev/Regenerate PBR Textures, Materials & URP Settings", false, 60)]
        public static void RegenerateAllLookDevAssetsMenu()
        {
            EnsureAllLookDevAssets(forceRegenerateTextures: true);
            Debug.Log("[Phase 4A.5 Look-Dev] Regenerated URP settings, Post-Process profile, 1024x1024 matte PBR textures, 512x512 detail normals, and materials.");
        }

        public static LookDevAssets EnsureAllLookDevAssets(bool forceRegenerateTextures = false)
        {
            BlenderPipelineRules.EnsureAssetFolder(TexturesFolder);
            BlenderPipelineRules.EnsureAssetFolder(BedroomMaterialsFolder);
            BlenderPipelineRules.EnsureAssetFolder(DollMaterialsFolder);
            BlenderPipelineRules.EnsureAssetFolder(SettingsFolder);

            ConfigureActiveUrpAssetsForDiorama();
            VolumeProfile profile = EnsureBedroomPostProcessProfile();

            // 1. Generate 1024x1024 seamless matte multi-octave PBR sets + 512x512 brushed metal.
            PbrTextureSet floorOak = EnsurePbrSet("T_Floor_HoneyOak", PrimaryPbrResolution, normalStrength: 1.45f, forceRegenerateTextures, GenerateHoneyOakFloor);
            PbrTextureSet wallPlaster = EnsurePbrSet("T_Wall_WarmPlaster", PrimaryPbrResolution, normalStrength: 0.72f, forceRegenerateTextures, GenerateWarmPlasterWall);
            PbrTextureSet rugFolk = EnsurePbrSet("T_Rug_WovenFolk", PrimaryPbrResolution, normalStrength: 1.55f, forceRegenerateTextures, GenerateWovenFolkRug);
            PbrTextureSet quiltBlanket = EnsurePbrSet("T_Blanket_Quilted", PrimaryPbrResolution, normalStrength: 1.38f, forceRegenerateTextures, GenerateQuiltedBlanket);
            PbrTextureSet clothLinen = EnsurePbrSet("T_Fabric_Linen", PrimaryPbrResolution, normalStrength: 1.15f, forceRegenerateTextures, GenerateLinenCloth);
            PbrTextureSet clothDenim = EnsurePbrSet("T_Fabric_Denim", PrimaryPbrResolution, normalStrength: 1.25f, forceRegenerateTextures, GenerateDenimTwill);
            PbrTextureSet clothKnit = EnsurePbrSet("T_Fabric_KnitWool", PrimaryPbrResolution, normalStrength: 1.55f, forceRegenerateTextures, GenerateKnitWool);
            PbrTextureSet woodWalnut = EnsurePbrSet("T_Wood_Walnut", PrimaryPbrResolution, normalStrength: 1.05f, forceRegenerateTextures, GenerateWalnutWood);
            PbrTextureSet metalBrushed = EnsurePbrSet("T_Metal_Brushed", MetalPbrResolution, normalStrength: 1.10f, forceRegenerateTextures, GenerateBrushedMetal);

            // 2. Generate 2 lightweight shared 512x512 URP Micro-Detail Normal Maps for close-up 10x doll eye-height tactility.
            Texture2D detailWoodNormal = EnsureDetailNormalTexture(
                DetailWoodNormalName,
                DetailNormalResolution,
                normalStrength: 1.65f,
                forceRegenerateTextures,
                GenerateDetailWoodPoresHeight);

            Texture2D detailFabricNormal = EnsureDetailNormalTexture(
                DetailFabricNormalName,
                DetailNormalResolution,
                normalStrength: 1.75f,
                forceRegenerateTextures,
                GenerateDetailFabricWeaveHeight);

            // 3. Generate atmosphere, sky, and Syira's wall drawing textures.
            Texture2D dustMoteTex = EnsureSingleTexture("T_VFX_DustMote", 128, 128, TextureImportKind.ClampTransparent, forceRegenerateTextures, GenerateDustMoteTexture);
            Texture2D sunbeamTex = EnsureSingleTexture("T_VFX_SunbeamShaft", 256, 256, TextureImportKind.ClampTransparent, forceRegenerateTextures, GenerateSunbeamTexture);
            Texture2D skyMorningTex = EnsureSingleTexture("T_Sky_Morning", 512, 256, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateSkyMorning);
            Texture2D skyGoldenTex = EnsureSingleTexture("T_Sky_Golden", 512, 256, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateSkyGolden);
            Texture2D skyNightTex = EnsureSingleTexture("T_Sky_Night", 512, 256, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateSkyNight);
            Texture2D drawing1Tex = EnsureSingleTexture("T_Art_Drawing_01_House", 256, 320, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateDrawingHouse);
            Texture2D drawing2Tex = EnsureSingleTexture("T_Art_Drawing_02_Stars", 256, 320, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateDrawingStars);
            Texture2D drawing3Tex = EnsureSingleTexture("T_Art_Drawing_03_RainbowDoll", 256, 320, TextureImportKind.ClampColor, forceRegenerateTextures, GenerateDrawingRainbowDoll);

            LookDevAssets assets = new LookDevAssets
            {
                PostProcessProfile = profile,
                DetailWoodNormal = detailWoodNormal,
                DetailFabricNormal = detailFabricNormal,
                SkyMorningTexture = skyMorningTex,
                SkyGoldenTexture = skyGoldenTex,
                SkyNightTexture = skyNightTex
            };

            // Reusable micro-detail configs (high micro-tiling 6x-12x, scale 0.45-0.65).
            DetailNormalConfig detailFloorWood = new DetailNormalConfig(detailWoodNormal, 0.52f, new Vector2(8f, 6f));
            DetailNormalConfig detailFurnitureWood = new DetailNormalConfig(detailWoodNormal, 0.56f, new Vector2(10f, 10f));
            DetailNormalConfig detailTrimWood = new DetailNormalConfig(detailWoodNormal, 0.45f, new Vector2(8f, 8f));
            DetailNormalConfig detailBedFabric = new DetailNormalConfig(detailFabricNormal, 0.58f, new Vector2(10f, 10f));
            DetailNormalConfig detailRugFabric = new DetailNormalConfig(detailFabricNormal, 0.62f, new Vector2(12f, 12f));
            DetailNormalConfig detailDollFabric = new DetailNormalConfig(detailFabricNormal, 0.52f, new Vector2(8f, 8f));
            DetailNormalConfig detailDollWood = new DetailNormalConfig(detailWoodNormal, 0.48f, new Vector2(8f, 8f));

            // 4. Build/update Bedroom URP Lit PBR materials with strictly calibrated matte roughness & CC0 override hook.
            // Note: When _MetallicGlossMap is bound, URP Lit computes finalSmoothness = mask.a * _Smoothness.
            // All dielectric masks store exact calibrated smoothness directly in Alpha (with RGB = 0),
            // so _Smoothness acts as a fine 0..1 multiplier (typically 1.0f for exact physical calibration!).
            var bm = assets.BedroomMaterials;

            // Honey-oak floorboards: warm satin-matte 0.16-0.28, matte bevel grooves 0.04.
            bm["Mat_Floor_Wood"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Floor_Wood", floorOak,
                new Color(0.98f, 0.94f, 0.88f), new Vector2(0.85f, 0.52f), bumpScale: 0.55f, smoothness: 1.0f, metallic: 0f,
                detail: detailFloorWood);

            // Dry matte plaster walls & painted trim: 0.05-0.12.
            bm["Mat_Plaster_Wall"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Plaster_Wall", wallPlaster,
                new Color(0.95f, 0.90f, 0.83f), new Vector2(1.10f, 1.10f), bumpScale: 0.22f, smoothness: 1.0f, metallic: 0f);
            bm["Mat_Ceiling_Plaster"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Ceiling_Plaster", wallPlaster,
                new Color(0.97f, 0.94f, 0.89f), new Vector2(1.0f, 1.0f), bumpScale: 0.14f, smoothness: 0.85f, metallic: 0f);
            bm["Mat_Trim_Cream"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Trim_Cream", woodWalnut,
                new Color(0.93f, 0.89f, 0.81f), new Vector2(1.8f, 1.8f), bumpScale: 0.16f, smoothness: 0.42f, metallic: 0f,
                detail: detailTrimWood);

            // Satin-matte walnut & birch furniture wood: effective smoothness 0.18-0.30 (NO glossy plastic varnish!).
            bm["Mat_Wood_Warm"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Wood_Warm", woodWalnut,
                new Color(0.64f, 0.43f, 0.26f), new Vector2(1.85f, 1.85f), bumpScale: 0.34f, smoothness: 0.92f, metallic: 0f,
                detail: detailFurnitureWood);
            bm["Mat_Wood_Dark"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Wood_Dark", woodWalnut,
                new Color(0.37f, 0.24f, 0.15f), new Vector2(1.85f, 1.85f), bumpScale: 0.36f, smoothness: 0.98f, metallic: 0f,
                detail: detailFurnitureWood);
            bm["Mat_Wood_Light"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Wood_Light", woodWalnut,
                new Color(0.84f, 0.67f, 0.46f), new Vector2(2.0f, 2.0f), bumpScale: 0.28f, smoothness: 0.84f, metallic: 0f,
                detail: detailFurnitureWood);

            // True matte bedding, pillows & woven rug: effective smoothness 0.05-0.13 (ZERO plastic sheen!).
            bm["Mat_Fabric_Mattress"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Fabric_Mattress", clothLinen,
                new Color(0.95f, 0.92f, 0.85f), new Vector2(2.8f, 2.8f), bumpScale: 0.40f, smoothness: 1.0f, metallic: 0f,
                detail: detailBedFabric);
            bm["Mat_Fabric_Blanket"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Fabric_Blanket", quiltBlanket,
                new Color(0.96f, 0.98f, 1.00f), new Vector2(1.6f, 1.6f), bumpScale: 0.52f, smoothness: 1.0f, metallic: 0f,
                detail: detailBedFabric);
            bm["Mat_Fabric_Pillow"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Fabric_Pillow", clothLinen,
                new Color(0.97f, 0.93f, 0.86f), new Vector2(3.0f, 3.0f), bumpScale: 0.38f, smoothness: 0.95f, metallic: 0f,
                detail: detailBedFabric);
            bm["Mat_Fabric_Rug"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Fabric_Rug", rugFolk,
                new Color(0.98f, 0.95f, 0.91f), new Vector2(1.8f, 1.8f), bumpScale: 0.62f, smoothness: 1.0f, metallic: 0f,
                detail: detailRugFabric);
            bm["Mat_Fabric_RugBorder"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Fabric_RugBorder", clothLinen,
                new Color(0.85f, 0.70f, 0.48f), new Vector2(3.2f, 3.2f), bumpScale: 0.50f, smoothness: 0.90f, metallic: 0f,
                detail: detailRugFabric);

            // Brass hardware only: metallic 0.85, smoothness 0.55-0.62; dark iron & tin slightly subtler.
            bm["Mat_Metal_Brass"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Metal_Brass", metalBrushed,
                new Color(0.88f, 0.71f, 0.35f), new Vector2(1.6f, 1.6f), bumpScale: 0.24f, smoothness: 1.0f, metallic: 0.85f);
            bm["Mat_Metal_DarkIron"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Metal_DarkIron", metalBrushed,
                new Color(0.24f, 0.25f, 0.29f), new Vector2(1.6f, 1.6f), bumpScale: 0.28f, smoothness: 0.78f, metallic: 0.82f);
            bm["Mat_Metal_Tin"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Metal_Tin", metalBrushed,
                new Color(0.76f, 0.79f, 0.83f), new Vector2(2.0f, 2.0f), bumpScale: 0.24f, smoothness: 0.92f, metallic: 0.84f);
            bm["Mat_Window_Glass"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Window_Glass", default,
                new Color(0.45f, 0.62f, 0.82f), Vector2.one, bumpScale: 0f, smoothness: 0.88f, metallic: 0f);

            // Practical lamps: matte woven linen shade (0.07-0.12).
            bm["Mat_LampShade_Warm"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_LampShade_Warm", clothLinen,
                new Color(0.95f, 0.88f, 0.74f), new Vector2(2.4f, 2.4f), bumpScale: 0.36f, smoothness: 1.0f, metallic: 0f,
                detail: detailBedFabric);
            bm["Mat_LampShade_Unlit"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_LampShade_Unlit", clothLinen,
                new Color(0.93f, 0.86f, 0.72f), new Vector2(2.4f, 2.4f), bumpScale: 0.36f, smoothness: 1.0f, metallic: 0f,
                detail: detailBedFabric);
            bm["Mat_LampShade_Lit"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_LampShade_Lit", clothLinen,
                new Color(1.00f, 0.92f, 0.76f), new Vector2(2.4f, 2.4f), bumpScale: 0.34f, smoothness: 1.0f, metallic: 0f,
                emissive: true, emissionColor: new Color(0.95f, 0.68f, 0.34f), detail: detailBedFabric);
            bm["Mat_Bulb_Lit"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Bulb_Lit", default,
                new Color(1.00f, 0.95f, 0.80f), Vector2.one, bumpScale: 0f, smoothness: 0.20f, metallic: 0f,
                emissive: true, emissionColor: new Color(2.40f, 1.78f, 0.88f));
            bm["Mat_Bulb_Unlit"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Bulb_Unlit", default,
                new Color(0.74f, 0.72f, 0.68f), Vector2.one, bumpScale: 0f, smoothness: 0.35f, metallic: 0f);

            // Books & small props (matte cloth-bound books + glossy glass marble).
            bm["Mat_Book_Red"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Book_Red", clothLinen,
                new Color(0.72f, 0.26f, 0.22f), new Vector2(2.2f, 2.2f), bumpScale: 0.28f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            bm["Mat_Book_Blue"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Book_Blue", clothLinen,
                new Color(0.24f, 0.42f, 0.60f), new Vector2(2.2f, 2.2f), bumpScale: 0.28f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            bm["Mat_Book_Green"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Book_Green", clothLinen,
                new Color(0.27f, 0.52f, 0.36f), new Vector2(2.2f, 2.2f), bumpScale: 0.28f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            bm["Mat_Book_Pages"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Book_Pages", clothLinen,
                new Color(0.95f, 0.90f, 0.78f), new Vector2(3.0f, 3.0f), bumpScale: 0.18f, smoothness: 0.85f, metallic: 0f);
            bm["Mat_Glass_Marble"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Glass_Marble", default,
                new Color(0.26f, 0.72f, 0.86f), Vector2.one, bumpScale: 0f, smoothness: 0.92f, metallic: 0.06f);
            bm["Mat_Battery_Body"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Battery_Body", metalBrushed,
                new Color(0.20f, 0.56f, 0.44f), new Vector2(1.5f, 1.5f), bumpScale: 0.18f, smoothness: 0.72f, metallic: 0.20f);
            bm["Mat_Battery_Copper"] = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Battery_Copper", metalBrushed,
                new Color(0.88f, 0.54f, 0.24f), new Vector2(1.5f, 1.5f), bumpScale: 0.24f, smoothness: 0.92f, metallic: 0.84f);

            // 5. Hero Doll PBR Materials: true matte handmade cloth/denim/wool (0.05-0.13) + micro-weave normals!
            var dm = assets.DollMaterials;
            dm["Mat_Doll_ClothLinen"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_ClothLinen", clothLinen,
                new Color(0.94f, 0.87f, 0.75f), new Vector2(2.6f, 2.6f), bumpScale: 0.52f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_OverallsDenim"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_OverallsDenim", clothDenim,
                new Color(0.96f, 0.98f, 1.00f), new Vector2(2.8f, 2.8f), bumpScale: 0.62f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_ScarfTerracotta"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_ScarfTerracotta", clothKnit,
                new Color(0.98f, 0.92f, 0.88f), new Vector2(2.6f, 2.6f), bumpScale: 0.72f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_CheekBlush"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_CheekBlush", clothLinen,
                new Color(0.92f, 0.52f, 0.45f), new Vector2(3.0f, 3.0f), bumpScale: 0.32f, smoothness: 0.80f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_ButtonEye"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_ButtonEye", default,
                new Color(0.06f, 0.05f, 0.05f), Vector2.one, bumpScale: 0f, smoothness: 0.86f, metallic: 0.04f);
            dm["Mat_Doll_StitchCream"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_StitchCream", clothLinen,
                new Color(0.98f, 0.93f, 0.80f), new Vector2(3.5f, 3.5f), bumpScale: 0.34f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_StitchDark"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_StitchDark", clothLinen,
                new Color(0.30f, 0.18f, 0.11f), new Vector2(3.0f, 3.0f), bumpScale: 0.40f, smoothness: 1.0f, metallic: 0f,
                detail: detailDollFabric);
            dm["Mat_Doll_WoodSpool"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_WoodSpool", woodWalnut,
                new Color(0.72f, 0.48f, 0.25f), new Vector2(2.2f, 2.2f), bumpScale: 0.34f, smoothness: 0.92f, metallic: 0f,
                detail: detailDollWood);
            dm["Mat_Doll_ThreadGold"] = CreateOrUpdateLitMat(DollMaterialsFolder, "Mat_Doll_ThreadGold", clothLinen,
                new Color(1.00f, 0.90f, 0.56f), new Vector2(4.0f, 4.0f), bumpScale: 0.48f, smoothness: 1.0f, metallic: 0f,
                emissive: true, emissionColor: new Color(0.16f, 0.12f, 0.04f), detail: detailDollFabric);

            // 6. Atmosphere, Sky, Wall Drawings & Grapple Thread Materials.
            assets.SunbeamMaterial = CreateOrUpdateAdditiveUnlitMat(BedroomMaterialsFolder, "Mat_VFX_SunbeamShaft", sunbeamTex, new Color(1.00f, 0.93f, 0.72f, 0.18f));
            assets.DustMoteMaterial = CreateOrUpdateParticleAdditiveMat(BedroomMaterialsFolder, "Mat_VFX_DustMote", dustMoteTex, new Color(1.00f, 0.92f, 0.68f, 0.72f));
            assets.SkyBackdropMaterial = CreateOrUpdateOpaqueUnlitMat(BedroomMaterialsFolder, "Mat_Window_SkyBackdrop", skyMorningTex, Color.white);
            assets.PaperPinMaterial = CreateOrUpdateLitMat(BedroomMaterialsFolder, "Mat_Drawing_Pin", metalBrushed,
                new Color(0.86f, 0.34f, 0.24f), Vector2.one, bumpScale: 0.15f, smoothness: 0.85f, metallic: 0.25f);
            assets.WallDrawingMaterials = new[]
            {
                CreateOrUpdateDrawingMat(BedroomMaterialsFolder, "Mat_WallDrawing_01_House", drawing1Tex, clothLinen.Normal),
                CreateOrUpdateDrawingMat(BedroomMaterialsFolder, "Mat_WallDrawing_02_Stars", drawing2Tex, clothLinen.Normal),
                CreateOrUpdateDrawingMat(BedroomMaterialsFolder, "Mat_WallDrawing_03_RainbowDoll", drawing3Tex, clothLinen.Normal)
            };
            assets.GrappleThreadMaterial = CreateOrUpdateOpaqueUnlitMat(DollMaterialsFolder, "Mat_Doll_GrappleThread", null, new Color(0.98f, 0.89f, 0.58f, 1f));

            AssetDatabase.SaveAssets();
            return assets;
        }

        // =========================================================================
        // 1. URP Pipeline & SSAO Configuration (via SerializedObject — 0 raw YAML edits)
        // =========================================================================

        public static void ConfigureActiveUrpAssetsForDiorama()
        {
            UniversalRenderPipelineAsset rpAsset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset
                ?? AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(FallbackPcRpAssetPath);

            if (rpAsset == null)
            {
                Debug.LogWarning("[Phase 4A.5 Look-Dev] Could not locate active UniversalRenderPipelineAsset.");
                return;
            }

            SerializedObject rpSo = new SerializedObject(rpAsset);
            SetBoolIfExists(rpSo, "m_SupportsHDR", true);
            SetBoolIfExists(rpSo, "m_UseSRPBatcher", true);
            SetBoolIfExists(rpSo, "m_MainLightShadowsSupported", true);
            SetBoolIfExists(rpSo, "m_AdditionalLightShadowsSupported", true);
            SetBoolIfExists(rpSo, "m_SoftShadowsSupported", true);
            SetIntIfExists(rpSo, "m_SoftShadowQuality", 3);       // High soft shadows
            SetIntIfExists(rpSo, "m_ColorGradingMode", 1);        // HighDynamicRange for ACES + Bloom
            SetIntIfExists(rpSo, "m_ColorGradingLutSize", 32);
            SetFloatIfExists(rpSo, "m_ShadowDistance", 70f);      // Covers 40x50 bedroom diagonal cleanly
            SetIntIfExists(rpSo, "m_ShadowCascadeCount", 4);
            rpSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rpAsset);

            ScriptableRendererData rendererData = null;
            SerializedProperty listProp = rpSo.FindProperty("m_RendererDataList");
            if (listProp != null && listProp.isArray && listProp.arraySize > 0)
            {
                rendererData = listProp.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData;
            }

            if (rendererData == null)
            {
                rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(FallbackPcRendererPath);
            }

            if (rendererData == null)
            {
                Debug.LogWarning("[Phase 4A.5 Look-Dev] Could not locate active ScriptableRendererData for SSAO tuning.");
                return;
            }

            ScriptableRendererFeature ssaoFeature = null;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                ScriptableRendererFeature f = rendererData.rendererFeatures[i];
                if (f != null && f.GetType().Name.IndexOf("ScreenSpaceAmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ssaoFeature = f;
                    break;
                }
            }

            if (ssaoFeature != null)
            {
                ssaoFeature.SetActive(true);
                SerializedObject ssaoSo = new SerializedObject(ssaoFeature);
                SetBoolIfExists(ssaoSo, "m_Active", true);
                SetBoolIfExists(ssaoSo, "m_Settings.Downsample", true);              // Half-res: fast on RTX 2050
                SetBoolIfExists(ssaoSo, "m_Settings.AfterOpaque", false);
                SetIntIfExists(ssaoSo, "m_Settings.Source", 1);                      // DepthNormals
                SetIntIfExists(ssaoSo, "m_Settings.Samples", 1);                     // Medium
                SetIntIfExists(ssaoSo, "m_Settings.BlurQuality", 0);                 // High bilateral blur
                SetFloatIfExists(ssaoSo, "m_Settings.Intensity", 0.46f);
                SetFloatIfExists(ssaoSo, "m_Settings.DirectLightingStrength", 0.14f);
                SetFloatIfExists(ssaoSo, "m_Settings.Radius", 0.78f);                // 10x scale furniture/cloth crevices
                SetFloatIfExists(ssaoSo, "m_Settings.Falloff", 90f);
                ssaoSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ssaoFeature);
                EditorUtility.SetDirty(rendererData);
            }
            else
            {
                Debug.LogWarning("[Phase 4A.5 Look-Dev] ScreenSpaceAmbientOcclusion feature not found on active URP Renderer.");
            }
        }

        // =========================================================================
        // 2. Bedroom_PostProcessProfile.asset (URP Volume Framework)
        // =========================================================================

        public static VolumeProfile EnsureBedroomPostProcessProfile()
        {
            BlenderPipelineRules.EnsureAssetFolder(SettingsFolder);
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProcessProfilePath);
            }

            Tonemapping tonemapping = GetOrAddVolumeComponent<Tonemapping>(profile);
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.28f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;
            bloom.tint.overrideState = true;
            bloom.tint.value = new Color(1.00f, 0.96f, 0.88f, 1f);
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;
            bloom.downscale.overrideState = true;
            bloom.downscale.value = BloomDownscaleMode.Half;
            bloom.maxIterations.overrideState = true;
            bloom.maxIterations.value = 5;

            ColorAdjustments colorAdj = GetOrAddVolumeComponent<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.10f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 10f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 11f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = new Color(1.00f, 0.985f, 0.96f, 1f);

            Vignette vignette = GetOrAddVolumeComponent<Vignette>(profile);
            vignette.active = true;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.09f, 0.06f, 0.04f, 1f);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.48f;
            vignette.rounded.overrideState = true;
            vignette.rounded.value = false;

            DepthOfField dof = GetOrAddVolumeComponent<DepthOfField>(profile);
            dof.active = true;
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.gaussianStart.overrideState = true;
            dof.gaussianStart.value = 30f;
            dof.gaussianEnd.overrideState = true;
            dof.gaussianEnd.value = 68f;
            dof.gaussianMaxRadius.overrideState = true;
            dof.gaussianMaxRadius.value = 0.55f;
            dof.highQualitySampling.overrideState = true;
            dof.highQualitySampling.value = false;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T comp) || comp == null)
            {
                comp = profile.Add<T>(overrides: true);
            }

            comp.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            if (!AssetDatabase.Contains(comp))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }

            EditorUtility.SetDirty(comp);
            return comp;
        }

        // =========================================================================
        // 3. Procedural Texture Generation, Importer Config & CC0 Override Hook
        // =========================================================================

        private delegate void PbrGeneratorFunc(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic);
        private delegate void DetailHeightGeneratorFunc(int size, float[] height);

        private static PbrTextureSet EnsurePbrSet(
            string baseName,
            int size,
            float normalStrength,
            bool forceRegen,
            PbrGeneratorFunc generator)
        {
            string albedoPath = $"{TexturesFolder}/{baseName}_Albedo.png";
            string normalPath = $"{TexturesFolder}/{baseName}_Normal.png";
            string maskPath = $"{TexturesFolder}/{baseName}_Mask.png";

            bool existsAll = File.Exists(ToFullPath(albedoPath))
                && File.Exists(ToFullPath(normalPath))
                && File.Exists(ToFullPath(maskPath));

            // Automatically upgrade legacy 512x512 procedural maps to 1024x1024 even if forceRegen is false.
            bool resolutionOutdated = false;
            if (existsAll && !forceRegen)
            {
                Texture2D existingAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (existingAlbedo == null || existingAlbedo.width != size)
                {
                    resolutionOutdated = true;
                }
            }

            if (forceRegen || !existsAll || resolutionOutdated)
            {
                int total = size * size;
                Color32[] albedo = new Color32[total];
                float[] height = new float[total];
                float[] smoothness = new float[total];
                float[] metallic = new float[total];

                generator(size, albedo, height, smoothness, metallic);

                Color32[] normalPixels = HeightToSeamlessNormalMap(height, size, normalStrength);
                Color32[] maskPixels = PackMetallicSmoothnessPixels(metallic, smoothness, total);

                WritePng(albedoPath, size, size, albedo);
                WritePng(normalPath, size, size, normalPixels);
                WritePng(maskPath, size, size, maskPixels);
            }

            Texture2D albedoTex = ImportAndConfigureTexture(albedoPath, TextureImportKind.TileableAlbedo, size);
            Texture2D normalTex = ImportAndConfigureTexture(normalPath, TextureImportKind.TileableNormal, size);
            Texture2D maskTex = ImportAndConfigureTexture(maskPath, TextureImportKind.TileableMask, size);
            return new PbrTextureSet(albedoTex, normalTex, maskTex);
        }

        private static Texture2D EnsureDetailNormalTexture(
            string baseName,
            int size,
            float normalStrength,
            bool forceRegen,
            DetailHeightGeneratorFunc heightGenerator)
        {
            string assetPath = $"{TexturesFolder}/{baseName}.png";
            if (forceRegen || !File.Exists(ToFullPath(assetPath)))
            {
                float[] height = new float[size * size];
                heightGenerator(size, height);
                Color32[] normalPixels = HeightToSeamlessNormalMap(height, size, normalStrength);
                WritePng(assetPath, size, size, normalPixels);
            }

            return ImportAndConfigureTexture(assetPath, TextureImportKind.DetailNormal, size);
        }

        private static Texture2D EnsureSingleTexture(
            string baseName,
            int width,
            int height,
            TextureImportKind kind,
            bool forceRegen,
            Action<int, int, Color32[]> generator)
        {
            string assetPath = $"{TexturesFolder}/{baseName}.png";
            if (forceRegen || !File.Exists(ToFullPath(assetPath)))
            {
                Color32[] pixels = new Color32[width * height];
                generator(width, height, pixels);
                WritePng(assetPath, width, height, pixels);
            }

            return ImportAndConfigureTexture(assetPath, kind, Mathf.Max(width, height));
        }

        /// <summary>
        /// Future-proof CC0 PBR override hook: if Assets/_Project/Art/Textures/CC0_Override/&lt;MaterialKey&gt;/
        /// contains albedo.png, normal.png, and/or mask.png, automatically imports and binds them instead of procedural textures.
        /// </summary>
        private static PbrTextureSet ResolveCc0Override(string materialKey, PbrTextureSet fallback)
        {
            string folderAsset = $"{Cc0OverrideRootFolder}/{materialKey}";
            string folderFull = ToFullPath(folderAsset);
            if (!Directory.Exists(folderFull))
            {
                return fallback;
            }

            Texture2D albedo = fallback.Albedo;
            Texture2D normal = fallback.Normal;
            Texture2D mask = fallback.Mask;
            bool usedAlbedoOverride = false;

            string albedoOverride = $"{folderAsset}/albedo.png";
            if (File.Exists(ToFullPath(albedoOverride)))
            {
                albedo = ImportAndConfigureTexture(albedoOverride, TextureImportKind.TileableAlbedo, PrimaryPbrResolution);
                usedAlbedoOverride = albedo != null;
            }

            string normalOverride = $"{folderAsset}/normal.png";
            if (File.Exists(ToFullPath(normalOverride)))
            {
                Texture2D importedNormal = ImportAndConfigureTexture(normalOverride, TextureImportKind.TileableNormal, PrimaryPbrResolution);
                if (importedNormal != null) normal = importedNormal;
            }

            string maskOverride = $"{folderAsset}/mask.png";
            if (File.Exists(ToFullPath(maskOverride)))
            {
                Texture2D importedMask = ImportAndConfigureTexture(maskOverride, TextureImportKind.TileableMask, PrimaryPbrResolution);
                if (importedMask != null) mask = importedMask;
            }

            return new PbrTextureSet(albedo, normal, mask, usedAlbedoOverride);
        }

        private static Texture2D ImportAndConfigureTexture(string assetPath, TextureImportKind kind, int maxSizeCap = 1024)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool dirty = false;
                bool isNormal = kind == TextureImportKind.TileableNormal || kind == TextureImportKind.DetailNormal;
                TextureImporterType targetType = isNormal
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                bool targetSrgb = kind == TextureImportKind.TileableAlbedo
                    || kind == TextureImportKind.ClampColor
                    || kind == TextureImportKind.ClampTransparent;
                TextureWrapMode targetWrap = (kind == TextureImportKind.ClampColor || kind == TextureImportKind.ClampTransparent)
                    ? TextureWrapMode.Clamp
                    : TextureWrapMode.Repeat;
                FilterMode targetFilter = (kind == TextureImportKind.ClampColor || kind == TextureImportKind.ClampTransparent)
                    ? FilterMode.Bilinear
                    : FilterMode.Trilinear;
                int targetAniso = (kind == TextureImportKind.ClampColor || kind == TextureImportKind.ClampTransparent) ? 2 : 8;
                bool targetAlphaTrans = kind == TextureImportKind.ClampTransparent;
                int clampedMaxSize = Mathf.Clamp(Mathf.NextPowerOfTwo(maxSizeCap), 128, 1024);

                if (importer.textureType != targetType) { importer.textureType = targetType; dirty = true; }
                if (importer.sRGBTexture != targetSrgb) { importer.sRGBTexture = targetSrgb; dirty = true; }
                if (importer.wrapMode != targetWrap) { importer.wrapMode = targetWrap; dirty = true; }
                if (importer.filterMode != targetFilter) { importer.filterMode = targetFilter; dirty = true; }
                if (importer.anisoLevel != targetAniso) { importer.anisoLevel = targetAniso; dirty = true; }
                if (importer.alphaIsTransparency != targetAlphaTrans) { importer.alphaIsTransparency = targetAlphaTrans; dirty = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
                if (importer.maxTextureSize != clampedMaxSize) { importer.maxTextureSize = clampedMaxSize; dirty = true; }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void WritePng(string assetPath, int width, int height, Color32[] pixels)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                byte[] bytes = tex.EncodeToPNG();
                string fullPath = ToFullPath(assetPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllBytes(fullPath, bytes);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static Color32[] HeightToSeamlessNormalMap(float[] height, int size, float strength)
        {
            Color32[] normals = new Color32[size * size];
            Parallel.For(0, size, y =>
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                int row = y * size;
                int rowM = ym * size;
                int rowP = yp * size;

                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    float tl = height[rowM + xm];
                    float t = height[rowM + x];
                    float tr = height[rowM + xp];
                    float l = height[row + xm];
                    float r = height[row + xp];
                    float bl = height[rowP + xm];
                    float b = height[rowP + x];
                    float br = height[rowP + xp];

                    float dx = (tr + 2f * r + br) - (tl + 2f * l + bl);
                    float dy = (bl + 2f * b + br) - (tl + 2f * t + tr);

                    float nx = -dx * strength;
                    float ny = -dy * strength;
                    float nz = 1f;
                    float invLen = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    nx *= invLen;
                    ny *= invLen;
                    nz *= invLen;

                    normals[row + x] = new Color32(
                        ClampByte((nx * 0.5f + 0.5f) * 255f),
                        ClampByte((ny * 0.5f + 0.5f) * 255f),
                        ClampByte((nz * 0.5f + 0.5f) * 255f),
                        255);
                }
            });

            return normals;
        }

        private static Color32[] PackMetallicSmoothnessPixels(float[] metallic, float[] smoothness, int count)
        {
            Color32[] mask = new Color32[count];
            Parallel.For(0, count, i =>
            {
                byte m = ClampByte(metallic[i] * 255f);
                byte s = ClampByte(smoothness[i] * 255f);
                // Strictly RGB = 0 for all dielectrics (m=0), Alpha = calibrated physical smoothness.
                mask[i] = new Color32(m, m, m, s);
            });

            return mask;
        }

        // =========================================================================
        // 1024x1024 Seamless Multi-Octave Tactile PBR Algorithms (Zero Wavy Stripes!)
        // =========================================================================

        private static void GenerateHoneyOakFloor(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            // 8 individual staggered oak planks across X, 3 staggered butt-jointed lengths along Y.
            const int plankCountX = 8;
            const int plankCountY = 3;

            // Distinct curated European honey-oak plank tones (warm, golden, neutral, toasted oak).
            float[] pr = { 0.57f, 0.51f, 0.62f, 0.48f, 0.59f, 0.53f, 0.60f, 0.50f };
            float[] pg = { 0.39f, 0.35f, 0.43f, 0.33f, 0.41f, 0.37f, 0.42f, 0.34f };
            float[] pb = { 0.23f, 0.21f, 0.25f, 0.20f, 0.24f, 0.22f, 0.25f, 0.20f };

            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    float px = u * plankCountX;
                    int plankIdx = (int)Math.Floor(px) % plankCountX;
                    float localX = px - (float)Math.Floor(px);

                    float stagger = ((plankIdx * 0.37f + (plankIdx % 2) * 0.19f) % 1.0f);
                    float py = ((v + stagger) % 1.0f) * plankCountY;
                    int rowIdx = (int)Math.Floor(py) % plankCountY;
                    float localY = py - (float)Math.Floor(py);

                    // Crisp narrow plank bevels & butt-joint crevices
                    float distEdgeX = Math.Min(localX, 1f - localX);
                    float distEdgeY = Math.Min(localY, 1f - localY);
                    float grooveX = SmoothStepFast(0.008f, 0.030f, distEdgeX);
                    float grooveY = SmoothStepFast(0.004f, 0.014f, distEdgeY);
                    float bevelMask = grooveX * grooveY;

                    // Subtle soft edge wear / sanding bevel darkening near joints
                    float edgeCrevice = SmoothStepFast(0.0f, 0.085f, distEdgeX) * SmoothStepFast(0.0f, 0.032f, distEdgeY);

                    // Per-plank unique hash seed for tone, roughness, and independent grain alignment
                    float plankHash = Hash2D(plankIdx * 17 + 3, rowIdx * 31 + 11);
                    float plankHash2 = Hash2D(plankIdx * 29 + 7, rowIdx * 19 + 5);
                    float seedX = plankHash * 11.0f;
                    float seedY = plankHash2 * 7.0f;

                    // Fine anisotropic multi-octave oak fibers (NO thick wavy sine stripes!)
                    float gentleDrift = (TileableFbmFast(u * 4f + seedX, v * 2f + seedY, 4, 2, 2) - 0.5f) * 0.045f;
                    float ux = u + gentleDrift;
                    float fiberCoarse = TileableFbmFast(ux * 32f + seedX, v * 4f + seedY, 32, 4, 3);
                    float fiberFine = TileableFbmFast(ux * 96f + seedX, v * 8f + seedY, 96, 8, 2);
                    float fiberMicro = TileableFbmFast(ux * 192f + seedX, v * 16f + seedY, 192, 16, 2);

                    // Subtle dark oak open-grain pore dashes (sharp high-freq pits along grain)
                    float poreField = TileableFbmFast(ux * 160f + seedX * 1.7f, v * 24f + seedY, 160, 24, 2);
                    float poreMask = SmoothStepFast(0.68f, 0.86f, poreField);

                    // Very gentle low-contrast cathedral heartwood variation (max ~10% amplitude, never zebra!)
                    float cathedral = (float)Math.Sin((localX * 2.2f + (fiberCoarse - 0.5f) * 0.9f + plankHash) * Math.PI * 2.0) * 0.5f + 0.5f;
                    float grainTone = fiberCoarse * 0.44f + fiberFine * 0.34f + fiberMicro * 0.12f + cathedral * 0.10f;

                    int palIdx = (plankIdx + rowIdx * 3) % pr.Length;
                    float toneShift = 0.88f + plankHash * 0.22f; // Distinct per-plank warmth/lightness variation
                    float r = pr[palIdx] * toneShift;
                    float g = pg[palIdx] * toneShift;
                    float b = pb[palIdx] * toneShift;

                    // Blend natural grain fiber brightness + darken open wood pores slightly
                    float fiberMul = 0.84f + grainTone * 0.28f - poreMask * 0.14f;
                    // Subtle board-end tonal aging near butt-joints
                    float edgeAo = 0.86f + 0.14f * edgeCrevice;
                    r *= fiberMul * edgeAo;
                    g *= fiberMul * edgeAo;
                    b *= fiberMul * edgeAo;

                    // Darken recessed bevel seams cleanly
                    float grooveBlend = 0.18f + 0.82f * bevelMask;
                    r = 0.14f * (1f - grooveBlend) + r * grooveBlend;
                    g = 0.09f * (1f - grooveBlend) + g * grooveBlend;
                    b = 0.05f * (1f - grooveBlend) + b * grooveBlend;

                    // Height: crisp flat sanded board top with fine grain/pore micro-relief and recessed seams
                    float surfaceH = 0.80f + (fiberFine - 0.5f) * 0.11f + (fiberMicro - 0.5f) * 0.06f - poreMask * 0.09f;
                    float finalH = bevelMask * surfaceH;

                    // Strictly calibrated satin-matte oak smoothness: 0.16..0.28 on planks, 0.04 in bevel grooves!
                    float plankSmoothBase = 0.185f + plankHash2 * 0.055f;
                    float boardSmooth = Clamp01(plankSmoothBase + (grainTone - 0.5f) * 0.045f - poreMask * 0.04f);
                    boardSmooth = Math.Max(0.16f, Math.Min(0.28f, boardSmooth));
                    float finalSmooth = 0.04f + (boardSmooth - 0.04f) * bevelMask;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = finalH;
                    smoothness[idx] = finalSmooth;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateWalnutWood(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            // Tight, straight-to-gently-flowing satin-matte furniture wood (neutral light base tinted per-material).
            // ZERO wavy sine zebra stripes!
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Very gentle low-amplitude natural grain flow (never dramatic waves!)
                    float flow = (TileableFbmFast(u * 4f, v * 2f, 4, 2, 2) - 0.5f) * 0.032f;
                    float ux = u + flow;

                    float broadBand = TileableFbmFast(ux * 16f, v * 2f, 16, 2, 3);
                    float fineFiber = TileableFbmFast(ux * 56f, v * 6f, 56, 6, 3);
                    float microFiber = TileableFbmFast(ux * 144f, v * 12f, 144, 12, 2);

                    // Delicate darker open-grain wood pore dashes elongated along V
                    float poreNoise = TileableFbmFast(ux * 128f + 3.1f, v * 20f + 1.7f, 128, 20, 2);
                    float pore = SmoothStepFast(0.66f, 0.84f, poreNoise);

                    // Subtle tonal heartwood blend (refined ~18% contrast, never harsh zebra bands)
                    float grain = broadBand * 0.42f + fineFiber * 0.38f + microFiber * 0.20f;
                    float lum = 0.78f + grain * 0.22f - pore * 0.13f;

                    // Warm neutral base ready for Mat_Wood_Warm / Mat_Wood_Dark / Mat_Wood_Light tinting
                    float r = lum * 1.00f;
                    float g = lum * 0.96f;
                    float b = lum * 0.91f;

                    // Fine flat-rubbed wood surface relief (pores dip slightly, fibers very subtle)
                    float h = 0.56f + (fineFiber - 0.5f) * 0.22f + (microFiber - 0.5f) * 0.14f - pore * 0.18f;

                    // Satin-matte furniture wood: strictly 0.18..0.30 (pores drop down toward 0.16)
                    float s = 0.21f + grain * 0.075f - pore * 0.055f;
                    s = Math.Max(0.18f, Math.Min(0.30f, s));

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = h;
                    smoothness[idx] = s;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateWarmPlasterWall(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            // Refined dry matte storybook limewash plaster with soft multi-scale trowel tooth (no rocky stucco bumps!).
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    float broadWash = TileableFbmFast(u * 4f, v * 4f, 4, 4, 3);
                    float softTrowel = TileableFbmFast(u * 12f + 1.3f, v * 10f + 0.7f, 12, 10, 3);
                    float fineMineral = TileableFbmFast(u * 48f, v * 48f, 48, 48, 2);
                    float microPaper = TileableFbmFast(u * 128f, v * 128f, 128, 128, 2);

                    // Subtle warm storybook tonal wash
                    float t = broadWash * 0.65f + softTrowel * 0.25f + fineMineral * 0.10f;
                    float r = 0.90f + t * 0.07f;
                    float g = 0.85f + t * 0.08f;
                    float b = 0.77f + t * 0.08f;

                    // Gentle fine mineral tooth height (keeps walls smooth & velvety under Golden Hour grazing light!)
                    float h = 0.50f + (softTrowel - 0.5f) * 0.20f + (fineMineral - 0.5f) * 0.22f + (microPaper - 0.5f) * 0.16f;

                    // Dry matte plaster smoothness: strictly 0.05..0.11
                    float s = 0.055f + broadWash * 0.035f + (1f - microPaper) * 0.020f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = h;
                    smoothness[idx] = s;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateWovenFolkRug(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Cozy geometric hand-loomed diamond folk motif (2x2 periodic)
                    float du = Math.Abs(((u * 2f) % 1f) - 0.5f) * 2f;
                    float dv = Math.Abs(((v * 2f) % 1f) - 0.5f) * 2f;
                    float diamond = du + dv;

                    float mr = 0.66f, mg = 0.30f, mb = 0.22f; // Terracotta base
                    if (diamond < 0.24f) { mr = 0.82f; mg = 0.63f; mb = 0.30f; }          // Ochre gold
                    else if (diamond < 0.34f) { mr = 0.90f; mg = 0.84f; mb = 0.71f; }     // Warm cream
                    else if (diamond < 0.62f) { mr = 0.24f; mg = 0.42f; mb = 0.46f; }     // Muted teal
                    else if (diamond < 0.72f) { mr = 0.90f; mg = 0.84f; mb = 0.71f; }     // Warm cream
                    else if (diamond > 1.28f && diamond < 1.42f) { mr = 0.46f; mg = 0.20f; mb = 0.18f; } // Deep berry

                    // Crisp braided warp-and-weft rug weave (96x192 threads across 1024px)
                    float warpPos = u * 96f;
                    float weftPos = v * 192f;
                    int warpCell = (int)Math.Floor(warpPos);
                    int weftCell = (int)Math.Floor(weftPos);
                    float wfX = (float)Math.Sin((warpPos - warpCell) * Math.PI);
                    float wfY = (float)Math.Sin((weftPos - weftCell) * Math.PI);
                    bool over = ((warpCell + weftCell) & 1) == 0;
                    float weave = over ? (wfX * 0.72f + wfY * 0.28f) : (wfY * 0.72f + wfX * 0.28f);

                    float woolFuzz = TileableFbmFast(u * 48f, v * 48f, 48, 48, 3);
                    float yarnVar = 0.86f + weave * 0.22f + (woolFuzz - 0.5f) * 0.12f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(mr * yarnVar, mg * yarnVar, mb * yarnVar);
                    height[idx] = 0.22f + weave * 0.60f + woolFuzz * 0.18f;
                    // True matte thick wool rug: 0.05..0.09
                    smoothness[idx] = 0.052f + weave * 0.025f + woolFuzz * 0.012f;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateQuiltedBlanket(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            const int cells = 4;

            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // 45-degree diamond quilting grid (periodic on 1x1)
                    float q1 = (u + v) * cells;
                    float q2 = (u - v + 2f) * cells;
                    int c1 = (int)Math.Floor(q1);
                    int c2 = (int)Math.Floor(q2);
                    float f1 = q1 - (float)Math.Floor(q1);
                    float f2 = q2 - (float)Math.Floor(q2);

                    float d1 = Math.Min(f1, 1f - f1);
                    float d2 = Math.Min(f2, 1f - f2);
                    float distSeam = Math.Min(d1, d2);

                    // Soft plush quilt pillowing (gentler exponent = zero harsh specular rim!)
                    float rawPuff = (float)(Math.Sin(f1 * Math.PI) * Math.Sin(f2 * Math.PI));
                    float puff = (float)Math.Pow(Clamp01(rawPuff), 0.38);

                    // Cozy storybook sage-blue / dusty-teal / soft cream-washed patchwork alternation
                    int hash = ((c1 * 3 + c2 * 5) & 7);
                    float pr, pg, pb;
                    if (hash == 0)
                    {
                        pr = 0.45f; pg = 0.56f; pb = 0.64f;
                    }
                    else if (((c1 + c2) & 1) == 0)
                    {
                        pr = 0.31f; pg = 0.46f; pb = 0.60f;
                    }
                    else
                    {
                        pr = 0.27f; pg = 0.42f; pb = 0.55f;
                    }

                    // Crisp perpendicular warp-and-weft woven cotton thread grid (128x128!)
                    float tx = u * 128f;
                    float ty = v * 128f;
                    int cx = (int)Math.Floor(tx);
                    int cy = (int)Math.Floor(ty);
                    float threadX = (float)Math.Sin((tx - cx) * Math.PI);
                    float threadY = (float)Math.Sin((ty - cy) * Math.PI);
                    bool warpOver = ((cx + cy) & 1) == 0;
                    float weave = warpOver ? (threadX * 0.72f + threadY * 0.28f) : (threadY * 0.72f + threadX * 0.28f);

                    float clothFuzz = TileableFbmFast(u * 28f, v * 28f, 28, 28, 3);
                    float seamIndent = SmoothStepFast(0.0f, 0.048f, distSeam);

                    // Warm cream dashed quilting stitches right inside the diamond seams
                    float alongSeam = d1 < d2 ? f2 : f1;
                    float dash = (float)Math.Sin(alongSeam * Math.PI * 2.0 * 7.0);
                    bool isStitch = distSeam < 0.024f && dash > 0.18f;

                    float shade = (0.85f + 0.15f * seamIndent) * (0.90f + 0.14f * weave + (clothFuzz - 0.5f) * 0.08f);
                    float r = pr * shade;
                    float g = pg * shade;
                    float b = pb * shade;

                    if (isStitch)
                    {
                        r = r * 0.22f + 0.94f * 0.78f;
                        g = g * 0.22f + 0.90f * 0.78f;
                        b = b * 0.22f + 0.79f * 0.78f;
                    }

                    // Height: gentle pillow dome + crisp indented stitch seam + fine woven cotton relief
                    float h = 0.34f + puff * 0.42f + (seamIndent - 1f) * 0.22f + weave * 0.14f + (isStitch ? 0.12f : 0f);

                    // True matte cotton quilt smoothness: strictly 0.06..0.11!
                    float s = 0.060f + weave * 0.032f + clothFuzz * 0.015f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = h;
                    smoothness[idx] = s;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateLinenCloth(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            // Authentic crisp perpendicular warp-and-weft woven linen with organic slub yarns & micro-fuzz.
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    const float freq = 112f;
                    float tx = u * freq;
                    float ty = v * freq;
                    int cx = (int)Math.Floor(tx);
                    int cy = (int)Math.Floor(ty);
                    float fx = tx - cx;
                    float fy = ty - cy;

                    // Per-thread natural linen yarn thickness / slub variation
                    float warpSlub = 0.85f + 0.30f * Hash2D(cx & 127, 13);
                    float weftSlub = 0.85f + 0.30f * Hash2D(29, cy & 127);

                    float warpProfile = (float)Math.Sin(fx * Math.PI) * warpSlub;
                    float weftProfile = (float)Math.Sin(fy * Math.PI) * weftSlub;
                    bool over = ((cx + cy) & 1) == 0;
                    float weave = over
                        ? (warpProfile * 0.74f + weftProfile * 0.26f)
                        : (weftProfile * 0.74f + warpProfile * 0.26f);

                    float fuzz = TileableFbmFast(u * 32f, v * 32f, 32, 32, 3);
                    float tone = 0.87f + weave * 0.14f + (fuzz - 0.5f) * 0.07f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(0.96f * tone, 0.94f * tone, 0.90f * tone);
                    height[idx] = 0.24f + weave * 0.56f + fuzz * 0.20f;
                    // Strictly matte natural linen: 0.06..0.11
                    smoothness[idx] = 0.062f + weave * 0.032f + fuzz * 0.014f;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateDenimTwill(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Crisp 3x1 diagonal indigo denim twill + subtle ecru weft slub flecks
                    float diag = (u * 112f + v * 112f);
                    float diagFrac = diag - (float)Math.Floor(diag);
                    float twillRidge = (float)Math.Sin(diagFrac * Math.PI);
                    float crossThread = (float)Math.Sin((u * 112f - (float)Math.Floor(u * 112f)) * Math.PI);
                    float weave = twillRidge * 0.70f + crossThread * 0.30f;

                    float wash = TileableFbmFast(u * 12f, v * 12f, 12, 12, 3);
                    float slub = TileableFbmFast(u * 64f, v * 16f, 64, 16, 2);
                    float ecruFleck = SmoothStepFast(0.74f, 0.90f, slub) * (1f - twillRidge) * 0.35f;

                    float mix = Clamp01(weave * 0.30f + wash * 0.18f + ecruFleck);
                    float r = 0.17f * (1f - mix) + 0.42f * mix;
                    float g = 0.31f * (1f - mix) + 0.54f * mix;
                    float b = 0.51f * (1f - mix) + 0.71f * mix;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = 0.24f + weave * 0.58f + wash * 0.18f;
                    // Strictly matte denim cloth: 0.07..0.12
                    smoothness[idx] = 0.070f + weave * 0.036f + wash * 0.014f;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateKnitWool(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;

                    // Chunky cozy hand-knitted stockinette V-stitch wool with fuzzy fiber micro-variation
                    float colPhase = u * 36f;
                    float localX = colPhase - (float)Math.Floor(colPhase);
                    float vOffset = Math.Abs(localX - 0.5f) * 1.45f;
                    float rowWave = (float)Math.Sin((v * 36f + vOffset) * Math.PI * 2.0) * 0.5f + 0.5f;
                    float rib = (float)Math.Sin(localX * Math.PI);
                    float knit = rowWave * 0.62f + rib * 0.38f;
                    float yarnTwist = (float)Math.Sin((u * 144f + v * 72f) * Math.PI * 2.0) * 0.5f + 0.5f;
                    float woolFuzz = TileableFbmFast(u * 40f, v * 40f, 40, 40, 3);

                    float t = Clamp01(knit * 0.85f + yarnTwist * 0.15f);
                    float r = 0.63f + t * 0.24f + woolFuzz * 0.05f;
                    float g = 0.21f + t * 0.14f + woolFuzz * 0.03f;
                    float b = 0.14f + t * 0.09f + woolFuzz * 0.02f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(r, g, b);
                    height[idx] = 0.16f + knit * 0.64f + yarnTwist * 0.08f + woolFuzz * 0.12f;
                    // True matte cozy yarn wool: 0.05..0.095
                    smoothness[idx] = 0.050f + knit * 0.028f + woolFuzz * 0.014f;
                    metallic[idx] = 0f;
                }
            });
        }

        private static void GenerateBrushedMetal(int size, Color32[] albedo, float[] height, float[] smoothness, float[] metallic)
        {
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float streak = TileableFbmFast(u * 6f, v * 64f, 6, 64, 3);
                    float patina = TileableFbmFast(u * 12f, v * 12f, 12, 12, 2);
                    float tone = 0.89f + streak * 0.12f - patina * 0.04f;

                    int idx = rowOffset + x;
                    albedo[idx] = MakeColor32(tone, tone, tone);
                    height[idx] = 0.36f + streak * 0.48f + patina * 0.16f;
                    // Calibrated brushed brass smoothness: 0.55..0.62, metallic: 0.85
                    smoothness[idx] = 0.55f + streak * 0.07f;
                    metallic[idx] = 0.85f;
                }
            });
        }

        // =========================================================================
        // 512x512 Shared Seamless URP Micro-Detail Normal Heightfields (10x Scale)
        // =========================================================================

        private static void GenerateDetailWoodPoresHeight(int size, float[] height)
        {
            // High-frequency anisotropic wood micro-fibers & open pore grooves for crisp doll-eye close-ups.
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float fibers = TileableFbmFast(u * 64f, v * 8f, 64, 8, 3);
                    float microFibers = TileableFbmFast(u * 128f + 2.3f, v * 16f + 1.1f, 128, 16, 2);
                    float pores = TileableFbmFast(u * 96f + 5.7f, v * 16f + 3.4f, 96, 16, 2);
                    float porePit = SmoothStepFast(0.68f, 0.86f, pores);

                    height[rowOffset + x] = 0.55f + (fibers - 0.5f) * 0.34f + (microFibers - 0.5f) * 0.22f - porePit * 0.36f;
                }
            });
        }

        private static void GenerateDetailFabricWeaveHeight(int size, float[] height)
        {
            // High-frequency perpendicular woven yarn grid + natural cotton fiber tooth for doll & bedding close-ups.
            Parallel.For(0, size, y =>
            {
                float v = (float)y / size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    const float threads = 48f;
                    float tx = u * threads;
                    float ty = v * threads;
                    int cx = (int)Math.Floor(tx);
                    int cy = (int)Math.Floor(ty);
                    float wx = (float)Math.Sin((tx - cx) * Math.PI);
                    float wy = (float)Math.Sin((ty - cy) * Math.PI);
                    bool over = ((cx + cy) & 1) == 0;
                    float weave = over ? (wx * 0.76f + wy * 0.24f) : (wy * 0.76f + wx * 0.24f);
                    float tooth = TileableFbmFast(u * 96f, v * 96f, 96, 96, 2);

                    height[rowOffset + x] = 0.20f + weave * 0.62f + tooth * 0.18f;
                }
            });
        }

        // =========================================================================
        // Atmosphere, Sky & Wall Drawing Textures
        // =========================================================================

        private static void GenerateDustMoteTexture(int w, int h, Color32[] pixels)
        {
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float glow = Mathf.Clamp01(1f - r);
                    float softCore = Mathf.Pow(glow, 1.85f);
                    float brightCenter = Mathf.Pow(glow, 4.5f) * 0.35f;
                    float a = Mathf.Clamp01(softCore + brightCenter);
                    pixels[y * w + x] = new Color32(255, 248, 224, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        private static void GenerateSunbeamTexture(int w, int h, Color32[] pixels)
        {
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float fadeTop = SmoothStep(1.0f, 0.82f, v);
                float fadeBottom = SmoothStep(0.0f, 0.42f, v);
                float vertMask = fadeTop * fadeBottom;

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    float distCenter = Mathf.Abs(u - 0.5f) * 2f;
                    float horizMask = Mathf.Pow(Mathf.Clamp01(1f - distCenter), 2.1f);
                    float rays = 0.78f
                        + 0.14f * Mathf.Sin(u * Mathf.PI * 5f + 0.4f)
                        + 0.08f * Mathf.Sin(u * Mathf.PI * 11f - 0.8f);

                    float alpha = Mathf.Clamp01(vertMask * horizMask * rays);
                    pixels[y * w + x] = new Color32(255, 252, 236, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
        }

        private static void GenerateSkyMorning(int w, int h, Color32[] pixels)
        {
            Color horizon = new Color(1.00f, 0.94f, 0.80f);
            Color midSky = new Color(0.56f, 0.81f, 0.98f);
            Color zenith = new Color(0.30f, 0.58f, 0.90f);
            Color cloudLit = new Color(1.00f, 0.99f, 0.96f);
            Color cloudShade = new Color(0.84f, 0.90f, 0.96f);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                Color grad = v < 0.45f
                    ? Color.Lerp(horizon, midSky, SmoothStep(0.05f, 0.45f, v))
                    : Color.Lerp(midSky, zenith, SmoothStep(0.45f, 1.0f, v));

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    Color c = grad;

                    float sunDist = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(0.76f, 0.70f));
                    float sunHalo = Mathf.Exp(-sunDist * 4.5f) * 0.55f + Mathf.Exp(-sunDist * 18f) * 0.65f;
                    c += new Color(1.00f, 0.93f, 0.74f) * sunHalo;

                    float cloudBand = SmoothStep(0.22f, 0.42f, v) * SmoothStep(0.88f, 0.55f, v);
                    float n = TileableFbmFast(u * 5f + 0.3f, v * 4f + 0.1f, 5, 4, 4);
                    float cloud = SmoothStep(0.50f, 0.68f, n) * cloudBand;
                    if (cloud > 0.001f)
                    {
                        float shadeT = SmoothStep(0.30f, 0.68f, v);
                        Color clCol = Color.Lerp(cloudShade, cloudLit, shadeT);
                        c = Color.Lerp(c, clCol, cloud * 0.85f);
                    }

                    pixels[y * w + x] = ToColor32(c);
                }
            }
        }

        private static void GenerateSkyGolden(int w, int h, Color32[] pixels)
        {
            Color horizon = new Color(1.00f, 0.68f, 0.34f);
            Color midSky = new Color(0.95f, 0.47f, 0.38f);
            Color zenith = new Color(0.32f, 0.26f, 0.52f);
            Color cloudGold = new Color(1.00f, 0.84f, 0.54f);
            Color cloudRose = new Color(0.76f, 0.38f, 0.44f);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                Color grad = v < 0.42f
                    ? Color.Lerp(horizon, midSky, SmoothStep(0.05f, 0.42f, v))
                    : Color.Lerp(midSky, zenith, SmoothStep(0.42f, 1.0f, v));

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    Color c = grad;

                    float sunDist = Vector2.Distance(new Vector2(u * 2f, v), new Vector2(1.18f, 0.42f));
                    float sunHalo = Mathf.Exp(-sunDist * 3.8f) * 0.65f + Mathf.Exp(-sunDist * 16f) * 0.80f;
                    c += new Color(1.00f, 0.78f, 0.42f) * sunHalo;

                    float cloudBand = SmoothStep(0.18f, 0.38f, v) * SmoothStep(0.86f, 0.52f, v);
                    float n = TileableFbmFast(u * 5f + 1.2f, v * 4f + 0.5f, 5, 4, 4);
                    float cloud = SmoothStep(0.49f, 0.67f, n) * cloudBand;
                    if (cloud > 0.001f)
                    {
                        Color clCol = Color.Lerp(cloudRose, cloudGold, SmoothStep(0.65f, 0.25f, v));
                        c = Color.Lerp(c, clCol, cloud * 0.82f);
                    }

                    pixels[y * w + x] = ToColor32(c);
                }
            }
        }

        private static void GenerateSkyNight(int w, int h, Color32[] pixels)
        {
            Color horizon = new Color(0.13f, 0.19f, 0.34f);
            Color midSky = new Color(0.06f, 0.09f, 0.21f);
            Color zenith = new Color(0.03f, 0.04f, 0.12f);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                Color grad = v < 0.45f
                    ? Color.Lerp(horizon, midSky, SmoothStep(0.05f, 0.45f, v))
                    : Color.Lerp(midSky, zenith, SmoothStep(0.45f, 1.0f, v));

                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / (w - 1);
                    Color c = grad;

                    Vector2 moonPos = new Vector2(1.06f, 0.64f);
                    Vector2 cutPos = new Vector2(1.11f, 0.67f);
                    Vector2 p = new Vector2(u * 2f, v);
                    float dMoon = Vector2.Distance(p, moonPos);
                    float dCut = Vector2.Distance(p, cutPos);
                    float moonGlow = Mathf.Exp(-dMoon * 5.0f) * 0.36f;
                    c += new Color(0.75f, 0.86f, 1.00f) * moonGlow;

                    if (dMoon < 0.075f && dCut > 0.066f)
                    {
                        float rim = SmoothStep(0.075f, 0.060f, dMoon) * SmoothStep(0.066f, 0.080f, dCut);
                        c = Color.Lerp(c, new Color(1.00f, 0.96f, 0.82f), rim);
                    }

                    pixels[y * w + x] = ToColor32(c);
                }
            }

            System.Random rng = new System.Random(42077);
            for (int i = 0; i < 140; i++)
            {
                int sx = rng.Next(8, w - 8);
                int sy = rng.Next(Mathf.RoundToInt(h * 0.22f), h - 8);
                float radius = (i < 24) ? 2.4f : 1.35f;
                Color starCol = (i % 3 == 0)
                    ? new Color(1.00f, 0.94f, 0.74f)
                    : new Color(0.86f, 0.92f, 1.00f);
                BlendCircle(pixels, w, h, sx, sy, radius, starCol, 0.92f);
            }
        }

        private static void GenerateDrawingHouse(int w, int h, Color32[] pixels)
        {
            FillSketchPaper(w, h, pixels, new Color(0.96f, 0.93f, 0.85f));
            FillBand(pixels, w, h, 0.0f, 0.34f, new Color(0.55f, 0.78f, 0.44f), 0.72f);
            FillBand(pixels, w, h, 0.34f, 0.96f, new Color(0.72f, 0.88f, 0.97f), 0.42f);
            BlendCircle(pixels, w, h, w * 0.24f, h * 0.80f, 24f, new Color(0.98f, 0.82f, 0.24f), 0.92f);
            for (int r = 0; r < 8; r++)
            {
                float ang = r * Mathf.PI * 0.25f;
                DrawCrayonLine(pixels, w, h,
                    w * 0.24f + Mathf.Cos(ang) * 28f, h * 0.80f + Mathf.Sin(ang) * 28f,
                    w * 0.24f + Mathf.Cos(ang) * 42f, h * 0.80f + Mathf.Sin(ang) * 42f,
                    3.2f, new Color(0.96f, 0.76f, 0.20f));
            }
            FillRectCrayon(pixels, w, h, w * 0.34f, h * 0.28f, w * 0.74f, h * 0.56f, new Color(0.97f, 0.91f, 0.76f));
            FillTriangleCrayon(pixels, w, h, w * 0.28f, h * 0.56f, w * 0.80f, h * 0.56f, w * 0.54f, h * 0.76f, new Color(0.84f, 0.34f, 0.24f));
            FillRectCrayon(pixels, w, h, w * 0.49f, h * 0.28f, w * 0.59f, h * 0.43f, new Color(0.52f, 0.33f, 0.19f));
            FillRectCrayon(pixels, w, h, w * 0.62f, h * 0.41f, w * 0.70f, h * 0.49f, new Color(0.45f, 0.72f, 0.90f));
            BlendCircle(pixels, w, h, w * 0.20f, h * 0.22f, 8f, new Color(0.92f, 0.42f, 0.46f), 0.9f);
            BlendCircle(pixels, w, h, w * 0.84f, h * 0.20f, 8f, new Color(0.96f, 0.78f, 0.26f), 0.9f);
            DrawPaperBorder(pixels, w, h);
        }

        private static void GenerateDrawingStars(int w, int h, Color32[] pixels)
        {
            FillSketchPaper(w, h, pixels, new Color(0.95f, 0.92f, 0.86f));
            FillRectCrayon(pixels, w, h, w * 0.08f, h * 0.08f, w * 0.92f, h * 0.92f, new Color(0.18f, 0.26f, 0.48f));
            BlendCircle(pixels, w, h, w * 0.50f, h * 0.60f, 44f, new Color(0.98f, 0.86f, 0.34f), 0.96f);
            BlendCircle(pixels, w, h, w * 0.60f, h * 0.64f, 38f, new Color(0.18f, 0.26f, 0.48f), 0.96f);
            Vector2[] stars =
            {
                new Vector2(0.24f, 0.78f), new Vector2(0.76f, 0.78f), new Vector2(0.28f, 0.34f),
                new Vector2(0.74f, 0.38f), new Vector2(0.52f, 0.24f), new Vector2(0.38f, 0.82f)
            };
            for (int i = 0; i < stars.Length; i++)
            {
                float cx = w * stars[i].x;
                float cy = h * stars[i].y;
                DrawCrayonLine(pixels, w, h, cx - 12f, cy, cx + 12f, cy, 3.0f, new Color(1.00f, 0.92f, 0.46f));
                DrawCrayonLine(pixels, w, h, cx, cy - 12f, cx, cy + 12f, 3.0f, new Color(1.00f, 0.92f, 0.46f));
                BlendCircle(pixels, w, h, cx, cy, 5f, new Color(1.00f, 0.96f, 0.74f), 0.95f);
            }
            DrawPaperBorder(pixels, w, h);
        }

        private static void GenerateDrawingRainbowDoll(int w, int h, Color32[] pixels)
        {
            FillSketchPaper(w, h, pixels, new Color(0.96f, 0.93f, 0.86f));
            Color[] bands =
            {
                new Color(0.90f, 0.38f, 0.30f),
                new Color(0.96f, 0.68f, 0.28f),
                new Color(0.95f, 0.86f, 0.34f),
                new Color(0.44f, 0.76f, 0.48f),
                new Color(0.36f, 0.60f, 0.86f)
            };
            for (int b = 0; b < bands.Length; b++)
            {
                float rad = 92f - b * 9f;
                for (int s = 0; s < 40; s++)
                {
                    float a0 = Mathf.PI * (s / 40f);
                    float a1 = Mathf.PI * ((s + 1) / 40f);
                    DrawCrayonLine(pixels, w, h,
                        w * 0.50f + Mathf.Cos(a0) * rad, h * 0.48f + Mathf.Sin(a0) * rad,
                        w * 0.50f + Mathf.Cos(a1) * rad, h * 0.48f + Mathf.Sin(a1) * rad,
                        5.2f, bands[b]);
                }
            }
            FillBand(pixels, w, h, 0.0f, 0.22f, new Color(0.56f, 0.78f, 0.46f), 0.72f);
            BlendCircle(pixels, w, h, w * 0.50f, h * 0.44f, 20f, new Color(0.92f, 0.84f, 0.72f), 0.95f);
            FillRectCrayon(pixels, w, h, w * 0.42f, h * 0.22f, w * 0.58f, h * 0.38f, new Color(0.20f, 0.36f, 0.58f));
            FillRectCrayon(pixels, w, h, w * 0.40f, h * 0.36f, w * 0.60f, h * 0.40f, new Color(0.84f, 0.34f, 0.22f));
            FillRectCrayon(pixels, w, h, w * 0.41f, h * 0.48f, w * 0.59f, h * 0.53f, new Color(0.84f, 0.34f, 0.22f));
            BlendCircle(pixels, w, h, w * 0.46f, h * 0.44f, 3.2f, new Color(0.10f, 0.08f, 0.08f), 1f);
            BlendCircle(pixels, w, h, w * 0.54f, h * 0.44f, 3.2f, new Color(0.10f, 0.08f, 0.08f), 1f);
            BlendCircle(pixels, w, h, w * 0.69f, h * 0.46f, 7f, new Color(0.92f, 0.36f, 0.42f), 0.92f);
            BlendCircle(pixels, w, h, w * 0.74f, h * 0.46f, 7f, new Color(0.92f, 0.36f, 0.42f), 0.92f);
            FillTriangleCrayon(pixels, w, h, w * 0.66f, h * 0.45f, w * 0.77f, h * 0.45f, w * 0.715f, h * 0.39f, new Color(0.92f, 0.36f, 0.42f));
            DrawPaperBorder(pixels, w, h);
        }

        // =========================================================================
        // Material Creation & Update Helpers (URP Lit + Micro-Detail Normals)
        // =========================================================================

        private static Material CreateOrUpdateLitMat(
            string folder,
            string matName,
            PbrTextureSet proceduralPbr,
            Color baseColor,
            Vector2 tiling,
            float bumpScale,
            float smoothness,
            float metallic,
            bool emissive = false,
            Color emissionColor = default,
            DetailNormalConfig detail = default)
        {
            PbrTextureSet pbr = ResolveCc0Override(matName, proceduralPbr);
            Color effectiveBaseColor = pbr.AlbedoFromCc0Override ? Color.white : baseColor;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", effectiveBaseColor);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", pbr.Albedo);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }

            if (pbr.Normal != null && bumpScale > 0.001f && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", pbr.Normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (pbr.Mask != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", pbr.Mask);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                if (mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", null);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            }

            // Wire shared URP Micro-Detail Normal Map (_DETAIL_MULX2 + shared _DetailAlbedoMap_ST UV tiling).
            if (detail.NormalMap != null && detail.Scale > 0.001f && mat.HasProperty("_DetailNormalMap"))
            {
                if (mat.HasProperty("_DetailMask")) mat.SetTexture("_DetailMask", null);
                if (mat.HasProperty("_DetailAlbedoMap"))
                {
                    mat.SetTexture("_DetailAlbedoMap", null); // Uses URP default "linearGrey" (0.5 * 2.0 = 1.0 neutral)
                    mat.SetTextureScale("_DetailAlbedoMap", detail.Tiling);
                    mat.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
                }
                if (mat.HasProperty("_DetailAlbedoMapScale")) mat.SetFloat("_DetailAlbedoMapScale", 1.0f);
                mat.SetTexture("_DetailNormalMap", detail.NormalMap);
                mat.SetTextureScale("_DetailNormalMap", detail.Tiling);
                if (mat.HasProperty("_DetailNormalMapScale")) mat.SetFloat("_DetailNormalMapScale", detail.Scale);
                mat.EnableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
            }
            else
            {
                if (mat.HasProperty("_DetailAlbedoMap")) mat.SetTexture("_DetailAlbedoMap", null);
                if (mat.HasProperty("_DetailNormalMap")) mat.SetTexture("_DetailNormalMap", null);
                if (mat.HasProperty("_DetailNormalMapScale")) mat.SetFloat("_DetailNormalMapScale", 0f);
                mat.DisableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
            }

            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateDrawingMat(string folder, string matName, Texture2D drawingTex, Texture2D paperNormal)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", drawingTex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            if (paperNormal != null)
            {
                mat.SetTexture("_BumpMap", paperNormal);
                mat.SetTextureScale("_BumpMap", new Vector2(2f, 2f));
                mat.SetFloat("_BumpScale", 0.16f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.DisableKeyword("_DETAIL_MULX2");
            mat.DisableKeyword("_DETAIL_SCALED");
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateOpaqueUnlitMat(string folder, string matName, Texture2D tex, Color color)
        {
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpUnlit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpUnlit)
            {
                mat.shader = urpUnlit;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", Vector2.one);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            mat.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateAdditiveUnlitMat(string folder, string matName, Texture2D tex, Color color)
        {
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpUnlit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpUnlit)
            {
                mat.shader = urpUnlit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateParticleAdditiveMat(string folder, string matName, Texture2D tex, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            string path = $"{folder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // Thread-Safe Periodic Noise, Drawing & SerializedObject Helpers
        // =========================================================================

        private static float TileableValueNoiseFast(float x, float y, int periodX, int periodY)
        {
            int x0 = (int)Math.Floor(x);
            int y0 = (int)Math.Floor(y);
            float fx = x - x0;
            float fy = y - y0;
            float u = fx * fx * (3f - 2f * fx);
            float v = fy * fy * (3f - 2f * fy);

            int ix0 = Mod(x0, periodX);
            int ix1 = Mod(x0 + 1, periodX);
            int iy0 = Mod(y0, periodY);
            int iy1 = Mod(y0 + 1, periodY);

            float n00 = Hash2D(ix0, iy0);
            float n10 = Hash2D(ix1, iy0);
            float n01 = Hash2D(ix0, iy1);
            float n11 = Hash2D(ix1, iy1);

            float nx0 = n00 + (n10 - n00) * u;
            float nx1 = n01 + (n11 - n01) * u;
            return nx0 + (nx1 - nx0) * v;
        }

        private static float TileableFbmFast(float x, float y, int periodX, int periodY, int octaves)
        {
            float sum = 0f;
            float amp = 0.5f;
            float norm = 0f;
            int px = periodX;
            int py = periodY;
            float fx = x;
            float fy = y;

            for (int i = 0; i < octaves; i++)
            {
                sum += TileableValueNoiseFast(fx, fy, px, py) * amp;
                norm += amp;
                fx *= 2f;
                fy *= 2f;
                px *= 2;
                py *= 2;
                amp *= 0.5f;
            }

            return norm > 0f ? sum / norm : 0.5f;
        }

        private static float Hash2D(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) * (1f / 16777215f);
            }
        }

        private static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        private static byte ClampByte(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 255f) return 255;
            return (byte)(v + 0.5f);
        }

        private static Color32 MakeColor32(float r, float g, float b)
        {
            return new Color32(ClampByte(r * 255f), ClampByte(g * 255f), ClampByte(b * 255f), 255);
        }

        private static float SmoothStepFast(float a, float b, float x)
        {
            float t = Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Color32 ToColor32(Color c)
        {
            return new Color32(
                ClampByte(c.r * 255f),
                ClampByte(c.g * 255f),
                ClampByte(c.b * 255f),
                ClampByte(c.a * 255f));
        }

        private static void FillSketchPaper(int w, int h, Color32[] pixels, Color paper)
        {
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w;
                    float grain = TileableFbmFast(u * 18f, v * 18f, 18, 18, 2);
                    Color c = paper * (0.94f + 0.08f * grain);
                    pixels[y * w + x] = ToColor32(c);
                }
            }
        }

        private static void DrawPaperBorder(Color32[] pixels, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x < 6 || x >= w - 6 || y < 6 || y >= h - 6)
                    {
                        Color32 p = pixels[y * w + x];
                        pixels[y * w + x] = new Color32((byte)(p.r * 0.94f), (byte)(p.g * 0.93f), (byte)(p.b * 0.91f), 255);
                    }
                }
            }
        }

        private static void FillBand(Color32[] pixels, int w, int h, float yMinFrac, float yMaxFrac, Color col, float alpha)
        {
            int y0 = Mathf.Clamp(Mathf.RoundToInt(yMinFrac * h), 0, h - 1);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(yMaxFrac * h), 0, h - 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = 10; x < w - 10; x++)
                {
                    float crayon = 0.78f + 0.22f * Hash2D(x / 2, y / 2);
                    BlendPixel(pixels, w, x, y, col, alpha * crayon);
                }
            }
        }

        private static void FillRectCrayon(Color32[] pixels, int w, int h, float x0, float y0, float x1, float y1, Color col)
        {
            int ix0 = Mathf.Clamp(Mathf.RoundToInt(x0), 0, w - 1);
            int ix1 = Mathf.Clamp(Mathf.RoundToInt(x1), 0, w - 1);
            int iy0 = Mathf.Clamp(Mathf.RoundToInt(y0), 0, h - 1);
            int iy1 = Mathf.Clamp(Mathf.RoundToInt(y1), 0, h - 1);
            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    float grain = 0.84f + 0.16f * Hash2D(x / 2, y / 2);
                    BlendPixel(pixels, w, x, y, col * grain, 0.92f);
                }
            }
        }

        private static void FillTriangleCrayon(Color32[] pixels, int w, int h, float x0, float y0, float x1, float y1, float x2, float y2, Color col)
        {
            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(x0, Mathf.Min(x1, x2))), 0, w - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(x0, Mathf.Max(x1, x2))), 0, w - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(y0, Mathf.Min(y1, y2))), 0, h - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(y0, Mathf.Max(y1, y2))), 0, h - 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d1 = Sign2D(x, y, x0, y0, x1, y1);
                    float d2 = Sign2D(x, y, x1, y1, x2, y2);
                    float d3 = Sign2D(x, y, x2, y2, x0, y0);
                    bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
                    bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
                    if (!(hasNeg && hasPos))
                    {
                        float grain = 0.84f + 0.16f * Hash2D(x / 2, y / 2);
                        BlendPixel(pixels, w, x, y, col * grain, 0.94f);
                    }
                }
            }
        }

        private static float Sign2D(float px, float py, float ax, float ay, float bx, float by)
        {
            return (px - bx) * (ay - by) - (ax - bx) * (py - by);
        }

        private static void BlendCircle(Color32[] pixels, int w, int h, float cx, float cy, float radius, Color col, float alpha)
        {
            int minX = Mathf.Clamp(Mathf.FloorToInt(cx - radius - 1f), 0, w - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(cx + radius + 1f), 0, w - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(cy - radius - 1f), 0, h - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(cy + radius + 1f), 0, h - 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float mask = SmoothStep(radius + 0.8f, Mathf.Max(0f, radius - 1.2f), d);
                    if (mask > 0.001f)
                    {
                        BlendPixel(pixels, w, x, y, col, alpha * mask);
                    }
                }
            }
        }

        private static void DrawCrayonLine(Color32[] pixels, int w, int h, float x0, float y0, float x1, float y1, float radius, Color col)
        {
            int steps = Mathf.Max(4, Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)) * 1.4f));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                BlendCircle(pixels, w, h, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), radius, col, 0.85f);
            }
        }

        private static void BlendPixel(Color32[] pixels, int w, int x, int y, Color src, float alpha)
        {
            int idx = y * w + x;
            Color32 dst = pixels[idx];
            float inv = 1f - alpha;
            pixels[idx] = new Color32(
                ClampByte(dst.r * inv + src.r * 255f * alpha),
                ClampByte(dst.g * inv + src.g * 255f * alpha),
                ClampByte(dst.b * inv + src.b * 255f * alpha),
                255);
        }

        private static string ToFullPath(string assetPath)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static void SetBoolIfExists(SerializedObject so, string propPath, bool value)
        {
            SerializedProperty prop = so.FindProperty(propPath);
            if (prop != null && prop.propertyType == SerializedPropertyType.Boolean)
            {
                prop.boolValue = value;
            }
        }

        private static void SetIntIfExists(SerializedObject so, string propPath, int value)
        {
            SerializedProperty prop = so.FindProperty(propPath);
            if (prop != null && (prop.propertyType == SerializedPropertyType.Integer || prop.propertyType == SerializedPropertyType.Enum))
            {
                prop.intValue = value;
            }
        }

        private static void SetFloatIfExists(SerializedObject so, string propPath, float value)
        {
            SerializedProperty prop = so.FindProperty(propPath);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
            }
        }
    }
}
