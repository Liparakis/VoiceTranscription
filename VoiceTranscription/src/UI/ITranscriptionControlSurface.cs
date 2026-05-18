using System.Collections.Generic;
using VoiceTranscription.Api;
using VoiceTranscription.Configuration;
using VoiceTranscription.ModelManagement;

namespace VoiceTranscription.UI;

/// <summary>
/// Defines a narrow UI-facing control surface for worker and model management actions.
/// </summary>
internal interface ITranscriptionControlSurface {
    /// <summary>
    /// Gets the current worker status snapshot.
    /// </summary>
    WorkerStatusSnapshot GetWorkerStatus();

    /// <summary>
    /// Gets the current worker profiling snapshot for the debug UI.
    /// </summary>
    WorkerProfilingSnapshot GetWorkerProfilingSnapshot();

    /// <summary>
    /// Gets the known models with local availability information.
    /// </summary>
    IReadOnlyList<ModelInfoSnapshot> GetKnownModels();

    /// <summary>
    /// Gets the current background model download snapshot.
    /// </summary>
    ModelDownloadSnapshot GetModelDownloadSnapshot();

    /// <summary>
    /// Gets one approximate disk usage total for known local models.
    /// </summary>
    long GetKnownModelDiskUsageBytes();

    /// <summary>
    /// Starts the transcription worker if it is not already running.
    /// </summary>
    void StartWorker();

    /// <summary>
    /// Stops the transcription worker if it is running.
    /// </summary>
    void StopWorker();

    /// <summary>
    /// Restarts the transcription worker.
    /// </summary>
    void RestartWorker();

    /// <summary>
    /// Attempts to apply a new model/backend selection.
    /// </summary>
    bool TryApplyWorkerSelection(
        TranscriptionModelPreset preset,
        TranscriptionBackend backend,
        out string? errorMessage
    );

    /// <summary>
    /// Attempts to start downloading a missing known model.
    /// </summary>
    bool TryStartModelDownload(TranscriptionModelPreset preset, out string? errorMessage);

    /// <summary>
    /// Attempts to delete one specific model preset.
    /// </summary>
    bool TryDeleteModel(TranscriptionModelPreset preset, out string? errorMessage);

    /// <summary>
    /// Gets the editable UI settings snapshot.
    /// </summary>
    UiEditableTranscriptionSettings GetUiEditableSettings();

    /// <summary>
    /// Saves one edited settings snapshot back into the BepInEx config file.
    /// </summary>
    void SaveUiEditableSettings(UiEditableTranscriptionSettings settings);

    /// <summary>
    /// Deletes known local models other than the active model.
    /// </summary>
    int DeleteUnusedModels();

    /// <summary>
    /// Opens the model directory in the operating system shell.
    /// </summary>
    void OpenModelDirectory();
}
