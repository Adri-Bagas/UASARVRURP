using System;
using UnityEngine;

namespace CozyValley.Dialogue
{
    [CreateAssetMenu(menuName = "Dialogue/DialogueEntry")]
    public class DialogueEntry : ScriptableObject
    {
        public string entryId; // Unique ID for anti-repeat tracking
        public DialogueType type;
        public int priority = 0; // Tie-breaker inside ContextualOverride (higher wins)

        [Header("Friendship Range (0-10)")]
        public int minHearts = 0;
        public int maxHearts = 10;

        [Header("Contextual Filters (Empty = Any)")]
        public string requiredLocationId;
        public string requiredActivityId;
        public string requiredWeatherId;
        public string requiredTimeSlotId;

        [Header("Relationship Filter")]
        public RelationshipFilter allowedStatus = RelationshipFilter.Any;

        [Header("Content")]
        public DialogueLine[] pages;
    }
}