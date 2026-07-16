// Unlit brain shader with the EEG heatmap projected top-down (world XZ).
// Lives in Resources so it is always included in builds.
Shader "MIRAI/BrainHeat"
{
    Properties
    {
        _HeatTex ("Heat Texture", 2D) = "black" {}
        _BaseColor ("Base Color", Color) = (0.78, 0.82, 0.90, 1)
        _HeatStrength ("Heat Strength", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _HeatTex;
            fixed4 _BaseColor;
            float _HeatStrength;
            float4 _BoundsMin;   // world-space AABB of the brain (set from code)
            float4 _BoundsSize;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wn : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = saturate((i.wpos.xz - _BoundsMin.xz) / max(_BoundsSize.xz, 0.0001));
                fixed4 heat = tex2D(_HeatTex, uv);
                // simple fake lighting so the folds read as 3D
                float light = saturate(dot(normalize(i.wn), normalize(float3(0.35, 0.8, -0.45)))) * 0.55 + 0.45;
                fixed3 col = lerp(_BaseColor.rgb, heat.rgb, _HeatStrength * heat.a);
                return fixed4(col * light, 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
