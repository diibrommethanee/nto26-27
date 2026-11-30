Shader "Train/Hearing Window Wave"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Materials/Lighting/HearingGrade.hlsl"
            struct Varyings { float4 clip : SV_POSITION; float2 world : TEXCOORD0; };
            Varyings Vert(float3 vertex : POSITION)
            {
                Varyings output;
                output.clip = TransformObjectToHClip(vertex);
                output.world = TransformObjectToWorld(vertex).xy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float phase = input.world.x * 1.4 - _CarriageWaveShape.x;
                float crest = WaveDistance(input.world, phase);
                float coverage = WaveCoverage(crest);
                return half4(_CarriageWaveColor.rgb, coverage * _CarriageWaveColor.a);
            }
            ENDHLSL
        }
    }
}
