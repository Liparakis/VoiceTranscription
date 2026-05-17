using System;
using System.Buffers;
using System.IO;
using System.IO.Pipes;
using VoiceTranscription.Shared.Protocol;

namespace VoiceTranscription.Worker;

/// <summary>
/// Hosts one named-pipe server that processes one transcription request at a time.
/// </summary>
internal sealed class   WorkerServer
{
    private readonly WorkerOptions _options;
    private readonly IWorkerBackendTranscriber _transcriber;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerServer"/> class.
    /// </summary>
    public WorkerServer(WorkerOptions options, IWorkerBackendTranscriber transcriber)
    {
        _options = options;
        _transcriber = transcriber;
    }

    /// <summary>
    /// Runs the worker server until the pipe disconnects.
    /// </summary>
    public int Run()
    {
        using var pipe = new NamedPipeServerStream(_options.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None);
        pipe.WaitForConnection();

        using var reader = new BinaryReader(pipe);
        using var writer = new BinaryWriter(pipe);

        while (pipe.IsConnected)
        {
            try
            {
                var requestKind = (WorkerRequestKind)reader.ReadByte();
                if (requestKind == WorkerRequestKind.Ping)
                {
                    WriteResponse(writer, WorkerResponseStatus.Ok, "ready|" + _transcriber.BackendName);
                    continue;
                }

                var sampleRate = reader.ReadInt32();
                var channels = reader.ReadByte();
                var pcmLength = reader.ReadInt32();
                if (pcmLength < 0)
                {
                    WriteResponse(writer, WorkerResponseStatus.Error, "Negative PCM payload lengths are invalid.");
                    continue;
                }

                var buffer = ArrayPool<byte>.Shared.Rent(pcmLength);
                try
                {
                    pipe.ReadExactly(buffer, 0, pcmLength);
                    var transcript = _transcriber.Transcribe(new ReadOnlySpan<byte>(buffer, 0, pcmLength), sampleRate, channels);
                    WriteResponse(writer, WorkerResponseStatus.Ok, transcript ?? string.Empty);
                }
                catch (Exception exception)
                {
                    WriteResponse(writer, WorkerResponseStatus.Error, exception.Message);
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                }
            }
            catch (EndOfStreamException)
            {
                return 0;
            }
        }

        return 0;
    }

    private static void WriteResponse(BinaryWriter writer, WorkerResponseStatus status, string message)
    {
        writer.Write((byte)status);
        writer.Write(message);
        writer.Flush();
    }
}
