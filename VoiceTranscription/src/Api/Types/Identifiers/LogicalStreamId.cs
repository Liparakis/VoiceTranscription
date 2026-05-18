using System;

namespace VoiceTranscription.Api.Identifiers;

/// <summary>
/// Identifies one logical speech stream that may contain multiple finalized chunks.
/// </summary>
public readonly struct LogicalStreamId : IEquatable<LogicalStreamId> {
    /// <summary>
    /// Initializes a new instance of the <see cref="LogicalStreamId"/> struct.
    /// </summary>
    public LogicalStreamId(long value) {
        Value = value;
    }

    /// <summary>
    /// Gets the opaque identifier value.
    /// </summary>
    private long Value { get; }

    /// <inheritdoc />
    public bool Equals(LogicalStreamId other) => Value == other.Value;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is LogicalStreamId other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Value.GetHashCode();

    /// <inheritdoc />
    public override string ToString() => Value.ToString();

    /// <summary>
    /// Compares two identifiers for equality.
    /// </summary>
    public static bool operator ==(LogicalStreamId left, LogicalStreamId right) => left.Equals(right);

    /// <summary>
    /// Compares two identifiers for inequality.
    /// </summary>
    public static bool operator !=(LogicalStreamId left, LogicalStreamId right) => !left.Equals(right);
}
