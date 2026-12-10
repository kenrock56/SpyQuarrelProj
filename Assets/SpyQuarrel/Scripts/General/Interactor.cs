using System;
using System.Linq;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    public class Interactor : MonoBehaviour
    {
        [field: SerializeField] public PlayerRole PlayerRole { get; private set; }
        [field: SerializeField] public Component Owner { get; private set; }

        public event Action<IInteractable> OnInteractableChanged;
        public event Action<IInteractable, float> OnHoldProgressChanged;

        public IInteractable CurrentInteractable => _currentInteractable;

        public float HoldProgress { get; private set; }

        public bool IsHoldingInteraction =>
            _holdInteractable != null &&
            InteractHeld &&
            !_holdInteractionCompleted;

        [Header("World Space Interaction UI")]
        [SerializeField] private GameObject _worldSpaceInteractPrefab;
        [SerializeField] private GameObject _worldSpaceInteractInstance;
        private WorldSpaceInteractController _worldSpaceInteractController;

        [Header("Interaction")]
        [SerializeField] private bool _canInteract = true;
        [SerializeField] private float _interactRange = 10f;
        [SerializeField] private PlayerInputController _inputController;

        public Vector3 InteractStartPos => _startPos;
        public Vector3 InteractEndPos => _endPos;

        private IInteractable _currentInteractable;
        private IInteractable _holdInteractable;

        private Collider _currentCollider;
        private Collider _holdCollider;

        private Vector3 _startPos;
        private Vector3 _endPos;

        private float _holdTimer;
        private bool _holdInteractionCompleted;

        private bool InteractPress =>
            _inputController &&
            _inputController.InteractPressed;

        private bool InteractHeld =>
            _inputController &&
            _inputController.InteractHeld;

        private Transform _cameraTransform;

        private void Awake()
        {
            if (!Owner)
            {
                Owner = transform.root;
            }

            if (Owner.TryGetComponent(out Player player))
            {
                switch (player)
                {
                    case SpyCharacter:
                        PlayerRole = PlayerRole.Spy;
                        break;

                    case SniperCharacter:
                        PlayerRole = PlayerRole.Sniper;
                        break;

                    default:
                        PlayerRole = PlayerRole.None;
                        break;
                }
            }

            if (!_inputController)
            {
                _inputController = GetComponent<PlayerInputController>();
            }

            PlayerCamera playerCamera =
                Owner.GetComponentInChildren<PlayerCamera>();

            if (playerCamera)
            {
                _cameraTransform = playerCamera.transform;
            }
            else if (Camera.main)
            {
                _cameraTransform = Camera.main.transform;
            }

            BuildWorldSpaceUI();
        }

        public void BuildWorldSpaceUI()
        {
            if (_worldSpaceInteractInstance)
            {
                Destroy(_worldSpaceInteractInstance);
            }

            if (!_worldSpaceInteractPrefab)
            {
                Debug.LogWarning(
                    "[Interactor] No world-space interaction prefab assigned.",
                    this);

                return;
            }

            _worldSpaceInteractInstance =
                Instantiate(_worldSpaceInteractPrefab);
            
            _worldSpaceInteractController = _worldSpaceInteractInstance.GetComponentsInChildren<WorldSpaceInteractController>().First();

            if (!_worldSpaceInteractController)
            {
                Debug.LogWarning("Cannot find world-space interaction controller component.");
            }
            else
            {
                Debug.Log("World-space interaction controller component found.");
            }
            
            _worldSpaceInteractInstance.SetActive(false);
        }

        private void Update()
        {
            if (!_cameraTransform ||
                !_inputController ||
                !_canInteract)
            {
                _startPos = Vector3.zero;
                _endPos = Vector3.zero;

                ClearInteractable();
                return;
            }

            // Keeps hover / prompt state in sync with where we are looking.
            UpdateInteractable();

            _currentInteractable?.OnInteractHover(this);

            // Only start new interactions when no hold is in progress.
            if (_holdInteractable == null && _currentInteractable != null)
            {
                HandleInteraction();
            }

            // An active hold keeps progressing even if we are no longer looking at it.
            if (_holdInteractable != null)
            {
                UpdateActiveHold();
            }
        }

        private void LateUpdate()
        {
            UpdateWorldSpaceUI();
        }

        private void UpdateInteractable()
        {
            _startPos = _cameraTransform.position;

            _endPos =
                _startPos +
                _cameraTransform.forward * _interactRange;

            IInteractable hitInteractable = null;
            Collider hitCollider = null;

            if (Physics.Raycast(
                    _startPos,
                    _cameraTransform.forward,
                    out RaycastHit interactHit,
                    _interactRange))
            {
                _endPos = interactHit.point;

                IInteractable hitInt =
                    interactHit.collider
                        .GetComponentInParent<IInteractable>();

                if (CanInteractWithRole(hitInt))
                {
                    hitInteractable = hitInt;
                    hitCollider = interactHit.collider;
                }
            }

            _currentCollider = hitCollider;

            if (hitInteractable == _currentInteractable)
            {
                return;
            }

            // Looking at something else does NOT cancel an active hold.
            _currentInteractable?.OnInteractExit(this);

            SetInteractable(hitInteractable);

            _currentInteractable?.OnInteractEnter(this);
        }

        private bool CanInteractWithRole(
            IInteractable interactable)
        {
            if (interactable == null)
            {
                return false;
            }

            return
                interactable.RequiredRole == PlayerRole.None ||
                interactable.RequiredRole == PlayerRole;
        }

        private void UpdateWorldSpaceUI()
        {
            if (!_worldSpaceInteractInstance)
            {
                return;
            }

            // while interacting, keep the ui on even when looking away
            IInteractable uiTarget =
                _holdInteractable != null && !_holdInteractionCompleted
                    ? _holdInteractable
                    : _currentInteractable;

            if (uiTarget == null ||
                !uiTarget.IsWorldSpaceUI)
            {
                HideWorldSpaceUI();
                return;
            }

            Transform anchor =
                GetWorldSpaceUIAnchor(uiTarget);

            if (!anchor)
            {
                HideWorldSpaceUI();
                return;
            }

            if (!_worldSpaceInteractInstance.activeSelf)
            {
                _worldSpaceInteractInstance.SetActive(true);
            }

            _worldSpaceInteractInstance.transform.position =
                anchor.position;
        }

        private Transform GetWorldSpaceUIAnchor(
            IInteractable interactable)
        {
            if (interactable == null)
            {
                return null;
            }

            if (interactable.UIAnchorPoint)
            {
                return interactable.UIAnchorPoint;
            }

            if (interactable is Component component)
            {
                return component.transform;
            }

            return null;
        }

        private void HideWorldSpaceUI()
        {
            if (_worldSpaceInteractInstance &&
                _worldSpaceInteractInstance.activeSelf)
            {
                _worldSpaceInteractInstance.SetActive(false);
            }
        }

        // Called only when no hold is active and we are looking at an interactable.
        private void HandleInteraction()
        {
            if (!_currentInteractable.IsInteractable)
            {
                return;
            }

            if (!CanInteractWithRole(_currentInteractable))
            {
                return;
            }

            if (!_currentInteractable.HoldInteraction)
            {
                if (InteractPress)
                {
                    _currentInteractable.Interact(this);
                }

                return;
            }

            if (InteractPress)
            {
                BeginHoldInteraction(_currentInteractable);
            }
        }

        // Progresses the active hold. Stops only when the button is released,
        // the target goes out of range, or the target becomes invalid.
        private void UpdateActiveHold()
        {
            if (!InteractHeld || !IsHoldTargetValid())
            {
                ResetHoldInteraction();
                return;
            }

            if (_holdInteractionCompleted)
            {
                return;
            }

            float holdDuration = Mathf.Max(0f, _holdInteractable.HoldInteractionTime);

            if (holdDuration <= 0f)
            {
                CompleteHoldInteraction();
                return;
            }

            _holdTimer += Time.deltaTime;

            HoldProgress = Mathf.Clamp01(_holdTimer / holdDuration);
            
            _worldSpaceInteractController.UpdateProgress(HoldProgress);

            OnHoldProgressChanged?.Invoke(_holdInteractable, HoldProgress);

            if (_holdTimer >= holdDuration)
            {
                CompleteHoldInteraction();
            }
        }

        private bool IsHoldTargetValid()
        {
            // Destroyed Unity object behind the interface.
            if (_holdInteractable is Component component && !component)
            {
                return false;
            }

            if (!_holdInteractable.IsInteractable)
            {
                return false;
            }

            return IsHoldTargetInRange();
        }

        private bool IsHoldTargetInRange()
        {
            Vector3 origin = _cameraTransform.position;
            Vector3 target;

            if (_holdCollider)
            {
                
                target = _holdCollider.bounds.ClosestPoint(origin);
            }
            else if (_holdInteractable is Component component && component)
            {
                target = component.transform.position;
            }
            else
            {
                return false;
            }

            return (target - origin).sqrMagnitude <= _interactRange * _interactRange;
        }

        private void BeginHoldInteraction(IInteractable interactable)
        {
            ResetHoldInteraction();

            _holdInteractable = interactable;
            _holdCollider = _currentCollider;

            _holdTimer = 0f;

            HoldProgress = 0f;

            _holdInteractionCompleted = false;

            OnHoldProgressChanged?.Invoke(_holdInteractable, HoldProgress);
        }

        private void CompleteHoldInteraction()
        {
            if (_holdInteractable == null || _holdInteractionCompleted)
            {
                return;
            }

            _holdInteractionCompleted = true;

            HoldProgress = 1f;

            OnHoldProgressChanged?.Invoke(_holdInteractable, HoldProgress);

            _holdInteractable.Interact(this);
        }

        private void ResetHoldInteraction()
        {
            if (_holdInteractable == null && HoldProgress <= 0f && !_holdInteractionCompleted)
            {
                return;
            }

            IInteractable previousInteractable = _holdInteractable;

            _holdInteractable = null;
            _holdCollider = null;

            _holdTimer = 0f;

            HoldProgress = 0f;
            
            _worldSpaceInteractController.UpdateProgress(1f);

            _holdInteractionCompleted = false;

            if (previousInteractable != null)
            {
                OnHoldProgressChanged?.Invoke(
                    previousInteractable,
                    HoldProgress);
            }
        }

        private void ClearInteractable()
        {
            ResetHoldInteraction();

            if (_currentInteractable == null)
            {
                HideWorldSpaceUI();
                return;
            }

            _currentInteractable.OnInteractExit(this);

            SetInteractable(null);

            HideWorldSpaceUI();
        }

        private void SetInteractable(IInteractable interactable)
        {
            if (_currentInteractable == interactable)
            {
                return;
            }

            _currentInteractable = interactable;

            OnInteractableChanged?.Invoke(
                _currentInteractable);
        }

        private void OnDisable()
        {
            ClearInteractable();

            _startPos = Vector3.zero;
            _endPos = Vector3.zero;

            HideWorldSpaceUI();
        }

        private void OnDestroy()
        {
            if (_worldSpaceInteractInstance)
            {
                Destroy(_worldSpaceInteractInstance);
            }
        }
    }
}