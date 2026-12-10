using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpyQuarrelRuntime
{
    public class WorldSpaceInteractController : MonoBehaviour
    {

        private GameObject _rootObject;
        
        [SerializeField]private bool _isActive;
        private Canvas _canvas;
        [SerializeField]private Image _mainImage;
        [SerializeField]private TMP_Text _interactText;
        [SerializeField]private Image _fillBackgroundImage;


        void Awake()
        {
            _rootObject = transform.root.gameObject;
            _canvas = GetComponentsInChildren<Canvas>().First();

            if (_canvas == null)
            {
                Debug.LogError("Canvas not found");
            }
            else
            {
                Debug.Log("Found Canvas");
            }
        }

        void Update()
        {
            _isActive = _rootObject.activeInHierarchy;
        }

        public void UpdateProgress(float progress)
        {
            if(!_isActive)return;
            if(_fillBackgroundImage == null)return;
            
            _fillBackgroundImage.fillAmount = progress;
        }
    }
}
