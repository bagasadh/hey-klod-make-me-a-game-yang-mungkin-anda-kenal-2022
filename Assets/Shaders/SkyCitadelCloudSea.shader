Shader "Custom/SkyCitadelCloudSea"
{
    Properties
    {
        _CloudAtlas("Cumulus Puff 2x2 Atlas (RGBA)", 2D) = "white" {}
        _NoiseTex("Seamless Drift Detail Noise", 2D) = "gray" {}
        _LitColor("Sunlit Cloud Crest", Color) = (0.78, 0.70, 0.42, 1.0)
        _MidColor("Storm Cloud Midtone", Color) = (0.26, 0.41, 0.36, 1.0)
        _ShadowColor("Storm Cloud Shadow Belly", Color) = (0.10, 0.19, 0.18, 1.0)
        _RimColor("Erdtree Golden Silver-Lining", Color) = (1.35, 1.04, 0.42, 1.0)
        _SunDir("Erdtree Light Direction (XYZ)", Vector) = (0.26, 0.56, 0.78, 0.0)
        _ScrollA("Drift Velocity (XY)", Vector) = (0.008, -0.004, 0.0, 0.0)
        _ScrollB("Detail Erosion Scroll (XY)", Vector) = (-0.005, 0.006, 0.0, 0.0)
        _Tiling("Detail Noise Tiling", Float) = 1.4
        _Density("Cloud Opacity Scale", Range(0.0, 2.0)) = 1.32
        _SoftDepthRange("Soft Depth Fade Meters", Float) = 18.0
        _EdgeFadeRadius("Outer Horizon Fade Radius", Float) = 480.0
        _WallMode("0=VolumetricBanks 1=UpperWisps", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricCloudBillboardsForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _CLOUD_SOFT_DEPTH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(_CLOUD_SOFT_DEPTH)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            float _ColosseumWindStrength;
            float _ErdtreeGlowPulse;

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudAtlas_ST;
                float4 _NoiseTex_ST;
                half4 _LitColor;
                half4 _MidColor;
                half4 _ShadowColor;
                half4 _RimColor;
                float4 _SunDir;
                float4 _ScrollA;
                float4 _ScrollB;
                float _Tiling;
                half _Density;
                float _SoftDepthRange;
                float _EdgeFadeRadius;
                float _WallMode;
            CBUFFER_END

            TEXTURE2D(_CloudAtlas); SAMPLER(sampler_CloudAtlas);
            TEXTURE2D(_NoiseTex);   SAMPLER(sampler_NoiseTex);

            struct Attributes
            {
                float4 positionOS : POSITION;   // Billboard world-anchor center in object space
                float3 normalOS   : NORMAL;     // x = width, y = height, z = subtle roll angle (rad)
                float2 uv         : TEXCOORD0;  // 2x2 atlas UV
                float2 corner     : TEXCOORD1;  // (-0.5..+0.5, -0.5..+0.5) billboard corner offset
                half4  color      : COLOR;      // R=altLit, G=phase, B=erdtreeExposure, A=alpha
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 localPos   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float windMul = 1.0 + saturate(_ColosseumWindStrength) * 2.2;
                float phase = (float)IN.color.g * 6.28318;
                float t = _Time.y * (0.24 + saturate(_ColosseumWindStrength) * 0.36);

                // Gentle organic billowing drift around each cloud cluster anchor
                float3 centerOS = IN.positionOS.xyz;
                centerOS.x += sin(t + phase) * (3.2 * windMul);
                centerOS.z += cos(t * 0.78 + phase * 1.3) * (2.8 * windMul);
                centerOS.y += sin(t * 0.62 + phase * 0.7) * 1.2;

                float3 centerWS = TransformObjectToWorld(centerOS);

                // Pure camera-aligned volumetric billboard (100% soft from top-down, side, AND Free View! Zero crossed-card spikes!)
                float3 camRightWS = UNITY_MATRIX_V[0].xyz;
                float3 camUpWS    = UNITY_MATRIX_V[1].xyz;

                float s, c;
                sincos(IN.normalOS.z + sin(t * 0.35 + phase) * 0.08, s, c);
                float2 scaled = IN.corner * IN.normalOS.xy;
                float2 rotCorner = float2(scaled.x * c - scaled.y * s, scaled.x * s + scaled.y * c);

                float3 posWS = centerWS + camRightWS * rotCorner.x + camUpWS * rotCorner.y;
                float4 posCS = TransformWorldToHClip(posWS);

                OUT.positionCS = posCS;
                OUT.uv = IN.uv;
                OUT.positionWS = posWS;
                OUT.localPos = IN.corner;
                OUT.fogFactor = ComputeFogFactor(posCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float distToCam = length(GetWorldSpaceViewDir(IN.positionWS));
                float windMul = 1.0 + saturate(_ColosseumWindStrength) * 2.2;
                float tDrift = _Time.y * windMul;

                // Continuous world-space macro cloud fronts & fine billowing turbulence fusing neighboring billboards!
                float2 macroUvA = IN.positionWS.xz * 0.0032 + _ScrollA.xy * (tDrift * 1.35);
                float2 macroUvB = IN.positionWS.xz * 0.0078 + _ScrollB.xy * (tDrift * 1.15) + float2(0.37, 0.19);
                float2 detailUv = IN.positionWS.xz * (0.0115 * _Tiling) + _ScrollB.xy * (tDrift * 1.65);

                half macroA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, macroUvA).r;
                half macroB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, macroUvB).g;
                half wispN  = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, detailUv).r;
                half macroFront = saturate(macroA * 0.62h + macroB * 0.38h);

                // Subtle organic edge warp stays cleanly inside each 4x4 tile's soft border margin
                float2 sampleUv = IN.uv + float2((float)(macroB - 0.5h), (float)(wispN - 0.5h)) * 0.011;
                half4 puff = SAMPLE_TEXTURE2D(_CloudAtlas, sampler_CloudAtlas, sampleUv);
                if (puff.a < 0.010h) discard;

                // World-space cotton erosion merges adjacent puffs into sweeping storm decks (zero repeated sticker look)
                half erodeShift = (macroFront - 0.48h) * 0.30h + (wispN - 0.50h) * 0.22h * (1.0h - puff.g * 0.75h);
                half edgeErode = smoothstep(0.04h, 0.88h, puff.a + erodeShift);

                half nearFade = smoothstep(10.0h, 34.0h, (half)distToCam);
                float radialXZ = length(IN.positionWS.xz);
                half outerFade = 1.0h - smoothstep(_EdgeFadeRadius * 0.76, max(_EdgeFadeRadius, 1.0), radialXZ);

                half alpha = saturate(edgeErode * nearFade * outerFade * IN.color.a * _Density);

                #if defined(_CLOUD_SOFT_DEPTH)
                    float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    float rawSceneDepth = SampleSceneDepth(screenUV);
                    float sceneEyeZ = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                    float fragEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    half softDepth = saturate((half)((sceneEyeZ - fragEyeZ) / max(0.5, _SoftDepthRange)));
                    alpha *= softDepth;
                #endif

                if (alpha < 0.01h) discard;

                // World-space light/shadow cloud fronts: sunlit cumulus crests vs deep storm-teal cloud valleys
                half erdtreePulse = (half)clamp(max(1.0, _ErdtreeGlowPulse), 1.0, 2.0);
                half erdtreeFacing = IN.color.b;
                half altLit = IN.color.r;
                half topGrad = saturate(IN.localPos.y + 0.52h);

                half crest = saturate(
                    puff.r * 0.42h
                    + macroFront * 0.34h
                    + topGrad * 0.16h
                    + altLit * 0.16h
                    + (puff.b - 0.5h) * 0.10h
                    + (wispN - 0.5h) * 0.08h);
                half3 lowerCol = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.16h, 0.66h, crest));
                half litStrength = smoothstep(0.46h, 0.92h, crest) * (0.34h + 0.66h * erdtreeFacing);
                half3 cloudCol = lerp(lowerCol, _LitColor.rgb, litStrength);

                // Golden Erdtree silver-lining catching feathery upper crests
                half silverMask = smoothstep(0.54h, 0.94h, crest) * (1.0h - puff.g * 0.48h) * saturate(erdtreeFacing * 1.18h);
                cloudCol += _RimColor.rgb * (silverMask * 0.40h * erdtreePulse);

                half fogBlend = (_WallMode > 0.5) ? 0.46h : 0.44h;
                cloudCol = lerp(cloudCol, MixFog(cloudCol, IN.fogFactor), fogBlend);
                return half4(cloudCol, alpha);
            }
            ENDHLSL
        }
    }
}
