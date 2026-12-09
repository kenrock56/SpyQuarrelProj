using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class OptionsPageElement : MenuPageView

    { 
        public override MenuPages MenuPageDefinition => MenuPages.PlayOptions;
        
        protected override string AssetPath => "PlayOptionMenu";

        private VisualElement _buttonContainer;
        
        private OptionCardElement _startHostButton;
        private OptionCardElement _startClientButton;
        
        private OptionCardElement _createSessionButton;
        private OptionCardElement _startServerButton;
        
        private OptionCardElement _serverSearchButton;
        
        private Button _backButton;
        
        
        protected override void OnInitialize()
        {
            GetElements();

            if (_buttonContainer != null)
            {
                
                
                _startHostButton = new OptionCardElement("Start Host", "Start a game as host", Texture2D.blackTexture);
                _startClientButton = new OptionCardElement("Start Client", "Start game as a Client", Texture2D.blackTexture);
                _createSessionButton = new OptionCardElement("Create Session", "Create a Session", Texture2D.blackTexture);
                _startServerButton = new OptionCardElement("Quick Join", "Start a Server /// Quick Join for now", Texture2D.blackTexture);
                _serverSearchButton = new OptionCardElement("Server Search", "Quick Join for a server", Texture2D.blackTexture);
                
                _startHostButton.OnClick += StartHost;
                _startClientButton.OnClick += StartClient;
                _createSessionButton.OnClick += StartSession;
                _startServerButton.OnClick += QuickJoinSession;
                _serverSearchButton.OnClick += OpenServerSearch;
                
                //_buttonContainer.Add(_startHostButton);
                //_buttonContainer.Add(_startClientButton);
                _buttonContainer.Add(_createSessionButton);
                _buttonContainer.Add(_startServerButton);
                _buttonContainer.Add(_serverSearchButton);
            }

            _backButton.RegisterCallback<ClickEvent>(OnBackButtonClicked);

            if (Application.isPlaying && NetworkManager.Singleton is not null)
            {
                NetworkManager.Singleton.OnConnectionEvent += OnConnection;
            }
            //_startHostButton = new OptionCardElement();
        }

        private void OnBackButtonClicked(ClickEvent evt)
        {
            MainUIController?.SwitchPage(MenuPages.StartMenu);
        }

        private void OpenServerSearch()
        {
            MainUIController.SwitchPage(MenuPages.ServerSelect);
        }


        private void StartClient()
        {
            if(!Application.isPlaying)return;
            if(NetworkManager.Singleton == null)return;
            
            Hide();
            
            if (NetworkManager.Singleton.StartClient())
            {
                
            }
            else
            {
                NetworkManager.Singleton.Shutdown();
                Show();
            }
        }

        private void OnConnection(NetworkManager netman, ConnectionEventData connectionEventData)
        {
            var success = connectionEventData.EventType == ConnectionEvent.ClientConnected && connectionEventData.ClientId == NetworkManager.Singleton.LocalClientId; ;

            if (success)
            {
                MainUIController.SwitchPage(MenuPages.RoleSelect);
            }
        }

        private void StartHost()
        {
            if(!Application.isPlaying)return;
            if(NetworkManager.Singleton == null)return;
            
            Hide();
            
            if (NetworkManager.Singleton.StartHost())
            {
                
            }
            else
            {
                Show();
            }
            
        }
        
        private void StartSession()
        {
            if(!Application.isPlaying)return;
            if(NetworkManager.Singleton == null)return;
            
            SessionManager.Instance.StartSessionAsHost();
        }
        
        private void QuickJoinSession()
        {
            if(!Application.isPlaying)return;
            if(NetworkManager.Singleton == null)return;
            
            SessionManager.Instance.QuickJoinSession();
        }

        private void GetElements()
        {
            _backButton = _rootElement.Q<Button>("back-button");
            _buttonContainer = _rootElement.Q<VisualElement>("button-container");
        }

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q("root");
        }

        protected override void OnDispose()
        {
            if(_startHostButton != null) 
                _startHostButton.OnClick -= StartHost;
            if(_startClientButton != null)
                _startClientButton.OnClick -= StartClient;
            
            if (Application.isPlaying && NetworkManager.Singleton is not null)
            {
                NetworkManager.Singleton.OnConnectionEvent += OnConnection;
            }
        }
    }
}
