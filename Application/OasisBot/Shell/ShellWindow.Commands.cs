using System;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RSBot.Core;
using RSBot.Core.Components;
using EventManager = RSBot.Core.Event.EventManager;
using RSBot.Core.PlayerConfigProfile;
using RSBot.Views;
using RSBot.Views.Dialog;
using SDUI.Helpers;
using Forms = System.Windows.Forms;

namespace RSBot.Shell;

public partial class ShellWindow
{
    private WindowOwner Win32Owner => new(new System.Windows.Interop.WindowInteropHelper(this).Handle);

    private void InitializeMenus()
    {
        SidebarMenu.IsChecked = GlobalConfig.Profile.ShowSidebar;
        PythonPluginsMenu.IsChecked = GlobalConfig.Profile.ShowPythonPlugins;

        LanguageMenu.Items.Clear();
        foreach (var language in LanguageManager.GetLanguages())
        {
            var item = new MenuItem
            {
                Header = language.Value,
                Tag = language.Key,
                IsCheckable = true,
                IsChecked = Kernel.Language == language.Key,
            };
            item.Click += OnLanguageSelected;
            LanguageMenu.Items.Add(item);
        }
    }

    private void OnSelectProfile(object sender, RoutedEventArgs e)
    {
        using var dialog = new ProfileSelectionDialog
        {
            StartPosition = Forms.FormStartPosition.CenterParent,
            ShowInTaskbar = false,
        };
        if (dialog.ShowDialog(Win32Owner) != Forms.DialogResult.OK)
            return;

        if (dialog.SelectedProfile == ProfileManager.SelectedProfile)
            return;

        var oldSroPath = GlobalConfig.Profile.SilkroadDirectory;
        var newSroPath = GlobalConfig.GetSilkroadDirectoryFromProfile(
            ProfileManager.GetProfileFile(dialog.SelectedProfile)
        );

        if (oldSroPath != newSroPath)
        {
            var restart = Forms.MessageBox.Show(
                Win32Owner,
                "This profile references to a different client, do you want to restart the bot?",
                "Restart bot?",
                Forms.MessageBoxButtons.OKCancel,
                Forms.MessageBoxIcon.Warning
            );
            if (restart == Forms.DialogResult.OK)
            {
                ProfileManager.SetSelectedProfile(dialog.SelectedProfile);
                Forms.Application.Restart();
                Environment.Exit(0);
            }
        }

        ProfileManager.SetSelectedProfile(dialog.SelectedProfile);
        GeneralConfig.Load();
        GlobalConfig.Load();
        Kernel.Language = GeneralConfig.Profile.Language;
        ProfileText.Text = $"Profile: {dialog.SelectedProfile}";

        EventManager.FireEvent("OnProfileChanged");
        RefreshTranslations();
        ApplySidebarPreference();
        ApplyTheme();

        if (Game.Player != null)
        {
            PlayerConfig.Load(Game.Player.Name);
            EventManager.FireEvent("OnLoadCharacter");
        }
    }

    private void OnLanguageSelected(object sender, RoutedEventArgs e)
    {
        var selected = (MenuItem)sender;
        Kernel.Language = selected.Tag.ToString();
        GeneralConfig.Profile.Language = Kernel.Language;
        GeneralConfig.Save();
        GlobalConfig.Save();

        foreach (var item in LanguageMenu.Items.OfType<MenuItem>())
            item.IsChecked = item == selected;

        RefreshTranslations();
    }

    private void RefreshTranslations()
    {
        foreach (var page in _pages)
            page.Translate();
    }

    private void OnAutoTheme(object sender, RoutedEventArgs e)
    {
        if (!WindowsHelper.IsModern)
        {
            Forms.MessageBox.Show(
                Win32Owner,
                "Unfortunately, it does not support this mode because your operating system is outdated!",
                "Warning",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Warning
            );
            return;
        }

        GeneralConfig.Profile.AutoTheme = true;
        GeneralConfig.Save();
        ApplyTheme();
    }

    private void OnLightTheme(object sender, RoutedEventArgs e) => SetTheme(Main.LightThemeColor);

    private void OnDarkTheme(object sender, RoutedEventArgs e) => SetTheme(Main.DarkThemeColor);

    private void OnCustomTheme(object sender, RoutedEventArgs e)
    {
        using var colorDialog = new Forms.ColorDialog
        {
            CustomColors = GlobalConfig.Profile.CustomColors,
        };
        if (colorDialog.ShowDialog(Win32Owner) != Forms.DialogResult.OK)
            return;

        GlobalConfig.Profile.CustomColors = colorDialog.CustomColors;
        GlobalConfig.Profile.ThemeColor = colorDialog.Color.ToArgb();
        SetTheme(colorDialog.Color);
    }

    private void SetTheme(Color color)
    {
        GeneralConfig.Profile.AutoTheme = false;
        GeneralConfig.Save();
        GlobalConfig.Profile.ThemeColor = color.ToArgb();
        GlobalConfig.Save();
        ApplyTheme();
    }

    private void OnConfigureProxy(object sender, RoutedEventArgs e)
    {
        using var dialog = new ConfigDialog();
        dialog.ShowDialog(Win32Owner);
    }

    private void OnConfigureIpBinding(object sender, RoutedEventArgs e) =>
        BotActions.ConfigureIpBinding(Win32Owner);

    private void OnToggleSidebar(object sender, RoutedEventArgs e)
    {
        GlobalConfig.Profile.ShowSidebar = SidebarMenu.IsChecked;
        GlobalConfig.Save();
        ApplySidebarPreference();
    }

    private void ApplySidebarPreference()
    {
        SidebarMenu.IsChecked = GlobalConfig.Profile.ShowSidebar;
        Sidebar.Visibility = SidebarMenu.IsChecked ? Visibility.Visible : Visibility.Collapsed;
        SidebarColumn.Width = SidebarMenu.IsChecked ? new GridLength(300) : new GridLength(0);
        ConstrainHostedControls();
    }

    private void OnTogglePythonPlugins(object sender, RoutedEventArgs e)
    {
        GlobalConfig.Profile.ShowPythonPlugins = PythonPluginsMenu.IsChecked;
        GlobalConfig.Save();

        var pythonPage = _pages.FirstOrDefault(page => page.Key == "RSBot.Python");
        if (pythonPage == null)
            return;

        pythonPage.IsVisible = PythonPluginsMenu.IsChecked;
        if (!pythonPage.IsVisible && Navigation.SelectedItem == pythonPage)
            Navigation.SelectedItem = _pages.FirstOrDefault(
                page => page.IsVisible && page.IsAvailable
            );
        _pageView.Refresh();
    }

    private void OnShowScriptRecorder(object sender, RoutedEventArgs e) =>
        new ScriptRecorder().Show();

    private void OnShowAbout(object sender, RoutedEventArgs e)
    {
        using var dialog = new AboutDialog();
        dialog.ShowDialog(Win32Owner);
    }

    private void OnExit(object sender, RoutedEventArgs e) => BotActions.Exit(Win32Owner);
}
