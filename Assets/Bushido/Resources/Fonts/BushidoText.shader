// Glyphs from a dynamic font atlas. The outline is a separate, slightly larger quad per glyph (radius > 0)
// drawn before the fills, so letters never ink over each other.
Shader "Bushido/Text"
{
    Properties { _MainTex ("Font atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
            CBUFFER_END

            struct Attributes
            {
                float3 pos : POSITION;
                float4 color : COLOR;
                float3 uv : TEXCOORD0;    // atlas uv, outline radius in texels
                float4 rect : TEXCOORD1;  // this glyph's atlas area; its neighbours must not leak in
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
                nointerpolation float4 rect : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(v.pos);
                o.color = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                    float3 c = v.color.rgb; // vertex colours arrive as sRGB
                    o.color.rgb = c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
                #endif
                o.uv = v.uv;
                float2 h = _MainTex_TexelSize.xy * 0.5;
                o.rect = v.rect + float4(-h, h);
                return o;
            }

            half Tap(float2 uv, float4 r)
            {
                float2 inside = step(r.xy, uv) * step(uv, r.zw);
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a * inside.x * inside.y;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv.xy;
                // The atlas has no mips: four rotated-grid taps keep far text from shimmering
                float2 dx = ddx(uv), dy = ddy(uv);
                half a = (Tap(uv + dx * 0.125 + dy * 0.375, i.rect) + Tap(uv - dx * 0.125 - dy * 0.375, i.rect)
                        + Tap(uv + dx * 0.375 - dy * 0.125, i.rect) + Tap(uv - dx * 0.375 + dy * 0.125, i.rect)) * 0.25;
                if (i.uv.z > 0)
                {
                    float2 r = _MainTex_TexelSize.xy * i.uv.z, d = r * 0.7071;
                    a = max(a, max(Tap(uv + float2(r.x, 0), i.rect), Tap(uv - float2(r.x, 0), i.rect)));
                    a = max(a, max(Tap(uv + float2(0, r.y), i.rect), Tap(uv - float2(0, r.y), i.rect)));
                    a = max(a, max(Tap(uv + d, i.rect), Tap(uv - d, i.rect)));
                    a = max(a, max(Tap(uv + float2(d.x, -d.y), i.rect), Tap(uv + float2(-d.x, d.y), i.rect)));
                }
                return half4(i.color.rgb, i.color.a * a);
            }
            ENDHLSL
        }
    }
}
