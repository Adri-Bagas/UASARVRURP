Shader "Hidden/CozyValley/AtmosphericFogFullscreen"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.80, 0.88, 0.93, 1.0)
        _ZenithFogColor ("Zenith Fog Tint", Color) = (0.55, 0.72, 0.92, 1.0)
        _SunColor ("Sun Scatter Color", Color) = (1.0, 0.88, 0.68, 1.0)
        _SunDirection ("Sun Direction (WS, toward sun)", Vector) = (0, 0.5, 0.866, 0)

        _StartDistance ("Start Distance", Float) = 65.0
        _EndDistance ("End Distance", Float) = 480.0
        _DistanceDensity ("Distance Density", Float) = 1.65
        _MaxOpacity ("Max Distance Opacity", Range(0, 1)) = 0.96

        _HeightBase ("Height Fog Base Y", Float) = 14.0
        _HeightFalloff ("Height Falloff", Float) = 0.045
        _HeightDensity ("Height Fog Density", Range(0, 2)) = 0.45

        _NoiseScale ("Mist Noise Scale", Float) = 0.018
        _NoiseSpeed ("Mist Drift Speed", Float) = 0.35
        _NoiseStrength ("Mist Noise Strength", Range(0, 1)) = 0.28

        _SunScatterStrength ("Sun Scattering Strength", Range(0, 2)) = 0.38
        _SunScatterPower ("Sun Scattering Power", Float) = 6.0
        _HorizonMistStrength ("Horizon Seam Blend", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "AtmosphericVolumetricFog"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _FogColor;
            half4 _ZenithFogColor;
            half4 _SunColor;
            float4 _SunDirection;

            float _StartDistance;
            float _EndDistance;
            float _DistanceDensity;
            float _MaxOpacity;

            float _HeightBase;
            float _HeightFalloff;
            float _HeightDensity;

            float _NoiseScale;
            float _NoiseSpeed;
            float _NoiseStrength;

            float _SunScatterStrength;
            float _SunScatterPower;
            float _HorizonMistStrength;

            // Cheap procedural value noise for volumetric-feeling drifting mist wisps
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float SampleMistNoise(float2 worldXZ)
            {
                float2 uv1 = worldXZ * _NoiseScale + float2(_Time.y * _NoiseSpeed * 0.14, _Time.y * _NoiseSpeed * 0.08);
                float2 uv2 = worldXZ * (_NoiseScale * 2.15) - float2(_Time.y * _NoiseSpeed * 0.10, _Time.y * _NoiseSpeed * 0.16);
                return ValueNoise(uv1) * 0.65 + ValueNoise(uv2) * 0.35;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float rawDepth = SampleSceneDepth(uv);

                float3 camPos = GetCameraPositionWS();
                float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 delta = worldPos - camPos;
                float dist = length(delta);
                float3 viewDir = delta / max(dist, 0.0001);

                // Sun in-scattering (Mie-like forward glow in the fog)
                float3 sunDir = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(viewDir, sunDir));
                float sunScatter = pow(sunDot, max(1.0, _SunScatterPower)) * _SunScatterStrength;
                half3 fogBaseCol = lerp(_FogColor.rgb, _ZenithFogColor.rgb, (half)(0.30 + saturate(viewDir.y) * 0.50));
                half3 fogFinalCol = fogBaseCol + _SunColor.rgb * (half)sunScatter;

                // Skybox pixels sit strictly at the far clear value (0 in reversed-Z, 1 in standard-Z)
            #if UNITY_REVERSED_Z
                bool isSky = (rawDepth <= 0.0000005);
            #else
                bool isSky = (rawDepth >= 0.9999995);
            #endif

                if (isSky)
                {
                    float horizonBand = exp(-abs(viewDir.y) * 14.0) * smoothstep(-0.04, 0.04, viewDir.y + 0.04);
                    half skyMist = (half)(horizonBand * _HorizonMistStrength);
                    return half4(lerp(sceneCol.rgb, fogFinalCol, skyMist), sceneCol.a);
                }

                // 1. Smooth continuous distance fog (no sharp cutoff line along mountain ridges)
                float distRange = max(1.0, _EndDistance - _StartDistance);
                float normDist = saturate((dist - _StartDistance) / distRange);
                float expFog = 1.0 - exp(-normDist * _DistanceDensity * 1.85);
                float distFog = saturate(lerp(expFog, smoothstep(0.0, 1.0, normDist), 0.35)) * _MaxOpacity;

                // 2. Volumetric-style height mist pooling in valleys + drifting noise wisps
                float heightAboveBase = max(0.0, worldPos.y - _HeightBase);
                float heightFactor = exp(-heightAboveBase * _HeightFalloff);

                float nearFade = smoothstep(18.0, 110.0, dist);
                float mistNoise = SampleMistNoise(worldPos.xz);
                float noiseMod = lerp(1.0, 0.55 + mistNoise * 0.90, _NoiseStrength);
                float heightFog = saturate(heightFactor * _HeightDensity * nearFade * noiseMod);

                // Combine distance fog and valley height mist smoothly
                float totalFog = saturate(1.0 - (1.0 - distFog) * (1.0 - heightFog * 0.65));
                totalFog = min(totalFog, _MaxOpacity);

                half3 result = lerp(sceneCol.rgb, fogFinalCol, (half)totalFog);
                return half4(result, sceneCol.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
