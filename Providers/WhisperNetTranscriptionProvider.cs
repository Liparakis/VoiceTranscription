using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Utilities;
using Whisper.net;

namespace VoiceTranscription.Providers;

/// <summary>
/// Local Whisper provider backed by a GGML model asset on disk.
/// </summary>
internal sealed class WhisperNetTranscriptionProvider : ITranscriptionProvider
{
    private readonly TranscriptionConfig _config;
    private readonly ManualLogSource _logger;
    private WhisperFactory? _factory;
    private string? _modelPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="WhisperNetTranscriptionProvider"/> class.
    /// </summary>
    public WhisperNetTranscriptionProvider(TranscriptionConfig config, ManualLogSource logger)
    {
        _config = config;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool CanTranscribe => _factory != null;

    /// <inheritdoc />
    public string? UnavailableReason { get; private set; }

    /// <inheritdoc />
    public void Initialize()
    {
        var resolvedModelPath = ResolveModelPath(_config.ModelPath);
        if (!File.Exists(resolvedModelPath))
        {
            UnavailableReason = $"Whisper model asset was not found at '{resolvedModelPath}'.";
            return;
        }

        try
        {
            _factory = WhisperFactory.FromPath(resolvedModelPath);
            _modelPath = resolvedModelPath;
            UnavailableReason = null;
        }
        catch (Exception exception)
        {
            UnavailableReason = exception.Message;
            _logger.LogWarning($"Failed to initialize Whisper.net from '{resolvedModelPath}':\n{exception}");
        }
    }

    /// <inheritdoc />
    public ValueTask<string?> TranscribePartialAsync(ReadOnlyMemory<byte> pcm16Data, int sampleRate, byte channels,
        CancellationToken cancellationToken)
        => TranscribeAsync(pcm16Data, sampleRate, channels, cancellationToken);

    /// <inheritdoc />
    public ValueTask<string?> TranscribeFinalAsync(ReadOnlyMemory<byte> pcm16Data, int sampleRate, byte channels,
        CancellationToken cancellationToken)
        => TranscribeAsync(pcm16Data, sampleRate, channels, cancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        _factory?.Dispose();
        _factory = null;
    }

    private async ValueTask<string?> TranscribeAsync(ReadOnlyMemory<byte> pcm16Data, int sampleRate, byte channels,
        CancellationToken cancellationToken)
    {
        if (_factory == null || pcm16Data.IsEmpty)
        {
            return null;
        }

        try
        {
            using var downsampled = Pcm16Downsampler.DownsampleTo16Khz(pcm16Data.Span, sampleRate, channels);
            using var wavStream = WaveStreamFactory.CreatePcm16Mono(downsampled.Memory.Span, 16000);
            using var processor = CreateProcessor(_factory);

            var textBuilder = new StringBuilder();
            await foreach (var segment in processor.ProcessAsync(wavStream).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                if (!string.IsNullOrWhiteSpace(segment.Text))
                {
                    if (textBuilder.Length > 0)
                    {
                        textBuilder.Append(' ');
                    }

                    textBuilder.Append(segment.Text.Trim());
                }
            }

            return textBuilder.Length == 0 ? null : textBuilder.ToString();
        }
        catch (Exception exception)
        {
            _logger.LogWarning($"Whisper.net transcription failed for model '{_modelPath}':\n{exception}");
            return null;
        }
    }

    private WhisperProcessor CreateProcessor(WhisperFactory factory)
    {
        var language = ResolveLanguage(_config.Language);
        var builder = factory.CreateBuilder()
            .WithLanguage(language);

        return builder.Build();
    }

    private static string ResolveLanguage(string configuredLanguage)
    {
        if (string.IsNullOrWhiteSpace(configuredLanguage))
        {
            return "en";
        }

        try
        {
            return CultureInfo.GetCultureInfo(configuredLanguage).TwoLetterISOLanguageName;
        }
        catch (CultureNotFoundException)
        {
            return configuredLanguage;
        }
    }

    private static string ResolveModelPath(string configuredPath)
    {
        if (Path.IsPathRooted(configuredPath))
        {
            return configuredPath;
        }

        var assemblyDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
        return Path.GetFullPath(Path.Combine(assemblyDirectory, configuredPath));
    }
}
