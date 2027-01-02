using System.Windows.Controls;

namespace RSBot.Skills.Views.Modern;

public partial class SkillsPage : UserControl
{
    public SkillsPage()
    {
        InitializeComponent();
        DataContext = new SkillsPageViewModel();
    }
}
