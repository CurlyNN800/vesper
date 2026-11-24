#ifndef VESPER_BEAM_INCLUDED
#define VESPER_BEAM_INCLUDED

#define VESPER_MAX_LAMPS 6

float4 _VesperBeamPosition;
float4 _VesperBeamDirection;
float4 _VesperBeamColor;
float4 _VesperLampPosition[VESPER_MAX_LAMPS];
float4 _VesperLampColor[VESPER_MAX_LAMPS];
float _VesperLampCount;

float3 VesperBeam(float3 positionWS)
{
    float3 delta = positionWS - _VesperBeamPosition.xyz;
    float d2 = max(dot(delta, delta), 0.01);
    float d = sqrt(d2);
    float angle = dot(delta / d, _VesperBeamDirection.xyz);
    float cone = saturate((angle - _VesperBeamDirection.w) * _VesperBeamColor.w);
    float window = saturate(1.0 - d * _VesperBeamPosition.w);
    return _VesperBeamColor.rgb * (cone * cone * window * window / (1.0 + d2 * 0.04));
}

float3 VesperLamps(float3 positionWS)
{
    float3 sum = 0;
    int count = (int)_VesperLampCount;
    for (int i = 0; i < count; i++)
    {
        float3 delta = positionWS - _VesperLampPosition[i].xyz;
        float d2 = dot(delta, delta);
        float window = saturate(1.0 - d2 * _VesperLampPosition[i].w);
        sum += _VesperLampColor[i].rgb * (window * window / (0.35 + d2));
    }
    return sum;
}

#endif
