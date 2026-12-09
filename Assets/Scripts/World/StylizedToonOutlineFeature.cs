using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CozyValley.World
{
    public class StylizedToonOutlineFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Shader outlineShader;
            [Range(0.35f, 2.5f)] public float outlineThickness = 0.60f;
            [Range(0.2f, 3.0f)] public float depthSensitivity = 1.25f;
            [Range(0.1f, 2.0f)] public float normalSensitivity = 0.45f;
            [Range(15f, 150f)] public float maxDistance = 60f;
            [Range(0.0f, 1.0f)] public float outlineOpacity = 0.58f;
            public Color outlineTint = new Color(0.18f, 0.16f, 0.26f, 1f);
        }

        [SerializeField] private Settings settings = new Settings();

        private Material _material;
        private ToonOutlinePass _pass;

        public void SetOutlineShader(Shader shader)
        {
            settings.outlineShader = shader;
            RecreateMaterial();
        }

        public override void Create()
        {
            RecreateMaterial();
            _pass = new ToonOutlinePass(settings, _material)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType camType = renderingData.cameraData.cameraType;
            if (camType != CameraType.Game && camType != CameraType.SceneView)
                return;
            if (renderingData.cameraData.isPreviewCamera)
                return;

            if (_material == null)
                RecreateMaterial();
            if (_material == null || _pass == null)
                return;

            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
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
            if (settings.outlineShader == null)
                settings.outlineShader = Shader.Find("Hidden/CozyValley/StylizedToonOutlineFullscreen");

            if (_material != null && _material.shader == settings.outlineShader)
                return;

            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
                _material = null;
            }

            if (settings.outlineShader != null)
                _material = CoreUtils.CreateEngineMaterial(settings.outlineShader);
        }

        private sealed class ToonOutlinePass : ScriptableRenderPass
        {
            private static readonly int TintId = Shader.PropertyToID("_OutlineTint");
            private static readonly int ThicknessId = Shader.PropertyToID("_OutlineThickness");
            private static readonly int DepthSensId = Shader.PropertyToID("_DepthSensitivity");
            private static readonly int NormalSensId = Shader.PropertyToID("_NormalSensitivity");
            private static readonly int MaxDistId = Shader.PropertyToID("_MaxDistance");
            private static readonly int OpacityId = Shader.PropertyToID("_OutlineOpacity");
            private static readonly int GrassMaskId = Shader.PropertyToID("_GrassMaskTexture");

            private readonly Settings _settings;
            private Material _material;
            private RTHandle _tempHandle;
            private RTHandle _grassMaskHandle;

            public ToonOutlinePass(Settings settings, Material material)
            {
                _settings = settings;
                _material = material;
                profilingSampler = new ProfilingSampler("CozyValley.ToonOutline");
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
                    name: "_ToonOutlineTemp"
                );

                RenderTextureDescriptor maskDesc = desc;
                maskDesc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                RenderingUtils.ReAllocateIfNeeded(
                    ref _grassMaskHandle,
                    maskDesc,
                    FilterMode.Bilinear,
                    TextureWrapMode.Clamp,
                    name: "_GrassMaskTexture"
                );
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_material == null || _tempHandle == null)
                    return;

                RTHandle source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (source == null || source.rt == null)
                    return;

                _material.SetColor(TintId, _settings.outlineTint);
                _material.SetFloat(ThicknessId, _settings.outlineThickness);
                _material.SetFloat(DepthSensId, _settings.depthSensitivity);
                _material.SetFloat(NormalSensId, _settings.normalSensitivity);
                _material.SetFloat(MaxDistId, _settings.maxDistance);
                _material.SetFloat(OpacityId, _settings.outlineOpacity);

                CommandBuffer cmd = CommandBufferPool.Get();
                using (new ProfilingScope(cmd, profilingSampler))
                {
                    if (_grassMaskHandle != null)
                    {
                        cmd.SetRenderTarget(_grassMaskHandle);
                        cmd.ClearRenderTarget(false, true, Color.black);
                        StylizedGrassRenderer.DrawGrassMask(cmd);
                        cmd.SetGlobalTexture(GrassMaskId, _grassMaskHandle);
                    }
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
                _grassMaskHandle?.Release();
                _grassMaskHandle = null;
            }
        }
    }
}
