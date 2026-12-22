Shader "LittlePlanet/Meadow"
{
    Properties { _Noise("Breeze", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);
            float4x4 _Globe;
            float4 _Walker, _TargetContact;
            float _Strength, _WindTime;
            struct Input
            {
                float3 position : POSITION;
                float2 data : TEXCOORD0;
                float3 normal : NORMAL;
                half3 tint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output { float4 pos : SV_POSITION; half3 color : TEXCOORD0; };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float3 p = TransformObjectToWorld(v.position);
                float3 n = normalize(p);
                float3 sun = normalize(float3(-.54,.8,-.4));
                if (v.data.y > 2.5)
                {
                    float3 face = TransformObjectToWorldNormal(v.normal);
                    float diffuse = saturate(dot(face,sun)*.65+.38);
                    float sky = saturate(dot(n,face)*.48+.52);
                    float3 ambient = float3(.12,.17,.29) + float3(.18,.23,.21)*sky;
                    float3 key = float3(1.22,1.03,.73)*diffuse*saturate(.7+.65*dot(n,sun));
                    float edge = pow(1-saturate(dot(face,GetWorldSpaceNormalizeViewDir(p))),4);
                    o.color = v.tint*(ambient+key) + edge*sky*float3(.12,.17,.18);
                    o.pos = TransformWorldToHClip(p);
                    return o;
                }
                float height = 0, kind = 0, shade = 1, wave = 0;
                float3 localDir = normalize(v.position);
                #if defined(UNITY_INSTANCING_ENABLED)
                    float3 root = TransformObjectToWorld(float3(0,0,0));
                    localDir = normalize(root);
                    shade = smoothstep(.21,.83,length(TransformObjectToWorldDir(float3(0,1,0),false)));
                    n = normalize(mul((float3x3)_Globe,root));
                    p = mul(_Globe,float4(p,1)).xyz;
                    float3 worldRoot = mul(_Globe,float4(root,1)).xyz;
                    float dist = min(distance(worldRoot,_Walker.xyz) - _Walker.w,
                                     distance(worldRoot,_TargetContact.xyz) - _TargetContact.w);
                    // A fallen character presses a wider patch of grass than two feet.
                    float clearance = smoothstep(.16,.44,dist);
                    p -= n*v.position.y*(1-clearance)*.92;
                    shade *= clearance;
                    height = v.data.x;
                    kind = v.data.y;
                    // Continuous projection across the poles. All vertices share the tuft's gust.
                    float2 uv = (n.xy + n.z * float2(.43,-.67))*.39;
                    float t = _WindTime;
                    float gust = SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,uv - t*float2(.16,.037),0).r;
                    wave = smoothstep(.37,.82,gust);
                    float3 wind = float3(1,.18,.35*sin(t*1.7+n.y*5));
                    float3 tangent = wind - n*dot(n,wind);
                    p += tangent * _Strength * height*height * (.08+wave*1.32)*shade;
                #endif
                float light = saturate(.45+.65*dot(n,normalize(float3(-.54,.8,-.4))));
                float patchValue = SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,localDir.xz*.61+localDir.y*.43,0).r;
                float rim = pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(p))),3);
                float3 base = lerp(float3(.004,.039,.047),float3(.106,.35,.027),light);
                float3 tips = lerp(float3(.025,.37,.29),float3(.78,1,.108),light*light);
                float patchTint = smoothstep(.29,.71,patchValue);
                tips *= lerp(float3(.53,.88,1.18),float3(1.24,1,.64),patchTint);
                float3 col = lerp(base,tips,height*height)*(.46+.76*patchValue+.42*wave*height);
                col *= lerp(float3(.17,.28,.42),float3(1,1,1),shade);
                if(kind>.5) col = (kind>1.5 ? float3(1,.41,.012) : float3(1,.96,.79))*(.56+.65*light);
                o.color = col + rim*float3(.21,.43,.36)*(.36+height);
                o.pos = TransformWorldToHClip(p);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                return half4(i.color,1);
            }
            ENDHLSL
        }
    }
}
