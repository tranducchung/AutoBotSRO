using System;
using System.Threading;
using System.Windows.Forms;

namespace RSBot.Manager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Two managers would restart the same bots twice.
        using var mutex = new Mutex(true, @"Local\OasisBot.Manager", out var isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show("OasisBot Manager đang chạy.", "OasisBot Manager");
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new MainWindow());
    }
}
