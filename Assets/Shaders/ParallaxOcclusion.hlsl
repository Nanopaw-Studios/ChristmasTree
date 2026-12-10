#ifndef PARALLAX_OCCLUSION_INCLUDED
#define PARALLAX_OCCLUSION_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float2 ComputeParallaxOcclusionUV(
    TEXTURE2D_PARAM(heightMap, heightSamp),
    float2 uv,
    float2 uvDx,
    float2 uvDy,
    float3 viewDirTS,
    float heightScale,
    int maxSteps,
    out float finalHeight)
{
    finalHeight = 1.0;
    if (heightScale <= 0.0001)
        return uv;

    float vz = abs(viewDirTS.z);
    float fade = smoothstep(0.10, 0.42, vz);
    float effectiveScale = heightScale * fade;
    if (effectiveScale <= 0.0001)
        return uv;

    int numSteps = (int)round(lerp(min((float)maxSteps * 2.0, 48.0), max(8.0, (float)maxSteps * 0.5), saturate(vz)));
    numSteps = clamp(numSteps, 8, 48);

    float layerDepth = 1.0 / (float)numSteps;
    float currentLayerDepth = 0.0;

    // Offset-limited ray direction prevents excessive stretching across multiple ribs at grazing angles
    float2 P = (viewDirTS.xy / (vz + 0.42)) * effectiveScale;
    float2 deltaUV = P / (float)numSteps;

    float2 currentUV = uv;
    float currentDepthMapValue = 1.0 - SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, currentUV, uvDx, uvDy).r;

    [loop]
    for (int i = 0; i < 48; i++)
    {
        if (i >= numSteps || currentLayerDepth >= currentDepthMapValue)
            break;
        currentUV -= deltaUV;
        currentDepthMapValue = 1.0 - SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, currentUV, uvDx, uvDy).r;
        currentLayerDepth += layerDepth;
    }

    // 5-iteration binary search refinement between prevUV and currentUV
    float2 prevUV = currentUV + deltaUV;
    float prevLayerDepth = currentLayerDepth - layerDepth;

    [unroll]
    for (int b = 0; b < 5; b++)
    {
        float2 midUV = 0.5 * (prevUV + currentUV);
        float midLayerDepth = 0.5 * (prevLayerDepth + currentLayerDepth);
        float midDepthMapValue = 1.0 - SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, midUV, uvDx, uvDy).r;

        if (midLayerDepth >= midDepthMapValue)
        {
            currentUV = midUV;
            currentLayerDepth = midLayerDepth;
            currentDepthMapValue = midDepthMapValue;
        }
        else
        {
            prevUV = midUV;
            prevLayerDepth = midLayerDepth;
        }
    }

    float afterDepth = currentDepthMapValue - currentLayerDepth;
    float prevSample = 1.0 - SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, prevUV, uvDx, uvDy).r;
    float beforeDepth = prevSample - prevLayerDepth;

    float denom = afterDepth - beforeDepth;
    float weight = abs(denom) > 1e-5 ? saturate(afterDepth / denom) : 0.5;
    float2 finalUV = lerp(currentUV, prevUV, weight);

    finalHeight = saturate(SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, finalUV, uvDx, uvDy).r);
    return finalUV;
}

half ComputeParallaxSelfShadow(
    TEXTURE2D_PARAM(heightMap, heightSamp),
    float2 uv,
    float2 uvDx,
    float2 uvDy,
    float startHeight,
    float3 lightDirTS,
    float heightScale,
    half shadowStrength)
{
    if (shadowStrength <= 0.001h || heightScale <= 0.0001 || lightDirTS.z <= 0.05)
        return 1.0h;

    float startDepth = 1.0 - startHeight;
    float2 rayDir = (lightDirTS.xy / (lightDirTS.z + 0.42)) * heightScale;
    float occluded = 0.0;

    [unroll]
    for (int i = 1; i <= 4; i++)
    {
        float t = (float)i * 0.25;
        float2 sampleUV = uv + rayDir * t;
        float sampleDepth = 1.0 - SAMPLE_TEXTURE2D_GRAD(heightMap, heightSamp, sampleUV, uvDx, uvDy).r;
        float rayDepth = startDepth * (1.0 - t);
        occluded = max(occluded, saturate((rayDepth - sampleDepth) * 4.5));
    }

    return 1.0h - (half)occluded * shadowStrength;
}

#endif
