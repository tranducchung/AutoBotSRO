using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;

namespace RSBot.Manager;

internal static class ControlPipeClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <summary>
    ///     Returns <c>null</c> if the bot accepted the command, otherwise the reason.
    /// </summary>
    public static async Task<string> SendAsync(int processId, string command)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            using var pipe = new NamedPipeClientStream(
                ".",
                $"OasisBot.Control.{processId}",
                PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly
            );
            await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);

            using var reader = new StreamReader(pipe);
            using var writer = new StreamWriter(pipe) { AutoFlush = true };
            await writer.WriteLineAsync(command.AsMemory(), timeout.Token).ConfigureAwait(false);

            var response = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            if (response == "OK")
                return null;

            return string.IsNullOrWhiteSpace(response) ? "Bot không phản hồi." : response;
        }
        catch (OperationCanceledException)
        {
            return "Bot không phản hồi.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            return ex.Message;
        }
    }
}
