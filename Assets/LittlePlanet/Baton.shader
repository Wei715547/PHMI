Shader "LittlePlanet/Baton"
{
    SubShader
    {
        // Draw after Mallow (+200) so the baton never triggers the occlusion stripes.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+201" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tint : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half3 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.tint = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 light = normalize(float3(-.6,.85,-.55) + normalize(i.world) * .85);
                half key = smoothstep(-.55, .86, dot(n,light));
                half3 diffuse = half3(.31,.43,.62) + key * half3(.82,.71,.55);
                half gloss = pow(saturate(dot(n, SafeNormalize(light + v))), 38);
                half rim = pow(1 - saturate(dot(n,v)), 3);
                half3 color = i.tint * diffuse + half3(.93,.98,1) * (.35 * gloss + .12 * rim);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
