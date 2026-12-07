using UnityEngine;
using UnityEngine.Rendering;

namespace CozyValley.TimeSystem
{
    /// <summary>
    /// Applies DayNightPreset lighting, sun/moon transforms, Trilight ambient, fog, and procedural skybox
    /// based on GameTimeManager (or previewHour in Edit Mode).
    /// </summary>
    [ExecuteAlways]
    public class DayNightLightingController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameTimeManager timeManager;
        [SerializeField] private DayNightPreset preset;
        [SerializeField] private Light sunLight;
        [SerializeField] private Light moonLight;

        [Header("Edit Mode Preview")]
        [SerializeField] private bool previewInEditMode = false;
        [SerializeField, Range(0f, 24f)] private float previewHour = 8.5f;

        private Material _originalSkybox;
        private Material _runtimeSkybox;

        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int AtmosphereId = Shader.PropertyToID("_AtmosphereThickness");
        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        private void OnEnable()
        {
            if (timeManager == null)
                timeManager = GetComponent<GameTimeManager>();

            if (Application.isPlaying)
                CloneRuntimeSkybox();
        }

        private void OnDisable()
        {
            RestoreRuntimeSkybox();
        }

        private void Update()
        {
            if (preset == null) return;

            if (Application.isPlaying)
            {
                float nt = timeManager != null ? timeManager.NormalizedTime : 8.5f / 24f;
                ApplyTime(nt);
            }
            else if (previewInEditMode)
            {
                ApplyTime(Mathf.Repeat(previewHour, 24f) / 24f);
            }
        }

        public void ApplyTime(float normalizedTime)
        {
            if (preset == null) return;
            normalizedTime = Mathf.Repeat(normalizedTime, 1f);

            float sunI = preset.sunIntensity.Evaluate(normalizedTime);
            float moonI = preset.moonIntensity.Evaluate(normalizedTime);

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(normalizedTime * 360f - 90f, preset.sunYaw, 0f);
                sunLight.color = preset.sunColor.Evaluate(normalizedTime);
                sunLight.intensity = sunI;
                sunLight.enabled = sunI > 0.005f;
            }

            if (moonLight != null)
            {
                moonLight.transform.rotation = Quaternion.Euler(normalizedTime * 360f + 90f, preset.sunYaw, 0f);
                moonLight.color = preset.moonColor.Evaluate(normalizedTime);
                moonLight.intensity = moonI;
                moonLight.enabled = moonI > 0.005f;
            }

            if (sunLight != null && sunLight.enabled)
                RenderSettings.sun = sunLight;
            else if (moonLight != null && moonLight.enabled)
                RenderSettings.sun = moonLight;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.ambientSkyColor.Evaluate(normalizedTime);
            RenderSettings.ambientEquatorColor = preset.ambientEquatorColor.Evaluate(normalizedTime);
            RenderSettings.ambientGroundColor = preset.ambientGroundColor.Evaluate(normalizedTime);
            RenderSettings.fogColor = preset.fogColor.Evaluate(normalizedTime);

            Material sky = Application.isPlaying && _runtimeSkybox != null ? _runtimeSkybox : RenderSettings.skybox;
            if (sky != null)
            {
                if (sky.HasProperty(ExposureId)) sky.SetFloat(ExposureId, preset.skyExposure.Evaluate(normalizedTime));
                if (sky.HasProperty(AtmosphereId)) sky.SetFloat(AtmosphereId, preset.atmosphereThickness.Evaluate(normalizedTime));
                if (sky.HasProperty(SkyTintId)) sky.SetColor(SkyTintId, preset.skyTint.Evaluate(normalizedTime));
                if (sky.HasProperty(GroundColorId)) sky.SetColor(GroundColorId, preset.skyGroundColor.Evaluate(normalizedTime));
            }
        }

        private void CloneRuntimeSkybox()
        {
            if (RenderSettings.skybox == null || _runtimeSkybox != null) return;
            _originalSkybox = RenderSettings.skybox;
            _runtimeSkybox = new Material(_originalSkybox)
            {
                name = _originalSkybox.name + " (Runtime)",
                hideFlags = HideFlags.DontSave
            };
            RenderSettings.skybox = _runtimeSkybox;
        }

        private void RestoreRuntimeSkybox()
        {
            if (_runtimeSkybox == null) return;
            if (RenderSettings.skybox == _runtimeSkybox)
                RenderSettings.skybox = _originalSkybox;

            if (Application.isPlaying) Destroy(_runtimeSkybox);
            else DestroyImmediate(_runtimeSkybox);
            _runtimeSkybox = null;
        }
    }
}
