Shader "Bushido/Unlit"
{
    Properties
    {
        [HDR] [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Map", 2D) = "white" {}
        _AlphaOnly("Map holds alpha only", Float) = 0
        _VertexGamma("Vertex colours are sRGB", Float) = 0
        _FogMix("Fog", Range(0, 1)) = 1
        _Additive("Additive", Float) = 0
        _OutlineColor("Outline", Color) = (0.05, 0.035, 0.07, 1)
        _OutlineWidth("Outline width at 1 m", Float) = 0
        _OutlineMax("Outline grows up to (m)", Float) = 4
        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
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
            half4 _OutlineColor;
            half _AlphaOnly;
            half _VertexGamma;
            half _FogMix;
            half _Additive;
            float _OutlineWidth;
            float _OutlineMax;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment
            #pragma multi_compile_instancing

            struct UnlitAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct UnlitVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            UnlitVaryings UnlitVertex(UnlitAttributes input)
            {
                UnlitVaryings o = (UnlitVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Particle, line and trail renderers already hand over linear colours
                o.color = lerp(input.color, BushidoVertexColor(input.color), _VertexGamma);
                return o;
            }

            half4 UnlitFragment(UnlitVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                map.rgb = lerp(map.rgb, 1.0h, _AlphaOnly);
                half4 c = map * _BaseColor * i.color;
                half fog = BushidoFogAmount(i.positionWS) * _FogMix;
                // Light in fog fades out; adding the fog colour would brighten it
                half3 solid = BushidoGrade(lerp(c.rgb, (half3)_BushidoFogColor.rgb, fog));
                return half4(lerp(solid, c.rgb * (1.0h - fog), _Additive), c.a);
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
            #pragma multi_compile_instancing
            #include "Assets/Bushido/Shaders/BushidoOutline.hlsl"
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
