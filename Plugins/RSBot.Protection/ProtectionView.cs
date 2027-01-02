using System.Windows.Forms;
using RSBot.Protection.Views.Modern;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.UI;

namespace RSBot.Protection
{
    public class ProtectionView : IPluginView, IUiPage
    {
        private ProtectionPage _modernView;

        public string InternalName => "RSBot.Protection";
        public string DisplayName => "Protection";
        public bool DisplayAsTab => true;
        public int Index => 2;
        public bool RequireIngame => true;
        public Control View => Views.View.Instance;
        public string Key => InternalName;
        public string Title => DisplayName;
        public UiPageGroup Group => UiPageGroup.Automation;
        public int GroupOrder => 0;
        public int Order => Index;
        public string Icon => "shield";
        public bool RequiresIngame => RequireIngame;
        public bool IsAvailable { get; set; }

        public void Translate()
        {
            if (_modernView == null)
                LanguageManager.Translate(View, Kernel.Language);
        }

        object IUiPage.CreateView()
        {
            return _modernView ??= new ProtectionPage();
        }
    }
}
