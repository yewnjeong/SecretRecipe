// Title screen background: the picture with its grass swaying (white in _Mask = grass).
// Same waves as UI_Editor/title.html. Drawn from OnGUI with Graphics.DrawTexture.
Shader "Hidden/BreadPrototype/TitleGrass"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Mask ("Grass mask", 2D) = "black" {}
        _T ("Time", Float) = 0
        _Wind ("Wind", Float) = 1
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

            sampler2D _MainTex, _Mask;
            float _T, _Wind;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 v = float2(i.uv.x, 1 - i.uv.y);  // top-left origin, like the web page
                float m = tex2D(_Mask, i.uv).r;
                // a slow gust rolls across from left to right; small ripples ride on top of it
                float gust = pow(.5 + .5 * sin(_T * .8 - v.x * 5.), 3.);
                float bend = sin(_T * 2.1 + v.x * 31. + v.y * 52.) * .6 + sin(_T * 3.4 + v.x * 73. - v.y * 25.) * .25;
                float px = (bend * (1.6 + 2.2 * gust) + gust * 2.4) * _Wind * m;
                float2 o = float2(px / 1672., abs(px) * .25 / 941.);
                fixed4 c = tex2D(_MainTex, i.uv - float2(o.x, -o.y));
                c.a = 1; // vertex colour is ignored: Graphics.DrawTexture sends 0.5 grey by default
                // OnGUI draws straight into the gamma-space back buffer, like Unity's own GUI shader assumes
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = LinearToGammaSpace(c.rgb);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
