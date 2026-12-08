#ifndef COZY_VALLEY_STYLIZED_CEL_CORE_INCLUDED
#define COZY_VALLEY_STYLIZED_CEL_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct CelLightingParams
{
    half3 albedo;
    half3 emission;
    half3 normalWS;
    half3 viewDirWS;
    float3 positionWS;
    float4 shadowCoord;
    half3 ambientSH;

    half celThreshold;
    half celSoftness;
    half midtoneThreshold;
    half midtoneStrength;
    half3 shadowColor;
    half ambientStrength;

    half4 specularColor; // rgb = tint, a = strength
    half specularThreshold;
    half specularSoftness;

    half4 rimColor; // rgb = tint, a = strength
    half rimPower;
    half rimThreshold;
};

float4 ResolveCelShadowCoord(float3 positionWS, float4 vertexShadowCoord)
{
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    return vertexShadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    return TransformWorldToShadowCoord(positionWS);
#else
    return float4(0.0, 0.0, 0.0, 0.0);
#endif
}

half3 ComputeStylizedCelLighting(CelLightingParams p)
{
    half3 normalWS = normalize(p.normalWS);

    Light mainLight = GetMainLight(p.shadowCoord);
    half NdotL = dot(normalWS, (half3)mainLight.direction);

    half litMask = smoothstep(p.celThreshold - p.celSoftness, p.celThreshold + p.celSoftness, NdotL);
    half midMask = smoothstep(p.midtoneThreshold - p.celSoftness, p.midtoneThreshold + p.celSoftness, NdotL);
    half diffuseBand = lerp(midMask * p.midtoneStrength, 1.0h, litMask);

    half shadowCel = smoothstep(0.38h, 0.48h, (half)mainLight.shadowAttenuation) * (half)mainLight.distanceAttenuation;
    half lightTerm = diffuseBand * shadowCel;

    half3 ambient = p.ambientSH * p.ambientStrength;
    half3 shadowFill = p.shadowColor * (ambient + 0.35h);
    half3 litFill = (half3)mainLight.color + ambient;
    half3 lighting = lerp(shadowFill, litFill, lightTerm);

    half3 color = p.albedo * lighting;

    // Stylized Blinn-Phong specular step (skipped when strength is 0)
    if (p.specularColor.a > 0.001h)
    {
        half3 halfVec = SafeNormalize((half3)mainLight.direction + p.viewDirWS);
        half NdotH = saturate(dot(normalWS, halfVec));
        half specStep = smoothstep(p.specularThreshold - p.specularSoftness, p.specularThreshold + p.specularSoftness, NdotH);
        half specMask = litMask * shadowCel * specStep;
        color += specMask * p.specularColor.rgb * p.specularColor.a * (half3)mainLight.color;
    }

    // Sun-masked Fresnel rim highlight (skipped when strength is 0)
    if (p.rimColor.a > 0.001h)
    {
        half fresnel = pow(saturate(1.0h - saturate(dot(normalWS, p.viewDirWS))), max(1.0h, p.rimPower));
        half rimStep = smoothstep(p.rimThreshold - 0.025h, p.rimThreshold + 0.025h, fresnel);
        half rimSunMask = saturate(NdotL * 0.5h + 0.5h) * shadowCel;
        color += rimStep * rimSunMask * p.rimColor.rgb * p.rimColor.a * ((half3)mainLight.color + 0.25h);
    }

#ifdef _ADDITIONAL_LIGHTS
    uint pixelLightCount = GetAdditionalLightsCount();
    for (uint lightIdx = 0u; lightIdx < pixelLightCount; ++lightIdx)
    {
        Light addLight = GetAdditionalLight(lightIdx, p.positionWS);
        half addNdotL = dot(normalWS, (half3)addLight.direction);
        half addCel = smoothstep(p.celThreshold - p.celSoftness, p.celThreshold + p.celSoftness, addNdotL);
        half addAtten = (half)addLight.distanceAttenuation * (half)addLight.shadowAttenuation;
        color += p.albedo * (half3)addLight.color * (addCel * addAtten);
    }
#endif

    color += p.emission;
    return clamp(color, 0.0h, 4.0h);
}

#endif
