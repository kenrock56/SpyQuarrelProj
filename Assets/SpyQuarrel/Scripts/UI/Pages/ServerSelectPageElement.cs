using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class ServerSelectPageElement : MenuPageView
    {
        private const float ItemHeight = 260f;

        private bool _debug = false;

        private List<string> _fakeList = new List<string>()
        {
            "Button1",
            "Button2",
            "Button3",
            "Button4",
            "Button5",
        };
        
        protected override string AssetPath => "ServerSelectPage";

        public override MenuPages MenuPageDefinition => MenuPages.ServerSelect;

        private ListView _serverList;

        private List<ISessionInfo> _sessionList = new List<ISessionInfo>();
        

        protected override VisualElement GetBaseElement(VisualElement root)
        {
            return root.Q("root");
        }

        protected override void OnInitialize()
        {
            InitElements();
        }

        private void InitElements()
        {
            _serverList = _rootElement.Q<ListView>("server-list");
            if (_serverList == null)
            {
                Debug.LogError("ServerSelectPage: 'server-list' ListView not found.");
                return;
            }
            
            _serverList.virtualizationMethod = CollectionVirtualizationMethod.FixedHeight;
            _serverList.fixedItemHeight = ItemHeight;

            _serverList.makeItem = MakeItem;
            _serverList.bindItem = BindItem;

            _serverList.itemsSource = _debug ?  _fakeList : _sessionList;
            
        }

        public override void OnElementOpen()
        {
            Debug.Log("ServerSelectPageElement: OnElementOpen");
            base.OnElementOpen();

            if (_debug)
            {
                RefreshFakeList();
            }
            else
            {
                RefreshList();
            }
            
        }

        private void RefreshFakeList()
        {
            if(_serverList == null)return;
            _serverList.itemsSource = _fakeList;
            _serverList?.Rebuild();
        }

        private async void RefreshList()
        {
            if(!Application.isPlaying)return;
            if(!SessionManager.HasInstance)return;
            
            var sessions = await SessionManager.Instance.GetSessions();
            
            if (sessions == null) return;

            var sessionsResult = sessions.ToList();
            
            if (sessionsResult.Count == 0) 
            {
                Debug.LogError("ServerSelectPage: No sessions found.");
                return;
            }
            else
            {
                Debug.Log($"ServerSelectPage: Found {sessionsResult.Count} sessions.)");
            }

            _sessionList = sessionsResult;
            _serverList.itemsSource = _sessionList;
        }
        
        private VisualElement MakeItem()
        {
            return new ServerDisplay();
        }
        
        private async void BindItem(VisualElement element, int index)
        {
            
            await Awaitable.EndOfFrameAsync();
            
            if (element is ServerDisplay display)
            {
                await display.WaitForInit(2f, CancellationToken.None);
                if (_debug)
                {
                    var ses = _fakeList[index];
                    display.SetData(ses, ses, ses);
                    return;
                }
                var session = _sessionList[index];
                display.SetServerInfo(session);
                
            }
            
        }
    }
}
