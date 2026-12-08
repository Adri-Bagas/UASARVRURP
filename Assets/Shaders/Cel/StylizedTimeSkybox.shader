Shader "CozyValley/StylizedTimeSkybox"
{
    Properties
    {
        [Header(Cubemaps)]
        _DayCube ("Day Cubemap (Clouds)", Cube) = "white" {}
        _NightCube ("Night Cubemap (Stars)", Cube) = "black" {}

        [Header(Sky Gradient)]
        _ZenithColor ("Zenith Color", Color) = (0.20, 0.48, 0.85, 1)
        _HorizonColor ("Horizon Color", Color) = (0.72, 0.86, 0.96, 1)
        _GroundColor ("Ground Color", Color) = (0.37, 0.37, 0.37, 1)
        _SkyTint ("Sky Tint", Color) = (0.5, 0.5, 0.5, 1)
        _Exposure ("Exposure", Float) = 1.15
        _AtmosphereThickness ("Atmosphere Thickness", Float) = 1.0
        _NightBlend ("Night Blend", Range(0, 1)) = 0.0
        _CloudTint ("Cloud Tint", Color) = (1, 0.98, 0.95, 1)
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.85

        [Header(Sun)]
        _SunDir ("Sun Direction", Vector) = (0, 0.5, 0.866, 0)
        [HDR] _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.80, 1)
        _SunSize ("Sun Disc Radius (rad)", Range(0.01, 0.15)) = 0.048
        _SunBrightness ("Sun Disc Brightness", Float) = 2.6
        _SunVisibility ("Sun Visibility", Range(0, 1)) = 1.0

        [Header(Moon)]
        _MoonDir ("Moon Direction", Vector) = (0, -0.5, -0.866, 0)
        [HDR] _MoonColor ("Moon Color", Color) = (0.78, 0.86, 1.0, 1)
        _MoonSize ("Moon Disc Radius (rad)", Range(0.01, 0.12)) = 0.036
        _MoonVisibility ("Moon Visibility", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_DayCube);
            SAMPLER(sampler_DayCube);
            TEXTURECUBE(_NightCube);
            SAMPLER(sampler_NightCube);

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SkyTint;
                float _Exposure;
                float _AtmosphereThickness;
                float _NightBlend;
                half4 _CloudTint;
                float _CloudOpacity;

                float4 _SunDir;
                half4 _SunColor;
                float _SunSize;
                float _SunBrightness;
                float _SunVisibility;

                float4 _MoonDir;
                half4 _MoonColor;
                float _MoonSize;
                float _MoonVisibility;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dirWS = input.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 dir = normalize(i.dirWS);
                float up = dir.y;
                float horizonAbove = smoothstep(-0.04, 0.04, up);

                // Sample day & night cubemaps
                half3 dayTex = SAMPLE_TEXTURECUBE(_DayCube, sampler_DayCube, dir).rgb;
                half3 nightTex = SAMPLE_TEXTURECUBE(_NightCube, sampler_NightCube, dir).rgb;

                // Extract stylized clouds from the daytime cubemap
                half skyChroma = saturate(dayTex.b - dayTex.r);
                half cloudLuma = saturate((dayTex.r + dayTex.g + dayTex.b) * 0.333h);
                half cloudMask = smoothstep(0.48h, 0.86h, cloudLuma * (1.0h - skyChroma * 0.65h)) * (half)_CloudOpacity;

                // Atmospheric sky gradient driven by time-of-day colors
                float skyCurve = pow(saturate(up), 0.55);
                half3 dayGradient = lerp(_HorizonColor.rgb, _ZenithColor.rgb, (half)skyCurve);
                half3 groundCol = lerp(_HorizonColor.rgb * 0.75h, _GroundColor.rgb, (half)saturate(-up * 4.0));
                half3 baseSky = lerp(groundCol, dayGradient, (half)horizonAbove);

                // Blend subtle original day cubemap richness during daytime
                baseSky = lerp(baseSky, dayTex * (_SkyTint.rgb * 2.0h), (half)(0.35 * (1.0 - _NightBlend) * horizonAbove));

                // Sun direction & warm horizon scatter during dawn/dusk
                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float horizonScatterBand = exp(-abs(up) * 4.5) * saturate(_AtmosphereThickness - 0.6);
                half3 sunScatter = _SunColor.rgb * (half)(pow(sunDot, 3.0) * 0.55 * horizonScatterBand * _SunVisibility);

                // Clouds absorb time-of-day horizon/sun color
                half3 litCloudColor = lerp(_CloudTint.rgb * lerp(_HorizonColor.rgb, half3(1, 1, 1), 0.45h), _SunColor.rgb * 1.1h, (half)(pow(sunDot, 2.0) * 0.45 * horizonScatterBand));
                half3 dayResult = lerp(baseSky, litCloudColor, cloudMask * (half)horizonAbove) + sunScatter;

                // Night sky blend
                half3 nightSky = nightTex * max(half3(0.18h, 0.22h, 0.34h), _ZenithColor.rgb * 1.4h) + _HorizonColor.rgb * (half)(exp(-abs(up) * 5.0) * 0.35);
                nightSky = lerp(groundCol, nightSky, (half)horizonAbove);

                half3 skyColor = lerp(dayResult, nightSky, (half)_NightBlend) * (half)max(0.25, _Exposure);

                // Visible Sun Disc + Soft Corona (tracks RenderSettings.sun / sunLight)
                float sunCos = dot(dir, sunDir);
                float sunEdgeOuter = cos(_SunSize * 1.18);
                float sunEdgeInner = cos(_SunSize * 0.72);
                float sunDisc = smoothstep(sunEdgeOuter, sunEdgeInner, sunCos);
                float sunHalo = pow(max(0.0, sunCos), 48.0) * 0.45 + pow(max(0.0, sunCos), 8.0) * 0.16;

                // Subtle cloud occlusion in front of the sun disc
                float sunVisibility = _SunVisibility * smoothstep(-0.05, 0.04, up);
                half3 sunContribution = _SunColor.rgb * (half)((sunDisc * _SunBrightness * (1.0 - cloudMask * 0.35) + sunHalo) * sunVisibility);

                // Visible Moon Disc + Soft Cool Halo (tracks moonLight)
                float3 moonDir = normalize(_MoonDir.xyz);
                float moonCos = dot(dir, moonDir);
                float moonEdgeOuter = cos(_MoonSize * 1.12);
                float moonEdgeInner = cos(_MoonSize * 0.75);
                float moonDisc = smoothstep(moonEdgeOuter, moonEdgeInner, moonCos);
                float moonHalo = pow(max(0.0, moonCos), 64.0) * 0.25;
                float moonVisibility = _MoonVisibility * smoothstep(-0.05, 0.05, up);
                half3 moonContribution = _MoonColor.rgb * (half)((moonDisc * 1.5 + moonHalo) * moonVisibility);

                half3 finalColor = skyColor + sunContribution + moonContribution;
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
