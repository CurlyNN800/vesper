Shader "Vesper/GroundFog"
{
    Properties
    {
        _NoiseTex("Noise", 2D) = "white" {}
        _Scale("World Scale", Float) = 0.035
        _Wind("Wind", Vector) = (0.6, 0.25, 0, 0)
        _Opacity("Opacity", Range(0, 1)) = 0.5
        _SoftDepth("Soft Depth", Float) = 1.2
        _NearFade("Near Fade", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GroundFog"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float _Scale;
                float4 _Wind;
                half _Opacity;
                float _SoftDepth;
                float _NearFade;
            CBUFFER_END

            half4 _VesperGroundFogColor;
            half _VesperGroundFog;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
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
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 p = input.positionWS.xz * _Scale;
                float t = _Time.y;
                half a1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p + _Wind.xy * t * 0.02).r;
                half a2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 2.3 - _Wind.yx * t * 0.035 + 0.37).r;
                half density = saturate(a1 * (0.55 + a2 * 0.9));

                half edge = saturate((1.0 - abs(input.uv.x)) * 6.0) * saturate(input.uv.y);

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragDepth = input.screenPos.w;
                half soft = saturate((sceneDepth - fragDepth) / _SoftDepth);
                half nearFade = saturate((fragDepth - 0.8) / _NearFade);

                half alpha = density * _Opacity * _VesperGroundFog * edge * soft * nearFade;
                half3 color = MixFog(_VesperGroundFogColor.rgb, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
