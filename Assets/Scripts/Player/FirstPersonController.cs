using UnityEngine;
using UnityEngine.Rendering;

namespace CozyValley.Player
{
    /// <summary>
    /// Complete First-Person character controller for terrain and environment testing.
    /// Supports walking, sprinting, crouching with overhead clearance checks, jumping
    /// with coyote time and jump buffering, downhill slope sticking, head-bob, FOV kick,
    /// fly/noclip mode, quick zone teleports, and a toggleable telemetry HUD.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraRoot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Renderer visualRenderer;

        [Header("Movement Speeds")]
        [SerializeField] private float walkSpeed = 5.5f;
        [SerializeField] private float sprintSpeed = 10.5f;
        [SerializeField] private float crouchSpeed = 2.8f;
        [SerializeField] private float groundAccel = 14.0f;
        [SerializeField] private float airControl = 0.45f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpHeight = 1.6f;
        [SerializeField] private float gravity = -22.0f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;
        [SerializeField] private float slopeStickForce = -6.0f;

        [Header("Crouch")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.05f;
        [SerializeField] private float standingEyeY = 1.65f;
        [SerializeField] private float crouchEyeY = 0.95f;
        [SerializeField] private float crouchLerpSpeed = 10.0f;

        [Header("Camera & Look")]
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float baseFov = 60.0f;
        [SerializeField] private float sprintFov = 66.0f;
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float bobFrequency = 11.0f;
        [SerializeField] private float bobAmplitude = 0.045f;

        [Header("Testing Utilities")]
        [SerializeField] private float flySpeed = 12.0f;
        [SerializeField] private float flyFastSpeed = 25.0f;
        [SerializeField] private bool showHud = false;

        public bool IsControlsLocked { get; private set; }

        private CharacterController _cc;
        private Vector3 _velocity;
        private float _pitch;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _bobTimer;
        private float _currentEyeY;
        private bool _isCrouching;
        private bool _isFlying;
        private bool _isSprinting;
        private string _lastZoneLabel = "Home Homestead";

        private static readonly (string label, Vector2 xz, float yaw)[] TeleportZones =
        {
            ("Home Homestead",    new Vector2(136f, 224f), 145f),
            ("Cozy Town Plaza",   new Vector2(218f, 158f),  90f),
            ("Forest Footbridge", new Vector2(228f, 322f), -110f),
            ("Highland Lookout",  new Vector2(314f, 298f), -135f),
            ("Lake Shore",        new Vector2(174f, 128f), -115f)
        };

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _currentEyeY = standingEyeY;
            if (cameraRoot != null)
            {
                Vector3 lp = cameraRoot.localPosition;
                lp.y = _currentEyeY;
                cameraRoot.localPosition = lp;
            }
            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();
        }

        private void Start()
        {
            if (visualRenderer != null)
                visualRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

            LockCursor(true);
            _pitch = 0f;
            if (cameraRoot != null)
                cameraRoot.localRotation = Quaternion.identity;
        }

        private void Update()
        {
            if (IsControlsLocked)
            {
                if (Cursor.lockState == CursorLockMode.Locked)
                    LockCursor(false);
                return;
            }

            HandleCursorAndToggles();
            HandleLook();

            if (_isFlying)
                HandleFlyMovement();
            else
                HandleGroundedMovement();

            UpdateCameraEffects();
        }

        public void SetControlsLocked(bool locked)
        {
            IsControlsLocked = locked;
            _velocity = Vector3.zero;
            LockCursor(!locked);
        }

        private void HandleCursorAndToggles()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                LockCursor(false);
            else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                LockCursor(true);

            if (Input.GetKeyDown(KeyCode.F))
            {
                _isFlying = !_isFlying;
                _velocity = Vector3.zero;
            }

            if (Input.GetKeyDown(KeyCode.F9))
                showHud = !showHud;

            for (int i = 0; i < TeleportZones.Length; i++)
            {
                if (Input.GetKeyDown(KeyCode.F1 + i))
                {
                    TeleportTo(TeleportZones[i].xz, TeleportZones[i].yaw, TeleportZones[i].label);
                    break;
                }
            }
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
            float my = Input.GetAxis("Mouse Y") * mouseSensitivity;

            transform.Rotate(Vector3.up, mx);
            _pitch = Mathf.Clamp(_pitch - my, -85f, 85f);

            if (cameraRoot != null)
                cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleFlyMovement()
        {
            _isSprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = _isSprinting ? flyFastSpeed : flySpeed;

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            float up = 0f;
            if (Input.GetKey(KeyCode.Space)) up += 1f;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C)) up -= 1f;

            Transform basis = cameraRoot != null ? cameraRoot : transform;
            Vector3 move = basis.forward * v + transform.right * h + Vector3.up * up;
            if (move.sqrMagnitude > 1f) move.Normalize();

            _cc.Move(move * (speed * Time.deltaTime));
        }

        private void HandleGroundedMovement()
        {
            bool grounded = _cc.isGrounded;
            if (grounded)
                _coyoteTimer = coyoteTime;
            else
                _coyoteTimer -= Time.deltaTime;

            if (Input.GetButtonDown("Jump"))
                _jumpBufferTimer = jumpBufferTime;
            else
                _jumpBufferTimer -= Time.deltaTime;

            // Crouch toggle / hold check with ceiling clearance
            bool wantsCrouch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            if (!wantsCrouch && _isCrouching && !CanStandUp())
                wantsCrouch = true;
            _isCrouching = wantsCrouch;

            float targetH = _isCrouching ? crouchHeight : standingHeight;
            _cc.height = Mathf.Lerp(_cc.height, targetH, Time.deltaTime * crouchLerpSpeed);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

            float targetEye = _isCrouching ? crouchEyeY : standingEyeY;
            _currentEyeY = Mathf.Lerp(_currentEyeY, targetEye, Time.deltaTime * crouchLerpSpeed);

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 inputDir = (transform.right * h + transform.forward * v);
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            _isSprinting = shift && !_isCrouching && v > 0.1f;

            float targetSpeed = _isCrouching ? crouchSpeed : (_isSprinting ? sprintSpeed : walkSpeed);
            Vector3 targetHoriz = inputDir * targetSpeed;

            Vector3 horizVel = new Vector3(_velocity.x, 0f, _velocity.z);
            float accel = grounded ? groundAccel : groundAccel * airControl;
            horizVel = Vector3.Lerp(horizVel, targetHoriz, 1f - Mathf.Exp(-accel * Time.deltaTime));

            if (grounded && _velocity.y < 0f)
                _velocity.y = slopeStickForce;

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_isCrouching)
            {
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
            }

            _velocity.y += gravity * Time.deltaTime;
            _velocity.x = horizVel.x;
            _velocity.z = horizVel.z;

            _cc.Move(_velocity * Time.deltaTime);
        }

        private bool CanStandUp()
        {
            float castDist = (standingHeight - _cc.height) + 0.05f;
            Vector3 origin = transform.position + Vector3.up * (_cc.height - _cc.radius);
            return !Physics.SphereCast(origin, _cc.radius * 0.9f, Vector3.up, out _, castDist, ~0, QueryTriggerInteraction.Ignore);
        }

        private void UpdateCameraEffects()
        {
            if (cameraRoot == null) return;

            float horizSpeed = new Vector2(_velocity.x, _velocity.z).magnitude;
            float bobOffset = 0f;
            if (enableHeadBob && !_isFlying && _cc.isGrounded && horizSpeed > 0.35f)
            {
                float freq = _isSprinting ? bobFrequency * 1.25f : bobFrequency;
                _bobTimer += Time.deltaTime * freq;
                bobOffset = Mathf.Sin(_bobTimer) * bobAmplitude * Mathf.Clamp01(horizSpeed / walkSpeed);
            }
            else
            {
                _bobTimer = 0f;
            }

            Vector3 lp = cameraRoot.localPosition;
            lp.y = _currentEyeY + bobOffset;
            cameraRoot.localPosition = lp;

            if (playerCamera != null)
            {
                float targetFov = _isSprinting && horizSpeed > walkSpeed + 0.5f ? sprintFov : baseFov;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * 8f);
            }
        }

        private void TeleportTo(Vector2 xz, float yaw, string label)
        {
            float y = transform.position.y;
            Terrain t = Terrain.activeTerrain;
            if (t != null)
                y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y + 0.15f;

            bool prevEnabled = _cc.enabled;
            _cc.enabled = false;
            transform.position = new Vector3(xz.x, y, xz.y);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = 0f;
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.identity;
            _velocity = Vector3.zero;
            _cc.enabled = prevEnabled;
            _lastZoneLabel = label;
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnGUI()
        {
            if (!showHud) return;

            Terrain t = Terrain.activeTerrain;
            float slopeDeg = 0f;
            if (t != null && t.terrainData != null)
            {
                Vector3 tp = t.transform.position;
                Vector3 size = t.terrainData.size;
                float nx = Mathf.Clamp01((transform.position.x - tp.x) / size.x);
                float nz = Mathf.Clamp01((transform.position.z - tp.z) / size.z);
                slopeDeg = t.terrainData.GetSteepness(nx, nz);
            }

            string mode = _isFlying ? "FLY" : (_isCrouching ? "CROUCH" : (_isSprinting ? "SPRINT" : "WALK"));
            float speed = _isFlying
                ? (_isSprinting ? flyFastSpeed : flySpeed)
                : new Vector2(_velocity.x, _velocity.z).magnitude;

            GUILayout.BeginArea(new Rect(14f, 14f, 340f, 175f), GUI.skin.box);
            GUILayout.Label($"<b>FP Terrain Tester</b>  [{mode}]  Speed: {speed:F1} m/s");
            GUILayout.Label($"Pos: ({transform.position.x:F1}, {transform.position.y:F1}, {transform.position.z:F1})  Slope: {slopeDeg:F1} deg");
            GUILayout.Label($"Zone: {_lastZoneLabel}");
            GUILayout.Label("Move: WASD | Sprint: Shift | Crouch: Ctrl/C | Jump: Space");
            GUILayout.Label("Fly: F | Teleport F1-F5 (Home/Town/Forest/Lookout/Lake)");
            GUILayout.Label("Cursor: Esc unlock / Click lock | Toggle Debug: F9");
            GUILayout.EndArea();
        }
    }
}
