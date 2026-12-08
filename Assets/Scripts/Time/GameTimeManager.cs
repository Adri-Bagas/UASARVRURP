using System;
using UnityEngine;

namespace CozyValley.TimeSystem
{
    public enum TimePhase
    {
        Dawn,
        Morning,
        Afternoon,
        Dusk,
        Night
    }

    /// <summary>
    /// Tracks in-game day count and 24-hour clock independently of rendering systems.
    /// </summary>
    public class GameTimeManager : MonoBehaviour
    {
        public static GameTimeManager Instance { get; private set; }

        [Header("Clock Settings")]
        [SerializeField] private int startingDay = 1;
        [SerializeField, Range(0f, 23.99f)] private float startingHour = 8.5f;
        [SerializeField, Min(0.1f)] private float realMinutesPerGameDay = 16.0f;
        [SerializeField, Min(0f)] private float timeScale = 1.0f;
        [SerializeField] private bool isPaused = false;

        private float _timeOfDay;
        private int _lastMinute = -1;
        private int _lastHour = -1;
        private TimePhase _lastPhase = TimePhase.Morning;

        public int CurrentDay { get; private set; } = 1;
        public float TimeOfDay => _timeOfDay;
        public float NormalizedTime => _timeOfDay / 24f;
        public int CurrentHour => Mathf.FloorToInt(_timeOfDay) % 24;
        public int CurrentMinute => Mathf.FloorToInt((_timeOfDay - Mathf.Floor(_timeOfDay)) * 60f) % 60;

        /// <summary>
        /// Day of week derived from the in-game day counter (day 1 = Monday).
        /// Modulates schedules so NPCs follow different routines on different days.
        /// </summary>
        public DayOfWeek DayOfWeek => (DayOfWeek)(CurrentDay % 7);
        public bool IsWeekend => DayOfWeek == DayOfWeek.Saturday || DayOfWeek == DayOfWeek.Sunday;
        public bool IsWeekday => !IsWeekend;
        public TimePhase CurrentPhase { get; private set; } = TimePhase.Morning;
        public bool IsPaused => isPaused;
        public float TimeScale => timeScale;

        public event Action<int, int> OnMinuteChanged;
        public event Action<int> OnHourChanged;
        public event Action<int> OnDayChanged;
        public event Action<TimePhase> OnPhaseChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CurrentDay = Mathf.Max(1, startingDay);
            _timeOfDay = Mathf.Repeat(startingHour, 24f);
            CurrentPhase = EvaluatePhase(_timeOfDay);
        }

        private void Start()
        {
            _lastHour = CurrentHour;
            _lastMinute = CurrentMinute;
            _lastPhase = CurrentPhase;
            OnDayChanged?.Invoke(CurrentDay);
            OnHourChanged?.Invoke(CurrentHour);
            OnMinuteChanged?.Invoke(CurrentHour, CurrentMinute);
            OnPhaseChanged?.Invoke(CurrentPhase);
        }

        private void Update()
        {
            if (isPaused || realMinutesPerGameDay <= 0f || timeScale <= 0f)
                return;

            float hoursPerSecond = 24f / (realMinutesPerGameDay * 60f);
            _timeOfDay += UnityEngine.Time.deltaTime * hoursPerSecond * timeScale;

            bool dayRolled = false;
            while (_timeOfDay >= 24f)
            {
                _timeOfDay -= 24f;
                CurrentDay++;
                dayRolled = true;
            }

            if (dayRolled)
                OnDayChanged?.Invoke(CurrentDay);

            CheckAndNotifyChanges();
        }

        public void SetTime(int day, float hour)
        {
            int prevDay = CurrentDay;
            CurrentDay = Mathf.Max(1, day);
            _timeOfDay = Mathf.Repeat(hour, 24f);

            if (CurrentDay != prevDay)
                OnDayChanged?.Invoke(CurrentDay);

            CheckAndNotifyChanges();
        }

        public void SkipToNextMorning(float wakeHour = 6.5f)
        {
            CurrentDay++;
            _timeOfDay = Mathf.Repeat(wakeHour, 24f);
            OnDayChanged?.Invoke(CurrentDay);
            CheckAndNotifyChanges(forceAll: true);
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
        }

        public void SetTimeScale(float scale)
        {
            timeScale = Mathf.Max(0f, scale);
        }

        public string GetFormattedTime12h()
        {
            int h24 = CurrentHour;
            int min = CurrentMinute;
            string suffix = h24 >= 12 ? "PM" : "AM";
            int h12 = h24 % 12;
            if (h12 == 0) h12 = 12;
            return $"{h12:00}:{min:00} {suffix}";
        }

        public string GetFormattedTime24h()
        {
            return $"{CurrentHour:00}:{CurrentMinute:00}";
        }

        private void CheckAndNotifyChanges(bool forceAll = false)
        {
            int h = CurrentHour;
            int m = CurrentMinute;
            TimePhase phase = EvaluatePhase(_timeOfDay);
            CurrentPhase = phase;

            if (forceAll || h != _lastHour)
            {
                _lastHour = h;
                OnHourChanged?.Invoke(h);
            }

            if (forceAll || m != _lastMinute || h != _lastHour)
            {
                _lastMinute = m;
                OnMinuteChanged?.Invoke(h, m);
            }

            if (forceAll || phase != _lastPhase)
            {
                _lastPhase = phase;
                OnPhaseChanged?.Invoke(phase);
            }
        }

        public static TimePhase EvaluatePhase(float hour)
        {
            if (hour >= 5.0f && hour < 7.0f) return TimePhase.Dawn;
            if (hour >= 7.0f && hour < 12.0f) return TimePhase.Morning;
            if (hour >= 12.0f && hour < 17.5f) return TimePhase.Afternoon;
            if (hour >= 17.5f && hour < 19.5f) return TimePhase.Dusk;
            return TimePhase.Night;
        }
    }
}
