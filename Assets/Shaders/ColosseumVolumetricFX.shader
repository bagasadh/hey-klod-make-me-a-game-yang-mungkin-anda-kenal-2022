Shader "Custom/ColosseumVolumetricFX"
{
    Properties
    {
        _NoiseTex("Turbulence Noise", 2D) = "gray" {}
        [HDR] _CoreColor("Hot Core HDR", Color) = (4.5, 2.6, 0.85, 1.0)
        [HDR] _EdgeColor("Outer Flame / Mist HDR", Color) = (2.2, 0.45, 0.08, 0.85)
        _ScrollSpeed("Upward Scroll Speed", Float) = 2.4
        _OpenProgress("Fog Gate Parting Progress", Range(0.0, 1.0)) = 0.0
        _TraverseRipple("Fog Gate Traverse Ripple", Range(0.0, 1.0)) = 0.0
        _TraverseOrigin("Traverse Entry UV", Vector) = (0.5, 0.10, 0.0, 0.0)
        _FxStyle("Style (0=Fire, 1=GodRay, 2=Shockwave, 3=Crescent, 4=FogWallArch, 5=FloorShaft, 6=HeatShimmer, 7=BladeSheath)", Float) = 0.0
        _BlendDst("Dst Blend (1=Additive, 10=Alpha)", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricFXForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_BlendDst]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ColosseumWindStrength;

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _CoreColor;
                half4 _EdgeColor;
                float _ScrollSpeed;
                half _OpenProgress;
                half _TraverseRipple;
                float4 _TraverseOrigin;
                float _FxStyle;
                float _BlendDst;
            CBUFFER_END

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
                half   fogFactor  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _ScrollSpeed;
                half wind = (half)saturate(_ColosseumWindStrength);

                if (_FxStyle < 0.5)
                {
                    // Style 0: Pointed Domain-Warped Flame Tongues & Weapon Buff Coating
                    float2 warpUv1 = float2(uv.x * 1.65, uv.y * 1.25 - t);
                    float2 warpUv2 = float2(uv.x * 3.10 + 0.37, uv.y * 2.40 - t * 1.55);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, warpUv1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, warpUv2).g;
                    half fbm = n1 * 0.62h + n2 * 0.38h;

                    half taperWidth = lerp(0.46h, 0.04h, saturate(uv.y));
                    half centerDist = abs((uv.x - 0.5h) + (fbm - 0.5h) * 0.38h * saturate(uv.y + 0.2h));
                    half tongueShape = saturate(1.0h - centerDist / max(0.03h, taperWidth));
                    half verticalFade = smoothstep(0.0h, 0.14h, uv.y) * smoothstep(1.0h, 0.22h, uv.y);

                    half erosion = smoothstep(0.28h + uv.y * 0.42h, 0.85h, tongueShape * 0.72h + fbm * 0.52h);
                    half hotCore = smoothstep(0.62h, 0.96h, erosion * (1.1h - uv.y * 0.65h));

                    half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, hotCore) * IN.color.rgb;
                    half alpha = saturate(erosion * verticalFade * IN.color.a * _EdgeColor.a);
                    col = MixFog(col, IN.fogFactor);
                    return half4(col, alpha);
                }
                else if (_FxStyle < 1.5)
                {
                    // Style 1: Volumetric Erdtree God-Ray Shafts with Phase 2 wind shimmer
                    float windShift = sin(_Time.y * 1.6 + uv.y * 2.8) * (float)wind * 0.055;
                    float2 veilUv1 = float2((uv.x + windShift) * 2.2, uv.y * 1.35 - t * 0.35);
                    float2 veilUv2 = float2((uv.x - windShift * 0.6) * 3.8 - 0.2, uv.y * 2.7 - t * 0.55);
                    half v1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, veilUv1).r;
                    half v2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, veilUv2).g;
                    half wisps = saturate((v1 * 0.6h + v2 * 0.4h) * 1.35h - 0.18h);

                    half archMask = smoothstep(0.0h, 0.20h, uv.x) * smoothstep(1.0h, 0.80h, uv.x)
                                  * smoothstep(0.0h, 0.14h, uv.y) * smoothstep(1.0h, 0.72h, uv.y);
                    half streak = smoothstep(0.42h, 0.90h, wisps);
                    half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, streak) * IN.color.rgb * (1.0h + wind * 0.42h);
                    half alpha = saturate(wisps * archMask * IN.color.a * _EdgeColor.a);
                    col = MixFog(col, IN.fogFactor);
                    return half4(col, alpha);
                }
                else if (_FxStyle < 2.5)
                {
                    // Style 2: Shredded Radial Shockwave Wavefront & Ruby-Crimson Helical Ribbon
                    float2 swUv1 = float2(uv.x * 5.5 - t * 1.1, uv.y * 2.2 - t * 0.65);
                    float2 swUv2 = float2(uv.x * 11.0 + 0.41, uv.y * 3.6 - t * 1.25);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swUv1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swUv2).g;
                    half fbm = n1 * 0.58h + n2 * 0.42h;

                    half edgeBand = smoothstep(0.06h, 0.50h, uv.y) * smoothstep(1.0h, 0.66h, uv.y);
                    half razorCrest = smoothstep(0.56h, 0.86h, uv.y) * smoothstep(0.99h, 0.82h, uv.y);
                    half shred = smoothstep(0.28h, 0.84h, fbm * 0.85h + razorCrest * 0.45h);

                    half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, saturate(razorCrest * 1.25h + n2 * 0.35h)) * IN.color.rgb;
                    half alpha = saturate((edgeBand * 0.65h + razorCrest * 0.90h) * shred * IN.color.a * _EdgeColor.a);
                    col = MixFog(col, IN.fogFactor);
                    return half4(col, alpha);
                }
                else if (_FxStyle < 3.5)
                {
                    // Style 3: Elden Ring Sacred Crescent Blade-Wave (Additive Gold/Lightning) OR Arterial Bloodflame Crescent (Alpha-Blended)
                    float2 crUv1 = float2(uv.x * 3.4 - t * 1.65, uv.y * 2.5 + t * 0.95);
                    float2 crUv2 = float2(uv.x * 7.8 + t * 2.25, uv.y * 4.8 - t * 1.55);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, crUv1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, crUv2).g;
                    half fbm = n1 * 0.55h + n2 * 0.45h;

                    half tipTaper = smoothstep(0.0h, 0.16h, (half)uv.x) * smoothstep(1.0h, 0.84h, (half)uv.x);
                    half leadingRazor = smoothstep(0.66h, 0.94h, (half)uv.y) * smoothstep(1.0h, 0.92h, (half)uv.y);
                    half trailingWake = smoothstep(0.04h, 0.86h, (half)uv.y) * smoothstep(0.24h, 0.78h, fbm + (half)uv.y * 0.36h);

                    if (_BlendDst > 5.0)
                    {
                        // Arterial Bloodflame Crescent: sharp pitch-black/obsidian blood-ink core + searing pure ruby-scarlet razor crest + shredded blood wisps
                        half inkBody = smoothstep(0.14h, 0.74h, (half)uv.y) * smoothstep(0.95h, 0.76h, (half)uv.y)
                                     * smoothstep(0.24h, 0.78h, n1 * 0.68h + (half)uv.y * 0.36h);
                        half crimsonVeins = smoothstep(0.56h, 0.86h, n2 * 0.72h + n1 * 0.28h) * trailingWake;
                        half3 obsidianBlood = half3(0.014h, 0.001h, 0.003h);

                        // Keep inner wake darkly ominous while jagged crimson veins and razor cutting edge blaze bright ruby!
                        half3 bodyCol = lerp(_EdgeColor.rgb, obsidianBlood, saturate(inkBody * 0.86h * (1.0h - crimsonVeins * 0.85h)));
                        bodyCol = lerp(bodyCol, _EdgeColor.rgb * 1.45h, saturate(crimsonVeins * 0.95h));
                        half coreFactor = saturate(leadingRazor * 1.85h + smoothstep(0.80h, 0.97h, fbm * (half)uv.y));
                        half3 col = lerp(bodyCol, _CoreColor.rgb, coreFactor) * IN.color.rgb;
                        half alpha = saturate((inkBody * 0.92h + trailingWake * 0.72h + leadingRazor * 1.25h) * tipTaper * IN.color.a * _EdgeColor.a);
                        col = MixFog(col, IN.fogFactor);
                        return half4(col, alpha);
                    }
                    else
                    {
                        half coreFactor = saturate(leadingRazor * 1.6h + smoothstep(0.72h, 0.96h, fbm * (half)uv.y));
                        half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreFactor) * IN.color.rgb;
                        half alpha = saturate((leadingRazor + trailingWake * 0.82h) * tipTaper * IN.color.a * _EdgeColor.a);
                        col = MixFog(col, IN.fogFactor);
                        return half4(col, alpha);
                    }
                }
                else if (_FxStyle < 4.5)
                {
                    // Style 4: Elden Ring Full-Arch Swirling Golden Boss Fog Wall matching exact Gothic South Gate geometry
                    // Quad spans X=[-7.8, +7.8] (W=15.6m), Y=[-0.5, +16.9] (H=17.4m), tucked inside stone jambs & voussoirs
                    half xCenterDist = abs((half)uv.x - 0.5h);
                    float yMeters = -0.5 + uv.y * 17.4;

                    // Outer mask tucks ~0.7m into the stone arch masonry so zero hairline gaps appear at any angle
                    float yArchOuter = saturate((yMeters - 10.0) / 6.75);
                    float archHalfMetersOuter = (yMeters <= 10.0)
                        ? 7.45
                        : 7.45 * sqrt(saturate(1.0 - yArchOuter * yArchOuter));
                    half archHalfW = (half)(archHalfMetersOuter / 15.6);

                    // Visible inner Gothic opening curve (straight to Y=10.1m, pointed arch to apex Y=16.2m) for thin golden rim
                    float yArchVis = saturate((yMeters - 10.1) / 6.1);
                    float archHalfMetersVis = (yMeters <= 10.1)
                        ? 6.45
                        : 6.45 * pow(saturate(1.0 - pow(yArchVis, 1.55)), 0.65);
                    half visHalfW = (half)(archHalfMetersVis / 15.6);

                    half archMask = smoothstep(archHalfW + 0.015h, archHalfW - 0.025h, xCenterDist)
                                  * smoothstep(0.0h, 0.015h, (half)uv.y)
                                  * smoothstep(1.0h, 0.965h, (half)uv.y);

                    float flowT = t * (0.35 + (float)wind * 0.45);
                    float2 mistUv = uv;
                    half rippleGlow = 0.0h;
                    half bodyWakeMask = 1.0h;
                    if (_TraverseRipple > 0.001h && _TraverseRipple < 0.999h)
                    {
                        // Concentric Elden Ring golden mist ripples radiating outward from where the Knight steps through the veil!
                        float2 rel = (uv - _TraverseOrigin.xy) * float2(1.0, 1.12);
                        float r = length(rel);
                        float2 dir = r > 0.0005 ? (rel / r) : float2(0.0, 1.0);
                        float env = sin(_TraverseRipple * 3.14159265);

                        float front1 = _TraverseRipple * 0.92;
                        float front2 = max(0.0, (_TraverseRipple - 0.14) * 0.88);
                        float front3 = max(0.0, (_TraverseRipple - 0.28) * 0.82);

                        float ring1 = exp(-pow((r - front1) * 14.0, 2.0));
                        float ring2 = exp(-pow((r - front2) * 16.0, 2.0)) * 0.72 * step(0.14, _TraverseRipple);
                        float ring3 = exp(-pow((r - front3) * 18.0, 2.0)) * 0.48 * step(0.28, _TraverseRipple);
                        float waveAmp = (ring1 + ring2 + ring3) * env;

                        // Physical radial mist displacement + shimmering sinusoidal ripple trail
                        float disp = (ring1 * 0.055 + ring2 * 0.036 + sin(r * 42.0 - _TraverseRipple * 26.0) * 0.012 * exp(-r * 2.4)) * env;
                        mistUv -= dir * disp;
                        rippleGlow = (half)saturate(waveAmp * 1.45);

                        // Brief localized mist parting silhouette right around the Knight as he pushes through
                        float wakeRadius = 0.13 * env;
                        bodyWakeMask = (half)smoothstep(wakeRadius * 0.35, wakeRadius + 0.09, r);
                    }

                    float2 swirl1 = float2(mistUv.x * 2.3 + sin(mistUv.y * 5.6 + flowT * 1.35) * 0.095, mistUv.y * 1.9 - flowT);
                    float2 swirl2 = float2(mistUv.x * 4.1 - cos(mistUv.y * 4.2 - flowT * 1.15) * 0.075, mistUv.y * 3.2 - flowT * 1.5);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirl1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirl2).g;
                    half fbm = saturate(n1 * 0.56h + n2 * 0.44h);

                    half partMask = bodyWakeMask;
                    half partGlow = rippleGlow;
                    if (_OpenProgress > 0.001h)
                    {
                        half distNorm = xCenterDist * 2.0h;
                        half threshold = _OpenProgress * 1.15h - (fbm - 0.5h) * 0.22h;
                        partMask *= smoothstep(threshold - 0.08h, threshold + 0.06h, distNorm);
                        partGlow = saturate(partGlow + saturate(1.0h - abs(distNorm - threshold) * 8.0h) * step(0.01h, _OpenProgress));
                    }

                    // Thin luminous golden edge tracing inside the Gothic stone arch + denser upper veil
                    half rimDist = abs(xCenterDist - (visHalfW - 0.014h));
                    half archRim = smoothstep(0.045h, 0.004h, rimDist)
                                 * step(0.0, yMeters)
                                 * step(yMeters, 16.35)
                                 * archMask;
                    half upperVeilBoost = smoothstep(0.42h, 0.92h, (half)uv.y);
                    half centerVeil = smoothstep(0.14h, 0.86h, fbm + upperVeilBoost * 0.14h);

                    half3 smokeCol = lerp(_EdgeColor.rgb, _CoreColor.rgb, saturate(centerVeil * 0.70h + archRim * 0.85h + partGlow * 0.95h));
                    smokeCol += _CoreColor.rgb * (rippleGlow * 0.85h);
                    half alpha = saturate((0.91h + fbm * 0.14h + upperVeilBoost * 0.08h + rippleGlow * 0.15h) * archMask * partMask * _EdgeColor.a * IN.color.a);
                    smokeCol = MixFog(smokeCol, IN.fogFactor);
                    return half4(smokeCol, alpha);
                }
                else if (_FxStyle < 5.5)
                {
                    // Style 5: Soft Golden Floor Sun Shaft Streaming Through Gate Archway
                    float shimmerUvY = uv.y * 1.6 - t * 0.28;
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 3.4, shimmerUvY)).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 6.0 + 0.3, shimmerUvY * 1.4)).g;
                    half rays = smoothstep(0.28h, 0.86h, n1 * 0.6h + n2 * 0.4h);
                    half edgeSoft = smoothstep(0.0h, 0.24h, (half)uv.x) * smoothstep(1.0h, 0.76h, (half)uv.x);
                    half lengthFade = smoothstep(0.0h, 0.08h, (half)uv.y) * smoothstep(1.0h, 0.12h, (half)uv.y);

                    half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, rays * 0.85h) * IN.color.rgb;
                    half alpha = saturate((0.35h + rays * 0.65h) * edgeSoft * lengthFade * _EdgeColor.a * IN.color.a);
                    col = MixFog(col, IN.fogFactor);
                    return half4(col, alpha);
                }
                else if (_FxStyle < 6.5)
                {
                    // Style 6: Subtle Rising Thermal Heat-Shimmer Aura around Phase 2 Asterion (Q7#6, Balanced/Ultra)
                    float wave = sin(uv.y * 18.0 - t * 3.4 + uv.x * 9.0) * 0.045;
                    float2 hUv1 = float2(uv.x * 2.8 + wave, uv.y * 2.1 - t * 0.95);
                    float2 hUv2 = float2(uv.x * 5.2 - wave * 0.8, uv.y * 3.6 - t * 1.45);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, hUv1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, hUv2).g;
                    half shimmer = smoothstep(0.38h, 0.90h, n1 * 0.55h + n2 * 0.45h);
                    half radialMask = smoothstep(0.0h, 0.28h, (half)uv.x) * smoothstep(1.0h, 0.72h, (half)uv.x)
                                    * smoothstep(0.0h, 0.22h, (half)uv.y) * smoothstep(1.0h, 0.55h, (half)uv.y);
                    half3 col = lerp(_EdgeColor.rgb, _CoreColor.rgb, shimmer) * IN.color.rgb;
                    half alpha = saturate(shimmer * radialMask * _EdgeColor.a * IN.color.a);
                    col = MixFog(col, IN.fogFactor);
                    return half4(col, alpha);
                }
                else
                {
                    // Style 7: Tight Blade-Hugging Bloodflame Coating (uv.y: 0=tsuba -> 1=tip; _OpenProgress=intensity, _TraverseRipple=ignition sweep 0..1)
                    half intensity = saturate(_OpenProgress);
                    if (intensity < 0.005h)
                        return half4(0.0h, 0.0h, 0.0h, 0.0h);

                    // Hilt-to-tip ignition wavefront when Ulti activates
                    half sweep = saturate(_TraverseRipple);
                    half sweepMask = smoothstep(sweep + 0.06h, sweep - 0.14h, (half)uv.y);
                    half sweepFront = saturate(1.0h - abs((half)uv.y - sweep) * 7.5h) * step(sweep, 0.98h);

                    // High-frequency licking Bloodflame tongues racing strictly up the steel toward the tip
                    float2 bUv1 = float2(uv.x * 2.8 + sin(uv.y * 13.0 - t * 2.4) * 0.08, uv.y * 3.4 - t * 1.75);
                    float2 bUv2 = float2(uv.x * 6.2 - cos(uv.y * 18.0 - t * 3.1) * 0.06, uv.y * 6.4 - t * 2.85);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, bUv1).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, bUv2).g;
                    half fbm = saturate(n1 * 0.54h + n2 * 0.46h);

                    // Clean fade above tsuba (zero bleed onto hand/hilt!) and sharp tip taper
                    half bladeMask = smoothstep(0.01h, 0.11h, (half)uv.y) * smoothstep(1.0h, 0.87h, (half)uv.y);
                    // Carve jagged flame tongues & dark blood veins so metallic steel shows through instead of a solid red rod!
                    half finErosion = smoothstep(0.36h + (1.0h - IN.color.a) * 0.44h, 0.84h, fbm + IN.color.a * 0.24h + sweepFront * 0.40h);

                    half3 darkInk = half3(0.016h, 0.001h, 0.004h);
                    half veinHot = smoothstep(0.60h, 0.90h, n2 * 0.72h + n1 * 0.28h + sweepFront * 0.45h);
                    half3 flameCol = lerp(darkInk, _EdgeColor.rgb, saturate(fbm * 1.15h));
                    flameCol = lerp(flameCol, _CoreColor.rgb, saturate(veinHot * 0.95h + sweepFront * 1.20h));
                    flameCol *= IN.color.rgb;

                    half alpha = saturate(finErosion * bladeMask * sweepMask * intensity * _EdgeColor.a);
                    flameCol = MixFog(flameCol, IN.fogFactor);
                    return half4(flameCol, alpha);
                }
            }
            ENDHLSL
        }
    }
}
