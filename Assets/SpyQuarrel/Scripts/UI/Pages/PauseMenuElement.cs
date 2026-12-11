using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    
    [UxmlElement]
    public partial class PauseMenuElement : MenuPageView
    {
        protected override string AssetPath => "PauseMenu";
        public override MenuPages MenuPageDefinition => MenuPages.PauseMenu;

        private const string HiddenStyle = "pause-button--hidden";

        private Button _resumeButton;
        private Button _leaveButton;
        private Button _endGameButton;

        private InputAction _pauseAction;
        private bool _isLeaving;

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

        protected override void OnInitialize()
        {
            InitElements();
            RegisterCallbacks();
            CreatePauseAction();
        }

        private void InitElements()
        {
            _resumeButton = GetElement<Button>("resume-button");
            _leaveButton = GetElement<Button>("leave-button");
            _endGameButton = GetElement<Button>("end-game-button");
        }

        private void RegisterCallbacks()
        {
            if (_resumeButton != null)
                _resumeButton.clicked += Resume;
            if (_leaveButton != null)
                _leaveButton.clicked += OnLeaveClicked;
            if (_endGameButton != null)
                _endGameButton.clicked += OnEndGameClicked;
        }

        
        private void CreatePauseAction()
        {
            if(!Application.isPlaying)return;

            //workaround for keeping ui inputs even when player input controller is disabled/blocked by gameplay
            _pauseAction = new InputAction("Pause", InputActionType.Button);
            _pauseAction.AddBinding("<Keyboard>/escape");
            _pauseAction.AddBinding("<Gamepad>/start");

            _pauseAction.performed += OnPausePressed;
            _pauseAction.Enable();
        }

        private void OnPausePressed(InputAction.CallbackContext context)
        {
            if (IsOpen())
            {
                Resume();
                return;
            }

            if(!CanPause())return;

            MainUIController?.SwitchPage(MenuPages.PauseMenu);
        }

        private bool CanPause()
        {
            if(MainUIController == null)return false;
            if(!GameNetworkManager.HasInstance)return false;

            var gameNetworkManager = GameNetworkManager.Instance;

            
            //Can only pause when spawned into the game while in gameplay.
            return gameNetworkManager.IsSpawned &&
                   gameNetworkManager.IsGameRunning &&
                   gameNetworkManager.LocalPlayer != null;
        }

        private bool IsOpen()
        {
            return style.display.value != DisplayStyle.None;
        }

        public override void OnElementOpen()
        {
            base.OnElementOpen();

            _isLeaving = false;

            _leaveButton?.EnableInClassList(HiddenStyle, IsHost);
            _endGameButton?.EnableInClassList(HiddenStyle, !IsHost);

            _leaveButton?.SetEnabled(true);
            _endGameButton?.SetEnabled(true);

            SetPaused(true);
        }

        private void Resume()
        {
            Hide();
            SetPaused(false);
        }

        private void SetPaused(bool paused)
        {
            CursorManager.SetCursor(paused);

            if(!GameNetworkManager.HasInstance)return;

            var localPlayer = GameNetworkManager.Instance.LocalPlayer;
            if(localPlayer == null)return;

            localPlayer.SetInputEnabled(!paused);
        }

        private async void OnLeaveClicked()
        {
            if(!Application.isPlaying || _isLeaving)return;
            if(!GameNetworkManager.HasInstance)return;

            _isLeaving = true;
            _leaveButton?.SetEnabled(false);

            await GameNetworkManager.Instance.LeaveGame();

            //MainUIController will send to main menu on disconnect
        }

        private async void OnEndGameClicked()
        {
            if(!Application.isPlaying || _isLeaving || !IsHost)return;
            if(!GameNetworkManager.HasInstance)return;

            _isLeaving = true;
            _endGameButton?.SetEnabled(false);

            //when host leaves all players will be removed
            await GameNetworkManager.Instance.EndGame();
        }

        protected override void OnDispose()
        {
            if (_resumeButton != null)
                _resumeButton.clicked -= Resume;
            if (_leaveButton != null)
                _leaveButton.clicked -= OnLeaveClicked;
            if (_endGameButton != null)
                _endGameButton.clicked -= OnEndGameClicked;

            if (_pauseAction != null)
            {
                _pauseAction.performed -= OnPausePressed;
                _pauseAction.Disable();
                _pauseAction.Dispose();
                _pauseAction = null;
            }
        }
    }
}
