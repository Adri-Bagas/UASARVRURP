using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CozyValley.Dialogue
{
    public class NPCRuntimeState
    {
        public int currentHearts;
        public RelationshipStatus status = RelationshipStatus.Friend;
        public Queue<string> recentEntryIds = new Queue<string>();
        public int maxRecentMemory = 3;

        public void AddHearts(int amount, NPCProfile npc)
        {
            int cap = (npc != null && npc.isRomanceable && status == RelationshipStatus.Friend)
                ? npc.confessionMinHearts
                : (npc != null ? npc.marriageMinHearts : 10);
            currentHearts = Mathf.Clamp(currentHearts + amount, 0, cap);
        }

        public void RecordUsed(string entryId)
        {
            if (string.IsNullOrEmpty(entryId)) return;
            if (!recentEntryIds.Contains(entryId))
            {
                recentEntryIds.Enqueue(entryId);
                while (recentEntryIds.Count > maxRecentMemory)
                    recentEntryIds.Dequeue();
            }
        }
    }

    public static class DialogueSelector
    {
        public static DialogueEntry Pick(NPCProfile npc, NPCRuntimeState state, DialogueContext ctx)
        {
            if (npc == null || npc.entries == null || state == null) return null;

            // 1. Contextual Overrides (highest priority wins)
            var overrides = npc.entries
                .Where(e => e != null && e.type == DialogueType.ContextualOverride && Matches(e, state, ctx))
                .ToList();

            if (overrides.Count > 0)
            {
                int maxPrio = overrides.Max(e => e.priority);
                var top = overrides.Where(e => e.priority == maxPrio).ToList();
                return PickUnseen(top, state);
            }

            // 2. Friendship Tier Pool
            var pool = npc.entries
                .Where(e => e != null && e.type == DialogueType.FriendshipPool && Matches(e, state, ctx))
                .ToList();

            if (pool.Count > 0)
                return PickUnseen(pool, state);

            return null;
        }

        private static bool Matches(DialogueEntry e, NPCRuntimeState state, DialogueContext ctx)
        {
            RelationshipFilter currentFlag = (RelationshipFilter)(1 << (int)state.status);
            if ((e.allowedStatus & currentFlag) == 0) return false;

            if (state.currentHearts < e.minHearts || state.currentHearts > e.maxHearts) return false;
            if (!string.IsNullOrEmpty(e.requiredLocationId) && e.requiredLocationId != ctx.locationId) return false;
            if (!string.IsNullOrEmpty(e.requiredActivityId) && e.requiredActivityId != ctx.activityId) return false;
            if (!string.IsNullOrEmpty(e.requiredWeatherId) && e.requiredWeatherId != ctx.weatherId) return false;
            if (!string.IsNullOrEmpty(e.requiredTimeSlotId) && e.requiredTimeSlotId != ctx.timeSlotId) return false;
            return true;
        }

        private static DialogueEntry PickUnseen(List<DialogueEntry> candidates, NPCRuntimeState state)
        {
            var unseen = candidates.Where(c => !state.recentEntryIds.Contains(c.entryId)).ToList();
            var source = unseen.Count > 0 ? unseen : candidates; // Reset if all seen
            var chosen = source[Random.Range(0, source.Count)];
            state.RecordUsed(chosen.entryId);
            return chosen;
        }
    }
}