using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Forms.Integration;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Event;
using RSBot.Core.Plugins;
using RSBot.UI;
using RSBot.Views;
using SDUI;
using SDUI.Helpers;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;
using Color = System.Drawing.Color;
using EventManager = RSBot.Core.Event.EventManager;
using Forms = System.Windows.Forms;

namespace RSBot.Shell;

/// <summary>
///     Preview of the new main window. Pages which are not rewritten yet are the WinForms views of the plugins.
/// </summary>
public partial class ShellWindow : FluentWindow, IUiPageProvider
{
    private const int HideWindowCommand = 0;

    private readonly ObservableCollection<ShellPage> _pages = new();
    private readonly ListCollectionView _pageView;

    // All views share one parent with a handle, so they can marshal to the UI thread even while hidden.
    private readonly Forms.Panel _pageContainer = new()
    {
        AutoScroll = true,
        MinimumSize = System.Drawing.Size.Empty,
    };

    private readonly Forms.NotifyIcon _notifyIcon;
    private ShellPage _botbasePage;
    private string _playerName;

    private ShellWindow()
    {
        // The plugin views rely on this, the classic main window sets it as well.
        Forms.Control.CheckForIllegalCrossThreadCalls = false;

        InitializeComponent();

        _ = _pageContainer.Handle;
        PageHost.Child = _pageContainer;
        InitializeSidebar();
        ContentGrid.SizeChanged += (_, _) => ConstrainHostedControls();

        _pageView = new ListCollectionView(_pages)
        {
            CustomSort = Comparer<ShellPage>.Create(
                (a, b) => (a.GroupOrder, a.Order).CompareTo((b.GroupOrder, b.Order))
            ),
            Filter = item => ((ShellPage)item).IsVisible,
        };
        _pageView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ShellPage.GroupName)));
        Navigation.ItemsSource = _pageView;

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = Properties.Resources.tray,
            Text = Program.AssemblyTitle,
            BalloonTipTitle = Program.AssemblyTitle,
            BalloonTipText = "OasisBot is currently running in the system tray.",
            BalloonTipIcon = Forms.ToolTipIcon.Info,
            Visible = true,
        };
        _notifyIcon.Click += (_, _) => ShowBotWindow();

        RegisterEvents();
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatch(ApplyTheme);
        Loaded += OnLoaded;
        StateChanged += OnStateChanged;
        Closing += OnClosing;
    }

    public IReadOnlyList<IUiPage> Pages => _pages.Cast<IUiPage>().ToList();

    public static void Run()
    {
        var app = new System.Windows.Application();
        app.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = ApplicationTheme.Dark });
        app.Resources.MergedDictionaries.Add(new ControlsDictionary());
        WindowsFormsHost.EnableWindowsFormsInterop();

        // The window has to subscribe to the events before the splash screen loads the plugins.
        var window = new ShellWindow();
        new Views.SplashScreen().ShowDialog();
        window.ApplyTheme();

        app.Run(window);
    }

    private void ApplyTheme()
    {
        var dark = GeneralConfig.Profile.AutoTheme
            ? WindowsHelper.IsDark()
            : System.Drawing.ColorExtentions.IsDark(Color.FromArgb(GlobalConfig.Profile.ThemeColor));

        ApplicationThemeManager.Apply(
            dark ? ApplicationTheme.Dark : ApplicationTheme.Light,
            WindowBackdropType.None
        );

        ColorScheme.BackColor = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(250, 250, 250);
        _pageContainer.BackColor = ColorScheme.BackColor;
        _sidebarRoot.BackColor = ColorScheme.BackColor;
        ApplyViewTheme(_pageContainer);
        ApplyViewTheme(_sidebarRoot);
        _pageContainer.Invalidate(true);
        _sidebarRoot.Invalidate(true);
    }

    // The color part of UIWindowBase.ChangeControlsTheme. That method also enables every control,
    // which would override what the views have disabled.
    private static void ApplyViewTheme(Forms.Control control)
    {
        if (control is Forms.RichTextBox or Forms.ListBox)
        {
            control.BackColor = ColorScheme.BackColor;
            control.ForeColor = ColorScheme.ForeColor;
        }

        WindowsHelper.UseImmersiveDarkMode(
            control.Handle,
            System.Drawing.ColorExtentions.IsDark(ColorScheme.BackColor)
        );

        foreach (Forms.Control child in control.Controls)
            ApplyViewTheme(child);
    }

    private void ConstrainHostedControls()
    {
        if (ContentGrid.ActualWidth <= 0)
            return;

        var sidebarWidth = SidebarMenu.IsChecked ? 300 : 0;
        PageHost.Width = Math.Max(1, ContentGrid.ActualWidth - 210 - sidebarWidth);
        SidebarHost.Width = Math.Max(1, sidebarWidth);
    }

    private void RegisterEvents()
    {
        EventManager.SubscribeEvent("OnLoadPlugins", LoadExtensions);
        EventManager.SubscribeEvent("OnLoadBotbases", LoadBotbases);
        EventManager.SubscribeEvent(
            "OnLoadDivisionInfo",
            new Action<RSBot.Core.Client.DivisionInfo>(OnLoadDivisionInfo)
        );
        EventManager.SubscribeEvent("OnLoadCharacter", OnLoadCharacter);
        EventManager.SubscribeEvent("OnStartBot", () => Dispatch(() => SetRunning(true)));
        EventManager.SubscribeEvent("OnStopBot", () => Dispatch(() => SetRunning(false)));
        EventManager.SubscribeEvent("OnAgentServerDisconnected", OnDisconnected);
        EventManager.SubscribeEvent("OnClientDisconnected", OnDisconnected);
        EventManager.SubscribeEvent("OnShowBotWindow", () => Dispatch(ShowBotWindow));
        EventManager.SubscribeEvent(
            "OnChangeStatusText",
            new Action<string>(text => Dispatch(() => StatusText.Text = text))
        );
        EventManager.SubscribeEvent(
            "OnShowScriptRecorder",
            new Action<int, bool>(
                (ownerId, startRecording) => Dispatch(() => new ScriptRecorder(ownerId, startRecording).Show())
            )
        );
        RegisterSidebarEvents();
    }

    private void Dispatch(Action action)
    {
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.BeginInvoke(action);
    }

    private void LoadExtensions()
    {
        foreach (var plugin in Kernel.PluginManager.Extensions.Values)
            plugin.Initialize();

        foreach (var extension in Kernel.PluginManager.ExtensionsViews.Values.OrderBy(view => view.Index))
        {
            var modernPage = extension as IUiPage;

            // Translating other views would create them, their titles stay untranslated as in the classic window.
            if (modernPage == null && extension.DisplayAsTab)
                extension.Translate();

            var title =
                modernPage?.Title
                ?? LanguageManager.GetLangBySpecificKey(
                    extension.InternalName,
                    "DisplayName",
                    extension.DisplayName
                );

            var page = ShellPage.Create(
                extension.InternalName,
                modernPage?.Order ?? extension.Index,
                title,
                extension.DisplayAsTab,
                extension.RequireIngame,
                () =>
                    modernPage != null
                        ? modernPage.CreateView()
                        : CreatePluginView(extension, title),
                () =>
                {
                    if (modernPage != null)
                    {
                        modernPage.Translate();
                        return modernPage.Title;
                    }

                    extension.Translate();
                    return LanguageManager.GetLangBySpecificKey(
                        extension.InternalName,
                        "DisplayName",
                        extension.DisplayName
                    );
                },
                modernPage?.Group,
                modernPage?.GroupOrder,
                modernPage?.Icon
            );
            page.IsVisible =
                extension.InternalName != "RSBot.Python"
                || GlobalConfig.Profile.ShowPythonPlugins;
            _pages.Add(page);

            // Same as the classic window: tabs exist right away, other views are created when opened.
            // Some of them need game data which is not loaded yet.
            if (page.IsTab)
                AttachView(page);
        }

        Navigation.SelectedItem = _pages.FirstOrDefault(page => page.IsVisible && page.Key == "RSBot.General");
    }

    private Forms.Control CreatePluginView(IPluginView extension, string title)
    {
        if (!extension.DisplayAsTab)
            extension.Translate();

        var control = extension.View;
        control.Name = extension.InternalName;
        control.Text = title;
        control.Enabled = !extension.RequireIngame || _playerName != null;

        return control;
    }

    private void LoadBotbases()
    {
        if (Kernel.BotbaseManager.Bots == null || Kernel.BotbaseManager.Bots.Count == 0)
        {
            var result = Forms.MessageBox.Show(
                LanguageManager.GetLang("NoBotbaseDetectedDesc"),
                LanguageManager.GetLang("NoBotbaseDetected"),
                Forms.MessageBoxButtons.AbortRetryIgnore,
                Forms.MessageBoxIcon.Error
            );

            if (result == Forms.DialogResult.Retry)
                Kernel.BotbaseManager.LoadAssemblies();
            else if (result == Forms.DialogResult.Abort)
                Environment.Exit(-1);
        }

        var views = Kernel.BotbaseManager.BotsViews.Values.ToList();

        BotbaseBox.ItemsSource = views;
        BotbaseBox.SelectedItem = views.FirstOrDefault(view => view.Name == GlobalConfig.Profile.Bot.BotbaseName);
    }

    private void OnBotbaseSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Kernel.Bot.Running || BotbaseBox.SelectedItem is not IBotbaseView botbaseView)
            return;

        var botbase = Kernel.BotbaseManager.Bots.Values.FirstOrDefault(bot => bot.Name == botbaseView.Name);
        if (botbase == null)
        {
            Log.Error($"Botbase [{botbaseView.Name}] could not be found!");
            return;
        }

        botbaseView.Translate();

        var modernBotbase = botbaseView as IUiPage;
        var title =
            modernBotbase?.Title
            ?? LanguageManager.GetLangBySpecificKey(botbaseView.Name, "TabText", botbaseView.TabText);
        Forms.Control control = null;
        if (modernBotbase == null)
        {
            control = botbaseView.View;
            control.Name = botbaseView.Name;
            control.Text = title;
            control.Enabled = Game.Ready;
        }

        if (_botbasePage != null)
        {
            _pages.Remove(_botbasePage);
            if (_botbasePage.FormsView != null)
                _pageContainer.Controls.Remove(_botbasePage.FormsView);
        }

        _botbasePage = ShellPage.CreateBotbase(
            botbaseView.Name,
            title,
            () => modernBotbase?.CreateView() ?? control,
            () =>
            {
                botbaseView.Translate();
                return LanguageManager.GetLangBySpecificKey(
                    botbaseView.Name,
                    "TabText",
                    botbaseView.TabText
                );
            }
        );
        _pages.Add(_botbasePage);
        AttachView(_botbasePage);

        Kernel.Bot.SetBotbase(botbase);
        GlobalConfig.Profile.Bot.BotbaseName = botbase.Name;

        if (Game.Player != null)
            EventManager.FireEvent("OnLoadCharacter");

        if (IsLoaded)
            Navigation.SelectedItem = _botbasePage;
    }

    private void AttachView(ShellPage page)
    {
        var view = page.CreateView();
        if (view is Forms.Control control)
        {
            control.Visible = false;
            control.Dock = page.IsTab ? Forms.DockStyle.Fill : Forms.DockStyle.None;
            if (!page.IsTab)
                control.Location = System.Drawing.Point.Empty;

            _pageContainer.Controls.Add(control);
            ApplyViewTheme(control);
        }
    }

    private void OnPageSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Navigation.SelectedItem is not ShellPage selected)
            return;

        if (selected.View == null)
            AttachView(selected);

        _pageContainer.AutoScrollPosition = System.Drawing.Point.Empty;
        _pageContainer.AutoScrollMinSize = selected.IsTab ? selected.DesignSize : System.Drawing.Size.Empty;

        var isModern = selected.FormsView == null;
        PageHost.Visibility = isModern ? Visibility.Collapsed : Visibility.Visible;
        ModernPageHost.Visibility = isModern ? Visibility.Visible : Visibility.Collapsed;
        ModernPageHost.Content = isModern ? selected.View : null;
        ModernPageHost.IsEnabled = !selected.RequiresIngame || _playerName != null;

        foreach (Forms.Control view in _pageContainer.Controls)
            view.Visible = view == selected.FormsView;
    }

    private void OnLoadCharacter()
    {
        _playerName = Game.Player.Name;

        var title = $"{Program.AssemblyTitle} - {_playerName}";
        if (Game.Clientless)
            title += " [Clientless]";
        if (Kernel.Debug)
            title += $" [JID = {Game.Player.JID}]";

        Dispatch(() =>
        {
            foreach (var page in _pages)
            {
                page.IsAvailable = true;
                if (page.FormsView != null)
                    page.FormsView.Enabled = true;
            }

            Title = title;
            _notifyIcon.Text = $"{Program.AssemblyTitle} - {_playerName}";
            SetConnection(Brushes.LimeGreen, "Đang trong game");
            RefreshCharacterCard();
        });

        foreach (var plugin in Kernel.PluginManager.Extensions.Values)
            plugin.OnLoadCharacter();
    }

    private void OnDisconnected()
    {
        Dispatch(() =>
        {
            var disconnected = LanguageManager.GetLang("Disconnected");

            // The manager finds bot windows by this title format.
            Title = $"{Program.AssemblyTitle} - {_playerName} - {disconnected}";
            _notifyIcon.Text = Title;
            SetConnection(Brushes.OrangeRed, disconnected);
            ResetCharacterCard();
            foreach (var page in _pages)
            {
                page.IsAvailable = true;
                if (page.FormsView != null && page.RequiresIngame)
                    page.FormsView.Enabled = false;
            }
        });
    }

    private void SetConnection(Brush color, string text)
    {
        ConnectionDot.Fill = color;
        ConnectionText.Text = text;
    }

    private void SetRunning(bool running)
    {
        StartButton.Content = running ? "Dừng" : "Bắt đầu";
        StartButton.Appearance = running ? ControlAppearance.Danger : ControlAppearance.Primary;
        StartHereButton.IsEnabled = !running;
        BotbaseBox.IsEnabled = !running;
    }

    private void OnStartStop(object sender, RoutedEventArgs e) => BotActions.ToggleBot();

    private void OnStartHere(object sender, RoutedEventArgs e) => BotActions.ToggleBotAtCurrentPosition();

    private void OnSave(object sender, RoutedEventArgs e) => BotActions.Save();

    private void EnsureOverviewPage()
    {
        if (_pages.Any(page => page.Key == "RSBot.Overview"))
            return;

        var page = ShellPage.Create(
            "RSBot.Overview",
            -20,
            "Tổng quan",
            true,
            false,
            () => new OverviewPage(),
            () => "Tổng quan",
            UiPageGroup.System,
            -1,
            "overview"
        );
        _pages.Add(page);
        AttachView(page);
        _pageView?.Refresh();
        Navigation.SelectedItem = page;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ProfileText.Text = $"Profile: {ProfileManager.SelectedProfile}";
        InitializeMenus();
        ApplySidebarPreference();
        PopulateConnectionSelection();
        EnsureOverviewPage();
        EventManager.FireEvent("OnInitialized");
    }

    private void ShowBotWindow()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
    }

    private void OnStateChanged(object sender, EventArgs e)
    {
        if (WindowState != WindowState.Minimized || !GlobalConfig.Profile.TrayWhenMinimize)
            return;

        _notifyIcon.ShowBalloonTip(1000);

        // Not Hide(): the manager shows the window with Win32 calls, and WPF would not render anything
        // while it still considers the window hidden.
        ShowWindow(new WindowInteropHelper(this).Handle, HideWindowCommand);
    }

    private void OnClosing(object sender, CancelEventArgs e)
    {
        BotActions.Exit(new WindowOwner(new WindowInteropHelper(this).Handle));
        e.Cancel = true;
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    private sealed record WindowOwner(IntPtr Handle) : Forms.IWin32Window;
}
