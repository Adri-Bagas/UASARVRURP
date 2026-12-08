using System.Collections.Generic;
using UnityEngine;

namespace CozyValley.Dialogue
{
    [CreateAssetMenu(menuName = "Dialogue/NPCProfile")]
    public class NPCProfile : ScriptableObject
    {
        public string npcId;
        public string displayName;
        public ExpressionSprite[] portraits;
        public List<DialogueEntry> entries;

        [Header("Romance")]
        public bool isRomanceable = true;
        public int confessionMinHearts = 6; // Cap hearts here until Dating
        public int marriageMinHearts = 10;
        public DialogueEntry confessionSuccessEntry;
        public DialogueEntry confessionRejectEntry;
        public DialogueEntry proposalSuccessEntry;

        public Sprite GetPortrait(Expression expr)
        {
            if (portraits != null)
            {
                foreach (var p in portraits)
                    if (p.expression == expr) return p.sprite;
            }
            if (portraits != null && portraits.Length > 0) return portraits[0].sprite;
            return null;
        }
    }
}