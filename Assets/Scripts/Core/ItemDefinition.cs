using UnityEngine;

namespace CozyValley.Core
{
    public enum ItemCategory
    {
        Tool,
        Forage,
        Seed,
        Crop,
        Gift,
        Fertilizer
    }

    [CreateAssetMenu(fileName = "NewItem", menuName = "CozyValley/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string itemId = "item_id";
        public string displayName = "New Item";
        public string shortLabel = "Item";
        public ItemCategory category = ItemCategory.Forage;

        [Header("Economy & Stack")]
        [Min(0)] public int baseBuyPrice = 0;
        [Min(0)] public int baseSellPrice = 10;
        [Min(1)] public int maxStack = 99;
        public Color accentColor = Color.white;

        [Header("Consumable")]
        [Min(0)] public int staminaRestore = 0;

        [Header("Farming (For Seeds)")]
        public ItemDefinition harvestItem;
        [Min(1)] public int growthDays = 2;
        public GameObject cropVisualPrefab;

        [Header("First-Person Held Visual")]
        public GameObject heldVisualPrefab;
        public Vector3 heldLocalOffset = Vector3.zero;
        public Vector3 heldLocalEuler = Vector3.zero;
        [Min(0.05f)] public float heldLocalScale = 1.0f;

        [Header("Details")]
        [TextArea] public string description;
    }
}
