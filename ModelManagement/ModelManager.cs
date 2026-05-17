using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using VoiceTranscription.Api;

namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Discovers local models, resolves presets, and performs explicit model file actions.
/// </summary>
internal sealed class ModelManager
{
    private static readonly HttpClient HttpClient = new();
    private readonly string _modelDirectory;
    private readonly object _downloadSync = new();
    private ModelDownloadSnapshot _downloadSnapshot = new(false, false, null, string.Empty, 0, null, null);

    /// <summary>
    /// Initializes a new instance of the <see cref="ModelManager"/> class.
    /// </summary>
    public ModelManager(TranscriptionConfig config)
    {
        _modelDirectory = ResolveModelDirectory(config.ModelPath);
    }

    /// <summary>
    /// Gets the model directory.
    /// </summary>
    public string ModelDirectory => _modelDirectory;

    /// <summary>
    /// Returns the known model catalog with local availability information.
    /// </summary>
    public IReadOnlyList<ModelInfoSnapshot> GetKnownModels(string? activeModelPath)
    {
        var results = new List<ModelInfoSnapshot>();
        var normalizedActivePath = NormalizePath(activeModelPath);

        foreach (var entry in ModelCatalog.GetEntries())
        {
            var fullPath = Path.Combine(_modelDirectory, entry.FileName);
            results.Add(new ModelInfoSnapshot(
                entry.Preset,
                entry.DisplayName,
                entry.FileName,
                fullPath,
                entry.ApproximateSizeBytes,
                entry.IsMultilingual,
                File.Exists(fullPath),
                string.Equals(NormalizePath(fullPath), normalizedActivePath, StringComparison.OrdinalIgnoreCase),
                entry.Summary,
                entry.IsRecommendedLowCost,
                entry.DownloadUrl));
        }

        return results;
    }

    /// <summary>
    /// Resolves the active preset path or returns the explicit custom path.
    /// </summary>
    public string ResolveModelPath(TranscriptionModelPreset preset, string configuredModelPath)
    {
        if (preset == TranscriptionModelPreset.Custom)
        {
            return ResolvePath(configuredModelPath);
        }

        var entry = ModelCatalog.TryGetEntry(preset);
        if (entry == null)
        {
            return ResolvePath(configuredModelPath);
        }

        return Path.Combine(_modelDirectory, entry.FileName);
    }

    /// <summary>
    /// Attempts to resolve one known entry for the given preset.
    /// </summary>
    public ModelInfoSnapshot? TryGetModel(TranscriptionModelPreset preset, string? activeModelPath)
    {
        foreach (var model in GetKnownModels(activeModelPath))
        {
            if (model.Preset == preset)
            {
                return model;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets one approximate total disk usage for known local models.
    /// </summary>
    public long GetLocalModelDiskUsageBytes()
    {
        long total = 0;
        foreach (var model in GetKnownModels(activeModelPath: null))
        {
            if (!model.IsAvailableLocally)
            {
                continue;
            }

            total += new FileInfo(model.FullPath).Length;
        }

        return total;
    }

    /// <summary>
    /// Deletes known local models other than the current active model.
    /// </summary>
    public int DeleteUnusedModels(string? activeModelPath)
    {
        var deletedCount = 0;
        var normalizedActivePath = NormalizePath(activeModelPath);
        foreach (var model in GetKnownModels(activeModelPath))
        {
            if (!model.IsAvailableLocally)
            {
                continue;
            }

            if (string.Equals(NormalizePath(model.FullPath), normalizedActivePath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            File.Delete(model.FullPath);
            deletedCount++;
        }

        return deletedCount;
    }

    /// <summary>
    /// Deletes one specific known model when it exists locally and is not active.
    /// </summary>
    public bool TryDeleteModel(TranscriptionModelPreset preset, string? activeModelPath, out string? errorMessage)
    {
        var model = TryGetModel(preset, activeModelPath);
        if (model == null)
        {
            errorMessage = $"The preset '{preset}' is not present in the model catalog.";
            return false;
        }

        if (!model.IsAvailableLocally)
        {
            errorMessage = $"The selected model is not present locally: '{model.FullPath}'.";
            return false;
        }

        if (model.IsActive)
        {
            errorMessage = "The active model cannot be deleted.";
            return false;
        }

        File.Delete(model.FullPath);
        errorMessage = null;
        return true;
    }

    /// <summary>
    /// Opens the model directory in the operating system shell.
    /// </summary>
    public void OpenModelDirectory()
    {
        Directory.CreateDirectory(_modelDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = _modelDirectory,
            UseShellExecute = true,
        });
    }

    public ModelDownloadSnapshot GetDownloadSnapshot()
    {
        lock (_downloadSync)
        {
            return _downloadSnapshot;
        }
    }

    public bool TryStartDownload(TranscriptionModelPreset preset, out string? errorMessage)
    {
        var entry = ModelCatalog.TryGetEntry(preset);
        if (entry == null)
        {
            errorMessage = $"The preset '{preset}' is not present in the model catalog.";
            return false;
        }

        var targetPath = Path.Combine(_modelDirectory, entry.FileName);
        if (File.Exists(targetPath))
        {
            errorMessage = $"The selected model already exists locally: '{targetPath}'.";
            return false;
        }

        lock (_downloadSync)
        {
            if (_downloadSnapshot.IsActive)
            {
                errorMessage = "A model download is already in progress.";
                return false;
            }

            _downloadSnapshot = new ModelDownloadSnapshot(true, false, entry.Preset, entry.DisplayName, 0, entry.ApproximateSizeBytes, "Starting download...");
        }

        _ = Task.Run(() => DownloadModelAsync(entry, targetPath));
        errorMessage = null;
        return true;
    }

    private static string ResolveModelDirectory(string configuredModelPath)
    {
        var resolvedPath = ResolvePath(configuredModelPath);
        if (Directory.Exists(resolvedPath))
        {
            return resolvedPath;
        }

        var directory = Path.GetDirectoryName(resolvedPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            var assemblyDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ??
                                    AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(assemblyDirectory, "Models");
        }

        return directory;
    }

    private static string ResolvePath(string configuredPath)
    {
        if (Path.IsPathRooted(configuredPath))
        {
            return configuredPath;
        }

        var assemblyDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ??
                                AppDomain.CurrentDomain.BaseDirectory;
        return Path.GetFullPath(Path.Combine(assemblyDirectory, configuredPath));
    }

    private static string? NormalizePath(string? path)
    {
        return string.IsNullOrWhiteSpace(path)
            ? null
            : Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private async Task DownloadModelAsync(ModelCatalogEntry entry, string targetPath)
    {
        var tempPath = targetPath + ".download";
        try
        {
            Directory.CreateDirectory(_modelDirectory);

            using var response = await HttpClient.GetAsync(entry.DownloadUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var totalBytes = response.Content.Headers.ContentLength ?? entry.ApproximateSizeBytes;

            await using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            await using var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long received = 0;
            while (true)
            {
                var read = await input.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }

                await output.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                received += read;
                SetDownloadSnapshot(new ModelDownloadSnapshot(true, false, entry.Preset, entry.DisplayName, received, totalBytes, "Downloading..."));
            }

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            File.Move(tempPath, targetPath);
            SetDownloadSnapshot(new ModelDownloadSnapshot(false, true, entry.Preset, entry.DisplayName, totalBytes, totalBytes, "Download complete."));
        }
        catch (Exception exception)
        {
            TryDelete(tempPath);
            SetDownloadSnapshot(new ModelDownloadSnapshot(false, false, entry.Preset, entry.DisplayName, 0, entry.ApproximateSizeBytes, $"Download failed: {exception.Message}"));
        }
    }

    private void SetDownloadSnapshot(ModelDownloadSnapshot snapshot)
    {
        lock (_downloadSync)
        {
            _downloadSnapshot = snapshot;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup only; a failed temp delete must not crash the mod.
        }
    }
}
