using System;
using System.Collections;
using CozyValley.Core;
using CozyValley.NPC;
using CozyValley.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.Dialogue
{
    public class DialogueUIController : MonoBehaviour
    {
        public enum State { Closed, Typing, WaitingForAdvance }

        [Header("UI Refs")]
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private Image portraitImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image heartIcon;
        [SerializeField] private TMP_Text heartMeterText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private RectTransform continueArrow;

        [Header("Romance UI")]
        [SerializeField] private Sprite friendIcon;
        [SerializeField] private Sprite datingIcon;
        [SerializeField] private Sprite marriedIcon;
        [SerializeField] private RectTransform choicePanel;
        [SerializeField] private Button choiceButtonPrefab;
        [SerializeField] private Image reactionIcon;
        [SerializeField] private Sprite positiveReactionSprite;
        [SerializeField] private Sprite negativeReactionSprite;

        [Header("Player")]
        [SerializeField] private FirstPersonController playerController;

        [Header("Tuning")]
        [SerializeField] private float charDelay = 0.03f;
        [SerializeField] private float commaPause = 0.1f;
        [SerializeField] private float sentencePause = 0.2f;
        [SerializeField] private float fadeDuration = 0.15f;
        [SerializeField] private Color[] heartTierColors = {
            Color.gray, new Color(0.3f, 0.7f, 1f), new Color(1f, 0.8f, 0.2f), new Color(1f, 0.35f, 0.55f)
        };

        public static DialogueUIController Instance { get; private set; }

        public event Action OnDialogueOpened;
        public event Action OnDialogueClosed;
        public State CurrentState { get; private set; } = State.Closed;
        public int LastClosedFrame { get; private set; } = -1;
        public NpcCharacter TalkingNpc { get; private set; }

        private NPCProfile _currentNpc;
        private NpcCharacter _currentNpcCharacter;
        private DialogueEntry _currentEntry;
        private int _pageIndex;
        private Coroutine _typeRoutine;
        private Coroutine _fadeRoutine;
        private Vector2 _arrowBasePos;
        private Vector2 _portraitBasePos;
        private int _openedFrame = -1;
        private bool _waitingForChoice;
        private NPCRuntimeState _currentState;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // keep first instance
            }
            Instance = this;
            if (continueArrow != null) _arrowBasePos = continueArrow.anchoredPosition;
            if (portraitImage != null) _portraitBasePos = portraitImage.rectTransform.anchoredPosition;
            if (rootGroup != null)
            {
                rootGroup.alpha = 0f;
                rootGroup.blocksRaycasts = false;
                rootGroup.gameObject.SetActive(false);
            }
            if (continueArrow != null) continueArrow.gameObject.SetActive(false);

            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
            if (playerController == null)
                playerController = FindObjectOfType<FirstPersonController>();
        }

        private void Update()
        {
            if (CurrentState == State.WaitingForAdvance && continueArrow != null && continueArrow.gameObject.activeSelf)
            {
                float offset = Mathf.Sin(Time.unscaledTime * 6f) * 5f;
                continueArrow.anchoredPosition = _arrowBasePos + new Vector2(0f, offset);
            }

            if (CurrentState != State.Closed)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseDialogue();
                    return;
                }
                if (Time.frameCount == _openedFrame) return;
                bool advance = Input.GetKeyDown(KeyCode.Space)
                    || Input.GetKeyDown(KeyCode.Return)
                    || Input.GetKeyDown(KeyCode.KeypadEnter)
                    || Input.GetKeyDown(KeyCode.E)
                    || Input.GetMouseButtonDown(0);
                if (advance)
                    OnAdvancePressed();
            }
        }

        public bool StartDialogue(NPCProfile npc, NPCRuntimeState state, DialogueContext ctx, NpcCharacter npcCharacter = null)
        {
            if (CurrentState != State.Closed) return false;
            if (npc == null || state == null) return false;

            _currentEntry = DialogueSelector.Pick(npc, state, ctx);
            if (_currentEntry == null || _currentEntry.pages == null || _currentEntry.pages.Length == 0)
                return false;

            _currentNpc = npc;
            _currentNpcCharacter = npcCharacter;
            TalkingNpc = npcCharacter;
            _currentState = state;
            _waitingForChoice = false;
            _pageIndex = 0;

            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
            if (playerController == null)
                playerController = FindObjectOfType<FirstPersonController>();
            if (playerController != null)
                playerController.SetControlsLocked(true);

            if (nameText != null) nameText.text = npc.displayName;
            UpdateRomanceHUD(npc, state);

            if (rootGroup != null)
            {
                rootGroup.gameObject.SetActive(true);
                rootGroup.blocksRaycasts = true;
            }
            StartFade(1f);
            OnDialogueOpened?.Invoke();

            ShowPage(_pageIndex);
            _openedFrame = Time.frameCount;
            return true;
        }

        public bool StartForcedDialogue(NPCProfile npc, NPCRuntimeState state, DialogueEntry forcedEntry)
        {
            if (forcedEntry == null || forcedEntry.pages == null || forcedEntry.pages.Length == 0)
                return false;
            if (CurrentState != State.Closed) return false;
            if (npc == null || state == null) return false;

            _currentNpc = npc;
            _currentEntry = forcedEntry;
            // Resolve the talking NpcCharacter from the scene so movement pauses.
            NpcCharacter resolved = null;
            foreach (var ic in FindObjectsOfType<NPCInteractable>())
            {
                if (ic != null && ic.Profile == npc)
                {
                    resolved = ic.GetComponent<NpcCharacter>();
                    if (resolved != null) break;
                }
            }
            _currentNpcCharacter = resolved;
            TalkingNpc = resolved;
            _currentState = state;
            _pageIndex = 0;
            _waitingForChoice = false;

            if (playerController == null && PlayerInventory.Instance != null)
                playerController = PlayerInventory.Instance.GetComponent<FirstPersonController>();
            if (playerController == null)
                playerController = FindObjectOfType<FirstPersonController>();
            if (playerController != null)
                playerController.SetControlsLocked(true);

            if (nameText != null) nameText.text = npc.displayName;
            UpdateRomanceHUD(npc, state);

            if (rootGroup != null)
            {
                rootGroup.gameObject.SetActive(true);
                rootGroup.blocksRaycasts = true;
            }
            StartFade(1f);
            OnDialogueOpened?.Invoke();

            ShowPage(_pageIndex);
            _openedFrame = Time.frameCount;
            return true;
        }

        public void UpdateRomanceHUD(NPCProfile npc, NPCRuntimeState state)
        {
            if (heartIcon != null)
            {
                heartIcon.sprite = state.status switch
                {
                    RelationshipStatus.Dating  => datingIcon,
                    RelationshipStatus.Married => marriedIcon,
                    _                          => friendIcon
                };
                int tier = Mathf.Clamp(state.currentHearts / 3, 0, (heartTierColors != null && heartTierColors.Length > 0) ? heartTierColors.Length - 1 : 0);
                heartIcon.color = state.status == RelationshipStatus.Friend
                    ? (heartTierColors != null && heartTierColors.Length > 0 ? heartTierColors[tier] : Color.white)
                    : Color.white;
            }

            if (heartMeterText != null)
            {
                bool isCapped = npc != null && npc.isRomanceable
                    && state.status == RelationshipStatus.Friend
                    && state.currentHearts >= npc.confessionMinHearts;

                int max = (npc != null && npc.isRomanceable && state.status == RelationshipStatus.Friend)
                    ? npc.confessionMinHearts
                    : (npc != null ? npc.marriageMinHearts : 10);

                heartMeterText.text = isCapped
                    ? $"{state.currentHearts}/{max} [LOCK]"
                    : $"{state.currentHearts}/{max}";
            }
        }

        public void ShowChoices((string label, Action onPick)[] options)
        {
            _waitingForChoice = true;
            if (continueArrow != null) continueArrow.gameObject.SetActive(false);

            if (choicePanel != null)
            {
                foreach (Transform child in choicePanel)
                    Destroy(child.gameObject);

                choicePanel.gameObject.SetActive(true);
            }

            Button firstBtn = null;
            if (options != null)
            {
                foreach (var opt in options)
                {
                    if (choicePanel == null || choiceButtonPrefab == null) break;
                    Button btn = Instantiate(choiceButtonPrefab, choicePanel);
                    TMP_Text txt = btn.GetComponentInChildren<TMP_Text>();
                    if (txt != null) txt.text = opt.label;
                    Action callback = opt.onPick;
                    btn.onClick.AddListener(() =>
                    {
                        _waitingForChoice = false;
                        if (choicePanel != null) choicePanel.gameObject.SetActive(false);
                        callback?.Invoke();
                    });
                    if (firstBtn == null) firstBtn = btn;
                }
            }

            if (firstBtn != null && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(firstBtn.gameObject);
        }

        public void PlayReaction(bool positive)
        {
            if (reactionIcon == null) return;
            reactionIcon.sprite = positive ? positiveReactionSprite : negativeReactionSprite;
            StopCoroutine(nameof(ReactionRoutine));
            StartCoroutine(ReactionRoutine(positive));
        }

        private IEnumerator ReactionRoutine(bool positive)
        {
            RectTransform rt = reactionIcon.rectTransform;
            Vector2 startPos = rt.anchoredPosition;
            reactionIcon.color = Color.white;
            reactionIcon.gameObject.SetActive(true);

            float t = 0f;
            const float dur = 0.8f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = t / dur;
                if (positive)
                {
                    rt.anchoredPosition = startPos + new Vector2(0f, p * 30f);
                }
                else
                {
                    float shake = Mathf.Sin(p * 30f) * 6f * (1f - p);
                    rt.anchoredPosition = startPos + new Vector2(shake, 0f);
                }
                reactionIcon.color = new Color(1f, 1f, 1f, 1f - p);
                yield return null;
            }

            rt.anchoredPosition = startPos;
            reactionIcon.gameObject.SetActive(false);
        }

        public void OnAdvancePressed()
        {
            if (_waitingForChoice) return;
            if (CurrentState == State.Typing)
            {
                if (_typeRoutine != null) StopCoroutine(_typeRoutine);
                if (bodyText != null) bodyText.maxVisibleCharacters = bodyText.textInfo.characterCount;
                SetWaitingState();
            }
            else if (CurrentState == State.WaitingForAdvance)
            {
                _pageIndex++;
                if (_currentEntry != null && _pageIndex < _currentEntry.pages.Length)
                    ShowPage(_pageIndex);
                else
                    CloseDialogue();
            }
        }

        private void ShowPage(int index)
        {
            if (_currentEntry == null || _currentEntry.pages == null) return;
            DialogueLine line = _currentEntry.pages[index];

            if (portraitImage != null)
            {
                Sprite nextSprite = _currentNpc != null ? _currentNpc.GetPortrait(line.expression) : null;
                if (portraitImage.sprite != nextSprite)
                {
                    portraitImage.sprite = nextSprite;
                    StartCoroutine(PortraitHop());
                }
                portraitImage.enabled = nextSprite != null;
            }
            if (continueArrow != null) continueArrow.gameObject.SetActive(false);
            if (bodyText != null)
            {
                bodyText.text = line.text;
                bodyText.maxVisibleCharacters = 0;
                bodyText.ForceMeshUpdate();
            }

            CurrentState = State.Typing;
            if (_typeRoutine != null) StopCoroutine(_typeRoutine);
            _typeRoutine = StartCoroutine(TypeRoutine());
        }

        private IEnumerator TypeRoutine()
        {
            if (bodyText == null) { SetWaitingState(); yield break; }
            int total = bodyText.textInfo.characterCount;

            for (int i = 1; i <= total; i++)
            {
                bodyText.maxVisibleCharacters = i;
                char c = ' ';
                if (i - 1 < bodyText.textInfo.characterInfo.Length)
                    c = bodyText.textInfo.characterInfo[i - 1].character;

                float wait = charDelay;
                if (c == '.' || c == '!' || c == '?') wait += sentencePause;
                else if (c == ',') wait += commaPause;

                yield return new WaitForSecondsRealtime(wait);
            }

            SetWaitingState();
        }

        private void SetWaitingState()
        {
            CurrentState = State.WaitingForAdvance;
            if (continueArrow != null)
            {
                continueArrow.anchoredPosition = _arrowBasePos;
                continueArrow.gameObject.SetActive(true);
            }
        }

        private void CloseDialogue()
        {
            if (_typeRoutine != null) StopCoroutine(_typeRoutine);
            CurrentState = State.Closed;
            LastClosedFrame = Time.frameCount;
            if (continueArrow != null) continueArrow.gameObject.SetActive(false);
            if (rootGroup != null) rootGroup.blocksRaycasts = false;
            _currentNpcCharacter = null;
            TalkingNpc = null;
            _currentState = null;
            _waitingForChoice = false;
            if (playerController != null)
                playerController.SetControlsLocked(false);

            StartFade(0f, () => { if (rootGroup != null) rootGroup.gameObject.SetActive(false); });
            OnDialogueClosed?.Invoke();
        }

        private void UpdateHeartVisual(int hearts)
        {
            if (heartIcon == null || heartTierColors == null || heartTierColors.Length == 0) return;
            int tier = Mathf.Clamp(hearts / 3, 0, heartTierColors.Length - 1);
            heartIcon.color = heartTierColors[tier];
        }

        private void StartFade(float target, Action onDone = null)
        {
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(target, onDone));
        }

        private IEnumerator FadeRoutine(float target, Action onDone)
        {
            if (rootGroup == null) { onDone?.Invoke(); yield break; }
            float start = rootGroup.alpha;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                rootGroup.alpha = Mathf.Lerp(start, target, t / fadeDuration);
                yield return null;
            }
            rootGroup.alpha = target;
            onDone?.Invoke();
        }

        private IEnumerator PortraitHop()
        {
            if (portraitImage == null) yield break;
            RectTransform rt = portraitImage.rectTransform;
            float t = 0f;
            const float dur = 0.12f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float y = Mathf.Sin((t / dur) * Mathf.PI) * 14f;
                rt.anchoredPosition = _portraitBasePos + new Vector2(0f, y);
                yield return null;
            }
            rt.anchoredPosition = _portraitBasePos;
        }
    }
}