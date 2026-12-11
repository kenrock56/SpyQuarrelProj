using System.Linq;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    public class DualRenderScope : MonoBehaviour
    {
        private const string DualRenderTag = "DualRender";
        private const string DualRenderName = "DualRender";

        [SerializeField]private RenderTexture _renderTexture;
        [SerializeField]private Camera _camera;


        void Awake()
        {
            if (_camera == null)
            {
                var cams = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);

                //Prefer the tag, then fall back to the object name
                var finalCam = cams.FirstOrDefault(cam => cam.CompareTag(DualRenderTag));

                if (finalCam == null)
                {
                    finalCam = cams.FirstOrDefault(cam => cam.name == DualRenderName);
                }

                if (finalCam != null)
                {
                    _camera = finalCam;
                    Debug.Log("Camera found");
                }
                else
                {
                    //Dont fall back to the main camera, its target texture would black out the players view
                    Debug.LogError($"[DualRenderScope] No camera tagged or named '{DualRenderTag}' found.", this);
                }
            }
        }

        void Start()
        {
            //_renderTexture = new RenderTexture(Screen.width, Screen.height, 24);
            if(_camera == null)return;
            if(_renderTexture == null)return;

            _camera.targetTexture = _renderTexture;
        }
    }
}
