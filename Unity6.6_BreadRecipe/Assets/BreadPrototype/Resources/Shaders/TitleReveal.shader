// A picture written on from the left, with a slanted soft edge: chalk or pen strokes on the title.
// Same as written() in UI_Editor/tools/make_title_paint_gif.py. Drawn from OnGUI with Graphics.DrawTexture.
Shader "Hidden/BreadPrototype/TitleReveal"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Edge ("Revealed share at the bottom", Float) = 1
        _Slant ("Extra share revealed at the top", Float) = .18
        _Soft ("Edge softness (share of width)", Float) = .01
        _Alpha ("Alpha", Float) = 1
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

            sampler2D _MainTex;
            float _Edge, _Slant, _Soft, _Alpha;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float boundary = _Edge + _Slant * i.uv.y; // uv.y = 1 at the top
                c.a *= saturate((boundary - i.uv.x) / max(_Soft, 1e-4) + .5) * _Alpha;
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = LinearToGammaSpace(c.rgb);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
