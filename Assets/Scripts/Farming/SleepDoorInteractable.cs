using CozyValley.Interaction;
using CozyValley.TimeSystem;
using CozyValley.UI;
using UnityEngine;

namespace CozyValley.Farming
{
    public class SleepDoorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField, Range(4f, 10f)] private float wakeUpHour = 6.5f;
        [SerializeField] private SleepSummaryUI summaryUI;

        public string InteractionPrompt => "[E] Sleep until Morning (6:30 AM)";

        public bool CanInteract(PlayerInteractor interactor)
        {
            return summaryUI == null || !summaryUI.IsOpen;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (GameTimeManager.Instance == null)
                return;

            GameTimeManager.Instance.SkipToNextMorning(wakeUpHour);

            int newDay = GameTimeManager.Instance.CurrentDay;
            var summary = FarmPlotTile.GetOvernightSummary();

            if (summaryUI != null)
            {
                summaryUI.ShowSummary(newDay, summary.grew, summary.ready);
            }
            else if (interactor != null && interactor.EconomyAndStamina != null)
            {
                interactor.EconomyAndStamina.Notify($"Good morning! Day {newDay} begins.");
            }
        }
    }
}
