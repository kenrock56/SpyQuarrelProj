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

        private bool _isRefreshing;
        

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
            _serverList = GetElement<ListView>("server-list");
            if (_serverList == null)return;
            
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
            _serverList.Rebuild();
        }

        private async void RefreshList()
        {
            if(!Application.isPlaying)return;
            if(!SessionManager.HasInstance)return;
            if(_serverList == null)return;

            // Opening the page again while a refresh is running would start a second request
            if(_isRefreshing)return;

            _isRefreshing = true;

            try
            {
                var sessions = await SessionManager.Instance.GetSessions();

                // Always replace the list so old sessions don't stay on screen when none are found
                _sessionList = sessions != null ? sessions.ToList() : new List<ISessionInfo>();

                Debug.Log($"ServerSelectPage: Found {_sessionList.Count} sessions.");

                if (_serverList != null)
                {
                    _serverList.itemsSource = _sessionList;
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        private VisualElement MakeItem()
        {
            return new ServerDisplay();
        }
        
        private async void BindItem(VisualElement element, int index)
        {
            if (element is not ServerDisplay display)return;

            // ListView recycles items, remember which row this bind is for
            var source = _serverList.itemsSource;
            display.userData = index;

            if (!await display.WaitForInit(2f, CancellationToken.None))return;

            // Item was re-bound to another row or the list changed while waiting
            if (!Equals(display.userData, index) || _serverList.itemsSource != source)return;
            if (index < 0 || index >= source.Count)return;

            if (_debug)
            {
                var ses = _fakeList[index];
                display.SetData(ses, ses, ses);
                return;
            }

            display.SetServerInfo(_sessionList[index]);
        }
    }
}
