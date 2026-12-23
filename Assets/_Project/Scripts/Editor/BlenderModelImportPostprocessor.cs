using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BedroomDoll.Editor
{
    /// <summary>
    /// Scoped, non-destructive FBX AssetPostprocessor for Assets/_Project/Art/Models/.
    /// Applies first-import ModelImporter defaults (only when importSettingsMissing is true)
    /// and logs non-blocking export sanity warnings without mutating prefabs or assets outside _Project.
    /// </summary>
    public sealed class BlenderModelImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!BlenderPipelineRules.IsManagedModelFbxPath(assetPath))
            {
                return;
            }

            if (!(assetImporter is ModelImporter importer))
            {
                return;
            }

            // Only apply defaults on first import so manual Inspector overrides are preserved on re-import.
            if (!importer.importSettingsMissing)
            {
                return;
            }

            BlenderPipelineRules.ApplyModelImportDefaults(importer, assetPath);
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (root == null || !BlenderPipelineRules.IsManagedModelFbxPath(assetPath))
            {
                return;
            }

            ModelImporter importer = assetImporter as ModelImporter;
            bool hasEnvMeshWithoutLightmapUvs = false;
            List<string> negativeScaleNodes = null;
            List<string> nonUniformNoisyPropNodes = null;

            Transform[] transforms = root.GetComponentsInChildren<Transform>(includeInactive: true);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                Vector3 localScale = t.localScale;

                if (localScale.x < 0f || localScale.y < 0f || localScale.z < 0f)
                {
                    if (negativeScaleNodes == null)
                    {
                        negativeScaleNodes = new List<string>(2);
                    }

                    negativeScaleNodes.Add(t.name);
                }

                BlenderAssetPrefix prefix = BlenderPipelineRules.DetectPrefix(t.name);
                if (prefix == BlenderAssetPrefix.NoisyProp)
                {
                    if (Mathf.Abs(localScale.x - localScale.y) > 0.002f
                        || Mathf.Abs(localScale.y - localScale.z) > 0.002f)
                    {
                        if (nonUniformNoisyPropNodes == null)
                        {
                            nonUniformNoisyPropNodes = new List<string>(2);
                        }

                        nonUniformNoisyPropNodes.Add(t.name);
                    }
                }

                if (!hasEnvMeshWithoutLightmapUvs
                    && importer != null
                    && !importer.generateSecondaryUV
                    && prefix == BlenderAssetPrefix.Environment)
                {
                    hasEnvMeshWithoutLightmapUvs = true;
                }
            }

            if (negativeScaleNodes != null)
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] '{assetPath}' has negative scale on node(s): {string.Join(", ", negativeScaleNodes)}. " +
                    "Apply Scale (Ctrl+A) and recalculate normals (Shift+N) in Blender to avoid inverted faces and broken MeshColliders.");
            }

            if (nonUniformNoisyPropNodes != null)
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] '{assetPath}' has non-uniform scale on PROP_Noisy_ node(s): {string.Join(", ", nonUniformNoisyPropNodes)}. " +
                    "Apply Scale (Ctrl+A) in Blender for clean Rigidbody collision.");
            }

            if (hasEnvMeshWithoutLightmapUvs)
            {
                Debug.LogWarning(
                    $"[Blender Pipeline] '{assetPath}' contains ENV_ geometry while 'Generate Lightmap UVs' is disabled on the ModelImporter. " +
                    "Enable 'Generate Lightmap UVs' in the FBX Inspector or prefix the FBX file with 'ENV_'.");
            }
        }
    }
}
