using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    //Match overlay with the countdowns, the snipers blind screen and the snipers ammo for the spy
    [UxmlElement]
    public partial class MatchHudElement : UxmlView
    {
        protected override string AssetPath => "MatchHud";

        private const string HiddenStyle = "match-hud--hidden";
        private const string SpentBulletStyle = "enemy-bullet-image--spent";
        private const long RefreshIntervalMs = 100;

        private VisualElement _blindOverlay;
        private VisualElement _countdownContainer;
        private Label _countdownTitle;
        private Label _countdownTimer;
        private VisualElement _enemyAmmoContainer;
        private Image[] _enemyBulletImages;

        private IVisualElementScheduledItem _refreshItem;
        private SniperCharacter _sniper;

        public MatchHudElement() : base()
        {
            //Cover the screen without taking part in the layout or blocking clicks
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
        }

        protected override void OnInitialize()
        {
            InitElements();
            HideAll();

            if (Application.isPlaying)
            {
                _refreshItem = schedule.Execute(Refresh).Every(RefreshIntervalMs);
            }
        }

        private void InitElements()
        {
            _blindOverlay = GetElement<VisualElement>("blind-overlay");
            _countdownContainer = GetElement<VisualElement>("countdown-container");
            _countdownTitle = GetElement<Label>("countdown-title");
            _countdownTimer = GetElement<Label>("countdown-timer");
            _enemyAmmoContainer = GetElement<VisualElement>("enemy-ammo-container");

            _enemyBulletImages = new[]
            {
                GetElement<Image>("enemy-bullet-image-one"),
                GetElement<Image>("enemy-bullet-image-two"),
                GetElement<Image>("enemy-bullet-image-three"),
            };
        }

        private void Refresh()
        {
            if (!GameNetworkManager.HasInstance || !GameNetworkManager.Instance.IsSpawned)
            {
                HideAll();
                return;
            }

            var gameNetworkManager = GameNetworkManager.Instance;
            var state = gameNetworkManager.CurrentGameState;
            var role = gameNetworkManager.LocalRole;

            if (!gameNetworkManager.IsGameRunning)
            {
                HideAll();
                return;
            }

            SetShown(_blindOverlay, role == PlayerRole.Sniper && gameNetworkManager.IsSniperBlind);

            RefreshCountdown(state, role, gameNetworkManager.PhaseTimeRemaining);
            RefreshEnemyAmmo(role);
        }

        private void RefreshCountdown(GameState state, PlayerRole role, double timeRemaining)
        {
            bool isCounting = state is GameState.Countdown or GameState.Hiding;
            SetShown(_countdownContainer, isCounting);

            if(!isCounting)return;

            if (_countdownTitle != null)
            {
                _countdownTitle.text = state == GameState.Countdown
                    ? "Get Ready"
                    : role == PlayerRole.Spy ? "Hide!" : "You're blind";
            }

            if (_countdownTimer != null)
            {
                _countdownTimer.text = Mathf.CeilToInt((float)timeRemaining).ToString();
            }
        }

        //Spy sees how many bullets the sniper has left
        private void RefreshEnemyAmmo(PlayerRole role)
        {
            if (role != PlayerRole.Spy)
            {
                SetShown(_enemyAmmoContainer, false);
                UnbindSniper();
                return;
            }

            //Sniper spawns separately every match, so keep looking until we find one
            if (_sniper == null)
            {
                BindSniper(Object.FindFirstObjectByType<SniperCharacter>());
            }

            SetShown(_enemyAmmoContainer, _sniper != null);
        }

        private void BindSniper(SniperCharacter sniper)
        {
            UnbindSniper();

            if(sniper == null)return;

            _sniper = sniper;
            _sniper.OnAmmoUpdated += OnSniperAmmoUpdated;

            UpdateEnemyAmmo(_sniper.SniperAmmo);
        }

        private void UnbindSniper()
        {
            //Destroyed sniper still has a reference we can unsubscribe from
            if (!ReferenceEquals(_sniper, null))
            {
                _sniper.OnAmmoUpdated -= OnSniperAmmoUpdated;
            }

            _sniper = null;
        }

        private void OnSniperAmmoUpdated(int previousAmmo, int newAmmo)
        {
            UpdateEnemyAmmo(newAmmo);
        }

        private void UpdateEnemyAmmo(int ammo)
        {
            if(_enemyBulletImages == null)return;

            for (int i = 0; i < _enemyBulletImages.Length; i++)
            {
                if(_enemyBulletImages[i] == null)continue;

                _enemyBulletImages[i].EnableInClassList(SpentBulletStyle, i >= ammo);
            }
        }

        private void HideAll()
        {
            SetShown(_blindOverlay, false);
            SetShown(_countdownContainer, false);
            SetShown(_enemyAmmoContainer, false);
        }

        private static void SetShown(VisualElement element, bool visible)
        {
            element?.EnableInClassList(HiddenStyle, !visible);
        }

        protected override void OnDispose()
        {
            _refreshItem?.Pause();
            _refreshItem = null;

            UnbindSniper();
        }
    }
}
