using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UIElements;
using WebSocketSharp;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class ServerDisplay : UxmlView
    {
        protected override string AssetPath => "ServerDisplayButton";

        private ISessionInfo _sessionInfo;
        
        private Image _image;

        private Label _label1;
        private Label _label2;
        private Label _label3;

        protected override void OnInitialize()
        {
            style.width = Length.Percent(100);
            style.height = Length.Percent(100);

            InitElements();
            RegisterCallbacks();
        }

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q<VisualElement>("root");
        }

        private void InitElements()
        {
            _image = GetElement<Image>("profile-image");

            _label1 = GetElement<Label>("label-one");
            _label2 = GetElement<Label>("label-two");
            _label3 = GetElement<Label>("label-three");
        }

        public void SetData(string one, string two, string three)
        {
            if (_label1 != null) _label1.text = one;
            if (_label2 != null) _label2.text = two;
            if (_label3 != null) _label3.text = three;
        }

        public void SetServerInfo(ISessionInfo sessionInfo)
        {
            if(sessionInfo == null)return;
            
            _sessionInfo = sessionInfo;
            
            var code = sessionInfo.Id;

            if (string.IsNullOrEmpty(code))
            {
                Debug.LogError("ServerInfo.Id is null or empty");
                return;
            }

            string sessionName = $"Session Name {sessionInfo.Name}";
            string sessionCount = (sessionInfo.AvailableSlots).ToString();
            
            SetData(code, sessionName, sessionCount);
        }

        private void RegisterCallbacks()
        {
            _image?.RegisterCallback<ClickEvent>(OnImageClicked);
            _rootElement.RegisterCallback<ClickEvent>(OnElementClick);
        }

        private void OnElementClick(ClickEvent evt)
        {
            if (!Application.isPlaying)return;
            if(_sessionInfo == null)return;
            if(!SessionManager.HasInstance)return;
            
            SessionManager.Instance.JoinSessionById(_sessionInfo.Id);
        }

        private void OnImageClicked(ClickEvent evt)
        {
            SetData($"Help[{Time.time}]", $"Help2[{Time.time}]", $"Help3[{Time.time}]");
        }

        public async Awaitable<bool> WaitForInit(float timeout = 2f, CancellationToken token = default)
        {
            float timeElapsed = 0;
            float maxTime = timeout;

            while (!IsInitialized)
            {
                if (timeElapsed >= maxTime)
                {
                    Debug.LogError("Cannot Initialize ServerDisplay");
                    return false;
                }

                timeElapsed += Time.deltaTime;
                await Awaitable.NextFrameAsync(token);
            }

            return true;
        }
    }
}
