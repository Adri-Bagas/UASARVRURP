using CozyValley.Dialogue;
using CozyValley.Economy;
using CozyValley.Interaction;
using CozyValley.TimeSystem;
using CozyValley.UI;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CozyValley.NPC
{
    public enum NpcActivity
    {
        Idle,
        Walking,
        AtStore,
        DayOff,
        Socializing,
        AtHome
    }

    public enum NpcDayFilter
    {
        AllDays,
        Weekdays,
        Weekends,
        SpecificDay
    }

    [Serializable]
    public class NpcScheduleSlot
    {
        [Tooltip("Which days this slot applies to.")]
        public NpcDayFilter dayFilter = NpcDayFilter.AllDays;
        [Tooltip("Used only when dayFilter == SpecificDay (0=Sun..6=Sat).")]
        public int specificDay = 0;

        [Tooltip("Start hour (0-24) inclusive.")]
        public float startHour = 8f;
        [Tooltip("End hour (0-24) exclusive.")]
        public float endHour = 18f;

        [Tooltip("World position the NPC moves to for this slot.")]
        public Vector3 position;
        [Tooltip("Facing rotation (Euler) when settled.")]
        public Vector3 rotationEuler;

        public NpcActivity activity = NpcActivity.Idle;

        public bool MatchesDay(DayOfWeek dow)
        {
            switch (dayFilter)
            {
                case NpcDayFilter.AllDays: return true;
                case NpcDayFilter.Weekdays: return dow != DayOfWeek.Saturday && dow != DayOfWeek.Sunday;
                case NpcDayFilter.Weekends: return dow == DayOfWeek.Saturday || dow == DayOfWeek.Sunday;
                case NpcDayFilter.SpecificDay: return (int)dow == specificDay;
            }
            return true;
        }

        public bool ContainsHour(float hour)
        {
            if (startHour < endHour)
                return hour >= startHour && hour < endHour;
            // wraps midnight
            return hour >= startHour || hour < endHour;
        }
    }

    public class NpcCharacter : MonoBehaviour
    {
        [Header("NPC References")]
        [SerializeField] private NpcDefinition definition;
        [SerializeField] private ShopInteractable linkedShop;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform nameplateRoot;

        [Header("Store Stance")]
        [Tooltip("Offset applied to the linked shop's position so the NPC stands behind/over the counter instead of clipping into it (in the shop's local space).")]
        [SerializeField] private Vector3 storeStandOffset = new Vector3(0f, 0f, 0.6f);

        [Header("Home (enter/exit)")]
        [Tooltip("Door / outside point the NPC walks to before entering home.")]
        [SerializeField] private Transform homeDoor;
        [Tooltip("Point inside the house the NPC teleports to (hidden) while at home.")]
        [SerializeField] private Transform homeInterior;
        [Tooltip("If true, NPC hides inside home while scheduled AtHome instead of standing outside.")]
        [SerializeField] private bool enterHome = true;

        [Header("Idle Animation & Facing")]
        [SerializeField, Min(0.5f)] private float facePlayerDistance = 6f;
        [SerializeField, Min(0.5f)] private float turnSpeed = 5f;
        [SerializeField] private float bobSpeed = 2.0f;
        [SerializeField] private float bobAmplitude = 0.025f;

        [Header("Movement & Schedule")]
        [Tooltip("If true and no slots are defined, a sensible default schedule is generated from the NPC's start position and linked shop.")]
        [SerializeField] private bool useDefaultSchedule = true;
        [SerializeField] private List<NpcScheduleSlot> scheduleSlots = new List<NpcScheduleSlot>();
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.5f;
        [SerializeField, Min(0.05f)] private float arriveThreshold = 0.2f;
        [SerializeField] private float rotationLerpSpeed = 6f;

        [Header("Walk Animation")]
        [SerializeField] private float walkBobSpeed = 8f;
        [SerializeField] private float walkBobAmplitude = 0.06f;
        [SerializeField] private float walkLean = 6f;

        [Header("Talk Animation")]
        [SerializeField] private float talkNodSpeed = 3f;
        [SerializeField] private float talkNodAmplitude = 4f;

        private Vector3 _visualBaseLocalPos;
        private Transform _playerTransform;
        private Camera _mainCamera;
        private float _bobOffsetPhase;

        // Movement state
        private Vector3 _homePosition;
        private bool _scheduleBuilt;
        private NpcScheduleSlot _currentSlot;
        private Vector3 _targetPosition;
        private Quaternion _targetRotation = Quaternion.identity;
        private bool _isWalking;
        private bool _isAtStore;
        private bool _isTalking;
        private bool _isHome;
        private bool _pendingHomeEntry;

        public NpcDefinition Definition => definition;
        public bool IsAtStore => _isAtStore;
        public bool IsWalking => _isWalking;
        public NpcActivity CurrentActivity => _currentSlot != null ? _currentSlot.activity : NpcActivity.Idle;


        private void Awake()
        {
            if (visualRoot != null)
                _visualBaseLocalPos = visualRoot.localPosition;
            _bobOffsetPhase = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.23f);

            _homePosition = transform.position;
            _targetPosition = transform.position;
            _targetRotation = transform.rotation;
            _isAtStore = linkedShop != null;
        }

        private void Start()
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo == null)
                playerGo = GameObject.Find("Player");
            if (playerGo != null)
                _playerTransform = playerGo.transform;

            _mainCamera = Camera.main;

            if (scheduleSlots == null)
                scheduleSlots = new List<NpcScheduleSlot>();

            if (useDefaultSchedule && scheduleSlots.Count == 0)
                BuildDefaultSchedule();
            else if (scheduleSlots.Count > 0)
                _scheduleBuilt = true;

            if (GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;

            // initial slot
            EvaluateSchedule();
        }

        private void OnDestroy()
        {
            if (GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }

        private void HandleDayChanged(int newDay)
        {
            EvaluateSchedule();
        }

        private void Update()
        {
            bool inDialogue = IsInNewDialogue() || IsTalkingForThisNpc();
            if (inDialogue)
            {
                _isWalking = false;
                FacePlayerImmediate();
            }
            else
            {
                EvaluateSchedule();
                MoveTowardsTarget();
            }
            UpdateAnimation();
            UpdateNameplate();
            UpdateShopAvailability();
        }

        private void UpdateNameplate()
        {
            if (nameplateRoot == null || _isHome) return;
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;
            nameplateRoot.rotation = Quaternion.LookRotation(nameplateRoot.position - _mainCamera.transform.position, Vector3.up);
        }

        private void EvaluateSchedule()
        {
            if (scheduleSlots == null || scheduleSlots.Count == 0)
            {
                _targetPosition = transform.position;
                _targetRotation = transform.rotation;
                _isAtStore = linkedShop != null;
                _currentSlot = null;
                return;
            }

            DayOfWeek dow = GameTimeManager.Instance != null
                ? GameTimeManager.Instance.DayOfWeek
                : DayOfWeek.Monday;
            float hour = GameTimeManager.Instance != null
                ? GameTimeManager.Instance.TimeOfDay
                : 8f;

            NpcScheduleSlot slot = FindSlot(dow, hour);
            if (slot == null)
                slot = scheduleSlots[0];

            if (slot != _currentSlot)
            {
                bool wasHome = _isHome;
                bool nowHome = (slot.activity == NpcActivity.AtHome);

                _currentSlot = slot;
                _isAtStore = (slot.activity == NpcActivity.AtStore);

                if (nowHome && enterHome)
                {
                    // walk to the door first, then enter
                    _pendingHomeEntry = true;
                    _targetPosition = GetHomeDoorPosition();
                    _targetRotation = Quaternion.Euler(slot.rotationEuler);
                }
                else
                {
                    // leaving home: step outside first
                    if (wasHome && enterHome)
                    {
                        ExitHome();
                    }
                    _pendingHomeEntry = false;
                    if (slot.activity == NpcActivity.AtStore && linkedShop != null)
                        _targetPosition = linkedShop.transform.position + linkedShop.transform.rotation * storeStandOffset;
                    else
                        _targetPosition = slot.position;
                    _targetRotation = Quaternion.Euler(slot.rotationEuler);
                }
            }
        }

        private NpcScheduleSlot FindSlot(DayOfWeek dow, float hour)
        {
            for (int i = 0; i < scheduleSlots.Count; i++)
            {
                NpcScheduleSlot s = scheduleSlots[i];
                if (s == null) continue;
                if (!s.MatchesDay(dow)) continue;
                if (s.ContainsHour(hour)) return s;
            }
            return null;
        }

        private void MoveTowardsTarget()
        {
            Vector3 toTarget = _targetPosition - transform.position;
            Vector3 horizontal = new Vector3(toTarget.x, 0f, toTarget.z);
            float dist = horizontal.magnitude;

            if (dist > arriveThreshold)
            {
                _isWalking = true;
                Vector3 step = toTarget.normalized * walkSpeed * Time.deltaTime;
                if (step.magnitude > toTarget.magnitude) step = toTarget;
                transform.position += step;

                // face movement direction
                if (horizontal.sqrMagnitude > 0.001f)
                {
                    Quaternion moveRot = Quaternion.LookRotation(horizontal.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, Time.deltaTime * turnSpeed);
                }
            }
            else
            {
                _isWalking = false;
                transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.deltaTime * walkSpeed);

                if (_pendingHomeEntry && enterHome)
                {
                    EnterHome();
                    _pendingHomeEntry = false;
                }

                Quaternion desiredRot = _targetRotation;
                if (_playerTransform != null && !_isHome)
                {
                    Vector3 toPlayer = _playerTransform.position - transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.04f && toPlayer.sqrMagnitude <= facePlayerDistance * facePlayerDistance)
                        desiredRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                }
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * rotationLerpSpeed);
            }
        }

        private void UpdateAnimation()
        {
            if (visualRoot == null) return;

            Vector3 basePos = _visualBaseLocalPos;
            Quaternion baseRot = Quaternion.identity;

            // detect talking
            _isTalking = IsTalkingForThisNpc() || IsInNewDialogue();

            if (_isWalking)
            {
                float bob = Mathf.Sin(Time.time * walkBobSpeed) * walkBobAmplitude;
                visualRoot.localPosition = basePos + new Vector3(0f, bob, 0f);
                float lean = Mathf.Sin(Time.time * walkBobSpeed * 0.5f) * walkLean;
                visualRoot.localRotation = Quaternion.Euler(lean, 0f, 0f);
            }
            else if (_isTalking)
            {
                float nod = Mathf.Sin(Time.time * talkNodSpeed) * talkNodAmplitude;
                float yOff = Mathf.Sin(Time.time * bobSpeed + _bobOffsetPhase) * bobAmplitude;
                visualRoot.localPosition = basePos + new Vector3(0f, yOff, 0f);
                visualRoot.localRotation = Quaternion.Euler(nod, 0f, 0f);
            }
            else
            {
                float yOff = Mathf.Sin(Time.time * bobSpeed + _bobOffsetPhase) * bobAmplitude;
                visualRoot.localPosition = basePos + new Vector3(0f, yOff, 0f);
                visualRoot.localRotation = Quaternion.identity;
            }
        }

        private bool IsTalkingForThisNpc()
        {
            NpcDialogueUI ui = NpcDialogueUI.Instance;
            if (ui == null || !ui.IsOpen) return false;
            return ui.ActiveNpcCharacter == this;
        }

        private bool IsInNewDialogue()
        {
            DialogueUIController ui = DialogueUIController.Instance;
            if (ui == null || ui.CurrentState == DialogueUIController.State.Closed) return false;
            return ui.TalkingNpc == this;
        }

        private void FacePlayerImmediate()
        {
            if (_playerTransform == null || _isHome) return;
            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.001f)
            {
                Quaternion desired = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, Time.deltaTime * (turnSpeed * 2f));
            }
        }

        private void UpdateShopAvailability()
        {
            if (linkedShop == null) return;
            linkedShop.SetAvailable(_isAtStore || !_scheduleBuilt);
        }

        private void BuildDefaultSchedule()
        {
            _scheduleBuilt = false;
            if (scheduleSlots == null)
                scheduleSlots = new List<NpcScheduleSlot>();
            else
                scheduleSlots.Clear();

            Vector3 home = _homePosition;
            Vector3 store = linkedShop != null ? linkedShop.transform.position : home + new Vector3(4f, 0f, 0f);
            bool isStoreKeeper = linkedShop != null;

            // Weekday schedule
            if (isStoreKeeper)
            {
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 0f, endHour = 7f, position = home, activity = NpcActivity.AtHome });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 7f, endHour = 8f, position = store, activity = NpcActivity.Walking });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 8f, endHour = 18f, position = store, activity = NpcActivity.AtStore, rotationEuler = new Vector3(0f, 180f, 0f) });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 18f, endHour = 20f, position = home + new Vector3(2f, 0f, 2f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 20f, endHour = 24f, position = home, activity = NpcActivity.AtHome });
            }
            else
            {
                // Non-store: patrol home -> mid -> far -> home
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 0f, endHour = 7f, position = home, activity = NpcActivity.AtHome });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 7f, endHour = 10f, position = home + new Vector3(6f, 0f, 0f), activity = NpcActivity.Walking });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 10f, endHour = 13f, position = home + new Vector3(6f, 0f, 6f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 13f, endHour = 17f, position = home + new Vector3(0f, 0f, 6f), activity = NpcActivity.Idle });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 17f, endHour = 20f, position = home + new Vector3(-4f, 0f, 0f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekdays, startHour = 20f, endHour = 24f, position = home, activity = NpcActivity.Idle });
            }

            // Weekend schedule (different routine)
            if (isStoreKeeper)
            {
                // Saturday: shorter store hours
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Saturday, startHour = 0f, endHour = 9f, position = home, activity = NpcActivity.Idle });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Saturday, startHour = 9f, endHour = 10f, position = store, activity = NpcActivity.Walking });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Saturday, startHour = 10f, endHour = 15f, position = store, activity = NpcActivity.AtStore });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Saturday, startHour = 15f, endHour = 18f, position = home + new Vector3(2f, 0f, 2f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Saturday, startHour = 18f, endHour = 24f, position = home, activity = NpcActivity.Idle });
                // Sunday: day off
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.SpecificDay, specificDay = (int)DayOfWeek.Sunday, startHour = 0f, endHour = 24f, position = home, activity = NpcActivity.AtHome });
            }
            else
            {
                // Weekend: leisure, no work
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekends, startHour = 0f, endHour = 9f, position = home, activity = NpcActivity.AtHome });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekends, startHour = 9f, endHour = 12f, position = home + new Vector3(8f, 0f, 0f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekends, startHour = 12f, endHour = 15f, position = home + new Vector3(8f, 0f, 8f), activity = NpcActivity.Socializing });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekends, startHour = 15f, endHour = 20f, position = home + new Vector3(0f, 0f, 8f), activity = NpcActivity.Idle });
                scheduleSlots.Add(new NpcScheduleSlot { dayFilter = NpcDayFilter.Weekends, startHour = 20f, endHour = 24f, position = home, activity = NpcActivity.AtHome });
            }

            _scheduleBuilt = true;
            _isAtStore = false;
        }

        private Vector3 GetHomeDoorPosition()
        {
            if (homeDoor != null) return homeDoor.position;
            return _homePosition;
        }

        private void EnterHome()
        {
            _isHome = true;
            Vector3 inside = homeInterior != null ? homeInterior.position : GetHomeDoorPosition();
            transform.position = inside;
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            if (nameplateRoot != null) nameplateRoot.gameObject.SetActive(false);
            // disable collider so the NPC can't be interacted with while inside
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        private void ExitHome()
        {
            _isHome = false;
            if (visualRoot != null) visualRoot.gameObject.SetActive(true);
            if (nameplateRoot != null) nameplateRoot.gameObject.SetActive(true);
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
            transform.position = GetHomeDoorPosition();
        }

        // Interaction is handled by NPCInteractable (new dialogue system).
        // NpcCharacter no longer implements IInteractable to avoid duplicate interactables.


        [ContextMenu("Generate Default Schedule")]
        private void GenerateDefaultScheduleMenu()
        {
            BuildDefaultSchedule();
        }
    }
}