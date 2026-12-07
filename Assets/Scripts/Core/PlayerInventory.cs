using System;
using System.Collections.Generic;
using CozyValley.Player;
using UnityEngine;

namespace CozyValley.Core
{
    public class PlayerInventory : MonoBehaviour
    {
        public static PlayerInventory Instance { get; private set; }

        [Serializable]
        public class InventorySlot
        {
            public ItemDefinition item;
            public int count;

            public bool IsEmpty => item == null || count <= 0;
        }

        [Serializable]
        public struct StarterItemEntry
        {
            public ItemDefinition item;
            public int count;
        }

        public const int HotbarSlotCount = 9;
        public const int BagSlotCount = 18;
        public const int TotalSlotCount = HotbarSlotCount + BagSlotCount;
        public const int SlotCount = HotbarSlotCount; // Hotbar compatibility

        [SerializeField] private InventorySlot[] slots = new InventorySlot[TotalSlotCount];
        [SerializeField] private List<StarterItemEntry> starterItems = new List<StarterItemEntry>();
        [SerializeField] private FirstPersonController playerController;

        public int SelectedSlotIndex { get; private set; }
        public InventorySlot SelectedSlot => GetSlot(SelectedSlotIndex);
        public ItemDefinition SelectedItem => SelectedSlot != null && !SelectedSlot.IsEmpty ? SelectedSlot.item : null;

        public int UsedSlotCount
        {
            get
            {
                if (slots == null) return 0;
                int used = 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != null && !slots[i].IsEmpty)
                        used++;
                }
                return used;
            }
        }

        public event Action OnInventoryChanged;
        public event Action<int> OnSelectionChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (playerController == null)
                playerController = GetComponent<FirstPersonController>();

            EnsureSlotsInitialized();

            bool allEmpty = true;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    allEmpty = false;
                    break;
                }
            }

            if (allEmpty && starterItems != null)
            {
                for (int i = 0; i < starterItems.Count; i++)
                {
                    StarterItemEntry entry = starterItems[i];
                    if (entry.item != null && entry.count > 0)
                        AddItem(entry.item, entry.count);
                }
            }
        }

        private void Update()
        {
            if (playerController != null && playerController.IsControlsLocked)
                return;

            for (int i = 0; i < HotbarSlotCount; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectSlot(i);
                    return;
                }
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.01f)
            {
                int dir = scroll > 0f ? -1 : 1;
                int next = (SelectedSlotIndex + dir + HotbarSlotCount) % HotbarSlotCount;
                SelectSlot(next);
            }
        }

        private void EnsureSlotsInitialized()
        {
            if (slots == null || slots.Length != TotalSlotCount)
            {
                InventorySlot[] resized = new InventorySlot[TotalSlotCount];
                if (slots != null)
                {
                    int copyLen = Mathf.Min(slots.Length, TotalSlotCount);
                    for (int i = 0; i < copyLen; i++)
                        resized[i] = slots[i];
                }
                slots = resized;
            }

            for (int i = 0; i < TotalSlotCount; i++)
            {
                if (slots[i] == null)
                    slots[i] = new InventorySlot();
            }
        }

        public InventorySlot GetSlot(int index)
        {
            if (slots == null || index < 0 || index >= slots.Length)
                return null;
            return slots[index];
        }

        public void SelectSlot(int index)
        {
            int clamped = Mathf.Clamp(index, 0, HotbarSlotCount - 1);
            if (clamped == SelectedSlotIndex)
                return;

            SelectedSlotIndex = clamped;
            OnSelectionChanged?.Invoke(SelectedSlotIndex);
        }

        public bool AddItem(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0)
                return false;

            EnsureSlotsInitialized();

            // Check total capacity across Hotbar + Bag first so AddItem is atomic.
            int remainingCapacity = 0;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.IsEmpty)
                    remainingCapacity += item.maxStack;
                else if (slot.item == item && slot.count < item.maxStack)
                    remainingCapacity += (item.maxStack - slot.count);
            }

            if (remainingCapacity < amount)
                return false;

            int remaining = amount;

            // Stack into existing matching slots first.
            for (int i = 0; i < TotalSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (!slot.IsEmpty && slot.item == item && slot.count < item.maxStack)
                {
                    int space = item.maxStack - slot.count;
                    int add = Mathf.Min(space, remaining);
                    slot.count += add;
                    remaining -= add;
                }
            }

            // Fill empty slots (Hotbar 0..8 first, then Backpack 9..26).
            for (int i = 0; i < TotalSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (slot.IsEmpty)
                {
                    int add = Mathf.Min(item.maxStack, remaining);
                    slot.item = item;
                    slot.count = add;
                    remaining -= add;
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool RemoveItem(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0 || !HasItem(item, amount))
                return false;

            int remaining = amount;
            for (int i = 0; i < TotalSlotCount && remaining > 0; i++)
            {
                InventorySlot slot = slots[i];
                if (!slot.IsEmpty && slot.item == item)
                {
                    int take = Mathf.Min(slot.count, remaining);
                    slot.count -= take;
                    remaining -= take;
                    if (slot.count <= 0)
                    {
                        slot.item = null;
                        slot.count = 0;
                    }
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool RemoveFromSelectedSlot(int amount = 1)
        {
            return RemoveAtSlot(SelectedSlotIndex, amount, false);
        }

        public bool RemoveAtSlot(int index, int amount = 1, bool protectTools = true)
        {
            if (amount <= 0)
                return false;

            InventorySlot slot = GetSlot(index);
            if (slot == null || slot.IsEmpty || slot.count < amount)
                return false;

            if (protectTools && slot.item != null && slot.item.category == ItemCategory.Tool)
                return false;

            slot.count -= amount;
            if (slot.count <= 0)
            {
                slot.item = null;
                slot.count = 0;
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool SwapOrMergeSlots(int indexA, int indexB)
        {
            EnsureSlotsInitialized();
            if (indexA == indexB)
                return false;

            InventorySlot a = GetSlot(indexA);
            InventorySlot b = GetSlot(indexB);
            if (a == null || b == null)
                return false;

            if (a.IsEmpty && b.IsEmpty)
                return false;

            // Merge same-item stacks if target has space
            if (!a.IsEmpty && !b.IsEmpty && a.item == b.item && b.count < b.item.maxStack)
            {
                int move = Mathf.Min(a.count, b.item.maxStack - b.count);
                b.count += move;
                a.count -= move;
                if (a.count <= 0)
                {
                    a.item = null;
                    a.count = 0;
                }
            }
            else
            {
                ItemDefinition tmpItem = a.item;
                int tmpCount = a.count;
                a.item = b.item;
                a.count = b.count;
                b.item = tmpItem;
                b.count = tmpCount;
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool QuickMoveSlot(int index)
        {
            EnsureSlotsInitialized();
            InventorySlot source = GetSlot(index);
            if (source == null || source.IsEmpty)
                return false;

            int rangeStart = index < HotbarSlotCount ? HotbarSlotCount : 0;
            int rangeEnd = index < HotbarSlotCount ? TotalSlotCount : HotbarSlotCount;

            // First try merging into existing matching stacks in destination range
            for (int i = rangeStart; i < rangeEnd && !source.IsEmpty; i++)
            {
                InventorySlot dst = slots[i];
                if (!dst.IsEmpty && dst.item == source.item && dst.count < dst.item.maxStack)
                {
                    int move = Mathf.Min(source.count, dst.item.maxStack - dst.count);
                    dst.count += move;
                    source.count -= move;
                    if (source.count <= 0)
                    {
                        source.item = null;
                        source.count = 0;
                    }
                }
            }

            if (source.IsEmpty)
            {
                OnInventoryChanged?.Invoke();
                return true;
            }

            // Next move remainder into first empty slot in destination range
            for (int i = rangeStart; i < rangeEnd; i++)
            {
                InventorySlot dst = slots[i];
                if (dst.IsEmpty)
                {
                    dst.item = source.item;
                    dst.count = source.count;
                    source.item = null;
                    source.count = 0;
                    OnInventoryChanged?.Invoke();
                    return true;
                }
            }

            return false;
        }

        public void SortBag()
        {
            EnsureSlotsInitialized();

            // Consolidate stacks within Backpack slots (HotbarSlotCount..TotalSlotCount-1)
            List<(ItemDefinition item, int count)> bagItems = new List<(ItemDefinition, int)>();
            for (int i = HotbarSlotCount; i < TotalSlotCount; i++)
            {
                InventorySlot s = slots[i];
                if (s == null || s.IsEmpty) continue;

                int rem = s.count;
                for (int j = 0; j < bagItems.Count && rem > 0; j++)
                {
                    if (bagItems[j].item == s.item && bagItems[j].count < s.item.maxStack)
                    {
                        int add = Mathf.Min(rem, s.item.maxStack - bagItems[j].count);
                        bagItems[j] = (s.item, bagItems[j].count + add);
                        rem -= add;
                    }
                }

                while (rem > 0)
                {
                    int chunk = Mathf.Min(rem, s.item.maxStack);
                    bagItems.Add((s.item, chunk));
                    rem -= chunk;
                }
            }

            bagItems.Sort((x, y) =>
            {
                int catCmp = x.item.category.CompareTo(y.item.category);
                if (catCmp != 0) return catCmp;
                return string.Compare(x.item.displayName, y.item.displayName, StringComparison.Ordinal);
            });

            for (int i = 0; i < BagSlotCount; i++)
            {
                InventorySlot dst = slots[HotbarSlotCount + i];
                if (i < bagItems.Count)
                {
                    dst.item = bagItems[i].item;
                    dst.count = bagItems[i].count;
                }
                else
                {
                    dst.item = null;
                    dst.count = 0;
                }
            }

            OnInventoryChanged?.Invoke();
        }

        public int GetItemCount(ItemDefinition item)
        {
            if (item == null || slots == null)
                return 0;

            int total = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && !slots[i].IsEmpty && slots[i].item == item)
                    total += slots[i].count;
            }
            return total;
        }

        public bool HasItem(ItemDefinition item, int amount = 1)
        {
            return GetItemCount(item) >= amount;
        }
    }
}
