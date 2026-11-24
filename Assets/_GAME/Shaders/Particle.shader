Shader "Vesper/Particle"
{
    Properties
    {
        _Ambient("Ambient", Range(0, 8)) = 2.2
        _Beam("Beam", Range(0, 8)) = 1.5
        _Reach("Reach", Float) = 12
        _NearFade("Near Fade", Float) = 0.6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Particle"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VesperBeam.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Ambient;
                float _Beam;
                float _Reach;
                float _NearFade;
            CBUFFER_END

            half4 _VesperGroundFogColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                float distance = length(world - GetCameraPositionWS());
                half fade = saturate((distance - 0.25) / _NearFade) * saturate((_Reach - distance) / (_Reach * 0.3));
                float3 light = _VesperGroundFogColor.rgb * _Ambient + VesperBeam(world) * _Beam + VesperLamps(world) * 0.4;
                output.color = half4(input.color.rgb * light, input.color.a * fade);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half d = length(input.uv - 0.5) * 2.0;
                half shape = saturate(1.0 - d);
                half alpha = input.color.a * saturate(shape * 1.8) * shape;
                return half4(MixFog(input.color.rgb, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
