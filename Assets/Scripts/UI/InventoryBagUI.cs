using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    public class InventoryBagUI : MonoBehaviour
    {
        public static InventoryBagUI Instance { get; private set; }

        [Header("Panel & Header")]
        [SerializeField] private GameObject bagPanel;
        [SerializeField] private Text titleText;
        [SerializeField] private Text capacityText;
        [SerializeField] private Text modeHintText;
        [SerializeField] private Button sortButton;
        [SerializeField] private Button closeButton;

        [Header("Grid Roots")]
        [SerializeField] private Transform hotbarGridRoot;
        [SerializeField] private Transform bagGridRoot;

        [Header("Selected Item Details & Actions")]
        [SerializeField] private Text detailNameText;
        [SerializeField] private Text detailMetaText;
        [SerializeField] private Text detailDescText;
        [SerializeField] private Button moveSwapButton;
        [SerializeField] private Text moveSwapLabel;
        [SerializeField] private Button quickMoveButton;
        [SerializeField] private Text quickMoveLabel;
        [SerializeField] private Button eatButton;
        [SerializeField] private Button dropOneButton;
        [SerializeField] private Button dropAllButton;

        [Header("References")]
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private ShopUI shopUI;
        [SerializeField] private NpcDialogueUI npcDialogueUI;
        [SerializeField] private SleepSummaryUI sleepSummaryUI;

        [Header("Craftpix Sprites")]
        [SerializeField] private Sprite hotbarSlotSprite;
        [SerializeField] private Sprite bagSlotSprite;

        private struct SlotVisual
        {
            public Image bg;
            public Outline border;
            public Image swatch;
            public Text label;
            public Text count;
        }

        private readonly SlotVisual[] _slotVisuals = new SlotVisual[PlayerInventory.TotalSlotCount];
        private int _selectedIndex;
        private int _moveSourceIndex = -1;
        private bool _slotsBuilt;
        [SerializeField] private Font _uiFont;

        private static readonly Color NormalSlotBg = new Color(0.13f, 0.16f, 0.21f, 0.96f);
        private static readonly Color HotbarSlotBg = new Color(0.16f, 0.19f, 0.25f, 0.98f);
        private static readonly Color EmptySwatchColor = new Color(0.28f, 0.22f, 0.16f, 0.35f);
        private static readonly Color SelectedBorderColor = new Color(0.96f, 0.78f, 0.30f, 1f);
        private static readonly Color MoveSourceBorderColor = new Color(0.40f, 0.92f, 0.56f, 1f);
        private static readonly Color NormalBorderColor = new Color(0.32f, 0.36f, 0.44f, 0.75f);

        public bool IsOpen => bagPanel != null && bagPanel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (sortButton != null) sortButton.onClick.AddListener(HandleSortClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (moveSwapButton != null) moveSwapButton.onClick.AddListener(HandleMoveSwapClicked);
            if (quickMoveButton != null) quickMoveButton.onClick.AddListener(HandleQuickMoveClicked);
            if (eatButton != null) eatButton.onClick.AddListener(HandleEatClicked);
            if (dropOneButton != null) dropOneButton.onClick.AddListener(HandleDropOneClicked);
            if (dropAllButton != null) dropAllButton.onClick.AddListener(HandleDropAllClicked);

            if (bagPanel != null)
                bagPanel.SetActive(false);
        }

        private void Start()
        {
            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
            if (shopUI == null) shopUI = ShopUI.Instance;
            if (npcDialogueUI == null) npcDialogueUI = NpcDialogueUI.Instance;

            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged += HandleInventoryChanged;
        }

        private void OnDestroy()
        {
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= HandleInventoryChanged;

            if (sortButton != null) sortButton.onClick.RemoveListener(HandleSortClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (moveSwapButton != null) moveSwapButton.onClick.RemoveListener(HandleMoveSwapClicked);
            if (quickMoveButton != null) quickMoveButton.onClick.RemoveListener(HandleQuickMoveClicked);
            if (eatButton != null) eatButton.onClick.RemoveListener(HandleEatClicked);
            if (dropOneButton != null) dropOneButton.onClick.RemoveListener(HandleDropOneClicked);
            if (dropAllButton != null) dropAllButton.onClick.RemoveListener(HandleDropAllClicked);
        }

        private void Update()
        {
            if (IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
                    Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
            {
                if (IsOtherModalOpen())
                    return;
                Open();
            }
        }

        private bool IsOtherModalOpen()
        {
            if (shopUI != null && shopUI.IsOpen) return true;
            if (npcDialogueUI != null && npcDialogueUI.IsOpen) return true;
            if (sleepSummaryUI != null && sleepSummaryUI.IsOpen) return true;
            return false;
        }

        public void Open()
        {
            if (bagPanel == null)
                return;

            EnsureSlotsBuilt();
            _moveSourceIndex = -1;
            _selectedIndex = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedSlotIndex : 0;

            bagPanel.SetActive(true);
            if (playerController != null)
                playerController.SetControlsLocked(true);

            RefreshUI();
        }

        public void Close()
        {
            _moveSourceIndex = -1;
            if (bagPanel != null)
                bagPanel.SetActive(false);

            if (playerController != null)
                playerController.SetControlsLocked(false);
        }

        private void HandleInventoryChanged()
        {
            if (IsOpen)
                RefreshUI();
        }

        private void EnsureSlotsBuilt()
        {
            if (_slotsBuilt || hotbarGridRoot == null || bagGridRoot == null)
                return;

            ClearChildren(hotbarGridRoot);
            ClearChildren(bagGridRoot);

            for (int i = 0; i < PlayerInventory.HotbarSlotCount; i++)
                _slotVisuals[i] = CreateSlotButton(hotbarGridRoot, i, (i + 1).ToString());

            for (int i = PlayerInventory.HotbarSlotCount; i < PlayerInventory.TotalSlotCount; i++)
                _slotVisuals[i] = CreateSlotButton(bagGridRoot, i, string.Empty);

            _slotsBuilt = true;
        }

        private SlotVisual CreateSlotButton(Transform parent, int slotIndex, string keyTag)
        {
            Font font = GetFont();
            GameObject go = new GameObject($"Slot_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);

            Image bg = go.GetComponent<Image>();
            Sprite targetSpr = slotIndex < PlayerInventory.HotbarSlotCount ? hotbarSlotSprite : bagSlotSprite;
            if (targetSpr != null)
            {
                bg.sprite = targetSpr;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 2.0f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = slotIndex < PlayerInventory.HotbarSlotCount ? HotbarSlotBg : NormalSlotBg;
            }

            Outline border = go.GetComponent<Outline>();
            border.effectColor = NormalBorderColor;
            border.effectDistance = new Vector2(2f, -2f);

            int captured = slotIndex;
            go.GetComponent<Button>().onClick.AddListener(() => HandleSlotClicked(captured));

            // Key number badge for Hotbar 1-9
            if (!string.IsNullOrEmpty(keyTag))
            {
                GameObject kGo = new GameObject("KeyTag", typeof(RectTransform), typeof(Text));
                kGo.transform.SetParent(go.transform, false);
                RectTransform kRt = kGo.GetComponent<RectTransform>();
                kRt.anchorMin = new Vector2(0f, 1f);
                kRt.anchorMax = new Vector2(0f, 1f);
                kRt.pivot = new Vector2(0f, 1f);
                kRt.anchoredPosition = new Vector2(5f, -3f);
                kRt.sizeDelta = new Vector2(18f, 16f);
                Text kTxt = kGo.GetComponent<Text>();
                kTxt.font = font;
                kTxt.fontSize = 14;
                kTxt.color = new Color(0.96f, 0.92f, 0.82f, 0.95f);
                kTxt.text = keyTag;
            }

            // Color swatch bar
            GameObject swGo = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
            swGo.transform.SetParent(go.transform, false);
            RectTransform swRt = swGo.GetComponent<RectTransform>();
            swRt.anchorMin = new Vector2(0.5f, 1f);
            swRt.anchorMax = new Vector2(0.5f, 1f);
            swRt.pivot = new Vector2(0.5f, 1f);
            swRt.anchoredPosition = new Vector2(0f, -12f);
            swRt.sizeDelta = new Vector2(36f, 14f);
            Image swatch = swGo.GetComponent<Image>();
            swatch.color = EmptySwatchColor;

            // Short label
            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(go.transform, false);
            RectTransform lblRt = lblGo.GetComponent<RectTransform>();
            lblRt.anchorMin = new Vector2(0f, 0.22f);
            lblRt.anchorMax = new Vector2(1f, 0.68f);
            lblRt.offsetMin = new Vector2(4f, 0f);
            lblRt.offsetMax = new Vector2(-4f, 0f);
            Text label = lblGo.GetComponent<Text>();
            label.font = font;
            label.fontSize = 15;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            label.fontStyle = FontStyle.Bold;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;

            // Count bottom-right
            GameObject cntGo = new GameObject("Count", typeof(RectTransform), typeof(Text));
            cntGo.transform.SetParent(go.transform, false);
            RectTransform cntRt = cntGo.GetComponent<RectTransform>();
            cntRt.anchorMin = new Vector2(0f, 0f);
            cntRt.anchorMax = new Vector2(1f, 0.30f);
            cntRt.offsetMin = new Vector2(4f, 3f);
            cntRt.offsetMax = new Vector2(-6f, 0f);
            Text count = cntGo.GetComponent<Text>();
            count.font = font;
            count.fontSize = 15;
            count.fontStyle = FontStyle.Bold;
            count.color = new Color(1f, 0.88f, 0.45f, 1f);
            count.alignment = TextAnchor.LowerRight;

            return new SlotVisual
            {
                bg = bg,
                border = border,
                swatch = swatch,
                label = label,
                count = count
            };
        }

        private void HandleSlotClicked(int index)
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null)
                return;

            if (_moveSourceIndex >= 0)
            {
                if (_moveSourceIndex != index)
                    inv.SwapOrMergeSlots(_moveSourceIndex, index);

                _selectedIndex = index;
                _moveSourceIndex = -1;
                RefreshUI();
                return;
            }

            _selectedIndex = index;
            if (index < PlayerInventory.HotbarSlotCount)
                inv.SelectSlot(index);

            RefreshUI();
        }

        private void HandleMoveSwapClicked()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null) return;

            if (_moveSourceIndex >= 0)
            {
                _moveSourceIndex = -1;
                RefreshUI();
                return;
            }

            var slot = inv.GetSlot(_selectedIndex);
            if (slot == null || slot.IsEmpty)
                return;

            _moveSourceIndex = _selectedIndex;
            RefreshUI();
        }

        private void HandleQuickMoveClicked()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null) return;

            if (!inv.QuickMoveSlot(_selectedIndex))
            {
                if (PlayerEconomyAndStamina.Instance != null)
                {
                    string target = _selectedIndex < PlayerInventory.HotbarSlotCount ? "Backpack" : "Hotbar";
                    PlayerEconomyAndStamina.Instance.Notify($"{target} is full!");
                }
            }
            _moveSourceIndex = -1;
            RefreshUI();
        }

        private void HandleEatClicked()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            PlayerEconomyAndStamina econ = PlayerEconomyAndStamina.Instance;
            if (inv == null || econ == null) return;

            var slot = inv.GetSlot(_selectedIndex);
            if (slot == null || slot.IsEmpty || slot.item.staminaRestore <= 0)
                return;

            if (econ.Stamina >= econ.MaxStamina)
            {
                econ.Notify("Energy is already full.");
                return;
            }

            ItemDefinition food = slot.item;
            if (inv.RemoveAtSlot(_selectedIndex, 1, true))
            {
                econ.RestoreStamina(food.staminaRestore);
                econ.Notify($"Ate {food.displayName} (+{food.staminaRestore} Energy)");
                RefreshUI();
            }
        }

        private void HandleDropOneClicked()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null) return;

            var slot = inv.GetSlot(_selectedIndex);
            if (slot == null || slot.IsEmpty) return;

            string name = slot.item.displayName;
            if (inv.RemoveAtSlot(_selectedIndex, 1, true) && PlayerEconomyAndStamina.Instance != null)
                PlayerEconomyAndStamina.Instance.Notify($"Discarded 1x {name}.");

            _moveSourceIndex = -1;
            RefreshUI();
        }

        private void HandleDropAllClicked()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null) return;

            var slot = inv.GetSlot(_selectedIndex);
            if (slot == null || slot.IsEmpty) return;

            string name = slot.item.displayName;
            int cnt = slot.count;
            if (inv.RemoveAtSlot(_selectedIndex, cnt, true) && PlayerEconomyAndStamina.Instance != null)
                PlayerEconomyAndStamina.Instance.Notify($"Discarded {cnt}x {name}.");

            _moveSourceIndex = -1;
            RefreshUI();
        }

        private void HandleSortClicked()
        {
            if (PlayerInventory.Instance == null) return;
            _moveSourceIndex = -1;
            PlayerInventory.Instance.SortBag();
            if (PlayerEconomyAndStamina.Instance != null)
                PlayerEconomyAndStamina.Instance.Notify("Sorted backpack items.");
            RefreshUI();
        }

        private void RefreshUI()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null) return;

            if (capacityText != null)
                capacityText.text = $"Slots Used: {inv.UsedSlotCount} / {PlayerInventory.TotalSlotCount}";

            if (modeHintText != null)
            {
                modeHintText.text = _moveSourceIndex >= 0
                    ? "MOVE MODE: Click any destination slot to swap or stack!"
                    : "Click a slot to inspect, move/swap, or quick-transfer between Hotbar & Backpack.";
            }

            for (int i = 0; i < PlayerInventory.TotalSlotCount; i++)
            {
                SlotVisual vis = _slotVisuals[i];
                if (vis.bg == null) continue;

                var slot = inv.GetSlot(i);
                bool empty = slot == null || slot.IsEmpty;

                if (_moveSourceIndex == i)
                    vis.border.effectColor = MoveSourceBorderColor;
                else if (_selectedIndex == i)
                    vis.border.effectColor = SelectedBorderColor;
                else
                    vis.border.effectColor = NormalBorderColor;

                vis.swatch.color = empty ? EmptySwatchColor : slot.item.accentColor;
                vis.label.text = empty ? "—" : slot.item.shortLabel;
                vis.count.text = (!empty && slot.count > 1) ? $"x{slot.count}" : string.Empty;
            }

            var selSlot = inv.GetSlot(_selectedIndex);
            bool hasItem = selSlot != null && !selSlot.IsEmpty;
            bool isTool = hasItem && selSlot.item.category == ItemCategory.Tool;
            bool isEdible = hasItem && selSlot.item.staminaRestore > 0;
            bool inHotbar = _selectedIndex < PlayerInventory.HotbarSlotCount;

            if (detailNameText != null)
                detailNameText.text = hasItem ? $"{selSlot.item.displayName}  (x{selSlot.count})" : "Empty Slot";

            if (detailMetaText != null)
            {
                if (!hasItem)
                {
                    detailMetaText.text = inHotbar ? $"Hotbar Slot {_selectedIndex + 1}" : $"Backpack Slot {_selectedIndex - PlayerInventory.HotbarSlotCount + 1}";
                }
                else
                {
                    string sellStr = selSlot.item.baseSellPrice > 0 ? $"Base Sell: {selSlot.item.baseSellPrice}g" : "Key Tool";
                    string eatStr = selSlot.item.staminaRestore > 0 ? $"  •  Restores +{selSlot.item.staminaRestore} Energy" : string.Empty;
                    string growStr = selSlot.item.category == ItemCategory.Seed ? $"  •  Grows in {selSlot.item.growthDays}d" : string.Empty;
                    detailMetaText.text = $"{selSlot.item.category}  •  {sellStr}{eatStr}{growStr}";
                }
            }

            if (detailDescText != null)
                detailDescText.text = hasItem ? selSlot.item.description : "Select an item to manage or move it.";

            if (moveSwapButton != null) moveSwapButton.interactable = hasItem;
            if (moveSwapLabel != null) moveSwapLabel.text = _moveSourceIndex >= 0 ? "Cancel Move" : "Move / Swap";

            if (quickMoveButton != null) quickMoveButton.interactable = hasItem;
            if (quickMoveLabel != null) quickMoveLabel.text = inHotbar ? "To Bag" : "To Hotbar";

            if (eatButton != null) eatButton.interactable = isEdible;
            if (dropOneButton != null) dropOneButton.interactable = hasItem && !isTool;
            if (dropAllButton != null) dropAllButton.interactable = hasItem && !isTool && selSlot.count > 1;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }

        private Font GetFont()
        {
            if (_uiFont != null) return _uiFont;
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _uiFont;
        }
    }
}
