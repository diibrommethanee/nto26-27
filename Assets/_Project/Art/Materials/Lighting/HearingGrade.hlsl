#ifndef PROJECT_HEARING_GRADE_INCLUDED
#define PROJECT_HEARING_GRADE_INCLUDED

float _CarriageHearingWeight;
float4 _CarriageWaveShape;
half4 _CarriageWaveColor;

float HearingLuminance(float3 rgb)
{
    return dot(rgb, float3(0.2126, 0.7152, 0.0722));
}

half4 ApplyHearingGrade(half4 pixel, float2 position)
{
    float value = HearingLuminance(pixel.rgb);
    float3 ink = lerp(float3(0.60, 0.45, 0.94), float3(1.12, 0.74, 1.06),
                      smoothstep(0.02, 0.38, value));
    ink = lerp(ink, float3(1.16, 1.04, 1.13), smoothstep(0.32, 0.9, value));
    float3 graded = lerp(pixel.rgb, value * ink, 0.84);
    return half4(lerp(pixel.rgb, graded, _CarriageHearingWeight), pixel.a);
}

float4 _CarriageWaveJoints[32];
int _CarriageWaveJointCount;

float WaveDistance(float2 position, float phase)
{
    float envelope = 0.65 + 0.35 * cos(phase * 0.37);
    float roughness = smoothstep(0.12, 1.5, _CarriageWaveShape.y);
    float carrier = sin(phase + _CarriageWaveShape.w);
    float flutter = sin(phase * 3.1 + sin(position.x * 0.9) * 1.7);
    float chatter = sin(phase * 6.7 + sin(phase * 0.63) * 2.1);
    float burst = smoothstep(0.15, 0.85, 0.5 + 0.5 * sin(phase * 0.47));
    float distortion = burst * (0.48 * flutter + 0.16 * chatter);
    float center = _CarriageWaveShape.z + _CarriageWaveShape.y * envelope
                 * (carrier + roughness * distortion);
    for (int i = 0; i < _CarriageWaveJointCount; i++)
    {
        float2 joint = _CarriageWaveJoints[i].xy;
        center = lerp(joint.y, center, smoothstep(0.24, 2.0, abs(position.x - joint.x)));
    }
    return abs(position.y - center);
}

float WaveCoverage(float crest)
{
    return 1.0 - smoothstep(0.04, 0.11 + fwidth(crest), crest);
}
#endif
