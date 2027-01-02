using System.Windows.Forms;
using RSBot.Training.Views.Modern;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Plugins;
using RSBot.UI;

namespace RSBot.Training
{
    public class TrainingView : IBotbaseView, IUiPage
    {
        private TrainingPage _modernView;

        public string Name => "RSBot.Training";

        public string DisplayName => "Training";

        public string TabText => DisplayName;

        /// <summary>
        ///     Gets the view.
        /// </summary>
        /// <returns></returns>
        public Control View => Views.View.Instance;
        public string Key => Name;
        public string Title => DisplayName;
        public UiPageGroup Group => UiPageGroup.Automation;
        public int GroupOrder => 0;
        public int Order => -1;
        public string Icon => "bot";
        public bool RequiresIngame => true;
        public bool IsAvailable { get; set; }

        /// <summary>
        ///     Translate the botbase plugin
        /// </summary>
        /// <param name="language">The language</param>
        public void Translate()
        {
            if (_modernView == null)
                LanguageManager.Translate(View, Kernel.Language);
        }

        public object CreateView() => _modernView ??= new TrainingPage();
    }
}
