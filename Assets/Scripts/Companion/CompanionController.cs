using System;
using CozyValley.Dialogue;
using CozyValley.Economy;
using CozyValley.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CozyValley.Companion
{
    public enum CompanionMode
    {
        AtHome,
        Following,
        Waiting,
        OnDate
    }

    /// <summary>
    /// Controls Momoka's grounded terrain movement, follow/wait/home/date states,
    /// obstacle avoidance, Animator locomotion blending, and overhead nameplate.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Animator))]
    public class CompanionController : MonoBehaviour
    {
        public static CompanionController Instance { get; private set; }

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int TalkingParam = Animator.StringToHash("IsTalking");

        [Header("Identity & Visuals")]
        [SerializeField] private string companionName = "Momoka";
        [SerializeField] private Transform nameplateRoot;
        [SerializeField] private Text nameplateNameText;
        [SerializeField] private Text nameplateStatusText;

        [Header("Home & Follow Offsets")]
        [SerializeField] private Transform homeAnchor;
        [SerializeField, Min(0.8f)] private float followStopDistance = 2.0f;
        [SerializeField] private float followBackOffset = 1.35f;
        [SerializeField] private float followSideOffset = 1.15f;
        [SerializeField, Min(3f)] private float runThresholdDistance = 6.0f;
        [SerializeField, Min(12f)] private float teleportDistance = 34f;
        [SerializeField, Min(1f)] private float homeWanderRadius = 3.2f;

        [Header("Movement & Animation")]
        [SerializeField, Min(0.5f)] private float walkMoveSpeed = 3.6f;
        [SerializeField, Min(1f)] private float runMoveSpeed = 9.2f;
        [SerializeField, Min(0.5f)] private float homeStrollSpeed = 1.6f;
        [SerializeField, Min(1f)] private float turnSpeed = 9f;
        [SerializeField] private float gravity = -20f;
        [SerializeField, Min(1f)] private float facePlayerDistance = 5.5f;
        [SerializeField] private float animWalkSpeedValue = 1.8f;
        [SerializeField] private float animRunSpeedValue = 4.5f;

        [Header("Quick Call Key")]
        [SerializeField] private KeyCode quickCallKey = KeyCode.G;

        public CompanionMode Mode { get; private set; } = CompanionMode.AtHome;
        public string ActiveDateSpotName { get; private set; } = string.Empty;
        public Vector3 ActiveDateSpotPosition { get; private set; }
        public bool IsInDialogue { get; private set; }

        public event Action<CompanionMode> OnModeChanged;
        public event Action<string> OnArrivedAtDateSpot;

        private CharacterController _cc;
        private Animator _animator;
        private Transform _playerTransform;
        private FirstPersonController _playerController;
        private Camera _mainCamera;

        private Vector3 _homeOrigin;
        private Vector3 _homeStrollTarget;
        private float _homeStrollPauseTimer;
        private float _verticalVelocity;
        private float _animSpeed;
        private float _stuckTimer;
        private Vector3 _lastProgressCheckPos;
        private string _customStatusText = string.Empty;
        private bool _dateSpotReachedNotified;
        private Renderer _shoesRenderer;
        private float _baseCcHeight;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _cc = GetComponent<CharacterController>();
            _baseCcHeight = _cc != null ? _cc.height : 2.2f;
            Transform shoesT = transform.Find("Shoes");
            if (shoesT != null) _shoesRenderer = shoesT.GetComponent<Renderer>();
            _animator = GetComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _homeOrigin = homeAnchor != null ? homeAnchor.position : transform.position;
            _homeStrollTarget = _homeOrigin;
            _lastProgressCheckPos = transform.position;
        }

        private void Start()
        {
            ResolvePlayer();
            _mainCamera = Camera.main;
            RefreshNameplate();
        }

        private void ResolvePlayer()
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo == null)
                playerGo = GameObject.Find("Player");
            if (playerGo == null)
            {
                FirstPersonController fpc = FindObjectOfType<FirstPersonController>();
                if (fpc != null) playerGo = fpc.gameObject;
            }

            if (playerGo != null)
            {
                _playerTransform = playerGo.transform;
                _playerController = playerGo.GetComponent<FirstPersonController>();
                CharacterController playerCc = playerGo.GetComponent<CharacterController>();
                if (_cc != null && playerCc != null)
                    Physics.IgnoreCollision(_cc, playerCc, true);
            }
        }

        private void Update()
        {
            if (_playerTransform == null)
                ResolvePlayer();

            HandleQuickCallInput();

            if (IsInDialogue)
            {
                ApplyGravityOnly();
                FaceTarget(_playerTransform != null ? _playerTransform.position : transform.position + transform.forward);
                UpdateAnimator(0f, true);
                UpdateNameplateBillboard();
                return;
            }

            float targetAnimSpeed = 0f;
            switch (Mode)
            {
                case CompanionMode.AtHome:
                    targetAnimSpeed = UpdateAtHome();
                    break;
                case CompanionMode.Following:
                    targetAnimSpeed = UpdateFollowing();
                    break;
                case CompanionMode.OnDate:
                    targetAnimSpeed = UpdateOnDate();
                    break;
                case CompanionMode.Waiting:
                    ApplyGravityOnly();
                    FacePlayerIfClose();
                    break;
            }

            UpdateAnimator(targetAnimSpeed, false);
            UpdateNameplateBillboard();
        }

        private void LateUpdate()
        {
            AlignCapsuleToAnimatedFeet();
        }

        private void AlignCapsuleToAnimatedFeet()
        {
            if (_cc == null || _shoesRenderer == null) return;
            float footDrop = Mathf.Clamp(transform.position.y - _shoesRenderer.bounds.min.y, 0f, _baseCcHeight * 0.42f);
            float targetCenterY = (_baseCcHeight * 0.5f) - footDrop;
            Vector3 c = _cc.center;
            if (Mathf.Abs(targetCenterY - c.y) > 0.02f)
            {
                c.y = Mathf.MoveTowards(c.y, targetCenterY, Time.deltaTime * 3.5f);
                _cc.center = c;
            }
        }

        public void SetInDialogue(bool talking)
        {
            IsInDialogue = talking;
            if (_animator != null)
                _animator.SetBool(TalkingParam, talking);
        }

        public void SetMode(CompanionMode newMode)
        {
            if (Mode == newMode) return;
            Mode = newMode;
            _stuckTimer = 0f;
            _lastProgressCheckPos = transform.position;
            if (newMode != CompanionMode.OnDate)
            {
                ActiveDateSpotName = string.Empty;
                _dateSpotReachedNotified = false;
            }
            RefreshNameplate();
            OnModeChanged?.Invoke(newMode);
        }

        public void StartFollowing()
        {
            SetMode(CompanionMode.Following);
        }

        public void StopAndWaitHere()
        {
            SetMode(CompanionMode.Waiting);
        }

        public void ReturnHome()
        {
            _homeStrollTarget = _homeOrigin;
            SetMode(CompanionMode.AtHome);
        }

        public void BeginDateWalk(Vector3 spotPosition, string spotName)
        {
            ActiveDateSpotPosition = spotPosition;
            ActiveDateSpotName = spotName ?? string.Empty;
            _dateSpotReachedNotified = false;
            SetMode(CompanionMode.OnDate);
        }

        public void TeleportNearPlayer()
        {
            if (_playerTransform == null) return;
            Vector3 desired = _playerTransform.position
                - _playerTransform.forward * 2.2f
                + _playerTransform.right * 1.1f;
            desired.y = SampleGroundHeight(desired, _playerTransform.position.y);

            bool wasEnabled = _cc.enabled;
            _cc.enabled = false;
            transform.position = desired;
            _verticalVelocity = 0f;
            _cc.enabled = wasEnabled;

            Vector3 lookPos = _playerTransform.position;
            lookPos.y = transform.position.y;
            if ((lookPos - transform.position).sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation((lookPos - transform.position).normalized, Vector3.up);
        }

        public void UpdateStatusLabel(string statusLabel)
        {
            _customStatusText = statusLabel ?? string.Empty;
            RefreshNameplate();
        }

        public float DistanceToDateSpot()
        {
            if (Mode != CompanionMode.OnDate) return float.MaxValue;
            Vector3 delta = ActiveDateSpotPosition - transform.position;
            delta.y = 0f;
            return delta.magnitude;
        }

        private void HandleQuickCallInput()
        {
            if (quickCallKey == KeyCode.None) return;
            if (_playerController != null && _playerController.IsControlsLocked) return;
            if (DialogueUIController.Instance != null && DialogueUIController.Instance.CurrentState != DialogueUIController.State.Closed) return;
            if (!Input.GetKeyDown(quickCallKey)) return;

            if (Mode == CompanionMode.OnDate)
            {
                PlayerEconomyAndStamina.Instance?.Notify($"{companionName} is walking with you to {ActiveDateSpotName}!");
                return;
            }

            if (Mode == CompanionMode.Following)
            {
                StopAndWaitHere();
                PlayerEconomyAndStamina.Instance?.Notify($"{companionName} will wait right here.");
            }
            else
            {
                StartFollowing();
                if (_playerTransform != null && Vector3.Distance(transform.position, _playerTransform.position) > teleportDistance)
                    TeleportNearPlayer();
                PlayerEconomyAndStamina.Instance?.Notify($"{companionName} is following you!");
            }
        }

        private float UpdateAtHome()
        {
            if (IsPlayerNearby(facePlayerDistance))
            {
                ApplyGravityOnly();
                FaceTarget(_playerTransform.position);
                return 0f;
            }

            Vector3 toTarget = _homeStrollTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude <= 0.35f)
            {
                ApplyGravityOnly();
                _homeStrollPauseTimer -= Time.deltaTime;
                if (_homeStrollPauseTimer <= 0f)
                {
                    Vector2 rnd = UnityEngine.Random.insideUnitCircle * homeWanderRadius;
                    _homeStrollTarget = _homeOrigin + new Vector3(rnd.x, 0f, rnd.y);
                    _homeStrollPauseTimer = UnityEngine.Random.Range(4.0f, 8.5f);
                }
                return 0f;
            }

            return MoveTowardsHorizontal(_homeStrollTarget, homeStrollSpeed, animWalkSpeedValue);
        }

        private float UpdateFollowing()
        {
            if (_playerTransform == null)
            {
                ApplyGravityOnly();
                return 0f;
            }

            float directDist = HorizontalDistance(transform.position, _playerTransform.position);
            if (directDist > teleportDistance)
            {
                TeleportNearPlayer();
                _stuckTimer = 0f;
                return 0f;
            }

            Vector3 followSlot = _playerTransform.position
                - _playerTransform.forward * followBackOffset
                + _playerTransform.right * followSideOffset;

            // If the side slot is inside an obstacle, fall back to directly toward player.
            if (Physics.CheckSphere(followSlot + Vector3.up * 0.9f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                followSlot = _playerTransform.position;

            float slotDist = HorizontalDistance(transform.position, followSlot);
            if (directDist <= followStopDistance || slotDist <= 0.45f)
            {
                _stuckTimer = 0f;
                ApplyGravityOnly();
                FaceTarget(_playerTransform.position);
                return 0f;
            }

            bool shouldRun = directDist >= runThresholdDistance;
            float moveSpeed = shouldRun
                ? Mathf.Lerp(walkMoveSpeed * 1.3f, runMoveSpeed, Mathf.InverseLerp(runThresholdDistance, 14f, directDist))
                : walkMoveSpeed;
            float targetAnim = shouldRun ? animRunSpeedValue : animWalkSpeedValue;

            float resultAnim = MoveTowardsHorizontal(followSlot, moveSpeed, targetAnim);
            TrackStuckAndRecover(directDist);
            return resultAnim;
        }

        private float UpdateOnDate()
        {
            if (_playerTransform == null)
            {
                ApplyGravityOnly();
                return 0f;
            }

            float playerToSpot = HorizontalDistance(_playerTransform.position, ActiveDateSpotPosition);
            float selfToSpot = HorizontalDistance(transform.position, ActiveDateSpotPosition);

            // Walk ahead gently when player gets close to the date spot, otherwise stay by player's side!
            bool closeToSpot = playerToSpot < 11f;
            Vector3 desiredTarget = closeToSpot
                ? ActiveDateSpotPosition + new Vector3(1.1f, 0f, 0f)
                : _playerTransform.position - _playerTransform.forward * followBackOffset + _playerTransform.right * followSideOffset;

            if (!closeToSpot && HorizontalDistance(transform.position, _playerTransform.position) > teleportDistance)
            {
                TeleportNearPlayer();
                return 0f;
            }

            if (closeToSpot && selfToSpot <= 2.4f && playerToSpot <= 4.5f)
            {
                ApplyGravityOnly();
                FaceTarget(_playerTransform.position);
                if (!_dateSpotReachedNotified)
                {
                    _dateSpotReachedNotified = true;
                    OnArrivedAtDateSpot?.Invoke(ActiveDateSpotName);
                }
                return 0f;
            }

            float distToTarget = HorizontalDistance(transform.position, desiredTarget);
            if (distToTarget <= 0.65f)
            {
                ApplyGravityOnly();
                FaceTarget(_playerTransform.position);
                return 0f;
            }

            bool shouldRun = distToTarget >= runThresholdDistance;
            float moveSpeed = shouldRun ? runMoveSpeed : walkMoveSpeed;
            float targetAnim = shouldRun ? animRunSpeedValue : animWalkSpeedValue;
            float result = MoveTowardsHorizontal(desiredTarget, moveSpeed, targetAnim);
            TrackStuckAndRecover(HorizontalDistance(transform.position, _playerTransform.position));
            return result;
        }

        private float MoveTowardsHorizontal(Vector3 target, float speed, float targetAnimSpeed)
        {
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.002f)
            {
                ApplyGravityOnly();
                return 0f;
            }

            Vector3 desiredDir = toTarget.normalized;
            Vector3 steeredDir = SteerAroundObstacles(desiredDir);

            ApplyGravityStep();
            Vector3 motion = steeredDir * speed + Vector3.up * _verticalVelocity;
            _cc.Move(motion * Time.deltaTime);

            if (steeredDir.sqrMagnitude > 0.01f)
            {
                Quaternion lookRot = Quaternion.LookRotation(steeredDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, Time.deltaTime * turnSpeed);
            }

            return targetAnimSpeed;
        }

        private Vector3 SteerAroundObstacles(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.85f;
            const float probeDist = 1.45f;
            const float probeRadius = 0.25f;

            if (!IsBlocked(origin, desiredDir, probeRadius, probeDist))
                return desiredDir;

            float[] angles = { 35f, -35f, 65f, -65f, 100f, -100f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, angles[i], 0f) * desiredDir;
                if (!IsBlocked(origin, candidate, probeRadius, probeDist))
                    return candidate;
            }

            return desiredDir;
        }

        private bool IsBlocked(Vector3 origin, Vector3 dir, float radius, float dist)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                Transform hitRoot = col.transform.root;
                if (hitRoot == transform.root) continue;
                if (_playerTransform != null && hitRoot == _playerTransform.root) continue;
                if (col is TerrainCollider) continue;
                return true;
            }
            return false;
        }

        private void TrackStuckAndRecover(float distToPlayer)
        {
            if (distToPlayer <= 4.5f)
            {
                _stuckTimer = 0f;
                _lastProgressCheckPos = transform.position;
                return;
            }

            float moved = HorizontalDistance(transform.position, _lastProgressCheckPos);
            if (moved < 0.25f)
            {
                _stuckTimer += Time.deltaTime;
                if (_stuckTimer > 2.6f)
                {
                    TeleportNearPlayer();
                    _stuckTimer = 0f;
                    _lastProgressCheckPos = transform.position;
                }
            }
            else
            {
                _stuckTimer = 0f;
                _lastProgressCheckPos = transform.position;
            }
        }

        private void ApplyGravityOnly()
        {
            ApplyGravityStep();
            _cc.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
        }

        private void ApplyGravityStep()
        {
            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -4f;
            else
                _verticalVelocity += gravity * Time.deltaTime;
        }

        private void FacePlayerIfClose()
        {
            if (IsPlayerNearby(facePlayerDistance))
                FaceTarget(_playerTransform.position);
        }

        private bool IsPlayerNearby(float maxDist)
        {
            if (_playerTransform == null) return false;
            return HorizontalDistance(transform.position, _playerTransform.position) <= maxDist;
        }

        private void FaceTarget(Vector3 worldPos)
        {
            Vector3 dir = worldPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
        }

        private void UpdateAnimator(float targetSpeed, bool talking)
        {
            if (_animator == null) return;
            _animSpeed = Mathf.MoveTowards(_animSpeed, targetSpeed, Time.deltaTime * 10f);
            _animator.SetFloat(SpeedParam, _animSpeed);
            _animator.SetBool(TalkingParam, talking);
        }

        private void UpdateNameplateBillboard()
        {
            if (nameplateRoot == null) return;
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;
            nameplateRoot.rotation = Quaternion.LookRotation(nameplateRoot.position - _mainCamera.transform.position, Vector3.up);
        }

        private void RefreshNameplate()
        {
            if (nameplateNameText != null)
                nameplateNameText.text = companionName;
            if (nameplateStatusText != null)
            {
                string modeLabel = Mode switch
                {
                    CompanionMode.Following => "Following",
                    CompanionMode.Waiting => "Waiting",
                    CompanionMode.OnDate => string.IsNullOrEmpty(ActiveDateSpotName) ? "On a Date" : $"Date: {ActiveDateSpotName}",
                    _ => "At Home"
                };
                nameplateStatusText.text = string.IsNullOrEmpty(_customStatusText)
                    ? modeLabel
                    : $"{_customStatusText} • {modeLabel}";
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float SampleGroundHeight(Vector3 pos, float fallbackY)
        {
            Terrain t = Terrain.activeTerrain;
            if (t != null)
                return t.SampleHeight(pos) + t.transform.position.y + 0.05f;
            return fallbackY;
        }
    }
}
