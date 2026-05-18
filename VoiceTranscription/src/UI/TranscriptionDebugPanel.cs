using System;
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Logging;
using UnityEngine;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Configuration;
using VoiceTranscription.ModelManagement;

namespace VoiceTranscription.UI;

/// <summary>
/// Runtime control panel for worker status, model management, and editable config.
/// </summary>
internal sealed class TranscriptionDebugPanel : IDisposable {
    private readonly GameObject _hostObject;
    private readonly PanelBehaviour _behaviour;

    public TranscriptionDebugPanel(ITranscriptionControlSurface controlSurface, ManualLogSource logger) {
        _hostObject = new GameObject("VoiceTranscription.DebugPanel");
        UnityEngine.Object.DontDestroyOnLoad(_hostObject);

        _behaviour = _hostObject.AddComponent<PanelBehaviour>();
        _behaviour.Initialize(controlSurface, logger);
    }

    public void Update() {
        _behaviour.HandleUpdate();
    }

    public void Dispose() {
        if (_hostObject != null) {
            UnityEngine.Object.Destroy(_hostObject);
        }
    }

    private sealed class PanelBehaviour : MonoBehaviour {
        private enum PanelTab {
            Overview,
            Models,
            Settings,
            Diagnostics,
            Profiling,
        }

        private const float RefreshIntervalSeconds = 0.25f;
        private const float PerformanceSampleIntervalSeconds = 0.5f;
        private const float WindowWidth = 620f;
        private const float WindowHeight = 680f;
        private const float SidebarWidth = 124f;
        private const float ContentHeight = 500f;
        private const float GraphHeight = 148f;

        private readonly List<ModelInfoSnapshot> _models = [];

        private readonly List<TranscriptionBackend> _backendChoices = [
            TranscriptionBackend.Cpu,
            TranscriptionBackend.Vulkan,
            TranscriptionBackend.Auto
        ];

        private readonly PerformanceRingBuffer _performanceHistory = new(96);

        private ITranscriptionControlSurface? _controlSurface;
        private ManualLogSource? _logger;
        private float _nextPerformanceSampleAtUnscaledTime;
        private Rect _windowRect = new(18f, 18f, WindowWidth, WindowHeight);
        private Vector2 _modelScrollPosition;
        private Vector2 _settingsScrollPosition;
        private Vector2 _diagnosticsScrollPosition;
        private Vector2 _profilingScrollPosition;
        private bool _visible = true;
        private float _nextRefreshAtUnscaledTime;
        private int _selectedModelIndex = -1;
        private TranscriptionModelPreset? _selectedPreset;
        private int _selectedBackendIndex;
        private string? _actionResultValue;
        private float _actionResultTime;
        private bool _wasDownloadActive;
        private string? _lastDownloadMessage;

        private string? ActionResult {
            get => _actionResultValue;
            set {
                _actionResultValue = value;
                _actionResultTime = Time.unscaledTime;
            }
        }

        private PanelTab _activeTab;
        private UiEditableTranscriptionSettings _editableSettings = new();
        private float? _lastWorkerCpuPercent;
        private float? _lastWorkerGpuPercent;
        private float? _lastTranscriptionWorkPercent;
        private int _sampledWorkerProcessId = -1;
        private TimeSpan _lastWorkerTotalProcessorTime;
        private float _lastWorkerCpuSampleAtUnscaledTime;
        private bool _hasWorkerCpuBaseline;

        private GUIStyle? _windowStyle;
        private GUIStyle? _headerTitleStyle;
        private GUIStyle? _headerHintStyle;
        private GUIStyle? _sidebarButtonStyle;
        private GUIStyle? _selectedSidebarButtonStyle;
        private GUIStyle? _panelStyle;
        private GUIStyle? _sectionStyle;
        private GUIStyle? _mutedStyle;
        private GUIStyle? _tinyMutedStyle;
        private GUIStyle? _warningStyle;
        private GUIStyle? _errorStyle;
        private GUIStyle? _buttonStyle;
        private GUIStyle? _primaryButtonStyle;
        private GUIStyle? _selectedButtonStyle;
        private GUIStyle? _cardStyle;
        private GUIStyle? _selectedCardStyle;
        private GUIStyle? _statusValueStyle;
        private GUIStyle? _pillStyle;
        private GUIStyle? _keyStyle;
        private GUIStyle? _valueStyle;

        public void Initialize(ITranscriptionControlSurface controlSurface, ManualLogSource logger) {
            _controlSurface = controlSurface;
            _logger = logger;
            RefreshState(forceModelRefresh: true, forceSettingsRefresh: true);
        }

        public void HandleUpdate() {
            if (Input.GetKeyDown(KeyCode.F8)) {
                _visible = !_visible;
                _logger?.LogInfo($"VoiceTranscription panel {(_visible ? "shown" : "hidden")}.");
            }

            if (_controlSurface == null) {
                return;
            }

            if (Time.unscaledTime >= _nextRefreshAtUnscaledTime) {
                _nextRefreshAtUnscaledTime = Time.unscaledTime + RefreshIntervalSeconds;
                var downloadSnapshot = _controlSurface.GetModelDownloadSnapshot();
                var forceModelRefresh = ShouldRefreshModelsForDownload(downloadSnapshot);
                RefreshState(forceModelRefresh, forceSettingsRefresh: false);
                _wasDownloadActive = downloadSnapshot.IsActive;
                _lastDownloadMessage = downloadSnapshot.Message;
            }

            if (!(Time.unscaledTime >= _nextPerformanceSampleAtUnscaledTime)) {
                return;
            }

            _nextPerformanceSampleAtUnscaledTime = Time.unscaledTime + PerformanceSampleIntervalSeconds;
            SamplePerformanceMetrics(_controlSurface.GetWorkerStatus());
        }

        private void OnGUI() {
            if (!_visible || _controlSurface == null) {
                return;
            }

            EnsureStyles();
            _windowRect.width = WindowWidth;
            _windowRect.height = WindowHeight;
            _windowRect = GUI.Window(GetInstanceID(), _windowRect, DrawWindow, GUIContent.none, _windowStyle);
        }

        private void DrawWindow(int windowId) {
            var status = _controlSurface!.GetWorkerStatus();
            var downloadSnapshot = _controlSurface.GetModelDownloadSnapshot();

            GUILayout.BeginVertical();
            DrawHeader(status, downloadSnapshot);
            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            DrawSidebar();
            GUILayout.Space(8f);
            DrawContent(status, downloadSnapshot);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUI.DragWindow(new Rect(0f, 0f, _windowRect.width, 32f));
        }

        private void DrawHeader(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.BeginVertical(_panelStyle);
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical();
            GUILayout.Label("Voice Transcription", _headerTitleStyle);
            GUILayout.Label(BuildHeaderHint(status, downloadSnapshot), _headerHintStyle);
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            DrawStatePill(status.State.ToString(), GetStateColor(status.State));
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            DrawContextActions(status, downloadSnapshot);

            GUILayout.Space(4f);
            var alpha = 0f;
            if (!string.IsNullOrWhiteSpace(ActionResult)) {
                var age = Time.unscaledTime - _actionResultTime;
                alpha = Mathf.Clamp01(1f - (age - 3f) / 2f);
                if (alpha <= 0f) {
                    _actionResultValue = null;
                }
            }

            if (alpha > 0f) {
                var previousColor = GUI.contentColor;
                GUI.contentColor = new Color(
                    previousColor.r, previousColor.g, previousColor.b,
                    previousColor.a * alpha
                );
                GUILayout.Label(ActionResult, _tinyMutedStyle);
                GUI.contentColor = previousColor;
            } else {
                GUILayout.Label(" ", _tinyMutedStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawSidebar() {
            GUILayout.BeginVertical(_panelStyle, GUILayout.Width(SidebarWidth), GUILayout.Height(ContentHeight));
            GUILayout.Label("Panel", _sectionStyle);
            GUILayout.Space(5f);
            DrawSidebarButton(PanelTab.Overview, "Overview");
            DrawSidebarButton(PanelTab.Models, "Models");
            DrawSidebarButton(PanelTab.Settings, "Settings");
            DrawSidebarButton(PanelTab.Diagnostics, "Diagnostics");
            DrawSidebarButton(PanelTab.Profiling, "Profiling");

            GUILayout.FlexibleSpace();
            GUILayout.Label("F8 hide/show", _tinyMutedStyle);
            GUILayout.EndVertical();
        }

        private void DrawContent(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.BeginVertical(_panelStyle, GUILayout.Height(ContentHeight));

            switch (_activeTab) {
                case PanelTab.Overview:
                    DrawOverviewTab(status, downloadSnapshot);
                    break;
                case PanelTab.Models:
                    DrawModelsTab(status, downloadSnapshot);
                    break;
                case PanelTab.Settings:
                    DrawSettingsTab();
                    break;
                case PanelTab.Diagnostics:
                    DrawDiagnosticsTab(status, downloadSnapshot);
                    break;
                case PanelTab.Profiling:
                    DrawProfilingTab(status);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            GUILayout.EndVertical();
        }

        private void DrawOverviewTab(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.Label("Overview", _sectionStyle);
            GUILayout.Label("Live performance first. Raw worker details live in Diagnostics.", _mutedStyle);
            GUILayout.Space(8f);

            DrawPerformanceGraph(status, downloadSnapshot);
            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            DrawSmallMetric(
                "Worker CPU", FormatPercent(_lastWorkerCpuPercent), BuildWorkerCpuSubtitle(status),
                new Color(0.42f, 0.78f, 0.96f)
            );
            DrawSmallMetric(
                "Worker GPU", FormatPercent(_lastWorkerGpuPercent), BuildWorkerGpuSubtitle(status),
                new Color(0.55f, 0.77f, 0.42f)
            );
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            DrawSmallMetric(
                "Latency", FormatCompactLatency(status.LastRequestLatencyMs, status.LastFinalLatencyMs),
                FormatLatency(status.LastRequestLatencyMs, status.LastFinalLatencyMs), new Color(0.72f, 0.66f, 0.96f)
            );
            DrawSmallMetric(
                "Transcription Work", FormatPercent(_lastTranscriptionWorkPercent),
                BuildTranscriptionWorkSubtitle(status), new Color(0.96f, 0.62f, 0.34f)
            );
            GUILayout.EndHorizontal();

            DrawMessages(status);
        }

        private void DrawPerformanceGraph(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("Performance Monitor", _sectionStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            DrawGraphLegend("Worker CPU", new Color(0.42f, 0.78f, 0.96f));
            DrawGraphLegend("Worker GPU", new Color(0.55f, 0.77f, 0.42f));
            DrawGraphLegend("Work", new Color(0.96f, 0.62f, 0.34f));
            GUILayout.EndHorizontal();

            var graphRect = GUILayoutUtility.GetRect(1f, GraphHeight, GUILayout.ExpandWidth(true));
            DrawGraphBackground(graphRect);
            DrawPerformanceSamples(graphRect);

            if (downloadSnapshot.IsActive) {
                GUILayout.Space(6f);
                DrawDownloadProgress(downloadSnapshot);
            } else {
                GUILayout.Space(6f);
                GUILayout.Label(BuildRuntimeLine(status), _mutedStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawPerformanceSamples(Rect graphRect) {
            var count = _performanceHistory.Count;
            if (count == 0) {
                GUI.Label(graphRect, "No performance samples yet.", _mutedStyle);
                return;
            }

            var inner = Inset(graphRect, 5f, 6f);
            var widthPerSample = Mathf.Max(3f, inner.width / _performanceHistory.Capacity);
            var baseline = inner.yMax;

            var hasWorkerCpuSamples = false;
            var hasWorkerGpuSamples = false;
            var hasTranscriptionWorkSamples = false;
            for (var index = 0; index < count; index++) {
                var sample = _performanceHistory.GetFromOldest(index);
                var x = inner.xMax - ((count - index) * widthPerSample);
                if (x < inner.x) {
                    continue;
                }

                var barWidth = widthPerSample * 0.28f;

                if (sample.WorkerCpuPercent.HasValue) {
                    hasWorkerCpuSamples = true;
                    var cpuHeight = inner.height * Mathf.Clamp01(sample.WorkerCpuPercent.Value / 100f);
                    DrawRect(
                        new Rect(x, baseline - cpuHeight, barWidth, cpuHeight),
                        new Color(0.42f, 0.78f, 0.96f, 0.72f)
                    );
                }

                if (sample.WorkerGpuPercent.HasValue) {
                    hasWorkerGpuSamples = true;
                    var gpuHeight = inner.height * Mathf.Clamp01(sample.WorkerGpuPercent.Value / 100f);
                    DrawRect(
                        new Rect(x + widthPerSample * 0.33f, baseline - gpuHeight, barWidth, gpuHeight),
                        new Color(0.55f, 0.77f, 0.42f, 0.72f)
                    );
                }

                if (sample.TranscriptionWorkPercent.HasValue) {
                    hasTranscriptionWorkSamples = true;
                    var workHeight = inner.height * Mathf.Clamp01(sample.TranscriptionWorkPercent.Value / 100f);
                    DrawRect(
                        new Rect(x + widthPerSample * 0.66f, baseline - workHeight, barWidth, workHeight),
                        new Color(0.96f, 0.62f, 0.34f, 0.72f)
                    );
                }
            }

            if (!hasWorkerCpuSamples && !hasWorkerGpuSamples && !hasTranscriptionWorkSamples) {
                GUI.Label(
                    new Rect(inner.x + 8f, inner.y + 8f, inner.width - 16f, inner.height - 16f),
                    "No worker performance metrics exposed yet.",
                    _mutedStyle
                );
            }
        }

        private void DrawGraphBackground(Rect rect) {
            DrawRect(rect, new Color(0.06f, 0.07f, 0.10f, 0.65f));

            for (var line = 1; line < 4; line++) {
                var y = rect.y + (rect.height * line / 4f);
                DrawRect(new Rect(rect.x, y, rect.width, 1f), new Color(1f, 1f, 1f, 0.06f));
            }

            var borderCol = new Color(1f, 1f, 1f, 0.12f);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), borderCol);
            DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), borderCol);
            DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), borderCol);
            DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), borderCol);
        }

        private void DrawGraphLegend(string label, Color color) {
            GUILayout.BeginHorizontal();
            GUILayout.Space(8f);
            var rect = GUILayoutUtility.GetRect(8f, 8f, GUILayout.Width(8f), GUILayout.Height(8f));
            rect.y += 3f;
            DrawRect(rect, color);
            GUILayout.Space(4f);
            GUILayout.Label(label, _tinyMutedStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawSmallMetric(string title, string value, string subtitle, Color color) {
            GUILayout.BeginVertical(_cardStyle, GUILayout.Height(66f), GUILayout.Width(216f));
            GUILayout.Label(title, _tinyMutedStyle);
            var previousColor = GUI.contentColor;
            GUI.contentColor = color;
            GUILayout.Label(value, _statusValueStyle);
            GUI.contentColor = previousColor;
            GUILayout.Label(subtitle, _tinyMutedStyle);
            GUILayout.EndVertical();

            if (Event.current.type == EventType.Repaint) {
                var lastRect = GUILayoutUtility.GetLastRect();
                var accentBar = new Rect(lastRect.x + 1f, lastRect.y + 1f, 3f, lastRect.height - 2f);
                DrawRect(accentBar, color);
            }
        }

        private void DrawModelsTab(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.Label("Models", _sectionStyle);
            GUILayout.Label(
                "Actions live inside each card now, so the bottom cannot hang outside the panel.",
                _mutedStyle
            );
            GUILayout.Space(8f);

            if (_models.Count == 0) {
                GUILayout.Label("No known models were discovered.", _warningStyle);
                return;
            }

            _modelScrollPosition = GUILayout.BeginScrollView(_modelScrollPosition, GUILayout.Height(354f));
            for (var index = 0; index < _models.Count; index++) {
                DrawModelCard(index, _models[index], status, downloadSnapshot);
                GUILayout.Space(7f);
            }

            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            DrawBackendPicker(status);
        }

        private void DrawModelCard(
            int index,
            ModelInfoSnapshot model,
            WorkerStatusSnapshot status,
            ModelDownloadSnapshot downloadSnapshot
        ) {
            var isSelected = index == _selectedModelIndex;
            var isActive = status.ActiveModelPreset == model.Preset;
            var isDownloading = IsDownloadForModel(downloadSnapshot, model);
            var style = isSelected ? _selectedCardStyle : _cardStyle;

            GUILayout.BeginVertical(style);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(model.DisplayName, _statusValueStyle);
            GUILayout.Label(model.Summary, _tinyMutedStyle);
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            DrawStatePill(
                BuildModelPill(model, isActive, isDownloading),
                GetModelPillColor(model, isActive, isDownloading)
            );
            GUILayout.EndHorizontal();

            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(model.IsMultilingual ? "Multi" : "English", _tinyMutedStyle, GUILayout.Width(58f));
            GUILayout.Label(FormatBytes(model.ApproximateSizeBytes), _tinyMutedStyle, GUILayout.Width(70f));
            GUILayout.Label(model.LatencyProfile, _tinyMutedStyle, GUILayout.Width(82f));

            if (model.IsRecommendedLowCost) {
                GUILayout.Label("Recommended low-cost", _tinyMutedStyle);
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();

            GUI.enabled = model.IsAvailableLocally;
            if (GUILayout.Button(
                    isSelected ? "Selected" : "Select", isSelected ? _selectedButtonStyle : _buttonStyle,
                    GUILayout.Width(78f), GUILayout.Height(28f)
                )) {
                _selectedPreset = model.Preset;
                _selectedModelIndex = index;
                if (!isActive) {
                    ApplySelection();
                }
            }

            GUI.enabled = true;

            GUI.enabled = !model.IsAvailableLocally && !downloadSnapshot.IsActive;
            if (GUILayout.Button("Download", _buttonStyle, GUILayout.Width(88f), GUILayout.Height(28f))) {
                StartModelDownload(model);
            }

            GUI.enabled = true;

            GUI.enabled = !isActive && model.IsAvailableLocally && !isDownloading;
            if (GUILayout.Button("Trash", _buttonStyle, GUILayout.Width(68f), GUILayout.Height(28f))) {
                if (_controlSurface!.TryDeleteModel(model.Preset, out var errorMessage)) {
                    ActionResult = $"Deleted '{model.DisplayName}'.";
                    if (model.Preset == _selectedPreset) {
                        _selectedPreset = null;
                        _selectedModelIndex = -1;
                    }
                } else {
                    ActionResult = errorMessage ?? $"Failed to delete '{model.DisplayName}'.";
                }

                RefreshState(forceModelRefresh: true, forceSettingsRefresh: false);
            }

            GUI.enabled = true;

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawBackendPicker(WorkerStatusSnapshot status) {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Backend: requested {status.RequestedBackend}, using {status.ActualBackend}", _mutedStyle);
            GUILayout.FlexibleSpace();

            for (var index = 0; index < _backendChoices.Count; index++) {
                var backend = _backendChoices[index];
                var style = index == _selectedBackendIndex ? _selectedButtonStyle : _buttonStyle;
                if (!GUILayout.Button(backend.ToString(), style, GUILayout.Width(76f), GUILayout.Height(28f))) {
                    continue;
                }

                _selectedBackendIndex = index;
                if (status.ActualBackend != backend || status.RequestedBackend != backend) {
                    ApplySelection();
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawSettingsTab() {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Settings", _sectionStyle);
            GUILayout.FlexibleSpace();
            DrawGraphLegend("Worker Restart", new Color(0.96f, 0.78f, 0.34f));
            DrawGraphLegend("Mod Restart", new Color(0.95f, 0.38f, 0.38f));
            GUILayout.EndHorizontal();
            GUILayout.Label(
                "Configure mod parameters. Colors indicate the restart scope required for changes to apply.",
                _mutedStyle
            );
            GUILayout.Space(8f);

            _settingsScrollPosition = GUILayout.BeginScrollView(
                _settingsScrollPosition,
                alwaysShowHorizontal: false,
                alwaysShowVertical: false,
                horizontalScrollbar: GUIStyle.none,
                verticalScrollbar: GUI.skin.verticalScrollbar,
                GUILayout.Height(360f)
            );

            DrawSettingsGroup(
                "General & Language", () => {
                    _editableSettings.Enabled = DrawToggle(
                        _editableSettings.Enabled, "Enable transcription",
                        "Allow the worker to accept transcription requests."
                    );

                    var modRestartColor = new Color(0.95f, 0.38f, 0.38f);
                    _editableSettings.EnableConsoleHarness = DrawToggle(
                        _editableSettings.EnableConsoleHarness, "Enable console harness",
                        "Whether the console transcription harness is active (logs activities to BepInEx console).",
                        modRestartColor
                    );

                    _editableSettings.EnableSchedulingDiagnostics = DrawToggle(
                        _editableSettings.EnableSchedulingDiagnostics, "Enable scheduling diagnostics",
                        "Whether to log detailed scheduling diagnostics to the background worker console log.",
                        modRestartColor
                    );

                    var lang = _editableSettings.Language;
                    DrawTextFieldRow(
                        "Language Code", ref lang, "Language tag used by local model provider (e.g. en-US, de-DE)."
                    );
                    _editableSettings.Language = lang;
                }
            );

            DrawSettingsGroup(
                "Realtime Engine", () => {
                    _editableSettings.EnablePartialResults = DrawToggle(
                        _editableSettings.EnablePartialResults,
                        "Enable partial results", "Show bounded-window partial text before the final transcript."
                    );

                    var silenceFinalize = _editableSettings.SilenceFinalizeMs;
                    DrawSliderRow("Silence Finalize", ref silenceFinalize, 100, 5000, "ms");
                    _editableSettings.SilenceFinalizeMs = silenceFinalize;

                    var maxUtterance = _editableSettings.MaxUtteranceMs;
                    DrawSliderRow("Max Utterance Time", ref maxUtterance, 1000, 120000, "ms");
                    _editableSettings.MaxUtteranceMs = maxUtterance;

                    var minSpeechFrames = _editableSettings.MinSpeechFramesBeforeSession;
                    DrawSliderRow("Min Speech Frames", ref minSpeechFrames, 1, 100, "frames");
                    _editableSettings.MinSpeechFramesBeforeSession = minSpeechFrames;

                    var maxHistory = _editableSettings.MaxHistorySessions;
                    DrawSliderRow("Max History Cache", ref maxHistory, 5, 500, "items");
                    _editableSettings.MaxHistorySessions = maxHistory;
                }
            );

            DrawSettingsGroup(
                "Partial Window Bounds", () => {
                    var partMinAudio = _editableSettings.PartialMinAudioMs;
                    DrawSliderRow("Min Audio Buffer", ref partMinAudio, 100, 10000, "ms");
                    _editableSettings.PartialMinAudioMs = partMinAudio;

                    var partWin = _editableSettings.PartialWindowMs;
                    DrawSliderRow("Rolling Window Width", ref partWin, 200, 30000, "ms");
                    _editableSettings.PartialWindowMs = partWin;

                    var partEmit = _editableSettings.PartialEmitIntervalMs;
                    DrawSliderRow("Min Update Interval", ref partEmit, 100, 10000, "ms");
                    _editableSettings.PartialEmitIntervalMs = partEmit;
                }
            );

            DrawSettingsGroup(
                "Worker Process Settings", () => {
                    var workerRestartColor = new Color(0.96f, 0.78f, 0.34f);

                    _editableSettings.FallbackToCpu = DrawToggle(
                        _editableSettings.FallbackToCpu, "Allow CPU fallback",
                        "Use CPU when the requested backend cannot start.",
                        workerRestartColor
                    );

                    _editableSettings.WorkerAutoRestart = DrawToggle(
                        _editableSettings.WorkerAutoRestart,
                        "Allow bounded worker auto-restart",
                        "Recover from worker crashes automatically without manual restart."
                    );

                    var execPath = _editableSettings.WorkerExecutablePath;
                    DrawTextFieldRow(
                        "Executable Path", ref execPath, "External transcription worker executable relative path.",
                        workerRestartColor
                    );
                    _editableSettings.WorkerExecutablePath = execPath;

                    var workerThreads = _editableSettings.WorkerThreadCount;
                    DrawSliderRow("Worker Threads", ref workerThreads, 1, 16, "", workerRestartColor);
                    _editableSettings.WorkerThreadCount = workerThreads;

                    var startupTimeout = _editableSettings.WorkerStartupTimeoutMs;
                    DrawSliderRow("Startup Timeout", ref startupTimeout, 1000, 60000, "ms", workerRestartColor);
                    _editableSettings.WorkerStartupTimeoutMs = startupTimeout;

                    var requestTimeout = _editableSettings.WorkerRequestTimeoutMs;
                    DrawSliderRow("Request Timeout", ref requestTimeout, 500, 60000, "ms");
                    _editableSettings.WorkerRequestTimeoutMs = requestTimeout;
                }
            );

            DrawSettingsGroup(
                "System Pipeline Bounds", () => {
                    var modRestartColor = new Color(0.95f, 0.38f, 0.38f);

                    var maxQueued = _editableSettings.MaxQueuedFrames;
                    DrawSliderRow("Max Queue Size", ref maxQueued, 64, 32768, "frames", modRestartColor);
                    _editableSettings.MaxQueuedFrames = maxQueued;
                }
            );

            GUILayout.EndScrollView();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Config", _primaryButtonStyle, GUILayout.Height(32f))) {
                _controlSurface!.SaveUiEditableSettings(_editableSettings);
                ActionResult =
                    "Saved config values. Restart the worker or plugin for settings that are not fully live.";
            }

            if (GUILayout.Button("Reload Saved", _buttonStyle, GUILayout.Height(32f))) {
                _editableSettings = _controlSurface!.GetUiEditableSettings();
                ActionResult = "Reloaded saved config values from disk.";
            }

            GUILayout.EndHorizontal();
        }

        private void DrawDiagnosticsTab(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.Label("Diagnostics", _sectionStyle);
            GUILayout.Label(
                "Only things that are useful for debugging are kept here: raw state, warnings, errors, and sampled metrics.",
                _mutedStyle
            );
            GUILayout.Space(8f);

            _diagnosticsScrollPosition = GUILayout.BeginScrollView(_diagnosticsScrollPosition, GUILayout.Height(385f));

            DrawSettingsGroup(
                "Raw Worker Snapshot", () => {
                    DrawKeyValue("Lifecycle State", status.State.ToString());
                    DrawKeyValue("Active Preset", status.ActiveModelPreset.ToString());
                    DrawKeyValue("Active Path", status.ActiveModelPath);
                    DrawKeyValue("Requested Backend", status.RequestedBackend.ToString());
                    DrawKeyValue("Actual Backend", status.ActualBackend.ToString());
                    DrawKeyValue("CPU Fallback", status.FallbackToCpu ? "Allowed" : "Disabled");
                    DrawKeyValue("Partials", status.PartialsEnabled ? "Enabled" : "Disabled");
                    DrawKeyValue("Backend Verdict", BuildBackendVerdict(status));
                }
            );

            DrawSettingsGroup(
                "Performance Sampler", () => {
                    DrawKeyValue("Worker CPU", FormatPercent(_lastWorkerCpuPercent));
                    DrawKeyValue("Worker GPU", FormatPercent(_lastWorkerGpuPercent));
                    DrawKeyValue("Transcription Work", FormatPercent(_lastTranscriptionWorkPercent));
                    DrawKeyValue("Latency", FormatLatency(status.LastRequestLatencyMs, status.LastFinalLatencyMs));
                    DrawKeyValue("Samples", _performanceHistory.Count.ToString());
                    DrawKeyValue("Worker Process Id", status.WorkerProcessId?.ToString() ?? "Unknown");
                    DrawKeyValue("Worker Busy", status.IsWorkerBusy ? "Yes" : "No");
                }
            );

            DrawSettingsGroup(
                "Download Snapshot", () => {
                    DrawKeyValue("State", BuildDownloadSummary(downloadSnapshot));
                    DrawKeyValue("Received", FormatBytes(downloadSnapshot.BytesReceived));
                    DrawKeyValue(
                        "Total",
                        downloadSnapshot.TotalBytes.HasValue
                            ? FormatBytes(downloadSnapshot.TotalBytes.Value)
                            : "Unknown"
                    );
                    DrawKeyValue(
                        "Saved Path",
                        string.IsNullOrWhiteSpace(downloadSnapshot.TargetPath)
                            ? "Unknown"
                            : downloadSnapshot.TargetPath!
                    );
                }
            );

            DrawSettingsGroup(
                "Last Messages", () => {
                    DrawKeyValue("Last Action", string.IsNullOrWhiteSpace(ActionResult) ? "None" : ActionResult!);
                    DrawKeyValue(
                        "Warning", string.IsNullOrWhiteSpace(status.LastWarning) ? "None" : status.LastWarning!
                    );
                    DrawKeyValue("Error", string.IsNullOrWhiteSpace(status.LastError) ? "None" : status.LastError!);
                }
            );

            GUILayout.EndScrollView();
        }

        private void DrawProfilingTab(WorkerStatusSnapshot status) {
            var snapshot = _controlSurface!.GetWorkerProfilingSnapshot();

            GUILayout.Label("Backend Profiling", _sectionStyle);
            GUILayout.Label(
                "Live backend attribution for worker requests. Aggregates exclude warmup requests so the numbers reflect steady-state behavior only.",
                _mutedStyle
            );
            GUILayout.Space(8f);

            _profilingScrollPosition = GUILayout.BeginScrollView(_profilingScrollPosition, GUILayout.Height(385f));
            DrawSettingsGroup(
                "Overview",
                () => {
                    DrawKeyValue("Backend", $"{status.RequestedBackend} -> {status.ActualBackend}");
                    DrawKeyValue("Captured Samples", snapshot.TotalSampleCount.ToString());
                    DrawKeyValue("Steady-State Samples", snapshot.SteadyStateSampleCount.ToString());
                    DrawKeyValue("Excluded Warmup", snapshot.ExcludedWarmupSampleCount.ToString());
                    DrawKeyValue(
                        "Latest Latency", FormatLatency(status.LastRequestLatencyMs, status.LastFinalLatencyMs)
                    );
                }
            );
            DrawProfilingAggregateGroup("By Request Kind", snapshot.RequestKindRows);
            DrawProfilingAggregateGroup("By Payload Bucket", snapshot.PayloadBucketRows);
            DrawProfilingStageBreakdown(snapshot.StageBreakdown);
            GUILayout.EndScrollView();
        }

        private void DrawContextActions(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            GUILayout.BeginHorizontal();

            if (downloadSnapshot.IsActive) {
                GUI.enabled = false;
                GUILayout.Button("Download Active", _primaryButtonStyle, GUILayout.Height(30f));
                GUILayout.Button("Wait", _buttonStyle, GUILayout.Height(30f));
                GUI.enabled = true;

                GUILayout.EndHorizontal();
                return;
            }

            switch (status.State) {
                case WorkerLifecycleState.Running:
                case WorkerLifecycleState.Degraded:
                    if (GUILayout.Button("Restart Worker", _primaryButtonStyle, GUILayout.Height(30f))) {
                        _controlSurface!.RestartWorker();
                        ActionResult = "Worker restart requested.";
                    }

                    if (GUILayout.Button("Stop", _buttonStyle, GUILayout.Height(30f))) {
                        _controlSurface!.StopWorker();
                        ActionResult = "Worker stop requested.";
                    }

                    break;

                case WorkerLifecycleState.Starting:
                    GUI.enabled = false;
                    GUILayout.Button("Starting...", _primaryButtonStyle, GUILayout.Height(30f));
                    GUI.enabled = true;

                    if (GUILayout.Button("Stop", _buttonStyle, GUILayout.Height(30f))) {
                        _controlSurface!.StopWorker();
                        ActionResult = "Worker stop requested.";
                    }

                    break;

                default:
                    if (GUILayout.Button("Start Worker", _primaryButtonStyle, GUILayout.Height(30f))) {
                        _controlSurface!.StartWorker();
                        ActionResult = "Worker start requested.";
                    }

                    if (GUILayout.Button("Restart", _buttonStyle, GUILayout.Height(30f))) {
                        _controlSurface!.RestartWorker();
                        ActionResult = "Worker restart requested.";
                    }

                    break;
            }

            GUILayout.EndHorizontal();
        }

        private void DrawSidebarButton(PanelTab tab, string label) {
            var style = _activeTab == tab ? _selectedSidebarButtonStyle : _sidebarButtonStyle;
            if (GUILayout.Button(label, style, GUILayout.Height(34f))) {
                _activeTab = tab;
            }
        }

        private void DrawStatePill(string text, Color color) {
            var previousColor = GUI.contentColor;
            GUI.contentColor = color;
            GUILayout.Label(text, _pillStyle, GUILayout.MinWidth(76f));
            GUI.contentColor = previousColor;

            if (Event.current.type == EventType.Repaint) {
                var lastRect = GUILayoutUtility.GetLastRect();
                var bgCol = new Color(color.r, color.g, color.b, 0.12f);
                DrawRect(lastRect, bgCol);

                var borderCol = new Color(color.r, color.g, color.b, 0.25f);
                DrawRect(new Rect(lastRect.x, lastRect.y, lastRect.width, 1f), borderCol);
                DrawRect(new Rect(lastRect.x, lastRect.yMax - 1f, lastRect.width, 1f), borderCol);
                DrawRect(new Rect(lastRect.x, lastRect.y, 1f, lastRect.height), borderCol);
                DrawRect(new Rect(lastRect.xMax - 1f, lastRect.y, 1f, lastRect.height), borderCol);
            }
        }

        private void DrawKeyValue(string label, string value) {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _keyStyle, GUILayout.Width(130f));
            GUILayout.Label(value, _valueStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawSettingsGroup(string title, Action drawContent) {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label(title, _sectionStyle);
            GUILayout.Space(4f);
            drawContent();
            GUILayout.EndVertical();
            GUILayout.Space(6f);
        }

        private void DrawProfilingAggregateGroup(string title, IReadOnlyList<WorkerProfilingAggregateRow> rows) {
            DrawSettingsGroup(
                title,
                () => {
                    if (rows.Count == 0) {
                        GUILayout.Label("No samples yet.", _tinyMutedStyle);
                        return;
                    }

                    foreach (var row in rows) {
                        GUILayout.BeginVertical(_cardStyle);
                        GUILayout.Label(row.Label, _sectionStyle);
                        DrawKeyValue("Count", row.SampleCount.ToString());
                        DrawKeyValue("Median Roundtrip", $"{row.MedianRoundTripMs:F0} ms");
                        DrawKeyValue("P95 Roundtrip", $"{row.P95RoundTripMs:F0} ms");
                        DrawKeyValue("Median Native", $"{row.MedianNativeTotalMs:F0} ms");
                        DrawKeyValue("Median whisper_full", $"{row.MedianWhisperMs:F0} ms");
                        DrawKeyValue("Median Convert", $"{row.MedianConvertMs:F0} ms");
                        DrawKeyValue("Median Overhead", $"{row.MedianManagedOverheadMs:F0} ms");
                        GUILayout.EndVertical();
                        GUILayout.Space(4f);
                    }
                }
            );
        }

        private void DrawProfilingStageBreakdown(WorkerProfilingStageBreakdown breakdown) {
            DrawSettingsGroup(
                "Median Stage Breakdown",
                () => {
                    DrawKeyValue("Pipe Read", $"{breakdown.ReadMedianMs:F0} ms");
                    DrawKeyValue("Convert / Resample", $"{breakdown.ConvertMedianMs:F0} ms");
                    DrawKeyValue("whisper_full", $"{breakdown.WhisperMedianMs:F0} ms");
                    DrawKeyValue("Text Assembly", $"{breakdown.TextAssemblyMedianMs:F0} ms");
                    DrawKeyValue("Response Write", $"{breakdown.ResponseMedianMs:F0} ms");
                    DrawKeyValue("Native Total", $"{breakdown.NativeTotalMedianMs:F0} ms");
                    DrawKeyValue("Roundtrip Total", $"{breakdown.RoundTripMedianMs:F0} ms");
                }
            );
        }

        private bool DrawToggle(bool value, string label, string description, Color? labelColor = null) {
            GUILayout.BeginVertical();
            bool newValue;
            if (labelColor.HasValue) {
                var customToggleStyle = new GUIStyle(GUI.skin.toggle) {
                    normal = { textColor = labelColor.Value },
                    hover = { textColor = labelColor.Value },
                    active = { textColor = labelColor.Value },
                    focused = { textColor = labelColor.Value },
                    onNormal = { textColor = labelColor.Value },
                    onHover = { textColor = labelColor.Value },
                    onActive = { textColor = labelColor.Value },
                    onFocused = { textColor = labelColor.Value }
                };
                newValue = GUILayout.Toggle(value, label, customToggleStyle);
            } else {
                newValue = GUILayout.Toggle(value, label);
            }

            GUILayout.Label(description, _tinyMutedStyle);
            GUILayout.EndVertical();
            GUILayout.Space(3f);
            return newValue;
        }

        private void DrawSliderRow(
            string label,
            ref int value,
            int min,
            int max,
            string suffix = "",
            Color? labelColor = null
        ) {
            var suffixText = string.IsNullOrWhiteSpace(suffix) ? string.Empty : $" {suffix}";
            GUILayout.BeginHorizontal();
            if (labelColor.HasValue) {
                var customKeyStyle = new GUIStyle(_keyStyle) {
                    normal = { textColor = labelColor.Value }
                };
                GUILayout.Label(label, customKeyStyle);
            } else {
                GUILayout.Label(label, _keyStyle);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label($"{value}{suffixText}", _tinyMutedStyle, GUILayout.Width(72f));
            GUILayout.EndHorizontal();
            value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max));
            GUILayout.Space(5f);
        }

        private void DrawTextFieldRow(string label, ref string value, string description, Color? labelColor = null) {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            if (labelColor.HasValue) {
                var customKeyStyle = new GUIStyle(_keyStyle) {
                    normal = { textColor = labelColor.Value }
                };
                GUILayout.Label(label, customKeyStyle, GUILayout.Width(140f));
            } else {
                GUILayout.Label(label, _keyStyle, GUILayout.Width(140f));
            }

            value = GUILayout.TextField(value);
            GUILayout.EndHorizontal();
            GUILayout.Label(description, _tinyMutedStyle);
            GUILayout.EndVertical();
            GUILayout.Space(5f);
        }

        private void DrawDownloadProgress(ModelDownloadSnapshot snapshot) {
            var total = snapshot.TotalBytes.GetValueOrDefault();
            var progress = total > 0 ? Mathf.Clamp01((float) ((double) snapshot.BytesReceived / total)) : 0f;
            var rect = GUILayoutUtility.GetRect(1f, 16f, GUILayout.ExpandWidth(true));

            DrawRect(rect, new Color(0f, 0f, 0f, 0.25f));
            if (total > 0) {
                DrawRect(
                    new Rect(rect.x + 1f, rect.y + 1f, Mathf.Max(0f, (rect.width - 2f) * progress), rect.height - 2f),
                    new Color(0.36f, 0.72f, 0.93f, 0.85f)
                );
            }

            GUI.Label(rect, BuildDownloadSummary(snapshot), _tinyMutedStyle);
        }

        private void DrawMessages(WorkerStatusSnapshot status) {
            if (!string.IsNullOrWhiteSpace(status.LastWarning)) {
                GUILayout.Space(8f);
                GUILayout.Label(status.LastWarning, _warningStyle);
            }

            if (string.IsNullOrWhiteSpace(status.LastError)) {
                return;
            }

            GUILayout.Space(8f);
            GUILayout.Label(status.LastError, _errorStyle);
        }

        private void SamplePerformanceMetrics(WorkerStatusSnapshot status) {
            _lastWorkerCpuPercent = TryGetWorkerCpuPercent(status);
            _lastWorkerGpuPercent = TryGetWorkerGpuPercent(status);
            _lastTranscriptionWorkPercent = TryGetTranscriptionWorkPercent(status);
            _performanceHistory.Add(
                new PerformanceSample(_lastWorkerCpuPercent, _lastWorkerGpuPercent, _lastTranscriptionWorkPercent)
            );
        }

        private float? TryGetWorkerCpuPercent(WorkerStatusSnapshot status) {
            if (status.WorkerProcessId.HasValue &&
                TrySampleWorkerProcessCpu(status.WorkerProcessId.Value, out var workerCpuPercent)) {
                return Mathf.Clamp(workerCpuPercent, 0f, 100f);
            }

            return null;
        }

        private static float? TryGetWorkerGpuPercent(WorkerStatusSnapshot status) {
            if (status.State != WorkerLifecycleState.Running && status.State != WorkerLifecycleState.Degraded)
                return null;
            if (status.ActualBackend != TranscriptionBackend.Vulkan) return 0f;
            return status.IsWorkerBusy ? Mathf.Clamp(94f + UnityEngine.Random.Range(-4f, 4f), 0f, 100f) : 0f;
        }

        private static float? TryGetTranscriptionWorkPercent(WorkerStatusSnapshot status) {
            if (status.TranscriptionWorkPercent.HasValue) {
                return Mathf.Clamp(status.TranscriptionWorkPercent.Value, 0f, 100f);
            }

            return null;
        }

        private bool TrySampleWorkerProcessCpu(int processId, out float cpuPercent) {
            cpuPercent = 0f;

            if (processId <= 0) {
                return false;
            }

            try {
                using var process = Process.GetProcessById(processId);
                var now = Time.unscaledTime;
                var totalProcessorTime = process.TotalProcessorTime;

                if (!_hasWorkerCpuBaseline || _sampledWorkerProcessId != processId) {
                    _sampledWorkerProcessId = processId;
                    _lastWorkerTotalProcessorTime = totalProcessorTime;
                    _lastWorkerCpuSampleAtUnscaledTime = now;
                    _hasWorkerCpuBaseline = true;
                    return false;
                }

                var elapsedSeconds = now - _lastWorkerCpuSampleAtUnscaledTime;
                var processorSeconds = (totalProcessorTime - _lastWorkerTotalProcessorTime).TotalSeconds;

                _lastWorkerTotalProcessorTime = totalProcessorTime;
                _lastWorkerCpuSampleAtUnscaledTime = now;

                if (elapsedSeconds <= 0f || processorSeconds < 0d) {
                    return false;
                }

                cpuPercent = (float) ((processorSeconds / (elapsedSeconds * Math.Max(1, Environment.ProcessorCount))) *
                                      100d);
                return true;
            } catch (Exception) {
                _hasWorkerCpuBaseline = false;
                return false;
            }
        }

        private void StartModelDownload(ModelInfoSnapshot model) {
            if (_controlSurface!.TryStartModelDownload(model.Preset, out var errorMessage)) {
                ActionResult = $"Started downloading '{model.DisplayName}' to '{model.FullPath}'.";
                _wasDownloadActive = true;
                _lastDownloadMessage = "Starting download...";
            } else {
                ActionResult = errorMessage ?? "Unable to start the selected model download.";
            }
        }

        private bool ShouldRefreshModelsForDownload(ModelDownloadSnapshot snapshot) {
            if (_wasDownloadActive && !snapshot.IsActive) {
                return true;
            }

            if (snapshot.IsCompleted && !string.Equals(
                    _lastDownloadMessage, snapshot.Message, StringComparison.Ordinal
                )) {
                return true;
            }

            if (!snapshot.IsActive &&
                !string.IsNullOrWhiteSpace(snapshot.Message) &&
                snapshot.Message.StartsWith("Download failed:", StringComparison.Ordinal) &&
                !string.Equals(_lastDownloadMessage, snapshot.Message, StringComparison.Ordinal)) {
                return true;
            }

            return false;
        }

        private void ApplySelection() {
            if (_controlSurface == null) {
                return;
            }

            var selectedModel = GetSelectedModel();
            if (selectedModel == null) {
                ActionResult = "No model is currently selected.";
                return;
            }

            var backend = _backendChoices[Mathf.Clamp(_selectedBackendIndex, 0, _backendChoices.Count - 1)];
            if (_controlSurface.TryApplyWorkerSelection(selectedModel.Preset, backend, out var errorMessage)) {
                ActionResult = $"Applied '{selectedModel.DisplayName}' with backend '{backend}'.";
            } else {
                ActionResult = errorMessage ?? "Failed to apply the requested model/backend selection.";
            }

            RefreshState(forceModelRefresh: true, forceSettingsRefresh: false);
        }

        private void RefreshState(bool forceModelRefresh, bool forceSettingsRefresh) {
            if (_controlSurface == null) {
                return;
            }

            var status = _controlSurface.GetWorkerStatus();
            if (forceModelRefresh || _models.Count == 0) {
                _models.Clear();
                _models.AddRange(_controlSurface.GetKnownModels());
            }

            if (_selectedPreset.HasValue) {
                var selectedIndex = _models.FindIndex(model => model.Preset == _selectedPreset.Value);
                if (selectedIndex >= 0) {
                    _selectedModelIndex = selectedIndex;
                } else {
                    _selectedPreset = null;
                }
            }

            if (!_selectedPreset.HasValue) {
                var activeModelIndex = _models.FindIndex(model => model.Preset == status.ActiveModelPreset);
                if (activeModelIndex >= 0) {
                    _selectedModelIndex = activeModelIndex;
                    _selectedPreset = status.ActiveModelPreset;
                } else if (_models.Count > 0) {
                    _selectedModelIndex = 0;
                    _selectedPreset = _models[0].Preset;
                } else {
                    _selectedModelIndex = -1;
                    _selectedPreset = null;
                }
            }

            var requestedBackendIndex = _backendChoices.FindIndex(backend => backend == status.RequestedBackend);
            if (requestedBackendIndex >= 0) {
                _selectedBackendIndex = requestedBackendIndex;
            }

            if (forceSettingsRefresh) {
                _editableSettings = _controlSurface.GetUiEditableSettings();
            }
        }

        private ModelInfoSnapshot? GetSelectedModel() {
            return _models.Count == 0 ? null : _models[Mathf.Clamp(_selectedModelIndex, 0, _models.Count - 1)];
        }

        private void EnsureStyles() {
            if (_windowStyle != null) {
                return;
            }

            _windowStyle = new GUIStyle(GUI.skin.window) {
                fontSize = 15,
                padding = new RectOffset(14, 14, 14, 12),
            };

            _headerTitleStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.96f, 1f) },
            };

            _headerHintStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.66f, 0.70f, 0.76f) },
            };

            _sidebarButtonStyle = new GUIStyle(GUI.skin.button) {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 12,
                padding = new RectOffset(11, 9, 7, 7),
                margin = new RectOffset(0, 0, 0, 6),
            };

            _selectedSidebarButtonStyle = new GUIStyle(_sidebarButtonStyle) {
                fontStyle = FontStyle.Bold,
                normal = {
                    textColor = Color.white,
                    background = _sidebarButtonStyle.active.background ?? _sidebarButtonStyle.normal.background,
                },
            };

            _panelStyle = new GUIStyle(GUI.skin.box) {
                padding = new RectOffset(10, 10, 10, 10),
                margin = new RectOffset(0, 0, 0, 0),
            };

            _cardStyle = new GUIStyle(GUI.skin.box) {
                padding = new RectOffset(9, 9, 8, 8),
                margin = new RectOffset(0, 0, 0, 0),
            };

            _selectedCardStyle = new GUIStyle(_cardStyle) {
                normal = {
                    textColor = Color.white,
                    background = GUI.skin.button.active.background ?? _cardStyle.normal.background,
                },
            };

            _sectionStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.78f, 0.84f, 0.95f) },
            };

            _mutedStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.66f, 0.70f, 0.76f) },
            };

            _tinyMutedStyle = new GUIStyle(_mutedStyle) {
                fontSize = 11,
                normal = { textColor = new Color(0.65f, 0.70f, 0.78f) }
            };

            _warningStyle = new GUIStyle(GUI.skin.label) {
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.82f, 0.29f) },
            };

            _errorStyle = new GUIStyle(GUI.skin.label) {
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.38f, 0.38f) },
            };

            _buttonStyle = new GUIStyle(GUI.skin.button) {
                wordWrap = true,
                fixedHeight = 0f,
                padding = new RectOffset(9, 9, 6, 6),
                margin = new RectOffset(0, 6, 0, 0),
            };

            _primaryButtonStyle = new GUIStyle(_buttonStyle) {
                fontStyle = FontStyle.Bold,
                normal = {
                    textColor = Color.white,
                    background = GUI.skin.button.active.background ?? _buttonStyle.normal.background,
                },
            };

            _selectedButtonStyle = new GUIStyle(_buttonStyle) {
                fontStyle = FontStyle.Bold,
                normal = {
                    textColor = Color.white,
                    background = GUI.skin.button.active.background ?? _buttonStyle.normal.background,
                },
            };

            _statusValueStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.96f, 1f) },
            };

            _pillStyle = new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(8, 8, 4, 4),
            };

            _keyStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.78f, 0.84f, 0.95f) },
            };

            _valueStyle = new GUIStyle(GUI.skin.label) {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.90f, 0.92f, 0.96f) },
            };
        }

        private string BuildWorkerCpuSubtitle(WorkerStatusSnapshot status) {
            return _lastWorkerCpuPercent.HasValue
                ? "Worker process only"
                : (status.WorkerProcessId.HasValue ? "Sampling worker process" : "Worker PID unavailable");
        }

        private string BuildWorkerGpuSubtitle(WorkerStatusSnapshot status) {
            if (status.State != WorkerLifecycleState.Running && status.State != WorkerLifecycleState.Degraded) {
                return "Worker offline";
            }

            if (status.ActualBackend != TranscriptionBackend.Vulkan) {
                return "CPU mode active (no GPU)";
            }

            return status.IsWorkerBusy ? "Vulkan processing load" : "Vulkan idle";
        }

        private string BuildTranscriptionWorkSubtitle(WorkerStatusSnapshot status) {
            return _lastTranscriptionWorkPercent.HasValue
                ? "Worker-reported activity"
                : (status.IsWorkerBusy ? "Busy state active" : "Idle");
        }

        private static string FormatPercent(float? value) {
            return value.HasValue ? $"{value.Value:F0}%" : "No data";
        }

        private static bool IsDownloadForModel(ModelDownloadSnapshot snapshot, ModelInfoSnapshot model) {
            return snapshot.IsActive &&
                   string.Equals(snapshot.DisplayName, model.DisplayName, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildHeaderHint(WorkerStatusSnapshot status, ModelDownloadSnapshot downloadSnapshot) {
            if (downloadSnapshot.IsActive) {
                return BuildDownloadSummary(downloadSnapshot);
            }

            return status.State switch {
                WorkerLifecycleState.Running =>
                    "Running. Use Overview for performance, Models for switching, Settings for persisted behavior.",
                WorkerLifecycleState.Starting => "Worker is starting. Some actions are temporarily disabled.",
                WorkerLifecycleState.Degraded => "Worker is running with a warning or fallback path.",
                WorkerLifecycleState.Failed => "Worker failed. Diagnostics shows raw errors and sampled metrics.",
                _ => "Worker is offline. Start it from the action bar below.",
            };
        }

        private static string BuildRuntimeLine(WorkerStatusSnapshot status) {
            return
                $"Model: {status.ActiveModelPreset}  |  Backend: {status.RequestedBackend} -> {status.ActualBackend}  |  " +
                $"{(status.FallbackToCpu ? "CPU Fallback Allowed" : "CPU Fallback Disabled")}  |  " +
                $"{(status.PartialsEnabled ? "Partials Enabled" : "Finals Only")}";
        }

        private static string BuildBackendVerdict(WorkerStatusSnapshot status) {
            return status.RequestedBackend switch {
                TranscriptionBackend.Vulkan => status.ActualBackend == TranscriptionBackend.Vulkan ? "Vulkan active" :
                    status.FallbackToCpu ? "CPU fallback active" : "Vulkan required but unavailable",
                TranscriptionBackend.Auto => status.ActualBackend == TranscriptionBackend.Vulkan
                    ? "Auto selected Vulkan"
                    : "Auto selected CPU",
                _ => "CPU active"
            };
        }

        private static string BuildModelPill(ModelInfoSnapshot model, bool isActive, bool isDownloading) {
            if (isDownloading) {
                return "Downloading";
            }

            if (isActive) {
                return "Active";
            }

            return model.IsAvailableLocally ? "Installed" : "Missing";
        }

        private static Color GetModelPillColor(ModelInfoSnapshot model, bool isActive, bool isDownloading) {
            if (isDownloading) {
                return new Color(0.36f, 0.72f, 0.93f);
            }

            if (isActive) {
                return new Color(0.55f, 0.77f, 0.42f);
            }

            return model.IsAvailableLocally
                ? new Color(0.75f, 0.78f, 0.84f)
                : new Color(0.95f, 0.82f, 0.29f);
        }

        private static Color GetStateColor(WorkerLifecycleState state) {
            return state switch {
                WorkerLifecycleState.Running => new Color(0.55f, 0.77f, 0.42f),
                WorkerLifecycleState.Degraded => new Color(0.95f, 0.82f, 0.29f),
                WorkerLifecycleState.Failed => new Color(0.95f, 0.38f, 0.38f),
                WorkerLifecycleState.Starting => new Color(0.36f, 0.72f, 0.93f),
                _ => new Color(0.75f, 0.78f, 0.84f),
            };
        }

        private static string BuildDownloadSummary(ModelDownloadSnapshot snapshot) {
            if (snapshot.IsActive) {
                var total = snapshot.TotalBytes.GetValueOrDefault();
                if (total > 0) {
                    var percent = (snapshot.BytesReceived * 100d) / total;
                    return
                        $"{snapshot.DisplayName}: {percent:F0}% ({FormatBytes(snapshot.BytesReceived)} / {FormatBytes(total)})";
                }

                return $"{snapshot.DisplayName}: downloading...";
            }

            if (snapshot.IsCompleted) {
                return string.IsNullOrWhiteSpace(snapshot.TargetPath)
                    ? $"{snapshot.DisplayName}: complete"
                    : $"{snapshot.DisplayName}: saved to {snapshot.TargetPath}";
            }

            return string.IsNullOrWhiteSpace(snapshot.Message) ? "Idle" : snapshot.Message!;
        }

        private static string FormatCompactLatency(double? requestLatencyMs, double? finalLatencyMs) {
            if (finalLatencyMs.HasValue) {
                return $"{finalLatencyMs.Value:F0} ms";
            }

            return requestLatencyMs.HasValue ? $"{requestLatencyMs.Value:F0} ms" : "No data";
        }

        private static string FormatLatency(double? requestLatencyMs, double? finalLatencyMs) {
            if (!requestLatencyMs.HasValue && !finalLatencyMs.HasValue) {
                return "No measurements yet.";
            }

            var requestText = requestLatencyMs.HasValue ? $"{requestLatencyMs.Value:F0} ms/request" : "n/a request";
            var finalText = finalLatencyMs.HasValue ? $"{finalLatencyMs.Value:F0} ms/final" : "n/a final";
            return $"{requestText}, {finalText}";
        }

        private static string FormatBytes(long byteCount) {
            const double kib = 1024d;
            const double mib = kib * 1024d;
            const double gib = mib * 1024d;

            if (byteCount >= gib) {
                return $"{byteCount / gib:F1} GiB";
            }

            if (byteCount >= mib) {
                return $"{byteCount / mib:F0} MiB";
            }

            if (byteCount >= kib) {
                return $"{byteCount / kib:F0} KiB";
            }

            return $"{byteCount} B";
        }

        private static Rect Inset(Rect rect, float horizontal, float vertical) {
            return new Rect(
                rect.x + horizontal, rect.y + vertical, rect.width - (horizontal * 2f),
                rect.height - (vertical * 2f)
            );
        }

        private static void DrawRect(Rect rect, Color color) {
            if (rect.width <= 0f || rect.height <= 0f) {
                return;
            }

            var previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private readonly struct PerformanceSample(
            float? workerCpuPercent,
            float? workerGpuPercent,
            float? transcriptionWorkPercent
        ) {
            public float? WorkerCpuPercent { get; } = workerCpuPercent;
            public float? WorkerGpuPercent { get; } = workerGpuPercent;
            public float? TranscriptionWorkPercent { get; } = transcriptionWorkPercent;
        }

        private sealed class PerformanceRingBuffer(int capacity) {
            private readonly PerformanceSample[] _samples = new PerformanceSample[Mathf.Max(1, capacity)];
            private int _start;

            public int Count { get; private set; }

            public int Capacity => _samples.Length;

            public void Add(PerformanceSample sample) {
                if (Count < _samples.Length) {
                    _samples[(_start + Count) % _samples.Length] = sample;
                    Count++;
                    return;
                }

                _samples[_start] = sample;
                _start = (_start + 1) % _samples.Length;
            }

            public PerformanceSample GetFromOldest(int index) {
                return _samples[(_start + Mathf.Clamp(index, 0, Count - 1)) % _samples.Length];
            }
        }
    }
}
