using System;
using BepInEx;
using VoiceTranscription.Api.Services;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Triggers.Enums;

namespace VoiceTranscription.Examples;

/// <summary>
/// Example plugin that uses phrase routing only.
/// Best for command/spell/action style integrations.
/// </summary>
[BepInPlugin("example.voice-transcription.routing", "VoiceTranscription Routing Example", "0.1.0")]
public sealed class PhraseRoutingExamplePlugin : BaseUnityPlugin {
    private IDisposable? _localSpellRoute;
    private IDisposable? _remoteAlertRoute;

    private void Awake() {
        // The service locator gives simple mods a predictable way to find the transcription entry point.
        var service = VoiceTranscriptionServices.Current;
        if (service == null) {
            Logger.LogWarning("VoiceTranscription service was not available during Awake.");
            return;
        }

        // Raw fuzzy matching is useful when punctuation or phrasing carries gameplay meaning.
        _localSpellRoute = service.RegisterPhraseTrigger(
            new PhraseTrigger(
                id: "cast-fireball",
                phrases: ["Fireball, spell!", "fireball spell"],
                matchMode: PhraseMatchMode.Fuzzy,
                textKind: TranscriptTextKind.Raw,
                fuzzyThresholdPercent: 80,
                fireOnPartial: false,
                fireOnFinal: true,
                sourceFilter: new PhraseSourceFilter(isLocal: true)
            ),
            matchEvent => {
                Logger.LogInfo(
                    $"Local spell trigger matched '{matchEvent.MatchedPhrase}' " +
                    $"score={matchEvent.ScorePercent} text='{matchEvent.TextContext.Text}'"
                );
                CastFireball();
            }
        );

        // Normalized matching is better for utility routes where punctuation should not matter.
        _remoteAlertRoute = service.RegisterPhraseTrigger(
            new PhraseTrigger(
                id: "remote-help",
                phrases: ["help me", "need assistance"],
                matchMode: PhraseMatchMode.Contains,
                textKind: TranscriptTextKind.Normalized,
                fireOnPartial: true,
                fireOnFinal: true,
                sourceFilter: new PhraseSourceFilter(isLocal: false)
            ),
            matchEvent => {
                Logger.LogInfo(
                    $"Remote phrase trigger fired from speaker={matchEvent.Context.SourceContext.SpeakerId ?? "unknown"} " +
                    $"text='{matchEvent.TextContext.Text}'"
                );
            }
        );
    }

    private void OnDestroy() {
        // Phrase routes are subscriptions too, so dispose them when the plugin unloads.
        _localSpellRoute?.Dispose();
        _remoteAlertRoute?.Dispose();
    }

    private void CastFireball() {
        Logger.LogInfo("Casting fireball.");
    }
}
