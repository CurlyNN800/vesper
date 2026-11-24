Shader "Vesper/MetroFog"
{
    Properties
    {
        [NoScaleOffset] _Noise("Noise", 3D) = "white" {}
        _Density("Density", Range(0, 0.2)) = 0.03
        _Scale("Noise Scale", Float) = 0.16
        _Wind("Wind", Vector) = (0.12, 0.02, 0.08, 0)
        _Reach("Reach", Float) = 28
        _Ambient("Ambient", Range(0, 4)) = 0.6
        _Beam("Beam", Range(0, 8)) = 1.6
        _Lamps("Lamps", Range(0, 8)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-30" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "MetroFog"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "VesperBeam.hlsl"

            #define STEPS 14

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float _Density;
                float _Scale;
                float4 _Wind;
                float _Reach;
                float _Ambient;
                float _Beam;
                float _Lamps;
            CBUFFER_END

            half4 _VesperGroundFogColor;
            float4 _VesperMetroFogOffset;
            float _VesperMetroFogWeight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(input.positionWS - eye);
                float2 uv = input.screenPos.xy / input.screenPos.w;
                float depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float facing = max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.05);
                float reach = min(depth / facing, _Reach);
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);

                float3 light = 0;
                float transmittance = 1;
                float3 drift = _Wind.xyz * _Time.y - _VesperMetroFogOffset.xyz;
                float previous = 0;
                [loop]
                for (int i = 0; i < STEPS; i++)
                {
                    float end = (i + 1.0) / STEPS;
                    end = end * end * reach;
                    float span = end - previous;
                    float3 p = eye + ray * (previous + span * (0.35 + 0.3 * jitter));
                    previous = end;

                    float n = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, (p + drift) * _Scale, 0).r;
                    float fadeFar = saturate((_Reach - end) / (_Reach * 0.35));
                    float sigma = _Density * (0.25 + 1.5 * n * n) * _VesperMetroFogWeight * lerp(0.35, 1, fadeFar);
                    float absorb = exp(-sigma * span);
                    float3 source = _VesperGroundFogColor.rgb * _Ambient + VesperBeam(p) * _Beam + VesperLamps(p) * _Lamps;
                    light += source * (transmittance * (1 - absorb));
                    transmittance *= absorb;
                }

                return half4(light, transmittance);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
