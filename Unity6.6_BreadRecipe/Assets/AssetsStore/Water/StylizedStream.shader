// Painterly flowing stream for the village (URP).
// Texture inputs are repainted from IgniteCoders Simple Water Shader + SUIMONO 2:
//   _RippleNormal : soft ripple normal (tileable)
//   _PaintTex     : R = caustic light lines, G = ripple shadow shapes, B = foam
// Banks are computed in world space from _BankCenter / _StreamHalfWidth (keep them matching the "물길" object).
Shader "BreadPrototype/StylizedStream"
{
    Properties
    {
        [Header(Colour)]
        _DeepColor ("Deep (centre)", Color) = (0.20, 0.47, 0.86, 1)
        _ShallowColor ("Shallow (banks)", Color) = (0.56, 0.86, 0.93, 1)
        _SkyColor ("Ripple Shadow", Color) = (0.12, 0.48, 0.62, 1)
        _SparkleColor ("Sparkle", Color) = (1, 1, 0.96, 1)
        _FoamColor ("Bank Foam", Color) = (0.96, 0.99, 1, 1)
        _Alpha ("Opacity (centre)", Range(0, 1)) = 0.93
        _EdgeAlpha ("Opacity (banks)", Range(0, 1)) = 0.7

        [Header(Flow)]
        _FlowDir ("Flow Direction (XZ)", Vector) = (0, -1, 0, 0)
        _FlowSpeed ("Flow Speed", Float) = 0.45
        _Tiling ("Ripple Tiling (per m)", Float) = 0.35

        [Header(Paint)]
        [NoScaleOffset] _RippleNormal ("Ripple Normal", 2D) = "bump" {}
        [NoScaleOffset] _PaintTex ("Paint (R caustic, G ripple shadow, B foam)", 2D) = "black" {}
        _Distortion ("Ripple Distortion", Range(0, 0.3)) = 0.08
        _SkyTiling ("Ripple Shadow Tiling (per m)", Float) = 0.3
        _SkyStrength ("Ripple Shadow Strength", Range(0, 1)) = 0.5
        _SparkleTiling ("Sparkle Tiling (per m)", Float) = 0.45
        _SparkleAmount ("Sparkle Amount", Range(0, 1)) = 0.55
        _FoamWidth ("Bank Foam Width", Range(0, 0.5)) = 0
        _LightInfluence ("Sun Influence", Range(0, 1)) = 0.35

        [Header(Banks)]
        _BankWave ("Bank Wobble (m)", Range(0, 2)) = 0.9
        _BankSoftness ("Bank Softness (m)", Range(0.01, 1)) = 0.12
        _BankCenter ("Centre Line Point (world X, Z)", Vector) = (18.2, 0, 0, 0)
        _StreamHalfWidth ("Half Width (m)", Float) = 2.7

        [Header(Segment)]
        _ClipStart ("Segment Start (world X, Z, normal X, Z) - 0 = off", Vector) = (0, 0, 0, 0)
        _ClipEnd ("Segment End (world X, Z, normal X, Z) - 0 = off", Vector) = (0, 0, 0, 0)

        [Header(Width Variation)]
        _WidthVar ("Width Variation (0 = constant)", Range(0, 1)) = 0
        _WidthPeriod ("Typical Stretch Length (m)", Float) = 40
        _CalmRect ("Constant-width Area (min X, min Z, max X, max Z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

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
                half4 _DeepColor, _ShallowColor, _SkyColor, _SparkleColor, _FoamColor;
                half _Alpha, _EdgeAlpha;
                float4 _FlowDir;
                float _FlowSpeed, _Tiling;
                half _Distortion;
                float _SkyTiling, _SparkleTiling;
                half _SkyStrength, _SparkleAmount, _FoamWidth, _LightInfluence;
                float _BankWave, _BankSoftness;
                float4 _BankCenter;
                float _StreamHalfWidth;
                float4 _ClipStart, _ClipEnd;
                float _WidthVar, _WidthPeriod;
                float4 _CalmRect;
            CBUFFER_END

            // Irregular widening and narrowing: waves with unrelated lengths and directions, plus occasional
            // pools. Keep in sync with VillageVistaEditor.Ctx.WidthFactor (C#), which carves the bed to match.
            float WidthFactor(float2 wp)
            {
                if (_WidthVar <= 0) return 1;
                float2 p = wp * (40.0 / max(_WidthPeriod, 1.0));
                float w = 0.38 * sin(p.x * 0.071 + p.y * 0.043 + 0.3) + 0.27 * sin(-p.x * 0.029 + p.y * 0.117 + 2.1)
                        + 0.15 * sin(p.x * 0.173 - p.y * 0.061 + 4.4) + 0.2 * sin(p.x * 0.011 + p.y * 0.023 + 1.3);
                float pool = smoothstep(0.35, 0.8, 0.6 * sin(p.x * 0.037 - p.y * 0.089 + 5.2) + 0.4 * sin(p.x * 0.131 + p.y * 0.053 + 0.7));
                float f = w * 0.55 + pool * 0.7;
                // keep the stretch next to the village as it is, so it meets the village stream
                float2 o = max(max(_CalmRect.xy - wp, wp - _CalmRect.zw), 0);
                float calm = any(_CalmRect != 0) ? smoothstep(0.0, 15.0, length(o)) : 1.0;
                return max(0.35, 1.0 + _WidthVar * f * calm);
            }

            // 0..1 wobble along the stream; side 0/1 gets a different phase so the banks don't mirror.
            // Keep in sync with StreamBank.Inset (C#) which places rocks and grass on this line.
            float BankInset(float along, float side)
            {
                float ph = side * 2.4;
                float w = 0.5 * sin(along * 0.45 + ph) + 0.3 * sin(along * 1.13 + ph * 2.0 + 0.7) + 0.2 * sin(along * 2.71 + ph * 3.0 + 1.9);
                return saturate(w * 0.5 + 0.5);
            }

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 flow = normalize(_FlowDir.xy + 1e-5);
                float2 side = float2(-flow.y, flow.x);
                float2 wp = i.positionWS.xz;
                // a bent river is built from straight pieces cut at the joints (mitred, so no gap or overlap)
                if (any(_ClipStart.zw != 0)) clip(dot(wp - _ClipStart.xy, _ClipStart.zw));
                if (any(_ClipEnd.zw != 0)) clip(dot(_ClipEnd.xy - wp, _ClipEnd.zw));
                // stream-space coords: x across, y along the flow (texture is painted with dabs stretched across)
                float2 sp = float2(dot(wp, side), dot(wp, flow));
                float t = _Time.y * _FlowSpeed;

                // two ripple layers drifting at different speeds -> distortion
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, sp * _Tiling - float2(0, t)));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, sp * _Tiling * 1.37 + float2(0.31, 0.17) - float2(0.05, t * 0.63)));
                half2 distort = (n1.xy + n2.xy) * _Distortion;

                // natural bank, measured in world space from the material's centre line so it never depends on
                // the object transform / UVs (GPU Resident Drawer and batching change those at play time)
                float halfW = _StreamHalfWidth * WidthFactor(wp);
                float off = dot(wp - _BankCenter.xy, side);          // + = east bank for the default flow
                half across = saturate(abs(off) / halfW);           // 0 centre .. 1 straight mesh edge
                float bankSide = off > 0 ? 0.0 : 1.0;
                float inside = halfW - abs(off) - BankInset(sp.y, bankSide) * _BankWave;   // metres from the wavy bank
                clip(inside);
                half centre = smoothstep(0.0, halfW * 0.85, inside);
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, centre);

                // flat ripple shadows (cel-painted darker teal shapes) drifting with the current
                half shade1 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SkyTiling - float2(0, t * 0.5) + distort * 0.6).g;
                half shade2 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SkyTiling * 0.61 + float2(0.37, 0.11) - float2(0, t * 0.32) - distort * 0.4).g;
                half shade = max(shade1, shade2 * 0.7);
                col = lerp(col, _SkyColor.rgb, shade * _SkyStrength);

                // caustic light web: two layers of bright wavy lines sliding past each other
                half s1 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SparkleTiling - float2(0, t * 0.8) + distort).r;
                half s2 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SparkleTiling * 0.73 + float2(0.5, 0.21) - float2(0, t * 0.55) - distort).r;
                half sparkle = saturate(max(s1, s2 * 0.75) * _SparkleAmount * 1.4 + s1 * s2 * _SparkleAmount);
                col = lerp(col, _SparkleColor.rgb, sparkle * lerp(0.7, 1.0, centre));

                // broken foam line along the banks
                half foamTex = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * 0.5 - float2(0, t * 0.5) + distort).b;
                half fw = max(_FoamWidth, 0.001);
                half foam = smoothstep(1.0 - fw * 2.0, 1.0 - fw * 0.5, across + foamTex * fw) * step(0.002, _FoamWidth);
                col = lerp(col, _FoamColor.rgb, foam * 0.85);

                Light sun = GetMainLight();
                col *= lerp(1.0.xxx, sun.color * 0.85 + 0.15, _LightInfluence);
                col = MixFog(col, i.fog);

                half alpha = lerp(_EdgeAlpha, _Alpha, centre);
                alpha = saturate(max(alpha, max(sparkle, foam)));
                alpha *= smoothstep(0.0, _BankSoftness, inside);   // soft water line
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
