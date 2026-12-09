using System.Collections;
using CozyValley.Player;
using CozyValley.TimeSystem;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.UI
{
    /// <summary>
    /// Drives the Title Screen scenic camera tour around Cozy Valley and transitions
    /// cleanly into first-person gameplay when Play is pressed.
    /// </summary>
    public class TitleScreenController : MonoBehaviour
    {
        private struct TourWaypoint
        {
            public Vector3 posOffset;
            public Vector3 lookTarget;
        }

        private static readonly TourWaypoint[] TourPath =
        {
            new TourWaypoint { posOffset = new Vector3(108f, 20f, 198f), lookTarget = new Vector3(155f, 28f, 224f) },
            new TourWaypoint { posOffset = new Vector3(165f, 19f, 114f), lookTarget = new Vector3(198f, 24f, 155f) },
            new TourWaypoint { posOffset = new Vector3(256f, 22f, 128f), lookTarget = new Vector3(218f, 25f, 165f) },
            new TourWaypoint { posOffset = new Vector3(314f, 26f, 248f), lookTarget = new Vector3(220f, 28f, 225f) },
            new TourWaypoint { posOffset = new Vector3(244f, 22f, 344f), lookTarget = new Vector3(186f, 28f, 275f) },
            new TourWaypoint { posOffset = new Vector3(144f, 21f, 304f), lookTarget = new Vector3(156f, 28f, 225f) }
        };

        [Header("UI References")]
        [SerializeField] private CanvasGroup titleCanvasGroup;
        [SerializeField] private Button playButton;
        [SerializeField] private Button controlsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private GameObject controlsCard;

        [Header("Scene References")]
        [SerializeField] private GameObject gameHudCanvas;
        [SerializeField] private FirstPersonController playerController;
        [SerializeField] private FirstPersonHeldItem heldItem;

        [Header("Tour Settings")]
        [SerializeField, Min(0.001f)] private float tourSpeed = 0.008f;
        [SerializeField, Min(0.1f)] private float fadeOutSeconds = 0.35f;

        private Camera _mainCam;
        private Transform _camOrigParent;
        private Vector3 _camOrigLocalPos;
        private Quaternion _camOrigLocalRot;
        private bool _onTitleScreen = true;
        private bool _startingGame;
        private float _tourT;
        private bool _timeWasPaused;

        public static TitleScreenController Instance { get; private set; }
        public bool IsOnTitleScreen => _onTitleScreen && gameObject.activeInHierarchy;

        private void Awake()
        {
            Instance = this;
            if (playButton != null) playButton.onClick.AddListener(HandlePlayClicked);
            if (controlsButton != null) controlsButton.onClick.AddListener(HandleControlsClicked);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);
            if (controlsCard != null) controlsCard.SetActive(false);
        }

        private void Start()
        {
            if (playerController == null)
                playerController = FindObjectOfType<FirstPersonController>();
            if (heldItem == null)
                heldItem = FindObjectOfType<FirstPersonHeldItem>();
            if (gameHudCanvas == null)
                gameHudCanvas = GameObject.Find("GameHudCanvas");

            _mainCam = Camera.main;
            if (_mainCam != null)
            {
                _camOrigParent = _mainCam.transform.parent;
                _camOrigLocalPos = _mainCam.transform.localPosition;
                _camOrigLocalRot = _mainCam.transform.localRotation;
            }

            EnterTitleState();
        }

        private void Update()
        {
            if (!_onTitleScreen || _mainCam == null)
                return;

            _tourT = (_tourT + Time.unscaledDeltaTime * tourSpeed) % 1f;
            EvaluateTourPose(_tourT, out Vector3 camPos, out Vector3 lookAt);

            _mainCam.transform.position = camPos;
            Vector3 dir = lookAt - camPos;
            if (dir.sqrMagnitude > 0.01f)
                _mainCam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private void EnterTitleState()
        {
            _onTitleScreen = true;

            if (titleCanvasGroup != null)
            {
                titleCanvasGroup.alpha = 1f;
                titleCanvasGroup.interactable = true;
                titleCanvasGroup.blocksRaycasts = true;
            }

            if (gameHudCanvas != null)
                gameHudCanvas.SetActive(false);

            if (playerController != null)
                playerController.SetControlsLocked(true);

            SetHeldItemVisible(false);

            if (GameTimeManager.Instance != null)
            {
                _timeWasPaused = GameTimeManager.Instance.IsPaused;
                GameTimeManager.Instance.SetPaused(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void HandlePlayClicked()
        {
            if (_startingGame || !_onTitleScreen) return;
            _startingGame = true;
            StartCoroutine(TransitionToGameplayRoutine());
        }

        private void HandleControlsClicked()
        {
            if (controlsCard != null)
                controlsCard.SetActive(!controlsCard.activeSelf);
        }

        private void HandleQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator TransitionToGameplayRoutine()
        {
            if (titleCanvasGroup != null)
            {
                titleCanvasGroup.interactable = false;
                float elapsed = 0f;
                while (elapsed < fadeOutSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    titleCanvasGroup.alpha = Mathf.Clamp01(1f - elapsed / fadeOutSeconds);
                    yield return null;
                }
                titleCanvasGroup.alpha = 0f;
                titleCanvasGroup.blocksRaycasts = false;
            }

            _onTitleScreen = false;

            if (_mainCam != null)
            {
                _mainCam.transform.SetParent(_camOrigParent, false);
                _mainCam.transform.localPosition = _camOrigLocalPos;
                _mainCam.transform.localRotation = _camOrigLocalRot;
            }

            SetHeldItemVisible(true);

            if (gameHudCanvas != null)
                gameHudCanvas.SetActive(true);

            if (GameTimeManager.Instance != null)
                GameTimeManager.Instance.SetPaused(_timeWasPaused);

            if (playerController != null)
                playerController.SetControlsLocked(false);

            gameObject.SetActive(false);
        }

        private void SetHeldItemVisible(bool visible)
        {
            if (heldItem == null) return;
            heldItem.enabled = visible;
            foreach (Renderer r in heldItem.GetComponentsInChildren<Renderer>(true))
                r.enabled = visible;
        }

        private static void EvaluateTourPose(float normalizedT, out Vector3 position, out Vector3 lookTarget)
        {
            int count = TourPath.Length;
            float scaled = normalizedT * count;
            int i1 = Mathf.FloorToInt(scaled) % count;
            float u = scaled - Mathf.Floor(scaled);

            int i0 = (i1 - 1 + count) % count;
            int i2 = (i1 + 1) % count;
            int i3 = (i1 + 2) % count;

            Vector3 p0 = SampleWayPos(TourPath[i0].posOffset);
            Vector3 p1 = SampleWayPos(TourPath[i1].posOffset);
            Vector3 p2 = SampleWayPos(TourPath[i2].posOffset);
            Vector3 p3 = SampleWayPos(TourPath[i3].posOffset);

            position = CatmullRom(p0, p1, p2, p3, u);

            Terrain t = Terrain.activeTerrain;
            if (t != null)
            {
                float groundY = t.SampleHeight(position) + t.transform.position.y;
                position.y = Mathf.Max(position.y, groundY + 9f);
            }

            lookTarget = CatmullRom(
                TourPath[i0].lookTarget,
                TourPath[i1].lookTarget,
                TourPath[i2].lookTarget,
                TourPath[i3].lookTarget,
                u
            );
        }

        private static Vector3 SampleWayPos(Vector3 offset)
        {
            Terrain t = Terrain.activeTerrain;
            float groundY = t != null ? t.SampleHeight(offset) + t.transform.position.y : 25f;
            return new Vector3(offset.x, groundY + offset.y, offset.z);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }
    }
}
