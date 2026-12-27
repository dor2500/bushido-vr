#ifndef BUSHIDO_OUTLINE_INCLUDED
#define BUSHIDO_OUTLINE_INCLUDED
// Inverted hull. Needs _OutlineColor, _OutlineWidth, _OutlineMax and _Dissolve in UnityPerMaterial.

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT; // w = 2 marks a smoothed hull normal baked by Look
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 paintUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings OutlineVertex(OutlineAttributes input)
{
    OutlineVaryings o = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 ws = TransformObjectToWorld(input.positionOS.xyz);
    float3 n = TransformObjectToWorldNormal(input.tangentOS.w > 1.5 ? input.tangentOS.xyz : input.normalOS);
    // Both eyes use the head centre and a world-space push, so they see the same hull
#if defined(USING_STEREO_MATRICES)
    float3 eye = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
#else
    float3 eye = GetCameraPositionWS();
#endif
    o.paintUV = BushidoPaintUV(input.positionOS.xyz);
    // Growing with distance keeps the angle constant; past _OutlineMax the line thins out instead of clotting
    float width = _OutlineWidth * min(distance(ws, eye), _OutlineMax);
    width *= 0.85 + 0.25 * sin(dot(o.paintUV, float2(7.0, 5.0))); // pen pressure
    ws += n * width;
    o.positionWS = ws;
    o.positionCS = _OutlineWidth > 0.0 ? TransformWorldToHClip(ws) : float4(0, 0, 0, 1);
    return o;
}

half4 OutlineFragment(OutlineVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(_DISSOLVE)
    BushidoBurn(i.paintUV, _Dissolve);
#endif
    return half4(BushidoFinish(_OutlineColor.rgb, i.positionWS), 1);
}
#endif
