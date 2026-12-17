Shader "Gent/DeformationGrid"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 grid : TEXCOORD1;
                half2 weights : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.normal = UnityObjectToWorldNormal(normal);
                o.grid = uv;
                o.weights = color.rg;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 蓝绿为自由区，琥珀色为固定区，鼠标作用范围按实际节点权重提亮。
                half3 body = lerp(half3(0.023, 0.18, 0.46), half3(0.013, 0.65, 0.56), i.grid.z);
                body = lerp(body, half3(0.77, 1, 0.35), i.weights.x);
                body = lerp(body, half3(1, 0.39, 0.065), smoothstep(0.42, 0.58, i.weights.y));
                float3 n = normalize(i.normal);
                float3 l = _WorldSpaceLightPos0.xyz;
                float3 v = UNITY_MATRIX_V[2].xyz;
                half rim = pow(1 - saturate(dot(n, v)), 3);
                half specular = pow(saturate(dot(n, normalize(l + v))), 32);
                half3 color = body * (0.32 + 0.68 * saturate(dot(n, l))) + 0.12 * rim + 0.25 * specular;
                float2 dist = abs(frac(i.grid.xy + 0.5) - 0.5) / max(fwidth(i.grid.xy), 0.0001);
                float gridLine = 1 - smoothstep(0.25, 1.15, min(dist.x, dist.y));
                return half4(lerp(color, half3(0.86, 0.98, 1), gridLine * 0.47), 1);
            }
            ENDCG
        }
    }
}
