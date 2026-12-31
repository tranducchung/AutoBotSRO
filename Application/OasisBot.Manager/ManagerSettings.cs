using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace RSBot.Manager;

/// <summary>
///     One game server. Its profiles share the same client.
/// </summary>
internal sealed class ServerGroup
{
    public string Name { get; set; }
    public string ClientPath { get; set; }
    public string ClientType { get; set; }
}

internal sealed class BotSettings
{
    public string Group { get; set; }
    public bool AutoRestart { get; set; } = true;

    // Remembered so a restart after a crash opens the bot the same way.
    public bool LaunchClient { get; set; }

    // Identifies a bot that is still running after the manager was closed.
    public int? ProcessId { get; set; }
    public DateTime ProcessStartTimeUtc { get; set; }
}

internal sealed class ManagerSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private Dictionary<string, BotSettings> _bots = new(StringComparer.OrdinalIgnoreCase);

    public int LaunchDelaySeconds { get; set; } = 10;
    public int MaxRestarts { get; set; } = 3;
    public List<ServerGroup> Groups { get; set; } = [];

    // Keyed by profile name. Only profiles the user added are managed.
    public Dictionary<string, BotSettings> Bots
    {
        get => _bots;
        set => _bots = new Dictionary<string, BotSettings>(value ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public ServerGroup FindGroup(string name) =>
        Groups.Find(group => string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase));

    public static ManagerSettings Load(string path)
    {
        if (!File.Exists(path))
            return new ManagerSettings();

        try
        {
            return JsonSerializer.Deserialize<ManagerSettings>(File.ReadAllText(path)) ?? new ManagerSettings();
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".bak", true);
            return new ManagerSettings();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temporaryPath, path, true);
    }
}
