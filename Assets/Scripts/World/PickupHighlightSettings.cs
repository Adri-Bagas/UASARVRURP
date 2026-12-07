using UnityEngine;

namespace CozyValley.World
{
    [CreateAssetMenu(fileName = "PickupHighlightSettings", menuName = "CozyValley/Pickup Highlight Settings")]
    public class PickupHighlightSettings : ScriptableObject
    {
        [Header("Activation & Range")]
        public bool enableHighlight = true;
        [Min(0.5f)] public float highlightRadius = 9.5f;
        [Min(0.1f)] public float fullGlowRadius = 3.5f;

        [Header("Glow & Tint")]
        [ColorUsage(false, true)] public Color glowColor = new Color(1.0f, 0.88f, 0.35f, 1.0f);
        [Range(0f, 3f)] public float emissionIntensity = 0.85f;
        [Range(0f, 1f)] public float baseColorTintAmount = 0.25f;

        [Header("Pulse & Scale")]
        [Range(0f, 10f)] public float pulseSpeed = 2.8f;
        [Range(0f, 1f)] public float pulseAmount = 0.35f;
        [Range(0f, 0.35f)] public float scaleBoost = 0.08f;

        [Header("Floating Beacon Dot")]
        public bool showBeaconDot = true;
        [Min(0.1f)] public float beaconHeight = 0.72f;
        [Min(0.03f)] public float beaconSize = 0.14f;
        [Range(0f, 0.4f)] public float beaconBobAmplitude = 0.08f;
    }
}
