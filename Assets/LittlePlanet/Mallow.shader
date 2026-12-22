Shader "LittlePlanet/Mallow"
{
    Properties
    {
        _Accent ("Ears and tail", Color) = (.38,.608,.792,1)
        [HideInInspector] _Impact ("Impact", Float) = 0
        _StripeLight ("Occluded highlight", Color) = (.89,.98,1,1)
        _StripeBlue ("Occluded blue", Color) = (.32,.72,.92,1)
        _StripeSize ("Stripe spacing at 1080p", Range(6,40)) = 18
        [HideInInspector] _Occluded ("Occluded", Float) = 0
        [HideInInspector] _DepthTest ("Depth test", Float) = 4
        [HideInInspector] _DepthWrite ("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+200" }
        Pass
        {
            ZTest [_DepthTest]
            ZWrite [_DepthWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _StripeLight, _StripeBlue, _Accent;
                float _Impact;
                float _StripeSize, _Occluded;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; half3 tint : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(position);
                float3 n = TransformObjectToWorldNormal(normal);
                float3 up = normalize(p);
                float3 light = normalize(float3(-.6,.85,-.55) + up*.85);
                // UV bins preserve the five Blender colors without a texture or extra submeshes.
                half3 color = uv.x < .6 ? half3(.056,.017,.023) :
                              uv.x < .8 ? half3(.908,.354,.394) : half3(1,1,1);
                half key = saturate(dot(light,n)*.64+.4);
                half rim = pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(p))),3);
                o.uv = uv;
                o.tint = (uv.x < .4 ? half3(1,1,1) : color)*(half3(.50,.53,.64)+key*half3(.58,.51,.42)+rim*.22);
                o.position = TransformWorldToHClip(p);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_Occluded > .5)
                {
                    // Screen-space hatching stays continuous across animated parts and UV seams.
                    float period = max(5, _StripeSize * _ScaledScreenParams.y / 1080);
                    float bandDistance = abs(frac((i.position.x + i.position.y) / period) - .5);
                    float aa = 1 / period;
                    half stripe = 1 - smoothstep(.16-aa,.16+aa,bandDistance);
                    return half4(lerp(_StripeBlue.rgb, _StripeLight.rgb, stripe), 1);
                }
                if (i.uv.x < .4)
                {
                    float aa = max(.001, fwidth(i.uv.y)*.6);
                    i.tint *= lerp(half3(1,.957,.924),_Accent.rgb,
                                   smoothstep(.5-aa,.5+aa,i.uv.y));
                }
                return half4(lerp(i.tint, half3(1,.86,.5), _Impact),1);
            }
            ENDHLSL
        }
    }
}
