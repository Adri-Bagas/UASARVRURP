using System;
using CozyValley.Core;
using CozyValley.Economy;
using CozyValley.Player;
using UnityEngine;

namespace CozyValley.Interaction
{
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerEconomyAndStamina economyAndStamina;

        [Header("Raycast Settings")]
        [SerializeField, Min(0.5f)] private float interactDistance = 4.2f;
        [SerializeField] private LayerMask interactMask = ~0;

        public PlayerInventory Inventory => inventory;
        public PlayerEconomyAndStamina EconomyAndStamina => economyAndStamina;
        public IInteractable CurrentTarget { get; private set; }
        public string CurrentPrompt { get; private set; } = string.Empty;

        private void Awake()
        {
            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();
            if (playerController == null)
                playerController = GetComponent<FirstPersonController>();
            if (inventory == null)
                inventory = GetComponent<PlayerInventory>();
            if (economyAndStamina == null)
                economyAndStamina = GetComponent<PlayerEconomyAndStamina>();
        }

        private void Update()
        {
            if (playerController != null && playerController.IsControlsLocked)
            {
                CurrentTarget = null;
                CurrentPrompt = string.Empty;
                return;
            }

            UpdateCurrentTarget();

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (CurrentTarget != null)
                    CurrentTarget.Interact(this);
                return;
            }

            if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked)
            {
                if (CurrentTarget != null)
                {
                    CurrentTarget.Interact(this);
                }
                else
                {
                    TryEatSelectedItem();
                }
            }
        }

        private void UpdateCurrentTarget()
        {
            CurrentTarget = null;
            CurrentPrompt = string.Empty;

            if (playerCamera == null)
                return;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, interactDistance, interactMask, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0)
                return;

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Transform selfRoot = transform.root;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.transform.root == selfRoot)
                    continue;

                IInteractable interactable = col.GetComponentInParent<IInteractable>();
                if (interactable != null && interactable.CanInteract(this))
                {
                    CurrentTarget = interactable;
                    CurrentPrompt = interactable.InteractionPrompt ?? string.Empty;
                    return;
                }
            }
        }

        private void TryEatSelectedItem()
        {
            if (inventory == null || economyAndStamina == null)
                return;

            ItemDefinition held = inventory.SelectedItem;
            if (held == null || held.staminaRestore <= 0)
                return;

            if (economyAndStamina.Stamina >= economyAndStamina.MaxStamina)
            {
                economyAndStamina.Notify("Energy is already full.");
                return;
            }

            if (inventory.RemoveFromSelectedSlot(1))
            {
                economyAndStamina.RestoreStamina(held.staminaRestore);
                economyAndStamina.Notify($"Ate {held.displayName} (+{held.staminaRestore} Energy)");
                FirstPersonHeldItem.Instance?.PlayUseAnimation(false);
            }
        }
    }
}
