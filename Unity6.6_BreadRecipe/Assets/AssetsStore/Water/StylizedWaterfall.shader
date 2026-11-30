// Painterly falling water for the waterfalls around the village (URP).
// Uses the stream's textures (StylizedStream): streaks slide down the sheet fast, a foam band sits at the lip
// and a churned white skirt at the bottom; the sides fade out softly. UV: x across (0..1), y down the fall (0 top .. 1 bottom).
Shader "BreadPrototype/StylizedWaterfall"
{
    Properties
    {
        [Header(Colour)]
        _DeepColor ("Water", Color) = (0.34, 0.66, 0.9, 1)
        _LightColor ("Light Streaks", Color) = (0.86, 0.96, 1, 1)
        _FoamColor ("Foam", Color) = (0.97, 0.99, 1, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.85

        [Header(Flow)]
        _Speed ("Fall Speed", Float) = 1.4
        _StreakTiling ("Streak Tiling (across, down)", Vector) = (3, 0.6, 0, 0)
        _Streaks ("Streak Amount", Range(0, 1)) = 0.65
        _TopFoam ("Lip Foam (fraction)", Range(0, 0.3)) = 0.08
        _BottomFoam ("Bottom Foam (fraction)", Range(0, 0.5)) = 0.22
        _EdgeSoftness ("Side Softness", Range(0.01, 0.5)) = 0.18

        [NoScaleOffset] _RippleNormal ("Ripple Normal", 2D) = "bump" {}
        [NoScaleOffset] _PaintTex ("Paint (R caustic, G ripple shadow, B foam)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
            TEXTURE2D(_PaintTex);     SAMPLER(sampler_PaintTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _LightColor, _FoamColor;
                half _Alpha, _Streaks, _TopFoam, _BottomFoam, _EdgeSoftness;
                float _Speed;
                float4 _StreakTiling;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 st = float2(i.uv.x * _StreakTiling.x, i.uv.y * _StreakTiling.y);
                // water speeds up as it falls: stretch the streaks lower down
                float fall = i.uv.y * (0.6 + i.uv.y * 0.6);
                half2 wob = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, float2(st.x * 0.5, fall * 0.8 - t * 0.5))).xy * 0.06;
                half s1 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, float2(st.x + wob.x, fall * _StreakTiling.y * 1.7 - t) ).r;
                half s2 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, float2(st.x * 1.6 + 0.37 - wob.y, fall * _StreakTiling.y * 2.3 - t * 1.35)).g;
                half streak = saturate(max(s1, s2 * 0.8) * _Streaks * 1.6);
                half3 col = lerp(_DeepColor.rgb, _LightColor.rgb, streak);

                // foam at the lip and the churned bottom
                half foamTex = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, float2(st.x * 1.3, fall * 3.0 - t * 1.2) + wob).b;
                half lip = 1 - smoothstep(0, _TopFoam + 0.001, i.uv.y - foamTex * 0.04);
                half bottom = smoothstep(1 - _BottomFoam, 1, i.uv.y + foamTex * 0.12);
                half foam = saturate(max(lip, bottom));
                col = lerp(col, _FoamColor.rgb, foam);

                Light sun = GetMainLight();
                col *= lerp(1.0.xxx, sun.color * 0.85 + 0.15, 0.3);
                col = MixFog(col, i.fog);

                half side = smoothstep(0, _EdgeSoftness, i.uv.x) * smoothstep(0, _EdgeSoftness, 1 - i.uv.x);
                half alpha = saturate(lerp(_Alpha * 0.75, 1, max(streak * 0.5, foam))) * side;
                // thin, broken edges: let the foam texture nibble the sides
                alpha *= smoothstep(0.0, 0.25, side + foamTex * 0.3 - 0.15);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
