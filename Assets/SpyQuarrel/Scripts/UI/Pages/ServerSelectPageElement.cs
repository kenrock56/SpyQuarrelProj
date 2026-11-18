using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    [UxmlElement]
    public partial class ServerSelectPageElement : MenuPageView
    {
        protected override string AssetPath => "ServerSelectPage";

        public override MenuPages MenuPageDefinition => MenuPages.ServerSelect;

        private ListView _serverList;
        
        private List<string> fakeList = new List<string>()
        {
            "Help", "Help 1", "Help 2", "Help 3", "Help 4", "Help 5", "Help 6", "Help 7", "Help 8", "Help 9", "Help 10", "Help 11", "Help 12", "Help 13", "Help 14", "Help 15", "Help 16"
        };
        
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

            if (_serverList != null)
            {
               
                
                _serverList.itemsSource = fakeList;
                _serverList.makeItem = MakeItem;
                _serverList.bindItem = BindItem;
                
                _serverList.Rebuild();
                _serverList.RefreshItems();
            }
        }

        private async void BindItem(VisualElement element, int list)
        {
            var item = fakeList[list];
            if (element is ServerDisplay display)
            {
                await Awaitable.NextFrameAsync();
                display.SetData($"{item}", "0", "12");
            }
        }

        private VisualElement MakeItem()
        {
            return new ServerDisplay();
        }
        
    }
}
