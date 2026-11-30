// Day sky for the village (URP skybox).
// Blue zenith fading to a pale haze at the horizon, soft natural cumulus (wispy edges, sunlit
// tops and blue-grey thick parts from a short light march), faint wisps and a hazy cloud bank
// resting on the horizon.
// The sun disc and glow follow the main light like Skybox/Procedural.
Shader "BreadPrototype/AnimeSky"
{
    Properties
    {
        [Header(Sky)]
        _ZenithColor ("Zenith", Color) = (0.13, 0.50, 0.93, 1)
        _MidColor ("Middle", Color) = (0.36, 0.70, 0.97, 1)
        _HorizonColor ("Horizon Haze", Color) = (0.80, 0.93, 0.98, 1)
        _GroundColor ("Below Horizon", Color) = (0.74, 0.88, 0.94, 1)
        _Exposure ("Exposure", Range(0.2, 3)) = 1.0

        [Header(Sun)]
        _SunColor ("Sun", Color) = (1, 0.97, 0.88, 1)
        _SunSize ("Sun Size", Range(0, 0.2)) = 0.04
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.6

        [Header(Clouds)]
        _CloudColor ("Lit", Color) = (1, 1, 1, 1)
        _CloudShadow ("Shadow", Color) = (0.72, 0.79, 0.88, 1)
        _CloudScale ("Scale", Float) = 2.2
        _Coverage ("Coverage", Range(0, 1)) = 0.55
        _Softness ("Edge Softness", Range(0.01, 0.4)) = 0.16
        _Density ("Shadow Density", Range(0, 3)) = 1.2
        _CloudSpeed ("Drift Speed", Float) = 0.012
        _Churn ("Shape Change", Range(0, 20)) = 6
        _HorizonBank ("Horizon Bank", Range(0, 1)) = 0.8
        _Wisps ("Wisps", Range(0, 1)) = 0.5

        [Header(Night)]
        _Stars ("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _MidColor, _HorizonColor, _GroundColor, _SunColor, _CloudColor, _CloudShadow;
                half _Exposure, _SunSize, _SunGlow, _Coverage, _Softness, _Density, _HorizonBank, _Wisps, _Stars;
                float _CloudScale, _CloudSpeed, _Churn;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    s += a * Noise(p);
                    p = p * 2.03 + float2(17.1, 9.7);
                    a *= 0.5;
                }
                return s / 0.96875;
            }

            // distance to the nearest jittered cell point (Worley F1)
            float Cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float best = 1.0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 r = o + float2(Hash(i + o), Hash(i + o + 19.7)) - f;
                    best = min(best, dot(r, r));
                }
                return sqrt(best);
            }

            // cumulus: a soft large-scale body, round billows (inverted cells) on top, and fine noise
            // eating into it so the outline frays like real cloud instead of a cut-out shape
            // the billows and frayed edges slide a little against the body, so clouds slowly churn
            // and change shape while they drift instead of moving as rigid stamps
            float Cloud(float2 p)
            {
                float e = _Time.y * _CloudSpeed * _Churn;
                p += (float2(Noise(p * 0.5 + 3.1 + e * 0.6), Noise(p * 0.5 + 7.7 - e * 0.5)) - 0.5) * 0.45;
                float body = Fbm(p * 0.55);
                float billow = (1.0 - Cells(p * 1.6 + float2(e, -e * 0.4))) * 0.6 + (1.0 - Cells(p * 3.4 + 4.3 - float2(e * 1.7, e))) * 0.28 + (1.0 - Cells(p * 7.1 + 9.1 + e * 2.6)) * 0.12;
                float fray = Fbm(p * 4.3 + 21.0 + float2(-e * 3.0, e * 2.0));
                return body * 0.6 + billow * 0.34 + (fray - 0.5) * 0.12;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;

                // gradient: deep blue overhead, lighter in the middle, milky haze at the horizon
                half3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.28, y));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.22, 0.95, y));
                sky = lerp(sky, _GroundColor.rgb, smoothstep(0.0, -0.08, y));

                // sun
                float3 sunDir = normalize(_MainLightPosition.xyz);
                float c = saturate(dot(dir, sunDir));
                half sunDisc = smoothstep(1.0 - _SunSize * 0.05, 1.0 - _SunSize * 0.04, c);
                half glow = pow(c, 12.0) * 0.35 + pow(c, 90.0) * 0.6;
                sky += _SunColor.rgb * glow * _SunGlow;

                // twinkling stars on a lat-long grid, one candidate per cell (night only)
                if (_Stars > 0.001)
                {
                    float2 g = float2(atan2(dir.z, dir.x), asin(clamp(y, -1.0, 1.0))) * 70.0;
                    float2 ci = floor(g), cf = frac(g);
                    float pick = Hash(ci);
                    float2 at = float2(Hash(ci + 3.1), Hash(ci + 7.3)) * 0.7 + 0.15;
                    half star = step(0.9, pick) * smoothstep(0.09, 0.0, length(cf - at));
                    star *= 0.55 + 0.45 * sin(_Time.y * (1.5 + pick * 3.0) + pick * 60.0);
                    sky += star * _Stars * smoothstep(0.03, 0.25, y) * half3(1.0, 0.95, 0.85) * 1.6;
                }

                // clouds on a curved plane above the camera
                float h = max(y + 0.22, 0.05);
                float2 uv = dir.xz / h * _CloudScale;
                float t = _Time.y * _CloudSpeed;
                uv += float2(t, t * 0.35) * 10.0;

                float clump = smoothstep(0.35, 0.7, Fbm(uv * 0.18 + 40.0));          // clear gaps between groups
                float nearHorizon = 1.0 - smoothstep(0.04, 0.6, y);
                float cover = lerp(0.66, 0.5, saturate(clump * 0.75 + nearHorizon * 0.55)) + (0.5 - _Coverage) * 0.5;
                float d = Cloud(uv);
                half alpha = smoothstep(cover - 0.03, cover + _Softness, d);
                alpha = alpha * alpha * (3.0 - 2.0 * alpha) * smoothstep(0.0, 0.06, y);
                half dens = saturate((d - cover) / 0.3);

                // short march towards the sun: cloud between this point and the sun shades it
                float2 toSun = normalize(sunDir.xz + 1e-4) * 0.07;
                float depth = 0.0;
                for (int k = 1; k <= 3; k++)
                    depth += saturate((Cloud(uv + toSun * k) - cover) / 0.3);
                half lit = exp(-depth * _Density);
                half3 cloud = lerp(_CloudShadow.rgb, _CloudColor.rgb, lit);
                cloud *= lerp(1.0, 0.9, dens);                                          // dense cores a little greyer
                cloud = lerp(cloud, sky, (1.0 - dens) * 0.25);                          // thin edges let the blue through
                cloud += _SunColor.rgb * pow(c, 5.0) * 0.3 * (1.0 - dens);             // bright rim towards the sun

                // fluffy bank resting on the horizon
                float bankTop = 0.07 + (Fbm(float2(atan2(dir.z, dir.x) * 5.0, 1.3)) - 0.5) * 0.09
                              + (Noise(float2(atan2(dir.z, dir.x) * 22.0, 4.1)) - 0.5) * 0.025;
                half bank = smoothstep(bankTop + 0.02, bankTop - 0.035, y) * smoothstep(-0.03, 0.01, y) * _HorizonBank;
                half3 bankCol = lerp(_CloudShadow.rgb, _CloudColor.rgb, saturate((bankTop - y) * 6.0 + 0.45));
                bankCol = lerp(bankCol, _HorizonColor.rgb, 0.3);

                // long thin wisps across the middle of the sky
                float2 wu = float2(uv.x * 0.35 + uv.y * 0.2, uv.y * 3.5 - uv.x * 0.6);
                half wisp = smoothstep(0.6, 0.8, Fbm(wu * 0.5 + 90.0)) * smoothstep(0.08, 0.3, y) * (1.0 - smoothstep(0.55, 0.9, y));
                sky = lerp(sky, _CloudColor.rgb, wisp * 0.3 * _Wisps * (1.0 - alpha));

                // far clouds melt into the haze
                cloud = lerp(cloud, _HorizonColor.rgb, nearHorizon * 0.35);
                sky = lerp(sky, cloud, alpha);
                sky = lerp(sky, bankCol, bank * (1.0 - alpha * 0.5));
                sky = lerp(sky, _SunColor.rgb * 1.6, sunDisc * (1.0 - alpha) * (1.0 - bank));

                return half4(sky * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
