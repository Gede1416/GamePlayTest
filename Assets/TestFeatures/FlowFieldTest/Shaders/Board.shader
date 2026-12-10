Shader "FlowFieldTest/Board"
{
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 pos : POSITION; fixed4 color : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel p;
                p.pos = UnityObjectToClipPos(v.pos);
                p.color = v.color;
                return p;
            }
            fixed4 frag(Pixel p) : SV_Target { return p.color; }
            ENDCG
        }
    }
}
