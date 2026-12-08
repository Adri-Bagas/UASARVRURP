using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.Interaction;
using CozyValley.NPC;
using CozyValley.UI;
using UnityEngine;

namespace CozyValley.Economy
{
    public class ShopInteractable : MonoBehaviour, IInteractable
    {
        [Header("Shop Configuration")]
        [SerializeField] private string shopName = "General Store";
        [SerializeField] private string shopSubtitle = "Fresh valley supplies & crop market";
        [SerializeField] private bool allowSelling = true;
        [SerializeField] private List<ItemDefinition> itemsForSale = new List<ItemDefinition>();

        [Header("Relationship Unlock (Optional)")]
        [SerializeField] private bool unlockRareSeedsWithFlora = false;
        [SerializeField] private List<ItemDefinition> rareItemsForSale = new List<ItemDefinition>();
        [SerializeField] private ShopUI shopUI;

        [Header("NPC Schedule (Optional)")]
        [Tooltip("If set, the shop is only interactable while this NPC is at the store.")]
        [SerializeField] private NpcCharacter requiredNpc;

        private bool _isAvailable = true;

        public string InteractionPrompt => $"[E] Open {shopName}";

        public bool IsAvailable => _isAvailable && (requiredNpc == null || requiredNpc.IsAtStore);

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (!IsAvailable)
                return false;
            ShopUI targetUi = shopUI != null ? shopUI : ShopUI.Instance;
            return targetUi == null || !targetUi.IsOpen;
        }

        public void SetAvailable(bool available)
        {
            _isAvailable = available;
        }

        public void Interact(PlayerInteractor interactor)
        {
            OpenForPlayer();
        }

        public void OpenForPlayer()
        {
            ShopUI targetUi = shopUI != null ? shopUI : ShopUI.Instance;
            if (targetUi == null)
            {
                if (PlayerEconomyAndStamina.Instance != null)
                    PlayerEconomyAndStamina.Instance.Notify("Shop UI is unavailable.");
                return;
            }

            float sellBonus = NpcRelationshipManager.Instance != null ? NpcRelationshipManager.Instance.GetGlobalSellBonus() : 0f;
            float discount = NpcRelationshipManager.Instance != null ? NpcRelationshipManager.Instance.GetGlobalSeedDiscount() : 0f;
            bool rareUnlocked = !unlockRareSeedsWithFlora || (NpcRelationshipManager.Instance != null && NpcRelationshipManager.Instance.AreRareSeedsUnlocked());

            List<ItemDefinition> combined = new List<ItemDefinition>();
            if (itemsForSale != null)
                combined.AddRange(itemsForSale);
            if (rareUnlocked && rareItemsForSale != null)
            {
                for (int i = 0; i < rareItemsForSale.Count; i++)
                {
                    if (rareItemsForSale[i] != null && !combined.Contains(rareItemsForSale[i]))
                        combined.Add(rareItemsForSale[i]);
                }
            }

            targetUi.OpenShop(shopName, shopSubtitle, allowSelling, combined, sellBonus, discount);
        }
    }
}
