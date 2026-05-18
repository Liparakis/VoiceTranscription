using System;

namespace VoiceTranscription.Api.Identifiers;

/// <summary>
/// Identifies a single utterance session.
/// </summary>
public readonly struct TranscriptSessionId : IEquatable<TranscriptSessionId> {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionId"/> struct.
    /// </summary>
    public TranscriptSessionId(long value) {
        Value = value;
    }

    /// <summary>
    /// Gets the opaque identifier value.
    /// </summary>
    private long Value { get; }

    /// <inheritdoc />
    public bool Equals(TranscriptSessionId other) => Value == other.Value;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TranscriptSessionId other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Value.GetHashCode();

    /// <inheritdoc />
    public override string ToString() => Value.ToString();

    /// <summary>
    /// Compares two identifiers for equality.
    /// </summary>
    public static bool operator ==(TranscriptSessionId left, TranscriptSessionId right) => left.Equals(right);

    /// <summary>
    /// Compares two identifiers for inequality.
    /// </summary>
    public static bool operator !=(TranscriptSessionId left, TranscriptSessionId right) => !left.Equals(right);
}
