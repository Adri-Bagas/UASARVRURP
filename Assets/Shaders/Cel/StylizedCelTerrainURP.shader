Shader "CozyValley/StylizedCelTerrainURP"
{
    Properties
    {
        [Header(Cel Shading Bands)]
        _CelThreshold ("Cel Threshold", Range(-0.5, 0.8)) = 0.24
        _CelSoftness ("Cel Softness", Range(0.005, 0.25)) = 0.08
        _MidtoneThreshold ("Midtone Threshold", Range(-0.5, 0.8)) = -0.08
        _MidtoneStrength ("Midtone Strength", Range(0.0, 1.0)) = 0.48
        _ShadowColor ("Shadow Tint", Color) = (0.28, 0.34, 0.46, 1)
        _AmbientStrength ("Ambient SH Strength", Range(0.0, 1.0)) = 0.40

        // Terrain Engine Properties
        [HideInInspector] _Control ("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3 ("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2 ("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1 ("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0 ("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _MainTex ("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor ("Main Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainHolesTexture ("Holes Map (RGB)", 2D) = "white" {}
        [HideInInspector] [PerRendererData] _NumLayersCount ("Total Layer Count", Float) = 1.0
        [ToggleUI] _EnableInstancedPerPixelNormal ("Enable Instanced per-pixel normal", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry-100"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "SimpleLit"
            "IgnoreProjector" = "False"
            "TerrainCompatible" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CelTerrainVert
            #pragma fragment CelTerrainFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma shader_feature_local _TERRAIN_INSTANCED_PERPIXEL_NORMAL

            #include "StylizedCelCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"

            CBUFFER_START(CelTerrainSettings)
                half _CelThreshold;
                half _CelSoftness;
                half _MidtoneThreshold;
                half _MidtoneStrength;
                half4 _ShadowColor;
                half _AmbientStrength;
            CBUFFER_END

            struct CelTerrainAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct CelTerrainVaryings
            {
                float4 uvMainAndLM : TEXCOORD0;
                float4 uvSplat01   : TEXCOORD1;
                float4 uvSplat23   : TEXCOORD2;
                float3 positionWS  : TEXCOORD3;
                half3 normalWS     : TEXCOORD4;
                half3 vertexSH     : TEXCOORD5;
                float4 shadowCoord : TEXCOORD6;
                float fogCoord     : TEXCOORD7;
                float4 clipPos     : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CelTerrainVaryings CelTerrainVert(CelTerrainAttributes v)
            {
                CelTerrainVaryings o = (CelTerrainVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TerrainInstancing(v.positionOS, v.normalOS, v.texcoord);

                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.uvMainAndLM.xy = v.texcoord;
                o.uvMainAndLM.zw = v.texcoord * unity_LightmapST.xy + unity_LightmapST.zw;
                o.uvSplat01.xy = TRANSFORM_TEX(v.texcoord, _Splat0);
                o.uvSplat01.zw = TRANSFORM_TEX(v.texcoord, _Splat1);
                o.uvSplat23.xy = TRANSFORM_TEX(v.texcoord, _Splat2);
                o.uvSplat23.zw = TRANSFORM_TEX(v.texcoord, _Splat3);

                o.normalWS = (half3)TransformObjectToWorldNormal(v.normalOS);
                o.vertexSH = SampleSH(o.normalWS);
                o.positionWS = posInputs.positionWS;
                o.clipPos = posInputs.positionCS;
                o.shadowCoord = 0.0;
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                o.shadowCoord = GetShadowCoord(posInputs);
#endif
                o.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 CelTerrainFrag(CelTerrainVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 splatUV = (i.uvMainAndLM.xy * (_Control_TexelSize.zw - 1.0f) + 0.5f) * _Control_TexelSize.xy;
                half4 splatControl = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                half weight = dot(splatControl, 1.0h);
                splatControl /= (weight + HALF_MIN);

                half3 d0 = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, i.uvSplat01.xy).rgb * _DiffuseRemapScale0.rgb;
                half3 d1 = SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, i.uvSplat01.zw).rgb * _DiffuseRemapScale1.rgb;
                half3 d2 = SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, i.uvSplat23.xy).rgb * _DiffuseRemapScale2.rgb;
                half3 d3 = SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, i.uvSplat23.zw).rgb * _DiffuseRemapScale3.rgb;
                half3 albedo = d0 * splatControl.r + d1 * splatControl.g + d2 * splatControl.b + d3 * splatControl.a;

                half3 normalWS = i.normalWS;
#ifdef ENABLE_TERRAIN_PERPIXEL_NORMAL
                float2 sampleCoords = (i.uvMainAndLM.xy / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
                normalWS = (half3)TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sampleCoords).rgb * 2.0 - 1.0));
#endif

                CelLightingParams p;
                p.albedo = albedo;
                p.emission = half3(0.0h, 0.0h, 0.0h);
                p.normalWS = normalWS;
                p.viewDirWS = (half3)GetWorldSpaceNormalizeViewDir(i.positionWS);
                p.positionWS = i.positionWS;
                p.shadowCoord = ResolveCelShadowCoord(i.positionWS, i.shadowCoord);
                p.ambientSH = i.vertexSH;

                p.celThreshold = _CelThreshold;
                p.celSoftness = _CelSoftness;
                p.midtoneThreshold = _MidtoneThreshold;
                p.midtoneStrength = _MidtoneStrength;
                p.shadowColor = _ShadowColor.rgb;
                p.ambientStrength = _AmbientStrength;

                p.specularColor = half4(1.0h, 1.0h, 1.0h, 0.0h);
                p.specularThreshold = 0.95h;
                p.specularSoftness = 0.03h;

                p.rimColor = half4(1.0h, 1.0h, 1.0h, 0.0h);
                p.rimPower = 3.5h;
                p.rimThreshold = 0.55h;

                half3 color = ComputeStylizedCelLighting(p) * weight;
                color = MixFog(color, i.fogCoord);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex TerrainDepthNormVert
            #pragma fragment TerrainDepthNormFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma shader_feature_local _TERRAIN_INSTANCED_PERPIXEL_NORMAL

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"

            struct TerrainNormAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct TerrainNormVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half3 normalWS    : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TerrainNormVaryings TerrainDepthNormVert(TerrainNormAttributes v)
            {
                TerrainNormVaryings o = (TerrainNormVaryings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TerrainInstancing(v.positionOS, v.normalOS, v.texcoord);

                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.texcoord;
                o.normalWS = (half3)NormalizeNormalPerVertex(TransformObjectToWorldNormal(v.normalOS));
                return o;
            }

            half4 TerrainDepthNormFrag(TerrainNormVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normalWS = input.normalWS;
#ifdef ENABLE_TERRAIN_PERPIXEL_NORMAL
                float2 sampleCoords = (input.uv / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
                normalWS = (half3)TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sampleCoords).rgb * 2.0 - 1.0));
#endif
#if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize((float3)normalWS);
                float2 octN = PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(octN * 0.5 + 0.5)), 0.0h);
#else
                return half4(NormalizeNormalPerPixel(normalWS), 0.0h);
#endif
            }
            ENDHLSL
        }
    }

    Dependency "AddPassShader" = "Hidden/CozyValley/StylizedCelTerrainAddURP"
    Fallback "Universal Render Pipeline/Terrain/Lit"
}
