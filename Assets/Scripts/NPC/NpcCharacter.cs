using CozyValley.Interaction;
using CozyValley.Economy;
using CozyValley.UI;
using UnityEngine;

namespace CozyValley.NPC
{
    public class NpcCharacter : MonoBehaviour, IInteractable
    {
        [Header("NPC References")]
        [SerializeField] private NpcDefinition definition;
        [SerializeField] private ShopInteractable linkedShop;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform nameplateRoot;

        [Header("Idle Animation & Facing")]
        [SerializeField, Min(0.5f)] private float facePlayerDistance = 6f;
        [SerializeField, Min(0.5f)] private float turnSpeed = 5f;
        [SerializeField] private float bobSpeed = 2.0f;
        [SerializeField] private float bobAmplitude = 0.025f;

        private Vector3 _visualBaseLocalPos;
        private Quaternion _baseRotation;
        private Transform _playerTransform;
        private Camera _mainCamera;
        private float _bobOffsetPhase;

        public NpcDefinition Definition => definition;

        public string InteractionPrompt => definition != null
            ? $"[E] Talk to {definition.displayName} ({definition.roleTitle})"
            : "[E] Talk";

        private void Awake()
        {
            _baseRotation = transform.rotation;
            if (visualRoot != null)
                _visualBaseLocalPos = visualRoot.localPosition;
            _bobOffsetPhase = Mathf.Abs(transform.position.x * 0.37f + transform.position.z * 0.23f);
        }

        private void Start()
        {
            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo == null)
                playerGo = GameObject.Find("Player");
            if (playerGo != null)
                _playerTransform = playerGo.transform;

            _mainCamera = Camera.main;
        }

        private void Update()
        {
            if (visualRoot != null)
            {
                float yOff = Mathf.Sin(Time.time * bobSpeed + _bobOffsetPhase) * bobAmplitude;
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, yOff, 0f);
            }

            Quaternion targetRot = _baseRotation;
            if (_playerTransform != null)
            {
                Vector3 toPlayer = _playerTransform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.04f && toPlayer.sqrMagnitude <= facePlayerDistance * facePlayerDistance)
                    targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);

            if (nameplateRoot != null)
            {
                if (_mainCamera == null)
                    _mainCamera = Camera.main;
                if (_mainCamera != null)
                    nameplateRoot.rotation = Quaternion.LookRotation(nameplateRoot.position - _mainCamera.transform.position, Vector3.up);
            }
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            NpcDialogueUI ui = NpcDialogueUI.Instance;
            return ui == null || !ui.IsOpen;
        }

        public void Interact(PlayerInteractor interactor)
        {
            NpcDialogueUI ui = NpcDialogueUI.Instance;
            if (ui == null)
            {
                if (interactor != null && interactor.EconomyAndStamina != null)
                    interactor.EconomyAndStamina.Notify("Dialogue UI is unavailable.");
                return;
            }

            ui.Open(definition, linkedShop);
        }
    }
}
