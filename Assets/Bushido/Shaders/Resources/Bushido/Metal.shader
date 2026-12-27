Shader "Bushido/Metal"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (0.8, 0.84, 0.9, 1)
        [MainTexture] _BaseMap("Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _Glint("Glint", Range(0, 2)) = 1
        _Dissolve("Burn away (needs _DISSOLVE)", Range(0, 1)) = 0
        _OutlineColor("Outline", Color) = (0.05, 0.035, 0.07, 1)
        _OutlineWidth("Outline width at 1 m", Float) = 0
        _OutlineMax("Outline grows up to (m)", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Assets/Bushido/Shaders/BushidoCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _OutlineColor;
            half _Glint;
            half _Dissolve;
            float _OutlineWidth;
            float _OutlineMax;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment MetalFragment
            #pragma multi_compile_local_fragment _ _DISSOLVE
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"

            half4 MetalFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            #if defined(_DISSOLVE)
                half burn = BushidoBurn(i.uv.zw, _Dissolve);
            #endif
                half4 paint = BushidoPaint(i.uv.zw);
                half3 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb;
                half3 albedo = map * _BaseColor.rgb * i.color.rgb;
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(face, n, -n);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 l = _MainLightPosition.xyz;
                float3 r = reflect(-v, n);

                // The painted sky slides over the steel as the wrist turns: dark ground, white horizon, dark zenith
                float h = r.y + r.z * 0.2 + (paint.r - 0.5) * 0.1;
                half aa = fwidth(h) + 0.012;
                half3 ground = _BushidoDeep.rgb * 0.8h + 0.02h;
                half3 zenith = _BushidoSkyTop.rgb * 0.5h + _BushidoShade.rgb * 0.5h + 0.05h;
                half3 sky = _BushidoFogColor.rgb * 0.75h + 0.15h;
                half3 g = lerp(ground, sky * 0.55h, smoothstep(-0.7h, -0.05h, h));
                g = lerp(g, sky + 0.35h, smoothstep(-aa, aa, h));
                g = lerp(g, sky * 0.7h, smoothstep(0.2h - aa, 0.2h + aa, h));
                g = lerp(g, zenith, smoothstep(0.36h - aa, 0.36h + aa, h));
                half streak = smoothstep(0.52h - aa, 0.52h + aa, h) * (1.0h - smoothstep(0.58h - aa, 0.58h + aa, h));
                g = lerp(g, sky, streak);

                half shadow = BushidoShadow(i.positionWS);
                half lit = smoothstep(-0.05h, 0.05h, dot(n, l)) * shadow;
                half3 col = albedo * g * (0.8h + lit * 0.45h * _MainLightColor.rgb);

                float ndh = saturate(dot(n, normalize(l + v)));
                float glintAA = fwidth(ndh) + 0.001;
                half glint = smoothstep(0.985 - glintAA, 0.985 + glintAA, ndh) * lit;
                col += (_MainLightColor.rgb * 0.5h + 0.5h) * (glint * _Glint);
                half rim = smoothstep(0.7h, 0.76h, 1.0h - saturate(dot(n, v)));
                col += _BushidoRim.rgb * (rim * 0.25h);

                col += _EmissionColor.rgb * map;
            #if defined(_DISSOLVE)
                col = BushidoBurnColor(col, burn);
            #endif
                return half4(BushidoFinish(col, i.positionWS), 1);
            }
            ENDHLSL
        }
        // URP draws SRPDefaultUnlit next to the forward pass; Look switches it on per material
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_local_fragment _ _DISSOLVE
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoOutline.hlsl"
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
            #pragma multi_compile_local_fragment _ _DISSOLVE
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
            #pragma multi_compile_local_fragment _ _DISSOLVE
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
            #pragma multi_compile_local_fragment _ _DISSOLVE
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
