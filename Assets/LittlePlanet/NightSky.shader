Shader "LittlePlanet/NightSky"
{
    Properties { [HideInInspector] _Daylight ("Daylight", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position : SV_POSITION; float4 screen : TEXCOORD0; };
            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(p);
                o.screen = ComputeScreenPos(o.position);
                return o;
            }
            float _Daylight;

            // Rounded cumulus silhouettes in screen-height units, drifting at two depths.
            float Cloud(float2 p)
            {
                float d = length(p - float2(-.06,.19)) - .34;
                d = min(d, length(p - float2(-.39,.08)) - .23);
                d = min(d, length(p - float2(.29,.11)) - .26);
                d = min(d, length(p - float2(.56,.02)) - .16);
                d = min(d, length(p - float2(-.59,.01)) - .14);
                return min(d, length(p * float2(.17,1)) - .14);
            }

            half3 CloudLayer(half3 sky, float2 p, float width, float opacity)
            {
                float cell = floor(p.x / width + .5);
                float seed = frac(sin(cell * 43.17 + width) * 715.6);
                p.x -= cell * width;
                p.y -= (seed - .5) * .105;
                p /= width * (.29 + .19 * seed);
                p.x *= seed > .5 ? 1 : -1;
                float d = Cloud(p);
                float shade = smoothstep(-.15,.21,p.y - .055*sin(p.x*13));
                half3 cloud = lerp(half3(.61,.82,.97), half3(1,.993,.954), shade);
                return lerp(sky, cloud, opacity * (1-smoothstep(-.006,.009,d)));
            }

            half3 DaySky(float2 p)
            {
                float t = _Time.y;
                half3 sky = lerp(half3(.71,.94,1), half3(.047,.435,.94),smoothstep(-.08,.57,p.y));
                float2 sun = p - float2(-.36,.45);
                sky += half3(.37,.23,.08)*exp(-9*length(sun));
                sky = CloudLayer(sky,p - float2(.16+t*.006,.126),.43,.62);
                sky = CloudLayer(sky,p - float2(.32+t*.013,.304),.77,.98);
                return sky;
            }

            float Stars(float2 p,float scale)
            {
                p *= scale;
                float3 h = frac(floor(p).xyx*float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                h = frac((h.xxy+h.yzz)*h.zyx);
                float2 q = abs(frac(p)-.15-.7*h.xy);
                float s = 1-smoothstep(.0,.019+.047*h.z,length(q));
                if(h.z>.965) s += .5*exp(-80*min(q.x,q.y)-9*max(q.x,q.y));
                return s*pow(h.z,7);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.position.xy-.5*_ScaledScreenParams.xy)/_ScaledScreenParams.y;
                if (_Daylight > .5)
                {
                    p.y = i.screen.y / i.screen.w - .5;
                    return half4(DaySky(p),1);
                }
                float r = length(p);
                float3 sky = float3(.004,.009,.034)+float3(.025,.034,.107)*exp(-3*r*r);
                sky += float3(.018,.23,.29)*exp(-9*abs(r-.34));
                sky += float3(.12,.047,.13)*exp(-10*abs(p.y-.36*p.x+.12));
                sky += Stars(p,17)*float3(1,.88,.59)+Stars(p+12,42)*float3(.38,.65,1);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
