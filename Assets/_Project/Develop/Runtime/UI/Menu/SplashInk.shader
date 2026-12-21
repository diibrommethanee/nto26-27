Shader "Lumimoth/Splash Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Logo", 2D) = "white" {}
        _Bounds ("Sprite UV bounds", Vector) = (0,0,1,1)
        _Nova ("Nova emblem", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 tint : COLOR; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 tint : COLOR; };
            sampler2D _MainTex;
            float4 _Bounds;
            float _Nova;
            Pixel vert(Vertex v) {
                Pixel o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            fixed4 frag(Pixel i) : SV_Target {
                fixed4 ink = tex2D(_MainTex,i.uv)*i.tint;
                float2 local = (i.uv-_Bounds.xy)/(_Bounds.zw-_Bounds.xy);
                float2 edge = min(local,1-local);
                float feather = smoothstep(0,.09,min(edge.x,edge.y));
                float disc = 1-smoothstep(.22,.51,length(local-.5));
                float brightness = max(ink.r,max(ink.g,ink.b));
                ink.a *= lerp(feather, disc*smoothstep(.038,.27,brightness), _Nova);
                return ink;
            }
            ENDCG
        }
    }
}
