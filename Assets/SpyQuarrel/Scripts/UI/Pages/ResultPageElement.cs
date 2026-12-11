using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    //Result screen, host can return everyone to the lobby or end the game, the other player can leave
    [UxmlElement]
    public partial class ResultPageElement : MenuPageView
    {
        protected override string AssetPath => "ResultPage";
        public override MenuPages MenuPageDefinition => MenuPages.ResultPage;

        private const string SniperWinsStyle = "result-winner--sniper";
        private const string SpyWinsStyle = "result-winner--spy";
        private const string HiddenButtonStyle = "result-button--hidden";

        private Label _winnerLabel;
        private Label _outcomeLabel;
        private Button _returnLobbyButton;
        private Button _leaveButton;

        private bool _isListening;
        private bool _isLeaving;

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

        protected override void OnInitialize()
        {
            InitElements();
            RegisterCallbacks();
            ListenForMatchEnd();
        }

        private void InitElements()
        {
            _winnerLabel = GetElement<Label>("winner-label");
            _outcomeLabel = GetElement<Label>("outcome-label");
            _returnLobbyButton = GetElement<Button>("return-lobby-button");
            _leaveButton = GetElement<Button>("leave-button");
        }

        private void RegisterCallbacks()
        {
            if (_returnLobbyButton != null)
                _returnLobbyButton.clicked += OnReturnLobbyClicked;

            if (_leaveButton != null)
                _leaveButton.clicked += OnLeaveClicked;
        }

        private void ListenForMatchEnd()
        {
            if(_isListening)return;
            if(!Application.isPlaying || !GameNetworkManager.HasInstance)return;

            GameNetworkManager.Instance.OnGameStateChanged += OnGameStateChanged;
            GameNetworkManager.Instance.OnWinnerChanged += OnWinnerChanged;
            _isListening = true;
        }

        private bool IsOpen()
        {
            return style.display.value != DisplayStyle.None;
        }

        //Winner and the Ended state can arrive in either order on clients
        private void OnWinnerChanged(PlayerRole winner)
        {
            if(!IsOpen())return;

            RefreshResult();
        }

        private void OnGameStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.Ended:
                    MainUIController?.SwitchPage(MenuPages.ResultPage);
                    break;

                //Host sent everyone back to the lobby
                case GameState.Lobby when IsOpen():
                    MainUIController?.SwitchPage(MenuPages.LobbyPage);
                    break;
            }
        }

        public override void OnElementOpen()
        {
            base.OnElementOpen();

            _isLeaving = false;

            //Only the host can bring everyone back, the other player can only leave
            _returnLobbyButton?.EnableInClassList(HiddenButtonStyle, !IsHost);
            _returnLobbyButton?.SetEnabled(true);

            if (_leaveButton != null)
            {
                _leaveButton.text = IsHost ? "End Game" : "Leave Game";
                _leaveButton.SetEnabled(true);
            }

            //Players are frozen when the match ends, free the cursor for the buttons
            CursorManager.SetCursor(true);

            RefreshResult();
        }

        private void RefreshResult()
        {
            if(!GameNetworkManager.HasInstance)return;

            var winner = GameNetworkManager.Instance.Winner;
            var localRole = GameNetworkManager.Instance.LocalRole;

            if (_winnerLabel != null)
            {
                _winnerLabel.text = winner == PlayerRole.Sniper ? "SNIPER WINS" : "SPY WINS";
                _winnerLabel.EnableInClassList(SniperWinsStyle, winner == PlayerRole.Sniper);
                _winnerLabel.EnableInClassList(SpyWinsStyle, winner == PlayerRole.Spy);
            }

            if (_outcomeLabel != null)
            {
                _outcomeLabel.text = winner == localRole ? "You won" : "You lost";
            }
        }

        private void OnReturnLobbyClicked()
        {
            if(!Application.isPlaying || _isLeaving || !IsHost)return;
            if(!GameNetworkManager.HasInstance)return;

            _returnLobbyButton?.SetEnabled(false);

            //Lobby state change brings every players UI back to the lobby
            GameNetworkManager.Instance.ReturnToLobby();
        }

        private async void OnLeaveClicked()
        {
            if(!Application.isPlaying || _isLeaving)return;
            if(!GameNetworkManager.HasInstance)return;

            _isLeaving = true;
            _leaveButton?.SetEnabled(false);
            _returnLobbyButton?.SetEnabled(false);

            //MainUIController shows the start menu once the network stops
            if (IsHost)
            {
                await GameNetworkManager.Instance.EndGame();
            }
            else
            {
                await GameNetworkManager.Instance.LeaveGame();
            }
        }

        protected override void OnDispose()
        {
            if (_returnLobbyButton != null)
                _returnLobbyButton.clicked -= OnReturnLobbyClicked;

            if (_leaveButton != null)
                _leaveButton.clicked -= OnLeaveClicked;

            if (_isListening && GameNetworkManager.HasInstance)
            {
                GameNetworkManager.Instance.OnGameStateChanged -= OnGameStateChanged;
                GameNetworkManager.Instance.OnWinnerChanged -= OnWinnerChanged;
            }

            _isListening = false;
        }
    }
}
