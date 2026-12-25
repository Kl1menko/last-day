#ifndef FRONT_WORLD_INCLUDED
#define FRONT_WORLD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set by Landscape.cs for every shader of the battlefield.
TEXTURE2D(_FrontNoise);
TEXTURE2D(_FrontFog);
float4 _FrontBoard; // xy: size of the board, z: size of a cell

float4 Noise(float2 at) { return SAMPLE_TEXTURE2D(_FrontNoise, sampler_LinearRepeat, at); }

float4 Noise0(float2 at) { return SAMPLE_TEXTURE2D_LOD(_FrontNoise, sampler_LinearRepeat, at, 0); }

// The sky without clouds, set by SunCycle.cs. The haze is also the colour of the fog, so the land melts into the horizon.
float4 _FrontSkyTop, _FrontSkyHaze;
float3 SkyGradient(float3 way)
{
    float up = saturate(way.y);
    return lerp(_FrontSkyHaze.rgb, _FrontSkyTop.rgb, 1.0 - exp(-up * (2.2 + 3.0 * up)));
}

// What still water mirrors: the sky with its clouds as flat spots.
float3 SkyMirror(float3 way)
{
    float2 at = way.xz / (saturate(way.y) + 0.035);
    float heap = Noise0(at * 0.045 + _Time.y * float2(0.0022, 0.0011)).r * 0.70 + Noise0(at * 0.13).g * 0.30;
    return lerp(SkyGradient(way), _FrontSkyHaze.rgb * 1.15, smoothstep(0.48, 0.66, heap) * 0.8);
}

// Colour of the meadow: lush in hollows, dry and yellow on open places. The ground and the grass on it share it.
float Dryness(float2 at) { return smoothstep(0.42, 0.82, Noise(at * 0.031).g * 0.65 + Noise(at * 0.17).r * 0.35); }
float3 MeadowColor(float dry) { return lerp(float3(0.052, 0.074, 0.025), float3(0.150, 0.132, 0.068), dry); }

// 1 in cells the player cannot see. The texture has one extra texel on each side for the land outside the board.
float HiddenAmount(float2 at)
{
    // A ragged edge hides that the fog is made of squares.
    at += (SAMPLE_TEXTURE2D_LOD(_FrontNoise, sampler_LinearRepeat, at * 0.06 + _Time.y * 0.004, 0).rg - 0.5) * 0.9;
    float2 uv = (at + _FrontBoard.z) / (_FrontBoard.xy + 2.0 * _FrontBoard.z);
    return smoothstep(0.1, 0.9, SAMPLE_TEXTURE2D_LOD(_FrontFog, sampler_LinearClamp, uv, 0).r);
}

float OutsideDistance(float2 at)
{
    float2 beyond = max(max(-at, at - _FrontBoard.xy), 0.0);
    return length(beyond);
}

float3 HideByFogOfWar(float3 color, float2 at)
{
    float hidden = HiddenAmount(at);
    float grey = dot(color, float3(0.3, 0.59, 0.11));
    float3 cold = lerp(color, grey.xxx, 0.25) * float3(0.72, 0.75, 0.80);
    return lerp(color, cold, hidden);
}

// The area an order reaches, set by BoardView.cs. Red: reached, green: an ally stands there. Alpha of the colour: shown or not.
TEXTURE2D(_FrontArea);
float4 _FrontAreaColor;

float3 MarkArea(float3 color, float2 at)
{
    float2 uv = at / _FrontBoard.xy;
    float2 area = SAMPLE_TEXTURE2D_LOD(_FrontArea, sampler_LinearClamp, uv, 0).rg;
    float inside = all(uv == saturate(uv)) ? _FrontAreaColor.a : 0.0;
    float2 thin = max(fwidth(area) * 1.3, 0.022);
    float2 edge = 1.0 - smoothstep(thin * 0.5, thin, abs(area - 0.5));
    // Brighter towards the border and almost clear in the middle, so the land stays visible.
    float2 fill = smoothstep(0.48, 0.52, area) * lerp(0.05, 0.17, saturate((1.0 - area) * 2.0));
    color = lerp(color, _FrontAreaColor.rgb, inside * max(edge.x * 0.85, fill.x));
    return lerp(color, float3(1.0, 0.05, 0.5), inside * max(edge.y * 0.9, fill.y * 1.5));
}

float CloudShadow(float2 at)
{
    float cloud = Noise(at * 0.013 + _Time.y * float2(0.0035, 0.0018)).r;
    return lerp(0.72, 1.0, smoothstep(0.40, 0.58, cloud));
}

float3 Lit(float3 albedo, float3 normal, float3 positionWS, float4 positionCS, float wrap)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light sun = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
    float direct = saturate((dot(normal, sun.direction) + wrap) / (1.0 + wrap)) * sun.shadowAttenuation * CloudShadow(positionWS.xz);
    float3 ambient = SampleSH(normal);
    #if defined(_SCREEN_SPACE_OCCLUSION)
        AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
        ambient *= occlusion.indirectAmbientOcclusion;
        direct *= occlusion.directAmbientOcclusion;
    #endif
    return albedo * (sun.color * direct + ambient);
}

// The sun mirrored in metal and glass. Bright enough to spark in the lens.
float3 Glint(float3 normal, float3 positionWS, float sharpness)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
    float mirrored = saturate(dot(normal, normalize(normalize(GetWorldSpaceViewDir(positionWS)) + sun.direction)));
    return sun.color * pow(mirrored, sharpness) * sun.shadowAttenuation * saturate(dot(normal, sun.direction) * 8.0);
}

float3 Haze(float3 color, float3 positionWS)
{
    return MixFog(color, ComputeFogFactor(TransformWorldToHClip(positionWS).z));
}

float3 _LightDirection;

float4 ShadowClip(float3 positionWS, float3 normalWS)
{
    float4 clip = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
    #if UNITY_REVERSED_Z
        clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
    #else
        clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return clip;
}

#endif
