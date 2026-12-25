Shader "Seamkeep/TactileEnvironment"
{
    Properties
    {
        [Header(Base PBR Maps)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use Normal Map", Float) = 0.0
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 0.40
        [Toggle(_METALLICSPECGLOSSMAP)] _UseMetallicGlossMap ("Use MetallicGloss Map", Float) = 0.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.45
        [Toggle(_OCCLUSIONMAP)] _UseOcclusionMap ("Use Occlusion Map", Float) = 0.0
        _OcclusionMap ("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0

        [Header(World Space Triplanar Projection)]
        [Toggle(_WORLD_SPACE_UV)] _UseWorldSpaceUV ("Use World-Space Triplanar UV", Float) = 0.0
        _WorldUVScale ("World UV Scale (Tiles / UU)", Range(0.05, 4.0)) = 0.25

        [Header(Micro Detail Normal and Roughness Tiling)]
        [Toggle(_DETAIL_NORMAL)] _UseDetailNormal ("Use 14cm Micro-Detail Normal", Float) = 0.0
        _DetailNormalMap ("Detail Normal Map", 2D) = "bump" {}
        _DetailTiling ("Detail Tiling", Range(1.0, 64.0)) = 22.0
        _DetailNormalScale ("Detail Normal Scale", Range(0.0, 2.5)) = 0.90
        _DetailRoughnessVar ("Detail Roughness Variation", Range(0.0, 0.35)) = 0.16

        [Header(World Space Macro and Micro Breakup)]
        _MacroScale ("Macro Breakup Scale", Range(0.05, 2.0)) = 0.35
        _MacroRoughnessVar ("Macro Smoothness Variation", Range(0.0, 0.25)) = 0.08
        _MacroAlbedoVar ("Macro Albedo Variation", Range(0.0, 0.12)) = 0.03
        _MicroGrainScale ("Micro Grain Scale", Range(2.0, 60.0)) = 18.0
        _MicroNormalStrength ("Micro Normal Strength (<= 0.12)", Range(0.0, 0.12)) = 0.05

        [Header(Tactile Contact Grounding and Bounce)]
        _AmbientBounceTint ("Ambient Bounce / Cavity Tint", Color) = (0.88, 0.93, 1.0, 1.0)
        _AmbientBounceStrength ("Ambient Bounce Strength", Range(0.0, 1.0)) = 0.22
        _WarmHighlightBoost ("Sunlit Warm Specular Sheen", Range(0.0, 0.40)) = 0.08

        [Header(Emission)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [HideInInspector][NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _AmbientBounceTint;
            half4 _EmissionColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            float _WorldUVScale;
            float _MacroScale;
            half _MacroRoughnessVar;
            half _MacroAlbedoVar;
            float _MicroGrainScale;
            half _MicroNormalStrength;
            half _AmbientBounceStrength;
            half _WarmHighlightBoost;
            float _DetailTiling;
            half _DetailNormalScale;
            half _DetailRoughnessVar;
        CBUFFER_END

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_DetailNormalMap);  SAMPLER(sampler_DetailNormalMap);
        TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
        ENDHLSL

        // =====================================================================
        // Pass 1: UniversalForward (Full URP 17 Lit PBR + World Breakup + Forward+)
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One Zero
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EnvVert
            #pragma fragment EnvFrag

            // Material keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _DETAIL_NORMAL
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _WORLD_SPACE_UV
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF

            // URP 17 lighting, shadows, probes, SSAO & Forward+
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // Unity GI & Fog keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS        : POSITION;
                float3 normalOS          : NORMAL;
                float4 tangentOS         : TANGENT;
                float2 texcoord          : TEXCOORD0;
                float2 staticLightmapUV  : TEXCOORD1;
                float2 dynamicLightmapUV : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS        : SV_POSITION;
                float2 uv                : TEXCOORD0;
                float3 positionWS        : TEXCOORD1;
                float3 normalWS          : TEXCOORD2;
                #if defined(_NORMALMAP)
                    half4 tangentWS      : TEXCOORD3;
                #endif
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    half4 fogAndVertex   : TEXCOORD4;
                #else
                    half  fogFactor      : TEXCOORD4;
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord   : TEXCOORD5;
                #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
                #ifdef DYNAMICLIGHTMAP_ON
                    float2 dynamicLightmapUV : TEXCOORD7;
                #endif
                #ifdef USE_APV_PROBE_OCCLUSION
                    float4 probeOcclusion    : TEXCOORD8;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float EnvHash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float EnvValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = EnvHash31(i + float3(0, 0, 0));
                float n100 = EnvHash31(i + float3(1, 0, 0));
                float n010 = EnvHash31(i + float3(0, 1, 0));
                float n110 = EnvHash31(i + float3(1, 1, 0));
                float n001 = EnvHash31(i + float3(0, 0, 1));
                float n101 = EnvHash31(i + float3(1, 0, 1));
                float n011 = EnvHash31(i + float3(0, 1, 1));
                float n111 = EnvHash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);
                return lerp(nxy0, nxy1, u.z);
            }

            // Single-pass 3D value noise + exact analytic gradient (4x fewer hashes than 4-tap finite diff!)
            float4 EnvValueNoise3DGrad(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float3 du = 6.0 * f * (1.0 - f);

                float a = EnvHash31(i + float3(0, 0, 0));
                float b = EnvHash31(i + float3(1, 0, 0));
                float c = EnvHash31(i + float3(0, 1, 0));
                float d = EnvHash31(i + float3(1, 1, 0));
                float e = EnvHash31(i + float3(0, 0, 1));
                float f1 = EnvHash31(i + float3(1, 0, 1));
                float g = EnvHash31(i + float3(0, 1, 1));
                float h = EnvHash31(i + float3(1, 1, 1));

                float k0 = a;
                float k1 = b - a;
                float k2 = c - a;
                float k3 = e - a;
                float k4 = a - b - c + d;
                float k5 = a - c - e + g;
                float k6 = a - b - e + f1;
                float k7 = -a + b + c - d + e - f1 - g + h;

                float val = k0 + k1 * u.x + k2 * u.y + k3 * u.z
                          + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x
                          + k7 * u.x * u.y * u.z;

                float3 grad = du * float3(
                    k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z,
                    k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x,
                    k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y);

                return float4(val, grad);
            }

            float EnvMacroFbm(float3 posWS)
            {
                float3 p = posWS * _MacroScale;
                float a = EnvValueNoise3D(p);
                float b = EnvValueNoise3D(p * 2.13 + 7.4);
                return a * 0.65 + b * 0.35;
            }

            // World-space triplanar sampling (skips negligible axes with explicit grads -> 3x fewer taps on flat floors/walls!)
            half4 SampleTriplanarRGBA(TEXTURE2D_PARAM(tex, samp), float3 posWS, float3 triW, float scale)
            {
                float2 uvX = posWS.zy * scale; float2 dXdx = ddx(uvX); float2 dXdy = ddy(uvX);
                float2 uvY = posWS.xz * scale; float2 dYdx = ddx(uvY); float2 dYdy = ddy(uvY);
                float2 uvZ = posWS.xy * scale; float2 dZdx = ddx(uvZ); float2 dZdy = ddy(uvZ);

                half4 accum = half4(0, 0, 0, 0);
                half accumW = 0.0h;
                if (triW.x > 0.01) { accum += SAMPLE_TEXTURE2D_GRAD(tex, samp, uvX, dXdx, dXdy) * half(triW.x); accumW += half(triW.x); }
                if (triW.y > 0.01) { accum += SAMPLE_TEXTURE2D_GRAD(tex, samp, uvY, dYdx, dYdy) * half(triW.y); accumW += half(triW.y); }
                if (triW.z > 0.01) { accum += SAMPLE_TEXTURE2D_GRAD(tex, samp, uvZ, dZdx, dZdy) * half(triW.z); accumW += half(triW.z); }
                return accum / max(accumW, 1e-4h);
            }

            half3 SampleTriplanarNormalWS(TEXTURE2D_PARAM(tex, samp), float3 posWS, half3 geomNormalWS, float3 triW, float scale, half bumpScale)
            {
                float2 uvX = posWS.zy * scale; float2 dXdx = ddx(uvX); float2 dXdy = ddy(uvX);
                float2 uvY = posWS.xz * scale; float2 dYdx = ddx(uvY); float2 dYdy = ddy(uvY);
                float2 uvZ = posWS.xy * scale; float2 dZdx = ddx(uvZ); float2 dZdy = ddy(uvZ);

                half3 accum = half3(0, 0, 0);
                if (triW.x > 0.01)
                {
                    half3 tnx = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tex, samp, uvX, dXdx, dXdy), bumpScale);
                    accum += half3(geomNormalWS.x, tnx.y + geomNormalWS.y, tnx.x + geomNormalWS.z) * half(triW.x);
                }
                if (triW.y > 0.01)
                {
                    half3 tny = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tex, samp, uvY, dYdx, dYdy), bumpScale);
                    accum += half3(tny.x + geomNormalWS.x, geomNormalWS.y, tny.y + geomNormalWS.z) * half(triW.y);
                }
                if (triW.z > 0.01)
                {
                    half3 tnz = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tex, samp, uvZ, dZdx, dZdy), bumpScale);
                    accum += half3(tnz.x + geomNormalWS.x, tnz.y + geomNormalWS.y, geomNormalWS.z) * half(triW.z);
                }
                return NormalizeNormalPerPixel(accum);
            }

            half3 LightingTactileDirect(BRDFData brdfData, Light light, half3 normalWS, half3 viewDirWS)
            {
                half NdotL = saturate(dot(normalWS, light.direction));
                half3 radiance = light.color * half(light.distanceAttenuation * light.shadowAttenuation * NdotL);
                half spec = DirectBRDFSpecular(brdfData, normalWS, light.direction, viewDirWS);
                // Subtle warm sunlit grazing specular lift on oak planks & satin wood
                half warmSheen = 1.0h + _WarmHighlightBoost * (1.0h - brdfData.perceptualRoughness);
                return (brdfData.diffuse + brdfData.specular * spec * warmSheen) * radiance;
            }

            Varyings EnvVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vPos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vNorm = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vPos.positionCS;
                output.positionWS = vPos.positionWS;
                output.normalWS = vNorm.normalWS;
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);

                #if defined(_NORMALMAP)
                    real sign = input.tangentOS.w * GetOddNegativeScale();
                    output.tangentWS = half4(vNorm.tangentWS.xyz, sign);
                #endif

                half fogFactor = 0;
                #if !defined(_FOG_FRAGMENT)
                    fogFactor = ComputeFogFactor(vPos.positionCS.z);
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    half3 vLight = VertexLighting(vPos.positionWS, vNorm.normalWS);
                    output.fogAndVertex = half4(fogFactor, vLight);
                #else
                    output.fogFactor = fogFactor;
                #endif

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    output.shadowCoord = GetShadowCoord(vPos);
                #endif

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                #ifdef DYNAMICLIGHTMAP_ON
                    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
                #endif
                #ifdef USE_APV_PROBE_OCCLUSION
                    OUTPUT_SH4(vPos.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vPos.positionWS), output.vertexSH, output.probeOcclusion);
                #else
                    OUTPUT_SH4(vPos.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vPos.positionWS), output.vertexSH, output.positionCS);
                #endif

                return output;
            }

            void EnvFrag(
                Varyings input,
                out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif

                half3 geomNormalWS = NormalizeNormalPerPixel(input.normalWS);
                float3 triW = pow(max(abs(geomNormalWS), 1e-4), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 1e-4);

                // 1. Sample Base PBR Maps (Standard UV0 or World-Space Triplanar)
                #if defined(_WORLD_SPACE_UV)
                    half4 baseSample = SampleTriplanarRGBA(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), input.positionWS, triW, _WorldUVScale);
                    #if defined(_METALLICSPECGLOSSMAP)
                        half4 mgSample = SampleTriplanarRGBA(TEXTURE2D_ARGS(_MetallicGlossMap, sampler_MetallicGlossMap), input.positionWS, triW, _WorldUVScale);
                        half metallic = mgSample.r;
                        half smoothness = mgSample.a * _Smoothness;
                    #else
                        half metallic = _Metallic;
                        half smoothness = _Smoothness;
                    #endif
                    #if defined(_OCCLUSIONMAP)
                        half occRaw = SampleTriplanarRGBA(TEXTURE2D_ARGS(_OcclusionMap, sampler_OcclusionMap), input.positionWS, triW, _WorldUVScale).g;
                        half occlusion = LerpWhiteTo(occRaw, _OcclusionStrength);
                    #else
                        half occlusion = 1.0h;
                    #endif
                    #if defined(_NORMALMAP)
                        half3 normalWS = SampleTriplanarNormalWS(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), input.positionWS, geomNormalWS, triW, _WorldUVScale, _BumpScale);
                    #else
                        half3 normalWS = geomNormalWS;
                    #endif
                #else
                    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                    #if defined(_METALLICSPECGLOSSMAP)
                        half4 mgSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                        half metallic = mgSample.r;
                        half smoothness = mgSample.a * _Smoothness;
                    #else
                        half metallic = _Metallic;
                        half smoothness = _Smoothness;
                    #endif
                    #if defined(_OCCLUSIONMAP)
                        half occRaw = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).g;
                        half occlusion = LerpWhiteTo(occRaw, _OcclusionStrength);
                    #else
                        half occlusion = 1.0h;
                    #endif
                    #if defined(_NORMALMAP)
                        half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                        float sgn = input.tangentWS.w;
                        float3 bitangent = sgn * cross(geomNormalWS, input.tangentWS.xyz);
                        half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, geomNormalWS)));
                    #else
                        half3 normalWS = geomNormalWS;
                    #endif
                #endif

                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // 2. High-Frequency 14cm Micro-Detail Normal + Coupled Micro-Roughness & Micro-Cavity Breakup
                //    World-space triplanar projection ensures uniform crisp weave/wood-pore density across
                //    10x toy-scale rooms (40 UU floors, 21 UU rugs, 9 UU drawers, plush & walls) with zero UV stretch!
                #if defined(_DETAIL_NORMAL)
                {
                    float detailWorldScale = _DetailTiling * 0.08;
                    half3 detailN = SampleTriplanarNormalWS(
                        TEXTURE2D_ARGS(_DetailNormalMap, sampler_DetailNormalMap),
                        input.positionWS,
                        geomNormalWS,
                        triW,
                        detailWorldScale,
                        _DetailNormalScale);
                    // Reoriented/UDN blend of micro-detail normal perturbation onto base normalWS
                    half3 detailPerturb = detailN - geomNormalWS;
                    normalWS = NormalizeNormalPerPixel(normalWS + detailPerturb);

                    // Physically coupled micro-roughness breakup from detail normal slope (zero artificial blackening!)
                    half detailSlope = saturate(length(detailPerturb) * 1.25h);
                    smoothness = saturate(smoothness - detailSlope * _DetailRoughnessVar);
                }
                #endif

                // 3. World-Space Macro Roughness & Albedo Warmth Breakup (eliminates dead uniform plastic surfaces!)
                if (_MacroRoughnessVar > 0.0005h || _MacroAlbedoVar > 0.0005h)
                {
                    half macroNoise = half(EnvMacroFbm(input.positionWS));
                    half macroSigned = (macroNoise - 0.5h) * 2.0h;
                    smoothness = saturate(smoothness + macroSigned * _MacroRoughnessVar);
                    albedo *= (1.0h + macroSigned * _MacroAlbedoVar);
                }

                // 3. Ultra-Subtle Anti-Aliased World-Space Micro-Grain Normal (analytic gradient, 4x fewer 3D hashes!)
                if (_MicroNormalStrength > 0.0005h)
                {
                    float3 mp = input.positionWS * _MicroGrainScale;
                    float fw = length(fwidth(mp));
                    float aa = saturate(1.0 - smoothstep(0.35, 1.40, fw));
                    if (aa > 0.01)
                    {
                        float3 grad = EnvValueNoise3DGrad(mp).yzw;
                        grad -= float3(normalWS) * dot(grad, float3(normalWS));
                        normalWS = NormalizeNormalPerPixel(normalWS - half3(grad) * (_MicroNormalStrength * half(aa)));
                    }
                }

                // 4. Populate URP 17 InputData & SurfaceData
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    inputData.shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    inputData.fogCoord = InitializeInputDataFog(float4(inputData.positionWS, 1.0), input.fogAndVertex.x);
                    inputData.vertexLighting = input.fogAndVertex.yzw;
                #else
                    inputData.fogCoord = InitializeInputDataFog(float4(inputData.positionWS, 1.0), input.fogFactor);
                #endif

                #if defined(DYNAMICLIGHTMAP_ON)
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                    #ifdef USE_APV_PROBE_OCCLUSION
                        inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
                    #else
                        float4 dummyOcc = 1.0;
                        inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS, input.positionCS.xy, dummyOcc, inputData.shadowMask);
                    #endif
                #else
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #endif

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = occlusion;
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.alpha = 1.0h;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.clearCoatMask = 0.0h;
                surfaceData.clearCoatSmoothness = 0.0h;

                BRDFData brdfData;
                InitializeBRDFData(surfaceData, brdfData);
                const BRDFData noClearCoat = (BRDFData)0;

                half4 shadowMask = CalculateShadowMask(inputData);
                AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
                uint meshRenderingLayers = GetMeshRenderingLayer();
                Light mainLight = GetMainLight(inputData, shadowMask, aoFactor);
                MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

                // Subtle cool-sky / cavity bounce tint so shadowed regions breathe with depth (Warm Key vs Cool Shadow!)
                half shadowMix = saturate(1.0h - (saturate(dot(inputData.normalWS, mainLight.direction)) * mainLight.shadowAttenuation));
                half cavityFactor = saturate(shadowMix * 0.65h + (1.0h - aoFactor.indirectAmbientOcclusion) * 0.65h);
                half3 tintedBakedGI = inputData.bakedGI * lerp(half3(1.0h, 1.0h, 1.0h), _AmbientBounceTint.rgb, cavityFactor * _AmbientBounceStrength);

                half3 color = GlobalIllumination(
                    brdfData, noClearCoat, 0.0h,
                    tintedBakedGI, aoFactor.indirectAmbientOcclusion,
                    inputData.positionWS, inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);

                color += surfaceData.emission;

                #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
                #endif
                {
                    color += LightingTactileDirect(brdfData, mainLight, inputData.normalWS, inputData.viewDirectionWS);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_FORWARD_PLUS
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        {
                            color += LightingTactileDirect(brdfData, light, inputData.normalWS, inputData.viewDirectionWS);
                        }
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        {
                            color += LightingTactileDirect(brdfData, light, inputData.normalWS, inputData.viewDirectionWS);
                        }
                    LIGHT_LOOP_END
                #endif

                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    color += inputData.vertexLighting * brdfData.diffuse;
                #endif

                color = MixFog(color, inputData.fogCoord);
                outColor = half4(color, 1.0h);

                #ifdef _WRITE_RENDERING_LAYERS
                    uint renderingLayers = GetMeshRenderingLayer();
                    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
                #endif
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 2: ShadowCaster
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output = (ShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 3: DepthOnly
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 4: DepthNormals (Spotless Smooth Normals — Zero Dirty Wall SSAO!)
        // =====================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag

            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct DNAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DNVaryings DNVert(DNAttributes input)
            {
                DNVaryings output = (DNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            void DNFrag(
                DNVaryings input,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOct = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOct);
                    outNormalWS = half4(packedNormalWS, 0.0h);
                #else
                    outNormalWS = half4(half3(normalWS), 0.0h);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                    uint renderingLayers = GetMeshRenderingLayer();
                    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
                #endif
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 5: Meta (Lightmap Baking Bounce Albedo & Emission)
        // =====================================================================
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex UniversalVertexMeta
            #pragma fragment EnvMetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            half4 EnvMetaFrag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = albedo;
                metaInput.Emission = _EmissionColor.rgb;
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
