// 兜底材质用的 shader：放在 Resources 里，打包时一定会被包含，不会被裁剪。
// 作用：真机上 Shader.Find("Unlit/Texture") 可能返回 null（shader 被 strip），
// 那时地面会变成洋红色并抛 ArgumentNullException，导致整个场景和 UI 都建不出来。
Shader "Campus/Flat"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Back
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed shade : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                // 不用真实灯光：按法线朝上程度做个假明暗，楼体侧面略暗，顶面最亮
                float ny = normalize(UnityObjectToWorldNormal(v.normal)).y;
                o.shade = 0.50 + 0.50 * saturate(ny);   // 顶面 1.0（地面贴图不变色），立面 0.5，体积感够看
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                c.rgb *= i.shade;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
