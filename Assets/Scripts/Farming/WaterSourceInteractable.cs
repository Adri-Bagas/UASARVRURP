using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Interaction;
using UnityEngine;

namespace CozyValley.Farming
{
    public class WaterSourceInteractable : MonoBehaviour, IInteractable
    {
        public const string WateringCanItemId = "watering_can";

        [SerializeField] private string sourceName = "Well";

        public string InteractionPrompt
        {
            get
            {
                ItemDefinition held = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedItem : null;
                if (held != null && held.itemId == WateringCanItemId)
                {
                    WateringCanState can = WateringCanState.Instance;
                    if (can != null && can.CurrentWater < can.MaxWater)
                        return $"[E] Refill Watering Can at {sourceName}";
                    return $"{sourceName} (Watering Can Full)";
                }
                return $"Equip Watering Can (1) to refill at {sourceName}";
            }
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            return true;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null) return;

            PlayerInventory inv = interactor.Inventory;
            PlayerEconomyAndStamina econ = interactor.EconomyAndStamina;
            ItemDefinition held = inv != null ? inv.SelectedItem : null;

            if (held == null || held.itemId != WateringCanItemId)
            {
                if (econ != null) econ.Notify("Select your Watering Can (Slot 1) to refill.");
                return;
            }

            WateringCanState can = WateringCanState.Instance;
            if (can == null) return;

            if (can.CurrentWater >= can.MaxWater)
            {
                if (econ != null) econ.Notify("Watering Can is already full.");
                return;
            }

            can.RefillFull();
            if (econ != null) econ.Notify($"Watering Can refilled ({can.CurrentWater}/{can.MaxWater})");
        }
    }
}
