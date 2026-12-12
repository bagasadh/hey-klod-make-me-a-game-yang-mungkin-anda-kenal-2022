Shader "Custom/WeaponSlashRibbon"
{
    Properties
    {
        [MainTexture] _MainTex("Slash Arc Texture", 2D) = "white" {}
        _NoiseTex("Turbulence Noise", 2D) = "gray" {}
        [HDR] _TintColor("HDR Slash Mid Color", Color) = (2.2, 0.03, 0.04, 1.0)
        [HDR] _EdgeGlowColor("Leading Razor Edge HDR", Color) = (5.6, 0.08, 0.06, 1.0)
        _CoreDarkColor("Dark Core Ink / Air Shadow", Color) = (0.015, 0.001, 0.003, 1.0)
        _SlashStyle("Style (0=ColdSteel, 1=Bloodflame)", Float) = 1.0
        _BoostIntensity("Boost Intensity (0=Normal, 1=Heavy/Buff, 1.5=Ulti)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+18"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _TintColor;
                half4 _EdgeGlowColor;
                half4 _CoreDarkColor;
                float _SlashStyle;
                float _BoostIntensity;
            CBUFFER_END

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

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
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                half boost = (half)saturate(_BoostIntensity * 0.67);

                half4 arc = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 2.8 - _Time.y * 5.2, uv.y * 2.4)).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 6.5 - _Time.y * 8.8, uv.y * 4.5 + 0.37)).g;
                half n3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 12.0 - _Time.y * 12.5, uv.y * 7.0 - 0.19)).r;
                half fbm = saturate(n1 * 0.52h + n2 * 0.32h + n3 * 0.16h);

                // Calligraphy crescent taper: sharp pointed tail (uv.x -> 0) and sleek swept blade head (uv.x -> 1)
                half along = (half)uv.x;
                half radial = (half)uv.y;
                half tailPoint = smoothstep(0.0h, 0.32h, along);
                half headSoft = smoothstep(1.0h, 0.96h, along);
                half headEnv = tailPoint * lerp(0.65h, 1.0h, headSoft);

                // Push inner edge progressively outward toward the tail so the trail carves a sharp curved crescent
                half innerCutoff = lerp(0.68h, 0.18h - boost * 0.06h, smoothstep(0.05h, 0.85h, along));
                half crescentBand = smoothstep(innerCutoff, innerCutoff + 0.24h, radial) * smoothstep(1.0h, 0.94h, radial);

                if (_SlashStyle > 0.5)
                {
                    // RIVERS OF BLOOD: High-contrast obsidian-black arterial ink body + deep ruby veins + razor crimson outer cutting edge
                    half inkRibbons = smoothstep(0.30h - boost * 0.08h, 0.78h, fbm + along * 0.34h + radial * 0.14h) * crescentBand;
                    half darkCoreMask = smoothstep(0.32h, 0.76h, radial) * smoothstep(0.92h, 0.72h, radial) * inkRibbons;

                    // Crisp high-frequency crimson flame filaments inside the dark blood wake
                    half rubyVein = smoothstep(0.58h - boost * 0.10h, 0.86h, n2 * 0.65h + n3 * 0.35h)
                                  * crescentBand * smoothstep(0.18h, 0.92h, along);

                    // Blistering razor-sharp pure scarlet outer arc right along blade tip sweep
                    half outerRazor = smoothstep(0.84h - boost * 0.04h, 0.965h, radial)
                                    * smoothstep(1.0h, 0.972h, radial)
                                    * smoothstep(0.16h, 0.96h, along);

                    // Sharp contrast: near-black arterial ink -> deep blood crimson -> searing scarlet razor edge
                    half3 darkBlood = _CoreDarkColor.rgb;
                    half3 midRuby = _TintColor.rgb * (0.95h + boost * 0.40h);
                    half3 edgeScarlet = _EdgeGlowColor.rgb * (1.0h + boost * 0.45h);

                    half3 col = lerp(midRuby, darkBlood, saturate(darkCoreMask * 0.86h * (1.0h - rubyVein * 0.85h)));
                    col = lerp(col, midRuby * 1.35h, saturate(rubyVein * 0.95h));
                    col = lerp(col, edgeScarlet, saturate(outerRazor * 1.55h));
                    col *= IN.color.rgb;

                    half wakeAlpha = saturate((inkRibbons * 0.88h + rubyVein * 0.45h) * max(0.45h, arc.a));
                    half alpha = saturate((wakeAlpha + outerRazor * 1.15h) * headEnv * IN.color.a);
                    return half4(col, alpha);
                }
                else
                {
                    // UCHIGATANA: Sleek razor-thin cold moonlit silver-steel wind crescent (never a milky opaque curtain!)
                    half thinInner = lerp(0.82h, 0.48h - boost * 0.06h, smoothstep(0.10h, 0.88h, along));
                    half thinBand = smoothstep(thinInner, thinInner + 0.18h, radial) * smoothstep(1.0h, 0.95h, radial);

                    half windFilaments = smoothstep(0.46h - boost * 0.08h, 0.88h, n1 * 0.50h + n2 * 0.50h + along * 0.22h);
                    half outerRazor = smoothstep(0.88h - boost * 0.02h, 0.975h, radial)
                                    * smoothstep(1.0h, 0.978h, radial)
                                    * smoothstep(0.15h, 0.96h, along);
                    half innerSpeedLine = smoothstep(0.68h, 0.77h, radial) * smoothstep(0.84h, 0.75h, radial)
                                        * smoothstep(0.26h, 0.94h, along) * (0.40h + 0.60h * n2);

                    half3 coolAir = lerp(_CoreDarkColor.rgb, _TintColor.rgb * (0.88h + boost * 0.30h), saturate(windFilaments * 0.85h + radial * 0.35h));
                    half3 razorSteel = _EdgeGlowColor.rgb * (1.0h + boost * 0.35h);
                    half3 col = lerp(coolAir, razorSteel, saturate(outerRazor * 1.6h + innerSpeedLine * 0.85h)) * IN.color.rgb;

                    half alpha = saturate((thinBand * windFilaments * 0.42h + innerSpeedLine * 0.50h + outerRazor * 1.05h) * headEnv * IN.color.a);
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
}
