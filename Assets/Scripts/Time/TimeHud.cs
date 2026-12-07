using UnityEngine;

namespace CozyValley.TimeSystem
{
    /// <summary>
    /// Displays the current in-game day, clock, and time phase in the top-right corner,
    /// with optional debug hotkeys for testing time speed, pause, and day skipping.
    /// </summary>
    public class TimeHud : MonoBehaviour
    {
        [SerializeField] private GameTimeManager timeManager;
        [SerializeField] private bool showHud = true;
        [SerializeField] private bool enableDebugHotkeys = true;

        private static readonly float[] SpeedSteps = { 1f, 10f, 60f };
        private int _speedIndex = 0;

        private void Awake()
        {
            if (timeManager == null)
                timeManager = GetComponent<GameTimeManager>();
        }

        private void Update()
        {
            if (!enableDebugHotkeys || timeManager == null) return;

            if (Input.GetKeyDown(KeyCode.T))
            {
                _speedIndex = (_speedIndex + 1) % SpeedSteps.Length;
                timeManager.SetTimeScale(SpeedSteps[_speedIndex]);
            }

            if (Input.GetKeyDown(KeyCode.P))
                timeManager.SetPaused(!timeManager.IsPaused);

            if (Input.GetKeyDown(KeyCode.N))
                timeManager.SkipToNextMorning(6.5f);
        }

        private void OnGUI()
        {
            if (!showHud || timeManager == null) return;

            float x = Screen.width - 250f;
            GUILayout.BeginArea(new Rect(x, 14f, 236f, 88f), GUI.skin.box);
            GUILayout.Label($"<b>Day {timeManager.CurrentDay}</b>   |   {timeManager.GetFormattedTime12h()}");
            string speedLabel = timeManager.IsPaused ? "Paused" : $"{timeManager.TimeScale:0.#}x";
            GUILayout.Label($"Phase: {timeManager.CurrentPhase}   [{speedLabel}]");
            GUILayout.Label(enableDebugHotkeys ? "Speed: T | Pause: P | Next Day: N" : "");
            GUILayout.EndArea();
        }
    }
}
