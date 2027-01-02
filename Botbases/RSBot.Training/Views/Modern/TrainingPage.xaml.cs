using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.PlayerConfigProfile;

namespace RSBot.Training.Views.Modern;

public partial class TrainingPage : System.Windows.Controls.UserControl
{
    private readonly TrainingPageViewModel _viewModel = new();

    public TrainingPage()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void OnGetCurrentArea(object sender, RoutedEventArgs e) => _viewModel.GetCurrentArea();

    private void OnApplyArea(object sender, RoutedEventArgs e)
    {
        if (float.TryParse(_viewModel.X.ToString(), out var x)
            && float.TryParse(_viewModel.Y.ToString(), out var y))
            TrainingManager.ApplyTrainingArea(x, y, _viewModel.Region);
    }

    private void OnBrowseWalkback(object sender, RoutedEventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "RSBot Bot script (*.rbs)|*.rbs",
            Title = "Chọn walkback script",
        };

        if (dialog.ShowDialog() == DialogResult.OK)
            _viewModel.WalkbackFile = dialog.FileName;
    }
}
