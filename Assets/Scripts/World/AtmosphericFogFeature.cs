using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CozyValley.World
{
    public class AtmosphericFogFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Shader fogShader;
            public bool renderInSceneView = true;

            [Header("Distance Fog (Render-Distance Blend)")]
            [Min(0f)] public float startDistance = 55f;
            [Min(10f)] public float endDistance = 540f;
            [Range(0.2f, 4.0f)] public float distanceDensity = 1.35f;
            [Range(0f, 1f)] public float maxOpacity = 0.88f;

            [Header("Volumetric Valley Height Mist")]
            public float heightBaseY = 12f;
            [Range(0.005f, 0.2f)] public float heightFalloff = 0.028f;
            [Range(0f, 1.5f)] public float heightDensity = 0.30f;

            [Header("Animated Mist Wisps")]
            [Range(0.002f, 0.1f)] public float noiseScale = 0.018f;
            [Range(0f, 2f)] public float noiseSpeed = 0.35f;
            [Range(0f, 1f)] public float noiseStrength = 0.28f;

            [Header("Sun Scattering & Horizon")]
            [Range(0f, 1.5f)] public float sunScatterStrength = 0.36f;
            [Range(1f, 24f)] public float sunScatterPower = 6.0f;
            [Range(0f, 0.6f)] public float horizonMistStrength = 0.22f;
        }

        [SerializeField] private Settings settings = new Settings();

        private Material _material;
        private AtmosphericFogPass _pass;

        private void OnValidate()
        {
            if (settings.fogShader == null)
                settings.fogShader = Shader.Find("Hidden/CozyValley/AtmosphericFogFullscreen");
        }

        public override void Create()
        {
            RecreateMaterial();
            _pass = new AtmosphericFogPass(settings, _material)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType camType = renderingData.cameraData.cameraType;
            if (camType == CameraType.SceneView && !settings.renderInSceneView)
                return;
            if (camType != CameraType.Game && camType != CameraType.SceneView)
                return;
            if (renderingData.cameraData.renderType != CameraRenderType.Base)
                return;
            if (renderingData.cameraData.isPreviewCamera)
                return;
            if (settings.maxOpacity <= 0.001f)
                return;

            if (_material == null)
                RecreateMaterial();
            if (_material == null || _pass == null)
                return;

            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            _pass.UpdateMaterial(_material);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Dispose();
            _pass = null;
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
                _material = null;
            }
        }

        private void RecreateMaterial()
        {
            if (settings.fogShader == null)
                settings.fogShader = Shader.Find("Hidden/CozyValley/AtmosphericFogFullscreen");

            if (_material != null && _material.shader == settings.fogShader)
                return;

            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
                _material = null;
            }

            if (settings.fogShader != null)
                _material = CoreUtils.CreateEngineMaterial(settings.fogShader);
        }

        private sealed class AtmosphericFogPass : ScriptableRenderPass
        {
            private static readonly int FogColorId = Shader.PropertyToID("_FogColor");
            private static readonly int ZenithFogColorId = Shader.PropertyToID("_ZenithFogColor");
            private static readonly int SkyZenithId = Shader.PropertyToID("_ZenithColor");
            private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
            private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");

            private static readonly int StartDistId = Shader.PropertyToID("_StartDistance");
            private static readonly int EndDistId = Shader.PropertyToID("_EndDistance");
            private static readonly int DistDensityId = Shader.PropertyToID("_DistanceDensity");
            private static readonly int MaxOpacityId = Shader.PropertyToID("_MaxOpacity");

            private static readonly int HeightBaseId = Shader.PropertyToID("_HeightBase");
            private static readonly int HeightFalloffId = Shader.PropertyToID("_HeightFalloff");
            private static readonly int HeightDensityId = Shader.PropertyToID("_HeightDensity");

            private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
            private static readonly int NoiseSpeedId = Shader.PropertyToID("_NoiseSpeed");
            private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");

            private static readonly int SunScatterStrengthId = Shader.PropertyToID("_SunScatterStrength");
            private static readonly int SunScatterPowerId = Shader.PropertyToID("_SunScatterPower");
            private static readonly int HorizonMistStrengthId = Shader.PropertyToID("_HorizonMistStrength");

            private readonly Settings _settings;
            private Material _material;
            private RTHandle _tempHandle;

            public AtmosphericFogPass(Settings settings, Material material)
            {
                _settings = settings;
                _material = material;
                profilingSampler = new ProfilingSampler("CozyValley.AtmosphericFog");
            }

            public void UpdateMaterial(Material material)
            {
                _material = material;
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                RenderTextureDescriptor desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                RenderingUtils.ReAllocateIfNeeded(
                    ref _tempHandle,
                    desc,
                    FilterMode.Bilinear,
                    TextureWrapMode.Clamp,
                    name: "_AtmosphericFogTemp"
                );
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_material == null || _tempHandle == null)
                    return;

                RTHandle source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (source == null || source.rt == null)
                    return;

                // Sync seamlessly with DayNightLightingController's fogColor & skybox zenith
                Color fogCol = RenderSettings.fogColor;
                Color skyZenith = (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty(SkyZenithId))
                    ? RenderSettings.skybox.GetColor(SkyZenithId)
                    : RenderSettings.ambientSkyColor;
                Color zenithCol = Color.Lerp(fogCol, skyZenith, 0.65f);

                Light sun = RenderSettings.sun;
                Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
                float scatterScale = (sun != null && sun.enabled) ? Mathf.Clamp01(sun.intensity) : 0f;
                Color sunCol = sun != null ? sun.color * scatterScale : Color.clear;

                _material.SetColor(FogColorId, fogCol);
                _material.SetColor(ZenithFogColorId, zenithCol);
                _material.SetColor(SunColorId, sunCol);
                _material.SetVector(SunDirectionId, new Vector4(toSun.x, toSun.y, toSun.z, 0f));

                _material.SetFloat(StartDistId, _settings.startDistance);
                _material.SetFloat(EndDistId, Mathf.Max(_settings.startDistance + 10f, _settings.endDistance));
                _material.SetFloat(DistDensityId, _settings.distanceDensity);
                _material.SetFloat(MaxOpacityId, _settings.maxOpacity);

                _material.SetFloat(HeightBaseId, _settings.heightBaseY);
                _material.SetFloat(HeightFalloffId, _settings.heightFalloff);
                _material.SetFloat(HeightDensityId, _settings.heightDensity);

                _material.SetFloat(NoiseScaleId, _settings.noiseScale);
                _material.SetFloat(NoiseSpeedId, _settings.noiseSpeed);
                _material.SetFloat(NoiseStrengthId, _settings.noiseStrength);

                _material.SetFloat(SunScatterStrengthId, _settings.sunScatterStrength);
                _material.SetFloat(SunScatterPowerId, _settings.sunScatterPower);
                _material.SetFloat(HorizonMistStrengthId, _settings.horizonMistStrength);

                CommandBuffer cmd = CommandBufferPool.Get();
                using (new ProfilingScope(cmd, profilingSampler))
                {
                    Blitter.BlitCameraTexture(cmd, source, _tempHandle, _material, 0);
                    Blitter.BlitCameraTexture(cmd, _tempHandle, source);
                }
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose()
            {
                _tempHandle?.Release();
                _tempHandle = null;
            }
        }
    }
}
