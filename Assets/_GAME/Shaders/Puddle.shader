Shader "Vesper/Puddle"
{
    Properties
    {
        _BaseColor("Color", Color) = (0.02, 0.024, 0.03, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.93
        _RippleScale("Ripple Scale", Float) = 5
        _RippleStrength("Ripple Strength", Range(0, 0.2)) = 0.025
        _Reflect("Reflect", Range(0, 4)) = 1.3
        _Opacity("Opacity", Range(0, 1)) = 0.82
        _AmbientReflect("Ambient Reflect", Range(0, 2)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
            float _RippleScale;
            float _RippleStrength;
            half _Reflect;
            half _Opacity;
            half _AmbientReflect;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            half fogFactor : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURECUBE(_VesperPuddleCube);
            SAMPLER(sampler_VesperPuddleCube);
            TEXTURECUBE(_VesperPuddleCubePrevious);
            float _VesperPuddleWeight;
            float _VesperPuddleBlend;

            float2 Ripple(float2 p, float t)
            {
                float2 d1 = float2(0.8, 0.6);
                float2 d2 = float2(-0.5, 0.87);
                float2 d3 = float2(0.2, -0.98);
                float2 g = d1 * cos(dot(p, d1) + t * 1.3);
                g += d2 * cos(dot(p, d2) * 1.9 - t * 1.7) * 0.7;
                g += d3 * cos(dot(p, d3) * 3.3 + t * 2.3) * 0.4;
                return g;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 normal = normalize(input.normalWS);
                float flatness = saturate(normal.y * 4.0 - 3.0);
                float2 ripple = Ripple(input.positionWS.xz * _RippleScale, _Time.y) * _RippleStrength * flatness;
                normal = normalize(normal + float3(ripple.x, 0, ripple.y));
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normal;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(normal);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = _BaseColor.rgb;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half weight = saturate(_VesperPuddleWeight) * flatness;
                float3 r = reflect(-view, normal);
                r.y = lerp(r.y, abs(r.y), flatness);
                half3 now = SAMPLE_TEXTURECUBE_LOD(_VesperPuddleCube, sampler_VesperPuddleCube, r, 0).rgb;
                half3 before = SAMPLE_TEXTURECUBE_LOD(_VesperPuddleCubePrevious, sampler_VesperPuddleCube, r, 0).rgb;
                half fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(normal, view)), 4.0);
                surface.emission = (lerp(before, now, saturate(_VesperPuddleBlend)) * _Reflect + SampleSH(half3(0, 1, 0)) * _AmbientReflect) * (fresnel * weight);
                surface.occlusion = 1 - 0.8 * weight;

                half4 color = UniversalFragmentPBR(data, surface);
                half alpha = lerp(1.0, _Opacity + (1.0 - _Opacity) * fresnel, flatness);
                half clear = ComputeFogIntensity(input.fogFactor);
                return half4(lerp(unity_FogColor.rgb * alpha, color.rgb, clear), alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
