using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public abstract class UxmlView : VisualElement
    {
        protected abstract string AssetPath { get; }

        protected VisualTreeAsset DisplayAsset { get; private set; }

        public bool IsInitialized { get; private set; }
        public bool IsLoading { get; private set; }

        public VisualElement RootElement => _rootElement;
        protected VisualElement _rootElement;

        protected UxmlView()
        {
            RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
        }

        private async void OnAttachToPanel(AttachToPanelEvent evt)
        {
            await InitializeAsync();
        }

        private void OnDetachFromPanel(DetachFromPanelEvent evt)
        {
            if (!IsInitialized)return;
            
            OnDispose();
            IsInitialized = false;
        }

        public async Task InitializeAsync()
        {
            if (IsInitialized || IsLoading)
                return;

            IsLoading = true;

            try
            {
                DisplayAsset = await AssetLoader.Get<VisualTreeAsset>(AssetPath);

                if (DisplayAsset == null)
                {
                    Debug.LogError($"{GetType().Name}: Failed to load VisualTreeAsset at path: {AssetPath}");
                    return;
                }

                Clear();

                TemplateContainer root = DisplayAsset.CloneTree();

                VisualElement rootToAdd = GetBaseElement(root);

                if (rootToAdd != null)
                {
                    for (int i = 0; i < root.styleSheets.count; i++)
                        rootToAdd.styleSheets.Add(root.styleSheets[i]);
                }
                else
                {
                    Debug.Log($"{GetType().Name}: Failed to find base element, defaulting to root");
                    rootToAdd = root;
                }

                _rootElement = rootToAdd;

                Add(rootToAdd);

                OnInitialize();

                IsInitialized = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>
        /// Waits until the view has loaded its UXML, false if it timed out or was cancelled.
        /// </summary>
        public async Awaitable<bool> WaitForInit(float timeout = 2f, CancellationToken token = default)
        {
            float endTime = Time.realtimeSinceStartup + timeout;

            while (!IsInitialized)
            {
                if (token.IsCancellationRequested)
                    return false;

                if (Time.realtimeSinceStartup >= endTime)
                {
                    Debug.LogError($"{GetType().Name}: Timed out waiting to initialize");
                    return false;
                }

                await Awaitable.NextFrameAsync(token);
            }

            return true;
        }

        protected virtual VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q<VisualElement>("root");
        }

        protected virtual void OnInitialize()
        {
        }

        protected virtual void OnDispose()
        {
        }

        protected T GetElement<T>(string elementName) where T : VisualElement
        {
            var ele = this.Q<T>(elementName);

            if (ele == null)
                Debug.LogError($"{GetType().Name}: Failed to find element: {elementName}");

            return ele;
        }

        public void Show()
        {
            style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            style.display = DisplayStyle.None;
        }

        public void SetVisible(bool visible)
        {
            style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public virtual void OnElementOpen(){}
    }

    public abstract class PageView : UxmlView
    {
        protected PageView()
        {
            style.position = Position.Relative;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;

            style.minWidth = Length.Percent(100);
            style.minHeight = Length.Percent(100);

            style.width = Length.Percent(100);
            style.height = Length.Percent(100);

            style.flexGrow = 1f;
            style.flexShrink = 1f;
        }
    }

    public abstract class MenuPageView : PageView, IBindablePageElement
    {
        public abstract MenuPages MenuPageDefinition { get; }
        public MainUIController MainUIController => _mainUIController;
        private MainUIController _mainUIController;

        protected MenuPageView() : base()
        {
        }

        public void BindToController(MainUIController controller)
        {
            _mainUIController = controller;
        }
    }
}
