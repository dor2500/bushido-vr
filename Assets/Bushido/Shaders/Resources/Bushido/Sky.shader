Shader "Bushido/Sky"
{
    Properties
    {
        _Top("Zenith", Color) = (0.2, 0.3, 0.55, 1)
        _Mid("Middle", Color) = (0.6, 0.6, 0.7, 1)
        _Horizon("Horizon", Color) = (0.95, 0.8, 0.6, 1)
        _Sun("Disc", Color) = (1, 0.9, 0.7, 1)
        _CloudLit("Cloud light", Color) = (1, 0.9, 0.8, 1)
        _CloudShade("Cloud shade", Color) = (0.6, 0.55, 0.65, 1)
        _SunDir("Disc direction", Vector) = (0, 0.4, 1, 0)
        _SunSize("Disc radius (radians)", Float) = 0.09
        _Glow("Glow", Range(0, 1)) = 0.5
        _Moon("Moon markings", Range(0, 1)) = 0
        _Clouds("Cloud cover", Range(0, 1)) = 0.45
        _Stars("Stars", Range(0, 1)) = 0
        _Brush("Brush texture", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Sky"
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Mid;
                half4 _Horizon;
                half4 _Sun;
                half4 _CloudLit;
                half4 _CloudShade;
                float4 _SunDir;
                float _SunSize;
                half _Glow;
                half _Moon;
                half _Clouds;
                half _Stars;
                half _Brush;
            CBUFFER_END

            struct SkyAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SkyVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            SkyVaryings SkyVertex(SkyAttributes input)
            {
                SkyVaryings o = (SkyVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half StarField(float3 d)
            {
                float3 p = d * 42.0;
                float3 cell = floor(p);
                float3 rnd = frac(sin(float3(dot(cell, float3(12.99, 78.23, 37.72)), dot(cell, float3(39.35, 11.13, 83.15)), dot(cell, float3(73.16, 52.24, 9.15)))) * 4375.85);
                float r = 0.05 + 0.05 * rnd.y;
                float dist = length(p - cell - (0.25 + rnd * 0.5));
                return step(0.8, rnd.x) * (1.0 - smoothstep(r, r + 0.04, dist)) * (0.35 + 0.65 * rnd.z);
            }

            half4 SkyFragment(SkyVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                half4 wash = BushidoPaint(float2(d.x + d.z * 0.73, d.y * 1.6 + d.z * 0.2) * 0.9);

                // Washes laid over one another: the brush shifts where one colour gives way to the next
                half high = saturate(d.y * 8.0);
                half y = d.y + (wash.r - 0.5h) * 0.12h * _Brush * high;
                half3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0h, 0.28h, y));
                col = lerp(col, _Top.rgb, smoothstep(0.2h, 0.85h, y));
                col *= 1.0h + (wash.g - 0.5h) * 0.18h * _Brush * high;

                float3 sunDir = normalize(_SunDir.xyz);
                float ang = length(d - sunDir);
                float aa = fwidth(ang) + 0.0005;
                half disc = 1.0 - smoothstep(_SunSize - aa, _SunSize + aa, ang);
                half glow = exp(-max(ang - _SunSize, 0.0) * 5.0);
                half halo = 1.0 - smoothstep(_SunSize * 1.55 - 0.01, _SunSize * 1.55 + 0.01, ang + (wash.r - 0.5) * 0.02);

                if (_Stars > 0.0h)
                    col += StarField(d) * _Stars * high * (1.0h - halo) * saturate(1.0h - glow);

                col = lerp(col, _Sun.rgb, saturate(glow * 0.55h + halo * 0.12h) * _Glow);
                half marks = smoothstep(0.52, 0.6, BushidoPaint((d.xy - sunDir.xy) * 1.4 + 0.37).g);
                col = lerp(col, _Sun.rgb * (1.0h - marks * 0.16h * _Moon), disc);

                // Projected on a flat ceiling, clouds stretch into the long strata of painted backgrounds
                float2 c = d.xz / (max(d.y, 0.0) + 0.14);
                half4 cp = BushidoPaint(float2(c.x * 0.055 + _Time.y * 0.0012, c.y * 0.11 + c.x * 0.02));
                half cover = cp.g * 0.8h + cp.r * 0.2h;
                half cut = 1.0h - _Clouds * 0.75h;
                half body = smoothstep(cut, cut + 0.035h, cover) * smoothstep(0.03, 0.14, d.y);
                half light = smoothstep(cut + 0.09h, cut + 0.125h, cover);
                half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, saturate(light * 0.7h + glow * 0.5h));
                col = lerp(col, cloud, body * lerp(0.85h, 0.35h, disc));

                col += (wash.b - 0.5h) * 0.012h; // breaks up 8-bit gradient steps
                return half4(BushidoGrade(max(col, 0.0h)), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
