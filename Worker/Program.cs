using System;

namespace VoiceTranscription.Worker;

/// <summary>
/// Entry point for the external transcription worker process.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            var options = WorkerOptions.Parse(args);
            using var transcriber = WorkerRuntimeBootstrap.Create(options, out var startupWarning);
            if (!string.IsNullOrWhiteSpace(startupWarning))
            {
                Console.Error.WriteLine(startupWarning);
            }

            var server = new WorkerServer(options, transcriber);
            return server.Run();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
