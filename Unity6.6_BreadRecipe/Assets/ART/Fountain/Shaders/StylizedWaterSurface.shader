// Round water surface painted like the village stream (same ripple normal and paint textures as StylizedStream),
// for fountain basins. Mesh UVs: x = around the circle (0-1), y = centre (0) to rim (1).
// Caustic light lines and ripple shadows drift slowly, a soft foam band hugs the rim, and a foam ring marks where
// falling water lands.
Shader "BreadPrototype/Stylized Water Surface"
{
    Properties
    {
        [Header(Colour)]
        _DeepColor ("Deep (centre)", Color) = (0.20, 0.62, 0.76, 1)
        _ShallowColor ("Shallow (rim)", Color) = (0.50, 0.84, 0.80, 1)
        _SkyColor ("Ripple Shadow", Color) = (0.11, 0.45, 0.60, 1)
        _SparkleColor ("Sparkle", Color) = (0.96, 1, 0.98, 1)
        _FoamColor ("Foam", Color) = (0.96, 0.99, 1, 1)
        _Alpha ("Opacity (centre)", Range(0, 1)) = 0.94
        _EdgeAlpha ("Opacity (rim)", Range(0, 1)) = 0.8

        [Header(Drift)]
        _FlowDir ("Drift Direction (XZ)", Vector) = (0.3, -1, 0, 0)
        _FlowSpeed ("Drift Speed", Float) = 0.06
        _Tiling ("Ripple Tiling (per m)", Float) = 0.45

        [Header(Paint)]
        [NoScaleOffset] _RippleNormal ("Ripple Normal", 2D) = "bump" {}
        [NoScaleOffset] _PaintTex ("Paint (R caustic, G ripple shadow, B foam)", 2D) = "black" {}
        _Distortion ("Ripple Distortion", Range(0, 0.3)) = 0.06
        _SkyTiling ("Ripple Shadow Tiling (per m)", Float) = 0.25
        _SkyStrength ("Ripple Shadow Strength", Range(0, 1)) = 0.45
        _SparkleTiling ("Sparkle Tiling (per m)", Float) = 0.3
        _SparkleAmount ("Sparkle Amount", Range(0, 1)) = 0.65
        _LightInfluence ("Sun Influence", Range(0, 1)) = 0.35

        [Header(Foam)]
        _FoamWidth ("Rim Foam Width", Range(0, 0.5)) = 0.08
        _CenterFoam ("Landing Foam (where water falls)", Range(0, 1)) = 0
        _CenterFoamRadius ("Landing Foam Radius", Range(0, 1)) = 0.42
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
                half _SkyStrength, _SparkleAmount, _LightInfluence;
                half _FoamWidth, _CenterFoam, _CenterFoamRadius;
            CBUFFER_END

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
                float2 sp = float2(dot(wp, side), dot(wp, flow));
                float t = _Time.y * _FlowSpeed;
                half r = i.uv.y;

                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, sp * _Tiling - float2(0, t)));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, sp * _Tiling * 1.37 + float2(0.31, 0.17) - float2(0.05, t * 0.63)));
                half2 distort = (n1.xy + n2.xy) * _Distortion;

                half centre = 1 - smoothstep(0.15, 1.0, r);
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, centre);

                half shade1 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SkyTiling - float2(0, t * 0.5) + distort * 0.6).g;
                half shade2 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SkyTiling * 0.61 + float2(0.37, 0.11) - float2(0, t * 0.32) - distort * 0.4).g;
                half shade = max(shade1, shade2 * 0.7);
                col = lerp(col, _SkyColor.rgb, shade * _SkyStrength);

                half s1 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SparkleTiling - float2(0, t * 0.8) + distort).r;
                half s2 = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * _SparkleTiling * 0.73 + float2(0.5, 0.21) - float2(0, t * 0.55) - distort).r;
                half sparkle = saturate(max(s1, s2 * 0.75) * _SparkleAmount * 1.4 + s1 * s2 * _SparkleAmount);
                col = lerp(col, _SparkleColor.rgb, sparkle * lerp(0.7, 1.0, centre));

                // broken foam band along the rim, and a foam ring where the curtain lands
                half foamTex = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, sp * 0.5 - float2(0, t * 0.5) + distort).b;
                half fw = max(_FoamWidth, 0.001);
                half rimFoam = smoothstep(1.0 - fw * 2.0, 1.0 - fw * 0.5, r + foamTex * fw) * step(0.002, _FoamWidth);
                half landing = _CenterFoam * smoothstep(0.06, 0.0, abs(r - _CenterFoamRadius) - foamTex * 0.04);
                half foam = saturate(rimFoam + landing);
                col = lerp(col, _FoamColor.rgb, foam * 0.85);

                Light sun = GetMainLight();
                col *= lerp(1.0.xxx, sun.color * 0.85 + 0.15, _LightInfluence);
                col = MixFog(col, i.fog);

                half alpha = lerp(_EdgeAlpha, _Alpha, centre);
                alpha = saturate(max(alpha, max(sparkle, foam)));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
