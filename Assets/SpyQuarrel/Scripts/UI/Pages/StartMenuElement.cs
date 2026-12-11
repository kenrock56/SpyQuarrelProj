using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class StartMenuElement : MenuPageView
    {
        public override MenuPages MenuPageDefinition => MenuPages.StartMenu;
        protected override string AssetPath => "StartMenu";
        
        private Button _playButton;
        private Button _howToPlayButton;
        private Button _quitButton;


        protected override void OnInitialize()
        {
            InitElements();
            RegisterCallbacks();
        }

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q("root");
        }

        private void InitElements()
        {
            _playButton = GetElement<Button>("play-button");
            _howToPlayButton = GetElement<Button>("how-to-play-button");
            _quitButton = GetElement<Button>("quit-game-button");
        }

        private void RegisterCallbacks()
        {
            if(_playButton != null)
                _playButton.clicked += OnPlayButtonClicked;
            
            if(_quitButton != null)
                _quitButton.clicked += OnQuitButtonClicked;

            if (_howToPlayButton != null)
                _howToPlayButton.clicked += OnHowToButtonClicked;
        }

        private void OnPlayButtonClicked()
        {
            MainUIController?.SwitchPage(MenuPages.PlayOptions);
            Debug.Log("Play Button clicked");
        }

        private void OnQuitButtonClicked()
        {
            Debug.Log("Quit Button clicked");
        }

        private void OnHowToButtonClicked()
        {
            MainUIController?.SwitchPage(MenuPages.HowToPlayPage);
            Debug.Log("How To Play Button clicked");
        }
    }
}
