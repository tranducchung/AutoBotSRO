using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace RSBot.Manager;

internal enum BotState
{
    Stopped,
    Queued,
    Running,
    Closing,
    Failed,
}

internal sealed class BotInstance
{
    public string Profile { get; set; }
    public BotSettings Settings { get; init; }
    public BotState State { get; set; }
    public string Note { get; set; } = string.Empty;
    public Process Process { get; set; }
    public long QueueOrder { get; set; }
    public DateTime CloseRequestedAt { get; set; }
    public Queue<DateTime> Restarts { get; } = new();

    /// <summary>
    ///     Neither running nor waiting to be started.
    /// </summary>
    public bool IsOff => State is BotState.Stopped or BotState.Failed;
}

/// <summary>
///     Owns the bot processes. Not thread safe; drive it from the UI thread.
/// </summary>
internal sealed class BotSupervisor
{
    private static readonly TimeSpan RestartWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(30);

    private readonly ManagerSettings _settings;
    private readonly string _botPath;
    private readonly string _userDirectory;
    private readonly Action _saveSettings;
    private readonly Func<DateTime> _utcNow;
    private readonly List<BotInstance> _bots = [];

    private DateTime _lastLaunch = DateTime.MinValue;
    private long _queueCounter;

    public BotSupervisor(
        ManagerSettings settings,
        string botPath,
        string userDirectory,
        Action saveSettings,
        Func<DateTime> utcNow = null
    )
    {
        _settings = settings;
        _botPath = botPath;
        _userDirectory = userDirectory;
        _saveSettings = saveSettings;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);

        foreach (var (profile, botSettings) in _settings.Bots.ToList())
        {
            var bot = new BotInstance { Profile = profile, Settings = botSettings ?? new BotSettings() };
            _bots.Add(bot);
            Attach(bot);
        }
    }

    public IReadOnlyList<BotInstance> Bots => _bots;

    /// <summary>
    ///     Returns <c>false</c> if another group already has that name.
    /// </summary>
    public bool AddGroup(ServerGroup group)
    {
        if (_settings.FindGroup(group.Name) != null)
            return false;

        _settings.Groups.Add(group);
        _saveSettings();

        return true;
    }

    /// <summary>
    ///     Changes apply to a bot the next time it is started.
    /// </summary>
    public bool UpdateGroup(ServerGroup group, ServerGroup changes)
    {
        var sameName = _settings.FindGroup(changes.Name);
        if (sameName != null && sameName != group)
            return false;

        foreach (var bot in _bots.Where(bot => _settings.FindGroup(bot.Settings.Group) == group))
            bot.Settings.Group = changes.Name;

        group.Name = changes.Name;
        group.ClientPath = changes.ClientPath;
        group.ClientType = changes.ClientType;
        _saveSettings();

        return true;
    }

    /// <summary>
    ///     Only an empty group can be removed.
    /// </summary>
    public bool RemoveGroup(ServerGroup group)
    {
        if (_bots.Any(bot => _settings.FindGroup(bot.Settings.Group) == group))
            return false;

        _settings.Groups.Remove(group);
        _saveSettings();

        return true;
    }

    /// <summary>
    ///     Returns <c>null</c> if the profile is already listed.
    /// </summary>
    public BotInstance Add(string profile, ServerGroup group)
    {
        var settings = new BotSettings { Group = group.Name };
        if (!_settings.Bots.TryAdd(profile, settings))
            return null;

        var bot = new BotInstance { Profile = profile, Settings = settings };
        _bots.Add(bot);
        _saveSettings();

        return bot;
    }

    /// <summary>
    ///     Removes an inactive bot from the list. The profile data of the bot is kept.
    /// </summary>
    public bool Remove(BotInstance bot)
    {
        if (!bot.IsOff)
            return false;

        _bots.Remove(bot);
        _settings.Bots.Remove(bot.Profile);
        _saveSettings();

        return true;
    }

    /// <summary>
    ///     Renames the profile of the bot, including its data. Returns <c>null</c> on success,
    ///     otherwise the reason.
    /// </summary>
    public string Rename(BotInstance bot, string newName)
    {
        if (!bot.IsOff)
            return "Hãy đóng bot trước khi đổi tên.";

        // A bot started by hand could use this profile and would write the old files again.
        if (HasUnmanagedBot())
            return "Hãy đóng các bot mở bằng tay trước khi đổi tên.";

        if (!ProfileCatalog.IsValidName(newName))
            return "Tên profile không hợp lệ.";

        var oldName = bot.Profile;
        var isSameProfile = newName.Equals(oldName, StringComparison.OrdinalIgnoreCase);
        if (!isSameProfile && (_settings.Bots.ContainsKey(newName) || ProfileCatalog.Exists(_userDirectory, newName)))
            return $"Profile {newName} đã tồn tại.";

        try
        {
            ProfileCatalog.Rename(_userDirectory, oldName, newName);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return $"Không đổi tên được: {ex.Message}";
        }

        _settings.Bots.Remove(oldName);
        _settings.Bots[newName] = bot.Settings;
        bot.Profile = newName;
        bot.Note = string.Empty;
        _saveSettings();

        return null;
    }

    private bool HasUnmanagedBot()
    {
        var managed = _bots.Where(bot => bot.Process != null).Select(bot => bot.Process.Id).ToHashSet();
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(_botPath));
        var found = processes.Any(process => !managed.Contains(process.Id));

        foreach (var process in processes)
            process.Dispose();

        return found;
    }

    public void Start(BotInstance bot, bool launchClient)
    {
        if (!bot.IsOff)
            return;

        bot.Settings.LaunchClient = launchClient;
        bot.Restarts.Clear();
        bot.Note = string.Empty;
        Enqueue(bot);
        _saveSettings();
    }

    /// <summary>
    ///     Starts a game client without creating a second bot process.
    /// </summary>
    public async Task StartClientAsync(BotInstance bot)
    {
        if (bot.IsOff)
        {
            Start(bot, launchClient: true);
            return;
        }

        if (bot.State == BotState.Queued)
        {
            bot.Settings.LaunchClient = true;
            _saveSettings();
            return;
        }

        if (bot.State == BotState.Closing)
        {
            bot.Note = "Bot đang đóng, không thể bật client.";
            return;
        }

        if (FindClientWindow(bot) != IntPtr.Zero)
        {
            bot.Note = "Client đã chạy.";
            return;
        }

        var processId = bot.Process.Id;
        var error = await ControlPipeClient.SendAsync(processId, "start-client");

        // The bot may have exited while waiting for the answer.
        if (bot.Process?.Id == processId)
            bot.Note = error == null ? "Đã yêu cầu bật client." : $"Không gửi được lệnh bật client: {error}";
    }

    /// <summary>
    ///     Returns <see cref="IntPtr.Zero" /> if the bot has no game client window.
    /// </summary>
    public IntPtr FindClientWindow(BotInstance bot)
    {
        if (bot.Process == null)
            return IntPtr.Zero;

        return ProcessTree
            .FindDescendants(bot.Process.Id, ClientExecutables(bot.Profile))
            .Select(WindowControl.FindClientWindow)
            .FirstOrDefault(window => window != IntPtr.Zero);
    }

    /// <summary>
    ///     Asks the bot to close like a user would, so it can save its settings and confirm.
    /// </summary>
    public void Close(BotInstance bot)
    {
        if (bot.State == BotState.Queued)
            SetStopped(bot);

        if (bot.Process == null || bot.Process.HasExited)
            return;

        if (!WindowControl.Close(bot.Process))
        {
            bot.Note = "Chưa đóng được: bot đang tải hoặc có hộp thoại đang mở";
            return;
        }

        bot.State = BotState.Closing;
        bot.CloseRequestedAt = _utcNow();
        bot.Note = string.Empty;
    }

    public void Tick()
    {
        foreach (var bot in _bots)
        {
            if (bot.Process == null)
                continue;

            if (bot.Process.HasExited)
            {
                OnExited(bot);
            }
            else if (bot.State == BotState.Closing && _utcNow() - bot.CloseRequestedAt >= CloseTimeout)
            {
                bot.State = BotState.Running;
                bot.Note = "Bot chưa đóng, hãy kiểm tra hộp thoại xác nhận";
            }
        }

        LaunchNext();
    }

    private void Enqueue(BotInstance bot)
    {
        bot.State = BotState.Queued;
        bot.QueueOrder = ++_queueCounter;
    }

    private static void SetStopped(BotInstance bot)
    {
        bot.State = BotState.Stopped;
        bot.Note = string.Empty;
    }

    // Bots share Profiles.json, so they must not start at the same moment.
    private void LaunchNext()
    {
        var next = _bots.Where(bot => bot.State == BotState.Queued).MinBy(bot => bot.QueueOrder);
        if (next == null || _utcNow() - _lastLaunch < TimeSpan.FromSeconds(_settings.LaunchDelaySeconds))
            return;

        _lastLaunch = _utcNow();
        Launch(next);
    }

    private void Launch(BotInstance bot)
    {
        var group = _settings.FindGroup(bot.Settings.Group);
        if (group == null)
        {
            Fail(bot, "Profile chưa thuộc nhóm nào, hãy xóa rồi thêm lại vào một nhóm");
            return;
        }

        if (!File.Exists(group.ClientPath))
        {
            Fail(bot, $"Không tìm thấy client của nhóm: {group.ClientPath}");
            return;
        }

        try
        {
            ProfileCatalog.ApplyClient(_userDirectory, bot.Profile, group);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            Fail(bot, $"Không ghi được cấu hình profile: {ex.Message}");
            return;
        }

        var startInfo = new ProcessStartInfo(_botPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_botPath),
        };
        // Without the switch the user starts the game client from the bot.
        startInfo.ArgumentList.Add("-p");
        startInfo.ArgumentList.Add(bot.Profile);
        if (bot.Settings.LaunchClient)
            startInfo.ArgumentList.Add("--launch-client");

        try
        {
            bot.Process = Process.Start(startInfo);
            bot.Settings.ProcessId = bot.Process.Id;
            bot.Settings.ProcessStartTimeUtc = bot.Process.StartTime.ToUniversalTime();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Fail(bot, $"Không mở được bot: {ex.Message}");
            return;
        }

        bot.State = BotState.Running;
        _saveSettings();
    }

    private static void Fail(BotInstance bot, string reason)
    {
        bot.State = BotState.Failed;
        bot.Note = reason;
    }

    private void Attach(BotInstance bot)
    {
        if (bot.Settings.ProcessId is not { } processId)
            return;

        try
        {
            var process = Process.GetProcessById(processId);

            // Holding a handle keeps the exit code readable after the process ends.
            _ = process.SafeHandle;

            var startTimeDifference = process.StartTime.ToUniversalTime() - bot.Settings.ProcessStartTimeUtc;
            if (
                process.ProcessName.Equals(
                    Path.GetFileNameWithoutExtension(_botPath),
                    StringComparison.OrdinalIgnoreCase
                )
                && startTimeDifference.Duration() < TimeSpan.FromSeconds(1)
            )
            {
                bot.Process = process;
                bot.State = BotState.Running;
                return;
            }

            process.Dispose();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { }

        bot.Settings.ProcessId = null;
        _saveSettings();
    }

    private void OnExited(BotInstance bot)
    {
        var exitCode = bot.Process.ExitCode;

        // The bot exits with 0 when its window is closed by the user.
        var closedOnPurpose = bot.State == BotState.Closing || exitCode == 0;

        // After a clean exit the bot has already decided what happens to its client.
        Release(bot, killGameProcesses: exitCode != 0);

        if (closedOnPurpose)
        {
            SetStopped(bot);
            return;
        }

        while (bot.Restarts.Count > 0 && _utcNow() - bot.Restarts.Peek() >= RestartWindow)
            bot.Restarts.Dequeue();

        var reason = $"Bot thoát bất thường (mã 0x{exitCode:X})";
        if (!bot.Settings.AutoRestart)
        {
            bot.State = BotState.Failed;
            bot.Note = reason;
        }
        else if (bot.Restarts.Count >= _settings.MaxRestarts)
        {
            bot.State = BotState.Failed;
            bot.Note = $"{reason}, đã mở lại {bot.Restarts.Count} lần trong 10 phút nên dừng";
        }
        else
        {
            bot.Restarts.Enqueue(_utcNow());
            Enqueue(bot);
            bot.Note = $"{reason}, mở lại lần {bot.Restarts.Count}/{_settings.MaxRestarts}";
        }
    }

    private List<string> ClientExecutables(string profile)
    {
        var executables = new List<string> { "sro_client.exe" };
        var configured = ProfileCatalog.ReadClientExecutable(_userDirectory, profile);
        if (!string.IsNullOrWhiteSpace(configured))
            executables.Add(configured);

        return executables;
    }

    /// <summary>
    ///     Cleans up after a bot that is gone, including the game client it left behind.
    /// </summary>
    private void Release(BotInstance bot, bool killGameProcesses)
    {
        if (killGameProcesses)
            ProcessTree.KillDescendants(
                bot.Process.Id,
                bot.Settings.ProcessStartTimeUtc,
                [.. ClientExecutables(bot.Profile), "XigncodeHost.exe"]
            );

        bot.Process.Dispose();
        bot.Process = null;
        bot.Settings.ProcessId = null;
        _saveSettings();
    }
}
