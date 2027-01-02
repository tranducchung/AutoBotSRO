using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.Components;

namespace RSBot.General.Views.Modern;

public partial class GeneralPage : System.Windows.Controls.UserControl
{
    private readonly GeneralPageViewModel _viewModel = new();
    private bool _clientVisible = true;

    public GeneralPage()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void OnBrowseClient(object sender, RoutedEventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Chọn Silkroad Online executable",
            Filter = "Executable (*.exe)|*.exe",
            FileName = "sro_client.exe",
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        GeneralManager.ChangeSilkroadPath(dialog.FileName);
        _viewModel.SilkroadPath = dialog.FileName;
    }

    private async void OnStartClient(object sender, RoutedEventArgs e)
    {
        if (GeneralPlugin.Instance?.Manager == null)
            return;
        await GeneralPlugin.Instance.Manager.StartClientAsync();
    }

    private void OnToggleClient(object sender, RoutedEventArgs e)
    {
        if (!ClientManager.IsRunning)
            return;

        _clientVisible = !_clientVisible;
        ClientManager.SetVisible(_clientVisible);
    }

    private async void OnStartClientless(object sender, RoutedEventArgs e)
    {
        if (GeneralManager.IsClientless)
            await GeneralManager.DisconnectAsync();
        else
            await GeneralManager.StartClientlessAsync();
    }
}
