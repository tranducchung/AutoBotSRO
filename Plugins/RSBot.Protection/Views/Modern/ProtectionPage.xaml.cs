using System.Windows.Controls;

namespace RSBot.Protection.Views.Modern;

public partial class ProtectionPage : UserControl
{
    public ProtectionPage()
    {
        InitializeComponent();
        DataContext = new ProtectionPageViewModel();
    }
}
