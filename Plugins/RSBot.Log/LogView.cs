using System.Windows.Forms;
using RSBot.Log.Views.Modern;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.UI;

namespace RSBot.Log
{
    public class LogView : IPluginView, IUiPage
    {
        private LogPage _modernView;

        public string InternalName => "RSBot.Log";
        public string DisplayName => "Log";
        public bool DisplayAsTab => true;
        public int Index => 99;
        public bool RequireIngame => false;
        public Control View => Views.View.Instance;
        public string Key => InternalName;
        public string Title => DisplayName;
        public UiPageGroup Group => UiPageGroup.System;
        public int GroupOrder => 3;
        public int Order => Index;
        public string Icon => "log";
        public bool RequiresIngame => RequireIngame;
        public bool IsAvailable { get; set; } = true;

        public void Translate()
        {
            if (_modernView == null)
                LanguageManager.Translate(View, Kernel.Language);
        }

        object IUiPage.CreateView()
        {
            return _modernView ??= new LogPage();
        }
    }
}
