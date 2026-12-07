using CozyValley.Core;
using CozyValley.Interaction;
using CozyValley.NPC;
using CozyValley.Player;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.Economy
{
    public class ShippingBinInteractable : MonoBehaviour, IInteractable
    {
        public static int LastNightEarnings { get; private set; }
        public static int LastNightShippedCount { get; private set; }

        private int _pendingGold;
        private int _pendingCount;
        private bool _subscribedToTime;

        public string InteractionPrompt
        {
            get
            {
                PlayerInventory inv = PlayerInventory.Instance;
                ItemDefinition held = inv != null ? inv.SelectedItem : null;
                if (held != null && held.baseSellPrice > 0)
                {
                    float bonus = NpcRelationshipManager.Instance != null ? NpcRelationshipManager.Instance.GetGlobalSellBonus() : 0f;
                    int price = MarketEconomyManager.Instance != null
                        ? MarketEconomyManager.Instance.GetSellPrice(held, bonus)
                        : held.baseSellPrice;
                    return $"[E] Ship {held.displayName} (+{price}g tonight)";
                }

                return _pendingGold > 0
                    ? $"[E] Shipping Bin (Hold crop/forage to ship | Queued: {_pendingGold}g)"
                    : "[E] Shipping Bin (Hold crop/forage to ship)";
            }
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

        private void HandleDayChanged(int newDay)
        {
            if (newDay <= 1)
                return;

            LastNightEarnings = _pendingGold;
            LastNightShippedCount = _pendingCount;

            if (_pendingGold > 0 && PlayerEconomyAndStamina.Instance != null)
                PlayerEconomyAndStamina.Instance.AddGold(_pendingGold);

            _pendingGold = 0;
            _pendingCount = 0;
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            return true;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null || interactor.Inventory == null)
                return;

            ItemDefinition held = interactor.Inventory.SelectedItem;
            if (held != null && held.baseSellPrice > 0)
            {
                float bonus = NpcRelationshipManager.Instance != null ? NpcRelationshipManager.Instance.GetGlobalSellBonus() : 0f;
                int price = MarketEconomyManager.Instance != null
                    ? MarketEconomyManager.Instance.GetSellPrice(held, bonus)
                    : held.baseSellPrice;

                if (interactor.Inventory.RemoveFromSelectedSlot(1))
                {
                    _pendingGold += price;
                    _pendingCount += 1;

                    if (MarketEconomyManager.Instance != null)
                        MarketEconomyManager.Instance.RecordSale(held, 1);

                    if (FirstPersonHeldItem.Instance != null)
                        FirstPersonHeldItem.Instance.PlayUseAnimation(false);

                    if (interactor.EconomyAndStamina != null)
                        interactor.EconomyAndStamina.Notify($"Shipped {held.displayName} (+{price}g tonight | Total queued: {_pendingGold}g)");
                }
                return;
            }

            if (interactor.EconomyAndStamina != null)
            {
                if (_pendingGold > 0)
                    interactor.EconomyAndStamina.Notify($"Shipping Bin: {_pendingCount} item(s) queued for +{ _pendingGold }g tomorrow morning.");
                else
                    interactor.EconomyAndStamina.Notify("Hold a harvested crop or forageable item to ship it overnight.");
            }
        }
    }
}
