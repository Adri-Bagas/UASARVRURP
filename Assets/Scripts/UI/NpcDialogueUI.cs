using System.Text;
using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.NPC;
using CozyValley.Player;
using CozyValley.TimeSystem;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    public class NpcDialogueUI : MonoBehaviour
    {
        public static NpcDialogueUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private Text nameText;
        [SerializeField] private Text roleText;
        [SerializeField] private Text heartsText;
        [SerializeField] private Text perkBadgeText;
        [SerializeField] private Text dialogueBodyText;
        [SerializeField] private Button talkButton;
        [SerializeField] private Text talkButtonLabel;
        [SerializeField] private Button giftButton;
        [SerializeField] private Text giftButtonLabel;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button closeButton;

        [Header("Player")]
        [SerializeField] private FirstPersonController playerController;

        private NpcDefinition _activeNpc;
        private ShopInteractable _linkedShop;
        private NpcCharacter _activeNpcCharacter;
        private string _currentDialogueText = string.Empty;

        public NpcCharacter ActiveNpcCharacter => _activeNpcCharacter;

        public bool IsOpen => dialoguePanel != null && dialoguePanel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (talkButton != null)
                talkButton.onClick.AddListener(HandleTalkClicked);
            if (giftButton != null)
                giftButton.onClick.AddListener(HandleGiftClicked);
            if (openShopButton != null)
                openShopButton.onClick.AddListener(HandleOpenShopClicked);
            if (closeButton != null)
                closeButton.onClick.AddListener(Close);

            if (dialoguePanel != null)
                dialoguePanel.SetActive(false);
        }

        private void Start()
        {
            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
        }

        private void OnDestroy()
        {
            if (talkButton != null) talkButton.onClick.RemoveListener(HandleTalkClicked);
            if (giftButton != null) giftButton.onClick.RemoveListener(HandleGiftClicked);
            if (openShopButton != null) openShopButton.onClick.RemoveListener(HandleOpenShopClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        public void Open(NpcDefinition npc, ShopInteractable linkedShop, NpcCharacter npcCharacter = null)
        {
            if (dialoguePanel == null || npc == null)
                return;

            _activeNpc = npc;
            _linkedShop = linkedShop;
            _activeNpcCharacter = npcCharacter;
            _currentDialogueText = PickDailyGreeting(npc);

            dialoguePanel.SetActive(true);
            if (playerController != null)
                playerController.SetControlsLocked(true);

            RefreshUI();
        }

        public void Close()
        {
            if (dialoguePanel != null)
                dialoguePanel.SetActive(false);

            if (playerController != null)
                playerController.SetControlsLocked(false);

            _activeNpc = null;
            _linkedShop = null;
            _activeNpcCharacter = null;
        }

        private string PickDailyGreeting(NpcDefinition npc)
        {
            string baseLine = "Good to see you out in Cozy Valley today!";
            if (npc.dailyDialogues != null && npc.dailyDialogues.Length > 0)
            {
                int day = GameTimeManager.Instance != null ? GameTimeManager.Instance.CurrentDay : 1;
                int idx = Mathf.Abs(day + npc.displayName.GetHashCode()) % npc.dailyDialogues.Length;
                if (!string.IsNullOrEmpty(npc.dailyDialogues[idx]))
                    baseLine = npc.dailyDialogues[idx];
            }

            if (npc.perkType == NpcPerkType.DailyTownDividend && MarketEconomyManager.Instance != null)
                baseLine += $"\n\n[Town Bulletin] Hot Demand today: {MarketEconomyManager.Instance.GetHotDemandSummary()}.";

            return baseLine;
        }

        private void RefreshUI()
        {
            if (_activeNpc == null)
                return;

            NpcRelationshipManager rel = NpcRelationshipManager.Instance;
            int points = rel != null ? rel.GetPoints(_activeNpc.npcId) : 0;
            int hearts = rel != null ? rel.GetHearts(_activeNpc.npcId) : 0;
            bool talked = rel != null && rel.HasTalkedToday(_activeNpc.npcId);
            bool gifted = rel != null && rel.HasGiftedToday(_activeNpc.npcId);

            if (nameText != null)
                nameText.text = _activeNpc.displayName;
            if (roleText != null)
                roleText.text = _activeNpc.roleTitle;
            if (heartsText != null)
                heartsText.text = FormatHearts(hearts, points);
            if (perkBadgeText != null)
                perkBadgeText.text = rel != null ? rel.GetActivePerkStatus(_activeNpc) : _activeNpc.perkSummary;
            if (dialogueBodyText != null)
                dialogueBodyText.text = _currentDialogueText;

            if (talkButton != null)
                talkButton.interactable = !talked;
            if (talkButtonLabel != null)
                talkButtonLabel.text = talked ? "Chatted Today" : $"Chat (+{NpcRelationshipManager.DailyTalkPoints} ♥)";

            ItemDefinition held = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedItem : null;
            bool canGiftItem = !gifted && held != null && held.category != ItemCategory.Tool;
            if (giftButton != null)
                giftButton.interactable = canGiftItem;
            if (giftButtonLabel != null)
            {
                if (gifted)
                    giftButtonLabel.text = "Gifted Today";
                else if (held == null || held.category == ItemCategory.Tool)
                    giftButtonLabel.text = "Hold Gift Item";
                else
                    giftButtonLabel.text = $"Gift {held.shortLabel}";
            }

            bool shopAvailable = _linkedShop != null && (_activeNpcCharacter == null || _activeNpcCharacter.IsAtStore);
            if (openShopButton != null)
            {
                openShopButton.gameObject.SetActive(_linkedShop != null);
                openShopButton.interactable = shopAvailable;
            }
        }

        private static string FormatHearts(int hearts, int points)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < NpcRelationshipManager.MaxHearts; i++)
                sb.Append(i < hearts ? "♥ " : "♡ ");
            sb.Append($" ({points}/{NpcRelationshipManager.MaxPoints})");
            return sb.ToString();
        }

        private void HandleTalkClicked()
        {
            if (_activeNpc == null || NpcRelationshipManager.Instance == null)
                return;

            if (NpcRelationshipManager.Instance.TryTalk(_activeNpc, out int gained, out bool leveledUp, out string bonusNote))
            {
                string extra = leveledUp ? $"\n\n★ Heart Level Up! ({NpcRelationshipManager.Instance.GetHearts(_activeNpc.npcId)}♥)" : string.Empty;
                if (!string.IsNullOrEmpty(bonusNote))
                    extra += $"\n★ {bonusNote}";

                _currentDialogueText = $"{PickDailyGreeting(_activeNpc)}{extra}";

                if (PlayerEconomyAndStamina.Instance != null)
                {
                    string toast = leveledUp
                        ? $"{_activeNpc.displayName} reached {NpcRelationshipManager.Instance.GetHearts(_activeNpc.npcId)}♥! (+{gained})"
                        : $"Chatted with {_activeNpc.displayName} (+{gained} friendship)";
                    PlayerEconomyAndStamina.Instance.Notify(toast);
                }
            }

            RefreshUI();
        }

        private void HandleGiftClicked()
        {
            if (_activeNpc == null || NpcRelationshipManager.Instance == null)
                return;

            ItemDefinition held = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedItem : null;
            if (NpcRelationshipManager.Instance.TryGift(_activeNpc, held, out int gained, out bool leveledUp, out string reaction))
            {
                if (FirstPersonHeldItem.Instance != null)
                    FirstPersonHeldItem.Instance.PlayUseAnimation(false);

                string levelStr = leveledUp ? $"\n\n★ Heart Level Up! ({NpcRelationshipManager.Instance.GetHearts(_activeNpc.npcId)}♥)" : string.Empty;
                _currentDialogueText = $"\"{reaction}\"{levelStr}";

                if (PlayerEconomyAndStamina.Instance != null)
                    PlayerEconomyAndStamina.Instance.Notify($"Gifted {held.displayName} to {_activeNpc.displayName} (+{gained} ♥)");
            }
            else
            {
                _currentDialogueText = reaction;
            }

            RefreshUI();
        }

        private void HandleOpenShopClicked()
        {
            if (_linkedShop == null)
                return;
            if (_activeNpcCharacter != null && !_activeNpcCharacter.IsAtStore)
            {
                if (PlayerEconomyAndStamina.Instance != null)
                    PlayerEconomyAndStamina.Instance.Notify($"{_activeNpc.displayName} isn't at the shop right now.");
                return;
            }
            ShopInteractable shop = _linkedShop;
            Close();
            shop.OpenForPlayer();
        }
    }
}
