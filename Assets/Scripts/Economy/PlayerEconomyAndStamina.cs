using System;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.Economy
{
    public class PlayerEconomyAndStamina : MonoBehaviour
    {
        public static PlayerEconomyAndStamina Instance { get; private set; }

        [Header("Starting Values")]
        [SerializeField, Min(0)] private int startingGold = 100;
        [SerializeField, Min(1)] private int maxStamina = 100;
        [SerializeField, Min(0)] private int startingStamina = 100;

        public int Gold { get; private set; }
        public int Stamina { get; private set; }
        public int MaxStamina => maxStamina;
        public float StaminaNormalized => maxStamina > 0 ? (float)Stamina / maxStamina : 0f;

        public event Action<int> OnGoldChanged;
        public event Action<int, int> OnStaminaChanged;
        public event Action<string> OnToastMessage;

        private bool _subscribedToTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Gold = Mathf.Max(0, startingGold);
            MaxStaminaGuard();
            Stamina = Mathf.Clamp(startingStamina, 0, maxStamina);
        }

        private void Start()
        {
            if (GameTimeManager.Instance != null)
            {
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;
                _subscribedToTime = true;
            }

            OnGoldChanged?.Invoke(Gold);
            OnStaminaChanged?.Invoke(Stamina, maxStamina);
        }

        private void OnDestroy()
        {
            if (_subscribedToTime && GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }

        private void MaxStaminaGuard()
        {
            if (maxStamina < 1)
                maxStamina = 1;
        }

        private void HandleDayChanged(int day)
        {
            if (day > 1)
                RestoreFullStamina();
        }

        public void AddGold(int amount)
        {
            if (amount <= 0)
                return;

            Gold += amount;
            OnGoldChanged?.Invoke(Gold);
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0 || Gold < amount)
                return false;

            if (amount == 0)
                return true;

            Gold -= amount;
            OnGoldChanged?.Invoke(Gold);
            return true;
        }

        public bool HasStamina(int cost)
        {
            return Stamina >= Mathf.Max(0, cost);
        }

        public bool SpendStamina(int cost)
        {
            int c = Mathf.Max(0, cost);
            if (Stamina < c)
                return false;

            if (c == 0)
                return true;

            Stamina -= c;
            OnStaminaChanged?.Invoke(Stamina, maxStamina);
            return true;
        }

        public void RestoreStamina(int amount)
        {
            if (amount <= 0)
                return;

            int next = Mathf.Min(maxStamina, Stamina + amount);
            if (next == Stamina)
                return;

            Stamina = next;
            OnStaminaChanged?.Invoke(Stamina, maxStamina);
        }

        public void RestoreFullStamina()
        {
            if (Stamina == maxStamina)
                return;

            Stamina = maxStamina;
            OnStaminaChanged?.Invoke(Stamina, maxStamina);
        }

        public void Notify(string message)
        {
            if (!string.IsNullOrEmpty(message))
                OnToastMessage?.Invoke(message);
        }
    }
}
