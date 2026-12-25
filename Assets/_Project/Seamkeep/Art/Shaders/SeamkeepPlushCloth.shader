Shader "Seamkeep/PlushCloth"
{
    Properties
    {
        [Header(Base Surface)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (0.93, 0.86, 0.75, 1)
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.10
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use Tangent Normal Map", Float) = 0.0
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.0
        [NoScaleOffset] _OcclusionMap ("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0

        [Header(Object Space Triplanar Micro Weave)]
        _WeaveScale ("Triplanar Weave Scale", Range(4.0, 220.0)) = 128.0
        _WeaveNormalStrength ("Weave Normal Strength", Range(0.0, 0.35)) = 0.07
        _WeaveColorVar ("Weave Albedo Variation", Range(0.0, 0.12)) = 0.028
        _WeaveStyle ("Weave Style (0=Cotton, 1=Knit, 2=Denim)", Range(0.0, 2.0)) = 0.0

        [Header(Velvet Plush Fuzz Rim Sheen)]
        _FuzzColor ("Plush Fuzz Color", Color) = (1.0, 0.96, 0.90, 1.0)
        _FuzzPower ("Fuzz Rim Tightness", Range(1.2, 6.0)) = 2.6
        _FuzzIntensity ("Fuzz Rim Intensity", Range(0.0, 1.5)) = 0.42

        [Header(Soft Subsurface Wrap Diffuse)]
        _WrapAmount ("Subsurface Wrap Amount", Range(0.0, 0.50)) = 0.32
        _SubsurfaceTint ("Subsurface Warm Tint", Color) = (1.0, 0.78, 0.62, 1.0)
        _SubsurfaceStrength ("Subsurface Scatter Strength", Range(0.0, 0.60)) = 0.22

        [Header(Optional Glossy ClearCoat)]
        _ClearCoatMask ("ClearCoat Mask", Range(0.0, 1.0)) = 0.0
        _ClearCoatSmoothness ("ClearCoat Smoothness", Range(0.0, 1.0)) = 0.85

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
            half4 _FuzzColor;
            half4 _SubsurfaceTint;
            half4 _EmissionColor;
            half _Smoothness;
            half _Metallic;
            half _BumpScale;
            half _OcclusionStrength;
            float _WeaveScale;
            half _WeaveNormalStrength;
            half _WeaveColorVar;
            half _WeaveStyle;
            half _FuzzPower;
            half _FuzzIntensity;
            half _WrapAmount;
            half _SubsurfaceStrength;
            half _ClearCoatMask;
            half _ClearCoatSmoothness;
        CBUFFER_END

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
        ENDHLSL

        // =====================================================================
        // Pass 1: UniversalForward (Full URP 17 PBR + Plush Cloth + Forward+)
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
            #pragma vertex PlushVert
            #pragma fragment PlushFrag

            // Material keywords
            #pragma shader_feature_local _NORMALMAP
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
                float3 positionOS        : TEXCOORD3;
                float3 normalOS          : TEXCOORD4;
                #if defined(_NORMALMAP)
                    half4 tangentWS      : TEXCOORD5;
                #endif
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    half4 fogAndVertex   : TEXCOORD6;
                #else
                    half  fogFactor      : TEXCOORD6;
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord   : TEXCOORD7;
                #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
                #ifdef DYNAMICLIGHTMAP_ON
                    float2 dynamicLightmapUV : TEXCOORD9;
                #endif
                #ifdef USE_APV_PROBE_OCCLUSION
                    float4 probeOcclusion    : TEXCOORD10;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Fast, artifact-free 2D value noise for organic hand-spun fiber wander
            float PlushHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float PlushValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = PlushHash21(i);
                float b = PlushHash21(i + float2(1.0, 0.0));
                float c = PlushHash21(i + float2(0.0, 1.0));
                float d = PlushHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Evaluates soft cotton/felt, knit wool, or fine twill denim height in [0, 1] + analytic tangent gradient (9x less ALU than 3-tap finite diff!)
            void EvalClothWeaveAxis(float2 uv, half style, out float h, out float2 grad)
            {
                // Subtle hand-loomed fiber wander so cloth never reads as digital grid
                float n1 = PlushValueNoise2D(uv * 0.23 + 3.1);
                float n2 = PlushValueNoise2D(uv * 0.23 + 17.4);
                float2 p = uv + (float2(n1, n2) - 0.5) * 0.22;

                float feltFuzz = PlushValueNoise2D(p * 1.85 + 9.2);

                if (style < 0.5h)
                {
                    // Style 0: Ultra-fine soft brushed cotton/muslin cross-weave + velvety felt nap
                    float2 cell = floor(p);
                    float2 f = frac(p);
                    float checker = fmod(abs(cell.x + cell.y), 2.0);
                    float warpGain = lerp(0.72, 1.0, checker);
                    float weftGain = lerp(1.0, 0.72, checker);
                    float warp = 0.5 - 0.5 * cos(f.x * TWO_PI);
                    float weft = 0.5 - 0.5 * cos(f.y * TWO_PI);
                    float overWarp = warpGain * warp;
                    float overWeft = weftGain * weft;
                    float crossWeave = max(overWarp, overWeft);
                    h = lerp(crossWeave, feltFuzz, 0.62);

                    float dwarp = warpGain * (0.5 * TWO_PI * sin(f.x * TWO_PI));
                    float dweft = weftGain * (0.5 * TWO_PI * sin(f.y * TWO_PI));
                    grad = (overWarp >= overWeft) ? float2(dwarp * 0.38, 0.0) : float2(0.0, dweft * 0.38);
                }
                else if (style < 1.5h)
                {
                    // Style 1: Soft cozy knit wool fleece (beanie cuff, scarf, pom-pom)
                    float2 kp = p * float2(0.78, 0.58);
                    float fx = frac(kp.x);
                    float vShift = abs(fx - 0.5) * 0.65;
                    float dvShiftDx = (fx >= 0.5 ? 0.65 : -0.65) * 0.78;
                    float rib = 0.5 + 0.5 * sin(kp.x * TWO_PI);
                    float loopPhase = (kp.y + vShift) * TWO_PI;
                    float loop = 0.5 + 0.5 * sin(loopPhase);
                    float knit = rib * 0.52 + loop * 0.48;
                    h = lerp(knit, feltFuzz, 0.56);

                    float dribDx = (0.5 * TWO_PI * 0.78) * cos(kp.x * TWO_PI);
                    float dloopBase = (0.5 * TWO_PI) * cos(loopPhase);
                    grad = float2(
                        (0.52 * dribDx + 0.48 * dloopBase * dvShiftDx) * 0.44,
                        (0.48 * dloopBase * 0.58) * 0.44);
                }
                else
                {
                    // Style 2: Fine soft brushed denim twill / fine-gauge knit
                    float phaseA = (p.x + p.y * 0.75) * TWO_PI;
                    float phaseB = (p.x - p.y * 0.75) * TWO_PI;
                    float diagA = 0.5 + 0.5 * sin(phaseA);
                    float diagB = 0.5 + 0.5 * sin(phaseB);
                    float twill = diagA * 0.62 + diagB * 0.38;
                    h = lerp(twill, feltFuzz, 0.58);

                    float dA = (0.5 * TWO_PI) * cos(phaseA);
                    float dB = (0.5 * TWO_PI) * cos(phaseB);
                    grad = float2(
                        (0.62 * dA + 0.38 * dB) * 0.42,
                        (0.62 * 0.75 * dA - 0.38 * 0.75 * dB) * 0.42);
                }

                grad = clamp(grad, -1.5, 1.5) * 0.45;
            }

            void EvalTriplanarWeave(
                float3 posOS,
                float3 normalOS,
                out float3 bumpOS,
                out half weaveValue)
            {
                bumpOS = float3(0.0, 0.0, 0.0);
                weaveValue = 0.5h;

                if (_WeaveNormalStrength <= 0.0005h && _WeaveColorVar <= 0.0005h)
                {
                    return;
                }

                float2 uvX = posOS.yz * _WeaveScale;
                float2 uvY = posOS.xz * _WeaveScale;
                float2 uvZ = posOS.xy * _WeaveScale;

                // Derivative-based AA fade so cloth stays silky-smooth with zero moire at any distance
                float fw = max(length(fwidth(uvX)), max(length(fwidth(uvY)), length(fwidth(uvZ))));
                float aaFade = saturate(1.0 - smoothstep(0.28, 1.10, fw));
                if (aaFade <= 0.01)
                {
                    return;
                }

                float3 absN = abs(normalOS);
                float3 w = pow(max(absN, 1e-4), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);

                half style = _WeaveStyle;
                float3 accumGrad = float3(0.0, 0.0, 0.0);
                float accumH = 0.0;
                float accumW = 0.0;

                if (w.x > 0.04)
                {
                    float hX; float2 gX;
                    EvalClothWeaveAxis(uvX, style, hX, gX);
                    accumGrad += float3(0.0, -gX.x, -gX.y) * w.x;
                    accumH += hX * w.x;
                    accumW += w.x;
                }
                if (w.y > 0.04)
                {
                    float hY; float2 gY;
                    EvalClothWeaveAxis(uvY, style, hY, gY);
                    accumGrad += float3(-gY.x, 0.0, -gY.y) * w.y;
                    accumH += hY * w.y;
                    accumW += w.y;
                }
                if (w.z > 0.04)
                {
                    float hZ; float2 gZ;
                    EvalClothWeaveAxis(uvZ, style, hZ, gZ);
                    accumGrad += float3(-gZ.x, -gZ.y, 0.0) * w.z;
                    accumH += hZ * w.z;
                    accumW += w.z;
                }

                float invW = 1.0 / max(accumW, 1e-4);
                bumpOS = (accumGrad * invW) * aaFade;
                weaveValue = half(lerp(0.5, accumH * invW, aaFade));
            }

            // Custom Soft Semi-Realism Plush Cloth Direct BRDF (Wrap Diffuse + Warm SSS + Charlie Fuzz + ClearCoat)
            half3 LightingPlushDirect(
                BRDFData brdfData,
                BRDFData brdfDataClearCoat,
                Light light,
                half3 normalWS,
                half3 viewDirWS,
                half clearCoatMask)
            {
                half atten = half(light.distanceAttenuation * light.shadowAttenuation);
                half rawNdotL = dot(normalWS, light.direction);

                // Soft Subsurface Wrap Diffuse (energy-balanced so highlights stay crisp & shadow edge stays plush)
                half wrap = _WrapAmount;
                half wrappedNdotL = saturate((rawNdotL + wrap) / (1.0h + wrap));
                half wrapNorm = 1.0h / (1.0h + wrap * 0.42h);
                half3 diffuseTerm = brdfData.diffuse * (wrappedNdotL * wrapNorm);

                // Warm fabric subsurface glow right across the shadow terminator
                half sssBand = saturate(1.0h - abs(rawNdotL)) * saturate(rawNdotL + wrap * 1.45h);
                half sssShadowSoft = lerp(0.32h, 1.0h, light.shadowAttenuation);
                half3 sssTerm = brdfData.diffuse * _SubsurfaceTint.rgb * (_SubsurfaceStrength * sssBand)
                    * light.color * half(light.distanceAttenuation) * sssShadowSoft;

                // Direct PBR specular (gentle on cloth, crisp on satin wood/buttons)
                half NdotL = saturate(rawNdotL);
                half3 specTerm = brdfData.specular * DirectBRDFSpecular(brdfData, normalWS, light.direction, viewDirWS) * NdotL;

                // Optional glossy ClearCoat (crisp catchlights on button eyes!)
                half NoV = saturate(dot(normalWS, viewDirWS));
                if (clearCoatMask > 0.001h)
                {
                    half coatSpec = kDielectricSpec.r * DirectBRDFSpecular(brdfDataClearCoat, normalWS, light.direction, viewDirWS) * NdotL;
                    half coatFresnel = kDielectricSpec.x + kDielectricSpec.a * Pow4(1.0h - NoV);
                    diffuseTerm *= (1.0h - clearCoatMask * coatFresnel);
                    specTerm = specTerm * (1.0h - clearCoatMask * coatFresnel) + coatSpec * clearCoatMask;
                }

                // Charlie-inspired Velvet / Plush Fuzz Rim Sheen (warm grazing sunlight scatter + backlit fiber halo)
                half grazing = pow(saturate(1.0h - NoV), _FuzzPower);
                half lightWrapMask = saturate(rawNdotL * 0.55h + 0.55h);
                half backScatter = pow(saturate(dot(viewDirWS, -light.direction)), 3.0h) * 0.35h;
                half3 fuzzDirect = _FuzzColor.rgb * (_FuzzIntensity * grazing * (lightWrapMask * 0.72h + backScatter));

                return (diffuseTerm + specTerm + fuzzDirect) * light.color * atten + sssTerm;
            }

            Varyings PlushVert(Attributes input)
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
                output.positionOS = input.positionOS.xyz;
                output.normalOS = normalize(input.normalOS);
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

            void PlushFrag(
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

                // 1. Base Albedo & Occlusion
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half occSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).g;
                half occlusion = LerpWhiteTo(occSample, _OcclusionStrength);

                // 2. Object-Space Triplanar Micro-Weave (zero UV seams / zero chin polar pinching!)
                float3 bumpOS;
                half weaveVal;
                EvalTriplanarWeave(input.positionOS, normalize(input.normalOS), bumpOS, weaveVal);
                albedo *= (1.0h + (weaveVal - 0.5h) * 2.0h * _WeaveColorVar);

                // 3. World-space Normal (optional tangent normal + delicate triplanar weave perturbation)
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_NORMALMAP)
                    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    float sgn = input.tangentWS.w;
                    float3 bitangent = sgn * cross(normalWS, input.tangentWS.xyz);
                    normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, normalWS)));
                #endif

                if (_WeaveNormalStrength > 0.0005h)
                {
                    float3 bumpWS = TransformObjectToWorldDir(bumpOS, false);
                    // Project onto tangent plane of normalWS to keep perturbation strictly orthogonal
                    bumpWS -= normalWS * dot(bumpWS, normalWS);
                    normalWS = NormalizeNormalPerPixel(normalWS + half3(bumpWS) * _WeaveNormalStrength);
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
                surfaceData.metallic = _Metallic;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = occlusion;
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.alpha = 1.0h;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.clearCoatMask = _ClearCoatMask;
                surfaceData.clearCoatSmoothness = _ClearCoatSmoothness;

                BRDFData brdfData;
                InitializeBRDFData(surfaceData, brdfData);

                BRDFData brdfDataClearCoat = (BRDFData)0;
                if (_ClearCoatMask > 0.001h)
                {
                    InitializeBRDFDataClearCoat(_ClearCoatMask, _ClearCoatSmoothness, brdfData, brdfDataClearCoat);
                }

                half4 shadowMask = CalculateShadowMask(inputData);
                AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
                uint meshRenderingLayers = GetMeshRenderingLayer();
                Light mainLight = GetMainLight(inputData, shadowMask, aoFactor);
                MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

                // 5. Indirect Global Illumination (Skybox HDRI + Light Probes + Reflection Probes + Plush Ambient Fuzz!)
                half3 reflectVector = reflect(-inputData.viewDirectionWS, inputData.normalWS);
                half NoV = saturate(dot(inputData.normalWS, inputData.viewDirectionWS));
                half fresnelTerm = Pow4(1.0h - NoV);

                half3 indirectSpecular = GlossyEnvironmentReflection(
                    reflectVector, inputData.positionWS, brdfData.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV);
                half3 giColor = EnvironmentBRDF(brdfData, inputData.bakedGI, indirectSpecular, fresnelTerm);

                if (_ClearCoatMask > 0.001h)
                {
                    half3 coatSpec = GlossyEnvironmentReflection(
                        reflectVector, inputData.positionWS, brdfDataClearCoat.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV);
                    half3 coatColor = EnvironmentBRDFClearCoat(brdfDataClearCoat, _ClearCoatMask, coatSpec, fresnelTerm);
                    half coatFresnel = kDielectricSpec.x + kDielectricSpec.a * fresnelTerm;
                    giColor = giColor * (1.0h - coatFresnel * _ClearCoatMask) + coatColor;
                }

                // Ambient velvet peach-fuzz lift along grazing edges (keeps shaded side softly luminous!)
                half grazingAmbient = pow(saturate(1.0h - NoV), _FuzzPower);
                giColor += _FuzzColor.rgb * inputData.bakedGI * (_FuzzIntensity * 0.42h * grazingAmbient);
                giColor *= aoFactor.indirectAmbientOcclusion;

                // 6. Direct Main & Additional Lights (Full Forward+ Support)
                half3 color = giColor + surfaceData.emission;

                #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
                #endif
                {
                    color += LightingPlushDirect(brdfData, brdfDataClearCoat, mainLight, inputData.normalWS, inputData.viewDirectionWS, _ClearCoatMask);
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
                            color += LightingPlushDirect(brdfData, brdfDataClearCoat, light, inputData.normalWS, inputData.viewDirectionWS, _ClearCoatMask);
                        }
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        {
                            color += LightingPlushDirect(brdfData, brdfDataClearCoat, light, inputData.normalWS, inputData.viewDirectionWS, _ClearCoatMask);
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
        // Pass 4: DepthNormals (Clean Smooth Geometric Normals for Spotless SSAO)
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
            #pragma fragment PlushMetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            half4 PlushMetaFrag(Varyings input) : SV_Target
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
