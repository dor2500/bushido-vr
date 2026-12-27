Shader "Bushido/Glass"
{
    Properties
    {
        [MainColor] _BaseColor("Colour, alpha = body", Color) = (0.7, 0.9, 0.95, 0.2)
        [MainTexture] _BaseMap("Map", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Assets/Bushido/Shaders/BushidoCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment GlassFragment
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"

            half4 GlassFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 tint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy) * _BaseColor * i.color;
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fres = 1.0h - saturate(dot(n, v));
                half aa = fwidth(fres) + 0.01h;

                half3 col = tint.rgb * (BushidoAmbient(n.y) + _MainLightColor.rgb * 0.5h);
                half a = tint.a;
                // Pale refracted edge, then the ink line an animator would draw
                half pale = smoothstep(0.5h - aa, 0.5h + aa, fres);
                col = lerp(col, tint.rgb * 0.5h + 0.4h, pale);
                a = lerp(a, saturate(tint.a + 0.3h), pale);
                half ink = smoothstep(0.8h - aa, 0.8h + aa, fres);
                col = lerp(col, tint.rgb * 0.1h + _BushidoDeep.rgb * 0.5h, ink);
                a = lerp(a, 0.85h, ink);

                // Window highlight: a long pane and a thin one, on the side of the sun
                float3 right = normalize(cross(float3(0, 1, 0), v) + float3(1e-4, 0, 0));
                float x = dot(n, right) * (dot(_MainLightPosition.xyz, right) < 0.0 ? -1.0 : 1.0);
                float xa = fwidth(x) + 0.01;
                half pane = smoothstep(0.38 - xa, 0.38 + xa, x) * (1.0 - smoothstep(0.56 - xa, 0.56 + xa, x));
                half thin = smoothstep(0.63 - xa, 0.63 + xa, x) * (1.0 - smoothstep(0.68 - xa, 0.68 + xa, x));
                half shine = max(pane, thin) * step(abs(n.y), 0.6);
                col = lerp(col, _MainLightColor.rgb * 0.3h + 0.7h, shine);
                a = lerp(a, 0.8h, shine);

                return half4(BushidoFinish(col, i.positionWS) * a, a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #define BUSHIDO_SHADOW_PASS
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
