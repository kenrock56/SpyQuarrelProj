using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class SniperWeapon : MonoBehaviour
    {
        [SerializeField]private UIDocument _scopeDocument;

        private PlayerInputController _inputController;
        public SniperCharacter OwnerSniper => _ownerSniper;
        [SerializeField]private SniperCharacter _ownerSniper;

        private bool _callbacksRegistered;

        void Awake()
        {
            var controller = transform.root.GetComponentInChildren<PlayerInputController>(true);

            if (controller != null)
            {
                _inputController = controller;
                Debug.Log("Found PlayerInputController");
            }
            else
            {
                Debug.LogError("Could not find PlayerInputController");
            }

            //Find the owner in Awake so the HUD can read it before Start
            if (_ownerSniper == null)
            {
                _ownerSniper = transform.root.GetComponentsInChildren<SniperCharacter>(true).FirstOrDefault();
            }
        }

        void Start()
        {
            if (_inputController != null)
            {
                SetupCallbacks();
            }
        }

        private void OnDestroy()
        {
            RemoveCallbacks();
        }

        private void SetupCallbacks()
        {
            if (_inputController == null || _callbacksRegistered)return;

            _inputController.PlayerInputActions.Player.ADS.started += CheckAim;
            _inputController.PlayerInputActions.Player.ADS.performed += CheckAim;
            _inputController.PlayerInputActions.Player.ADS.canceled += CheckAim;

            _inputController.PlayerInputActions.Player.Attack.started += CheckShot;

            _callbacksRegistered = true;
        }

        private void RemoveCallbacks()
        {
            if (_inputController == null || !_callbacksRegistered)return;

            _inputController.PlayerInputActions.Player.ADS.started -= CheckAim;
            _inputController.PlayerInputActions.Player.ADS.performed -= CheckAim;
            _inputController.PlayerInputActions.Player.ADS.canceled -= CheckAim;

            _inputController.PlayerInputActions.Player.Attack.started -= CheckShot;

            _callbacksRegistered = false;
        }

        private void CheckAim(InputAction.CallbackContext context)
        {
            if (context.performed)
            {
                ToggleAim();
            }
        }

        private void CheckShot(InputAction.CallbackContext context)
        {
            Debug.Log("Sniper: Check Shot");
            if (context.started)
            {
                TriggerShot();
            }
        }


        private void ToggleAim()
        {
            if(_scopeDocument == null)return;

            //No scoping in while blind, closing the scope is always allowed
            bool isMatchLive = GameNetworkManager.HasInstance && GameNetworkManager.Instance.IsMatchLive;
            if(!_scopeDocument.enabled && !isMatchLive)return;

            _scopeDocument.enabled = !_scopeDocument.enabled;
        }

        private void TriggerShot()
        {
            Debug.Log("Sniper TriggerShot called");
            if (_ownerSniper == null)
            {
                Debug.LogError("Sniper: No Owned Sniper");
                return;
            }
            _ownerSniper.Shoot();
        }
    }
}
