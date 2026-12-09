using CozyValley.TimeSystem;
using CozyValley.UI;
using UnityEngine;

namespace CozyValley.Audio
{
    public enum MusicZone
    {
        Title,
        Town,
        Forest,
        Outskirts
    }

    /// <summary>
    /// Plays and crossfades background music tracks based on Title Screen state,
    /// player world XZ zone (Town, Forest, Outskirts), and GameTimeManager Day/Night phase.
    /// </summary>
    public class MusicManager : MonoBehaviour
    {
        public static MusicManager Instance { get; private set; }

        [Header("Music Tracks")]
        [SerializeField] private AudioClip titleScreenTheme;
        [SerializeField] private AudioClip townDay;
        [SerializeField] private AudioClip townNight;
        [SerializeField] private AudioClip forestDay;
        [SerializeField] private AudioClip forestNight;
        [SerializeField] private AudioClip outskirtsDay;
        [SerializeField] private AudioClip outskirtsNight;

        [Header("Playback")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.45f;
        [SerializeField, Min(0.1f)] private float crossfadeSeconds = 1.8f;
        [SerializeField, Min(0.05f)] private float zoneCheckInterval = 0.25f;

        [Header("Zone Bounds (World XZ)")]
        [Tooltip("Town area XZ rectangle (Plaza & Town Gates).")]
        [SerializeField] private Rect townBounds = new Rect(205f, 95f, 160f, 150f);

        [Tooltip("Northern Forest area XZ rectangle (ExpandedForest & bridges).")]
        [SerializeField] private Rect forestBounds = new Rect(-80f, 255f, 600f, 300f);

        [Header("References (Auto-resolved if null)")]
        [SerializeField] private Transform playerTransform;

        private AudioSource _sourceA;
        private AudioSource _sourceB;
        private AudioSource _activeSource;
        private AudioSource _fadingSource;
        private float _fadeProgress = 1f;
        private float _nextEvaluateTime;

        public MusicZone CurrentZone { get; private set; } = MusicZone.Title;
        public bool IsNightTime { get; private set; }
        public AudioClip CurrentClip { get; private set; }
        public string CurrentTrackName => CurrentClip != null ? CurrentClip.name : "None";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sourceA = CreateMusicSource("MusicSource_A");
            _sourceB = CreateMusicSource("MusicSource_B");
            _activeSource = _sourceA;
            _fadingSource = _sourceB;
        }

        private AudioSource CreateMusicSource(string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private void Start()
        {
            ResolvePlayer();
            EvaluateAndSwitchTrack(immediate: true);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextEvaluateTime)
            {
                _nextEvaluateTime = Time.unscaledTime + zoneCheckInterval;
                EvaluateAndSwitchTrack(immediate: false);
            }

            UpdateCrossfade();
        }

        public void EvaluateAndSwitchTrack(bool immediate = false)
        {
            MusicZone zone = ResolveZone();
            bool night = ResolveIsNight();
            AudioClip target = SelectClip(zone, night);

            CurrentZone = zone;
            IsNightTime = night;

            if (target == CurrentClip && _activeSource != null && _activeSource.isPlaying)
                return;

            SwitchToClip(target, immediate);
        }

        private MusicZone ResolveZone()
        {
            if (TitleScreenController.Instance != null && TitleScreenController.Instance.IsOnTitleScreen)
                return MusicZone.Title;

            ResolvePlayer();
            if (playerTransform == null)
                return MusicZone.Outskirts;

            Vector2 xz = new Vector2(playerTransform.position.x, playerTransform.position.z);
            if (forestBounds.Contains(xz))
                return MusicZone.Forest;
            if (townBounds.Contains(xz))
                return MusicZone.Town;

            return MusicZone.Outskirts;
        }

        private static bool ResolveIsNight()
        {
            if (GameTimeManager.Instance == null)
                return false;

            return GameTimeManager.Instance.CurrentPhase == TimePhase.Night;
        }

        private AudioClip SelectClip(MusicZone zone, bool night)
        {
            switch (zone)
            {
                case MusicZone.Title:
                    return titleScreenTheme;
                case MusicZone.Town:
                    return night ? (townNight != null ? townNight : townDay) : townDay;
                case MusicZone.Forest:
                    return night ? (forestNight != null ? forestNight : forestDay) : forestDay;
                case MusicZone.Outskirts:
                default:
                    return night ? (outskirtsNight != null ? outskirtsNight : outskirtsDay) : outskirtsDay;
            }
        }

        private void SwitchToClip(AudioClip clip, bool immediate)
        {
            CurrentClip = clip;
            if (clip == null)
            {
                if (_activeSource != null) _activeSource.Stop();
                if (_fadingSource != null) _fadingSource.Stop();
                _fadeProgress = 1f;
                return;
            }

            if (immediate)
            {
                if (_fadingSource != null)
                {
                    _fadingSource.Stop();
                    _fadingSource.volume = 0f;
                }
                _activeSource.clip = clip;
                _activeSource.volume = masterVolume;
                _activeSource.Play();
                _fadeProgress = 1f;
                return;
            }

            // Swap active and fading sources for smooth crossfade
            AudioSource prevActive = _activeSource;
            _activeSource = _fadingSource;
            _fadingSource = prevActive;

            _activeSource.clip = clip;
            _activeSource.volume = 0f;
            _activeSource.Play();
            _fadeProgress = 0f;
        }

        private void UpdateCrossfade()
        {
            if (_activeSource == null) return;

            if (_fadeProgress < 1f)
            {
                _fadeProgress = Mathf.Min(1f, _fadeProgress + Time.unscaledDeltaTime / Mathf.Max(0.05f, crossfadeSeconds));
                _activeSource.volume = Mathf.Lerp(0f, masterVolume, _fadeProgress);

                if (_fadingSource != null && _fadingSource.isPlaying)
                {
                    _fadingSource.volume = Mathf.Lerp(masterVolume, 0f, _fadeProgress);
                    if (_fadeProgress >= 1f)
                    {
                        _fadingSource.Stop();
                        _fadingSource.clip = null;
                    }
                }
            }
            else
            {
                _activeSource.volume = masterVolume;
            }
        }

        private void ResolvePlayer()
        {
            if (playerTransform != null) return;
            var go = GameObject.FindWithTag("Player");
            if (go != null)
                playerTransform = go.transform;
        }

        private void OnDrawGizmosSelected()
        {
            DrawZoneGizmo(townBounds, new Color(1f, 0.85f, 0.2f, 0.85f));
            DrawZoneGizmo(forestBounds, new Color(0.2f, 0.85f, 0.35f, 0.85f));
        }

        private static void DrawZoneGizmo(Rect r, Color color)
        {
            Gizmos.color = color;
            Vector3 center = new Vector3(r.center.x, 30f, r.center.y);
            Vector3 size = new Vector3(r.width, 40f, r.height);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
