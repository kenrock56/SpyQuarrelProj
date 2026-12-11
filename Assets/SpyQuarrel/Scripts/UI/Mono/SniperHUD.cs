using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class SniperHUD : MonoBehaviour
    {
        private const string SpentBulletStyle = "bullet-image--spent";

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

            InitComponents();

            GetElements();

            DisableHUD();
        }

        private void OnDestroy()
        {
            if(_character == null)return;

            _character.OnAmmoUpdated -= UpdateHUD;
        }

        private void InitComponents()
        {
            if (_sniperWeapon == null)
            {
                _sniperWeapon = transform.root.GetComponentsInChildren<SniperWeapon>(true).FirstOrDefault();
            }

            //  fall back to root for now
            if (_sniperWeapon != null)
            {
                _character = _sniperWeapon.OwnerSniper;
            }

            if (_character == null)
            {
                _character = transform.root.GetComponentsInChildren<SniperCharacter>(true).FirstOrDefault();
            }

            if(_character == null)
            {
                Debug.LogError("[SniperHUD] No SniperCharacter found.", this);
                return;
            }

            _character.OnAmmoUpdated += UpdateHUD;
        }

        private void UpdateHUD(int prevAmmo, int newAmmo)
        {
            var images = new VisualElement[] { _bulletImageOne, _bulletImageTwo, _bulletImageThree };
            var finalAmmo = Mathf.Clamp(newAmmo, 0, images.Length);

            for (int i = 0; i < images.Length; i++)
            {
                if(images[i] == null)continue;

                var hasBullet = i < finalAmmo;
                images[i].SetEnabled(hasBullet);
                images[i].EnableInClassList(SpentBulletStyle, !hasBullet);
            }
        }

        private void GetElements()
        {
            if(_document == null)return;

            //find root element
            _root = _document.rootVisualElement;

            if(_root == null)return;

            _bulletImageOne = _root.Q<Image>("bullet-image-one");
            _bulletImageTwo = _root.Q<Image>("bullet-image-two");
            _bulletImageThree = _root.Q<Image>("bullet-image-three");
        }

        /// <summary>
        /// Disables HUD elements, should be called by the NetworkPlayer that doesnt own NetworkObject
        /// </summary>
        public void DisableHUD()
        {
            if(_root == null)return;

            _root.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// Enables HUD elements, should only be called by the owner NetworkObject/Player
        /// </summary>
        public void EnableHUD()
        {
            GetElements();

            if(_root == null)return;
            _root.style.display = DisplayStyle.Flex;

            if(_character == null)return;
            UpdateHUD(0, _character.SniperAmmo);
        }
    }
}
