using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Farming;
using CozyValley.Interaction;
using CozyValley.TimeSystem;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    public class GameHudUI : MonoBehaviour
    {
        [Header("Data Sources")]
        [SerializeField] private GameTimeManager timeManager;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerEconomyAndStamina economy;
        [SerializeField] private PlayerInteractor interactor;

        [Header("Top-Right Status Card")]
        [SerializeField] private Text dayTimeText;
        [SerializeField] private Text phaseText;
        [SerializeField] private Text goldText;
        [SerializeField] private Image staminaFillImage;
        [SerializeField] private Text staminaValueText;

        [Header("Center Reticle & Prompt")]
        [SerializeField] private Image crosshairImage;
        [SerializeField] private GameObject promptContainer;
        [SerializeField] private Text promptText;

        [Header("Bottom 9-Slot Hotbar")]
        [SerializeField] private Image[] slotBackgrounds = new Image[PlayerInventory.SlotCount];
        [SerializeField] private Image[] slotBorders = new Image[PlayerInventory.SlotCount];
        [SerializeField] private Image[] slotBadges = new Image[PlayerInventory.SlotCount];
        [SerializeField] private Text[] slotNames = new Text[PlayerInventory.SlotCount];
        [SerializeField] private Text[] slotCounts = new Text[PlayerInventory.SlotCount];
        [SerializeField] private Text selectedItemHintText;

        [Header("Toast Feed & Controls")]
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private Text toastText;
        [SerializeField] private GameObject controlsHintPanel;

        private float _toastTimer;
        private const float ToastHoldSeconds = 2.1f;
        private const float ToastFadeSeconds = 0.65f;

        private static readonly Color SlotNormalBg = new Color(0.11f, 0.13f, 0.16f, 0.86f);
        private static readonly Color SlotSelectedBg = new Color(0.20f, 0.23f, 0.27f, 0.96f);
        private static readonly Color SlotNormalBorder = new Color(0.38f, 0.42f, 0.48f, 0.70f);
        private static readonly Color SlotSelectedBorder = new Color(0.95f, 0.78f, 0.32f, 1.0f);
        private static readonly Color EmptyBadgeColor = new Color(0.24f, 0.27f, 0.32f, 0.35f);

        private void Start()
        {
            ResolveMissingReferences();
            SubscribeEvents();
            RefreshAll();

            if (toastGroup != null)
                toastGroup.alpha = 0f;
            if (promptContainer != null)
                promptContainer.SetActive(false);
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.H) && controlsHintPanel != null)
                controlsHintPanel.SetActive(!controlsHintPanel.activeSelf);

            UpdatePrompt();
            UpdateToastFade();
        }

        private void ResolveMissingReferences()
        {
            if (timeManager == null) timeManager = GameTimeManager.Instance;
            if (inventory == null) inventory = PlayerInventory.Instance;
            if (economy == null) economy = PlayerEconomyAndStamina.Instance;
            if (interactor == null && inventory != null)
                interactor = inventory.GetComponent<PlayerInteractor>();
        }

        private void SubscribeEvents()
        {
            if (inventory != null)
            {
                inventory.OnInventoryChanged += RefreshHotbar;
                inventory.OnSelectionChanged += HandleSelectionChanged;
            }

            if (economy != null)
            {
                economy.OnGoldChanged += RefreshGold;
                economy.OnStaminaChanged += RefreshStamina;
                economy.OnToastMessage += ShowToast;
            }

            if (timeManager != null)
            {
                timeManager.OnMinuteChanged += HandleMinuteChanged;
                timeManager.OnDayChanged += HandleDayChanged;
                timeManager.OnPhaseChanged += HandlePhaseChanged;
            }

            if (WateringCanState.Instance != null)
                WateringCanState.Instance.OnWaterChanged += HandleWaterChanged;
        }

        private void UnsubscribeEvents()
        {
            if (inventory != null)
            {
                inventory.OnInventoryChanged -= RefreshHotbar;
                inventory.OnSelectionChanged -= HandleSelectionChanged;
            }

            if (economy != null)
            {
                economy.OnGoldChanged -= RefreshGold;
                economy.OnStaminaChanged -= RefreshStamina;
                economy.OnToastMessage -= ShowToast;
            }

            if (timeManager != null)
            {
                timeManager.OnMinuteChanged -= HandleMinuteChanged;
                timeManager.OnDayChanged -= HandleDayChanged;
                timeManager.OnPhaseChanged -= HandlePhaseChanged;
            }

            if (WateringCanState.Instance != null)
                WateringCanState.Instance.OnWaterChanged -= HandleWaterChanged;
        }

        private void RefreshAll()
        {
            RefreshTime();
            if (economy != null)
            {
                RefreshGold(economy.Gold);
                RefreshStamina(economy.Stamina, economy.MaxStamina);
            }
            RefreshHotbar();
        }

        private void HandleMinuteChanged(int hour, int minute) => RefreshTime();
        private void HandleDayChanged(int day) => RefreshTime();
        private void HandlePhaseChanged(TimePhase phase) => RefreshTime();
        private void HandleSelectionChanged(int index) => RefreshHotbar();
        private void HandleWaterChanged(int current, int max) => RefreshHotbar();

        private void RefreshTime()
        {
            if (timeManager == null)
                return;

            if (dayTimeText != null)
                dayTimeText.text = $"Day {timeManager.CurrentDay}  |  {timeManager.GetFormattedTime12h()}";

            if (phaseText != null)
            {
                string speedTag = timeManager.IsPaused ? " [PAUSED]" : (timeManager.TimeScale > 1.05f ? $" [{timeManager.TimeScale:0.#}x]" : string.Empty);
                phaseText.text = $"{timeManager.CurrentPhase}{speedTag}";
            }
        }

        private void RefreshGold(int gold)
        {
            if (goldText != null)
                goldText.text = $"{gold} g";
        }

        private void RefreshStamina(int current, int max)
        {
            float norm = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (staminaFillImage != null)
            {
                staminaFillImage.fillAmount = norm;
                if (staminaFillImage.sprite != null)
                    staminaFillImage.color = norm > 0.35f ? Color.white : new Color(0.95f, 0.48f, 0.35f, 1f);
                else
                    staminaFillImage.color = norm > 0.35f
                        ? new Color(0.36f, 0.80f, 0.44f, 1f)
                        : new Color(0.92f, 0.42f, 0.25f, 1f);
            }

            if (staminaValueText != null)
                staminaValueText.text = $"Energy  {current} / {max}";
        }

        private void RefreshHotbar()
        {
            if (inventory == null)
                return;

            int selected = inventory.SelectedSlotIndex;
            for (int i = 0; i < PlayerInventory.SlotCount; i++)
            {
                PlayerInventory.InventorySlot slot = inventory.GetSlot(i);
                bool isSelected = (i == selected);
                bool hasItem = slot != null && !slot.IsEmpty;

                if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                {
                    if (slotBackgrounds[i].sprite != null)
                        slotBackgrounds[i].color = isSelected ? new Color(1f, 0.96f, 0.82f, 1f) : new Color(0.88f, 0.88f, 0.88f, 1f);
                    else
                        slotBackgrounds[i].color = isSelected ? SlotSelectedBg : SlotNormalBg;
                }

                if (slotBorders != null && i < slotBorders.Length && slotBorders[i] != null)
                    slotBorders[i].color = isSelected ? SlotSelectedBorder : SlotNormalBorder;

                if (slotBadges != null && i < slotBadges.Length && slotBadges[i] != null)
                    slotBadges[i].color = hasItem ? slot.item.accentColor : EmptyBadgeColor;

                if (slotNames != null && i < slotNames.Length && slotNames[i] != null)
                    slotNames[i].text = hasItem
                        ? (!string.IsNullOrEmpty(slot.item.shortLabel) ? slot.item.shortLabel : slot.item.displayName)
                        : string.Empty;

                if (slotCounts != null && i < slotCounts.Length && slotCounts[i] != null)
                    slotCounts[i].text = (hasItem && slot.count > 1) ? slot.count.ToString() : string.Empty;
            }

            if (selectedItemHintText != null)
            {
                ItemDefinition held = inventory.SelectedItem;
                if (held == null)
                {
                    selectedItemHintText.text = $"Slot {selected + 1}: Empty";
                }
                else
                {
                    string extra;
                    if (held.itemId == WaterSourceInteractable.WateringCanItemId && WateringCanState.Instance != null)
                        extra = $"  |  Water: {WateringCanState.Instance.CurrentWater} / {WateringCanState.Instance.MaxWater}";
                    else if (held.staminaRestore > 0)
                        extra = $"  |  Left-Click to eat (+{held.staminaRestore} Energy)";
                    else if (held.baseSellPrice > 0)
                        extra = $"  |  Est. value {held.baseSellPrice}g";
                    else
                        extra = string.Empty;
                    selectedItemHintText.text = $"{held.displayName} ({held.category}){extra}";
                }
            }
        }

        private void UpdatePrompt()
        {
            if (interactor == null)
                return;

            string prompt = interactor.CurrentPrompt;
            bool hasTarget = !string.IsNullOrEmpty(prompt);

            if (promptContainer != null && promptContainer.activeSelf != hasTarget)
                promptContainer.SetActive(hasTarget);

            if (hasTarget && promptText != null)
                promptText.text = prompt;

            if (crosshairImage != null)
                crosshairImage.color = hasTarget ? new Color(1f, 0.88f, 0.42f, 1f) : new Color(1f, 1f, 1f, 0.82f);
        }

        private void ShowToast(string message)
        {
            if (toastText != null)
                toastText.text = message;

            _toastTimer = ToastHoldSeconds + ToastFadeSeconds;
            if (toastGroup != null)
                toastGroup.alpha = 1f;
        }

        private void UpdateToastFade()
        {
            if (toastGroup == null || _toastTimer <= 0f)
                return;

            _toastTimer -= Time.deltaTime;
            if (_toastTimer <= 0f)
            {
                toastGroup.alpha = 0f;
            }
            else if (_toastTimer < ToastFadeSeconds)
            {
                toastGroup.alpha = Mathf.Clamp01(_toastTimer / ToastFadeSeconds);
            }
        }
    }
}
