using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RSBot.Core;
using RSBot.Core.Event;
using EventManager = RSBot.Core.Event.EventManager;

namespace RSBot.Shell;

public partial class OverviewPage : UserControl, INotifyPropertyChanged
{
    public OverviewPage()
    {
        InitializeComponent();
        DataContext = this;
        RefreshAll();
        SubscribeEvents();
    }

    public event PropertyChangedEventHandler PropertyChanged;

    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void RefreshAll()
    {
        Dispatch(() =>
        {
            StatusText = Kernel.Bot?.Running == true ? "Đang chạy" : "Sẵn sàng";
            StatusBrush = Kernel.Bot?.Running == true ? Brushes.LimeGreen : Brushes.Gray;
            StartStopText = Kernel.Bot?.Running == true ? "Dừng" : "Bắt đầu";
            ProfileName = ProfileManagerProfileName();
            BotbaseName = Kernel.Bot?.BotbaseView?.DisplayName
                ?? Kernel.BotbaseManager?.BotsViews?.Values
                    .FirstOrDefault(view => view.Name == GlobalConfig.Profile.Bot.BotbaseName)
                    ?.DisplayName
                ?? "Chưa chọn";
            ServerName = ServerNameValue();
            RefreshCharacter();
        });
    }

    private static string ProfileManagerProfileName()
    {
        return RSBot.Core.Components.ProfileManager.SelectedProfile;
    }

    private static string ServerNameValue()
    {
        var info = Game.ReferenceManager?.DivisionInfo;
        if (info == null || info.Divisions == null || info.Divisions.Count == 0)
            return "Chưa tải";

        var divisionIndex = Math.Clamp(GlobalConfig.Profile.DivisionIndex, 0, info.Divisions.Count - 1);
        var division = info.Divisions[divisionIndex];
        if (division.GatewayServers == null || division.GatewayServers.Count == 0)
            return division.Name;
        var serverIndex = Math.Clamp(GlobalConfig.Profile.GatewayIndex, 0, division.GatewayServers.Count - 1);
        return serverIndex >= 0 ? division.GatewayServers[serverIndex] : division.Name;
    }

    private void SubscribeEvents()
    {
        EventManager.SubscribeEvent("OnStartBot", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnStopBot", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnLoadCharacter", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnLoadCharacterStats", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnUpdateHPMP", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnExpSpUpdate", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnUpdateGold", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnUpdateSP", () => Dispatch(RefreshAll));
        EventManager.SubscribeEvent("OnAgentServerDisconnected", () => Dispatch(RefreshAll));
    }

    private void RefreshCharacter()
    {
        var player = Game.Player;
        if (player == null)
        {
            CharacterName = "Chưa vào game";
            LevelText = "Lv. 0";
            HpValue = 0;
            HpMaximum = 1;
            MpValue = 0;
            MpMaximum = 1;
            ExpValue = 0;
            ExpMaximum = 1;
            HpText = "0 / 0";
            MpText = "0 / 0";
            ExpText = "0%";
            GoldText = "0";
            SkillPointsText = "0";
            StrengthText = "0";
            IntelligenceText = "0";
            return;
        }

        CharacterName = player.Name;
        LevelText = $"Lv. {player.Level}";
        HpMaximum = Math.Max(1, player.MaximumHealth);
        HpValue = player.Health;
        MpMaximum = Math.Max(1, player.MaximumMana);
        MpValue = player.Mana;
        var level = Game.ReferenceManager.GetRefLevel(player.Level);
        ExpMaximum = Math.Max(1, level?.Exp_C ?? 1);
        ExpValue = player.Experience;
        HpText = $"{player.Health:#,#0} / {player.MaximumHealth:#,#0}";
        MpText = $"{player.Mana:#,#0} / {player.MaximumMana:#,#0}";
        ExpText = $"{player.Experience / (double)ExpMaximum:P2}";
        GoldText = player.Gold.ToString("#,#0");
        SkillPointsText = player.SkillPoints.ToString("#,#0");
        StrengthText = player.Strength.ToString("#,#0");
        IntelligenceText = player.Intelligence.ToString("#,#0");
    }

    private void Dispatch(Action action)
    {
        if (Dispatcher.CheckAccess())
            action();
        else
            Dispatcher.BeginInvoke(action);
    }

    private void OnStartStop(object sender, RoutedEventArgs e) => BotActions.ToggleBot();

    private void OnStartHere(object sender, RoutedEventArgs e) => BotActions.ToggleBotAtCurrentPosition();

    private string _statusText;
    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; Notify(nameof(StatusText)); }
    }

    private Brush _statusBrush = Brushes.Gray;
    public Brush StatusBrush
    {
        get => _statusBrush;
        set { _statusBrush = value; Notify(nameof(StatusBrush)); }
    }

    private string _startStopText;
    public string StartStopText
    {
        get => _startStopText;
        set { _startStopText = value; Notify(nameof(StartStopText)); }
    }

    private string _botbaseName;
    public string BotbaseName
    {
        get => _botbaseName;
        set { _botbaseName = value; Notify(nameof(BotbaseName)); }
    }

    private string _profileName;
    public string ProfileName
    {
        get => _profileName;
        set { _profileName = value; Notify(nameof(ProfileName)); }
    }

    private string _serverName;
    public string ServerName
    {
        get => _serverName;
        set { _serverName = value; Notify(nameof(ServerName)); }
    }

    private string _characterName;
    public string CharacterName
    {
        get => _characterName;
        set { _characterName = value; Notify(nameof(CharacterName)); }
    }

    private string _levelText;
    public string LevelText
    {
        get => _levelText;
        set { _levelText = value; Notify(nameof(LevelText)); }
    }

    private long _hpMaximum = 1;
    public long HpMaximum
    {
        get => _hpMaximum;
        set { _hpMaximum = value; Notify(nameof(HpMaximum)); }
    }

    private long _hpValue;
    public long HpValue
    {
        get => _hpValue;
        set { _hpValue = value; Notify(nameof(HpValue)); }
    }

    private long _mpMaximum = 1;
    public long MpMaximum
    {
        get => _mpMaximum;
        set { _mpMaximum = value; Notify(nameof(MpMaximum)); }
    }

    private long _mpValue;
    public long MpValue
    {
        get => _mpValue;
        set { _mpValue = value; Notify(nameof(MpValue)); }
    }

    private long _expMaximum = 1;
    public long ExpMaximum
    {
        get => _expMaximum;
        set { _expMaximum = value; Notify(nameof(ExpMaximum)); }
    }

    private long _expValue;
    public long ExpValue
    {
        get => _expValue;
        set { _expValue = value; Notify(nameof(ExpValue)); }
    }

    private string _hpText;
    public string HpText
    {
        get => _hpText;
        set { _hpText = value; Notify(nameof(HpText)); }
    }

    private string _mpText;
    public string MpText
    {
        get => _mpText;
        set { _mpText = value; Notify(nameof(MpText)); }
    }

    private string _expText;
    public string ExpText
    {
        get => _expText;
        set { _expText = value; Notify(nameof(ExpText)); }
    }

    private string _goldText;
    public string GoldText
    {
        get => _goldText;
        set { _goldText = value; Notify(nameof(GoldText)); }
    }

    private string _skillPointsText;
    public string SkillPointsText
    {
        get => _skillPointsText;
        set { _skillPointsText = value; Notify(nameof(SkillPointsText)); }
    }

    private string _strengthText;
    public string StrengthText
    {
        get => _strengthText;
        set { _strengthText = value; Notify(nameof(StrengthText)); }
    }

    private string _intelligenceText;
    public string IntelligenceText
    {
        get => _intelligenceText;
        set { _intelligenceText = value; Notify(nameof(IntelligenceText)); }
    }
}
