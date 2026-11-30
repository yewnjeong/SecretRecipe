// Painted title background: clouds drift left, grass sways. Same maths as living_bg() in
// UI_Editor/tools/make_title_paint_gif.py, in its 1280x720 frame pixels. Drawn from OnGUI with Graphics.DrawTexture.
Shader "Hidden/BreadPrototype/TitlePaintBg"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Sky ("Sky painted over the village", 2D) = "white" {}
        _Mask ("R sky, G grass", 2D) = "black" {}
        _T ("Time", Float) = 0
        _CloudSpeed ("Cloud speed (px/s)", Float) = 3
        _Sway ("Grass sway", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Sky, _Mask;
            float _T, _CloudSpeed, _Sway;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            static const float2 Frame = float2(1280, 720);
            float2 UV(float2 p) { return float2(p.x / Frame.x, 1 - p.y / Frame.y); }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1 - i.uv.y) * Frame; // top-left origin, frame pixels
                // grass: gusts roll across from right to left, small ripples ride on top
                float gust = pow(.5 + .5 * sin(_T * 1.1 + p.x * .006), 2.);
                float bend = sin(_T * 2.3 + p.x * .05 + p.y * .08) * .7 + sin(_T * 3.7 + p.x * .11 - p.y * .04) * .3;
                float dx = (bend * (1.4 + 2. * gust) + gust * 2.6) * _Sway * tex2D(_Mask, i.uv).g;
                float2 q = p + float2(dx, abs(dx) * .2);
                // clouds: slow slide to the left with a gentle roll (the sky texture is mirrored past its edge)
                float skyM = tex2D(_Mask, UV(q)).r;
                float2 s = float2(q.x + _CloudSpeed * _T + 2. * sin(_T * .6 + q.y * .02), q.y);
                fixed3 c = lerp(tex2D(_MainTex, UV(q)).rgb, tex2D(_Sky, UV(s)).rgb, skyM);
                // OnGUI draws straight into the gamma-space back buffer, like Unity's own GUI shader assumes
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
                #endif
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
