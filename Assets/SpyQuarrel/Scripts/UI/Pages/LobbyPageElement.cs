using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Shown to everyone after connecting. Only the host can flip the role switch
    /// (the other player is always the opposite role) and start the game.
    /// </summary>
    [UxmlElement]
    public partial class LobbyPageElement : MenuPageView
    {
        protected override string AssetPath => "LobbyPage";
        public override MenuPages MenuPageDefinition => MenuPages.Lobby;

        private const string HiddenStyle = "lobby-button--hidden";
        private const string HostMessage = "Start the game when everyone is in";
        private const string WaitingMessage = "Waiting for the host to start the game...";

        private const string SpySwitchStyle = "role-switch--spy";
        private const string ActiveRoleStyle = "role-label--active";

        private Label _playerCountLabel;
        private Label _statusLabel;
        private Button _startButton;
        private Button _leaveButton;

        private VisualElement _roleSwitch;
        private Label _sniperRoleLabel;
        private Label _spyRoleLabel;

        private bool _isListening;
        private bool _isLeaving;

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

        protected override void OnInitialize()
        {
            InitElements();
            RegisterCallbacks();
        }

        private void InitElements()
        {
            _playerCountLabel = GetElement<Label>("player-count-label");
            _statusLabel = GetElement<Label>("status-label");
            _startButton = GetElement<Button>("start-game-button");
            _leaveButton = GetElement<Button>("leave-button");

            _roleSwitch = GetElement<VisualElement>("role-switch");
            _sniperRoleLabel = GetElement<Label>("sniper-role-label");
            _spyRoleLabel = GetElement<Label>("spy-role-label");
        }

        private void RegisterCallbacks()
        {
            if (_startButton != null)
                _startButton.clicked += OnStartClicked;
            if (_leaveButton != null)
                _leaveButton.clicked += OnLeaveClicked;

            _roleSwitch?.RegisterCallback<ClickEvent>(OnRoleSwitchClicked);
        }

        public override void OnElementOpen()
        {
            base.OnElementOpen();

            _isLeaving = false;

            ListenForGameState();
            RefreshView();

            // Joined after the host already started, the server spawns us straight in
            if (GameNetworkManager.HasInstance && GameNetworkManager.Instance.IsSpawned && GameNetworkManager.Instance.IsGameRunning)
            {
                Hide();
            }
        }

        private void ListenForGameState()
        {
            if(_isListening)return;
            if(!Application.isPlaying || !GameNetworkManager.HasInstance || NetworkManager.Singleton == null)return;

            GameNetworkManager.Instance.OnGameStateChanged += OnGameStateChanged;
            GameNetworkManager.Instance.OnConnectedPlayersChanged += OnConnectedPlayersChanged;
            GameNetworkManager.Instance.OnHostRoleChanged += OnHostRoleChanged;
            NetworkManager.Singleton.OnClientStopped += OnClientStopped;

            _isListening = true;
        }

        private void StopListening()
        {
            if(!_isListening)return;

            if (GameNetworkManager.HasInstance)
            {
                GameNetworkManager.Instance.OnGameStateChanged -= OnGameStateChanged;
                GameNetworkManager.Instance.OnConnectedPlayersChanged -= OnConnectedPlayersChanged;
                GameNetworkManager.Instance.OnHostRoleChanged -= OnHostRoleChanged;
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientStopped -= OnClientStopped;
            }

            _isListening = false;
        }

        private void RefreshView()
        {
            int players = GameNetworkManager.HasInstance ? GameNetworkManager.Instance.ConnectedPlayers : 0;
            OnConnectedPlayersChanged(players);

            _startButton?.EnableInClassList(HiddenStyle, !IsHost);
            _startButton?.SetEnabled(true);

            if (_statusLabel != null)
                _statusLabel.text = IsHost ? HostMessage : WaitingMessage;

            UpdateRoleSwitch();
        }

        private void UpdateRoleSwitch()
        {
            if(_roleSwitch == null)return;

            // Shows this player's own role, so the client sees the opposite of the host
            var role = GameNetworkManager.HasInstance ? GameNetworkManager.Instance.LocalRole : PlayerRole.Sniper;
            bool isSpy = role == PlayerRole.Spy;

            _roleSwitch.EnableInClassList(SpySwitchStyle, isSpy);
            _roleSwitch.SetEnabled(IsHost);

            _sniperRoleLabel?.EnableInClassList(ActiveRoleStyle, !isSpy);
            _spyRoleLabel?.EnableInClassList(ActiveRoleStyle, isSpy);
        }

        private void OnRoleSwitchClicked(ClickEvent evt)
        {
            if(!Application.isPlaying || !IsHost)return;
            if(!GameNetworkManager.HasInstance)return;

            GameNetworkManager.Instance.ToggleHostRole();
        }

        private void OnHostRoleChanged(PlayerRole hostRole)
        {
            UpdateRoleSwitch();
        }

        private bool IsOpen()
        {
            return style.display.value != DisplayStyle.None;
        }

        private void OnGameStateChanged(GameState state)
        {
            if(state != GameState.Playing)return;
            if(!IsOpen())return;

            // Roles come from the lobby, players are spawned by the server so just get out of the way
            Hide();
        }

        private void OnConnectedPlayersChanged(int players)
        {
            if (_playerCountLabel != null)
                _playerCountLabel.text = $"Players: {Mathf.Max(players, 1)}";
        }

        private void OnStartClicked()
        {
            if(!Application.isPlaying || !IsHost)return;
            if(!GameNetworkManager.HasInstance)return;

            // Stop double clicks while the state change goes out
            _startButton?.SetEnabled(false);

            GameNetworkManager.Instance.StartGame();
        }

        private async void OnLeaveClicked()
        {
            if(!Application.isPlaying || _isLeaving)return;

            _isLeaving = true;
            _leaveButton?.SetEnabled(false);

            try
            {
                if (SessionManager.HasInstance && SessionManager.Instance.CurrentSession != null)
                {
                    await SessionManager.Instance.LeaveSession();
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            _leaveButton?.SetEnabled(true);
            MainUIController?.SwitchPage(MenuPages.StartMenu);
        }

        private void OnClientStopped(bool wasHost)
        {
            // Host left or the connection dropped, back to the start menu
            StopListening();
            _isLeaving = false;
            _leaveButton?.SetEnabled(true);

            MainUIController?.SwitchPage(MenuPages.StartMenu);
        }

        protected override void OnDispose()
        {
            if (_startButton != null)
                _startButton.clicked -= OnStartClicked;
            if (_leaveButton != null)
                _leaveButton.clicked -= OnLeaveClicked;

            _roleSwitch?.UnregisterCallback<ClickEvent>(OnRoleSwitchClicked);

            StopListening();
        }
    }
}
