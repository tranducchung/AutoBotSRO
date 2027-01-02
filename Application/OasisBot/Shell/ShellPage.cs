using System;
using System.ComponentModel;
using System.Windows.Forms;
using RSBot.UI;
using Wpf.Ui.Controls;

namespace RSBot.Shell;

/// <summary>
///     A navigation entry showing a WinForms view of a plugin or botbase.
/// </summary>
internal sealed class ShellPage : IUiPage, INotifyPropertyChanged
{
    private readonly Func<object> _createView;
    private readonly Func<string> _translate;
    private bool _isAvailable = true;
    private bool _isVisible = true;
    private string _title;

    private ShellPage(Func<object> createView, Func<string> translate)
    {
        _createView = createView;
        _translate = translate;
    }

    public event PropertyChangedEventHandler PropertyChanged;

    public string Key { get; private init; }

    public string Title
    {
        get => _title;
        private set
        {
            _title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }

    public string GroupName { get; private init; }

    public UiPageGroup Group { get; private init; }

    public int GroupOrder { get; private init; }

    public int Order { get; private init; }

    public string Icon { get; private init; }

    public bool IsTab { get; private init; }

    public bool RequiresIngame { get; private init; }

    public SymbolRegular WpfIcon { get; private init; }

    /// <summary>
    ///     Is <c>null</c> until <see cref="CreateView" /> was called.
    /// </summary>
    public object View { get; private set; }

    public Control FormsView => View as Control;

    public System.Drawing.Size DesignSize { get; private set; }

    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            _isAvailable = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAvailable)));
        }
    }

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            _isVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }
    }

    public static ShellPage Create(
        string key,
        int order,
        string title,
        bool isTab,
        bool requiresIngame,
        Func<object> createView,
        Func<string> translate,
        UiPageGroup? metadataGroup = null,
        int? metadataGroupOrder = null,
        string metadataIcon = null
    )
    {
        var (fallbackGroup, fallbackGroupOrder, fallbackGroupName, fallbackIcon, fallbackWpfIcon) = key switch
        {
            "RSBot.Skills" => (
                UiPageGroup.Automation,
                0,
                "TỰ ĐỘNG",
                "flash",
                SymbolRegular.Flash24
            ),
            "RSBot.Protection" => (
                UiPageGroup.Automation,
                0,
                "TỰ ĐỘNG",
                "shield",
                SymbolRegular.Shield24
            ),
            "RSBot.Party" => (
                UiPageGroup.Automation,
                0,
                "TỰ ĐỘNG",
                "people",
                SymbolRegular.People24
            ),
            "RSBot.Inventory" => (
                UiPageGroup.Character,
                1,
                "NHÂN VẬT",
                "briefcase",
                SymbolRegular.Briefcase24
            ),
            "RSBot.Items" => (
                UiPageGroup.Character,
                1,
                "NHÂN VẬT",
                "box",
                SymbolRegular.Box24
            ),
            "RSBot.QuestLog" => (
                UiPageGroup.Character,
                1,
                "NHÂN VẬT",
                "tasks",
                SymbolRegular.TaskListSquareLtr24
            ),
            "RSBot.Map" => (UiPageGroup.World, 2, "THẾ GIỚI", "map", SymbolRegular.Map24),
            "RSBot.Chat" => (UiPageGroup.World, 2, "THẾ GIỚI", "chat", SymbolRegular.Chat24),
            "RSBot.Statistics" => (
                UiPageGroup.System,
                3,
                "HỆ THỐNG",
                "statistics",
                SymbolRegular.DataBarVertical24
            ),
            "RSBot.Python" => (
                UiPageGroup.System,
                3,
                "HỆ THỐNG",
                "puzzle",
                SymbolRegular.PuzzlePiece24
            ),
            "RSBot.Log" => (
                UiPageGroup.System,
                3,
                "HỆ THỐNG",
                "log",
                SymbolRegular.DocumentText24
            ),
            "RSBot.General" => (
                UiPageGroup.Settings,
                4,
                "CÀI ĐẶT",
                "settings",
                SymbolRegular.Settings24
            ),
            "RSBot.CommandCenter" => (
                UiPageGroup.Settings,
                4,
                "CÀI ĐẶT",
                "keyboard",
                SymbolRegular.Keyboard24
            ),
            "RSBot.ServerInfo" => (
                UiPageGroup.Settings,
                4,
                "CÀI ĐẶT",
                "server",
                SymbolRegular.Server24
            ),
            _ => (UiPageGroup.System, 3, "HỆ THỐNG", "apps", SymbolRegular.Apps24),
        };
        var group = metadataGroup ?? fallbackGroup;
        var groupOrder = metadataGroupOrder ?? fallbackGroupOrder;
        var groupName = group switch
        {
            UiPageGroup.Automation => "TỰ ĐỘNG",
            UiPageGroup.Character => "NHÂN VẬT",
            UiPageGroup.World => "THẾ GIỚI",
            UiPageGroup.System => "HỆ THỐNG",
            UiPageGroup.Settings => "CÀI ĐẶT",
            _ => fallbackGroupName,
        };
        var icon = metadataIcon ?? fallbackIcon;
        var wpfIcon = icon switch
        {
            "flash" => SymbolRegular.Flash24,
            "shield" => SymbolRegular.Shield24,
            "people" => SymbolRegular.People24,
            "briefcase" => SymbolRegular.Briefcase24,
            "box" => SymbolRegular.Box24,
            "tasks" => SymbolRegular.TaskListSquareLtr24,
            "map" => SymbolRegular.Map24,
            "chat" => SymbolRegular.Chat24,
            "statistics" => SymbolRegular.DataBarVertical24,
            "puzzle" => SymbolRegular.PuzzlePiece24,
            "log" => SymbolRegular.DocumentText24,
            "settings" => SymbolRegular.Settings24,
            "keyboard" => SymbolRegular.Keyboard24,
            "server" => SymbolRegular.Server24,
            "overview" => SymbolRegular.Home24,
            _ => fallbackWpfIcon,
        };

        return new ShellPage(createView, translate)
        {
            Key = key,
            Title = title,
            Group = group,
            GroupName = groupName,
            GroupOrder = groupOrder,
            Order = order,
            Icon = icon,
            WpfIcon = wpfIcon,
            IsTab = isTab,
            RequiresIngame = requiresIngame,
        };
    }

    public static ShellPage CreateBotbase(
        string key,
        string title,
        Func<object> createView,
        Func<string> translate
    ) =>
        new(createView, translate)
        {
            Key = key,
            Title = title,
            Group = UiPageGroup.Automation,
            GroupName = "TỰ ĐỘNG",
            Order = -1,
            Icon = "bot",
            WpfIcon = SymbolRegular.Bot24,
            IsTab = true,
            RequiresIngame = true,
        };

    public object CreateView()
    {
        if (View != null)
            return View;

        View = _createView();
        if (View is Control control)
            DesignSize = control.Size;

        return View;
    }

    object IUiPage.CreateView() => CreateView();

    public void Translate()
    {
        Title = _translate?.Invoke() ?? Title;
        FormsView?.Refresh();
    }

    // Also the accessibility name of the navigation entry.
    public override string ToString() => Title;
}
