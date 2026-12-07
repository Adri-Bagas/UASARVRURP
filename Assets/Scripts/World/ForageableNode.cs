using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Interaction;
using CozyValley.Player;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.World
{
    public class ForageableNode : MonoBehaviour, IInteractable
    {
        [Header("Forage Setup")]
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int yieldAmount = 1;
        [SerializeField, Min(0)] private int staminaCost = 4;
        [SerializeField] private string interactVerb = "Forage";
        [SerializeField] private bool respawnNextDay = true;

        private Renderer[] _renderers;
        private Collider[] _colliders;
        private bool _collected;
        private bool _subscribedToTime;

        public string InteractionPrompt => (_collected || item == null)
            ? string.Empty
            : $"[E] {interactVerb} {item.displayName}";

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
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

        public bool CanInteract(PlayerInteractor interactor)
        {
            return !_collected && item != null;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (_collected || item == null || interactor == null)
                return;

            PlayerInventory inventory = interactor.Inventory;
            PlayerEconomyAndStamina economy = interactor.EconomyAndStamina;

            if (economy != null && !economy.HasStamina(staminaCost))
            {
                economy.Notify("Too tired! Eat food or sleep.");
                return;
            }

            if (inventory == null || !inventory.AddItem(item, yieldAmount))
            {
                if (economy != null)
                    economy.Notify("Hotbar is full!");
                return;
            }

            if (economy != null)
            {
                economy.SpendStamina(staminaCost);
                string costSuffix = staminaCost > 0 ? $" (-{staminaCost} Energy)" : string.Empty;
                economy.Notify($"+{yieldAmount} {item.displayName}{costSuffix}");
            }

            SetCollectedState(true);
            FirstPersonHeldItem.Instance?.PlayUseAnimation(false);
        }

        private void HandleDayChanged(int day)
        {
            if (respawnNextDay && day > 1 && _collected)
                SetCollectedState(false);
        }

        private void SetCollectedState(bool collected)
        {
            _collected = collected;
            bool active = !collected;

            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                        _renderers[i].enabled = active;
                }
            }

            if (_colliders != null)
            {
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null)
                        _colliders[i].enabled = active;
                }
            }
        }
    }
}
