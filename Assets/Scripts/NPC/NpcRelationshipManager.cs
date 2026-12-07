using System;
using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.NPC
{
    public class NpcRelationshipManager : MonoBehaviour
    {
        public static NpcRelationshipManager Instance { get; private set; }

        public const int PointsPerHeart = 100;
        public const int MaxHearts = 5;
        public const int MaxPoints = 500;
        public const int DailyTalkPoints = 15;
        public const int FavoriteGiftPoints = 35;
        public const int LikedGiftPoints = 20;
        public const int NeutralGiftPoints = 10;

        [Header("Milo Care Package Seeds")]
        [SerializeField] private List<ItemDefinition> miloCareSeeds = new List<ItemDefinition>();

        private sealed class NpcState
        {
            public int points;
            public bool talkedToday;
            public bool giftedToday;
            public bool careClaimedToday;
        }

        private readonly Dictionary<string, NpcState> _states = new Dictionary<string, NpcState>();
        private bool _subscribedToTime;

        public int LastNightTownDividend { get; private set; }
        public event Action<string, int> OnRelationshipChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (GameTimeManager.Instance != null)
            {
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;
                _subscribedToTime = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedToTime && GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }

        private NpcState GetOrCreateState(string npcId)
        {
            string key = string.IsNullOrEmpty(npcId) ? "unknown" : npcId;
            if (!_states.TryGetValue(key, out NpcState state))
            {
                state = new NpcState();
                _states[key] = state;
            }
            return state;
        }

        private void HandleDayChanged(int newDay)
        {
            if (newDay <= 1)
                return;

            foreach (var kvp in _states)
            {
                kvp.Value.talkedToday = false;
                kvp.Value.giftedToday = false;
                kvp.Value.careClaimedToday = false;
            }

            LastNightTownDividend = GetHearts("mayor_arthur") * 15;
            if (LastNightTownDividend > 0 && PlayerEconomyAndStamina.Instance != null)
                PlayerEconomyAndStamina.Instance.AddGold(LastNightTownDividend);
        }

        public int GetPoints(string npcId) => GetOrCreateState(npcId).points;

        public int GetHearts(string npcId) => Mathf.Clamp(GetPoints(npcId) / PointsPerHeart, 0, MaxHearts);

        public bool HasTalkedToday(string npcId) => GetOrCreateState(npcId).talkedToday;

        public bool HasGiftedToday(string npcId) => GetOrCreateState(npcId).giftedToday;

        public bool TryTalk(NpcDefinition npc, out int pointsGained, out bool leveledUp, out string bonusNote)
        {
            pointsGained = 0;
            leveledUp = false;
            bonusNote = string.Empty;

            if (npc == null)
                return false;

            NpcState state = GetOrCreateState(npc.npcId);
            if (state.talkedToday)
                return false;

            state.talkedToday = true;
            int beforeHearts = Mathf.Clamp(state.points / PointsPerHeart, 0, MaxHearts);
            state.points = Mathf.Min(MaxPoints, state.points + DailyTalkPoints);
            int afterHearts = Mathf.Clamp(state.points / PointsPerHeart, 0, MaxHearts);
            pointsGained = DailyTalkPoints;
            leveledUp = afterHearts > beforeHearts;

            if (npc.perkType == NpcPerkType.DailyGiftCarePackage && afterHearts >= 1 && !state.careClaimedToday)
            {
                state.careClaimedToday = true;
                if (PlayerEconomyAndStamina.Instance != null)
                    PlayerEconomyAndStamina.Instance.RestoreStamina(15);

                string seedNote = string.Empty;
                if (miloCareSeeds != null && miloCareSeeds.Count > 0 && PlayerInventory.Instance != null)
                {
                    int day = GameTimeManager.Instance != null ? GameTimeManager.Instance.CurrentDay : 1;
                    ItemDefinition seed = miloCareSeeds[day % miloCareSeeds.Count];
                    if (seed != null && PlayerInventory.Instance.AddItem(seed, 1))
                        seedNote = $" & 1x {seed.displayName}";
                }
                bonusNote = $"Milo's Farmer Care Package: +15 Energy{seedNote}!";
            }

            OnRelationshipChanged?.Invoke(npc.npcId, state.points);
            return true;
        }

        public bool TryGift(NpcDefinition npc, ItemDefinition item, out int pointsGained, out bool leveledUp, out string reactionText)
        {
            pointsGained = 0;
            leveledUp = false;
            reactionText = string.Empty;

            if (npc == null || item == null)
            {
                reactionText = "Hold an item in your hotbar to give it as a gift.";
                return false;
            }

            if (item.category == ItemCategory.Tool)
            {
                reactionText = $"You shouldn't give away your {item.displayName}!";
                return false;
            }

            NpcState state = GetOrCreateState(npc.npcId);
            if (state.giftedToday)
            {
                reactionText = $"{npc.displayName} already received a gift from you today.";
                return false;
            }

            if (PlayerInventory.Instance == null || !PlayerInventory.Instance.RemoveItem(item, 1))
            {
                reactionText = "Item could not be taken from your inventory.";
                return false;
            }

            bool isFavorite = npc.favoriteItems != null && npc.favoriteItems.Contains(item);
            bool isLiked = !isFavorite && npc.likedItems != null && npc.likedItems.Contains(item);

            if (isFavorite)
            {
                pointsGained = FavoriteGiftPoints;
                reactionText = npc.favoriteGiftResponse;
            }
            else if (isLiked)
            {
                pointsGained = LikedGiftPoints;
                reactionText = npc.likedGiftResponse;
            }
            else
            {
                pointsGained = NeutralGiftPoints;
                reactionText = npc.neutralGiftResponse;
            }

            state.giftedToday = true;
            int beforeHearts = Mathf.Clamp(state.points / PointsPerHeart, 0, MaxHearts);
            state.points = Mathf.Min(MaxPoints, state.points + pointsGained);
            int afterHearts = Mathf.Clamp(state.points / PointsPerHeart, 0, MaxHearts);
            leveledUp = afterHearts > beforeHearts;

            OnRelationshipChanged?.Invoke(npc.npcId, state.points);
            return true;
        }

        public float GetGlobalSellBonus() => GetHearts("bram") * 0.05f;

        public float GetGlobalSeedDiscount() => GetHearts("flora") * 0.05f;

        public bool AreRareSeedsUnlocked() => GetHearts("flora") >= 2;

        public string GetActivePerkStatus(NpcDefinition npc)
        {
            if (npc == null)
                return string.Empty;

            int hearts = GetHearts(npc.npcId);
            switch (npc.perkType)
            {
                case NpcPerkType.SellPriceBonus:
                    return $"Perk: +5% crop & forage sell bonus per heart (Active: +{hearts * 5}%)";
                case NpcPerkType.SeedDiscountAndUnlock:
                {
                    string unlockState = hearts >= 2 ? "Pumpkin & Watermelon seeds UNLOCKED!" : "Unlocks Pumpkin & Watermelon seeds at 2♥";
                    return $"Perk: -5% seed discount/heart (Active: -{hearts * 5}%)  •  {unlockState}";
                }
                case NpcPerkType.DailyTownDividend:
                    return $"Perk: +15g daily town stipend per heart (Active: +{hearts * 15}g/day) + Market Tips";
                case NpcPerkType.DailyGiftCarePackage:
                    return hearts >= 1
                        ? "Perk: Chat daily for +15 Energy & a bonus seed packet! (Active)"
                        : "Perk: Reach 1♥ for daily +15 Energy & a bonus seed packet when chatting";
                default:
                    return npc.perkSummary;
            }
        }
    }
}
