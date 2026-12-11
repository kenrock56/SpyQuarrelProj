using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    //How to play page for the Sniper, instructions are typed into the UXML label
    [UxmlElement]
    public partial class SniperHowToPageElement : MenuPageView
    {
        protected override string AssetPath => "SniperHowToPage";
        public override MenuPages MenuPageDefinition => MenuPages.SniperHowToPage;

        private Button _backButton;

        protected override void OnInitialize()
        {
            InitElements();
            RegisterCallbacks();
        }

        private void InitElements()
        {
            _backButton = GetElement<Button>("back-button");
        }

        private void RegisterCallbacks()
        {
            _backButton?.RegisterCallback<ClickEvent>(OnBackButtonPressed);
        }

        //Back to the role select on the how to play page
        private void OnBackButtonPressed(ClickEvent evt)
        {
            MainUIController?.SwitchPage(MenuPages.HowToPlayPage);
        }

        protected override void OnDispose()
        {
            _backButton?.UnregisterCallback<ClickEvent>(OnBackButtonPressed);
        }

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q("root");
        }
    }
}
