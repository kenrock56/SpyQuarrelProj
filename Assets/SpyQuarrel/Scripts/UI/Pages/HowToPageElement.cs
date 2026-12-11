using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class HowToPageElement : MenuPageView
    {
        protected override string AssetPath => "HowToPage";
        public override MenuPages MenuPageDefinition => MenuPages.HowToPlayPage;
        
        //hello

        private const string HiddenStyle = "confirm-root--hidden";
        private const string SniperMessage = "Launch [Role: Sniper] Tutorial";
        private const string SpyMessage = "Launch [Role: Spy] Tutorial";

        private VisualElement _mainRoot;
        private VisualElement _confirmRoot;
        
        #region Main Root Elements

        private VisualElement _mainContainer;
        private Button _howToSpyButton;
        private Button _howToSniperButton;

        private Button _backButton;
        
        private Label _sectionLabel;
        private Label _contextLabel;
        #endregion
        
        #region Confirm Root Elements
        private Label _confirmTitle;
        private Label _confirmMessage;
        private VisualElement _confirmButtons;
        private Button _confirmYesButton;
        private Button _confirmNoButton;
        #endregion

        private Action _actionToConfirm;
        
        protected override void OnInitialize()
        {
            InitElements();
            RegisterElementCallbacks();
        }

        private void InitElements()
        {
            _mainRoot = GetElement<VisualElement>("main-root");
            _confirmRoot = GetElement<VisualElement>("confirm-root");
            
            _mainContainer = _mainRoot?.Q<VisualElement>("container");

            if (_mainContainer != null)
            {
                Debug.Log("Main Container found, querying elements");
                
                _backButton = GetElement<Button>("back-button");
                _howToSpyButton = _mainContainer.Q<Button>("spy-howto-button");
                _sectionLabel = _mainContainer.Q<Label>("section-label");
                _howToSniperButton = _mainContainer.Q<Button>("sniper-howto-button");
                
            }
            else
            {
                Debug.LogError("Main Container not found, querying elements");
            }

            if (_confirmRoot != null)
            {
                _confirmTitle = _confirmRoot.Q<Label>("confirm-title");
                _confirmMessage = _confirmRoot.Q<Label>("confirm-message");
                _confirmButtons = _confirmRoot.Q<VisualElement>("confirm-buttons");
                _confirmYesButton = _confirmRoot.Q<Button>("confirm-yes-button");
                _confirmNoButton = _confirmRoot.Q<Button>("confirm-no-button");
            }
            
            _contextLabel = GetElement<Label>("context-label");
            
        }
        
        private void RegisterElementCallbacks()
        {
            _howToSpyButton?.RegisterCallback<PointerOverEvent>(OnHowToButtonPointerOver);
            _howToSpyButton?.RegisterCallback<PointerLeaveEvent>(OnHowToButtonPointerLeave);
            
            _howToSniperButton?.RegisterCallback<PointerOverEvent>(OnHowToButtonPointerOver);
            _howToSniperButton?.RegisterCallback<PointerLeaveEvent>(OnHowToButtonPointerLeave);

            _howToSniperButton?.RegisterCallback<ClickEvent>(HandleButtonPress);
            _howToSpyButton?.RegisterCallback<ClickEvent>(HandleButtonPress);
            
            _confirmNoButton?.RegisterCallback<ClickEvent>(HandleNoButtonPress);
            _confirmYesButton?.RegisterCallback<ClickEvent>(HandleYesButtonPress);
            
            _backButton?.RegisterCallback<ClickEvent>(OnBackButtonPressed);

        }

        private void OnBackButtonPressed(ClickEvent evt)
        {
            MainUIController?.SwitchPage(MenuPages.StartMenu);
        }

        private void OnHowToButtonPointerOver(PointerOverEvent evt)
        {
            if (evt.currentTarget is not VisualElement button)
            {
                Debug.LogError("No Valid Target");
                return;
            }

            if (IsSpyButton(button))
            {
                SetContextVisibility(true);
                SetContextText("<", "Learn the basics of the [Spy] Role");
                
            }
            else if (IsSniperButton(button))
            {
                SetContextVisibility(true);
                SetContextText(">", "Learn the basics of the [Sniper] Role");
            }
            
        }

        private void GoToSpyTutorial()
        {
            Debug.Log("GoToSpyTutorial");
            MainUIController?.SwitchPage(MenuPages.SpyHowToPage);
        }

        private void GoToSniperTutorial()
        {
            Debug.Log("GoToSniperTutorial");
            MainUIController?.SwitchPage(MenuPages.SniperHowToPage);
        }
        
        private void SetContextVisibility(bool show)
        {
            if(_contextLabel == null)return;

            var visibility = show ? Visibility.Visible : Visibility.Hidden;
            
            _contextLabel.style.visibility = visibility;
        }

        private void SetContextText(string section, string context)
        {
            if (_sectionLabel != null) _sectionLabel.text = section;
            if (_contextLabel != null) _contextLabel.text = context;
        }

        private void OnHowToButtonPointerLeave(PointerLeaveEvent evt)
        {
            if (evt.currentTarget is not VisualElement button)
            {
                Debug.LogError("No Valid Target");
                return;
            }

            if (IsSpyButton(button) || IsSniperButton(button))
            {
                SetContextVisibility(false);
                SetContextText("-", "-");
            }
        }

        private bool IsSpyButton(VisualElement button)
        {
            if(button == null)return false;
            
            return button == _howToSpyButton;
        }

        private bool IsSniperButton(VisualElement button)
        {
            if(button == null)return false;
            
            return button == _howToSniperButton;
        }

        private void SetConfirmStatus(bool show)
        {
            if(_confirmRoot == null)return;

            if (show)
            {
                _confirmRoot.RemoveFromClassList(HiddenStyle);
            }
            else
            {
                _confirmRoot.AddToClassList(HiddenStyle);
            }
        }

        private void UpdateConfirmMessage(string message)
        {
            if(_confirmTitle == null)return;

            _confirmTitle.text = message;
        }

        private void HandleButtonPress(ClickEvent evt)
        {
            if (evt.currentTarget is not VisualElement button)
            {
                Debug.LogError("No Valid Target for button press");
                return;
            }

            Debug.Log("Button Pressed");
            if (IsSpyButton(button))
            {
                _actionToConfirm = GoToSpyTutorial;
                UpdateConfirmMessage(SpyMessage);
            }
            else if (IsSniperButton(button))
            {
                _actionToConfirm = GoToSniperTutorial;
                UpdateConfirmMessage(SniperMessage);
            }
            
            SetConfirmStatus(true);
        }

        private void HandleNoButtonPress(ClickEvent evt)
        {
            if (evt.currentTarget is not VisualElement button)return;
            if(button != _confirmNoButton)return;
            
            SetConfirmStatus(false);
        }

        private void HandleYesButtonPress(ClickEvent evt)
        {
            if (evt.currentTarget is not VisualElement button)return;
            if(button != _confirmYesButton)return;
            
            SetConfirmStatus(false);
            
            _actionToConfirm?.Invoke();
        }
        
        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q("root");
        }
    }
}
