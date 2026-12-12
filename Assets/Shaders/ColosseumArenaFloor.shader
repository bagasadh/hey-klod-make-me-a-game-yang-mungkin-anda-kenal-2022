Shader "Custom/ColosseumArenaFloor"
{
    Properties
    {
        [MainTexture] _BaseMap("Sand Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Sand Tint", Color) = (1.18, 1.12, 1.00, 1.0)
        _BumpMap("Sand Normal", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.25
        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness("Base Smoothness", Range(0.0, 1.0)) = 0.36
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 0.78
        _NoiseMap("Macro Noise", 2D) = "gray" {}
        _DetailNormalMap("FreeView Micro Normal", 2D) = "bump" {}
        _DetailNormalMapScale("FreeView Micro Normal Scale", Float) = 0.0
        _DetailAlbedoMap("Detail Tiling Dummy", 2D) = "white" {}

        [Header(Arena Biome Variation)]
        _WorldSandScale("World Sand UV Scale", Float) = 0.24
        _AshRimColor("Perimeter Ash & Grit Tint", Color) = (0.36, 0.35, 0.31, 1.0)
        _StonePatchColor("Exposed Flagstone Tint", Color) = (0.48, 0.47, 0.42, 1.0)
        _ScorchColor("Throne Soot & Scorch Tint", Color) = (0.24, 0.22, 0.20, 1.0)
        _DriedBloodColor("Ancient Battle Stain Tint", Color) = (0.28, 0.12, 0.09, 1.0)
        _GoldenDustColor("Sunlit Drift Sand Tint", Color) = (1.16, 1.02, 0.78, 1.0)
        _RippleStrength("Wind Sand Ripple Normal", Range(0.0, 1.0)) = 0.34
        _StonePatchAmount("Exposed Stone Amount", Range(0.0, 1.0)) = 0.38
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

        float4 _ColosseumWindDir;
        float _ColosseumWindStrength;

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _DetailAlbedoMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            half _DetailNormalMapScale;
            float _WorldSandScale;
            half4 _AshRimColor;
            half4 _StonePatchColor;
            half4 _ScorchColor;
            half4 _DriedBloodColor;
            half4 _GoldenDustColor;
            half _RippleStrength;
            half _StonePatchAmount;
        CBUFFER_END

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_NoiseMap);         SAMPLER(sampler_NoiseMap);
        TEXTURE2D(_DetailNormalMap);  SAMPLER(sampler_DetailNormalMap);

        float2 Rotate2D(float2 p, float c, float s)
        {
            return float2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float ValueNoise2D(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = Hash21(i);
            float b = Hash21(i + float2(1.0, 0.0));
            float c = Hash21(i + float2(0.0, 1.0));
            float d = Hash21(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float Fbm2D(float2 p)
        {
            float v = 0.0;
            float a = 0.52;
            v += ValueNoise2D(p) * a; p = Rotate2D(p * 2.03 + float2(7.1, 3.4), 0.8, 0.6); a *= 0.5;
            v += ValueNoise2D(p) * a; p = Rotate2D(p * 2.05 + float2(2.3, 9.7), 0.8, 0.6); a *= 0.5;
            v += ValueNoise2D(p) * a;
            return v;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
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
                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS.xyz, OUT.vertexSH);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 xz = IN.positionWS.xz;
                float radial = length(xz);

                // Anti-tiling dual-scale world XZ sand sampling (breaks grid repetition cleanly)
                float2 uvA = xz * _WorldSandScale;
                float2 uvB = Rotate2D(xz * (_WorldSandScale * 0.43), 0.7431, 0.6691) + float2(0.37, 0.61);
                half blendMacro = (half)Fbm2D(xz * 0.085);
                half detailNoise = (half)Fbm2D(xz * 0.32 + float2(4.2, -3.1));
                half texNoise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, xz * 0.055).r;

                half3 sandA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvA).rgb;
                half3 sandB = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb;
                half3 baseSand = lerp(sandA, sandB, smoothstep(0.28h, 0.74h, blendMacro)) * _BaseColor.rgb;

                // Subtle macro light/dark sand drift undulations across the combat pit
                half driftWarm = smoothstep(0.34h, 0.78h, blendMacro * 0.65h + texNoise * 0.35h);
                half3 albedo = lerp(baseSand * 0.84h, baseSand * _GoldenDustColor.rgb, driftWarm * 0.68h);

                // Exposed ancient weathered flagstone slabs peeking through wind-scoured sand pockets
                float stoneField = Fbm2D(xz * 0.14 + float2(11.4, -7.8));
                float2 fracturedXZ = xz * 0.38 + float2(Fbm2D(xz * 0.45), Fbm2D(xz * 0.45 + 5.7)) * 0.28;
                float slabGridX = abs(frac(fracturedXZ.x) - 0.5);
                float slabGridZ = abs(frac(fracturedXZ.y) - 0.5);
                float mortarGap = smoothstep(0.455, 0.496, max(slabGridX, slabGridZ));
                float stoneThresh = lerp(0.76, 0.54, saturate(_StonePatchAmount));
                half stoneMask = (half)smoothstep(stoneThresh, stoneThresh + 0.14, stoneField + detailNoise * 0.14);
                // Keep outer arena ring slightly rockier than center pit
                stoneMask = saturate(stoneMask * (0.68h + 0.52h * (half)smoothstep(10.0, 23.0, radial)));
                half3 stoneCol = lerp(_StonePatchColor.rgb * (0.76h + 0.26h * detailNoise), _StonePatchColor.rgb * 0.38h, (half)mortarGap * 0.78h);
                // Soft dark bevel where sand piles against exposed stone edges
                half sandEdgeAO = smoothstep(0.05h, 0.38h, stoneMask) * (1.0h - smoothstep(0.42h, 0.85h, stoneMask));
                albedo = lerp(albedo, stoneCol, stoneMask * 0.70h);
                albedo *= (1.0h - sandEdgeAO * 0.15h);

                // Perimeter charcoal ash & mossy grit creeping from Colosseum outer walls (R = 16m..28m)
                half rimMask = (half)smoothstep(14.5, 25.5, radial + (blendMacro - 0.5) * 6.5);
                albedo = lerp(albedo, albedo * 0.52h + _AshRimColor.rgb * 0.42h, rimMask * 0.72h);

                // Northern Shattered Throne soot & scorched ash apron (z > 9m, |x| < 11m)
                half throneZ = (half)smoothstep(7.5, 19.0, xz.y + (detailNoise - 0.5) * 4.0);
                half throneX = 1.0h - (half)smoothstep(5.5, 13.5, abs(xz.x));
                half scorchMask = throneZ * throneX * (0.55h + 0.45h * texNoise);
                albedo = lerp(albedo, albedo * 0.44h + _ScorchColor.rgb * 0.35h, scorchMask * 0.74h);

                // Subtle ancient battle-churned & dried blood-soaked sand patches in the central pit
                float battleField = Fbm2D(xz * 0.21 + float2(-6.3, 8.9));
                half pitMask = 1.0h - (half)smoothstep(11.0, 20.5, radial);
                half stainMask = (half)smoothstep(0.64, 0.82, battleField) * pitMask * (1.0h - stoneMask * 0.75h);
                albedo = lerp(albedo, _DriedBloodColor.rgb * (0.75h + 0.40h * detailNoise), stainMask * 0.46h);

                // Subtle golden wind-dust warmth spilling in from Southern Fog Gate threshold (z < -16m)
                half gateSpill = (half)smoothstep(-14.0, -24.5, xz.y) * (1.0h - (half)smoothstep(3.5, 10.0, abs(xz.x)));
                albedo = lerp(albedo, albedo * half3(1.12h, 1.04h, 0.86h), gateSpill * 0.42h);

                // Smoothness & occlusion variation (dry powdery sand vs dusty matte ancient flagstone slabs)
                half4 msSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uvA);
                half metallic = saturate(msSample.r * _Metallic);
                half smoothness = saturate(msSample.a * _Smoothness * 0.62h);
                smoothness = lerp(smoothness, 0.16h, stoneMask * (1.0h - (half)mortarGap * 0.6h));
                smoothness = lerp(smoothness, 0.10h, rimMask * 0.6h + scorchMask * 0.5h);

                half occA = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvA).g;
                half occB = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvB).g;
                half occlusion = lerp(1.0h, lerp(occA, occB, 0.45h), _OcclusionStrength);
                occlusion *= (1.0h - (half)mortarGap * stoneMask * 0.35h);

                // World-space dual normal + analytic wind-swept sand dune ripples!
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvA), _BumpScale);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvB), _BumpScale * 0.65h);
                half3 normalTS = normalize(half3(nA.xy + nB.xy * 0.55h, nA.z));

                if (_DetailNormalMapScale > 0.01h)
                {
                    half3 detN = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, xz * 1.45), _DetailNormalMapScale);
                    normalTS = normalize(half3(normalTS.xy + detN.xy * 0.5h, normalTS.z));
                }

                // Wind-blown sand ripples aligned across the open sand (suppressed on stone slabs & deep soot)
                float2 wDir = length(_ColosseumWindDir.xz) > 0.01 ? normalize(_ColosseumWindDir.xz) : float2(0.86, -0.51);
                float2 wPerp = float2(-wDir.y, wDir.x);
                float rippleCoord = dot(xz, wDir) * 3.8 + Fbm2D(xz * 0.55) * 3.6 + sin(dot(xz, wPerp) * 0.65) * 1.1;
                float rippleSlope = cos(rippleCoord);
                half rippleZone = (1.0h - stoneMask * 0.92h) * (1.0h - rimMask * 0.45h) * (0.45h + 0.55h * driftWarm);
                float2 rippleTilt = wDir * (rippleSlope * (float)_RippleStrength * (float)rippleZone * 0.36);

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
                // Tilt world normal along wind ripple crest + slight mortar indent on stone cracks
                normalWS = normalize(normalWS + half3((half)rippleTilt.x, 0.0h, (half)rippleTilt.y));

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.bakedGI = SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(IN.staticLightmapUV);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                if (any(isnan(color.rgb)) || any(isinf(color.rgb)))
                    color.rgb = half3(0.0h, 0.0h, 0.0h);
                return half4(clamp(color.rgb, 0.0h, 6.0h), 1.0h);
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}

