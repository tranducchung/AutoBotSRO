using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using RSBot.Core;
using RSBot.Core.Components.Command;

namespace RSBot;

/// <summary>
///     Accepts commands of the OasisBot manager for this process.
/// </summary>
internal static class ControlPipe
{
    private static int _started;

    public static void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            return;

        _ = Task.Run(ListenAsync);
    }

    private static async Task ListenAsync()
    {
        while (true)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    $"OasisBot.Control.{Environment.ProcessId}",
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly
                );
                await pipe.WaitForConnectionAsync();

                using var reader = new StreamReader(pipe);
                using var writer = new StreamWriter(pipe) { AutoFlush = true };
                var command = await reader.ReadLineAsync();

                if (command != "start-client")
                {
                    await writer.WriteLineAsync("ERROR Unknown command");
                    continue;
                }

                CLIManager.Execute(command, []);
                await writer.WriteLineAsync("OK");
            }
            catch (Exception ex)
            {
                Log.Error($"Manager command pipe failed: {ex.Message}");
                await Task.Delay(1000);
            }
        }
    }
}
