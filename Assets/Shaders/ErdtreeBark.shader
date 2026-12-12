Shader "Custom/ErdtreeBark"
{
    Properties
    {
        _BarkDarkColor("Outer Gilded Bark", Color) = (0.28, 0.16, 0.045, 1.0)
        [HDR] _SapGlowColor("Inner Golden Sap HDR", Color) = (2.15, 1.38, 0.28, 1.0)
        _CloudHazeColor("Lower Valley Mist Color", Color) = (0.055, 0.125, 0.115, 1.0)
        _CloudFadeMinY("Root Mist Blend Start Y", Float) = -160.0
        _CloudFadeMaxY("Root Mist Blend Clear Y", Float) = -28.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+5"
        }

        Pass
        {
            Name "ErdtreeBarkForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ColosseumWindStrength;
            float _ErdtreeGlowPulse;

            CBUFFER_START(UnityPerMaterial)
                half4 _BarkDarkColor;
                half4 _SapGlowColor;
                half4 _CloudHazeColor;
                float _CloudFadeMinY;
                float _CloudFadeMaxY;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half pulse = (half)clamp(max(1.0, _ErdtreeGlowPulse), 1.0, 1.45);
                half wind = (half)saturate(_ColosseumWindStrength);
                half shimmer = 0.94h + 0.06h * (half)sin(_Time.y * (1.8 + (float)wind * 2.4) + IN.positionWS.y * 0.045);

                // Vertex color: R = normalized height, G = fluted golden sap vein intensity
                half hNorm = IN.color.r;
                half rawVein = smoothstep(0.24h, 0.92h, IN.color.g);

                // Procedural helical ancient bark ridges & deep vertical sap fissures (breaks white blowout!)
                float spiralAngle = atan2(nWS.z, nWS.x) * 9.0 + IN.positionWS.y * 0.065;
                half ridgePrimary = (half)(sin(spiralAngle) * 0.5 + 0.5);
                half ridgeFine = (half)(sin(spiralAngle * 2.7 - IN.positionWS.y * 0.14) * 0.5 + 0.5);
                half barkFurrow = saturate(ridgePrimary * 0.65h + ridgeFine * 0.35h);

                // Concentrate golden sap radiance sharply inside bark fissures + warm rim halo
                half veinCrack = pow(saturate(rawVein * 0.72h + (1.0h - barkFurrow) * 0.45h), 2.35h);
                half fresnel = pow(1.0h - saturate(dot(nWS, viewDir)), 2.85h);
                half heightGlow = smoothstep(0.15h, 0.85h, hNorm);

                // Rich dark antique-bronze outer bark ridges vs deep luminous amber-gold inner sap veins
                half3 darkCrevice = _BarkDarkColor.rgb * 0.42h;
                half3 bronzeRidge = _BarkDarkColor.rgb * (0.76h + 0.48h * barkFurrow) * (0.75h + 0.35h * heightGlow);
                half3 barkBase = lerp(darkCrevice, bronzeRidge, smoothstep(0.18h, 0.78h, barkFurrow));

                // Clamp sap emission to rich warm gold so ACES + Bloom never wash the trunk out to white!
                half3 richGoldSap = half3(
                    min(_SapGlowColor.r, 2.25h),
                    min(_SapGlowColor.g, 1.42h),
                    min(_SapGlowColor.b, 0.30h));
                half3 sapEmit = richGoldSap * (veinCrack * 0.74h + fresnel * 0.42h + heightGlow * 0.16h) * pulse * shimmer;

                half3 col = barkBase + sapEmit;

                // Smooth atmospheric merge of lower root buttresses into the dark emerald valley mist
                half cloudClear = smoothstep(_CloudFadeMinY, _CloudFadeMaxY, IN.positionWS.y);
                col = lerp(_CloudHazeColor.rgb, col, saturate(0.24h + cloudClear * 0.76h));
                col = lerp(col, _CloudHazeColor.rgb, (1.0h - cloudClear) * 0.18h);
                return half4(clamp(col, 0.0h, 2.45h), 1.0h);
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
}
