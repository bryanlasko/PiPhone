// The phone's body: each corner's own color (the model's, dyed), lit the way Minecraft lights items and mobs (two
// fixed lights from above, 40% light everywhere), both sides drawn as the game does (entityCutoutNoCull). Colors are
// the game's (gamma); turned to linear at the end when the project is in linear color space.
Shader "PiPhone/Body"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 pos : POSITION; float3 normal : NORMAL; float4 col : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float4 col : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.col = v.col;
                return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                // Minecraft's two lights (Lighting.DIFFUSE_LIGHT_0 and _1), z turned round for Unity
                float3 l0 = normalize(float3(0.2, 1.0, 0.7)), l1 = normalize(float3(-0.2, 1.0, -0.7));
                float3 n = normalize(i.n);
                float light = min(1.0, (max(0.0, dot(l0, n)) + max(0.0, dot(l1, n))) * 0.6 + 0.4);
                float3 c = i.col.rgb * light;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
                #endif
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
