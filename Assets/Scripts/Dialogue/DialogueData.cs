using System;
using System.Collections.Generic;
using UnityEngine;

namespace CozyValley.Dialogue
{
    [System.Flags]
    public enum RelationshipFilter
    {
        Friend  = 1 << 0,
        Dating  = 1 << 1,
        Married = 1 << 2,
        Any     = Friend | Dating | Married
    }

    public enum RelationshipStatus { Friend, Dating, Married }

    public enum Expression { Neutral, Happy, Blush, Angry, Sad, Shocked }

    public enum DialogueType
    {
        ContextualOverride, // Evaluated first (location, activity, weather, time)
        FriendshipPool      // Evaluated if no contextual override matches
    }

    [Serializable]
    public struct DialogueLine
    {
        public Expression expression;
        [TextArea(2, 4)] public string text;
    }

    [Serializable]
    public struct DialogueContext
    {
        public string locationId;   // e.g. "shop_counter", "beach", ""
        public string activityId;   // e.g. "working", "eating", ""
        public string weatherId;    // e.g. "sunny", "rain", ""
        public string timeSlotId;   // e.g. "morning", "night", ""
    }

    [Serializable]
    public struct ExpressionSprite
    {
        public Expression expression;
        public Sprite sprite;
    }

}