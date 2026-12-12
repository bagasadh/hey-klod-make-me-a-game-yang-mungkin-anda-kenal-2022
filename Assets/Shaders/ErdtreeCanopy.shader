Shader "Custom/ErdtreeCanopy"
{
    Properties
    {
        _BaseMap("Feathered Golden Leaf Bough", 2D) = "white" {}
        [HDR] _CoreGoldColor("Luminous Crown Core HDR", Color) = (3.1, 2.35, 0.72, 1.0)
        [HDR] _TipAmberColor("Outer Bough Amber HDR", Color) = (1.65, 1.08, 0.24, 1.0)
        _AlphaCutoff("Soft Alpha Threshold", Range(0.02, 0.5)) = 0.08
        _SwayAmplitude("Wind Foliage Sway", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-25"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ErdtreeCanopyForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ColosseumWindStrength;
            float _ErdtreeGlowPulse;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _CoreGoldColor;
                half4 _TipAmberColor;
                half _AlphaCutoff;
                float _SwayAmplitude;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float wind = saturate(_ColosseumWindStrength);
                float phase = (float)IN.color.b * 6.28318 + posOS.x * 0.03 + posOS.z * 0.03;
                float sway = sin(_Time.y * (0.95 + wind * 2.4) + phase) * _SwayAmplitude * (0.55 + wind * 1.45);
                // Sway gently horizontally so colossal foliage breathes with the Enir-Ilim wind
                posOS.x += sway;
                posOS.y += cos(_Time.y * 0.7 + phase) * (_SwayAmplitude * 0.35);

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;

                // Deterministically select 1 of 4 organic bough variants (2x2 atlas) + random horizontal flip per cluster!
                float clusterId = floor(saturate((float)IN.color.b) * 16.0 + 0.001);
                float tileIdx = fmod(clusterId, 4.0);
                float tx = fmod(tileIdx, 2.0);
                float ty = floor(tileIdx * 0.5);
                float flipU = step(0.5, fmod(floor(clusterId * 0.25), 2.0));
                float2 baseUv = saturate(IN.uv);
                float uLocal = lerp(baseUv.x, 1.0 - baseUv.x, flipU);
                // Keep clean inner padding (0.015..0.985) so adjacent 2x2 bough tiles never bleed on mipmaps
                float2 tileUv = float2(tx * 0.5 + (0.015 + uLocal * 0.470), ty * 0.5 + (0.015 + baseUv.y * 0.470));
                OUT.uv = tileUv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half alpha = smoothstep(_AlphaCutoff, 0.78h, tex.a);
                if (alpha < 0.01h) discard;

                half pulse = (half)max(1.0, _ErdtreeGlowPulse);
                half wind = (half)saturate(_ColosseumWindStrength);
                half shimmer = 0.92h + 0.08h * (half)sin(_Time.y * (1.4 + (float)wind * 2.1) + (float)IN.color.b * 12.0 + IN.positionWS.y * 0.024);

                // World-space volumetric crown folding so interior boughs show rich warm bronze-amber depth (never flat yellow!)
                float3 p = IN.positionWS * 0.018;
                half crownFold = (half)(0.5 + 0.28 * sin(p.x * 1.7 + p.y * 1.3) * cos(p.z * 1.6 - p.y * 0.9) + 0.22 * sin(p.x * 3.3 - p.z * 2.8));
                half glowMix = saturate(IN.color.g * 0.46h + IN.color.a * 0.28h + crownFold * 0.34h);

                half3 deepAmber = _TipAmberColor.rgb * 0.44h;
                half3 midCol = lerp(deepAmber, _TipAmberColor.rgb, smoothstep(0.10h, 0.58h, glowMix));
                half3 crownCol = lerp(midCol, _CoreGoldColor.rgb, smoothstep(0.48h, 0.96h, glowMix));
                half3 leafCol = crownCol * tex.rgb * pulse * shimmer;

                leafCol = clamp(leafCol * 1.06h, 0.0h, 4.2h);
                return half4(leafCol, saturate(alpha * 0.95h));
            }
            ENDHLSL
        }
    }
}

