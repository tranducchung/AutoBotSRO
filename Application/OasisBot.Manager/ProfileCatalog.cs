using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RSBot.Manager;

/// <summary>
///     Access to the profile files of the bot.
/// </summary>
internal static class ProfileCatalog
{
    private const string DefaultProfile = "Default";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    // These would collide with the bot's own files and folders below User.
    private static readonly string[] ReservedNames = ["Profiles", "Settings", "Logs", "_Manager"];

    /// <summary>
    ///     A profile name becomes a file name and a command line argument of the bot.
    /// </summary>
    public static bool IsValidName(string profile) =>
        !string.IsNullOrWhiteSpace(profile)
        && profile.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && !profile.StartsWith('-')
        && !profile.EndsWith('.')
        // The folder of "a.json" would collide with the settings file of "a".
        && !profile.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && !Array.Exists(ReservedNames, name => name.Equals(profile, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Whether the bot has a profile or data of that name. The bot always lists "Default",
    ///     so that one only counts if it has data.
    /// </summary>
    public static bool Exists(string userDirectory, string profile) =>
        File.Exists(Path.Combine(userDirectory, $"{profile}.json"))
        || Directory.Exists(Path.Combine(userDirectory, profile))
        || !profile.Equals(DefaultProfile, StringComparison.OrdinalIgnoreCase)
            && (ReadProfiles(userDirectory)?.Contains(profile, StringComparer.OrdinalIgnoreCase) ?? false);

    /// <summary>
    ///     Moves the data of a profile to a new name. Only call this while its bot is not running.
    /// </summary>
    public static void Rename(string userDirectory, string oldName, string newName)
    {
        var oldDirectory = Path.Combine(userDirectory, oldName);
        var newDirectory = Path.Combine(userDirectory, newName);
        var oldFile = oldDirectory + ".json";
        var newFile = newDirectory + ".json";
        var undo = new Stack<Action>();

        try
        {
            // The folder is the most likely to be locked, so it goes first.
            if (Directory.Exists(oldDirectory))
            {
                Directory.Move(oldDirectory, newDirectory);
                undo.Push(() => Directory.Move(newDirectory, oldDirectory));
            }

            if (File.Exists(oldFile))
            {
                File.Move(oldFile, newFile);
                undo.Push(() => File.Move(newFile, oldFile));
            }

            RenameInProfileList(userDirectory, oldName, newName);
        }
        catch
        {
            while (undo.TryPop(out var step))
                step();

            throw;
        }
    }

    private static void RenameInProfileList(string userDirectory, string oldName, string newName)
    {
        var path = Path.Combine(userDirectory, "Profiles.json");
        if (!File.Exists(path))
            return;

        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        if (root["Profiles"] is JsonArray profiles)
        {
            for (var i = 0; i < profiles.Count; i++)
            {
                if (oldName.Equals((string)profiles[i], StringComparison.OrdinalIgnoreCase))
                    profiles[i] = newName;
            }
        }

        if (oldName.Equals((string)root["SelectedProfile"], StringComparison.OrdinalIgnoreCase))
            root["SelectedProfile"] = newName;

        WriteJson(path, root);
    }

    private static void WriteJson(string path, JsonObject root)
    {
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, root.ToJsonString(JsonOptions));
        File.Move(temporaryPath, path, true);
    }

    /// <summary>
    ///     Returns <c>null</c> if the file cannot be read, e.g. while a bot is writing it.
    /// </summary>
    public static List<string> ReadProfiles(string userDirectory)
    {
        var path = Path.Combine(userDirectory, "Profiles.json");
        if (!File.Exists(path))
            return [DefaultProfile];

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));

            var profiles = new List<string>();
            foreach (var element in document.RootElement.GetProperty("Profiles").EnumerateArray())
            {
                var profile = element.GetString();
                if (!string.IsNullOrWhiteSpace(profile))
                    profiles.Add(profile);
            }

            if (!profiles.Exists(p => p.Equals(DefaultProfile, StringComparison.OrdinalIgnoreCase)))
                profiles.Insert(0, DefaultProfile);

            return profiles;
        }
        catch (Exception ex)
            when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Points a profile at the client of its server group, so the bot does not ask for it.
    ///     All other settings of the profile are kept. Only call this while its bot is not running.
    /// </summary>
    public static void ApplyClient(string userDirectory, string profile, ServerGroup group)
    {
        Directory.CreateDirectory(userDirectory);

        var path = Path.Combine(userDirectory, $"{profile}.json");
        var json = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        var root = string.IsNullOrWhiteSpace(json) ? new JsonObject() : JsonNode.Parse(json)!.AsObject();

        root["SilkroadDirectory"] = Path.GetDirectoryName(group.ClientPath);
        root["SilkroadExecutable"] = Path.GetFileName(group.ClientPath);

        if (root["Bot"] is not JsonObject bot)
            root["Bot"] = bot = new JsonObject();
        bot["ClientType"] = group.ClientType;

        WriteJson(path, root);
    }

    public static string ReadClientExecutable(string userDirectory, string profile)
    {
        try
        {
            var path = Path.Combine(userDirectory, $"{profile}.json");
            using var document = JsonDocument.Parse(File.ReadAllText(path));

            return document.RootElement.GetProperty("SilkroadExecutable").GetString();
        }
        catch (Exception ex)
            when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }
}
