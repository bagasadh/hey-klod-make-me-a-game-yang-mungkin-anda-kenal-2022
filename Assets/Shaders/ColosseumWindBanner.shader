Shader "Custom/ColosseumWindBanner"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (0.72, 0.14, 0.13, 1.0)
        _SwayAmplitude("Wind Sway Amplitude", Float) = 0.24
        _SwayFreq("Wind Sway Frequency", Float) = 2.6
        _GoldTrimColor("Tarnished Gold Embroidery", Color) = (0.68, 0.54, 0.24, 1.0)
        _SootColor("Ash & Scorch Weathering", Color) = (0.14, 0.12, 0.10, 1.0)
        _WearStrength("Per-Banner Aging & Tear", Range(0.0, 1.0)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

        float _ColosseumWindStrength;
        float4 _ColosseumWindDir;

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _SwayAmplitude;
            float _SwayFreq;
            half4 _GoldTrimColor;
            half4 _SootColor;
            half _WearStrength;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        float BannerHash(float2 p)
        {
            p = frac(p * float2(127.1, 311.7));
            p += dot(p, p + 34.5);
            return frac(p.x * p.y);
        }

        float BannerNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = BannerHash(i);
            float b = BannerHash(i + float2(1.0, 0.0));
            float c = BannerHash(i + float2(0.0, 1.0));
            float d = BannerHash(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float BannerFbm(float2 p)
        {
            float s = BannerNoise(p) * 0.58;
            s += BannerNoise(p * 2.13 + float2(5.2, 1.7)) * 0.28;
            s += BannerNoise(p * 4.31 + float2(1.9, 8.3)) * 0.14;
            return s;
        }

        float3 ApplyBannerWind(float3 posWS, float2 rawUV)
        {
            float wind = saturate(_ColosseumWindStrength);
            float3 windDir = length(_ColosseumWindDir.xyz) > 0.01 ? normalize(_ColosseumWindDir.xyz) : float3(0.86, 0.0, -0.51);

            float phase = posWS.x * 0.85 + posWS.z * 0.72 + posWS.y * 1.45;
            float freq = _SwayFreq * (1.0 + wind * 1.35);
            float wave = sin(_Time.y * freq + phase) * 0.65 + cos(_Time.y * freq * 1.7 + phase * 1.4) * 0.35;
            float amp = _SwayAmplitude * (0.18 + wind * 1.45);

            // Normalized-UV banners (Blender V2 props) pin firmly at top v=1 and whip smoothly downward
            bool isLocalUV = (rawUV.x >= -0.02 && rawUV.x <= 1.02 && rawUV.y >= -0.02 && rawUV.y <= 1.02);
            float verticalWeight = isLocalUV
                ? saturate((1.0 - rawUV.y) * 1.15)
                : saturate(abs(frac(posWS.y * 0.18) - 0.5) * 1.6);

            posWS += windDir * (wave * amp * verticalWeight);
            posWS.y += sin(_Time.y * freq * 1.3 + phase) * (amp * 0.16 * verticalWeight);
            return posWS;
        }

        void EvaluateBannerClip(float3 posWS, float2 rawUV)
        {
            if (_WearStrength < 0.05h) return;

            // Smooth world-space seed varies naturally from banner to banner without splitting a single cloth
            float bannerSeed = sin(posWS.x * 0.17 + posWS.z * 0.13) * 0.5 + cos(posWS.x * 0.11 - posWS.z * 0.19) * 0.5;
            bool isLocalUV = (rawUV.x >= -0.02 && rawUV.x <= 1.02 && rawUV.y >= -0.02 && rawUV.y <= 1.02);

            if (isLocalUV)
            {
                // Tailored jagged ragged lower hem + occasional battle arrow/burn slits per banner
                float frayedEdge = 0.05 + 0.16 * BannerFbm(float2(rawUV.x * 7.5 + bannerSeed * 4.0, bannerSeed * 3.1));
                float slit = smoothstep(0.68, 0.84, BannerNoise(float2(rawUV.x * 11.0 + bannerSeed * 5.0, 2.3))) * 0.14;
                float hemCut = (frayedEdge + slit) * (float)_WearStrength;
                clip(rawUV.y - hemCut);

                // Small tattered burn holes strictly in lower 45%
                if (rawUV.y < 0.48)
                {
                    float holeN = BannerFbm(float2(rawUV.x * 9.0 + bannerSeed * 3.0, rawUV.y * 7.0));
                    float holeThresh = 0.18 + (0.48 - rawUV.y) * 0.24 * (float)_WearStrength;
                    clip(holeN - holeThresh);
                }
            }
            else
            {
                // World-UV wall banners (DemonArena_PropsAndVeg): subtle aged edge tatter & small ember burn-holes
                float2 clothP = float2(posWS.x + posWS.z, posWS.y);
                float frayBand = smoothstep(0.28, 0.85, sin(posWS.y * 0.72 + bannerSeed * 2.4) * 0.5 + 0.5);
                float burnHole = BannerFbm(clothP * 1.45 + float2(bannerSeed * 3.7, -bannerSeed * 2.1));
                // Keep tears subtle and believable (only sporadic weathered holes, never shredding entire banners)
                float threshold = lerp(0.16, 0.255, frayBand) * (float)_WearStrength;
                clip(burnHole - threshold);
            }
        }
        ENDHLSL

        Pass
        {
            Name "WindBannerForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float2 rawUV       : TEXCOORD1;
                float3 positionWS  : TEXCOORD2;
                half3  normalWS    : TEXCOORD3;
                half   fogFactor   : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyBannerWind(posWS, IN.uv);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.rawUV = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                EvaluateBannerClip(IN.positionWS, IN.rawUV);

                float3 posWS = IN.positionWS;
                bool isLocalUV = (IN.rawUV.x >= -0.02 && IN.rawUV.x <= 1.02 && IN.rawUV.y >= -0.02 && IN.rawUV.y <= 1.02);

                // Smooth per-location historical banner age/dye shift around the Colosseum
                float locWaveA = sin(posWS.x * 0.16 + posWS.z * 0.12) * 0.5 + 0.5;
                float locWaveB = cos(posWS.x * 0.11 - posWS.z * 0.19) * 0.5 + 0.5;

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 baseDye = _BaseColor.rgb;

                // Detect crimson vs pale parchment banner so each palette ages authentically
                half isCrimson = saturate((baseDye.r - max(baseDye.g, baseDye.b)) * 4.0h);
                half3 agedCrimsonA = half3(0.42h, 0.065h, 0.055h); // Deep dried oxblood burgundy
                half3 agedCrimsonB = half3(0.60h, 0.17h, 0.11h);   // Sun-faded burnt sienna crimson
                half3 agedPaleA    = half3(0.68h, 0.62h, 0.50h);   // Aged ash parchment
                half3 agedPaleB    = half3(0.82h, 0.77h, 0.66h);   // Sun-bleached linen
                half3 variedDye = lerp(
                    lerp(agedPaleA, agedPaleB, (half)locWaveA),
                    lerp(agedCrimsonA, agedCrimsonB, (half)locWaveA),
                    isCrimson);
                baseDye = lerp(baseDye, variedDye, 0.68h);

                // Woven linen micro-grain + subtle gothic damask brocade patterning
                float2 weaveCoord = isLocalUV ? IN.rawUV * float2(42.0, 96.0) : float2((posWS.x + posWS.z) * 14.0, posWS.y * 14.0);
                half weave = (half)(0.92 + 0.08 * sin(weaveCoord.x) * sin(weaveCoord.y));

                float2 brocadeUV = isLocalUV ? IN.rawUV * float2(3.0, 7.0) : float2((posWS.x + posWS.z) * 0.85, posWS.y * 0.85);
                float2 dm = abs(frac(brocadeUV) - 0.5);
                half diamond = (half)smoothstep(0.06, 0.0, abs((dm.x + dm.y) - 0.34));
                half brocadeFill = (half)smoothstep(0.36, 0.24, dm.x + dm.y) * 0.16h;

                // Tarnished gold heraldic border trim + central gothic stripe/sigil
                half goldMask = 0.0h;
                if (isLocalUV)
                {
                    float edgeDist = min(IN.rawUV.x, 1.0 - IN.rawUV.x);
                    half sideTrim = (half)(smoothstep(0.095, 0.082, edgeDist) * smoothstep(0.032, 0.045, edgeDist));
                    half innerPin = (half)(smoothstep(0.135, 0.125, edgeDist) * smoothstep(0.108, 0.118, edgeDist)) * 0.65h;
                    // Gothic spear-diamond crest centered near upper-mid banner (y = 0.62)
                    float2 cp = (IN.rawUV - float2(0.5, 0.62)) * float2(3.2, 1.45);
                    float cDist = abs(cp.x) + abs(cp.y);
                    half crest = (half)(smoothstep(0.44, 0.38, cDist) * smoothstep(0.24, 0.30, cDist));
                    half spine = (half)(smoothstep(0.032, 0.014, abs(IN.rawUV.x - 0.5)) * smoothstep(0.26, 0.35, IN.rawUV.y) * smoothstep(0.90, 0.80, IN.rawUV.y)) * 0.72h;
                    goldMask = saturate(sideTrim + innerPin + crest + spine);
                }
                else
                {
                    // World-UV wall tapestries: project along each banner's own horizontal tangent so stripes stay vertical at every arena angle!
                    float3 flatNorm = normalize(float3(IN.normalWS.x, 0.0, IN.normalWS.z) + float3(1e-4, 0.0, 0.0));
                    float3 bannerHoriz = float3(-flatNorm.z, 0.0, flatNorm.x);
                    float uAlongCloth = dot(posWS, bannerHoriz);
                    float hStripe = abs(frac(uAlongCloth * 0.72 + locWaveB * 0.18) - 0.5);
                    half fineTrim = (half)(smoothstep(0.022, 0.008, abs(hStripe - 0.36))) * 0.68h;
                    float2 damUV = float2(uAlongCloth * 0.95, posWS.y * 0.95);
                    float2 damM = abs(frac(damUV) - 0.5);
                    half fineDamask = (half)smoothstep(0.032, 0.0, abs((damM.x + damM.y) - 0.34)) * 0.44h;
                    goldMask = saturate(fineTrim + fineDamask);
                }

                // Weathering: vertical ash/rain streaks + scorched lower hem soot + grime variation
                float2 grimeP = isLocalUV ? IN.rawUV * float2(5.5, 3.2) : float2((posWS.x + posWS.z) * 0.65, posWS.y * 0.42);
                half grime = (half)BannerFbm(grimeP + float2(locWaveA * 3.0, locWaveB * 2.0));
                half sootGrad = isLocalUV
                    ? smoothstep(0.45h, 0.04h, (half)IN.rawUV.y)
                    : smoothstep(0.68h, 0.12h, (half)frac(posWS.y * 0.22 + locWaveB * 0.45));
                half weatherMask = saturate((sootGrad * 0.58h + (grime - 0.42h) * 0.70h) * _WearStrength);

                // Tarnish the gold embroidery where ash/soot covers it
                goldMask *= (1.0h - weatherMask * 0.58h);

                half3 albedo = tex.rgb * baseDye * weave;
                albedo *= (1.0h - brocadeFill * 0.45h);
                albedo = lerp(albedo, _GoldTrimColor.rgb * (0.78h + 0.32h * weave), goldMask * 0.82h);
                albedo = lerp(albedo, _SootColor.rgb, weatherMask * 0.62h);

                // Cloth lighting with soft double-sided normal + subtle fabric fold perturbation + velvet rim sheen
                half3 nWS = normalize(IN.normalWS) * (isFrontFace ? 1.0h : -1.0h);
                half foldPerturb = (half)(sin(posWS.y * 3.4 + (posWS.x + posWS.z) * 2.2) * 0.12);
                nWS = normalize(nWS + half3(foldPerturb, 0.0h, -foldPerturb));

                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndotl = saturate(dot(nWS, (half3)mainLight.direction)) * 0.72h + saturate(-dot(nWS, (half3)mainLight.direction)) * 0.26h + 0.18h;
                half3 ambient = SampleSH(nWS);
                half3 directLight = mainLight.color * mainLight.shadowAttenuation * ndotl * 0.85h;

                // Additional realtime lights (nearby flickering braziers & clash flashes catch the banners!)
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint li = 0u; li < lightCount; ++li)
                    {
                        Light addL = GetAdditionalLight(li, posWS);
                        half aNdl = abs(dot(nWS, (half3)addL.direction)) * 0.75h + 0.25h;
                        directLight += addL.color * (addL.distanceAttenuation * addL.shadowAttenuation * aNdl * 0.65h);
                    }
                #endif

                // Subtle velvet cloth grazing sheen + gilded thread specular glints
                half3 vDir = GetWorldSpaceNormalizeViewDir(posWS);
                half rimSheen = pow(1.0h - saturate(dot(nWS, vDir)), 3.2h);
                half3 sheenCol = lerp(albedo * 0.32h, _GoldTrimColor.rgb * 0.65h, goldMask);

                half3 lit = albedo * (ambient + directLight) + sheenCol * rimSheen * (0.45h + 0.55h * mainLight.shadowAttenuation);
                lit = MixFog(lit, IN.fogFactor);
                return half4(clamp(lit, 0.0h, 4.0h), 1.0h);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 rawUV      : TEXCOORD1;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyBannerWind(posWS, IN.uv);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                OUT.positionWS = posWS;
                OUT.rawUV = IN.uv;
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
                EvaluateBannerClip(IN.positionWS, IN.rawUV);
                return 0;
            }
            ENDHLSL
        }
    }
}
