Shader "Bushido/Ink"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.04, 0.03, 0.06, 1)
        [MainTexture] _BaseMap("Map", 2D) = "white" {}
        _SheenColor("Wet sheen", Color) = (0.35, 0.38, 0.62, 1)
        _Flow("Flow speed", Float) = 0.12
        _Swell("Surface swell (m)", Float) = 0.004
        _Ragged("Ragged edge", Range(0, 1)) = 0.5
        _Dissolve("Dissolve", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        // The frayed edge always clips, so dissolve needs no keyword here
        #define _DISSOLVE
        #include "Assets/Bushido/Shaders/BushidoCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SheenColor;
            float _Flow;
            float _Swell;
            half _Ragged;
            half _Dissolve;
        CBUFFER_END

        float3 InkSwell(float3 p, float3 n)
        {
            float t = _Time.y * _Flow * 30.0;
            float s = sin(p.y * 23.0 + p.x * 11.0 - t) + sin(p.z * 19.0 - p.y * 13.0 - t * 0.7);
            return p + n * (s * 0.5 * _Swell);
        }
        #define BUSHIDO_DISPLACE InkSwell
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment InkFragment
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"

            half4 InkFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half burn = BushidoBurn(i.uv.zw, _Dissolve);
                float t = _Time.y * _Flow;
                half2 a = BushidoPaint(i.uv.zw * 0.9 + float2(0.13 * t, t)).rg;
                half b = BushidoPaint(i.uv.zw * 1.9 + float2(-0.21 * t, 1.6 * t) + a.g * 0.12).g;
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fres = 1.0h - saturate(dot(n, v));

                // Frayed silhouette; falling vertex alpha eats splashes away
                half frayed = 1.0h - fres * fres * _Ragged * (0.5h + b * 1.3h);
                clip(min(frayed, i.color.a * 1.05h - b * (1.0h - i.color.a) - 0.03h));

                half3 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb;
                half3 col = map * _BaseColor.rgb * i.color.rgb * (0.7h + a.g * 0.6h);
                half flow = a.r * 0.5h + b * 0.5h;
                half vein = smoothstep(0.60h, 0.63h, flow) * (1.0h - smoothstep(0.66h, 0.69h, flow));
                half sun = smoothstep(-0.1h, 0.1h, dot(n, _MainLightPosition.xyz));
                col += _SheenColor.rgb * (vein * (0.12h + 0.3h * sun));
                half rim = smoothstep(0.55h, 0.6h, fres + (b - 0.5h) * 0.4h) * sun;
                col += _BushidoRim.rgb * _SheenColor.rgb * (rim * 0.7h);
                col = burn > 0.5h ? _SheenColor.rgb * 0.8h : col;
                return half4(BushidoFinish(col, i.positionWS), 1);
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
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
