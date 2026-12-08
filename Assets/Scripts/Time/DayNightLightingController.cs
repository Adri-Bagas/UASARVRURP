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
        private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
        private static readonly int NightBlendId = Shader.PropertyToID("_NightBlend");
        private static readonly int CloudTintId = Shader.PropertyToID("_CloudTint");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunVisibilityId = Shader.PropertyToID("_SunVisibility");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int MoonVisibilityId = Shader.PropertyToID("_MoonVisibility");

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
                float exposure = preset.skyExposure.Evaluate(normalizedTime);
                float atmosphere = preset.atmosphereThickness.Evaluate(normalizedTime);
                Color skyTint = preset.skyTint.Evaluate(normalizedTime);
                Color groundCol = preset.skyGroundColor.Evaluate(normalizedTime);

                if (sky.HasProperty(ExposureId)) sky.SetFloat(ExposureId, exposure);
                if (sky.HasProperty(AtmosphereId)) sky.SetFloat(AtmosphereId, atmosphere);
                if (sky.HasProperty(SkyTintId)) sky.SetColor(SkyTintId, skyTint);
                if (sky.HasProperty(GroundColorId)) sky.SetColor(GroundColorId, groundCol);

                // StylizedTimeSkybox properties
                Vector3 sunDir = sunLight != null ? -sunLight.transform.forward : Vector3.up;
                Vector3 moonDir = moonLight != null ? -moonLight.transform.forward : Vector3.down;
                Color sunCol = preset.sunColor.Evaluate(normalizedTime);
                Color moonCol = preset.moonColor.Evaluate(normalizedTime);
                Color ambientSky = preset.ambientSkyColor.Evaluate(normalizedTime);
                Color horizonCol = preset.fogColor.Evaluate(normalizedTime);

                float sunVis = sunLight != null
                    ? Mathf.Clamp01((sunDir.y + 0.06f) / 0.14f) * Mathf.Clamp01(sunI / 0.20f)
                    : 0f;
                float moonVis = moonLight != null
                    ? Mathf.Clamp01((moonDir.y + 0.06f) / 0.14f) * Mathf.Clamp01(moonI / 0.12f)
                    : 0f;
                float nightBlend = Mathf.Clamp01(1f - Mathf.Clamp01(sunI / 0.45f));

                Color dayBlueZenith = new Color(0.18f, 0.45f, 0.85f, 1f);
                float twilightWeight = Mathf.Clamp01(atmosphere - 0.9f);
                Color zenithCol = Color.Lerp(dayBlueZenith, ambientSky, Mathf.Clamp01(nightBlend + twilightWeight * 0.65f));
                Color cloudTint = Color.Lerp(Color.white, sunCol, Mathf.Clamp01(twilightWeight * 0.75f));

                if (sky.HasProperty(ZenithColorId)) sky.SetColor(ZenithColorId, zenithCol);
                if (sky.HasProperty(HorizonColorId)) sky.SetColor(HorizonColorId, horizonCol);
                if (sky.HasProperty(NightBlendId)) sky.SetFloat(NightBlendId, nightBlend);
                if (sky.HasProperty(CloudTintId)) sky.SetColor(CloudTintId, cloudTint);
                if (sky.HasProperty(SunDirId)) sky.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                if (sky.HasProperty(SunColorId)) sky.SetColor(SunColorId, sunCol);
                if (sky.HasProperty(SunVisibilityId)) sky.SetFloat(SunVisibilityId, sunVis);
                if (sky.HasProperty(MoonDirId)) sky.SetVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
                if (sky.HasProperty(MoonColorId)) sky.SetColor(MoonColorId, moonCol);
                if (sky.HasProperty(MoonVisibilityId)) sky.SetFloat(MoonVisibilityId, moonVis);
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
