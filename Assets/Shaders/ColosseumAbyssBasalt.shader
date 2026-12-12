Shader "Custom/ColosseumAbyssBasalt"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (0.31, 0.38, 0.35, 1.0)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.15
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 0.88
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.28

        [Header(Cloud Abyss and Horizon Mist Dissolve)]
        _MistColor("Abyss Cloud Mist Color", Color) = (0.125, 0.225, 0.215, 1.0)
        _HorizonMistColor("Horizon Sky Mist Color", Color) = (0.245, 0.325, 0.285, 1.0)
        _MistLowY("Deep Mist Full Height Y", Float) = -115.0
        _MistHighY("Clear Peak Height Y", Float) = 18.0
        _DistFadeStart("Horizon Fade Start Radius", Float) = 160.0
        _DistFadeEnd("Horizon Fade Full Radius", Float) = 420.0
        _ErdtreeRimColor("Distant Erdtree Rim Tint", Color) = (0.88, 0.72, 0.34, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "AbyssBasaltForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _OcclusionStrength;
                half _Smoothness;
                half4 _MistColor;
                half4 _HorizonMistColor;
                float _MistLowY;
                float _MistHighY;
                float _DistFadeStart;
                float _DistFadeEnd;
                half4 _ErdtreeRimColor;
            CBUFFER_END

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                half occ = lerp(1.0h, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g, _OcclusionStrength);

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 nW = SafeNormalize(IN.normalWS);
                float3 tW = IN.tangentWS.xyz;
                half3 normalWS = (dot(tW, tW) > 1e-5)
                    ? NormalizeNormalPerPixel(TransformTangentToWorld(nTS, half3x3(SafeNormalize(tW), SafeNormalize(IN.tangentWS.w * cross(nW, SafeNormalize(tW))), nW)))
                    : (half3)nW;

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normalWS, (half3)mainLight.direction));
                half3 ambient = SampleSH(normalWS) * 0.85h;
                half3 vDir = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half rim = pow(1.0h - saturate(dot(normalWS, vDir)), 3.0h) * saturate(dot(normalWS, (half3)mainLight.direction) * 0.5h + 0.5h);

                // Darken rock undersides naturally so craggy hanging sky-island roots read with strong depth
                half undersideShade = saturate(normalWS.y * 0.45h + 0.62h);
                half3 lit = albedo * occ * undersideShade * (ambient + mainLight.color * (ndl * 0.82h + 0.14h));
                lit += _ErdtreeRimColor.rgb * (rim * 0.24h);

                // Organic wave-warped vertical + radial cloud mist dissolve (eliminates straight horizontal horizon ridge line!)
                float mistWave = sin(IN.positionWS.x * 0.022 + IN.positionWS.z * 0.018) * 14.0
                               + cos(IN.positionWS.x * 0.047 - IN.positionWS.z * 0.039) * 8.0;
                half yClear = (half)smoothstep(_MistLowY, _MistHighY, IN.positionWS.y + mistWave);
                float radialXZ = length(IN.positionWS.xz);
                half distFade = (half)smoothstep(_DistFadeStart, _DistFadeEnd, radialXZ + mistWave * 1.6);

                half3 targetMist = lerp(_MistColor.rgb, _HorizonMistColor.rgb, saturate(yClear * 0.72h + distFade * 0.35h));
                half totalMist = saturate((1.0h - yClear) * 0.88h + distFade * 0.92h);

                half3 col = lerp(lit, targetMist, totalMist);
                col = MixFog(col, IN.fogFactor);
                return half4(clamp(col, 0.0h, 4.0h), 1.0h);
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}

