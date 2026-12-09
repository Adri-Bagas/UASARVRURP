using System;
using System.Collections.Generic;
using CozyValley.Dialogue;
using CozyValley.Economy;
using CozyValley.Player;
using UnityEngine;

namespace CozyValley.Companion
{
    /// <summary>
    /// Manages scenic valley dates with Momoka: spot selection menu, optional
    /// walk-together vs fast-stroll arrival, top-center distance tracker, and date scene rewards.
    /// </summary>
    [RequireComponent(typeof(CompanionController))]
    [RequireComponent(typeof(CompanionDialogueInteractable))]
    public class CompanionDateManager : MonoBehaviour
    {
        [Serializable]
        public struct DateSpot
        {
            public string id;
            public string displayName;
            public Vector2 xzPosition;
            public float arrivalYaw;
            public DialogueLine[] dateLines;
        }

        [Header("Date Rewards")]
        [SerializeField, Min(1)] private int dateHeartBonus = 2;
        [SerializeField, Min(0)] private int dateStaminaBoost = 25;

        [Header("Valley Date Spots")]
        [SerializeField] private List<DateSpot> dateSpots = new List<DateSpot>();

        private CompanionController _controller;
        private CompanionDialogueInteractable _interactable;
        private DialogueUIController _dialogueUI;
        private Transform _playerTransform;
        private FirstPersonController _playerController;

        private DateSpot _activeSpot;
        private Vector3 _activeSpotWorldPos;
        private bool _hasActiveSpot;
        private GUIStyle _bannerBgStyle;
        private GUIStyle _bannerTextStyle;
        private Texture2D _bannerBgTex;
        private DialogueEntry _runtimeDateEntry;

        private void Awake()
        {
            _controller = GetComponent<CompanionController>();
            _interactable = GetComponent<CompanionDialogueInteractable>();

            if (dateSpots == null || dateSpots.Count == 0)
                PopulateDefaultSpots();
        }

        private void Start()
        {
            _dialogueUI = DialogueUIController.Instance != null
                ? DialogueUIController.Instance
                : FindObjectOfType<DialogueUIController>();

            _playerController = FindObjectOfType<FirstPersonController>();
            if (_playerController != null)
                _playerTransform = _playerController.transform;

            _interactable.OpenDateMenuAction = OpenDateSpotSelection;
            _controller.OnArrivedAtDateSpot += HandleArrivedAtDateSpot;
            _controller.OnModeChanged += HandleModeChanged;
        }

        private void OnDestroy()
        {
            if (_controller != null)
            {
                _controller.OnArrivedAtDateSpot -= HandleArrivedAtDateSpot;
                _controller.OnModeChanged -= HandleModeChanged;
            }
            if (_bannerBgTex != null)
            {
                Destroy(_bannerBgTex);
                _bannerBgTex = null;
            }
            if (_runtimeDateEntry != null)
            {
                Destroy(_runtimeDateEntry);
                _runtimeDateEntry = null;
            }
        }

        private void HandleModeChanged(CompanionMode mode)
        {
            if (mode != CompanionMode.OnDate)
                _hasActiveSpot = false;
        }

        private void PopulateDefaultSpots()
        {
            dateSpots = new List<DateSpot>
            {
                new DateSpot
                {
                    id = "lake_shore",
                    displayName = "Lake Shore",
                    xzPosition = new Vector2(174f, 128f),
                    arrivalYaw = -115f,
                    dateLines = new[]
                    {
                        new DialogueLine { expression = Expression.Happy, text = "Look how calm the water is here at Lake Shore... You can practically see the whole sky reflected in it." },
                        new DialogueLine { expression = Expression.Blush, text = "Taking a breather by the water with you is my favorite way to spend the afternoon. (+2 ♥)" }
                    }
                },
                new DateSpot
                {
                    id = "town_plaza",
                    displayName = "Cozy Town Plaza",
                    xzPosition = new Vector2(218f, 158f),
                    arrivalYaw = 90f,
                    dateLines = new[]
                    {
                        new DialogueLine { expression = Expression.Happy, text = "I love strolling through Cozy Town Plaza together! Everyone's shops look so lively today." },
                        new DialogueLine { expression = Expression.Blush, text = "Even on busy market days, walking hand-in-hand with you makes everything feel effortless. (+2 ♥)" }
                    }
                },
                new DateSpot
                {
                    id = "forest_footbridge",
                    displayName = "Forest Footbridge",
                    xzPosition = new Vector2(228f, 322f),
                    arrivalYaw = -110f,
                    dateLines = new[]
                    {
                        new DialogueLine { expression = Expression.Happy, text = "Listen to the breeze through the trees near the footbridge—it feels like our own secret corner of the valley." },
                        new DialogueLine { expression = Expression.Blush, text = "Let's remember to come back whenever farming gets hectic! (+2 ♥)" }
                    }
                },
                new DateSpot
                {
                    id = "highland_lookout",
                    displayName = "Highland Lookout",
                    xzPosition = new Vector2(314f, 298f),
                    arrivalYaw = -135f,
                    dateLines = new[]
                    {
                        new DialogueLine { expression = Expression.Shocked, text = "Whoa—from up here at Highland Lookout, you can see our farmhouse, the plaza, and all the way to the lake!" },
                        new DialogueLine { expression = Expression.Blush, text = "No matter how big this valley is, coming home to you is still the best view of all. (+2 ♥)" }
                    }
                }
            };
        }

        public void OpenDateSpotSelection()
        {
            if (_dialogueUI == null) return;

            var options = new List<(string label, Action onPick)>();
            for (int i = 0; i < dateSpots.Count; i++)
            {
                DateSpot spot = dateSpots[i];
                options.Add((spot.displayName, () => PromptWalkOrFastDate(spot)));
            }
            options.Add(("Back", _interactable.ShowMainHubChoices));

            _dialogueUI.ShowLines(new[]
            {
                new DialogueLine
                {
                    expression = Expression.Blush,
                    text = "A date?! Yes!! Where in Cozy Valley would you like to go together?"
                }
            }, () => _dialogueUI.ShowChoices(options.ToArray()));
        }

        private void PromptWalkOrFastDate(DateSpot spot)
        {
            var options = new (string label, Action onPick)[]
            {
                ("Let's walk there together!", () => StartWalkDate(spot)),
                ("Head straight there now", () => StartQuickArrivalDate(spot)),
                ("Pick another spot", OpenDateSpotSelection)
            };

            _dialogueUI.ShowLines(new[]
            {
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = $"{spot.displayName} sounds wonderful! Should we stroll there side by side, or head straight over?"
                }
            }, () => _dialogueUI.ShowChoices(options));
        }

        private void StartWalkDate(DateSpot spot)
        {
            _activeSpot = spot;
            _activeSpotWorldPos = SampleSpotWorldPos(spot.xzPosition);
            _hasActiveSpot = true;

            _controller.BeginDateWalk(_activeSpotWorldPos, spot.displayName);
            _interactable.SyncStatusNameplate();
            _interactable.ShowReplyAndClose($"Awesome! Let's head to {spot.displayName} together—I'll stay right with you!");
            PlayerEconomyAndStamina.Instance?.Notify($"Date started: Walk with Momoka to {spot.displayName}!");
        }

        private void StartQuickArrivalDate(DateSpot spot)
        {
            _activeSpot = spot;
            _activeSpotWorldPos = SampleSpotWorldPos(spot.xzPosition);
            _hasActiveSpot = true;

            TeleportBothToDateSpot(spot);
            _dialogueUI.CloseActiveDialogue();
            TriggerDateCelebration(spot);
        }

        private void HandleArrivedAtDateSpot(string spotName)
        {
            if (!_hasActiveSpot) return;
            TriggerDateCelebration(_activeSpot);
        }

        private void TriggerDateCelebration(DateSpot spot)
        {
            _hasActiveSpot = false;
            _controller.StartFollowing();
            _interactable.GrantDateReward(spot.displayName, dateHeartBonus, dateStaminaBoost);

            PlayerEconomyAndStamina.Instance?.Notify($"Date at {spot.displayName} complete! +{dateHeartBonus} ♥ & +{dateStaminaBoost} Energy");

            if (_dialogueUI == null || _interactable.Profile == null)
                return;

            PlayDateLines(spot);
        }

        private void PlayDateLines(DateSpot spot)
        {
            _controller.SetInDialogue(true);
            if (_runtimeDateEntry != null)
                Destroy(_runtimeDateEntry);
            _runtimeDateEntry = ScriptableObject.CreateInstance<DialogueEntry>();
            _runtimeDateEntry.entryId = $"date_{spot.id}";
            _runtimeDateEntry.pages = spot.dateLines;

            if (_dialogueUI.StartForcedDialogue(_interactable.Profile, _interactable.State, _runtimeDateEntry))
            {
                _dialogueUI.PlayReaction(true);
                _dialogueUI.SetOnEntryFinished(() =>
                {
                    _dialogueUI.CloseActiveDialogue();
                });
            }
            else
            {
                _controller.SetInDialogue(false);
            }
        }

        private void TeleportBothToDateSpot(DateSpot spot)
        {
            Vector3 center = SampleSpotWorldPos(spot.xzPosition);
            if (_playerTransform != null)
            {
                CharacterController playerCc = _playerTransform.GetComponent<CharacterController>();
                bool prev = playerCc != null && playerCc.enabled;
                if (playerCc != null) playerCc.enabled = false;
                _playerTransform.position = center + Vector3.up * 0.15f;
                _playerTransform.rotation = Quaternion.Euler(0f, spot.arrivalYaw, 0f);
                if (playerCc != null) playerCc.enabled = prev;
            }

            Vector3 forward = Quaternion.Euler(0f, spot.arrivalYaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, spot.arrivalYaw, 0f) * Vector3.right;
            Vector3 momokaPos = center + forward * 1.9f + right * 0.7f;
            momokaPos.y = SampleSpotWorldPos(new Vector2(momokaPos.x, momokaPos.z)).y;

            CharacterController cc = GetComponent<CharacterController>();
            bool ccPrev = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            transform.position = momokaPos;
            if (_playerTransform != null)
            {
                Vector3 lookDir = _playerTransform.position - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
            if (cc != null) cc.enabled = ccPrev;
        }

        private static Vector3 SampleSpotWorldPos(Vector2 xz)
        {
            float y = 12f;
            Terrain t = Terrain.activeTerrain;
            if (t != null)
                y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            return new Vector3(xz.x, y, xz.y);
        }

        private void OnGUI()
        {
            if (!_hasActiveSpot || _controller == null || _controller.Mode != CompanionMode.OnDate)
                return;
            if (_dialogueUI != null && _dialogueUI.CurrentState != DialogueUIController.State.Closed)
                return;

            EnsureGuiStyles();

            Vector3 playerPos = _playerTransform != null ? _playerTransform.position : transform.position;
            Vector3 toSpot = _activeSpotWorldPos - playerPos;
            toSpot.y = 0f;
            float dist = toSpot.magnitude;

            string dirHint = string.Empty;
            if (_playerTransform != null && dist > 3f)
            {
                float signedAngle = Vector3.SignedAngle(_playerTransform.forward, toSpot.normalized, Vector3.up);
                if (Mathf.Abs(signedAngle) < 28f) dirHint = " • Straight Ahead";
                else if (signedAngle > 28f && signedAngle < 135f) dirHint = " • To Your Right →";
                else if (signedAngle < -28f && signedAngle > -135f) dirHint = " • ← To Your Left";
                else dirHint = " • Behind You ↓";
            }

            string label = $"♥ Date with Momoka: {_activeSpot.displayName} ({dist:F0}m{dirHint})";
            float width = 430f;
            float height = 34f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, 16f, width, height);
            GUI.Box(rect, GUIContent.none, _bannerBgStyle);
            GUI.Label(rect, label, _bannerTextStyle);
        }

        private void EnsureGuiStyles()
        {
            if (_bannerBgStyle != null) return;
            _bannerBgTex = new Texture2D(1, 1);
            _bannerBgTex.SetPixel(0, 0, new Color(0.11f, 0.10f, 0.14f, 0.84f));
            _bannerBgTex.Apply();

            _bannerBgStyle = new GUIStyle(GUI.skin.box);
            _bannerBgStyle.normal.background = _bannerBgTex;

            _bannerTextStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
            _bannerTextStyle.normal.textColor = new Color(1f, 0.86f, 0.92f, 1f);
        }
    }
}
