using UnityEngine;

namespace CozyValley.Dialogue
{
    public static class NPCRomanceActions
    {
        public static DialogueEntry TryConfess(NPCProfile npc, NPCRuntimeState state)
        {
            if (npc == null || state == null)
                return null;
            if (!npc.isRomanceable || state.status != RelationshipStatus.Friend)
                return npc != null ? npc.confessionRejectEntry : null;

            if (state.currentHearts >= npc.confessionMinHearts)
            {
                state.status = RelationshipStatus.Dating;
                return npc.confessionSuccessEntry;
            }
            return npc.confessionRejectEntry;
        }

        public static DialogueEntry TryPropose(NPCProfile npc, NPCRuntimeState state)
        {
            if (npc == null || state == null)
                return null;
            if (!npc.isRomanceable || state.status != RelationshipStatus.Dating)
                return null;

            if (state.currentHearts >= npc.marriageMinHearts)
            {
                state.status = RelationshipStatus.Married;
                return npc.proposalSuccessEntry;
            }
            return null;
        }
    }
}