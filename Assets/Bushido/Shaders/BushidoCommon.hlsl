#ifndef BUSHIDO_COMMON_INCLUDED
#define BUSHIDO_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

// Set by Look.ApplyStage. Own globals instead of unity_Fog and SH: the fog keywords are stripped from
// builds when no scene uses fog, and SH would need a DynamicGI update after each stage change.
TEXTURE2D(_BushidoPaint); SAMPLER(sampler_BushidoPaint); // R strokes, G noise, B paper grain, A hatch lines
float4 _BushidoAmbTop;
float4 _BushidoAmbMid;
float4 _BushidoAmbLow;
float4 _BushidoShade;
float4 _BushidoDeep;
float4 _BushidoRim;
float4 _BushidoSkyTop;
float4 _BushidoFogColor;
float4 _BushidoFogParams; // density, start distance, ground mist, maximum
float4 _BushidoGain;
float4 _BushidoLift;

half3 BushidoAmbient(half y)
{
    half3 low = lerp((half3)_BushidoAmbLow.rgb, (half3)_BushidoAmbMid.rgb, saturate(y + 1.0h));
    return lerp(low, (half3)_BushidoAmbTop.rgb, saturate(y));
}

half BushidoFogAmount(float3 positionWS)
{
    float d = max(distance(positionWS, GetCameraPositionWS()) - _BushidoFogParams.y, 0.0) * _BushidoFogParams.x;
    d *= 1.0 + _BushidoFogParams.z * exp(-max(positionWS.y, 0.0) * 1.2);
    return (half)min(1.0 - exp(-d * d), _BushidoFogParams.w);
}

// Print-stock feel without a post pass: tinted highlights, coloured blacks
half3 BushidoGrade(half3 c)
{
    c = saturate(c * (half3)_BushidoGain.rgb);
    return c + (half3)_BushidoLift.rgb * (1.0h - c);
}

half3 BushidoFinish(half3 c, float3 positionWS)
{
    return BushidoGrade(lerp(c, (half3)_BushidoFogColor.rgb, BushidoFogAmount(positionWS)));
}

half BushidoShadow(float3 positionWS)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float4 coord = TransformWorldToShadowCoord(positionWS);
    // Four taps called directly, so no soft-shadow keyword is needed
    half s = SampleShadowmapFilteredLowQuality(TEXTURE2D_ARGS(_MainLightShadowmapTexture, sampler_LinearClampCompare), coord, GetMainLightShadowSamplingData());
    s = LerpWhiteTo(s, GetMainLightShadowParams().x);
    s = BEYOND_SHADOW_FAR(coord) ? 1.0h : s;
    return lerp(s, 1.0h, GetMainLightShadowFade(positionWS));
#else
    return 1.0h;
#endif
}

// Paint sticks to the object at a real-world scale. A skewed projection needs one sample and has no seams.
float2 BushidoPaintUV(float3 positionOS)
{
    float4x4 m = GetObjectToWorldMatrix();
    float3 p = positionOS * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
    return float2(p.x + p.z * 0.73, p.y + p.z * 0.41) * 2.5;
}

half4 BushidoPaint(float2 uv) { return SAMPLE_TEXTURE2D(_BushidoPaint, sampler_BushidoPaint, uv); }

// Vertex colours are authored in sRGB like every other colour in the project
half4 BushidoVertexColor(half4 c)
{
#if !defined(UNITY_COLORSPACE_GAMMA)
    c.rgb = c.rgb * (c.rgb * (c.rgb * 0.305306011h + 0.682171111h) + 0.012522878h);
#endif
    return c;
}

// Clips burnt-away pixels; returns 1 in the charred ink edge and 2 in the thin ember line
half BushidoBurn(float2 paintUV, half amount)
{
    half n = BushidoPaint(paintUV * 1.7).g;
    half left = n - (amount * 1.2h - 0.1h);
    clip(left);
    return left < 0.02h ? 2.0h : (left < 0.09h ? 1.0h : 0.0h);
}

half3 BushidoBurnColor(half3 c, half burn)
{
    c = burn > 0.5h ? half3(0.012h, 0.008h, 0.016h) : c;
    return burn > 1.5h ? half3(1.0h, 0.18h, 0.03h) : c;
}
#endif
