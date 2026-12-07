using System.Collections.Generic;
using CozyValley.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CozyValley.World
{
    public class ProximityHighlight : MonoBehaviour
    {
        [Header("Shared Tweakable Settings")]
        [SerializeField] private PickupHighlightSettings settings;

        [Header("Optional Per-Item Overrides")]
        [SerializeField] private bool useCustomOverrides = false;
        [SerializeField, ColorUsage(false, true)] private Color customGlowColor = new Color(1.0f, 0.88f, 0.35f, 1.0f);
        [SerializeField, Min(0.5f)] private float customRadius = 9.5f;

        private struct MatState
        {
            public Material mat;
            public bool hasBaseColor;
            public Color origBaseColor;
            public bool hasColor;
            public Color origColor;
            public bool hasEmission;
        }

        private readonly List<MatState> _matStates = new List<MatState>();
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private Renderer[] _targetRenderers;
        private Transform _playerTransform;
        private Vector3 _baseScale;
        private float _phaseOffset;

        private GameObject _beaconGo;
        private Material _beaconMat;
        private bool _isHighlighted;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _baseScale = transform.localScale;
            _phaseOffset = (transform.position.x * 0.37f + transform.position.z * 0.73f) % (Mathf.PI * 2f);

            _targetRenderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _targetRenderers.Length; i++)
            {
                Renderer r = _targetRenderers[i];
                if (r == null) continue;

                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    _ownedMaterials.Add(mat);

                    mat.EnableKeyword("_EMISSION");
                    MatState st = new MatState
                    {
                        mat = mat,
                        hasBaseColor = mat.HasProperty(BaseColorProp),
                        hasColor = mat.HasProperty(ColorProp),
                        hasEmission = mat.HasProperty(EmissionColorProp)
                    };
                    if (st.hasBaseColor) st.origBaseColor = mat.GetColor(BaseColorProp);
                    if (st.hasColor) st.origColor = mat.GetColor(ColorProp);
                    _matStates.Add(st);
                }
            }

            CreateBeaconDot();
        }

        private void Start()
        {
            ResolvePlayerTransform();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    Destroy(_ownedMaterials[i]);
            }
            if (_beaconMat != null)
                Destroy(_beaconMat);
        }

        private void ResolvePlayerTransform()
        {
            if (PlayerInventory.Instance != null)
            {
                _playerTransform = PlayerInventory.Instance.transform;
                return;
            }
            if (Camera.main != null)
                _playerTransform = Camera.main.transform;
        }

        private void CreateBeaconDot()
        {
            _beaconGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _beaconGo.name = "__HighlightBeacon";
            _beaconGo.transform.SetParent(transform, false);
            Collider col = _beaconGo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = _beaconGo.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    _beaconMat = new Material(shader);
                    _beaconMat.EnableKeyword("_EMISSION");
                    r.sharedMaterial = _beaconMat;
                }
            }

            _beaconGo.SetActive(false);
        }

        private void Update()
        {
            if (settings == null || !settings.enableHighlight)
            {
                ResetVisuals();
                return;
            }

            if (_targetRenderers != null && _targetRenderers.Length > 0 && _targetRenderers[0] != null && !_targetRenderers[0].enabled)
            {
                ResetVisuals();
                return;
            }

            if (_playerTransform == null)
            {
                ResolvePlayerTransform();
                if (_playerTransform == null)
                {
                    ResetVisuals();
                    return;
                }
            }

            float radius = useCustomOverrides ? customRadius : settings.highlightRadius;
            float fullRadius = Mathf.Min(settings.fullGlowRadius, radius - 0.1f);
            float dist = Vector3.Distance(transform.position, _playerTransform.position);
            float t = Mathf.InverseLerp(radius, fullRadius, dist);

            if (t <= 0.001f)
            {
                ResetVisuals();
                return;
            }

            _isHighlighted = true;
            Color glow = useCustomOverrides ? customGlowColor : settings.glowColor;
            float halfPulse = settings.pulseAmount * 0.5f;
            float pulse = 1f - halfPulse + Mathf.Sin(Time.time * settings.pulseSpeed + _phaseOffset) * halfPulse;
            float factor = t * pulse;

            transform.localScale = _baseScale * (1f + settings.scaleBoost * factor);

            Color emit = glow * (settings.emissionIntensity * factor);
            float tintAmt = settings.baseColorTintAmount * factor;

            for (int i = 0; i < _matStates.Count; i++)
            {
                MatState st = _matStates[i];
                if (st.mat == null) continue;

                if (st.hasEmission)
                    st.mat.SetColor(EmissionColorProp, emit);

                if (st.hasBaseColor)
                    st.mat.SetColor(BaseColorProp, Color.Lerp(st.origBaseColor, glow, tintAmt));
                else if (st.hasColor)
                    st.mat.SetColor(ColorProp, Color.Lerp(st.origColor, glow, tintAmt));
            }

            if (_beaconGo != null)
            {
                bool showDot = settings.showBeaconDot;
                if (_beaconGo.activeSelf != showDot)
                    _beaconGo.SetActive(showDot);

                if (showDot)
                {
                    float bob = Mathf.Sin(Time.time * settings.pulseSpeed + _phaseOffset) * settings.beaconBobAmplitude;
                    float parentScaleY = Mathf.Max(0.25f, _baseScale.y);
                    float localSize = settings.beaconSize / Mathf.Max(0.25f, transform.localScale.y);
                    _beaconGo.transform.localScale = Vector3.one * localSize;
                    _beaconGo.transform.localPosition = new Vector3(0f, (settings.beaconHeight + bob) / parentScaleY, 0f);

                    if (_beaconMat != null)
                    {
                        Color dotColor = Color.Lerp(glow, Color.white, 0.25f);
                        if (_beaconMat.HasProperty(BaseColorProp)) _beaconMat.SetColor(BaseColorProp, dotColor);
                        if (_beaconMat.HasProperty(ColorProp)) _beaconMat.SetColor(ColorProp, dotColor);
                        if (_beaconMat.HasProperty(EmissionColorProp)) _beaconMat.SetColor(EmissionColorProp, glow * (1.4f * pulse));
                    }
                }
            }
        }

        private void ResetVisuals()
        {
            if (!_isHighlighted)
                return;

            _isHighlighted = false;
            transform.localScale = _baseScale;

            for (int i = 0; i < _matStates.Count; i++)
            {
                MatState st = _matStates[i];
                if (st.mat == null) continue;
                if (st.hasEmission) st.mat.SetColor(EmissionColorProp, Color.black);
                if (st.hasBaseColor) st.mat.SetColor(BaseColorProp, st.origBaseColor);
                if (st.hasColor) st.mat.SetColor(ColorProp, st.origColor);
            }

            if (_beaconGo != null && _beaconGo.activeSelf)
                _beaconGo.SetActive(false);
        }
    }
}
