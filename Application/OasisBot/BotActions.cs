using System;
using System.Net;
using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Event;
using RSBot.Core.PlayerConfigProfile;
using RSBot.Views;
using SDUI.Controls;

namespace RSBot;

/// <summary>
///     Actions of the main window, shared by the classic and the new user interface.
/// </summary>
internal static class BotActions
{
    public static void ToggleBot()
    {
        if (!CanControlBot())
            return;

        if (!Kernel.Bot.Running)
            Start();
        else
            Stop();
    }

    /// <summary>
    ///     Moves the active training area to the player before starting. Stops a running bot.
    /// </summary>
    public static void ToggleBotAtCurrentPosition()
    {
        if (!CanControlBot())
            return;

        if (Kernel.Bot.Running)
        {
            Stop();
            return;
        }

        var pos = Game.Player.Position;

        var currentArea = PlayerConfig.Profile.Training.Areas.Find(a => a.IsActive);

        if (currentArea == null)
        {
            currentArea = new TrainingAreaConfig { IsActive = true };
            PlayerConfig.Profile.Training.Areas.Add(currentArea);
        }

        currentArea.Region = pos.Region.Id;
        currentArea.X = pos.XOffset;
        currentArea.Y = pos.YOffset;
        currentArea.Z = pos.ZOffset;

        PlayerConfig.Save();

        EventManager.FireEvent("OnSetTrainingArea");

        Start();
    }

    public static void Save()
    {
        GlobalConfig.Save();
        PlayerConfig.Save();
    }

    public static void ConfigureIpBinding(IWin32Window owner)
    {
        const string title = "IP Bind";
        const string message =
            "Use your custom interface ip for connect to game.\nEnter your interface Ip:\t(default: 0.0.0.0)";

        using var dialog = new InputDialog(
            title,
            title,
            message,
            defaultValue: GlobalConfig.Profile.Bot.BindIp
        );
        if (dialog.ShowDialog(owner) != DialogResult.OK)
            return;

        if (!IPAddress.TryParse(dialog.Value.ToString(), out var ipAddress))
        {
            MessageBox.Show(
                owner,
                "The IP address is incorrect or cannot be verified.You can try like '0.0.0.0'."
            );
            return;
        }

        GlobalConfig.Profile.Bot.BindIp = ipAddress.ToString();
        GlobalConfig.Save();
    }

    /// <summary>
    ///     Ends the process. Only returns if the user cancels the exit dialog.
    /// </summary>
    public static void Exit(IWin32Window owner)
    {
        if (Kernel.Proxy == null || !Kernel.Proxy.ClientConnected || !GeneralConfig.Profile.ShowExitDialog)
        {
            Save();
            Environment.Exit(0);
        }

        using var exitDialog = new ExitDialog();
        if (exitDialog.ShowDialog(owner) != DialogResult.Yes)
            return;

        Save();
        ClientManager.Kill();

        Environment.Exit(0);
    }

    private static bool CanControlBot()
    {
        if (Kernel.Proxy == null)
            return false;

        if (!Kernel.Proxy.IsConnectedToAgentserver)
            return false;

        if (Kernel.Bot == null)
        {
            Log.NotifyLang("NotifyPleaseSelectProperBotBase");
            return false;
        }

        if (Game.Player == null)
        {
            Log.WarnLang("NotifyPlayerWasNull");
            return false;
        }

        return true;
    }

    private static void Start()
    {
        Kernel.Bot.Start();

        Log.StatusLang("Running");
    }

    private static void Stop()
    {
        Log.NotifyLang("StopingBot", Kernel.Bot.BotbaseView?.DisplayName);

        Kernel.Bot.Stop();
        Log.StatusLang("Ready");
    }
}
