Shader "Vesper/NightSky"
{
    Properties
    {
        _ZenithColor("Zenith", Color) = (0.01, 0.015, 0.03, 1)
        _HorizonColor("Horizon", Color) = (0.04, 0.05, 0.07, 1)
        _GroundColor("Ground", Color) = (0.01, 0.01, 0.012, 1)
        _Exposure("Exposure", Range(0, 4)) = 1
        _StarDensity("Star Density", Range(0, 1)) = 0.4
        _StarBrightness("Star Brightness", Range(0, 8)) = 1
        [HDR] _MoonColor("Moon Color", Color) = (0.8, 0.85, 1, 1)
        _MoonSize("Moon Size", Range(0, 0.2)) = 0.03
        _MoonDirection("Moon Direction", Vector) = (0, 0.57, 0.82, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half _Exposure;
                half _StarDensity;
                half _StarBrightness;
                half4 _MoonColor;
                half _MoonSize;
                float4 _MoonDirection;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half Stars(float3 direction)
            {
                const float scale = 110.0;
                float3 p = direction * scale;
                float3 cell = floor(p);
                float3 h = Hash33(cell);
                if (h.x > _StarDensity * 0.02)
                    return 0;

                float3 star = cell + 0.3 + 0.4 * Hash33(cell + 17.0);
                float d = length(p - star);
                half size = 0.15 + 0.15 * h.y;
                half shape = saturate(1.0 - d / size);
                half twinkle = 0.75 + 0.25 * sin(_Time.y * (1.5 + h.z * 4.0) + h.y * 60.0);
                return shape * shape * (0.3 + 0.7 * h.z) * twinkle;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                half y = direction.y;

                half3 sky = y >= 0
                    ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, sqrt(saturate(y)))
                    : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 6.0));

                half horizonFade = saturate(y * 5.0);
                sky += Stars(direction) * _StarBrightness * horizonFade;

                float3 moonDirection = normalize(_MoonDirection.xyz);
                half angle = acos(clamp(dot(direction, moonDirection), -1.0, 1.0));
                half disc = 1.0 - smoothstep(_MoonSize * 0.85, _MoonSize, angle);
                half glow = exp(-angle * 14.0) * 0.12 + exp(-angle * 3.0) * 0.03;
                sky += _MoonColor.rgb * (disc * 3.0 + glow) * saturate(y * 10.0 + 0.5);

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
