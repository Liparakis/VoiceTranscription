using System.Collections.Generic;
using VoiceTranscription.Api;
using VoiceTranscription.Configuration;
using VoiceTranscription.ModelManagement;
using VoiceTranscription.Providers;

namespace VoiceTranscription.UI;

/// <summary>
/// Provides a narrow bridge between engine runtime state and any future UI host.
/// </summary>
internal sealed class TranscriptionControlSurface : ITranscriptionControlSurface {
    private readonly WorkerTranscriptionProvider _provider;
    private readonly ModelManager _modelManager;
    private readonly TranscriptionConfigStore _configStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionControlSurface"/> class.
    /// </summary>
    public TranscriptionControlSurface(
        WorkerTranscriptionProvider provider,
        ModelManager modelManager,
        TranscriptionConfigStore configStore
    ) {
        _provider = provider;
        _modelManager = modelManager;
        _configStore = configStore;
    }

    /// <inheritdoc />
    public WorkerStatusSnapshot GetWorkerStatus() => _provider.GetStatus();

    /// <inheritdoc />
    public IReadOnlyList<ModelInfoSnapshot> GetKnownModels() {
        var status = _provider.GetStatus();
        return _modelManager.GetKnownModels(status.ActiveModelPath);
    }

    /// <inheritdoc />
    public ModelDownloadSnapshot GetModelDownloadSnapshot() => _modelManager.GetDownloadSnapshot();

    /// <inheritdoc />
    public long GetKnownModelDiskUsageBytes() => _modelManager.GetLocalModelDiskUsageBytes();

    /// <inheritdoc />
    public void StartWorker() => _provider.Start();

    /// <inheritdoc />
    public void StopWorker() => _provider.Stop();

    /// <inheritdoc />
    public void RestartWorker() => _provider.Restart();

    /// <inheritdoc />
    public bool TryApplyWorkerSelection(
        TranscriptionModelPreset preset,
        TranscriptionBackend backend,
        out string? errorMessage
    ) {
        var status = _provider.GetStatus();
        var model = _modelManager.TryGetModel(preset, status.ActiveModelPath);
        if (model == null) {
            errorMessage = $"The preset '{preset}' is not present in the known model catalog.";
            return false;
        }

        if (!model.IsAvailableLocally) {
            // Failing fast here is better than bouncing the worker into a guaranteed startup failure.
            errorMessage = $"The selected model is not available locally: '{model.FullPath}'.";
            return false;
        }

        _provider.ApplyModelAndBackendChange(model.Preset, model.FullPath, backend);
        _configStore.SaveWorkerSelection(model.Preset, model.FullPath, backend);

        if (_configStore.GetUiEditableSettings().DeleteOldModelOnSwitch) {
            _modelManager.DeleteUnusedModels(model.FullPath);
        }

        errorMessage = null;
        return true;
    }

    /// <inheritdoc />
    public bool TryStartModelDownload(TranscriptionModelPreset preset, out string? errorMessage)
        => _modelManager.TryStartDownload(preset, out errorMessage);

    /// <inheritdoc />
    public bool TryDeleteModel(TranscriptionModelPreset preset, out string? errorMessage) {
        var status = _provider.GetStatus();
        return _modelManager.TryDeleteModel(preset, status.ActiveModelPath, out errorMessage);
    }

    /// <inheritdoc />
    public UiEditableTranscriptionSettings GetUiEditableSettings() => _configStore.GetUiEditableSettings();

    /// <inheritdoc />
    public void SaveUiEditableSettings(UiEditableTranscriptionSettings settings) =>
        _configStore.SaveUiEditableSettings(settings);

    /// <inheritdoc />
    public int DeleteUnusedModels() {
        var status = _provider.GetStatus();
        return _modelManager.DeleteUnusedModels(status.ActiveModelPath);
    }

    /// <inheritdoc />
    public void OpenModelDirectory() => _modelManager.OpenModelDirectory();
}
