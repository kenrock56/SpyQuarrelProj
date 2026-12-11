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
            if (_ownerSniper == null)
            {
                _ownerSniper = transform.root.GetComponentsInChildren<SniperCharacter>().First();
            }
            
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
            
            _inputController.PlayerInputActions.Player.Attack.started += CheckShot;
            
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
            Debug.Log($"Sniper: Context {context.ToString()}");
            if (context.performed || context.started)
            {
                TriggerShot();
            }
        }
        
        
        private void ToggleAim()
        {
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
