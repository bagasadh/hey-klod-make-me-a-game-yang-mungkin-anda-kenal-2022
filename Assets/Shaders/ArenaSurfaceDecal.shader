Shader "Custom/ArenaSurfaceDecal"
{
    Properties
    {
        [MainTexture] _BaseMap("Decal RGBA", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HDR] _EmissiveColor("Magma Glow HDR", Color) = (4.8, 1.35, 0.18, 1)
        _HeatGlow("Cooling Magma Factor", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-20"
        }

        Pass
        {
            Name "DecalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissiveColor;
                half  _HeatGlow;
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
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor * IN.color;
                Light mainLight = GetMainLight();
                // When _HeatGlow cools toward 0, darken glowing cracks down into charred black basalt soot!
                half crackMask = saturate((tex.r - 0.12h) * 1.35h);
                half3 cooledAlbedo = lerp(tex.rgb, half3(0.05h, 0.045h, 0.045h), crackMask * (1.0h - _HeatGlow));
                half3 lit = cooledAlbedo * (SampleSH(half3(0, 1, 0)) + mainLight.color * 0.55h);
                // Add fierce HDR molten fissure glow proportional to _HeatGlow
                lit += _EmissiveColor.rgb * (crackMask * crackMask * _HeatGlow * (0.85h + 0.15h * sin(_Time.y * 7.0)));
                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, tex.a);
            }
            ENDHLSL
        }
    }
}
