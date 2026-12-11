using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class MainUIController : MonoBehaviour
    {
        private UIDocument _document;
        private VisualElement _root;

        private readonly List<MenuPageView> _menuPages = new();
        public readonly Dictionary<MenuPages, MenuPageView> Pages = new();

        private OptionsPageElement _optionsPage;
        private StartMenuElement _startMenu;
        private RoleSelectPageElement _roleSelectPage;
        private ServerSelectPageElement _serverSelectPage;
        private HowToPageElement _howToPage;

        [SerializeField]private bool _isInitialized;

        //failsafe max time to wait until all pages are loaded/initalised
        [SerializeField]private float _pageInitTimeout = 10f;

        private void Awake()
        {
            if (!TryGetComponent(out _document))
            {
                Debug.LogError($"{nameof(MainUIController)} requires a UIDocument component.");
                enabled = false;
                return;
            }

            _root = _document.rootVisualElement;

            if (_root == null)
            {
                Debug.LogError($"{nameof(MainUIController)} could not find rootVisualElement.");
                enabled = false;
            }
        }

        private IEnumerator Start()
        {
            yield return InitializeElements();

            RegisterPages();
            BindPages();

            _isInitialized = true;

            Debug.Log("All menu pages initialized.");

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientStopped += OnClientStopped;
            }

            if (_startMenu != null)
            {
                GoToPage(_startMenu);
            }
        }

        private IEnumerator InitializeElements()
        {
            _startMenu = _root.Q<StartMenuElement>();
            _optionsPage = _root.Q<OptionsPageElement>();
            _roleSelectPage = _root.Q<RoleSelectPageElement>();
            _serverSelectPage = _root.Q<ServerSelectPageElement>();
            _howToPage = _root.Q<HowToPageElement>();

            _menuPages.Clear();
            _menuPages.AddRange(_root.Query<MenuPageView>().ToList());

            if (_menuPages.Count == 0)
            {
                Debug.LogWarning($"{nameof(MainUIController)} found no MenuPageView elements.");
                yield break;
            }

            //wait until all pages are initialized or when timed out
            float endTime = Time.realtimeSinceStartup + _pageInitTimeout;
            yield return new WaitUntil(() => AllPagesInitialized() || Time.realtimeSinceStartup >= endTime);

            foreach (var page in _menuPages)
            {
                if (page == null || page.IsInitialized)continue;

                Debug.LogError($"{nameof(MainUIController)}: {page.GetType().Name} failed to initialize in time.");
            }
        }

        private bool AllPagesInitialized()
        {
            for (int i = 0; i < _menuPages.Count; i++)
            {
                if (_menuPages[i] == null || !_menuPages[i].IsInitialized)
                {
                    return false;
                }
            }

            return true;
        }

        private void RegisterPages()
        {
            Pages.Clear();

            foreach (var page in _menuPages)
            {
                if (page == null) continue;

                var definition = page.MenuPageDefinition;

                if (!Pages.TryAdd(definition, page))
                {
                    Debug.LogWarning($"{nameof(MainUIController)}: {page.name} uses {definition} which is already registered.");
                }
            }
        }

        private void BindPages()
        {
            foreach (var page in _menuPages)
            {
                page?.BindToController(this);
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientStopped -= OnClientStopped;
            }
        }

        //Client Leave, Game Ending or disconnected by other means
        private void OnClientStopped(bool wasHost)
        {
            CursorManager.SetCursor(true);
            SwitchPage(MenuPages.StartMenu);
        }

        public void SwitchPage(MenuPages page)
        {
            if (!_isInitialized)
            {
                return;
            }
            
            if (!Pages.TryGetValue(page, out var element) || element is not { IsInitialized: true } )
            {
                return;
            }
            

            GoToPage(element);
        }
        
        
        private void GoToPage(MenuPageView targetPage)
        {
            if (targetPage == null)
            {
                return;
            }

            foreach (var page in _menuPages)
            {
                if (page == null)
                {
                    continue;
                }

                if (page == targetPage)
                {
                    page.Show();
                    page.OnElementOpen();
                }
                else
                {
                    page.Hide();
                }
            }
        }
    }
}