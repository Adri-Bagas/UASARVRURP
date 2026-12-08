using CozyValley.Dialogue;
using UnityEngine;

namespace CozyValley.Companion
{
    public enum MomokaEyeExpression
    {
        Normal = 0,
        LookLeft = 1,
        LookRight = 2,
        Soft = 3,
        Closed = 4
    }

    public enum MomokaMouthExpression
    {
        ClosedSmile = 0,
        HappyOpen = 1,
        SmallO = 2,
        WideTalk = 3
    }

    /// <summary>
    /// Animates Momoka's sprite-sheet eyes and mouth UVs for talking lip-sync,
    /// natural blinking, glances, and activity-based expressions (running, dating, happy bursts).
    /// </summary>
    [RequireComponent(typeof(CompanionController))]
    public class CompanionExpressionController : MonoBehaviour
    {
        private static readonly int BaseMapStProp = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int SpeedParam = Animator.StringToHash("Speed");

        // Pixel-measured vertical UV offsets matching Momoka_Eyes.png and Momoka_Mouth.png
        private static readonly float[] EyeOffsetsY = { 0.000f, -0.197f, -0.396f, -0.597f, -0.785f };
        private static readonly float[] MouthOffsetsY = { 0.000f, -0.243f, -0.495f, -0.743f };

        private static readonly MomokaMouthExpression[] TalkCycle =
        {
            MomokaMouthExpression.SmallO,
            MomokaMouthExpression.HappyOpen,
            MomokaMouthExpression.WideTalk,
            MomokaMouthExpression.SmallO,
            MomokaMouthExpression.ClosedSmile,
            MomokaMouthExpression.HappyOpen
        };

        [Header("Mesh Renderers")]
        [SerializeField] private Renderer eyeRenderer;
        [SerializeField] private Renderer mouthRenderer;
        [SerializeField] private string companionNpcId = "momoka";

        [Header("Timing")]
        [SerializeField, Min(0.05f)] private float lipSyncStepSeconds = 0.11f;
        [SerializeField, Min(0.05f)] private float blinkDuration = 0.13f;
        [SerializeField, Min(0.5f)] private float minBlinkInterval = 2.6f;
        [SerializeField, Min(1f)] private float maxBlinkInterval = 5.2f;

        private CompanionController _controller;
        private Animator _animator;
        private Material _eyeMat;
        private Material _mouthMat;

        private MomokaEyeExpression _currentEye = (MomokaEyeExpression)(-1);
        private MomokaMouthExpression _currentMouth = (MomokaMouthExpression)(-1);

        private float _blinkTimer;
        private float _blinkRemaining;
        private float _glanceTimer;
        private float _glanceRemaining;
        private MomokaEyeExpression _glanceDirection = MomokaEyeExpression.LookLeft;

        private float _talkTimer;
        private int _talkIndex;
        private float _happyBurstTimer;

        private bool _manualOverride;
        private MomokaEyeExpression _manualEye;
        private MomokaMouthExpression _manualMouth;

        public MomokaEyeExpression CurrentEye => _currentEye;
        public MomokaMouthExpression CurrentMouth => _currentMouth;

        private void Awake()
        {
            _controller = GetComponent<CompanionController>();
            _animator = GetComponent<Animator>();
            ResolveRenderers();
            ResetTimers();
        }

        private void Start()
        {
            InitializeRuntimeMaterials();
            ApplyEye(MomokaEyeExpression.Normal);
            ApplyMouth(MomokaMouthExpression.ClosedSmile);
        }

        private void OnDestroy()
        {
            if (_eyeMat != null) Destroy(_eyeMat);
            if (_mouthMat != null) Destroy(_mouthMat);
        }

        private void ResolveRenderers()
        {
            if (eyeRenderer == null || mouthRenderer == null)
            {
                foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (eyeRenderer == null && smr.name == "Cube.006")
                        eyeRenderer = smr;
                    else if (mouthRenderer == null && smr.name == "Cube.007")
                        mouthRenderer = smr;
                }
            }
        }

        private void InitializeRuntimeMaterials()
        {
            if (eyeRenderer != null && _eyeMat == null)
                _eyeMat = eyeRenderer.material;
            if (mouthRenderer != null && _mouthMat == null)
                _mouthMat = mouthRenderer.material;
        }

        private void ResetTimers()
        {
            _blinkTimer = Random.Range(minBlinkInterval, maxBlinkInterval);
            _glanceTimer = Random.Range(3.5f, 7.5f);
        }

        public void TriggerHappyBurst(float duration = 1.6f)
        {
            _happyBurstTimer = Mathf.Max(_happyBurstTimer, duration);
        }

        public void SetManualExpression(MomokaEyeExpression eye, MomokaMouthExpression mouth)
        {
            _manualOverride = true;
            _manualEye = eye;
            _manualMouth = mouth;
            ApplyEye(eye);
            ApplyMouth(mouth);
        }

        public void ClearManualExpression()
        {
            _manualOverride = false;
        }

        private void Update()
        {
            if (_manualOverride)
            {
                ApplyEye(_manualEye);
                ApplyMouth(_manualMouth);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (_happyBurstTimer > 0f)
                _happyBurstTimer = Mathf.Max(0f, _happyBurstTimer - dt);

            UpdateBlinkAndGlanceTimers(dt);

            bool isMomokaDialogue = IsMomokaDialogueOpen(out DialogueUIController ui);
            if (isMomokaDialogue)
                UpdateDialogueExpression(ui, dt);
            else
                UpdateWorldActivityExpression();
        }

        private bool IsMomokaDialogueOpen(out DialogueUIController ui)
        {
            ui = DialogueUIController.Instance;
            if (ui == null || ui.CurrentState == DialogueUIController.State.Closed)
                return false;
            return ui.CurrentSpeakerNpcId == companionNpcId;
        }

        private void UpdateDialogueExpression(DialogueUIController ui, float dt)
        {
            bool isTyping = ui.CurrentState == DialogueUIController.State.Typing;
            Expression lineExpr = ui.CurrentSpeakerExpression;

            // Mouth: animate syllables while typing, settle cleanly afterward
            MomokaMouthExpression targetMouth;
            if (isTyping)
            {
                _talkTimer -= dt;
                if (_talkTimer <= 0f)
                {
                    _talkIndex = (_talkIndex + 1) % TalkCycle.Length;
                    _talkTimer = lipSyncStepSeconds * Random.Range(0.75f, 1.25f);
                }
                targetMouth = TalkCycle[_talkIndex];
            }
            else if (_happyBurstTimer > 0f || lineExpr == Expression.Blush || lineExpr == Expression.Happy)
            {
                targetMouth = _happyBurstTimer > 0f
                    ? MomokaMouthExpression.HappyOpen
                    : MomokaMouthExpression.ClosedSmile;
            }
            else if (lineExpr == Expression.Shocked)
            {
                targetMouth = MomokaMouthExpression.SmallO;
            }
            else
            {
                targetMouth = MomokaMouthExpression.ClosedSmile;
            }

            // Eyes: blink naturally, squint happily during bursts, or mirror Shocked
            MomokaEyeExpression targetEye;
            if (_blinkRemaining > 0f || (_happyBurstTimer > 0.35f && lineExpr == Expression.Blush))
            {
                targetEye = MomokaEyeExpression.Closed;
            }
            else if (lineExpr == Expression.Shocked)
            {
                targetEye = MomokaEyeExpression.Soft;
            }
            else if (_glanceRemaining > 0f && !isTyping)
            {
                targetEye = _glanceDirection;
            }
            else
            {
                targetEye = MomokaEyeExpression.Normal;
            }

            ApplyEye(targetEye);
            ApplyMouth(targetMouth);
        }

        private void UpdateWorldActivityExpression()
        {
            float speed = _animator != null ? _animator.GetFloat(SpeedParam) : 0f;
            CompanionMode mode = _controller != null ? _controller.Mode : CompanionMode.AtHome;

            MomokaMouthExpression targetMouth;
            MomokaEyeExpression targetEye = MomokaEyeExpression.Normal;

            if (_happyBurstTimer > 0f)
            {
                targetMouth = MomokaMouthExpression.HappyOpen;
                targetEye = _happyBurstTimer > 0.4f ? MomokaEyeExpression.Closed : MomokaEyeExpression.Normal;
            }
            else if (speed >= 3.2f)
            {
                // Excited / focused expression while jogging/running to keep up
                targetMouth = MomokaMouthExpression.HappyOpen;
                targetEye = _blinkRemaining > 0f ? MomokaEyeExpression.Closed : MomokaEyeExpression.Normal;
            }
            else if (mode == CompanionMode.OnDate)
            {
                targetMouth = speed > 0.4f ? MomokaMouthExpression.HappyOpen : MomokaMouthExpression.ClosedSmile;
                targetEye = _blinkRemaining > 0f
                    ? MomokaEyeExpression.Closed
                    : (_glanceRemaining > 0f ? _glanceDirection : MomokaEyeExpression.Normal);
            }
            else
            {
                targetMouth = MomokaMouthExpression.ClosedSmile;
                if (_blinkRemaining > 0f)
                    targetEye = MomokaEyeExpression.Closed;
                else if (_glanceRemaining > 0f)
                    targetEye = _glanceDirection;
            }

            ApplyEye(targetEye);
            ApplyMouth(targetMouth);
        }

        private void UpdateBlinkAndGlanceTimers(float dt)
        {
            if (_blinkRemaining > 0f)
            {
                _blinkRemaining -= dt;
            }
            else
            {
                _blinkTimer -= dt;
                if (_blinkTimer <= 0f)
                {
                    _blinkRemaining = blinkDuration;
                    _blinkTimer = Random.Range(minBlinkInterval, maxBlinkInterval);
                }
            }

            if (_glanceRemaining > 0f)
            {
                _glanceRemaining -= dt;
            }
            else
            {
                _glanceTimer -= dt;
                if (_glanceTimer <= 0f)
                {
                    _glanceDirection = Random.value < 0.5f ? MomokaEyeExpression.LookLeft : MomokaEyeExpression.LookRight;
                    _glanceRemaining = Random.Range(0.75f, 1.35f);
                    _glanceTimer = Random.Range(4.0f, 8.5f);
                }
            }
        }

        private void ApplyEye(MomokaEyeExpression expr)
        {
            if (_currentEye == expr) return;
            _currentEye = expr;
            InitializeRuntimeMaterials();
            if (_eyeMat == null) return;
            float offsetY = EyeOffsetsY[(int)expr];
            _eyeMat.mainTextureOffset = new Vector2(0f, offsetY);
            _eyeMat.SetVector(BaseMapStProp, new Vector4(1f, 1f, 0f, offsetY));
        }

        private void ApplyMouth(MomokaMouthExpression expr)
        {
            if (_currentMouth == expr) return;
            _currentMouth = expr;
            InitializeRuntimeMaterials();
            if (_mouthMat == null) return;
            float offsetY = MouthOffsetsY[(int)expr];
            _mouthMat.mainTextureOffset = new Vector2(0f, offsetY);
            _mouthMat.SetVector(BaseMapStProp, new Vector4(1f, 1f, 0f, offsetY));
        }
    }
}
