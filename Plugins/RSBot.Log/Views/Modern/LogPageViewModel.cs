using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RSBot.Core;
using RSBot.Core.Components;
using EventManager = RSBot.Core.Event.EventManager;

namespace RSBot.Log.Views.Modern;

public sealed partial class LogPageViewModel : ObservableObject
{
    private readonly object _fileLock = new();

    public LogPageViewModel()
    {
        Enabled = GlobalConfig.Profile.Bot.EnableLog;
        EventManager.SubscribeEvent("OnAddLog", new Action<string, LogLevel>(Append));
    }

    public ObservableCollection<LogEntry> Entries { get; } = new();

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private bool _showNotify = true;

    [ObservableProperty]
    private bool _showWarning = true;

    [ObservableProperty]
    private bool _showDebug = true;

    [ObservableProperty]
    private bool _showError = true;

    public bool IsDebug => Kernel.Debug;

    partial void OnEnabledChanged(bool value)
    {
        GlobalConfig.Profile.Bot.EnableLog = value;
    }

    [RelayCommand]
    private void Clear() => Entries.Clear();

    private void Append(string message, LogLevel level)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => Append(message, level));
            return;
        }

        if (!Enabled || !IsShown(level))
            return;

        var entry = new LogEntry(DateTime.Now, message, level);
        Entries.Add(entry);
        if (Entries.Count > 10_000)
            Entries.RemoveAt(0);

        AppendFile(entry);
    }

    private bool IsShown(LogLevel level) =>
        level switch
        {
            LogLevel.Notify => ShowNotify,
            LogLevel.Warning => ShowWarning,
            LogLevel.Debug => ShowDebug,
            LogLevel.Error => ShowError,
            _ => true,
        };

    private void AppendFile(LogEntry entry)
    {
        if (!Kernel.Debug)
            return;

        var file = Path.Combine(
            Kernel.BasePath,
            "User",
            "Logs",
            Game.Player == null
                ? "Environment"
                : $"{ProfileManager.SelectedProfile}-{Game.Player.Name}",
            $"{DateTime.Now:dd-MM-yyyy}.txt"
        );
        var directory = Path.GetDirectoryName(file);
        if (string.IsNullOrEmpty(directory))
            return;

        var line = new StringBuilder($"[{entry.Time:HH:mm:ss}]\t")
            .Append($"<{entry.Level}> \t{entry.Message}")
            .AppendLine()
            .ToString();

        lock (_fileLock)
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(file, line);
        }
    }
}
