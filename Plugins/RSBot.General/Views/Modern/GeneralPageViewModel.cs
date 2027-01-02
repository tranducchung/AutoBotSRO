using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.GlobalConfigProfile;

namespace RSBot.General.Views.Modern;

public sealed class GeneralPageViewModel : INotifyPropertyChanged
{
    private bool _loading;

    public GeneralPageViewModel()
    {
        Load();
    }

    public event PropertyChangedEventHandler PropertyChanged;

    private void Notify(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Load()
    {
        var bot = GlobalConfig.Profile.Bot;
        _loading = true;
        SilkroadPath = Path.Combine(bot == null ? string.Empty : GlobalConfig.Profile.SilkroadDirectory,
            bot == null ? string.Empty : GlobalConfig.Profile.SilkroadExecutable);
        StartBot = bot.StartBot;
        UseReturnScroll = bot.UseReturnScroll;
        StayConnected = bot.StayConnected;
        TrayWhenMinimize = bot.TrayWhenMinimize;
        HideOnStartClient = bot.HideOnStartClient;
        EnableLoginDelay = bot.EnableLoginDelay;
        LoginDelay = bot.LoginDelay;
        EnableWaitAfterDc = bot.EnableWaitAfterDC;
        WaitAfterDc = bot.WaitAfterDC;
        EnableStaticCaptcha = bot.EnableStaticCaptcha;
        StaticCaptcha = bot.StaticCaptcha;
        EnableAutoLogin = bot.EnableAutomatedLogin;
        CharacterAutoSelect = bot.CharacterAutoSelect;
        CharacterAutoSelectFirst = bot.CharacterAutoSelectFirst;
        CharacterAutoSelectHigher = bot.CharacterAutoSelectHigher;
        AutoHidePendingWindow = bot.AutoHidePendingWindow;
        PendingEnableQueueLogs = bot.PendingEnableQueueLogs;
        EnableQueueNotification = bot.EnableQueueNotification;
        QueueLeft = bot.QueueLeft;
        ClientTypeIndex = (int)bot.ClientType;
        _loading = false;
    }

    private string _silkroadPath;
    public string SilkroadPath
    {
        get => _silkroadPath;
        set { _silkroadPath = value; Notify(nameof(SilkroadPath)); }
    }

    public string[] ClientTypes { get; } =
        Enum.GetNames(typeof(GameClientType));

    private int _clientTypeIndex;
    public int ClientTypeIndex
    {
        get => _clientTypeIndex;
        set
        {
            _clientTypeIndex = value;
            Notify(nameof(ClientTypeIndex));
            if (!_loading)
            {
                GlobalConfig.Profile.Bot.ClientType = (GameClientType)value;
                Game.ClientType = (GameClientType)value;
                Save();
            }
        }
    }

    private bool _startBot;
    public bool StartBot
    {
        get => _startBot;
        set { SetBool(ref _startBot, value, nameof(StartBot), bot => bot.StartBot = value); }
    }

    private bool _useReturnScroll;
    public bool UseReturnScroll
    {
        get => _useReturnScroll;
        set { SetBool(ref _useReturnScroll, value, nameof(UseReturnScroll), bot => bot.UseReturnScroll = value); }
    }

    private bool _stayConnected;
    public bool StayConnected
    {
        get => _stayConnected;
        set { SetBool(ref _stayConnected, value, nameof(StayConnected), bot => bot.StayConnected = value); }
    }

    private bool _trayWhenMinimize;
    public bool TrayWhenMinimize
    {
        get => _trayWhenMinimize;
        set { SetBool(ref _trayWhenMinimize, value, nameof(TrayWhenMinimize), bot => bot.TrayWhenMinimize = value); }
    }

    private bool _hideOnStartClient;
    public bool HideOnStartClient
    {
        get => _hideOnStartClient;
        set { SetBool(ref _hideOnStartClient, value, nameof(HideOnStartClient), bot => bot.HideOnStartClient = value); }
    }

    private bool _enableLoginDelay;
    public bool EnableLoginDelay
    {
        get => _enableLoginDelay;
        set { SetBool(ref _enableLoginDelay, value, nameof(EnableLoginDelay), bot => bot.EnableLoginDelay = value); }
    }

    private decimal _loginDelay;
    public decimal LoginDelay
    {
        get => _loginDelay;
        set
        {
            _loginDelay = value;
            Notify(nameof(LoginDelay));
            if (!_loading)
            {
                GlobalConfig.Profile.Bot.LoginDelay = value;
                Save();
            }
        }
    }

    private bool _enableWaitAfterDc;
    public bool EnableWaitAfterDc
    {
        get => _enableWaitAfterDc;
        set { SetBool(ref _enableWaitAfterDc, value, nameof(EnableWaitAfterDc), bot => bot.EnableWaitAfterDC = value); }
    }

    private decimal _waitAfterDc;
    public decimal WaitAfterDc
    {
        get => _waitAfterDc;
        set
        {
            _waitAfterDc = value;
            Notify(nameof(WaitAfterDc));
            if (!_loading)
            {
                GlobalConfig.Profile.Bot.WaitAfterDC = value;
                Save();
            }
        }
    }

    private bool _enableStaticCaptcha;
    public bool EnableStaticCaptcha
    {
        get => _enableStaticCaptcha;
        set { SetBool(ref _enableStaticCaptcha, value, nameof(EnableStaticCaptcha), bot => bot.EnableStaticCaptcha = value); }
    }

    private string _staticCaptcha;
    public string StaticCaptcha
    {
        get => _staticCaptcha;
        set
        {
            _staticCaptcha = value;
            Notify(nameof(StaticCaptcha));
            if (!_loading)
            {
                GlobalConfig.Profile.Bot.StaticCaptcha = value ?? string.Empty;
                Save();
            }
        }
    }

    private bool _enableAutoLogin;
    public bool EnableAutoLogin
    {
        get => _enableAutoLogin;
        set { SetBool(ref _enableAutoLogin, value, nameof(EnableAutoLogin), bot => bot.EnableAutomatedLogin = value); }
    }

    private bool _characterAutoSelect;
    public bool CharacterAutoSelect
    {
        get => _characterAutoSelect;
        set { SetBool(ref _characterAutoSelect, value, nameof(CharacterAutoSelect), bot => bot.CharacterAutoSelect = value); }
    }

    private bool _characterAutoSelectFirst;
    public bool CharacterAutoSelectFirst
    {
        get => _characterAutoSelectFirst;
        set
        {
            SetBool(ref _characterAutoSelectFirst, value, nameof(CharacterAutoSelectFirst), bot => bot.CharacterAutoSelectFirst = value);
            if (!_loading && value)
                CharacterAutoSelectHigher = false;
        }
    }

    private bool _characterAutoSelectHigher;
    public bool CharacterAutoSelectHigher
    {
        get => _characterAutoSelectHigher;
        set
        {
            SetBool(ref _characterAutoSelectHigher, value, nameof(CharacterAutoSelectHigher), bot => bot.CharacterAutoSelectHigher = value);
            if (!_loading && value)
                CharacterAutoSelectFirst = false;
        }
    }

    private bool _autoHidePendingWindow;
    public bool AutoHidePendingWindow
    {
        get => _autoHidePendingWindow;
        set { SetBool(ref _autoHidePendingWindow, value, nameof(AutoHidePendingWindow), bot => bot.AutoHidePendingWindow = value); }
    }

    private bool _pendingEnableQueueLogs;
    public bool PendingEnableQueueLogs
    {
        get => _pendingEnableQueueLogs;
        set { SetBool(ref _pendingEnableQueueLogs, value, nameof(PendingEnableQueueLogs), bot => bot.PendingEnableQueueLogs = value); }
    }

    private bool _enableQueueNotification;
    public bool EnableQueueNotification
    {
        get => _enableQueueNotification;
        set { SetBool(ref _enableQueueNotification, value, nameof(EnableQueueNotification), bot => bot.EnableQueueNotification = value); }
    }

    private decimal _queueLeft;
    public decimal QueueLeft
    {
        get => _queueLeft;
        set
        {
            _queueLeft = value;
            Notify(nameof(QueueLeft));
            if (!_loading)
            {
                GlobalConfig.Profile.Bot.QueueLeft = value;
                Save();
            }
        }
    }

    private void SetBool(ref bool field, bool value, string propertyName, Action<RSBot.Core.GlobalConfigProfile.BotConfig> apply)
    {
        field = value;
        Notify(propertyName);
        if (_loading)
            return;
        apply(GlobalConfig.Profile.Bot);
        Save();
    }

    private void Save()
    {
        GlobalConfig.Save();
    }
}
