using System.Windows.Forms;
using RSBot.General.Views.Modern;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.UI;

namespace RSBot.General
{
    public class GeneralView : IPluginView, IUiPage
    {
        private GeneralPage _modernView;

        /// <inheritdoc />
        public string InternalName => "RSBot.General";

        /// <inheritdoc />
        public string DisplayName => "General";

        /// <inheritdoc />
        public bool DisplayAsTab => true;

        /// <inheritdoc />
        public int Index => 0;

        /// <inheritdoc />
        public bool RequireIngame => false;

        /// <inheritdoc />
        public Control View => Views.View.Instance;
        public string Key => InternalName;
        public string Title => DisplayName;
        public UiPageGroup Group => UiPageGroup.Settings;
        public int GroupOrder => 4;
        public int Order => Index;
        public string Icon => "settings";
        public bool RequiresIngame => RequireIngame;
        public bool IsAvailable { get; set; } = true;

        /// <inheritdoc />
        public void Translate()
        {
            if (_modernView == null)
            {
                LanguageManager.Translate(View, Kernel.Language);
                LanguageManager.Translate(Views.View.PendingWindow, Kernel.Language);
                LanguageManager.Translate(Views.View.AccountsWindow, Kernel.Language);
            }
        }

        object IUiPage.CreateView()
        {
            return _modernView ??= new GeneralPage();
        }
    }
}
