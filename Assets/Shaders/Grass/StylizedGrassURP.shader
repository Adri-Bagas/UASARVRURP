Shader "CozyValley/StylizedGrassURP"
{
    Properties
    {
        [Header(BotW Gradient and Aging)]
        _RootColor ("Root Base Color", Color) = (0.08, 0.22, 0.08, 1)
        _YoungTipColor ("Young Lush Tip Color", Color) = (0.32, 0.72, 0.22, 1)
        _OldTipColor ("Mature Green Tip Color", Color) = (0.38, 0.78, 0.26, 1)
        _GradientPower ("Gradient Power", Range(0.3, 2.5)) = 0.75

        [Header(Terrain Root Blending)]
        _TerrainColorMap ("Terrain Color Map", 2D) = "gray" {}
        _TerrainBlendStrength ("Terrain Blend Strength", Range(0.0, 1.0)) = 0.45
        _TerrainPos ("Terrain Position", Vector) = (-225, 0, -225, 0)
        _InvTerrainSize ("Inv Terrain Size", Vector) = (0.001111, 0.007143, 0.001111, 0)

        [Header(Toon Cel Lighting)]
        _CelThreshold ("Cel Threshold", Range(-0.5, 0.8)) = 0.30
        _CelSoftness ("Cel Softness", Range(0.01, 0.4)) = 0.18
        _ShadowTint ("Shadow Tint", Color) = (0.21, 0.31, 0.36, 1)
        _AmbientBoost ("Ambient Fill", Range(0.0, 1.0)) = 0.42

        [Header(Wind and Cloud Wave Tinting)]
        _WindDirNorm ("Normalized Wind Dir (XZ)", Vector) = (0.8, 0.6, 0, 0)
        _WindSpeed ("Wind Speed", Float) = 1.6
        _WindStrength ("Wind Sway Strength", Float) = 0.16
        _WindWaveFreq ("Wind Wave Frequency", Float) = 0.075
        _WindTintColor ("Wind Wave Tint", Color) = (0.48, 0.84, 0.32, 1)
        _WindTintStrength ("Wind Tint Strength", Range(0.0, 0.6)) = 0.14
        _CloudScale ("Cloud Shadow Scale", Float) = 0.014
        _CloudSpeed ("Cloud Shadow Speed", Float) = 0.02
        _CloudShadowStrength ("Cloud Shadow Strength", Range(0.0, 0.5)) = 0.15

        [Header(Interaction and Distance Cull)]
        _PlayerBendStrength ("Player Bend Strength", Range(0.0, 1.5)) = 0.60
        _MaxDrawDistance ("Max Draw Distance", Float) = 110.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        struct GrassInstance
        {
            float3 position;
            float rotationY;
            float2 scale;
            float hash;
            float age;
            float lodFade;
        };

        StructuredBuffer<GrassInstance> _VisibleGrassBuffer;
        float _GrassTime;
        float4 _GrassInteractorPos; // xyz = player pos, w = bend radius
        float4 _GrassFrustumPlanes[6];

        TEXTURE2D(_TerrainColorMap);
        SAMPLER(sampler_TerrainColorMap);

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _YoungTipColor;
            half4 _OldTipColor;
            float _GradientPower;
            float _TerrainBlendStrength;
            float4 _TerrainPos;
            float4 _InvTerrainSize;
            float _CelThreshold;
            float _CelSoftness;
            half4 _ShadowTint;
            half _AmbientBoost;
            float4 _WindDirNorm;
            float _WindSpeed;
            float _WindStrength;
            float _WindWaveFreq;
            half4 _WindTintColor;
            half _WindTintStrength;
            float _CloudScale;
            float _CloudSpeed;
            half _CloudShadowStrength;
            float _PlayerBendStrength;
            float _MaxDrawDistance;
        CBUFFER_END

        bool IsVertexGroupCulled(GrassInstance inst)
        {
            if (inst.lodFade <= 0.005)
                return true;

            float3 delta = inst.position - _WorldSpaceCameraPos;
            if (dot(delta, delta) > _MaxDrawDistance * _MaxDrawDistance)
                return true;

            float3 center = inst.position + float3(0.0, 0.40, 0.0);
            [unroll]
            for (int i = 0; i < 6; i++)
            {
                float4 p = _GrassFrustumPlanes[i];
                if (dot(p.xyz, center) + p.w + 1.0 < 0.0)
                    return true;
            }
            return false;
        }

        struct GrassVertexData
        {
            float4 positionCS;
            float3 worldPos;
            half3 worldNormal;
            half3 bladeColor;
            half rootBlend;
            half windWave;
        };

        GrassVertexData ComputeGrassVertex(float3 positionOS, float3 normalOS, float heightFactor, GrassInstance inst)
        {
            GrassVertexData v;
            v.worldPos = inst.position;
            v.worldNormal = half3(0, 1, 0);
            v.bladeColor = _RootColor.rgb;
            v.rootBlend = 0.0h;
            v.windWave = 0.0h;

            if (IsVertexGroupCulled(inst))
            {
                v.positionCS = float4(2.0, 2.0, 2.0, 1.0); // Degenerate zero-area outside NDC
                return v;
            }

            float width = inst.scale.x;
            float height = inst.scale.y * inst.lodFade;
            float3 scaled = float3(positionOS.x * width, positionOS.y * height, positionOS.z * width);

            float s, c;
            sincos(inst.rotationY, s, c);
            float3 rotated = float3(
                scaled.x * c + scaled.z * s,
                scaled.y,
                -scaled.x * s + scaled.z * c
            );
            float3 rotNormal = float3(
                normalOS.x * c + normalOS.z * s,
                normalOS.y,
                -normalOS.x * s + normalOS.z * c
            );

            float3 worldPos = inst.position + rotated;

            // Smooth, coherent wind: strictly uses _GrassTime + world position + stable cell hash (never SV_InstanceID!)
            // Bottom vertices have heightFactor == 0 so roots stay planted cleanly on terrain.
            float bend = heightFactor * heightFactor;
            float2 windDir = _WindDirNorm.xy;
            float phase = dot(inst.position.xz, windDir) * _WindWaveFreq - _GrassTime * _WindSpeed;
            float localPhase = inst.hash * 6.2831853;

            float waveMain = cos(phase + localPhase * 0.25);
            float waveDetail = sin(phase * 1.65 + localPhase) * 0.30;
            float sway = (waveMain + waveDetail) * _WindStrength * bend;

            worldPos.xz += windDir * sway;
            worldPos.x += -windDir.y * waveDetail * _WindStrength * 0.25 * bend;
            worldPos.y -= abs(sway) * 0.22 * inst.scale.y;

            // Radial player push-away bend
            if (_GrassInteractorPos.w > 0.01)
            {
                float3 diff = inst.position - _GrassInteractorPos.xyz;
                float distSq = dot(diff, diff);
                float radSq = _GrassInteractorPos.w * _GrassInteractorPos.w;
                if (distSq < radSq && distSq > 1e-5)
                {
                    float dist = sqrt(distSq);
                    float push = 1.0 - dist / _GrassInteractorPos.w;
                    push = push * push * _PlayerBendStrength * bend;
                    float2 awayXZ = normalize(diff.xz + float2(1e-5, 0.0));
                    worldPos.xz += awayXZ * push;
                    worldPos.y -= push * 0.32;
                }
            }

            v.worldPos = worldPos;
            v.positionCS = TransformWorldToHClip(worldPos);
            // Bias normal upward for cohesive BotW grassy carpet look while retaining subtle 3D facet shading
            v.worldNormal = normalize((half3)lerp(rotNormal, float3(0.0, 1.0, 0.0), 0.78));

            half gradT = (half)pow(max(saturate(heightFactor), 1e-4), _GradientPower);
            half3 tipCol = lerp(_YoungTipColor.rgb, _OldTipColor.rgb, (half)inst.age);
            half3 baseGrad = lerp(_RootColor.rgb, tipCol, gradT);
            half instTint = lerp(0.92h, 1.10h, (half)inst.hash);
            v.bladeColor = baseGrad * instTint;
            v.rootBlend = (half)pow(max(saturate(1.0 - heightFactor), 1e-4), 1.45) * (half)_TerrainBlendStrength;
            v.windWave = (half)saturate(waveMain * 0.5 + 0.5) * gradT;
            return v;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                half3 worldNormal : TEXCOORD1;
                half3 bladeColor : TEXCOORD2;
                float2 terrainUV : TEXCOORD3;
                half2 factors : TEXCOORD4; // x = rootBlend, y = windWave
                float fogCoord : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                GrassInstance inst = _VisibleGrassBuffer[input.instanceID];
                GrassVertexData g = ComputeGrassVertex(input.positionOS, input.normalOS, input.uv.y, inst);

                o.positionCS = g.positionCS;
                o.worldPos = g.worldPos;
                o.worldNormal = g.worldNormal;
                o.bladeColor = g.bladeColor;
                o.terrainUV = saturate((inst.position.xz - _TerrainPos.xz) * _InvTerrainSize.xz);
                o.factors = half2(g.rootBlend, g.windWave);
                o.fogCoord = ComputeFogFactor(g.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 terrainCol = SAMPLE_TEXTURE2D(_TerrainColorMap, sampler_TerrainColorMap, i.terrainUV).rgb;
                half3 albedo = lerp(i.bladeColor, terrainCol, i.factors.x);

                // Sweeping wind tint & cloud shadow wave
                albedo = lerp(albedo, _WindTintColor.rgb, i.factors.y * _WindTintStrength);

                float2 cloudUV = i.worldPos.xz * _CloudScale + _WindDirNorm.xy * (_GrassTime * _CloudSpeed);
                float cloudPatch = sin(cloudUV.x * 3.1 + cos(cloudUV.y * 2.7)) * sin(cloudUV.y * 2.3 + 1.2);
                albedo *= 1.0h - (half)saturate(cloudPatch * 0.5 + 0.5) * _CloudShadowStrength;

                // Lightweight 2-band cel shading + ambient fill (zero specular, zero alpha-clipping)
                float4 shadowCoord = TransformWorldToShadowCoord(i.worldPos);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = dot(i.worldNormal, (half3)mainLight.direction);
                half cel = smoothstep((half)(_CelThreshold - _CelSoftness), (half)(_CelThreshold + _CelSoftness), NdotL);
                half lightTerm = cel * mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 ambient = SampleSH(i.worldNormal) * _AmbientBoost;
                half3 lighting = lerp(_ShadowTint.rgb * (ambient + 0.35h), (half3)mainLight.color + ambient, lightTerm);

                half3 finalColor = clamp(albedo * lighting, 0.0h, 4.0h);
                finalColor = MixFog(finalColor, i.fogCoord);
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            struct AttributesDepth
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
            };

            VaryingsDepth vertDepth(AttributesDepth input)
            {
                VaryingsDepth o;
                GrassInstance inst = _VisibleGrassBuffer[input.instanceID];
                GrassVertexData g = ComputeGrassVertex(input.positionOS, input.normalOS, input.uv.y, inst);
                o.positionCS = g.positionCS;
                return o;
            }

            half fragDepth(VaryingsDepth i) : SV_Target
            {
                return 0.0h;
            }
            ENDHLSL
        }

        Pass
        {
            Name "GrassMask"
            Tags { "LightMode" = "GrassMask" }

            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vertMask
            #pragma fragment fragMask

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct AttributesMask
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct VaryingsMask
            {
                float4 positionCS : SV_POSITION;
            };

            VaryingsMask vertMask(AttributesMask input)
            {
                VaryingsMask o;
                GrassInstance inst = _VisibleGrassBuffer[input.instanceID];
                GrassVertexData g = ComputeGrassVertex(input.positionOS, input.normalOS, input.uv.y, inst);
                o.positionCS = g.positionCS;
                return o;
            }

            half fragMask(VaryingsMask i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneDepth = SampleSceneDepth(screenUV);
#if UNITY_REVERSED_Z
                if (i.positionCS.z < sceneDepth - 0.0002)
                    discard;
#else
                if (i.positionCS.z > sceneDepth + 0.0002)
                    discard;
#endif
                return 1.0h;
            }
            ENDHLSL
        }
    }
}
