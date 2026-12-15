Shader "NeoHookean/DeformationGrid"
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
                float4 grid : TEXCOORD1;
            };

            Varyings vert(float4 vertex : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.normal = UnityObjectToWorldNormal(normal);
                o.grid = float4(uv, color.r);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 网格跟随材料坐标，蓝色为固定端，橙色为加载端。
                float2 cell = abs(frac(i.grid.xy + 0.5) - 0.5);
                float2 pixels = cell / max(fwidth(i.grid.xy), 0.0001);
                float grid = 1 - smoothstep(0.35, 1.25, min(pixels.x, pixels.y));
                half3 base = lerp(half3(0.015, 0.22, 0.58), half3(0.015, 0.78, 0.67), i.grid.z);
                if (i.grid.z > 0.97) base = half3(1, 0.29, 0.055);
                // 仅选中格的两个三角形在整个面上都插值得到 1。
                if (i.grid.w > 0.999) base = half3(1, 0.74, 0.04);

                float3 n = normalize(i.normal);
                float3 v = UNITY_MATRIX_V[2].xyz;
                float3 l = _WorldSpaceLightPos0.xyz;
                float diffuse = saturate(dot(n, l));
                float rim = pow(1 - saturate(dot(n, v)), 3);
                float specular = pow(saturate(dot(n, normalize(v + l))), 28);
                half3 color = base * (0.28 + 0.72 * diffuse) + 0.32 * specular + 0.16 * rim;
                return half4(lerp(color, half3(0.78, 0.95, 1), grid * 0.55), 1);
            }
            ENDCG
        }
    }
}
