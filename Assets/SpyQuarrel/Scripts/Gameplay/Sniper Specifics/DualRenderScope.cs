using System.Linq;
using UnityEngine;

namespace SpyQuarrelRuntime
{
    public class DualRenderScope : MonoBehaviour
    {
        [SerializeField]private RenderTexture _renderTexture;
        [SerializeField]private Camera _camera;


        void Awake()
        {
            if (_camera == null)
            {
                var cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);

                var finalCam = cams.First(cam => cam.CompareTag("DualRender"));

                if (finalCam != null)
                {
                    _camera = finalCam;
                    Debug.Log("Camera found");
                }
                else
                {
                    _camera = Camera.main;
                    Debug.Log("Camera not found");
                }
            }
        }

        void Start()
        {
            //_renderTexture = new RenderTexture(Screen.width, Screen.height, 24);
            if (_camera != null)
            {
                _camera.targetTexture = _renderTexture;
            }
        }
    }
}
