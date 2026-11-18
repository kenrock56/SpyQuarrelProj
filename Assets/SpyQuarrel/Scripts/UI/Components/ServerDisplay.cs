using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class ServerDisplay : UxmlView
    {
        protected override string AssetPath => "ServerDisplayButton";

        private Image _image;
        
        private Label _label1;
        private Label _label2;
        private Label _label3;


        protected override void OnInitialize()
        {
            this.style.flexGrow = 1;
            this.style.width = Length.Percent(100);
            this.style.minHeight = Length.Percent(10);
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
            if(_label1 != null)_label1.text = one;
            if(_label2 != null)_label2.text = two;
            if(_label3 != null)_label3.text = three;
        }
        
        private void RegisterCallbacks()
        {
            _image.RegisterCallback<ClickEvent>(ClickEvent);
        }

        private void ClickEvent(ClickEvent evt)
        {
            SetData($"Help[{Time.time}]", $"Help2[{Time.time}]", $"Help3[{Time.time}]");
        }
    }
}
