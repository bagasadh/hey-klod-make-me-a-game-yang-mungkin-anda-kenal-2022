Shader "Custom/ColosseumSeamlessSky"
{
    Properties
    {
        [NoScaleOffset] _Tex("Fallback HDR Cubemap", Cube) = "grey" {}
        _Tint("Tint Color", Color) = (0.5, 0.52, 0.5, 1.0)
        [Gamma] _Exposure("Exposure", Range(0, 8)) = 0.92
        _Rotation("Rotation", Range(0, 360)) = 0.0

        _ErdtreeDir("Erdtree Sky Direction (XYZ)", Vector) = (0.24, 0.36, 0.90, 0.0)

        _ZenithColor("Zenith Deep Emerald-Slate", Color) = (0.055, 0.125, 0.140, 1.0)
        _MidSkyColor("Mid Sky Twilight Teal", Color) = (0.125, 0.225, 0.215, 1.0)
        _HorizonColor("Horizon Mist Band", Color) = (0.275, 0.355, 0.305, 1.0)
        _NadirColor("Deep Cloud Abyss Nadir", Color) = (0.055, 0.115, 0.112, 1.0)
        _CloudVeilColor("High Sky Cloud Veil", Color) = (0.34, 0.44, 0.36, 1.0)
        _ErdtreeHaloColor("Erdtree Golden Sky Halo", Color) = (1.15, 0.86, 0.36, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "SeamlessSphericalSky"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ColosseumWindStrength;
            float4 _ColosseumWindDir;
            float _ErdtreeGlowPulse;

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Exposure;
                float _Rotation;
                float4 _ErdtreeDir;
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _NadirColor;
                half4 _CloudVeilColor;
                half4 _ErdtreeHaloColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 rayDir     : TEXCOORD0;
            };

            float3 RotateAroundY(float3 v, float degrees)
            {
                float rad = degrees * (3.14159265 / 180.0);
                float s, c;
                sincos(rad, s, c);
                return float3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
            }

            // Seam-free 3D hash + smooth value noise evaluated directly on spherical ray coordinates
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float Fbm3D(float3 p)
            {
                float sum = 0.0;
                float amp = 0.52;
                sum += Noise3D(p) * amp; p = p * 2.04 + float3(13.1, 7.4, 5.2); amp *= 0.5;
                sum += Noise3D(p) * amp; p = p * 2.07 + float3(4.3, 19.7, 11.8); amp *= 0.5;
                sum += Noise3D(p) * amp; p = p * 2.03 + float3(9.6, 3.1, 17.5); amp *= 0.5;
                sum += Noise3D(p) * amp;
                return sum;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.rayDir = RotateAroundY(IN.positionOS.xyz, _Rotation);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.rayDir);
                float elev = d.y;

                // 1. Pure spherical atmospheric dome gradient (zero cube corners or flat faces)
                half3 skyCol;
                if (elev >= 0.0)
                {
                    half lowBand = (half)pow(saturate(elev), 0.42);
                    half highBand = (half)pow(saturate(elev), 0.92);
                    skyCol = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, lowBand);
                    skyCol = lerp(skyCol, _ZenithColor.rgb, highBand);
                }
                else
                {
                    half downBand = (half)pow(saturate(-elev), 0.48);
                    skyCol = lerp(_HorizonColor.rgb, _NadirColor.rgb, downBand);
                }

                // 2. Very soft blurry cubemap ambient tint (LOD 5 removes any cube edge seam while keeping subtle tonal richness)
                half3 envBlur = SAMPLE_TEXTURECUBE_LOD(_Tex, sampler_Tex, d, 5.0).rgb;
                skyCol = lerp(skyCol, skyCol * 0.65h + envBlur * 0.42h, 0.16h);

                // 3. Seam-free 3D spherical drifting twilight cloud veils across the upper dome
                float wind = saturate(_ColosseumWindStrength);
                float3 windVec = length(_ColosseumWindDir.xyz) > 0.01 ? normalize(_ColosseumWindDir.xyz) : float3(0.86, 0.0, -0.51);
                float driftT = _Time.y * (0.014 + wind * 0.042);

                // Stretch slightly vertically near horizon for realistic curved sky cloud layers without any planar seam
                float3 cloudCoord = float3(d.x * 3.1, d.y * 5.8, d.z * 3.1) - windVec * driftT;
                float nMain = Fbm3D(cloudCoord);
                float nDetail = Noise3D(cloudCoord * 2.6 + float3(0.0, driftT * 0.4, 0.0));
                float cloudMask = smoothstep(0.46, 0.84, nMain * 0.78 + nDetail * 0.22);

                // Clouds fade smoothly into horizon mist and thin slightly right at zenith
                float skyCloudBand = smoothstep(-0.04, 0.12, elev) * (1.0 - smoothstep(0.72, 0.99, elev) * 0.35);
                cloudMask *= skyCloudBand;

                float3 erdtreeDir = normalize(_ErdtreeDir.xyz);
                float erdtreeDot = saturate(dot(d, erdtreeDir));
                float erdtreePulse = clamp(max(1.0, _ErdtreeGlowPulse), 1.0, 2.0);

                // Lit cloud bellies catch warm gold near Erdtree and cool silver-teal on Southern side
                half3 veilTint = lerp(_CloudVeilColor.rgb, _ErdtreeHaloColor.rgb * 0.85h, (half)pow(erdtreeDot, 2.2) * 0.68h);
                skyCol = lerp(skyCol, veilTint, (half)(cloudMask * 0.48));

                // 4. Radiant warm Erdtree atmospheric halo directly aligned with the 3D Erdtree landmark
                half erdtreeBroad = (half)pow(erdtreeDot, 3.2) * 0.30h;
                half erdtreeCore = (half)pow(erdtreeDot, 16.0) * 0.48h;
                half horizonScatter = (half)(exp(-abs(elev - 0.06) * 5.5) * pow(erdtreeDot, 1.8) * 0.36);
                skyCol += _ErdtreeHaloColor.rgb * ((erdtreeBroad + erdtreeCore + horizonScatter) * (half)erdtreePulse);

                // 5. Subtle atmospheric cool twilight breath on opposite horizon (zero moon disc!)
                half oppHaze = (half)(exp(-abs(elev - 0.08) * 4.5) * (1.0 - erdtreeDot) * 0.14);
                skyCol += half3(0.16h, 0.28h, 0.28h) * oppHaze;

                // 6. Crisp pinpoint high-altitude twilight stars in clear zenith/southern sky
                if (elev > 0.14)
                {
                    float3 starScaled = d * 175.0;
                    float3 starCell = floor(starScaled);
                    float3 starLocal = frac(starScaled) - 0.5;
                    float starVal = Hash31(starCell);
                    float starCircle = smoothstep(0.18, 0.03, length(starLocal));
                    float starPoint = step(0.994, starVal) * starCircle * smoothstep(0.14, 0.46, elev);
                    float clearMask = (1.0 - cloudMask * 0.9) * (1.0 - saturate(pow(erdtreeDot, 2.0) * 1.4));
                    float twinkle = 0.72 + 0.28 * sin(_Time.y * 1.8 + starVal * 90.0);
                    skyCol += half3(0.78h, 0.88h, 0.96h) * (half)(starPoint * clearMask * twinkle * 0.65);
                }

                // 7. Horizon mist belt softening transition into the Sea of Clouds below
                half mistBand = (half)exp(-pow((elev + 0.03) * 6.5, 2.0)) * 0.28h;
                skyCol = lerp(skyCol, _HorizonColor.rgb * 1.12h, mistBand);

                // Match Unity Skybox/Cubemap _Tint * 2.0 * _Exposure convention so ArenaWindStormController stays 100% compatible
                half3 finalCol = skyCol * (_Tint.rgb * 2.0h) * _Exposure;
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

