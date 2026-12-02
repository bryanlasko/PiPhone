// The phone's display: the screen's picture, glowing (no light or shade on it), as the game draws it at full light.
// The picture holds the game's (gamma) colors; turned to linear at the end in a linear-color project.
Shader "PiPhone/Screen"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "black" {}
        _FlipY ("Flip upside down", Float) = 0
        _Tint ("Tint (the flat phone's case)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _FlipY;
            float4 _Tint;
            struct appdata { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = float2(v.uv.x, _FlipY > 0.5 ? 1 - v.uv.y : v.uv.y);
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                c.rgb *= _Tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = GammaToLinearSpace(c.rgb);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
