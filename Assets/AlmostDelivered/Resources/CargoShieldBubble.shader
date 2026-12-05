Shader "AlmostDelivered/CargoShieldBubble"
{
    Properties
    {
        _HitPulse ("Hit Pulse", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _HitPulse;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos.xyz - o.world;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float rim = pow(1.0 - saturate(dot(normalize(i.normal),
                    normalize(i.view))), 2.0);
                float ripple = sin(i.world.y * 5.0 + i.world.x * 3.0 +
                    _Time.y * 1.4) * .5 + .5;
                float3 blue = float3(.28, .85, 1.0);
                float3 violet = float3(.78, .48, 1.0);
                float3 color = lerp(blue, violet, ripple * .42);
                float alpha = .025 + rim * .4 + _HitPulse * .14;
                return fixed4(color, saturate(alpha));
            }
            ENDCG
        }
    }
    Fallback Off
}
