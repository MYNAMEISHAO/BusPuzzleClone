// The normal URP Lit lighting stays intact; only the painted albedo is masked.
// LitInput.hlsl has already declared InitializeStandardLitSurfaceData.
float _RevealProgress;
half4 _HiddenPaintColor;
float4 _RevealHeightRow;
float4 _RevealHeightRange;

void InitializeHiddenCarSurfaceData(float2 uv, float3 positionWS, out SurfaceData surface)
{
    InitializeStandardLitSurfaceData(uv, surface);
    float3 positionOS = TransformWorldToObject(positionWS);
    float height = dot(_RevealHeightRow, float4(positionOS, 1.0));
    float normalizedHeight = saturate((height - _RevealHeightRange.x) * _RevealHeightRange.y);
    // Soft edge traverses beyond both ends so 0 is fully gray and 1 fully colored.
    float edge = lerp(1.04, -0.04, _RevealProgress);
    half revealed = smoothstep(edge - 0.035, edge + 0.035, normalizedHeight);
    half3 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
    half textureGray = dot(textureColor, half3(0.2126, 0.7152, 0.0722));
    surface.albedo = lerp(textureGray * _HiddenPaintColor.rgb, surface.albedo, revealed);
    surface.emission *= revealed;
}

// Force positionWS for variants that do not otherwise require it.
#ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
#define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
#endif
#define InitializeStandardLitSurfaceData(uv, data) InitializeHiddenCarSurfaceData(uv, input.positionWS, data)
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#undef InitializeStandardLitSurfaceData
