Shader "Train/Locked Carriage Veil"
{
    Properties { [HideInInspector] _RendererColor ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; float alpha : TEXCOORD2; };
            float4 _RendererColor;
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.alpha = v.color.a * _RendererColor.a;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            // Overlapping domes share a silhouette; the small smooth union rounds their joins.
            float cloudDistance(float2 p, float seed)
            {
                float cell = floor(p.x);
                float dist = 10;
                [unroll] for (int offset = -1; offset <= 1; offset++)
                {
                    float id = cell + offset;
                    float2 random = float2(hash(float2(id, seed)), hash(float2(seed, id + 7)));
                    float2 center = float2(id + .5 + (random.x - .5) * .35, (random.y - .5) * .48);
                    float d = length((p - center) * float2(1, 1.12)) - (.64 + .23 * random.x);
                    float join = max(.12 - abs(d - dist), 0);
                    dist = min(dist, d) - join * join / .48;
                }
                return min(dist, p.y + .12);
            }

            void paintBank(inout float3 color, float d, float3 body, float3 rim)
            {
                float aa = max(fwidth(d), .008);
                float cover = 1 - smoothstep(-aa, aa, d);
                float light = smoothstep(-.24, -.045, d) * (1 - smoothstep(-.045, 0, d));
                color = lerp(color, lerp(body, rim, light * .75), cover);
            }

            // A curled smoke stroke pinches into a tail above a tilted ember.
            float mysteryMark(float2 p)
            {
                float2 q = p - float2(0,.16);
                float angle = atan2(q.y, q.x);
                float arc = abs(length(q) - .28) - .054;
                float hook = max(arc, -max(q.y + .015, q.x));
                float2 tail = p - float2(.19,-.052);
                float2 axis = float2(-.19,-.19);
                float along = saturate(dot(tail,axis) / dot(axis,axis));
                float stem = length(tail - along*axis) - lerp(.054,.025,along);
                float dotShape = abs(p.x+.012)*.83 + abs(p.y+.40) - .068;
                float d = min(min(hook,stem),dotShape);
                return 1-smoothstep(-.008,.008+fwidth(d),d+.006*sin(5*angle));
            }
            half4 frag(Output i) : SV_Target
            {
                float t = _Time.y * .042;
                float x = i.world.x;
                float retreat = (1 - i.alpha) * 1.35;
                float y = i.uv.y + retreat;
                float back = cloudDistance(float2(x * .54 + t, (y - .62) * 3.8), 13);
                float mid = cloudDistance(float2(x * .71 - t * .73, (y - .39) * 4.2), 41);
                float front = cloudDistance(float2(x * .46 + t * .55, (y - .17) * 3.4), 79);
                float3 color = float3(.20, .16, .24);
                paintBank(color, back, float3(.25,.20,.30), float3(.51,.40,.52));
                paintBank(color, mid, float3(.15,.12,.20), float3(.39,.30,.41));
                paintBank(color, front, float3(.095,.081,.14), float3(.30,.24,.35));
                float cell = floor(x / 3.8);
                float phase = hash(float2(cell,23));
                float2 mark = float2(frac(x / 3.8)-.5, i.uv.y-.46);
                mark.x = (mark.x*3.8 + .17*sin(t+phase*6)) * 1.45;
                mark.y = (mark.y + retreat + (phase-.5)*.16 + .014*sin(t*1.7+cell))*8;
                mark.x += mark.y*(phase-.5)*.42;
                float ink = mysteryMark(mark / lerp(.79,1.16,phase));
                color = lerp(color,float3(.66,.54,.66),ink*.61);
                float grain = noise(i.world * 18) - .5;
                color += grain * .014;
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                float2 edge = min(i.uv, 1 - i.uv);
                float frame = smoothstep(0,.028,edge.x) * smoothstep(0,.065,edge.y);
                float density = lerp(.28,.90,1-smoothstep(-.08,.04,back));
                return half4(color, frame * density * i.alpha);
            }
            ENDHLSL
        }
    }
}
