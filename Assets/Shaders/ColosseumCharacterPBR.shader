Shader "Custom/ColosseumCharacterPBR"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0
        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic("Metallic Multiplier", Range(0.0, 1.0)) = 0.0
        _Smoothness("Smoothness Multiplier", Range(0.0, 1.0)) = 0.5
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,0)

        [Header(Macro AntiTiling and Noise)]
        _NoiseMap("Dissolve / Wear / Macro Noise", 2D) = "gray" {}
        _MacroScale("Macro World UV Scale", Float) = 0.065
        _MacroStrength("Macro Variation Strength", Range(0.0, 0.5)) = 0.0

        [Header(Dynamic Battle Wear)]
        _WearAmount("Battle Wear Amount", Range(0.0, 1.0)) = 0.0
        _WearDirtColor("Sand Dirt Tint", Color) = (0.46, 0.37, 0.26, 1)
        _WearBloodColor("Crimson Blood Tint", Color) = (0.28, 0.03, 0.04, 1)

        [Header(Ash and Ember Dissolve)]
        _DissolveAmount("Dissolve Amount", Range(0.0, 1.05)) = 0.0
        _DissolveEdgeWidth("Dissolve Ember Width", Range(0.01, 0.2)) = 0.075
        [HDR] _DissolveEdgeColor("Dissolve Ember Color", Color) = (4.5, 1.35, 0.25, 1)

        [Header(Camera Obstruction Dither)]
        _ObstructionFade("Obstruction Fade", Range(0.0, 0.92)) = 0.0
        _HitFlash("Hit Flash Intensity", Range(0.0, 1.0)) = 0.0
        [HDR] _HitFlashColor("Hit Flash Color", Color) = (4.4, 2.8, 1.15, 1.0)
        [Header(Silhouette Rim Light)]
        [HDR] _RimColor("Silhouette Rim Color", Color) = (1.15, 0.92, 0.48, 1.0)
        _RimStrength("Silhouette Rim Strength", Range(0.0, 1.5)) = 0.0
        _RimPower("Silhouette Rim Power", Range(1.2, 5.0)) = 2.85
        _RimFloor("Silhouette Rim Ambient Floor", Range(0.0, 1.0)) = 0.32
        [Header(Dark Steel and Shadow Calibration)]
        _SteelNeutralize("Steel GI and Tint Neutralize", Range(0.0, 1.0)) = 0.0
        _SteelTint("Steel Cool Tint", Color) = (0.86, 0.91, 1.02, 1.0)
        _SteelEnvCube("Steel Neutral Env Cubemap", Cube) = "" {}
        _SteelEnvBlend("Steel Env Reflection Blend", Range(0.0, 1.0)) = 0.0
        _BackFillColor("Shadow Backfill Color", Color) = (0.56, 0.54, 0.60, 1.0)
        _BackFillStrength("Shadow Backfill Strength", Range(0.0, 1.0)) = 0.0
        [Header(Crimson Elixir Body Wash)]
        _CrimsonWash("Crimson Wash Intensity", Range(0.0, 1.0)) = 0.0
        _CrimsonWashFront("Crimson Wash Wave Front", Range(-0.25, 1.25)) = 1.2
        _CrimsonWashBaseY("Crimson Wash Foot Base Y", Float) = 0.0
        [HDR] _CrimsonWashColor("Crimson Wash Color", Color) = (1.35, 0.04, 0.06, 1.0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2.0
        _AlphaClip("Enable Alpha Cutout", Float) = 0.0
        _AlphaCutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            half4 _EmissionColor;
            float _MacroScale;
            half _MacroStrength;
            half _WearAmount;
            half4 _WearDirtColor;
            half4 _WearBloodColor;
            half _DissolveAmount;
            half _DissolveEdgeWidth;
            half4 _DissolveEdgeColor;
            half _ObstructionFade;
            half _HitFlash;
            half4 _HitFlashColor;
            half4 _RimColor;
            half _RimStrength;
            half _RimPower;
            half _RimFloor;
            half _SteelNeutralize;
            half4 _SteelTint;
            half _SteelEnvBlend;
            half4 _BackFillColor;
            half _BackFillStrength;
            half _CrimsonWash;
            half _CrimsonWashFront;
            float _CrimsonWashBaseY;
            half4 _CrimsonWashColor;
            half _Cull;
            half _AlphaClip;
            half _AlphaCutoff;
        CBUFFER_END

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_NoiseMap);         SAMPLER(sampler_NoiseMap);
        TEXTURECUBE(_SteelEnvCube);   SAMPLER(sampler_SteelEnvCube);

        float Bayer4x4(float2 screenPixel)
        {
            int2 p = int2(fmod(abs(screenPixel), 4.0));
            int idx = p.y * 4 + p.x;
            const float m[16] = {
                 0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                 3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
            };
            return m[idx];
        }

        void ApplyDissolveAndDitherClip(float2 uv, float4 posCS, out half emberFactor)
        {
            emberFactor = 0.0h;
            if (_ObstructionFade > 0.005h)
            {
                float threshold = Bayer4x4(posCS.xy);
                clip((1.0 - _ObstructionFade) - threshold);
            }
            if (_DissolveAmount > 0.001h)
            {
                half n = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv * 2.6).r;
                half diff = n - _DissolveAmount;
                clip(diff);
                emberFactor = saturate(1.0h - diff / max(0.01h, _DissolveEdgeWidth));
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS       : POSITION;
                float3 normalOS         : NORMAL;
                float4 tangentOS        : TANGENT;
                float2 uv               : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                half   fogFactor   : TEXCOORD4;
                float3 positionOS  : TEXCOORD5;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.positionOS = IN.positionOS.xyz;
                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS.xyz, OUT.vertexSH);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half emberEdge;
                ApplyDissolveAndDitherClip(IN.uv, IN.positionCS, emberEdge);

                half4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_AlphaClip > 0.5h)
                    clip(albedoSample.a - _AlphaCutoff);
                half3 albedo = albedoSample.rgb * _BaseColor.rgb;

                // Anti-tiling world-space macro variation for wide Colosseum sand & stone surfaces
                if (_MacroStrength > 0.001h)
                {
                    half2 macroUV = IN.positionWS.xz * _MacroScale;
                    half macroN = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, macroUV).r;
                    half macroMul = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength * 0.75h, macroN);
                    albedo *= macroMul;
                }

                half4 msSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(msSample.r * _Metallic);
                half smoothness = min(saturate(msSample.a * _Smoothness), 0.90h);

                // Dynamic combat sand & dark-blood battle wear
                if (_WearAmount > 0.005h)
                {
                    half4 wn = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, IN.uv * 3.4);
                    half lowerBias = saturate(1.25h - IN.positionWS.y * 0.45h);
                    half dirtMask = saturate((wn.r * 0.8h + lowerBias * 0.55h) * _WearAmount * 1.35h - 0.25h);
                    half bloodMask = saturate((wn.g * 1.15h) * _WearAmount * 1.45h - 0.48h);
                    albedo = lerp(albedo, _WearDirtColor.rgb, dirtMask * 0.65h);
                    albedo = lerp(albedo, _WearBloodColor.rgb, bloodMask * 0.78h);
                    smoothness = lerp(smoothness, 0.16h, dirtMask * 0.7h);
                    smoothness = lerp(smoothness, 0.58h, bloodMask * 0.5h);
                }

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 nWS = SafeNormalize(IN.normalWS.xyz);
                float3 tWS = IN.tangentWS.xyz;
                half3 normalWS;
                if (dot(tWS, tWS) > 1e-5)
                {
                    float3 normT = SafeNormalize(tWS);
                    float3 bitangent = IN.tangentWS.w * cross(nWS, normT);
                    normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(normT, SafeNormalize(bitangent), nWS)));
                }
                else
                {
                    normalWS = (half3)nWS;
                }
                if (_Cull < 0.5h && dot(normalWS, GetWorldSpaceNormalizeViewDir(IN.positionWS)) < 0.0h)
                    normalWS = -normalWS;

                half occSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half occlusion = lerp(1.0h, occSample, _OcclusionStrength);

                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb;
                if (_CrimsonWash > 0.005h)
                {
                    half relH = saturate((half)((IN.positionWS.y - _CrimsonWashBaseY) / 1.88));
                    float2 dripUv = float2(IN.uv.x * 5.0, IN.uv.y * 1.45 - (float)_CrimsonWashFront * 0.72);
                    half streak = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, dripUv).r;
                    half frontShift = _CrimsonWashFront + (streak - 0.5h) * 0.16h;
                    half drenched = smoothstep(frontShift - 0.12h, frontShift + 0.10h, relH);
                    half waveCrest = exp(-abs(relH - frontShift) * 10.0h);
                    half wet = drenched * _CrimsonWash;
                    albedo = lerp(albedo, half3(0.36h, 0.010h, 0.014h), wet * (0.68h + streak * 0.22h));
                    smoothness = lerp(smoothness, 0.95h, wet * 0.90h);
                    emission += _CrimsonWashColor.rgb * ((waveCrest * 0.30h + drenched * (0.08h + streak * 0.08h)) * _CrimsonWash);
                }
                if (_HitFlash > 0.002h)
                {
                    albedo *= (1.0h + _HitFlash * 0.45h);
                    half3 vDir = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                    half hitRim = pow(1.0h - saturate(dot(normalWS, vDir)), 3.2h);
                    emission += _HitFlashColor.rgb * (_HitFlash * 0.55h * hitRim);
                }
                if (emberEdge > 0.001h)
                {
                    albedo = lerp(albedo, half3(0.06h, 0.05h, 0.05h), saturate(emberEdge * 1.6h));
                    emission += _DissolveEdgeColor.rgb * (emberEdge * emberEdge);
                }

                // Q8#2: Silhouette rim so Boss & Knight pop cleanly against golden mist, sky, and dark colosseum shadows
                half metalMaskPre = saturate((metallic - 0.25h) / 0.55h);
                half redClothMask = (1.0h - metalMaskPre) * saturate((albedo.r - max(albedo.g, albedo.b)) * 5.0h);
                if (_RimStrength > 0.005h)
                {
                    half3 vDirRim = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                    Light mainL = GetMainLight();
                    half rimFresnel = pow(1.0h - saturate(dot(normalWS, vDirRim)), max(1.0h, _RimPower));
                    half backBias = saturate(_RimFloor + saturate(dot(normalWS, (half3)mainL.direction)) * (1.0h - _RimFloor));
                    // Keep crimson cape rim deep blood-maroon instead of washing it cool silver-grey!
                    half3 effectiveRimCol = lerp(_RimColor.rgb, half3(0.95h, 0.14h, 0.12h), redClothMask * 0.82h);
                    emission += effectiveRimCol * (rimFresnel * backBias * _RimStrength);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.bakedGI = SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, normalWS);
                if (_SteelNeutralize > 0.001h)
                {
                    half giLuma = dot(inputData.bakedGI, half3(0.2126h, 0.7152h, 0.0722h));
                    half3 neutralGI = max(half3(0.11h, 0.12h, 0.14h), half3(giLuma, giLuma, giLuma) * _SteelTint.rgb);
                    inputData.bakedGI = lerp(inputData.bakedGI, neutralGI, _SteelNeutralize);
                }
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(IN.staticLightmapUV);

                bool useSteelCalib = (_SteelNeutralize > 0.001h || _SteelEnvBlend > 0.001h || _BackFillStrength > 0.001h);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.emission = useSteelCalib ? half3(0.0h, 0.0h, 0.0h) : emission;
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                if (useSteelCalib)
                {
                    half3 litRgb = color.rgb;
                    half metalMask = metalMaskPre;
                    if (_SteelNeutralize > 0.001h)
                    {
                        half litLuma = dot(litRgb, half3(0.2126h, 0.7152h, 0.0722h));
                        half3 coolSteel = litLuma * _SteelTint.rgb;
                        litRgb = lerp(litRgb, coolSteel, metalMask * _SteelNeutralize * 0.74h);
                    }
                    if (_SteelEnvBlend > 0.001h)
                    {
                        half3 reflDir = reflect(-inputData.viewDirectionWS, normalWS);
                        half perceptualRoughness = 1.0h - smoothness;
                        half mip = perceptualRoughness * (1.7h - 0.7h * perceptualRoughness) * 6.0h;
                        half3 envCol = SAMPLE_TEXTURECUBE_LOD(_SteelEnvCube, sampler_SteelEnvCube, reflDir, mip).rgb;
                        half fresnelTerm = pow(1.0h - saturate(dot(normalWS, inputData.viewDirectionWS)), 4.0h);
                        half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                        half3 specWeight = lerp(f0, half3(1.0h, 1.0h, 1.0h), fresnelTerm * smoothness) * occlusion;
                        // Apply cool-steel env strictly to metallic plates (never wash cool grey onto blood-maroon velvet cape!)
                        litRgb = lerp(litRgb, litRgb * (1.0h - 0.52h * metalMask) + envCol * specWeight * 1.22h, _SteelEnvBlend * metalMask);
                    }
                    if (_BackFillStrength > 0.001h)
                    {
                        Light mainLFill = GetMainLight();
                        half ndl = saturate(dot(normalWS, (half3)mainLFill.direction));
                        half shadowSide = saturate(1.0h - ndl * 0.85h);
                        half hemi = saturate(normalWS.y * 0.35h + 0.65h);
                        half3 fillBounce = albedo * _BackFillColor.rgb * (_BackFillStrength * shadowSide * hemi * occlusion);
                        // Counteract arena teal SplitToning.shadows strictly on crimson velvet cape/tabard so it reads unmistakable rich blood-maroon!
                        half wrapV = pow(saturate(dot(normalWS, inputData.viewDirectionWS)), 0.65h);
                        fillBounce += albedo * redClothMask * half3(4.20h, 0.38h, 0.34h) * (_BackFillStrength * (0.48h + 0.52h * wrapV) * shadowSide * hemi * occlusion);
                        litRgb += fillBounce;
                    }
                    color.rgb = litRgb + emission;
                }
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                if (any(isnan(color.rgb)) || any(isinf(color.rgb)))
                    color.rgb = half3(0.0h, 0.0h, 0.0h);
                color.rgb = clamp(color.rgb, 0.0h, 8.0h);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttr IN)
            {
                ShadowVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_AlphaClip > 0.5h)
                {
                    half baseA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                    clip(baseA - _AlphaCutoff);
                }
                if (_DissolveAmount > 0.001h)
                {
                    half n = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, IN.uv * 2.6).r;
                    clip(n - _DissolveAmount);
                }
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttr
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttr IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_AlphaClip > 0.5h)
                {
                    half baseA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                    clip(baseA - _AlphaCutoff);
                }
                half emberEdge;
                ApplyDissolveAndDitherClip(IN.uv, IN.positionCS, emberEdge);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing

            struct DNAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DNVaryings DNVert(DNAttr IN)
            {
                DNVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 DNFrag(DNVaryings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_AlphaClip > 0.5h)
                {
                    half baseA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                    clip(baseA - _AlphaCutoff);
                }
                half emberEdge;
                ApplyDissolveAndDitherClip(IN.uv, IN.positionCS, emberEdge);
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            Varyings MetaVert(Attributes input)
            {
                return UniversalVertexMeta(input);
            }

            half4 MetaFrag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half4 msSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                half metallic = saturate(msSample.r * _Metallic);
                half smoothness = min(saturate(msSample.a * _Smoothness), 0.90h);
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;

                BRDFData brdfData;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, 1.0h, brdfData);

                MetaInput metaInput;
                metaInput.Albedo = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5h;
                metaInput.Emission = emission;
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }
}

