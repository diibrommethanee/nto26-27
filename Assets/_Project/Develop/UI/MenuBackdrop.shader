Shader "Lumimoth/Menu Backdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [NoScaleOffset] _StarTex ("Star Sprite Sheet", 2D) = "white" {}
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

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Pixel { float4 position : SV_POSITION; float4 screen : TEXCOORD0; float2 uv : TEXCOORD1; fixed4 tint : COLOR; };
            float _Clock, _StarIntensity, _StarAspect, _Scenery;
            float4 _CandleLight;
            sampler2D _MainTex, _StarTex;
            float4 _StarUV, _StarTex_TexelSize;

            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = UnityObjectToClipPos(v.position);
                o.screen = ComputeScreenPos(o.position);
                o.uv = v.uv;
                o.tint = v.color;
                return o;
            }

            float hash(float2 p)
            {
                float3 v = frac(p.xyx * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float3 stars(float2 p, float density, float layerPhase)
            {
                p *= density;
                float2 cell = floor(p);
                float seed = hash(cell);
                float2 center = .22 + .56 * float2(seed, hash(cell + 19));
                float phase = seed * 6.283185 + layerPhase;
                float beat = _Clock * lerp(.78, 1.25, seed) + phase;
                center += lerp(.62, 1.0, seed) * float2(.096 * sin(beat), .072 * cos(beat + .35 * sin(phase)));
                float height = lerp(.085, .17, seed);
                float2 local = (frac(p) - center) / (height * float2(_StarAspect, 1)) + .5;
                float2 inset = .5 * _StarTex_TexelSize.xy;
                float2 uv = lerp(_StarUV.xy + inset, _StarUV.zw - inset, saturate(local));
                fixed4 star = tex2D(_StarTex, uv);
                float inBounds = all(local >= 0) && all(local <= 1);
                float glint = smoothstep(.55, 1, sin(beat));
                float shimmer = .72 + .28 * glint;
                return star.rgb * star.a * inBounds * shimmer * smoothstep(.64, .9, seed);
            }

            fixed4 frag(Pixel i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (uv - .5) * float2(aspect, 1);
                fixed4 color = tex2D(_MainTex, i.uv) * i.tint;
                float2 wick = (uv - _CandleLight.xy) * float2(aspect, 1);
                float flicker = .93 + .04 * sin(_Clock * 7.1) + .03 * sin(_Clock * 12.7);
                float glow = exp(-24 * dot(wick, wick)) * _CandleLight.z * flicker;
                float2 pool = (wick + float2(0, .12)) * float2(.85, 2.4);
                float reflection = exp(-20 * dot(pool, pool)) * glow;
                float vignette = smoothstep(.25, 1.12, length((uv - .5) * float2(1.7, 1.28)));
                float3 shadows = lerp(float3(.64, .67, .78), float3(.37, .39, .51), _Scenery);
                float3 light = float3(1, .53, .22);
                float2 contact = (wick + float2(-.017, .146)) * float2(12, 48);
                float contactShadow = exp(-dot(contact, contact)) * _CandleLight.z;
                float3 starlight = 0;
                if (_Scenery < .5)
                    starlight = (stars(p, 7, 0) + .48 * stars(p + 11, 10, 2.4)) * _StarIntensity * .68;
                color.rgb = saturate(color.rgb * (shadows * (1 - .5 * vignette) + light * glow)
                    + light * (.11 * glow + .08 * reflection) + starlight);
                color.rgb *= 1 - .24 * contactShadow;
                return color;
            }
            ENDCG
        }
    }
}
