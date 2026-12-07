using System;
using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.Economy
{
    public enum PriceTrend
    {
        Down = -1,
        Flat = 0,
        Up = 1,
        Hot = 2
    }

    public class MarketEconomyManager : MonoBehaviour
    {
        public static MarketEconomyManager Instance { get; private set; }

        [Header("Catalog")]
        [SerializeField] private List<ItemDefinition> marketCatalog = new List<ItemDefinition>();

        [Header("Dynamic Pricing Rules")]
        [SerializeField, Range(0.50f, 1.00f)] private float minMultiplier = 0.70f;
        [SerializeField, Range(1.00f, 2.00f)] private float maxMultiplier = 1.35f;
        [SerializeField, Range(1.10f, 2.50f)] private float hotDemandMultiplier = 1.45f;
        [SerializeField, Range(0.00f, 0.25f)] private float oversellPenaltyPerUnit = 0.03f;
        [SerializeField, Range(0.00f, 0.50f)] private float dailyReboundRate = 0.12f;
        [SerializeField, Range(0.00f, 0.35f)] private float randomJitter = 0.12f;

        private sealed class ItemMarketState
        {
            public float currentMultiplier = 1f;
            public float previousMultiplier = 1f;
            public int soldToday;
            public PriceTrend trend = PriceTrend.Flat;
        }

        private readonly Dictionary<ItemDefinition, ItemMarketState> _states = new Dictionary<ItemDefinition, ItemMarketState>();
        private bool _subscribedToTime;

        public ItemDefinition HotDemandItem { get; private set; }
        public IReadOnlyList<ItemDefinition> Catalog => marketCatalog;
        public event Action OnMarketUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializeStates();
            RollDailyMarket(1, true);
        }

        private void Start()
        {
            if (GameTimeManager.Instance != null)
            {
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;
                _subscribedToTime = true;
            }

            OnMarketUpdated?.Invoke();
        }

        private void OnDestroy()
        {
            if (_subscribedToTime && GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }

        private void HandleDayChanged(int newDay)
        {
            if (newDay > 1)
                RollDailyMarket(newDay, false);
        }

        private void InitializeStates()
        {
            _states.Clear();
            if (marketCatalog == null)
                return;

            for (int i = 0; i < marketCatalog.Count; i++)
            {
                ItemDefinition item = marketCatalog[i];
                if (item != null && !_states.ContainsKey(item))
                    _states[item] = new ItemMarketState();
            }
        }

        private void EnsureState(ItemDefinition item)
        {
            if (item != null && !_states.ContainsKey(item))
                _states[item] = new ItemMarketState();
        }

        public void RollDailyMarket(int day, bool isInitial)
        {
            if (marketCatalog == null || marketCatalog.Count == 0)
                return;

            List<ItemDefinition> hotCandidates = new List<ItemDefinition>();
            for (int i = 0; i < marketCatalog.Count; i++)
            {
                ItemDefinition item = marketCatalog[i];
                if (item == null) continue;
                EnsureState(item);

                if (item.baseSellPrice > 0 && (item.category == ItemCategory.Forage || item.category == ItemCategory.Crop))
                    hotCandidates.Add(item);
            }

            ItemDefinition previousHot = HotDemandItem;
            HotDemandItem = null;
            if (hotCandidates.Count > 0)
            {
                System.Random hotRng = new System.Random(day * 4999 + 2027);
                int chosen = hotRng.Next(0, hotCandidates.Count);
                if (hotCandidates.Count > 1 && hotCandidates[chosen] == previousHot)
                    chosen = (chosen + 1) % hotCandidates.Count;
                HotDemandItem = hotCandidates[chosen];
            }

            for (int i = 0; i < marketCatalog.Count; i++)
            {
                ItemDefinition item = marketCatalog[i];
                if (item == null) continue;

                ItemMarketState state = _states[item];
                state.previousMultiplier = isInitial ? 1f : state.currentMultiplier;

                System.Random rng = new System.Random(day * 7919 + i * 97 + 1337);
                float jitter = (float)(rng.NextDouble() * 2.0 - 1.0) * randomJitter;

                float nextMult;
                if (isInitial)
                {
                    nextMult = 1f + jitter * 0.75f;
                }
                else
                {
                    float baseMult = state.currentMultiplier;
                    if (state.soldToday > 0)
                    {
                        float penalty = Mathf.Min(0.35f, state.soldToday * oversellPenaltyPerUnit);
                        baseMult -= penalty;
                    }
                    else
                    {
                        baseMult = Mathf.Lerp(baseMult, 1f, dailyReboundRate);
                    }

                    nextMult = baseMult + jitter;
                }

                nextMult = Mathf.Clamp(nextMult, minMultiplier, maxMultiplier);

                if (item == HotDemandItem)
                {
                    state.currentMultiplier = hotDemandMultiplier;
                    state.trend = PriceTrend.Hot;
                }
                else
                {
                    state.currentMultiplier = nextMult;
                    float delta = state.currentMultiplier - state.previousMultiplier;
                    if (delta >= 0.04f)
                        state.trend = PriceTrend.Up;
                    else if (delta <= -0.04f)
                        state.trend = PriceTrend.Down;
                    else
                        state.trend = PriceTrend.Flat;
                }

                state.soldToday = 0;
            }

            OnMarketUpdated?.Invoke();
        }

        public float GetMultiplier(ItemDefinition item)
        {
            if (item == null)
                return 1f;

            if (_states.TryGetValue(item, out ItemMarketState state))
                return state.currentMultiplier;

            return 1f;
        }

        public PriceTrend GetTrend(ItemDefinition item)
        {
            if (item == null)
                return PriceTrend.Flat;

            if (_states.TryGetValue(item, out ItemMarketState state))
                return state.trend;

            return PriceTrend.Flat;
        }

        public int GetSellPrice(ItemDefinition item, float relationshipSellBonus = 0f)
        {
            if (item == null || item.baseSellPrice <= 0)
                return 0;

            float mult = GetMultiplier(item);
            float bonus = 1f + Mathf.Max(0f, relationshipSellBonus);
            return Mathf.Max(1, Mathf.RoundToInt(item.baseSellPrice * mult * bonus));
        }

        public int GetBuyPrice(ItemDefinition item, float relationshipDiscount = 0f)
        {
            if (item == null || item.baseBuyPrice <= 0)
                return 0;

            float mult = Mathf.Clamp(GetMultiplier(item), 0.90f, 1.15f);
            float discountFactor = 1f - Mathf.Clamp(relationshipDiscount, 0f, 0.50f);
            return Mathf.Max(1, Mathf.RoundToInt(item.baseBuyPrice * mult * discountFactor));
        }

        public void RecordSale(ItemDefinition item, int quantity)
        {
            if (item == null || quantity <= 0)
                return;

            EnsureState(item);
            _states[item].soldToday += quantity;
        }

        public string GetHotDemandSummary()
        {
            if (HotDemandItem == null)
                return "Market Stable";

            int hotPrice = GetSellPrice(HotDemandItem);
            return $"{HotDemandItem.displayName} ({hotPrice}g, +45%)";
        }
    }
}
