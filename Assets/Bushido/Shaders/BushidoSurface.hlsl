#ifndef BUSHIDO_SURFACE_INCLUDED
#define BUSHIDO_SURFACE_INCLUDED
// Vertex stage and depth passes shared by the solid shaders. The shader declares UnityPerMaterial first,
// with at least _BaseMap_ST and _Dissolve.

float3 _LightDirection; // set by URP while it draws the shadow map

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv : TEXCOORD2; // xy base map, zw paint
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 SurfacePosition(Attributes input)
{
#if defined(BUSHIDO_DISPLACE)
    return BUSHIDO_DISPLACE(input.positionOS.xyz, input.normalOS);
#else
    return input.positionOS.xyz;
#endif
}

Varyings SurfaceVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(SurfacePosition(input));
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    o.uv = float4(TRANSFORM_TEX(input.uv, _BaseMap), BushidoPaintUV(input.positionOS.xyz));
    o.color = BushidoVertexColor(input.color);
    return o;
}

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    float2 paintUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

DepthVaryings DepthVertex(Attributes input)
{
    DepthVaryings o = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 ws = TransformObjectToWorld(SurfacePosition(input));
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
#if defined(BUSHIDO_SHADOW_PASS)
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, o.normalWS, _LightDirection)));
#else
    o.positionCS = TransformWorldToHClip(ws);
#endif
    o.paintUV = BushidoPaintUV(input.positionOS.xyz);
    return o;
}

void DepthClip(DepthVaryings i)
{
#if defined(_DISSOLVE)
    BushidoBurn(i.paintUV, _Dissolve);
#endif
}

half4 ShadowFragment(DepthVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    DepthClip(i);
    return 0;
}

float DepthFragment(DepthVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    DepthClip(i);
    return i.positionCS.z;
}

half4 DepthNormalsFragment(DepthVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    DepthClip(i);
    return half4(NormalizeNormalPerPixel(i.normalWS), 0);
}
#endif
