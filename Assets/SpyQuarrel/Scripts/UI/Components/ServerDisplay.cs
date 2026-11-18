using UnityEngine;
using UnityEngine.UIElements;

namespace SpyQuarrelRuntime
{
    public class ServerDisplay : UxmlView
    {
        protected override string AssetPath => "ServerDisplayButton";

        private Label _label1;
        private Label _label2;
        private Label _label3;
        
        void InitClicks()
        {
            object myVariable = null;
            
            void LocalFunction()
            {
                myVariable = "stronmg";

                _label1.text = myVariable.ToString();
            }
            
            this.RegisterCallback<ClickEvent>(evt => LocalFunction());
        }
    }
}
