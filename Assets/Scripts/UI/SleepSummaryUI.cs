using CozyValley.Economy;
using CozyValley.NPC;
using CozyValley.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    public class SleepSummaryUI : MonoBehaviour
    {
        [SerializeField] private GameObject sleepSummaryPanel;
        [SerializeField] private Text titleText;
        [SerializeField] private Text detailsText;
        [SerializeField] private Button continueButton;
        [SerializeField] private FirstPersonController playerController;

        public bool IsOpen => sleepSummaryPanel != null && sleepSummaryPanel.activeSelf;

        private void Awake()
        {
            if (continueButton != null)
                continueButton.onClick.AddListener(Close);

            if (sleepSummaryPanel != null)
                sleepSummaryPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (continueButton != null)
                continueButton.onClick.RemoveListener(Close);
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        public void ShowSummary(int newDay, int cropsGrew, int cropsReady)
        {
            if (sleepSummaryPanel == null) return;

            if (titleText != null)
                titleText.text = $"Day {newDay}  —  Good Morning!";

            if (detailsText != null)
            {
                string shipLine = ShippingBinInteractable.LastNightEarnings > 0
                    ? $"• Shipping Bin payout: +{ShippingBinInteractable.LastNightEarnings}g ({ShippingBinInteractable.LastNightShippedCount} items)\n"
                    : string.Empty;
                string stipendLine = (NpcRelationshipManager.Instance != null && NpcRelationshipManager.Instance.LastNightTownDividend > 0)
                    ? $"• Mayor Arthur's Town Stipend: +{NpcRelationshipManager.Instance.LastNightTownDividend}g\n"
                    : string.Empty;
                string hotLine = MarketEconomyManager.Instance != null
                    ? $"\n• Today's Hot Demand: {MarketEconomyManager.Instance.GetHotDemandSummary()}"
                    : string.Empty;

                detailsText.text =
                    $"• Rested until 06:30 AM (Energy fully restored to 100)\n" +
                    shipLine +
                    stipendLine +
                    $"• Watered crops that grew overnight: {cropsGrew}\n" +
                    $"• Crops ready to harvest right now: {cropsReady}\n" +
                    $"• Valley forageables have regrown!" +
                    hotLine;
            }

            sleepSummaryPanel.SetActive(true);
            if (playerController != null)
                playerController.SetControlsLocked(true);
        }

        public void Close()
        {
            if (sleepSummaryPanel != null)
                sleepSummaryPanel.SetActive(false);

            if (playerController != null)
                playerController.SetControlsLocked(false);
        }
    }
}
