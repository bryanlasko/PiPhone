// What the phone's screen is drawn with (Gui.cs): a picture times a color, see-through blended, in the game's own
// (gamma) colors. Colors come in texture coordinates, not as vertex colors, so Unity never converts them.
Shader "PiPhone/Gui"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Text ("Text (alpha only)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Text;
            struct appdata { float4 pos : POSITION; float2 uv : TEXCOORD0; float3 rgb : TEXCOORD1; float2 a : TEXCOORD2; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                o.col = float4(v.rgb, v.a.x);
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                if (_Text > 0.5) t = float4(1, 1, 1, t.a);
                return t * i.col;
            }
            ENDCG
        }
    }
}
