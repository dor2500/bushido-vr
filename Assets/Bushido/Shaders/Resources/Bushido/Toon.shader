Shader "Bushido/Toon"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _ShadeTint("Shadow tint", Color) = (1, 1, 1, 1)
        _Gloss("Gloss", Range(0, 1)) = 0
        _Rim("Rim", Range(0, 2)) = 0.5
        _Band1("Light starts at", Range(-1, 1)) = 0.12
        _Band2("Deep shade below", Range(-1, 1)) = -0.42
        _BandSoft("Band softness", Range(0, 0.3)) = 0.02
        _Wobble("Painted band edge", Range(0, 0.6)) = 0.08
        _Paint("Paint variation", Range(0, 1)) = 0.2
        _Hatch("Ink hatching", Range(0, 1)) = 0.45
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
            half4 _ShadeTint;
            half4 _OutlineColor;
            half _Gloss;
            half _Rim;
            half _Band1;
            half _Band2;
            half _BandSoft;
            half _Wobble;
            half _Paint;
            half _Hatch;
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
            #pragma fragment ToonFragment
            #pragma multi_compile_local_fragment _ _DISSOLVE
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoSurface.hlsl"

            half4 ToonFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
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
                float3 l = _MainLightPosition.xyz;
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 sun = _MainLightColor.rgb;

                half wobble = (paint.r - 0.5h) * _Wobble;
                half ndl = dot(n, l);
                half edge = _BandSoft + fwidth(ndl);
                half shadow = smoothstep(0.3h, 0.7h, BushidoShadow(i.positionWS) + wobble * 0.5h);
                half lit = smoothstep(_Band1 - edge, _Band1 + edge, ndl + wobble) * shadow;
                half deep = 1.0h - smoothstep(_Band2 - edge, _Band2 + edge, ndl + wobble);

                // Cel painters mixed a more saturated colour for the shade instead of adding black
                half grey = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
                half3 rich = max(0.0h, lerp(grey.xxx, albedo, 1.25h)) * _ShadeTint.rgb;
                half3 ambient = BushidoAmbient(n.y);
                half3 cLit = albedo * (sun + ambient);
                half3 cMid = rich * (_BushidoShade.rgb + ambient) + _BushidoShade.rgb * 0.02h;
                half3 cDeep = rich * (_BushidoDeep.rgb + ambient * 0.25h) + _BushidoDeep.rgb * 0.05h;
                cDeep *= 1.0h - paint.a * _Hatch;
                half3 col = lerp(lerp(cMid, cDeep, deep), cLit, lit);
                col *= 1.0h + (paint.g - 0.5h) * _Paint;

                float ndh = dot(n, normalize(l + v));
                float size = lerp(0.9, 0.988, _Gloss);
                float specAA = fwidth(ndh) + 0.0015;
                half spec = smoothstep(size - specAA, size + specAA, ndh + wobble * 0.05) * lit * saturate(_Gloss * 4.0h);
                col = lerp(col, saturate(sun * 0.6h + 0.45h), spec * 0.9h);

                // Curvature mask: without it a whole floor or wall turns into rim light at a grazing angle
                float curve = length(fwidth(n)) / max(length(fwidth(i.positionWS)), 1e-5);
                half rim = smoothstep(0.62h, 0.68h, 1.0h - saturate(dot(n, v)) + wobble * 0.3h);
                rim *= smoothstep(-0.2h, 0.2h, ndl) * saturate(curve * 1.5 - 0.3) * lerp(0.35h, 1.0h, shadow);
                col += _BushidoRim.rgb * (albedo * 0.6h + 0.4h) * (rim * _Rim);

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
