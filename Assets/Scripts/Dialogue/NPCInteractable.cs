using CozyValley.Core;
using CozyValley.Interaction;
using CozyValley.NPC;
using CozyValley.TimeSystem;
using CozyValley.UI;
using UnityEngine;

namespace CozyValley.Dialogue
{
    public class NPCInteractable : MonoBehaviour, IInteractable
    {
        [Header("Dialogue")]
        [SerializeField] private NPCProfile npcProfile;
        [SerializeField] private DialogueUIController dialogueUI;

        [Header("Runtime State")]
        [SerializeField] private int startingHearts = 0;
        private NPCRuntimeState _runtimeState;

        [Header("Context")]
        [Tooltip("Location id used for contextual overrides, e.g. 'shop_counter', 'beach'.")]
        [SerializeField] private string locationId = "";
        [Tooltip("Activity id, e.g. 'working', 'eating'.")]
        [SerializeField] private string activityId = "";
        [Tooltip("Weather id; leave empty to auto-resolve to 'sunny'.")]
        [SerializeField] private string weatherId = "";

        [Header("Legacy NPC (optional, for heart sync)")]
        [SerializeField] private NpcDefinition legacyNpcDefinition;

        public NPCProfile Profile => npcProfile;
        public NPCRuntimeState State
        {
            get
            {
                if (_runtimeState == null)
                {
                    _runtimeState = new NPCRuntimeState { currentHearts = startingHearts };
                }
                return _runtimeState;
            }
        }

        public string InteractionPrompt => npcProfile != null
            ? $"[E] Talk to {npcProfile.displayName}"
            : "[E] Talk";

        private void Awake()
        {
            if (_runtimeState == null)
                _runtimeState = new NPCRuntimeState { currentHearts = startingHearts };
        }

        private void Start()
        {
            if (dialogueUI == null)
                dialogueUI = FindObjectOfType<DialogueUIController>();
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (dialogueUI != null && dialogueUI.CurrentState != DialogueUIController.State.Closed)
                return false;
            return true;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (npcProfile == null || dialogueUI == null) return;

            // Prevent immediate reopen on the same frame the previous dialogue closed.
            if (dialogueUI.LastClosedFrame == Time.frameCount) return;

            // sync hearts from legacy relationship manager if available
            if (legacyNpcDefinition != null && NpcRelationshipManager.Instance != null)
            {
                State.currentHearts = NpcRelationshipManager.Instance.GetHearts(legacyNpcDefinition.npcId);
            }

            DialogueContext ctx = GetContext();
            NpcCharacter npcChar = GetComponent<NpcCharacter>();
            dialogueUI.StartDialogue(npcProfile, State, ctx, npcChar);
        }

        public DialogueContext GetContext()
        {
            string timeSlot = ResolveTimeSlot();
            string weather = string.IsNullOrEmpty(weatherId) ? "sunny" : weatherId;

            return new DialogueContext
            {
                locationId = locationId,
                activityId = activityId,
                weatherId = weather,
                timeSlotId = timeSlot
            };
        }

        private string ResolveTimeSlot()
        {
            if (GameTimeManager.Instance == null) return "morning";
            int h = GameTimeManager.Instance.CurrentHour;
            if (h >= 5 && h < 12) return "morning";
            if (h >= 12 && h < 17) return "afternoon";
            if (h >= 17 && h < 21) return "evening";
            return "night";
        }
    }
}