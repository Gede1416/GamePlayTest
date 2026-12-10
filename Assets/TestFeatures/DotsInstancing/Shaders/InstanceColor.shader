Shader "DotsInstancing/InstanceColor"
{
    Properties { _Tint ("Tint", Color) = (0.25,0.8,0.9,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END
            #if defined(UNITY_DOTS_INSTANCING_ENABLED)
                UNITY_DOTS_INSTANCING_START(UserPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP_OVERRIDE_REQUIRED(float4x4, _Pose)
                    UNITY_DOTS_INSTANCED_PROP_OVERRIDE_REQUIRED(float4, _Tint)
                UNITY_DOTS_INSTANCING_END(UserPropertyMetadata)
            #else
                UNITY_INSTANCING_BUFFER_START(PerInstance)
                    UNITY_DEFINE_INSTANCED_PROP(float4, _TintOffset)
                UNITY_INSTANCING_BUFFER_END(PerInstance)
            #endif

            struct Vertex { float3 position : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 position : SV_POSITION; float3 color : TEXCOORD0; };
            Varyings Vert(Vertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                #if defined(UNITY_DOTS_INSTANCING_ENABLED)
                    float4x4 pose = UNITY_ACCESS_DOTS_INSTANCED_PROP(float4x4, _Pose);
                    float3 tint = UNITY_ACCESS_DOTS_INSTANCED_PROP(float4, _Tint).rgb;
                #else
                    float4x4 pose = GetObjectToWorldMatrix();
                    float3 tint = _Tint.rgb + UNITY_ACCESS_INSTANCED_PROP(PerInstance, _TintOffset).rgb;
                #endif
                Varyings o;
                o.position = TransformWorldToHClip(mul(pose, float4(v.position, 1)).xyz);
                float3 normal = normalize(mul((float3x3)pose, v.normal));
                o.color = tint * (0.45 + 0.55 * saturate(dot(normal, normalize(float3(-0.4,1,-0.6)))));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
    }
}
