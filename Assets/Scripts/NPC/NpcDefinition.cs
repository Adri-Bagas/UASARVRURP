using System.Collections.Generic;
using CozyValley.Core;
using UnityEngine;

namespace CozyValley.NPC
{
    public enum NpcPerkType
    {
        SellPriceBonus,
        SeedDiscountAndUnlock,
        DailyTownDividend,
        DailyGiftCarePackage
    }

    [CreateAssetMenu(fileName = "Npc_", menuName = "CozyValley/NPC Definition")]
    public class NpcDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string npcId = "villager";
        public string displayName = "Villager";
        public string roleTitle = "Townsperson";

        [Header("Appearance")]
        public Color primaryOutfitColor = new Color(0.28f, 0.45f, 0.62f, 1f);
        public Color secondaryAccentColor = new Color(0.84f, 0.72f, 0.48f, 1f);
        public Color skinColor = new Color(0.92f, 0.76f, 0.64f, 1f);
        public Color hatColor = new Color(0.45f, 0.30f, 0.18f, 1f);

        [Header("Relationship Perk")]
        public NpcPerkType perkType = NpcPerkType.SellPriceBonus;
        public string perkSummary = "Earn higher sell prices at the market.";

        [Header("Gift Preferences")]
        public List<ItemDefinition> favoriteItems = new List<ItemDefinition>();
        public List<ItemDefinition> likedItems = new List<ItemDefinition>();

        [Header("Dialogue")]
        [TextArea(2, 4)] public string[] dailyDialogues;
        [TextArea(2, 3)] public string favoriteGiftResponse = "Oh! This is my absolute favorite—thank you so much!";
        [TextArea(2, 3)] public string likedGiftResponse = "That's really thoughtful of you! I like this.";
        [TextArea(2, 3)] public string neutralGiftResponse = "Thank you for thinking of me!";
    }
}
