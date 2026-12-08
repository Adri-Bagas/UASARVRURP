using UnityEngine;
using CozyValley.Dialogue;
using CozyValley.NPC;

namespace CozyValley.DebugTools
{
    public class RomanceDebug : MonoBehaviour
    {
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6))
            {
                ShowRomanceChoices();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F7))
            {
                InstantConfess();
                return;
            }
        }

        private NPCInteractable GetNearest()
        {
            var interactables = FindObjectsOfType<NPCInteractable>();
            NPCInteractable nearest = null;
            float best = float.MaxValue;
            foreach (var ic in interactables)
            {
                if (ic == null) continue;
                float d = Vector3.Distance(transform.position, ic.transform.position);
                if (d < best) { best = d; nearest = ic; }
            }
            return nearest;
        }

        private void InstantConfess()
        {
            var nearest = GetNearest();
            if (nearest == null) { Debug.Log("[RomanceDebug] No NPCInteractable found."); return; }
            nearest.State.currentHearts = 6;
            nearest.State.status = RelationshipStatus.Friend;
            var entry = NPCRomanceActions.TryConfess(nearest.Profile, nearest.State);
            if (entry == null) { Debug.Log("[RomanceDebug] Confession rejected."); return; }
            var ui = FindObjectOfType<DialogueUIController>();
            if (ui != null) ui.StartForcedDialogue(nearest.Profile, nearest.State, entry);
            else Debug.Log("[RomanceDebug] No DialogueUIController found.");
        }

        private void ShowRomanceChoices()
        {
            var nearest = GetNearest();
            if (nearest == null) { Debug.Log("[RomanceDebug] No NPCInteractable found."); return; }
            var ui = FindObjectOfType<DialogueUIController>();
            if (ui == null) { Debug.Log("[RomanceDebug] No DialogueUIController found."); return; }

            // Ensure dialogue is open so the choice panel has a context.
            if (ui.CurrentState == DialogueUIController.State.Closed)
            {
                nearest.State.currentHearts = Mathf.Max(nearest.State.currentHearts, 6);
                if (nearest.State.status == RelationshipStatus.Friend)
                    nearest.State.currentHearts = Mathf.Max(nearest.State.currentHearts, nearest.Profile.confessionMinHearts);
                DialogueContext ctx = nearest.GetContext();
                NpcCharacter npcChar = nearest.GetComponent<NpcCharacter>();
                ui.StartDialogue(nearest.Profile, nearest.State, ctx, npcChar);
            }

            (string label, System.Action onPick)[] options = new (string, System.Action)[]
            {
                ("Confess", () =>
                {
                    var entry = NPCRomanceActions.TryConfess(nearest.Profile, nearest.State);
                    if (entry != null) ui.StartForcedDialogue(nearest.Profile, nearest.State, entry);
                    else ui.PlayReaction(false);
                }),
                ("Propose", () =>
                {
                    var entry = NPCRomanceActions.TryPropose(nearest.Profile, nearest.State);
                    if (entry != null) ui.StartForcedDialogue(nearest.Profile, nearest.State, entry);
                    else ui.PlayReaction(false);
                }),
                ("Never mind", () => { })
            };
            ui.ShowChoices(options);
        }
    }
}