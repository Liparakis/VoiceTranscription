using System;

namespace VoiceTranscription.Api.Triggers.Identifiers;

/// <summary>
/// Identifies a registered phrase trigger.
/// </summary>
public readonly struct PhraseTriggerHandle : IEquatable<PhraseTriggerHandle> {
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseTriggerHandle"/> struct.
    /// </summary>
    public PhraseTriggerHandle(long value) {
        Value = value;
    }

    /// <summary>
    /// Gets the opaque handle value.
    /// </summary>
    private long Value { get; }

    /// <inheritdoc />
    public bool Equals(PhraseTriggerHandle other) => Value == other.Value;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is PhraseTriggerHandle other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Value.GetHashCode();

    /// <inheritdoc />
    public override string ToString() => Value.ToString();

    /// <summary>
    /// Compares two handles for equality.
    /// </summary>
    public static bool operator ==(PhraseTriggerHandle left, PhraseTriggerHandle right) => left.Equals(right);

    /// <summary>
    /// Compares two handles for inequality.
    /// </summary>
    public static bool operator !=(PhraseTriggerHandle left, PhraseTriggerHandle right) => !left.Equals(right);
}
