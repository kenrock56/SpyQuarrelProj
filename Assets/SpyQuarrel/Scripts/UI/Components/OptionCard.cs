using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Custom Button Element to display simple info
    /// with a click event
    /// small use case for the play options menu
    /// </summary>
    [UxmlElement]
    public partial class OptionCardElement : UxmlView
    {
        private string _title = "Title";
        private string _description = "Description will go here";
        private Texture2D _imageDisplayTexture = Texture2D.whiteTexture;

        public event Action OnClick;

        private VisualElement _imageDisplay;
        private Label _mainLabel;
        private Label _descriptionLabel;

        private bool _valueChanged;

        protected override string AssetPath => "OptionCard";

        #region UXML ATTRIBUTES

        [UxmlAttribute]
        public string Title
        {
            get => _title;
            set
            {
                _title = value;
                MarkValueChanged();
            }
        }

        [UxmlAttribute]
        public string Description
        {
            get => _description;
            set
            {
                _description = value;
                MarkValueChanged();
            }
        }

        [UxmlAttribute]
        public Texture2D ImageDisplay
        {
            get => _imageDisplayTexture;
            set
            {
                _imageDisplayTexture = value;
                MarkValueChanged();
            }
        }

        #endregion

        public OptionCardElement() : base()
        {
        }
        
        public OptionCardElement(string title, string description, Texture2D imageDisplay) : base()
        {
            _title = title;
            _description = description;
            _imageDisplayTexture = imageDisplay;
        }

        protected override void OnInitialize()
        {
            style.height = Length.Percent(100);

            InitElements();
            RegisterCallbacks();

            ApplyAll();
        }

        private void InitElements()
        {
            _imageDisplay = GetElement<VisualElement>("image-display");
            _mainLabel = GetElement<Label>("option-main-label");
            _descriptionLabel = GetElement<Label>("description-label");
        }

        private void RegisterCallbacks()
        {
            if (_rootElement != null)
                _rootElement.RegisterCallback<FocusEvent>(OnElementFocus, TrickleDown.TrickleDown);
        }

        private async void OnElementFocus(FocusEvent evt)
        {
            var focusedElement = _rootElement;
            if(focusedElement == null)return;

            //Let any style transitions finish before managed the next action
            var delay = ToSeconds(focusedElement.resolvedStyle.transitionDelay.FirstOrDefault());
            var duration = ToSeconds(focusedElement.resolvedStyle.transitionDuration.FirstOrDefault());

            var maxTime = Mathf.Max(0f, delay + duration - 0.05f);

            if (maxTime > 0f)
            {
                if (Application.isPlaying)
                    await Awaitable.WaitForSecondsAsync(maxTime);
                else
                    await Task.Delay(Mathf.FloorToInt(maxTime * 1000));
            }

            focusedElement.Blur();
            InvokeClick();
        }

        private static float ToSeconds(TimeValue time)
        {
            return time.unit == TimeUnit.Millisecond ? time.value / 1000f : time.value;
        }

        private void InvokeClick()
        {
            OnClick?.Invoke();
            Debug.Log("boop");
        }

        #region DIRTY / APPLY SYSTEM

        private void MarkValueChanged()
        {
            if (!IsInitialized)
            {
                _valueChanged = true;
                return;
            }

            ApplyAll();
        }

        private void ApplyAll()
        {
            if (_mainLabel != null)
                _mainLabel.text = _title;

            if (_descriptionLabel != null)
                _descriptionLabel.text = _description;

            if (_imageDisplay != null && _imageDisplayTexture != null)
                _imageDisplay.style.backgroundImage = new StyleBackground(_imageDisplayTexture);

            _valueChanged = false;
        }

        #endregion

        protected override void OnDispose()
        {
            _imageDisplay = null;
            _mainLabel = null;
            _descriptionLabel = null;
        }

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q<VisualElement>("option-card-button");
        }
    }
}