using System;
using System.Collections.Generic;
using UnityEngine;

namespace CozyValley.TimeSystem
{
    /// <summary>
    /// Fades scene street lamps and campfires smoothly on at dusk and off at dawn.
    /// Stores explicit baseIntensity per light so repeated updates never lose original brightness.
    /// </summary>
    public class NightLightController : MonoBehaviour
    {
        [Serializable]
        public struct ManagedLightEntry
        {
            public Light light;
            public float baseIntensity;
        }

        [Header("References")]
        [SerializeField] private GameTimeManager timeManager;
        [SerializeField] private List<ManagedLightEntry> managedLights = new List<ManagedLightEntry>();

        [Header("Dusk / Dawn Window")]
        [SerializeField, Range(0f, 24f)] private float duskStartHour = 18.0f;
        [SerializeField, Range(0f, 24f)] private float duskFullHour = 19.3f;
        [SerializeField, Range(0f, 24f)] private float dawnStartHour = 5.0f;
        [SerializeField, Range(0f, 24f)] private float dawnOffHour = 6.3f;
        [SerializeField] private bool autoFindSceneLampsIfEmpty = true;

        private void Awake()
        {
            if (timeManager == null)
                timeManager = GetComponent<GameTimeManager>();

            if (autoFindSceneLampsIfEmpty && managedLights.Count == 0)
                PopulateFromScene();
        }

        private void Start()
        {
            if (timeManager != null)
                ApplyNightFactor(timeManager.TimeOfDay);
        }

        private void Update()
        {
            if (timeManager != null)
                ApplyNightFactor(timeManager.TimeOfDay);
        }

        public void PopulateFromScene()
        {
            managedLights.Clear();
            foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l == null || l.type == LightType.Directional) continue;
                string n = l.gameObject.name;
                string pn = l.transform.parent != null ? l.transform.parent.name : string.Empty;
                if (n.Contains("Lamp") || n.Contains("Campfire") || pn.Contains("Lamp") || pn.Contains("Campfire"))
                {
                    managedLights.Add(new ManagedLightEntry
                    {
                        light = l,
                        baseIntensity = Mathf.Max(0.5f, l.intensity)
                    });
                }
            }
        }

        public void ApplyNightFactor(float hour)
        {
            float factor = EvaluateNightFactor(hour);
            bool enableLights = factor > 0.01f;

            for (int i = 0; i < managedLights.Count; i++)
            {
                Light l = managedLights[i].light;
                if (l == null) continue;
                l.intensity = managedLights[i].baseIntensity * factor;
                l.enabled = enableLights;
            }
        }

        public float EvaluateNightFactor(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (hour >= duskFullHour || hour <= dawnStartHour) return 1f;
            if (hour >= duskStartHour && hour < duskFullHour)
                return Mathf.InverseLerp(duskStartHour, duskFullHour, hour);
            if (hour > dawnStartHour && hour <= dawnOffHour)
                return 1f - Mathf.InverseLerp(dawnStartHour, dawnOffHour, hour);
            return 0f;
        }
    }
}
