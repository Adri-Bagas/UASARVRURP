Shader "Hidden/CozyValley/StylizedToonOutlineFullscreen"
{
    Properties
    {
        _OutlineTint ("Outline Ink Tint", Color) = (0.18, 0.16, 0.26, 1)
        _OutlineThickness ("Outline Thickness", Float) = 0.60
        _DepthSensitivity ("Depth Sensitivity", Float) = 1.25
        _NormalSensitivity ("Normal Sensitivity", Float) = 0.45
        _MaxDistance ("Max Distance", Float) = 60.0
        _OutlineOpacity ("Outline Opacity", Range(0.0, 1.0)) = 0.58
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "StylizedToonOutline"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_GrassMaskTexture);
            float4 _BlitTexture_TexelSize;

            half4 _OutlineTint;
            float _OutlineThickness;
            float _DepthSensitivity;
            float _NormalSensitivity;
            float _MaxDistance;
            half _OutlineOpacity;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float rawDepth = SampleSceneDepth(uv);
#if UNITY_REVERSED_Z
                if (rawDepth <= 0.00001)
                    return sceneCol;
#else
                if (rawDepth >= 0.99999)
                    return sceneCol;
#endif

                float centerDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (centerDepth > _MaxDistance)
                    return sceneCol;

                float2 texel = (_BlitTexture_TexelSize.xy > 0.0)
                    ? _BlitTexture_TexelSize.xy
                    : (1.0 / max(_ScreenParams.xy, float2(1.0, 1.0)));

                float2 off = texel * _OutlineThickness;
                float2 uv0 = uv + float2(-off.x, -off.y);
                float2 uv1 = uv + float2( off.x,  off.y);
                float2 uv2 = uv + float2( off.x, -off.y);
                float2 uv3 = uv + float2(-off.x,  off.y);

                // Roberts-Cross depth edge with grazing-angle compensation
                float d0 = LinearEyeDepth(SampleSceneDepth(uv0), _ZBufferParams);
                float d1 = LinearEyeDepth(SampleSceneDepth(uv1), _ZBufferParams);
                float d2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
                float d3 = LinearEyeDepth(SampleSceneDepth(uv3), _ZBufferParams);

                float dGradA = d1 - d0;
                float dGradB = d3 - d2;
                float depthEdge = sqrt(dGradA * dGradA + dGradB * dGradB) / max(0.5, centerDepth);

                float3 centerNormalWS = normalize(SampleSceneNormals(uv));
                float3 worldPos = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 viewDirWS = normalize(_WorldSpaceCameraPos - worldPos);
                float fresnelAngle = 1.0 - abs(dot(centerNormalWS, viewDirWS));
                float angleScale = 1.0 + fresnelAngle * fresnelAngle * 5.0;
                depthEdge = smoothstep(0.06 * angleScale, 0.14 * angleScale, depthEdge * _DepthSensitivity);

                // Roberts-Cross normal edge for interior toon creases
                float3 n0 = SampleSceneNormals(uv0);
                float3 n1 = SampleSceneNormals(uv1);
                float3 n2 = SampleSceneNormals(uv2);
                float3 n3 = SampleSceneNormals(uv3);

                float3 nDiffA = n1 - n0;
                float3 nDiffB = n3 - n2;
                float normalEdge = sqrt(dot(nDiffA, nDiffA) + dot(nDiffB, nDiffB));
                normalEdge = smoothstep(0.45, 0.90, normalEdge * _NormalSensitivity);

                half grassCenter = SAMPLE_TEXTURE2D_X(_GrassMaskTexture, sampler_LinearClamp, UnityStereoTransformScreenSpaceTex(uv)).r;
                half grass0 = SAMPLE_TEXTURE2D_X(_GrassMaskTexture, sampler_LinearClamp, UnityStereoTransformScreenSpaceTex(uv0)).r;
                half grass1 = SAMPLE_TEXTURE2D_X(_GrassMaskTexture, sampler_LinearClamp, UnityStereoTransformScreenSpaceTex(uv1)).r;
                half grass2 = SAMPLE_TEXTURE2D_X(_GrassMaskTexture, sampler_LinearClamp, UnityStereoTransformScreenSpaceTex(uv2)).r;
                half grass3 = SAMPLE_TEXTURE2D_X(_GrassMaskTexture, sampler_LinearClamp, UnityStereoTransformScreenSpaceTex(uv3)).r;
                half grassMask = max(grassCenter, max(max(grass0, grass1), max(grass2, grass3)));

                half distFade = (half)(1.0 - smoothstep(_MaxDistance * 0.55, _MaxDistance, centerDepth));
                half edge = max((half)depthEdge, (half)normalEdge) * distFade * (1.0h - saturate(grassMask * 1.5h));

                half3 outlined = lerp(sceneCol.rgb, sceneCol.rgb * _OutlineTint.rgb, edge * _OutlineOpacity);
                return half4(outlined, sceneCol.a);
            }
            ENDHLSL
        }
    }
}
