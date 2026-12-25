Shader "Seamkeep/SoftCurtainWind"
{
    Properties
    {
        [MainTexture] _BaseMap ("Linen Ombre Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.12

        [Header(Woven Linen Micro Detail)]
        [Toggle(_DETAIL_NORMAL)] _UseDetailNormal ("Use Linen Micro-Detail Normal", Float) = 1.0
        _DetailNormalMap ("Detail Normal Map", 2D) = "bump" {}
        _DetailTiling ("Detail Tiling", Range(1.0, 64.0)) = 24.0
        _DetailNormalScale ("Detail Normal Scale", Range(0.0, 2.0)) = 0.65

        [Header(Warm Backlit Linen Translucency)]
        _TranslucencyTint ("Translucency Tint", Color) = (1.0, 0.84, 0.56, 1.0)
        _TranslucencyStrength ("Translucency Strength", Range(0.0, 2.0)) = 0.92

        [Header(World Y Pinned Flowing Breeze)]
        _PinTopY ("Top Rod World Y", Float) = 27.68
        _PinBottomY ("Bottom Hem World Y", Float) = 10.32
        _WindAmplitude ("Wind Amplitude", Range(0.0, 1.5)) = 0.45
        _WindSpeed ("Wind Speed", Range(0.0, 3.0)) = 1.15
        _WindDirX ("Wind Dir X", Float) = 1.0
        _WindDirZ ("Wind Dir Z", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TranslucencyTint;
            half _Smoothness;
            half _TranslucencyStrength;
            float _DetailTiling;
            half _DetailNormalScale;
            float _PinTopY;
            float _PinBottomY;
            float _WindAmplitude;
            float _WindSpeed;
            float _WindDirX;
            float _WindDirZ;
        CBUFFER_END

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailNormalMap); SAMPLER(sampler_DetailNormalMap);

        // World-Y pinned flowing breeze: strictly 0.0 at the top Curtain_Rod (_PinTopY)
        // ramping smoothly to 1.0 (_WindAmplitude = 0.45 UU) at the free bottom hem (_PinBottomY).
        float3 CurtainWindOffsetWS(float3 posWS)
        {
            float span = max(0.25, _PinTopY - _PinBottomY);
            float pin = saturate((_PinTopY - posWS.y) / span);
            pin = pin * pin * (3.0 - 2.0 * pin);
            pin = pow(pin, 1.15);

            float t = _Time.y * _WindSpeed;
            // Flowing vertical + horizontal wave across curtain folds
            float primaryWave = sin(t * 1.15 + posWS.z * 0.42 - posWS.y * 0.18) * 0.58
                              + sin(t * 2.05 + posWS.z * 0.85 + posWS.y * 0.32) * 0.24
                              + 0.22 * sin(t * 0.55);
            float lateralRipple = sin(t * 1.45 + posWS.y * 0.36 + posWS.z * 0.62) * 0.26;

            float2 dir2 = float2(_WindDirX, _WindDirZ);
            dir2 = dot(dir2, dir2) > 1e-5 ? normalize(dir2) : float2(1.0, 0.0);
            float2 side2 = float2(-dir2.y, dir2.x);

            float3 disp = float3(dir2.x, 0.0, dir2.y) * (primaryWave * _WindAmplitude * pin)
                        + float3(side2.x, 0.0, side2.y) * (lateralRipple * _WindAmplitude * pin);
            return disp;
        }
        ENDHLSL

        // =====================================================================
        // Pass 1: UniversalForward
        // ZERO Baked Lightmap (SAMPLE_GI) & ZERO Realtime Shadow-Map sampling!
        // Uses smooth SampleSH ambient + smooth wrap-lit backlit sunlight only
        // so jagged diagonal stair-step stripes are 100% mathematically impossible.
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CurtainVert
            #pragma fragment CurtainFrag

            #pragma shader_feature_local_fragment _DETAIL_NORMAL
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half3 SampleCurtainDetailNormalWS(float3 posWS, half3 geomN)
            {
                float3 triW = pow(max(abs(geomN), 1e-4), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 1e-4);
                float scale = _DetailTiling * 0.08;
                float2 uvX = posWS.zy * scale;
                float2 uvY = posWS.xz * scale;
                float2 uvZ = posWS.xy * scale;

                half3 accum = half3(0, 0, 0);
                if (triW.x > 0.02)
                {
                    half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvX), _DetailNormalScale);
                    accum += half3(geomN.x, tn.y + geomN.y, tn.x + geomN.z) * half(triW.x);
                }
                if (triW.y > 0.02)
                {
                    half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvY), _DetailNormalScale);
                    accum += half3(tn.x + geomN.x, geomN.y, tn.y + geomN.z) * half(triW.y);
                }
                if (triW.z > 0.02)
                {
                    half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvZ), _DetailNormalScale);
                    accum += half3(tn.x + geomN.x, tn.y + geomN.y, geomN.z) * half(triW.z);
                }
                return NormalizeNormalPerPixel(accum);
            }

            Varyings CurtainVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS += CurtainWindOffsetWS(posWS);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 CurtainFrag(Varyings input, FRONT_FACE_TYPE isFront : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 n = NormalizeNormalPerPixel(input.normalWS);
                n = IS_FRONT_VFACE(isFront, n, -n);

                #if defined(_DETAIL_NORMAL)
                    n = SampleCurtainDetailNormalWS(input.positionWS, n);
                #endif

                half3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // Pure smooth wrap-lit directional sunlight + smooth SampleSH ambient (ZERO shadow-map / lightmap sampling!)
                // Calibrated for 4.45 directional sun intensity so the rich blue-ombre gradient never washes out to flat cream!
                Light mainLight = GetMainLight();
                half ndotl = dot(n, mainLight.direction);
                half wrapDiffuse = saturate((ndotl + 0.45h) / 1.45h);
                half backDiffuse = saturate((-ndotl + 0.38h) / 1.38h);

                half3 ambientGI = SampleSH(n);
                half3 directLit = albedo * mainLight.color * (wrapDiffuse * 0.32h + backDiffuse * 0.14h);
                half3 litColor = albedo * ambientGI * 0.85h + directLit;

                // Warm honey-gold backlit linen translucency glowing softly through folds
                half trans = pow(saturate(dot(viewDir, -mainLight.direction)), 2.2h);
                half3 glow = albedo * _TranslucencyTint.rgb * mainLight.color * ((trans * 0.24h + backDiffuse * 0.12h) * _TranslucencyStrength);
                litColor += glow;

                half fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                litColor = MixFog(litColor, fogCoord);
                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 2: DepthOnly (No ShadowCaster — thin backlit linen never self-shadows!)
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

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
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS += CurtainWindOffsetWS(posWS);
                output.positionCS = TransformWorldToHClip(posWS);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // =====================================================================
        // Pass 3: DepthNormals
        // =====================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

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
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS += CurtainWindOffsetWS(posWS);
                output.positionCS = TransformWorldToHClip(posWS);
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
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
