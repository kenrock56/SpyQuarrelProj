using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class SniperHUD : MonoBehaviour
    {
        private UIDocument _document;

        private VisualElement _root;
        
        private Image _bulletImageOne;
        private Image _bulletImageTwo;
        private Image _bulletImageThree;

        [SerializeField]private SniperWeapon _sniperWeapon;
        private SniperCharacter _character;
        
        void Awake()
        {
            if(!TryGetComponent(out _document))return;
            
            _root = _document.rootVisualElement;

            InitComponents();
            
            GetElements();
            
            DisableHUD();
        }

        private void InitComponents()
        {
            if (_sniperWeapon == null)
            {
                _sniperWeapon = transform.root.GetComponentsInChildren<SniperWeapon>().FirstOrDefault();
            }
            if(_sniperWeapon == null)return;

            _character = _sniperWeapon.OwnerSniper;
            
            if(_character == null)return;

            _character.OnAmmoUpdated += UpdateHUD;
        }

        private void UpdateHUD(int prevAmmo, int newAmmo)
        {
            var images = new VisualElement[] { _bulletImageOne, _bulletImageTwo, _bulletImageThree };
            var finalAmmo = Mathf.Clamp(newAmmo, 0, images.Length);

            for (int i = 0; i < images.Length; i++)
            {
                images[i].SetEnabled(i < finalAmmo);
            }
        }

        private void GetElements()
        {
            if(_root == null)return;
            
            _bulletImageOne = _root.Q<Image>("bullet-image-one");
            _bulletImageTwo = _root.Q<Image>("bullet-image-two");
            _bulletImageThree = _root.Q<Image>("bullet-image-three");
        }

        public void DisableHUD()
        {
            if(_root == null)return;
            
            _root.style.display = DisplayStyle.None;
        }

        public void EnableHUD()
        {
            if(_root == null)return;
            _root.style.display = DisplayStyle.Flex;
            UpdateHUD(0, _character.SniperAmmo);
        }
    }
}
