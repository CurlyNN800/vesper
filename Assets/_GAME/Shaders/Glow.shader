Shader "Vesper/Glow"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (4, 0.3, 0.2, 1)
        _Size("Size", Float) = 4
        _FogKeep("Fog Keep", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Size;
                half _FogKeep;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 toCamera = GetCameraPositionWS() - center;
                float distance = max(length(toCamera), 1e-4);
                float pull = min(_Size * 0.5, distance * 0.5);
                float shrink = (distance - pull) / distance;
                float3 pivot = center + toCamera / distance * pull;
                float3 world = pivot + (right * (input.uv.x - 0.5) + up * (input.uv.y - 0.5)) * (_Size * shrink);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half d = length(input.uv - 0.5) * 2.0;
                half core = saturate(1.0 - d);
                half glow = core * core * core + pow(core, 12.0) * 2.0;
                half visibility = lerp(ComputeFogIntensity(input.fogFactor), 1.0, _FogKeep);
                return half4(_Color.rgb * glow * visibility, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
