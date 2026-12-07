using System.Collections.Generic;
using CozyValley.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CozyValley.Player
{
    public class FirstPersonHeldItem : MonoBehaviour
    {
        public static FirstPersonHeldItem Instance { get; private set; }

        [Header("References")]
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private Transform handSocket;

        [Header("Hand Feel & Motion")]
        [SerializeField] private Vector3 baseHandPosition = new Vector3(0.36f, -0.30f, 0.56f);
        [SerializeField] private float swayAmount = 0.025f;
        [SerializeField] private float swaySmooth = 8f;
        [SerializeField] private float bobSpeed = 9f;
        [SerializeField] private float bobAmount = 0.015f;
        [SerializeField] private float equipDropY = -0.22f;
        [SerializeField] private float equipSpeed = 10f;
        [SerializeField] private float useDuration = 0.28f;

        private ItemDefinition _currentItem;
        private GameObject _heldInstance;
        private readonly List<Material> _ownedMaterials = new List<Material>();

        private Vector3 _swayOffset;
        private float _bobTimer;
        private float _equipProgress = 1f;
        private float _useTimer;
        private bool _useIsPour;
        private bool _subscribed;

        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProp = Shader.PropertyToID("_Color");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (inventory == null) inventory = GetComponentInParent<PlayerInventory>();
            if (playerController == null) playerController = GetComponentInParent<FirstPersonController>();

            if (handSocket != null)
            {
                for (int i = handSocket.childCount - 1; i >= 0; i--)
                    Destroy(handSocket.GetChild(i).gameObject);

                handSocket.localPosition = baseHandPosition;
                handSocket.localRotation = Quaternion.identity;
            }
        }

        private void Start()
        {
            if (inventory == null) inventory = PlayerInventory.Instance;
            if (inventory != null)
            {
                inventory.OnInventoryChanged += HandleInventoryChanged;
                inventory.OnSelectionChanged += HandleSelectionChanged;
                _subscribed = true;
            }

            RefreshHeldItem();
        }

        private void OnDestroy()
        {
            if (_subscribed && inventory != null)
            {
                inventory.OnInventoryChanged -= HandleInventoryChanged;
                inventory.OnSelectionChanged -= HandleSelectionChanged;
            }

            ClearHeldMaterials();
        }

        public void PlayUseAnimation(bool isPouring = false)
        {
            _useTimer = Mathf.Max(0.05f, useDuration);
            _useIsPour = isPouring;
        }

        private void HandleInventoryChanged() => RefreshHeldItem();
        private void HandleSelectionChanged(int index) => RefreshHeldItem();

        private void RefreshHeldItem()
        {
            ItemDefinition next = inventory != null ? inventory.SelectedItem : null;
            if (next == _currentItem && _heldInstance != null)
                return;

            _currentItem = next;

            if (_heldInstance != null)
            {
                Destroy(_heldInstance);
                _heldInstance = null;
            }
            ClearHeldMaterials();

            if (next == null || handSocket == null)
                return;

            GameObject prefab = next.heldVisualPrefab != null ? next.heldVisualPrefab : next.cropVisualPrefab;
            if (prefab != null)
            {
                _heldInstance = Instantiate(prefab, handSocket);
                StripNonVisuals(_heldInstance);
            }
            else
            {
                _heldInstance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _heldInstance.transform.SetParent(handSocket, false);
                Collider col = _heldInstance.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _heldInstance.transform.localScale = Vector3.one * 0.18f;
            }

            _heldInstance.name = $"Held_{next.itemId}";
            _heldInstance.transform.localPosition = Vector3.zero;
            _heldInstance.transform.localRotation = Quaternion.identity;
            _heldInstance.transform.localScale = Vector3.one;

            // Normalize size to ~0.26m max dimension when heldLocalScale == 1f
            float normalizedScale = 1f;
            Renderer[] renderers = _heldInstance.GetComponentsInChildren<Renderer>(true);
            Bounds combined = new Bounds(_heldInstance.transform.position, Vector3.zero);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }

            if (hasBounds)
            {
                float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                if (maxDim > 0.001f)
                    normalizedScale = 0.26f / maxDim;
            }

            float finalScale = normalizedScale * Mathf.Max(0.05f, next.heldLocalScale);
            _heldInstance.transform.localScale = Vector3.one * finalScale;
            _heldInstance.transform.localPosition = next.heldLocalOffset;
            _heldInstance.transform.localRotation = Quaternion.Euler(next.heldLocalEuler);

            // Tint seed pouches slightly by seed accent color so seed types look distinct in hand
            if (next.category == ItemCategory.Seed)
                ApplySeedTint(renderers, next.accentColor);

            _equipProgress = 0f;
        }

        private void StripNonVisuals(GameObject go)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Destroy(cols[i]);
            }
            MonoBehaviour[] scripts = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] != null) Destroy(scripts[i]);
            }
        }

        private void ApplySeedTint(Renderer[] renderers, Color accent)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    _ownedMaterials.Add(mat);

                    if (mat.HasProperty(BaseColorProp))
                        mat.SetColor(BaseColorProp, Color.Lerp(mat.GetColor(BaseColorProp), accent, 0.45f));
                    else if (mat.HasProperty(ColorProp))
                        mat.SetColor(ColorProp, Color.Lerp(mat.GetColor(ColorProp), accent, 0.45f));
                }
            }
        }

        private void ClearHeldMaterials()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private void Update()
        {
            if (handSocket == null)
                return;

            bool locked = playerController != null && playerController.IsControlsLocked;

            Vector3 targetSway = Vector3.zero;
            if (!locked && Cursor.lockState == CursorLockMode.Locked)
            {
                float mx = Mathf.Clamp(-Input.GetAxis("Mouse X") * swayAmount * 0.5f, -swayAmount, swayAmount);
                float my = Mathf.Clamp(-Input.GetAxis("Mouse Y") * swayAmount * 0.5f, -swayAmount, swayAmount);
                targetSway = new Vector3(mx, my, 0f);
            }
            _swayOffset = Vector3.Lerp(_swayOffset, targetSway, Time.deltaTime * swaySmooth);

            Vector3 bobOffset = Vector3.zero;
            if (!locked)
            {
                float moveMag = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).magnitude;
                if (moveMag > 0.1f)
                {
                    _bobTimer += Time.deltaTime * bobSpeed;
                    bobOffset = new Vector3(
                        Mathf.Cos(_bobTimer * 0.5f) * bobAmount * 0.6f,
                        Mathf.Abs(Mathf.Sin(_bobTimer)) * -bobAmount,
                        0f);
                }
                else
                {
                    _bobTimer = 0f;
                }
            }

            if (_equipProgress < 1f)
                _equipProgress = Mathf.Min(1f, _equipProgress + Time.deltaTime * equipSpeed);
            float equipY = Mathf.Lerp(equipDropY, 0f, _equipProgress);

            Vector3 usePos = Vector3.zero;
            Quaternion useRot = Quaternion.identity;
            if (_useTimer > 0f)
            {
                _useTimer = Mathf.Max(0f, _useTimer - Time.deltaTime);
                float norm = 1f - (_useTimer / Mathf.Max(0.05f, useDuration));
                float curve = Mathf.Sin(norm * Mathf.PI);

                if (_useIsPour)
                {
                    usePos = new Vector3(-0.07f * curve, -0.02f * curve, 0.08f * curve);
                    useRot = Quaternion.Euler(28f * curve, 0f, 34f * curve);
                }
                else
                {
                    usePos = new Vector3(0f, -0.04f * curve, 0.11f * curve);
                    useRot = Quaternion.Euler(22f * curve, -12f * curve, 0f);
                }
            }

            handSocket.localPosition = baseHandPosition + _swayOffset + bobOffset + new Vector3(0f, equipY, 0f) + usePos;
            handSocket.localRotation = useRot;
        }
    }
}
