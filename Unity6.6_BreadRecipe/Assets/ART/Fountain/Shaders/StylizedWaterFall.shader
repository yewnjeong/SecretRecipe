// Cartoon falling water for curtains and jets. Mesh UVs: x = around / across, y = along the flow (0 start, 1 end).
// Bright streaks slide down the sheet, it gets lighter and frothy toward the end, and fades out at the very end.
Shader "BreadPrototype/Stylized Water Fall"
{
    Properties
    {
        _Color ("Water", Color) = (0.55, 0.85, 1.00, 0.55)
        _StreakColor ("Streaks", Color) = (0.95, 1.00, 1.00, 0.95)
        _StreakCount ("Streak Count (around)", Float) = 18
        _StreakLength ("Streak Length", Float) = 3
        _Speed ("Flow Speed", Float) = 1.4
        _EndFade ("End Fade", Range(0, 0.5)) = 0.12
        _Froth ("End Froth", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _StreakColor;
                float _StreakCount, _StreakLength, _Speed, _EndFade, _Froth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            float hash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 45758.5453); }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + 1), u.x), u.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = float2(i.uv.x * _StreakCount, i.uv.y * _StreakLength - t * _Speed);
                float n = noise(p) * 0.65 + noise(p * 2.3 + 7.1) * 0.35;
                float streak = smoothstep(0.55, 0.75, n);
                half4 col = _Color;
                col = lerp(col, _StreakColor, streak);
                // Lighter and frothier toward the end of the flow.
                float froth = smoothstep(0.55, 1.0, i.uv.y) * _Froth;
                col = lerp(col, _StreakColor, froth * (0.5 + 0.5 * n));
                // Soft fade at the start and the end.
                col.a *= smoothstep(0.0, 0.06, i.uv.y) * smoothstep(1.0, 1.0 - _EndFade, i.uv.y);
                return col;
            }
            ENDHLSL
        }
    }
}
