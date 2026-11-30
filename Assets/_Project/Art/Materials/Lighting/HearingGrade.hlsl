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
    float3 graded = lerp(pixel.rgb, value * ink, 0.34) * 0.94;
    return half4(lerp(pixel.rgb, graded, _CarriageHearingWeight), pixel.a);
}

float4 _CarriageWaveJoints[32];
int _CarriageWaveJointCount;

float ClampWaveToJoints(float x, float center)
{
    for (int i = 0; i < _CarriageWaveJointCount; i++)
    {
        float2 joint = _CarriageWaveJoints[i].xy;
        center = lerp(joint.y, center, smoothstep(0.24, 2.0, abs(x - joint.x)));
    }
    return center;
}

float WaveDistance(float2 position)
{
    float time = _CarriageWaveShape.x * 0.72;
    float phase = position.x * 1.4;
    float envelope = (0.78 + 0.17 * cos(phase * 0.37)) * (0.85 + 0.15 * sin(time * 1.4));
    float roughness = smoothstep(0.35, 1.7, _CarriageWaveShape.y);
    float drift = 0.16 * sin(position.x * 0.8);
    float carrier = sin(phase + _CarriageWaveShape.w + drift);
    float flutter = sin(phase * 2.1) * cos(time * 1.3);
    float chatter = sin(phase * 3.4) * sin(time * 1.6);
    float distortion = 0.17 * flutter + 0.035 * chatter;
    float center = _CarriageWaveShape.z + _CarriageWaveShape.y * envelope
                 * (carrier + roughness * distortion);
    return abs(position.y - ClampWaveToJoints(position.x, center));
}

float WaveCoverage(float crest)
{
    return 1.0 - smoothstep(0.04, 0.11 + fwidth(crest), crest);
}
half3 HearingWaveInk()
{
    return lerp(_CarriageWaveColor.rgb, half3(0.37, 0.66, 1.0), 0.55);
}

float HearingWaveOpacity(float2 position, float crest)
{
    float strength = saturate(_CarriageWaveColor.a);
    float time = _CarriageWaveShape.x * 0.72;
    float echoes = 0.0;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        // Each packet stays centered at a fixed place in the carriage.
        float cellWidth = 4.2 + i * 0.9;
        float cellPosition = (position.x + i * 1.73) / cellWidth;
        float cell = floor(cellPosition);
        float local = frac(cellPosition) - 0.5;
        float seed = frac(sin(cell * 73.17 + i * 19.63) * 4375.1);
        float clock = time * (0.18 + seed * 0.24) + seed;
        float variation = frac(sin(floor(clock) * 53.13 + seed * 187.1) * 4375.1);
        float onset = 0.04 + variation * 0.25;
        float age = frac(clock) - onset;
        float pulse = smoothstep(0.0, 0.19, age) * (1.0 - smoothstep(0.20, 0.60 + variation * 0.08, age));
        float packet = 1.0 - smoothstep(0.16, 0.46 + seed * 0.03, abs(local));

        float pitch = 26.0 + i * 8.0 + variation * 12.0;
        float phase = local * pitch;
        float fundamental = sin(phase);
        float harmonic = sin(phase * 2.0) * cos(age * 9.0);
        float signal = lerp(fundamental, fundamental * 0.68 + harmonic * 0.32, seed);
        float height = (0.17 + seed * 0.28) * packet * pulse;
        if (i < 2)
            height *= lerp(1.0, 0.55, strength * (1.0 - saturate(_CarriageWaveShape.y)));
        float lane = (i - 1.5) * 1.12 + (seed - 0.5) * 0.32;
        float center = _CarriageWaveShape.z + lane + height * signal;
        float distance = abs(position.y - center);
        float aa = min(fwidth(distance), 0.08);
        float trace = 1.0 - smoothstep(0.0, 0.04 + aa, distance);
        float halo = 1.0 - smoothstep(0.01, 0.13 + aa, distance);
        float opacity = (0.64 * trace + 0.36 * halo) * packet * pulse
                      * (0.18 + variation * 0.09 + strength * 0.07);
        echoes = max(echoes, opacity);
    }
    return max(WaveCoverage(crest) * strength, echoes * _CarriageHearingWeight);
}
#endif
