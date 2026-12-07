using System;
using UnityEngine;

namespace CozyValley.Farming
{
    public class WateringCanState : MonoBehaviour
    {
        public static WateringCanState Instance { get; private set; }

        [SerializeField, Min(1)] private int maxWater = 12;

        public int CurrentWater { get; private set; }
        public int MaxWater => maxWater;
        public bool HasWater => CurrentWater > 0;

        public event Action<int, int> OnWaterChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (maxWater < 1) maxWater = 1;
            CurrentWater = maxWater;
        }

        private void Start()
        {
            OnWaterChanged?.Invoke(CurrentWater, maxWater);
        }

        public bool UseWater(int amount = 1)
        {
            int use = Mathf.Max(1, amount);
            if (CurrentWater < use)
                return false;

            CurrentWater -= use;
            OnWaterChanged?.Invoke(CurrentWater, maxWater);
            return true;
        }

        public void RefillFull()
        {
            if (CurrentWater == maxWater)
                return;

            CurrentWater = maxWater;
            OnWaterChanged?.Invoke(CurrentWater, maxWater);
        }
    }
}
