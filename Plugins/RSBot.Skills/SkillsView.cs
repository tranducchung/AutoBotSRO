using System.Windows.Forms;
using RSBot.Skills.Views.Modern;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.UI;

namespace RSBot.Skills
{
    public class SkillsView : IPluginView, IUiPage
    {
        private SkillsPage _modernView;

        public string InternalName => "RSBot.Skills";
        public string DisplayName => "Skills";
        public bool DisplayAsTab => true;
        public int Index => 1;
        public bool RequireIngame => true;
        public Control View => Views.View.Instance;
        public string Key => InternalName;
        public string Title => DisplayName;
        public UiPageGroup Group => UiPageGroup.Automation;
        public int GroupOrder => 0;
        public int Order => Index;
        public string Icon => "flash";
        public bool RequiresIngame => RequireIngame;
        public bool IsAvailable { get; set; }

        public void Translate()
        {
            if (_modernView == null)
                LanguageManager.Translate(View, Kernel.Language);
        }

        object IUiPage.CreateView() => _modernView ??= new SkillsPage();
    }
}
