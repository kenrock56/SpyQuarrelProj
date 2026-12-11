using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    /// <summary>
    /// Custom Element Script from previous projects
    /// Allows me to load custom elements with easy by incorporating
    /// Unity's addressabled for loading UXML Documents, to plug into C# scripts that inherit UxmlView
    /// to act as its own custom element
    /// For quality of life, as instantiating uxml documents usually ruins the scaling and styles
    /// </summary>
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

        //Waits until the view has loaded its UXML, false if it timed out or was cancelled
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

        //since unity adds an addition parent to instantiated UxmlDocuments, marking the base elmement
        //will make sure the root is secured and ignored the additional parent, to fix scaling issues
        protected virtual VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q<VisualElement>("root");
        }

        /// <summary>
        /// For when the asset has finished loading and is Initialized
        /// This is the only time or after this function is called, where
        /// elements can be queried without safety issues
        /// </summary>
        protected virtual void OnInitialize()
        {
        }

        protected virtual void OnDispose()
        {
        }

        //quality of life function to avoid seeing "element.Q<>" over and over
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

    /// <summary>
    /// This is for custom elements that are always going to use the entire screen, such us menus/screens
    /// With the previous functionality of UxmlView
    /// </summary>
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

    /// <summary>
    /// Custom Element for UI Pages
    /// I only use this so my ui's have access to the mainuicontroller as soon as they initialize
    /// these elements are either instantiated or queried by the main ui controller
    /// Also allows for switching just through using enum for easy identifying
    /// </summary>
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
