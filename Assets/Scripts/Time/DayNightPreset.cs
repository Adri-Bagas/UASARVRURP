using UnityEngine;

namespace CozyValley.TimeSystem
{
    /// <summary>
    /// Artist-tunable curves and gradients controlling sun, moon, ambient, fog, and procedural sky
    /// colors across a normalized 24-hour day (0 = 00:00, 0.25 = 06:00, 0.5 = 12:00, 0.75 = 18:00).
    /// </summary>
    [CreateAssetMenu(fileName = "DayNightPreset", menuName = "CozyValley/Day Night Preset")]
    public class DayNightPreset : ScriptableObject
    {
        [Header("Sun")]
        public float sunYaw = 138f;
        public Gradient sunColor = new Gradient();
        public AnimationCurve sunIntensity = new AnimationCurve();

        [Header("Moon")]
        public Gradient moonColor = new Gradient();
        public AnimationCurve moonIntensity = new AnimationCurve();

        [Header("Ambient & Fog")]
        public Gradient ambientSkyColor = new Gradient();
        public Gradient ambientEquatorColor = new Gradient();
        public Gradient ambientGroundColor = new Gradient();
        public Gradient fogColor = new Gradient();

        [Header("Procedural Skybox")]
        public AnimationCurve skyExposure = new AnimationCurve();
        public AnimationCurve atmosphereThickness = new AnimationCurve();
        public Gradient skyTint = new Gradient();
        public Gradient skyGroundColor = new Gradient();

        private void Reset()
        {
            ApplyCozyDefaults();
        }

        [ContextMenu("Apply Cozy Defaults")]
        public void ApplyCozyDefaults()
        {
            sunYaw = 138f;

            sunColor = MakeGradient(
                (0.00f, new Color(0.25f, 0.28f, 0.45f)),
                (0.23f, new Color(1.00f, 0.52f, 0.28f)),
                (0.29f, new Color(1.00f, 0.84f, 0.65f)),
                (0.50f, new Color(1.00f, 0.96f, 0.88f)),
                (0.71f, new Color(1.00f, 0.82f, 0.58f)),
                (0.77f, new Color(1.00f, 0.46f, 0.24f)),
                (0.83f, new Color(0.28f, 0.28f, 0.45f)),
                (1.00f, new Color(0.25f, 0.28f, 0.45f))
            );

            sunIntensity = new AnimationCurve(
                new Keyframe(0.00f, 0.00f),
                new Keyframe(0.22f, 0.00f),
                new Keyframe(0.25f, 0.55f),
                new Keyframe(0.33f, 1.25f),
                new Keyframe(0.50f, 1.40f),
                new Keyframe(0.67f, 1.25f),
                new Keyframe(0.73f, 0.95f),
                new Keyframe(0.77f, 0.35f),
                new Keyframe(0.80f, 0.00f),
                new Keyframe(1.00f, 0.00f)
            );

            moonColor = MakeGradient(
                (0.00f, new Color(0.62f, 0.74f, 0.98f)),
                (0.50f, new Color(0.62f, 0.74f, 0.98f)),
                (1.00f, new Color(0.62f, 0.74f, 0.98f))
            );

            moonIntensity = new AnimationCurve(
                new Keyframe(0.00f, 0.32f),
                new Keyframe(0.21f, 0.32f),
                new Keyframe(0.26f, 0.00f),
                new Keyframe(0.76f, 0.00f),
                new Keyframe(0.81f, 0.32f),
                new Keyframe(1.00f, 0.32f)
            );

            ambientSkyColor = MakeGradient(
                (0.00f, new Color(0.14f, 0.19f, 0.32f)),
                (0.21f, new Color(0.16f, 0.21f, 0.35f)),
                (0.26f, new Color(0.82f, 0.58f, 0.52f)),
                (0.35f, new Color(0.66f, 0.79f, 0.91f)),
                (0.66f, new Color(0.66f, 0.79f, 0.91f)),
                (0.76f, new Color(0.78f, 0.50f, 0.44f)),
                (0.82f, new Color(0.16f, 0.20f, 0.34f)),
                (1.00f, new Color(0.14f, 0.19f, 0.32f))
            );

            ambientEquatorColor = MakeGradient(
                (0.00f, new Color(0.12f, 0.16f, 0.27f)),
                (0.21f, new Color(0.14f, 0.18f, 0.29f)),
                (0.26f, new Color(0.95f, 0.70f, 0.50f)),
                (0.35f, new Color(0.85f, 0.82f, 0.72f)),
                (0.66f, new Color(0.85f, 0.82f, 0.72f)),
                (0.76f, new Color(0.95f, 0.60f, 0.40f)),
                (0.82f, new Color(0.14f, 0.17f, 0.28f)),
                (1.00f, new Color(0.12f, 0.16f, 0.27f))
            );

            ambientGroundColor = MakeGradient(
                (0.00f, new Color(0.08f, 0.10f, 0.16f)),
                (0.22f, new Color(0.10f, 0.11f, 0.17f)),
                (0.32f, new Color(0.42f, 0.43f, 0.33f)),
                (0.68f, new Color(0.42f, 0.43f, 0.33f)),
                (0.78f, new Color(0.26f, 0.21f, 0.20f)),
                (0.84f, new Color(0.09f, 0.10f, 0.16f)),
                (1.00f, new Color(0.08f, 0.10f, 0.16f))
            );

            fogColor = MakeGradient(
                (0.00f, new Color(0.09f, 0.12f, 0.22f)),
                (0.21f, new Color(0.11f, 0.14f, 0.25f)),
                (0.26f, new Color(0.94f, 0.72f, 0.56f)),
                (0.35f, new Color(0.80f, 0.88f, 0.93f)),
                (0.66f, new Color(0.80f, 0.88f, 0.93f)),
                (0.76f, new Color(0.93f, 0.62f, 0.45f)),
                (0.82f, new Color(0.11f, 0.14f, 0.25f)),
                (1.00f, new Color(0.09f, 0.12f, 0.22f))
            );

            skyExposure = new AnimationCurve(
                new Keyframe(0.00f, 0.32f),
                new Keyframe(0.21f, 0.32f),
                new Keyframe(0.26f, 0.95f),
                new Keyframe(0.35f, 1.22f),
                new Keyframe(0.50f, 1.25f),
                new Keyframe(0.68f, 1.20f),
                new Keyframe(0.76f, 0.95f),
                new Keyframe(0.82f, 0.34f),
                new Keyframe(1.00f, 0.32f)
            );

            atmosphereThickness = new AnimationCurve(
                new Keyframe(0.00f, 0.60f),
                new Keyframe(0.21f, 0.60f),
                new Keyframe(0.26f, 1.55f),
                new Keyframe(0.35f, 1.00f),
                new Keyframe(0.50f, 0.95f),
                new Keyframe(0.68f, 1.05f),
                new Keyframe(0.76f, 1.65f),
                new Keyframe(0.82f, 0.62f),
                new Keyframe(1.00f, 0.60f)
            );

            skyTint = MakeGradient(
                (0.00f, new Color(0.16f, 0.22f, 0.38f)),
                (0.23f, new Color(0.55f, 0.46f, 0.52f)),
                (0.33f, new Color(0.50f, 0.50f, 0.50f)),
                (0.68f, new Color(0.50f, 0.50f, 0.50f)),
                (0.77f, new Color(0.58f, 0.42f, 0.45f)),
                (0.83f, new Color(0.18f, 0.22f, 0.38f)),
                (1.00f, new Color(0.16f, 0.22f, 0.38f))
            );

            skyGroundColor = MakeGradient(
                (0.00f, new Color(0.08f, 0.10f, 0.16f)),
                (0.25f, new Color(0.37f, 0.35f, 0.33f)),
                (0.50f, new Color(0.37f, 0.37f, 0.37f)),
                (0.76f, new Color(0.35f, 0.30f, 0.28f)),
                (0.84f, new Color(0.08f, 0.10f, 0.16f)),
                (1.00f, new Color(0.08f, 0.10f, 0.16f))
            );
        }

        private static Gradient MakeGradient(params (float t, Color c)[] stops)
        {
            var colorKeys = new GradientColorKey[stops.Length];
            for (int i = 0; i < stops.Length; i++)
                colorKeys[i] = new GradientColorKey(stops[i].c, stops[i].t);

            var alphaKeys = new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f)
            };

            var g = new Gradient();
            g.SetKeys(colorKeys, alphaKeys);
            return g;
        }
    }
}
