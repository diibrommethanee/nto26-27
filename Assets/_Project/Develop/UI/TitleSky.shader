Shader "Lumimoth/Title Sky"
{
    Properties
    {
        _Chapter ("Moonlight", Range(0,1)) = 0
        _Modal ("Settings veil", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct F { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; fixed4 color : COLOR; };
            float _Chapter, _Clock, _Modal;
            F vert(V v) {
                F o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.color = v.color;
                return o;
            }
            float noise(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))) * 43758.5453); }
            fixed4 frag(F i) : SV_Target {
                float2 uv = i.screen.xy / i.screen.w;
                float2 p = (uv - .5) * float2(_ScreenParams.x / _ScreenParams.y,1);
                float r = length(p);
                float3 night = float3(.021,.026,.076);
                float3 halo = lerp(float3(.28,.105,.061),float3(.115,.09,.24),_Chapter);
                float3 sky = night + halo * exp(-4.3*r);
                float2 grid = (p + float2(.004,.002)*_Clock)*36;
                float seed = noise(floor(grid));
                float2 delta = frac(grid) - (.18 + .64 * float2(seed,noise(floor(grid)+7)));
                float dust = exp(-210*dot(delta,delta)) * smoothstep(.83,.99,seed);
                sky += dust * (.35+.18*sin(_Clock*1.6+seed*90)) * float3(1,.83,.62);
                float radius = lerp(.286,.345,_Chapter);
                float arc = exp(-650*abs(r-radius)) + .45*exp(-770*abs(r-radius-.009));
                float phase = atan2(p.y,p.x) * 2 + _Clock*.18;
                sky += arc * (.1+.12*cos(phase)) * float3(.95,.71,.46);
                float band = p.y - .23*p.x - .028*sin(6*p.x+_Clock*.27);
                sky += .042 * exp(-14*abs(band)) * float3(.62,.54,1);
                sky += (noise(floor(uv*_ScreenParams.xy))-.5)/255;
                float shade = smoothstep(.12,.95,r);
                return fixed4(lerp(sky,float3(.026,.019,.058),_Modal),
                    lerp(1, .48+.34*shade, _Modal)*i.color.a);
            }
            ENDCG
        }
    }
}
