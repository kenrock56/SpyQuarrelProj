using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class SniperWeapon : MonoBehaviour
    {
        [SerializeField]private UIDocument _scopeDocument;
        
        private PlayerInputController _inputController;
        void Awake()
        {
            var controller = transform.root.GetComponentInChildren<PlayerInputController>();

            if (controller != null)
            {
                _inputController = controller;
                Debug.Log("Found PlayerInputController");
            }
            else
            {
                Debug.LogError("Could not find PlayerInputController");
            }
        }

        void Start()
        {
            if (_inputController != null)
            {
                SetupCallbacks();
            }
        }

        private void SetupCallbacks()
        {
            if (_inputController == null)return;

            _inputController.PlayerInputActions.Player.ADS.started += CheckAim;
            _inputController.PlayerInputActions.Player.ADS.performed += CheckAim;
            _inputController.PlayerInputActions.Player.ADS.canceled += CheckAim;
        }

        private void CheckAim(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                ToggleAim();
            }
        }

        private void ToggleAim()
        {
            _scopeDocument.enabled = !_scopeDocument.enabled;
        }
    }
}
