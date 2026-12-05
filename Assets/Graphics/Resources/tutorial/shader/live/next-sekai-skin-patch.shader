// Draws a resource pack's note art over its region of the dynamic-stage skin atlas (NextSekaiSkinPatch), replacing
// what was there. _Source is the art's rectangle in texture coordinates (min x, min y, max x, max y); the quad reaches
// past it into the region's gutter, where the art's nearest edge pixel is written at alpha 0, as the atlas generator
// does, so filtering at the edge never pulls in another colour.
Shader "Sekai/NextSekai/SkinPatch"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Source ("Source Rect", Vector) = (0, 0, 1, 1)
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Source;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 halfTexel = _MainTex_TexelSize.xy * 0.5;
                float2 uv = clamp(i.texcoord, _Source.xy + halfTexel, _Source.zw - halfTexel);
                fixed4 color = tex2D(_MainTex, uv);
                bool inside = all(i.texcoord >= _Source.xy) && all(i.texcoord <= _Source.zw);
                color.a = inside ? color.a : 0;
                return color;
            }
            ENDCG
        }
    }
}
