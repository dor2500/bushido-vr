Shader "Bushido/Outline"
{
    Properties
    {
        _OutlineColor("Outline", Color) = (0.05, 0.035, 0.07, 1)
        _OutlineWidth("Outline width at 1 m", Float) = 0
        _OutlineMax("Outline grows up to (m)", Float) = 4
        _Dissolve("Burn away (needs _DISSOLVE)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Assets/Bushido/Shaders/BushidoCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            half _Dissolve;
            float _OutlineWidth;
            float _OutlineMax;
        CBUFFER_END
        ENDHLSL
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
    }
    Fallback Off
}
