using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        [Header("Panel & Header")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Text shopTitleText;
        [SerializeField] private Text shopSubtitleText;
        [SerializeField] private Text goldValueText;
        [SerializeField] private Text hotDemandBannerText;
        [SerializeField] private Button closeButton;

        [Header("Tabs & Lists")]
        [SerializeField] private Button sellTabButton;
        [SerializeField] private Button buyTabButton;
        [SerializeField] private Image sellTabBg;
        [SerializeField] private Image buyTabBg;
        [SerializeField] private GameObject sellSection;
        [SerializeField] private GameObject buySection;
        [SerializeField] private Transform sellListContent;
        [SerializeField] private Transform buyListContent;
        [SerializeField] private Text emptyStateText;

        [Header("Player")]
        [SerializeField] private FirstPersonController playerController;

        [Header("Craftpix Sprites")]
        [SerializeField] private Sprite rowBgSprite;
        [SerializeField] private Sprite buttonNormalSprite;
        [SerializeField] private Sprite buttonHoverSprite;
        [SerializeField] private Sprite buttonPressedSprite;
        [SerializeField] private Sprite buttonDisabledSprite;

        private readonly List<ItemDefinition> _activeItemsForSale = new List<ItemDefinition>();
        private bool _allowSelling = true;
        private bool _showingSellTab = true;
        private float _relationshipSellBonus;
        private float _relationshipDiscount;
        [SerializeField] private Font _uiFont;

        private static readonly Color TabActiveColor = new Color(0.26f, 0.44f, 0.31f, 0.98f);
        private static readonly Color TabInactiveColor = new Color(0.14f, 0.17f, 0.21f, 0.90f);
        private static readonly Color RowBgColor = new Color(0.12f, 0.15f, 0.19f, 0.95f);
        private static readonly Color BtnGreen = new Color(0.24f, 0.56f, 0.34f, 1f);
        private static readonly Color BtnAmber = new Color(0.68f, 0.48f, 0.18f, 1f);
        private static readonly Color BtnDisabled = new Color(0.24f, 0.26f, 0.30f, 0.75f);

        public bool IsOpen => shopPanel != null && shopPanel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (closeButton != null)
                closeButton.onClick.AddListener(Close);
            if (sellTabButton != null)
                sellTabButton.onClick.AddListener(() => SwitchTab(true));
            if (buyTabButton != null)
                buyTabButton.onClick.AddListener(() => SwitchTab(false));

            if (shopPanel != null)
                shopPanel.SetActive(false);
        }

        private void Start()
        {
            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
        }

        private void OnDestroy()
        {
            if (closeButton != null)
                closeButton.onClick.RemoveListener(Close);
            if (sellTabButton != null)
                sellTabButton.onClick.RemoveAllListeners();
            if (buyTabButton != null)
                buyTabButton.onClick.RemoveAllListeners();
        }

        private void Update()
        {
            if (!IsOpen)
                return;

            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        public void OpenShop(
            string title,
            string subtitle,
            bool allowSelling,
            IReadOnlyList<ItemDefinition> itemsForSale,
            float relationshipSellBonus = 0f,
            float relationshipDiscount = 0f)
        {
            if (shopPanel == null)
                return;

            _allowSelling = allowSelling;
            _relationshipSellBonus = Mathf.Max(0f, relationshipSellBonus);
            _relationshipDiscount = Mathf.Clamp(relationshipDiscount, 0f, 0.5f);

            _activeItemsForSale.Clear();
            if (itemsForSale != null)
            {
                for (int i = 0; i < itemsForSale.Count; i++)
                {
                    if (itemsForSale[i] != null && !_activeItemsForSale.Contains(itemsForSale[i]))
                        _activeItemsForSale.Add(itemsForSale[i]);
                }
            }

            if (shopTitleText != null)
                shopTitleText.text = string.IsNullOrEmpty(title) ? "Village Market" : title;

            if (shopSubtitleText != null)
            {
                string perkNote = string.Empty;
                if (_relationshipSellBonus > 0.001f)
                    perkNote += $"  •  Sell Bonus +{Mathf.RoundToInt(_relationshipSellBonus * 100f)}%";
                if (_relationshipDiscount > 0.001f)
                    perkNote += $"  •  Discount -{Mathf.RoundToInt(_relationshipDiscount * 100f)}%";

                shopSubtitleText.text = (string.IsNullOrEmpty(subtitle) ? "Buy seeds & sell harvest" : subtitle) + perkNote;
            }

            if (sellTabButton != null)
                sellTabButton.gameObject.SetActive(_allowSelling);

            bool hasSellable = _allowSelling && HasAnySellableInInventory();
            _showingSellTab = hasSellable || _activeItemsForSale.Count == 0;

            shopPanel.SetActive(true);
            if (playerController != null)
                playerController.SetControlsLocked(true);

            RefreshUI();
        }

        public void Close()
        {
            if (shopPanel != null)
                shopPanel.SetActive(false);

            if (playerController != null)
                playerController.SetControlsLocked(false);
        }

        private void SwitchTab(bool showSell)
        {
            if (showSell && !_allowSelling)
                return;

            _showingSellTab = showSell;
            RefreshUI();
        }

        private void RefreshUI()
        {
            PlayerEconomyAndStamina econ = PlayerEconomyAndStamina.Instance;
            if (goldValueText != null)
                goldValueText.text = econ != null ? $"Gold: {econ.Gold}g" : "Gold: 0g";

            if (hotDemandBannerText != null)
            {
                if (MarketEconomyManager.Instance != null)
                    hotDemandBannerText.text = $"★ HOT TODAY: {MarketEconomyManager.Instance.GetHotDemandSummary()}";
                else
                    hotDemandBannerText.text = "★ Market Open";
            }

            if (sellTabBg != null)
                sellTabBg.color = buttonNormalSprite != null
                    ? (_showingSellTab ? Color.white : new Color(0.62f, 0.62f, 0.62f, 0.92f))
                    : (_showingSellTab ? TabActiveColor : TabInactiveColor);
            if (buyTabBg != null)
                buyTabBg.color = buttonNormalSprite != null
                    ? (!_showingSellTab ? Color.white : new Color(0.62f, 0.62f, 0.62f, 0.92f))
                    : (!_showingSellTab ? TabActiveColor : TabInactiveColor);

            if (sellSection != null)
                sellSection.SetActive(_showingSellTab);
            if (buySection != null)
                buySection.SetActive(!_showingSellTab);

            if (_showingSellTab)
                RebuildSellRows();
            else
                RebuildBuyRows();
        }

        private bool HasAnySellableInInventory()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null)
                return false;

            for (int i = 0; i < PlayerInventory.TotalSlotCount; i++)
            {
                var slot = inv.GetSlot(i);
                if (slot != null && !slot.IsEmpty && slot.item.baseSellPrice > 0)
                    return true;
            }
            return false;
        }

        private void RebuildSellRows()
        {
            ClearChildren(sellListContent);
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null || sellListContent == null)
            {
                SetEmptyMessage("No inventory available.");
                return;
            }

            List<ItemDefinition> uniqueSellables = new List<ItemDefinition>();
            for (int i = 0; i < PlayerInventory.TotalSlotCount; i++)
            {
                var slot = inv.GetSlot(i);
                if (slot != null && !slot.IsEmpty && slot.item.baseSellPrice > 0 && !uniqueSellables.Contains(slot.item))
                    uniqueSellables.Add(slot.item);
            }

            if (uniqueSellables.Count == 0)
            {
                SetEmptyMessage("You have no crops or forageables to sell.\nGather items or harvest crops, then return!");
                return;
            }

            SetEmptyMessage(string.Empty);

            for (int i = 0; i < uniqueSellables.Count; i++)
            {
                ItemDefinition item = uniqueSellables[i];
                int count = inv.GetItemCount(item);
                int unitPrice = MarketEconomyManager.Instance != null
                    ? MarketEconomyManager.Instance.GetSellPrice(item, _relationshipSellBonus)
                    : item.baseSellPrice;
                PriceTrend trend = MarketEconomyManager.Instance != null
                    ? MarketEconomyManager.Instance.GetTrend(item)
                    : PriceTrend.Flat;

                string trendBadge = FormatTrendBadge(trend);
                string title = $"{item.displayName}  x{count}";
                string subtitle = $"{unitPrice}g each  •  {trendBadge}";

                CreateItemRow(
                    sellListContent,
                    item.accentColor,
                    title,
                    subtitle,
                    "Sell 1",
                    true,
                    BtnGreen,
                    () => SellItem(item, 1),
                    $"Sell All ({unitPrice * count}g)",
                    count > 1,
                    BtnAmber,
                    () => SellItem(item, count)
                );
            }
        }

        private void RebuildBuyRows()
        {
            ClearChildren(buyListContent);
            if (buyListContent == null)
                return;

            if (_activeItemsForSale.Count == 0)
            {
                SetEmptyMessage("This merchant has no goods for sale today.");
                return;
            }

            SetEmptyMessage(string.Empty);
            PlayerEconomyAndStamina econ = PlayerEconomyAndStamina.Instance;
            int playerGold = econ != null ? econ.Gold : 0;

            for (int i = 0; i < _activeItemsForSale.Count; i++)
            {
                ItemDefinition item = _activeItemsForSale[i];
                if (item == null || item.baseBuyPrice <= 0)
                    continue;

                int unitPrice = MarketEconomyManager.Instance != null
                    ? MarketEconomyManager.Instance.GetBuyPrice(item, _relationshipDiscount)
                    : item.baseBuyPrice;

                string detail = item.category == ItemCategory.Seed && item.harvestItem != null
                    ? $"{unitPrice}g  •  Grows in {item.growthDays}d (Sells ~{item.harvestItem.baseSellPrice}g)"
                    : $"{unitPrice}g  •  {item.description}";

                bool canBuy1 = playerGold >= unitPrice;
                bool canBuy5 = playerGold >= unitPrice * 5;

                CreateItemRow(
                    buyListContent,
                    item.accentColor,
                    item.displayName,
                    detail,
                    $"Buy 1 ({unitPrice}g)",
                    canBuy1,
                    canBuy1 ? BtnGreen : BtnDisabled,
                    () => BuyItem(item, 1),
                    $"Buy 5 ({unitPrice * 5}g)",
                    canBuy5,
                    canBuy5 ? BtnAmber : BtnDisabled,
                    () => BuyItem(item, 5)
                );
            }
        }

        private void SellItem(ItemDefinition item, int qty)
        {
            PlayerInventory inv = PlayerInventory.Instance;
            PlayerEconomyAndStamina econ = PlayerEconomyAndStamina.Instance;
            if (inv == null || econ == null || item == null || qty <= 0)
                return;

            int actualQty = Mathf.Min(qty, inv.GetItemCount(item));
            if (actualQty <= 0)
                return;

            int unitPrice = MarketEconomyManager.Instance != null
                ? MarketEconomyManager.Instance.GetSellPrice(item, _relationshipSellBonus)
                : item.baseSellPrice;
            int totalGold = unitPrice * actualQty;

            if (inv.RemoveItem(item, actualQty))
            {
                econ.AddGold(totalGold);
                if (MarketEconomyManager.Instance != null)
                    MarketEconomyManager.Instance.RecordSale(item, actualQty);
                econ.Notify($"Sold {actualQty}x {item.displayName} for +{totalGold}g!");
                RefreshUI();
            }
        }

        private void BuyItem(ItemDefinition item, int qty)
        {
            PlayerInventory inv = PlayerInventory.Instance;
            PlayerEconomyAndStamina econ = PlayerEconomyAndStamina.Instance;
            if (inv == null || econ == null || item == null || qty <= 0)
                return;

            int unitPrice = MarketEconomyManager.Instance != null
                ? MarketEconomyManager.Instance.GetBuyPrice(item, _relationshipDiscount)
                : item.baseBuyPrice;
            int totalCost = unitPrice * qty;

            if (econ.Gold < totalCost)
            {
                econ.Notify($"Need {totalCost}g (you have {econ.Gold}g).");
                return;
            }

            if (!inv.AddItem(item, qty))
            {
                econ.Notify("Inventory full! Sell or use items to make space.");
                return;
            }

            econ.SpendGold(totalCost);
            econ.Notify($"Bought {qty}x {item.displayName} for {totalCost}g.");
            RefreshUI();
        }

        private static string FormatTrendBadge(PriceTrend trend)
        {
            switch (trend)
            {
                case PriceTrend.Hot:
                    return "<color=#FFD54F>★ HOT +45%</color>";
                case PriceTrend.Up:
                    return "<color=#81C784>▲ HIGH DEMAND</color>";
                case PriceTrend.Down:
                    return "<color=#E57373>▼ OVERSUPPLIED</color>";
                default:
                    return "<color=#B0BEC5>— STEADY</color>";
            }
        }

        private void SetEmptyMessage(string msg)
        {
            if (emptyStateText == null)
                return;

            bool hasMsg = !string.IsNullOrEmpty(msg);
            emptyStateText.gameObject.SetActive(hasMsg);
            if (hasMsg)
                emptyStateText.text = msg;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
                return;

            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        private Font GetFont()
        {
            if (_uiFont != null)
                return _uiFont;

            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _uiFont;
        }

        private void CreateItemRow(
            Transform parent,
            Color accentColor,
            string title,
            string subtitle,
            string btn1Label,
            bool btn1Enabled,
            Color btn1Color,
            UnityEngine.Events.UnityAction btn1Action,
            string btn2Label,
            bool btn2Enabled,
            Color btn2Color,
            UnityEngine.Events.UnityAction btn2Action)
        {
            Font font = GetFont();

            GameObject rowGo = new GameObject("ShopRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            Image rowBg = rowGo.GetComponent<Image>();
            if (rowBgSprite != null)
            {
                rowBg.sprite = rowBgSprite;
                rowBg.type = Image.Type.Sliced;
                rowBg.pixelsPerUnitMultiplier = 2.0f;
                rowBg.color = Color.white;
            }
            else
            {
                rowBg.color = RowBgColor;
            }

            LayoutElement le = rowGo.GetComponent<LayoutElement>();
            le.preferredHeight = 62f;
            le.minHeight = 62f;
            le.flexibleWidth = 1f;

            // Color Swatch
            GameObject swatchGo = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
            swatchGo.transform.SetParent(rowGo.transform, false);
            RectTransform swatchRt = swatchGo.GetComponent<RectTransform>();
            swatchRt.anchorMin = new Vector2(0f, 0.5f);
            swatchRt.anchorMax = new Vector2(0f, 0.5f);
            swatchRt.pivot = new Vector2(0f, 0.5f);
            swatchRt.anchoredPosition = new Vector2(12f, 0f);
            swatchRt.sizeDelta = new Vector2(34f, 34f);
            swatchGo.GetComponent<Image>().color = accentColor;

            // Title
            GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(rowGo.transform, false);
            RectTransform titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0.5f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(58f, 2f);
            titleRt.offsetMax = new Vector2(-248f, -6f);
            Text titleTxt = titleGo.GetComponent<Text>();
            titleTxt.font = font;
            titleTxt.fontSize = 19;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.color = Color.white;
            titleTxt.alignment = TextAnchor.LowerLeft;
            titleTxt.text = title;

            // Subtitle
            GameObject subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(Text));
            subGo.transform.SetParent(rowGo.transform, false);
            RectTransform subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(1f, 0.5f);
            subRt.offsetMin = new Vector2(58f, 6f);
            subRt.offsetMax = new Vector2(-248f, -2f);
            Text subTxt = subGo.GetComponent<Text>();
            subTxt.font = font;
            subTxt.fontSize = 16;
            subTxt.supportRichText = true;
            subTxt.color = new Color(0.82f, 0.86f, 0.90f, 1f);
            subTxt.alignment = TextAnchor.UpperLeft;
            subTxt.text = subtitle;

            // Button 1
            CreateRowButton(rowGo.transform, font, btn1Label, new Vector2(-132f, 0f), new Vector2(106f, 38f), btn1Enabled, btn1Color, btn1Action,
                buttonNormalSprite, buttonHoverSprite, buttonPressedSprite, buttonDisabledSprite);

            // Button 2
            CreateRowButton(rowGo.transform, font, btn2Label, new Vector2(-12f, 0f), new Vector2(114f, 38f), btn2Enabled, btn2Color, btn2Action,
                buttonNormalSprite, buttonHoverSprite, buttonPressedSprite, buttonDisabledSprite);
        }

        private static void CreateRowButton(
            Transform parent,
            Font font,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            bool interactable,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick,
            Sprite normalSpr,
            Sprite hoverSpr,
            Sprite pressedSpr,
            Sprite disabledSpr)
        {
            GameObject btnGo = new GameObject("ActionBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnGo.GetComponent<Image>();
            Button btn = btnGo.GetComponent<Button>();
            if (normalSpr != null)
            {
                img.sprite = normalSpr;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.0f;
                img.color = interactable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = hoverSpr != null ? hoverSpr : normalSpr,
                    pressedSprite = pressedSpr != null ? pressedSpr : normalSpr,
                    selectedSprite = hoverSpr != null ? hoverSpr : normalSpr,
                    disabledSprite = disabledSpr != null ? disabledSpr : normalSpr
                };
            }
            else
            {
                img.color = interactable ? bgColor : BtnDisabled;
            }

            btn.interactable = interactable;
            if (interactable && onClick != null)
                btn.onClick.AddListener(onClick);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(4f, 2f);
            txtRt.offsetMax = new Vector2(-4f, -2f);

            Text txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 16;
            txt.fontStyle = FontStyle.Bold;
            txt.color = interactable ? Color.white : new Color(0.65f, 0.68f, 0.72f, 0.85f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
        }
    }
}
